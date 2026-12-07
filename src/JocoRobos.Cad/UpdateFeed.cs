using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using Microsoft.Win32;

namespace JocoRobos.Cad
{
    /// <summary>One published CAD Hub installer, as the team server's team-updates/latest.json describes it.</summary>
    [DataContract]
    internal sealed class AddinRelease
    {
        [DataMember(Name = "version")] public string Version { get; set; }
        [DataMember(Name = "file")] public string File { get; set; }
        [DataMember(Name = "sha256")] public string Sha256 { get; set; }
        [DataMember(Name = "required")] public bool Required { get; set; }
    }

    /// <summary>
    /// Automatic updates: team-updates/latest.json on the team server (the newest release a mentor published, nothing else), behind
    /// a "team" account whose password is built into the team's installer (BuildSecrets.UpdateCode). No sign-in, nothing else on the
    /// server. A build without the code never checks.
    /// </summary>
    internal static class UpdateFeed
    {
        // Team 5919's server. A computer can point elsewhere with HKCU or HKLM\Software\JOCO ROBOS\CAD, value Server.
        internal const string DefaultServer = "https://cad.team5919.org/";
        private const string SettingsKey = @"Software\JOCO ROBOS\CAD";

        internal static bool Available { get { return !String.IsNullOrEmpty(BuildSecrets.UpdateCode); } }

        internal static Uri Server
        {
            get { return Read(Registry.CurrentUser) ?? Read(Registry.LocalMachine) ?? new Uri(DefaultServer); }
        }

        internal static Uri Folder { get { return new Uri(Server, "team-updates/"); } }

        internal static NetworkCredential Login { get { return new NetworkCredential("team", BuildSecrets.UpdateCode ?? ""); } }

        /// <summary>The newest published release, or null when none is published yet.</summary>
        internal static AddinRelease Latest()
        {
            var request = (HttpWebRequest)WebRequest.Create(new Uri(Folder, "latest.json"));
            request.Timeout = request.ReadWriteTimeout = 20000;
            request.AllowAutoRedirect = false;
            request.UserAgent = "JOCO-ROBOS-CAD";
            request.Headers[HttpRequestHeader.Authorization] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(Login.UserName + ":" + Login.Password));
            try
            {
                using (var response = request.GetResponse())
                using (var stream = response.GetResponseStream())
                    return Parse(stream);
            }
            catch (WebException exception) when ((exception.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound)
            {
                return null; // Nothing published since the server started offering this feed.
            }
        }

        internal static AddinRelease Parse(Stream stream)
        {
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                if (buffer.Length == 0) return null;
                buffer.Position = 0;
                return (AddinRelease)new DataContractJsonSerializer(typeof(AddinRelease)).ReadObject(buffer);
            }
        }

        private static Uri Read(RegistryKey hive)
        {
            try
            {
                using (var key = hive.OpenSubKey(SettingsKey))
                {
                    Uri server;
                    string text = key?.GetValue("Server") as string;
                    if (!Uri.TryCreate(text ?? "", UriKind.Absolute, out server) || server.Scheme != Uri.UriSchemeHttps) return null;
                    return server.AbsoluteUri.EndsWith("/") ? server : new Uri(server.AbsoluteUri + "/");
                }
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>Plain words for a failed connection, including the usual school-network causes.</summary>
    internal static class NetworkProblem
    {
        internal static string Describe(WebException exception, string host)
        {
            var response = exception.Response as HttpWebResponse;
            if (response != null)
            {
                string location = response.Headers[HttpResponseHeader.Location];
                Uri target;
                if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400 && Uri.TryCreate(location ?? "", UriKind.Absolute, out target) &&
                    !String.Equals(target.Host, host, StringComparison.OrdinalIgnoreCase))
                    return "This network sent you to " + target.Host + " instead of " + host + ", probably a web filter's block page. " + Advice(host);
                return null; // The server answered; the caller explains its reply.
            }
            switch (exception.Status)
            {
                case WebExceptionStatus.NameResolutionFailure:
                    return "This network can't find " + host + ". It's probably blocking it (school networks often do), or there's no internet. " + Advice(host);
                case WebExceptionStatus.TrustFailure:
                case WebExceptionStatus.SecureChannelFailure:
                    return "This network is interfering with the secure connection to " + host + ". School web filters that inspect HTTPS do this. " + Advice(host);
                case WebExceptionStatus.Timeout:
                    return host + " didn't answer in time. This network may be blocking it, or the server is down. " + Advice(host);
                case WebExceptionStatus.ConnectFailure:
                case WebExceptionStatus.ConnectionClosed:
                case WebExceptionStatus.ReceiveFailure:
                case WebExceptionStatus.SendFailure:
                case WebExceptionStatus.KeepAliveFailure:
                    return "The connection to " + host + " was refused or cut off. There's no internet, or this network blocks it. " + Advice(host);
                default:
                    return "Can't reach " + host + " (" + exception.Status + ": " + exception.Message + "). " + Advice(host);
            }
        }

        private static string Advice(string host)
        {
            return "Try another network (home Wi-Fi or a phone hotspot), or ask the network's IT to allow " + host + ".";
        }
    }
}
