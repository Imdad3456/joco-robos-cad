using System;
using System.Text;

namespace JocoRobos.Cad
{
    /// <summary>
    /// Values only the team's own installer carries. scripts/Build.ps1 writes Generated/BuildSecrets.g.cs from secrets/build.env
    /// (both kept out of Git); without that file they stay null, and the add-in says what's missing instead.
    /// The scrambling only keeps them from showing up as plain text in the DLL: anyone with the installer can still recover them.
    /// </summary>
    internal static partial class BuildSecrets
    {
#pragma warning disable 0649 // Assigned only in the generated file.
        // Onshape API key for FRCDesignLib imports made without the team server.
        internal static string OnshapeAccessKey, OnshapeSecretKey;
        // Password of the server's "team" update account (team-updates/): updates for computers that never sign in.
        internal static string UpdateCode;
#pragma warning restore 0649

        internal static bool HasOnshapeKey { get { return !String.IsNullOrEmpty(OnshapeAccessKey) && !String.IsNullOrEmpty(OnshapeSecretKey); } }

        private static string Reveal(string scrambled)
        {
            byte[] bytes = Convert.FromBase64String(scrambled);
            for (int i = 0; i < bytes.Length; i++) bytes[i] ^= (byte)(0x5A + i * 7);
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
