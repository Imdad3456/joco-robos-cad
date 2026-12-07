using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace JocoRobos.Cad
{
    /// <summary>One FRCDesignLib part as it will be imported on this computer.</summary>
    internal sealed class LocalFrcPlan
    {
        internal string Id, Name, Fingerprint, Path;
        internal Dictionary<string, string> Configuration;
    }

    /// <summary>
    /// FRCDesignLib on this computer: the public catalog straight from app.frcdesign.org, and exports from Onshape signed
    /// with the key built into this installer (BuildSecrets). Parts are saved once per computer under Documents\CAD Hub, and
    /// every export counts against the key's yearly Onshape allowance, so this computer keeps its own daily limit.
    /// Safe to call from background threads.
    /// </summary>
    internal sealed class LocalFrc : IFrcSource
    {
        internal static readonly LocalFrc Shared = new LocalFrc();

        private const string Site = "https://app.frcdesign.org";
        private const string CatalogBase = Site + "/api";
        private const string LibraryId = "frc-design-lib";
        private const string Onshape = "https://cad.onshape.com";
        private const string UserAgent = "JOCO-ROBOS-CAD (+https://github.com/Imdad3456/joco-robos-cad)";
        private const string SettingsKey = @"Software\JOCO ROBOS\CAD";
        // New parts per computer per day. The key's 2,500 calls a year are shared by the whole team (2 per part, up to 10 per assembly).
        internal const int DailyExports = 12;

        private readonly object gate = new object();
        private Dictionary<string, object> catalog;
        private string catalogVersion;
        private DateTime catalogLoaded;

        internal static string Root
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CAD Hub"); }
        }

        private static string Cache
        {
            get { return Path.Combine(FrcCache.Folder, "local"); }
        }

        // ---------- catalog ----------

        /// <summary>The FRCDesignLib catalog, refreshed at most hourly and only when its version changes; the last good copy when it's down.</summary>
        private Dictionary<string, object> Catalog()
        {
            lock (gate)
            {
                if (catalog != null && DateTime.UtcNow - catalogLoaded < TimeSpan.FromHours(1)) return catalog;
                string path = Path.Combine(Cache, "catalog.json");
                try
                {
                    var version = FrcRules.Str(FrcRules.Get(FrcRules.Obj(MiniJson.Parse(Encoding.UTF8.GetString(Fetch(CatalogBase + "/library-version/library/" + LibraryId)))), "version"));
                    if (version != catalogVersion || catalog == null)
                    {
                        byte[] raw = Fetch(CatalogBase + "/library-data/library/" + LibraryId + "?v=" + Uri.EscapeDataString(version), 60000);
                        var data = FrcRules.Obj(MiniJson.Parse(Encoding.UTF8.GetString(raw)));
                        if (FrcRules.Obj(FrcRules.Get(data, "insertables")) == null || FrcRules.Obj(FrcRules.Get(data, "groups")) == null)
                            throw new FormatException("unexpected catalog shape");
                        Directory.CreateDirectory(Cache);
                        File.WriteAllBytes(path + ".tmp", raw);
                        if (File.Exists(path)) File.Delete(path);
                        File.Move(path + ".tmp", path);
                        catalog = data;
                        catalogVersion = version;
                    }
                }
                catch (Exception exception) when (exception is WebException || exception is IOException || exception is FormatException || exception is InvalidOperationException)
                {
                    if (catalog == null && File.Exists(path))
                        try { catalog = FrcRules.Obj(MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8))); } catch (FormatException) { }
                    if (catalog == null) throw new InvalidOperationException("FRCDesignLib could not be reached. Check your internet connection and try again.", exception);
                }
                catalogLoaded = DateTime.UtcNow;
                return catalog;
            }
        }

        private Dictionary<string, object> Item(string id)
        {
            var item = FrcRules.Obj(FrcRules.Get(FrcRules.Obj(FrcRules.Get(Catalog(), "insertables")), id ?? ""));
            if (item == null || (FrcRules.Get(item, "isVisible") is bool && !(bool)FrcRules.Get(item, "isVisible")))
                throw new InvalidOperationException("That part is not in FRCDesignLib.");
            return item;
        }

        private Dictionary<string, object> Groups { get { return FrcRules.Obj(FrcRules.Get(Catalog(), "groups")); } }

        /// <summary>Results (nothing typed: this computer's recent imports) and how many new parts this computer imported today.</summary>
        public FrcSearch SearchWithBudget(string query)
        {
            var mine = Imported();
            List<FrcItem> results;
            if ((query ?? "").Trim().Length == 0)
            {
                var insertables = FrcRules.Obj(FrcRules.Get(Catalog(), "insertables"));
                results = mine.Keys.Where(id => FrcRules.Get(insertables, id) != null).Take(12)
                    .Select(id => FrcRules.Summary(FrcRules.Obj(FrcRules.Get(insertables, id)), Groups)).ToList();
            }
            else results = FrcRules.Search(Catalog(), query);
            foreach (var item in results) item.InLibrary = mine.ContainsKey(item.Id);
            // Parts already on this computer first: instant, no Onshape calls.
            results = results.OrderByDescending(i => i.InLibrary).ToList();
            return new FrcSearch { Results = results, Budget = new FrcBudget { Used = ExportsToday(), Limit = DailyExports } };
        }

        public FrcItem Details(string id)
        {
            var item = Item(id);
            var result = FrcRules.Summary(item, Groups);
            var config = Configuration(id, item);
            var parameters = result.Configurable ? Parameters(config) : new List<Dictionary<string, object>>();
            result.Choices = parameters.Select(FrcRules.Choice).ToList();
            result.PartNumber = FrcRules.Items(FrcRules.Get(config, "records")).Select(FrcRules.Obj)
                .Select(r => FrcRules.Get(r, "partNumber") as string).FirstOrDefault(n => !String.IsNullOrEmpty(n)) ?? "";
            result.InLibrary = Imported().ContainsKey(id);
            return result;
        }

        private Dictionary<string, object> Configuration(string id, Dictionary<string, object> item)
        {
            string microversion = FrcRules.Str(FrcRules.Get(item, "microversionId"));
            // Fetched for every item (cached): non-configurable parts have no parameters but still carry their part number.
            byte[] raw = Cached("config-" + id + "-" + microversion + ".json",
                () => Fetch(CatalogBase + "/configuration/insertable/" + Uri.EscapeDataString(id) + "?v=" + Uri.EscapeDataString(microversion)));
            return FrcRules.Obj(MiniJson.Parse(Encoding.UTF8.GetString(raw))) ?? new Dictionary<string, object>();
        }

        private static List<Dictionary<string, object>> Parameters(Dictionary<string, object> config)
        {
            return FrcRules.Items(FrcRules.Get(config, "parameters")).Select(FrcRules.Obj).Where(p => p != null).ToList();
        }

        /// <summary>Small or large picture, cached on disk.</summary>
        public byte[] Thumbnail(string id, bool large)
        {
            var item = Item(id);
            string url = FrcRules.Get(item, large ? "largeThumbnailUrl" : "smallThumbnailUrl") as string;
            if (String.IsNullOrEmpty(url)) throw new InvalidOperationException("No picture.");
            return Cached("thumb-" + FrcRules.Str(FrcRules.Get(item, "elementId")) + "-" + FrcRules.Str(FrcRules.Get(item, "microversionId")) + (large ? "-300x300" : "-70x40"),
                () => Fetch(url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url : Site + url));
        }

        private static byte[] Cached(string name, Func<byte[]> fetch)
        {
            string path = Path.Combine(Cache, System.Text.RegularExpressions.Regex.Replace(name, "[^A-Za-z0-9._-]", "_"));
            if (File.Exists(path)) return File.ReadAllBytes(path);
            byte[] data = fetch();
            Directory.CreateDirectory(Cache);
            File.WriteAllBytes(path, data);
            return data;
        }

        private static byte[] Fetch(string url, int timeout = 30000)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = request.ReadWriteTimeout = timeout;
            request.UserAgent = UserAgent;
            request.Accept = "application/json, image/*";
            try
            {
                using (var response = request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    return buffer.ToArray();
                }
            }
            catch (WebException exception)
            {
                string problem = NetworkProblem.Describe(exception, "app.frcdesign.org");
                throw new InvalidOperationException("FRCDesignLib could not be reached" + (problem != null ? ": " + problem : ". Try again later."), exception);
            }
        }

        // ---------- imports ----------

        /// <summary>The checked configuration and where the part goes. Throws InvalidOperationException for a value FRCDesignLib won't take.</summary>
        internal LocalFrcPlan Plan(string id, IDictionary<string, string> requested)
        {
            var item = Item(id);
            var parameters = FrcRules.Get(item, "isConfigurable") is bool && (bool)FrcRules.Get(item, "isConfigurable")
                ? Parameters(Configuration(id, item)) : new List<Dictionary<string, object>>();
            var configuration = FrcRules.Normalize(parameters, requested ?? new Dictionary<string, string>());
            string fingerprint = FrcRules.Fingerprint(id, FrcRules.Str(FrcRules.Get(item, "microversionId")), configuration);
            string relative = FrcRules.LibraryPath(FrcRules.Str(FrcRules.Get(item, "name")), FrcRules.GroupName(item, Groups), parameters, configuration, fingerprint);
            string path = Path.GetFullPath(Path.Combine(Root, relative.Replace('/', '\\')));
            if (!path.StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("FRCDesignLib named a file outside Documents\\CAD Hub: " + relative);
            return new LocalFrcPlan { Id = id, Name = FrcRules.Str(FrcRules.Get(item, "name")), Fingerprint = fingerprint, Path = path, Configuration = configuration };
        }

        /// <summary>Exports the part from Onshape as Parasolid into target. One new part toward today's limit.</summary>
        internal void Export(LocalFrcPlan plan, string target)
        {
            if (!BuildSecrets.HasOnshapeKey)
                throw new InvalidOperationException("This copy of CAD Hub has no Onshape key, so it can't bring in new FRCDesignLib parts. " +
                    "Parts already on this computer still work. Ask a mentor for the team's installer.");
            if (ExportsToday() >= DailyExports)
                throw new InvalidOperationException("This computer has brought in " + DailyExports + " new FRCDesignLib parts today, the most it can per day " +
                    "(the team shares one Onshape allowance). Parts already on this computer still work. Try again tomorrow.");
            var item = Item(plan.Id);
            byte[] data = FrcRules.Str(FrcRules.Get(item, "elementType")) == "ASSEMBLY" ? ExportAssembly(item, plan) : ExportPartStudio(item, plan);
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllBytes(target, data);
            CountExport();
        }

        private static string Ids(Dictionary<string, object> item)
        {
            return "/d/" + FrcRules.Str(FrcRules.Get(item, "documentId")) + "/v/" + FrcRules.Str(FrcRules.Get(item, "versionId")) +
                "/e/" + FrcRules.Str(FrcRules.Get(item, "elementId"));
        }

        // Parasolid for a Part Studio in one call; SOLIDWORKS imports it natively.
        private byte[] ExportPartStudio(Dictionary<string, object> item, LocalFrcPlan plan)
        {
            var query = new List<KeyValuePair<string, string>>();
            if (plan.Configuration.Count > 0) query.Add(new KeyValuePair<string, string>("configuration", FrcRules.ConfigurationString(plan.Configuration)));
            var response = Signed("GET", Onshape, "/api/v10/partstudios" + Ids(item) + "/parasolid", query, null, "application/octet-stream", 180000);
            for (int i = 0; i < 3 && response.Status >= 301 && response.Status <= 308 && response.Location != null; i++)
            {
                // Onshape sends exports from a regional server (cad-usw2.onshape.com); only follow Onshape's own.
                Uri location;
                if (!Uri.TryCreate(response.Location, UriKind.Absolute, out location) || location.Scheme != "https" ||
                    !location.Host.EndsWith(".onshape.com", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Could not prepare " + plan.Name + " (unexpected redirect). Nothing was inserted.");
                response = Signed("GET", "https://" + location.Authority, location.AbsolutePath, ParseQuery(location.Query), null, "application/octet-stream", 180000);
            }
            return Expect(response, plan, "prepare");
        }

        // An assembly flattened into one multi-body Parasolid: one SOLIDWORKS part.
        private byte[] ExportAssembly(Dictionary<string, object> item, LocalFrcPlan plan)
        {
            string body = "{\"formatName\": \"PARASOLID\", \"flattenAssemblies\": true, \"storeInDocument\": false, \"configuration\": " +
                Json(FrcRules.ConfigurationString(plan.Configuration)) + "}";
            var started = Signed("POST", Onshape, "/api/v10/assemblies" + Ids(item) + "/translations", null, Encoding.UTF8.GetBytes(body), "application/json", 120000);
            var translation = FrcRules.Obj(MiniJson.Parse(Encoding.UTF8.GetString(Expect(started, plan, "prepare"))));
            // Every successful check counts against the yearly allowance, so wait between them.
            foreach (int seconds in new[] { 4, 6, 8, 10, 15, 20, 30, 30 })
            {
                if (FrcRules.Str(FrcRules.Get(translation, "requestState")) != "ACTIVE") break;
                Thread.Sleep(seconds * 1000);
                var poll = Signed("GET", Onshape, "/api/v10/translations/" + FrcRules.Str(FrcRules.Get(translation, "id")), null, null, "application/json", 120000);
                translation = FrcRules.Obj(MiniJson.Parse(Encoding.UTF8.GetString(Expect(poll, plan, "prepare"))));
            }
            var results = FrcRules.Items(FrcRules.Get(translation, "resultExternalDataIds"));
            if (FrcRules.Str(FrcRules.Get(translation, "requestState")) != "DONE" || results.Count == 0)
                throw new InvalidOperationException("Onshape could not prepare " + plan.Name + " (" +
                    (FrcRules.Get(translation, "failureReason") as string ?? FrcRules.Str(FrcRules.Get(translation, "requestState"))) + "). Nothing was inserted.");
            string document = FrcRules.Get(translation, "resultDocumentId") as string ?? FrcRules.Str(FrcRules.Get(item, "documentId"));
            var download = Signed("GET", Onshape, "/api/v10/documents/d/" + document + "/externaldata/" + FrcRules.Str(results[0]), null, null, "application/octet-stream", 180000);
            return Expect(download, plan, "download");
        }

        private static byte[] Expect(OnshapeResponse response, LocalFrcPlan plan, string verb)
        {
            if (response.Status == 401 || response.Status == 403)
                throw new InvalidOperationException("Onshape didn't accept this installer's key (" + response.Status + "). Ask a mentor for a new installer. Nothing was inserted.");
            if (response.Status == 402)
                throw new InvalidOperationException("The team's Onshape allowance for this year is used up, so new FRCDesignLib parts can't come in. " +
                    "Parts already on this computer still work. Tell a mentor.");
            if (response.Status == 429) throw new InvalidOperationException("Onshape is busy right now. Try again in a few minutes.");
            if (response.Status != 200 || response.Body.Length == 0)
                throw new InvalidOperationException("Could not " + verb + " " + plan.Name + " (Onshape " + response.Status + "). Nothing was inserted.");
            return response.Body;
        }

        private static List<KeyValuePair<string, string>> ParseQuery(string query)
        {
            return (query ?? "").TrimStart('?').Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries).Select(part =>
            {
                int equals = part.IndexOf('=');
                string key = equals < 0 ? part : part.Substring(0, equals), value = equals < 0 ? "" : part.Substring(equals + 1);
                return new KeyValuePair<string, string>(Uri.UnescapeDataString(key.Replace('+', ' ')), Uri.UnescapeDataString(value.Replace('+', ' ')));
            }).ToList();
        }

        private sealed class OnshapeResponse
        {
            internal int Status;
            internal byte[] Body = new byte[0];
            internal string Location;
        }

        /// <summary>One Onshape API request signed with this installer's key (HMAC-SHA256), without following redirects.</summary>
        private static OnshapeResponse Signed(string method, string host, string path, IList<KeyValuePair<string, string>> query, byte[] body, string accept, int timeout)
        {
            string queryString = FrcRules.Query(query ?? new List<KeyValuePair<string, string>>());
            var now = DateTime.UtcNow;
            now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
            string nonce = Guid.NewGuid().ToString("N").Substring(0, 24), date = now.ToString("r", CultureInfo.InvariantCulture);
            var request = (HttpWebRequest)WebRequest.Create(host + path + (queryString.Length > 0 ? "?" + queryString : ""));
            request.Method = method;
            request.Timeout = request.ReadWriteTimeout = timeout;
            request.AllowAutoRedirect = false;
            request.UserAgent = UserAgent;
            request.Accept = accept;
            request.ContentType = "application/json";
            request.Date = now;
            request.Headers["On-Nonce"] = nonce;
            request.Headers[HttpRequestHeader.Authorization] = FrcRules.Authorization(BuildSecrets.OnshapeAccessKey, BuildSecrets.OnshapeSecretKey,
                method, nonce, date, "application/json", path, queryString);
            HttpWebResponse response;
            try
            {
                if (body != null)
                {
                    request.ContentLength = body.Length;
                    using (var stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
                }
                response = (HttpWebResponse)request.GetResponse();
            }
            catch (WebException exception) when (exception.Response is HttpWebResponse)
            {
                response = (HttpWebResponse)exception.Response;
            }
            catch (WebException exception)
            {
                string problem = NetworkProblem.Describe(exception, "cad.onshape.com");
                throw new InvalidOperationException("Onshape could not be reached" + (problem != null ? ": " + problem : ". Try again later.") + " Nothing was inserted.", exception);
            }
            using (response)
            using (var stream = response.GetResponseStream())
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                int status = (int)response.StatusCode;
                if (status >= 200 && status < 400) CountCall();
                return new OnshapeResponse { Status = status, Body = buffer.ToArray(), Location = response.Headers[HttpResponseHeader.Location] };
            }
        }

        private static string Json(string text)
        {
            var builder = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"' || c == '\\') builder.Append('\\').Append(c);
                else if (c < ' ') builder.AppendFormat("\\u{0:x4}", (int)c);
                else builder.Append(c);
            }
            return builder.Append('"').ToString();
        }

        // ---------- this computer's imports and limits ----------

        private static string Index { get { return Path.Combine(Root, "FRCDesignLib", "imported.txt"); } }

        /// <summary>FRCDesignLib ids imported on this computer, newest first (only those whose file is still there).</summary>
        internal static Dictionary<string, string> Imported()
        {
            var result = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(Index)) return result;
                foreach (var fields in File.ReadAllLines(Index).Reverse().Select(l => l.Split('\t')).Where(f => f.Length >= 2))
                    if (!result.ContainsKey(fields[0]) && File.Exists(Path.Combine(Root, fields[1]))) result[fields[0]] = fields[1];
            }
            catch (IOException) { }
            return result;
        }

        internal static void Remember(LocalFrcPlan plan)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Index));
                File.AppendAllText(Index, plan.Id + "\t" + plan.Path.Substring(Root.Length + 1) + "\r\n");
            }
            catch (IOException exception) { ErrorLog.Write("FRCDesignLib import list", exception); }
        }

        private static string Today { get { return DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }

        internal static int ExportsToday()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
                return key?.GetValue("FrcExportsDay") as string == Today ? Convert.ToInt32(key.GetValue("FrcExports", 0)) : 0;
        }

        private static void CountExport()
        {
            int count = ExportsToday() + 1;
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
            {
                key.SetValue("FrcExportsDay", Today, RegistryValueKind.String);
                key.SetValue("FrcExports", count, RegistryValueKind.DWord);
            }
        }

        // Onshape bills 2xx and 3xx answers. Kept per year, so Diagnostics can say how much this computer used.
        private static void CountCall()
        {
            string name = "OnshapeCalls" + DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture);
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                key.SetValue(name, Convert.ToInt32(key.GetValue(name, 0)) + 1, RegistryValueKind.DWord);
        }
    }
}
