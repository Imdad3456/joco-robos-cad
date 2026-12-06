using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text;

namespace JocoRobos.Cad
{
    /// <summary>
    /// Add-in updates for computers that never sign in: team-updates/latest.json on the team server (the newest release the mentors
    /// published, nothing else), behind a "team" account whose password is built into the team's installer (BuildSecrets.UpdateCode).
    /// </summary>
    internal static class TeamUpdates
    {
        internal static bool Available { get { return !String.IsNullOrEmpty(BuildSecrets.UpdateCode); } }

        internal static Uri Folder { get { return new Uri(TeamServer.Address ?? new Uri(TeamServer.Original), "team-updates/"); } }

        internal static NetworkCredential Login { get { return new NetworkCredential("team", BuildSecrets.UpdateCode ?? ""); } }

        /// <summary>The newest published release, or null when none is published yet.</summary>
        internal static Catalog.AddinRelease Latest()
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
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    buffer.Position = 0;
                    if (buffer.Length == 0) return null;
                    return (Catalog.AddinRelease)new DataContractJsonSerializer(typeof(Catalog.AddinRelease)).ReadObject(buffer);
                }
            }
            catch (WebException exception) when ((exception.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound)
            {
                return null; // Nothing published since the server started offering this feed.
            }
        }
    }
}
