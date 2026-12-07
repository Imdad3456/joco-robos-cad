# Developer setup on Windows

Students don't need any of this: they run the installer a mentor gives them. This page is for building the team's installer and for building and debugging the add-in on a Windows PC with SOLIDWORKS.

## Prerequisites

- 64-bit desktop **SOLIDWORKS 2026**.
- The **.NET 8 SDK** for Windows x64 ([download](https://dotnet.microsoft.com/en-us/download/dotnet/8.0); choose SDK, not Runtime).
NuGet restores Clipper2 and the .NET Framework 4.8 reference assemblies during the build. You don't need Visual Studio.

## Build and register a development copy

1. Close SOLIDWORKS. Download the source (**Code → Download ZIP**, unblock the ZIP in its Properties, then extract to `C:\Dev\joco-robos-cad`), or `git clone` it there.
2. In 64-bit Windows PowerShell:

   ```powershell
   cd C:\Dev\joco-robos-cad
   Get-ChildItem .\scripts\*.ps1 | Unblock-File
   Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned
   .\scripts\Build.ps1
   ```

3. In PowerShell **as administrator**, in the same folder: `.\scripts\Register-Dev.ps1`. This points SOLIDWORKS at the build folder, so keep that path stable while registered.
4. Start SOLIDWORKS. If needed, enable **CAD Hub** and **Start Up** in Tools → Add-Ins. The panel header shows **(dev build)**.

For a non-default SOLIDWORKS location: `.\scripts\Build.ps1 -SolidWorksInteropDir 'D:\SOLIDWORKS\api\redist'`.

To go back to the installed copy, close SOLIDWORKS, run `.\scripts\Unregister-Dev.ps1` as administrator, then reinstall the newest release. Unregistering never deletes CAD files.

## Building the installer locally

`winget install JRSoftware.InnoSetup`, reopen PowerShell, then `.\scripts\Build-Installer.ps1`. The output is `installer\Output\JOCO-ROBOS-CAD-Setup-<version>.exe` (ignored by Git), and the script prints its SHA-256 for the mentor page.

## The team's installer (Onshape key and update code)

FRCDesignLib parts and automatic updates need two values built into the installer:

- **`ONSHAPE_ACCESS_KEY` / `ONSHAPE_SECRET_KEY`:** an Onshape API key (https://dev-portal.onshape.com/keys, read-only is enough; the same one the server uses is fine). Without it, the panel still searches FRCDesignLib but can only insert parts already on that computer.
- **`JOCO_UPDATE_CODE`:** any long random text, the same value as `JOCO_UPDATE_CODE` in the server's env file. The add-in uses it to read `team-updates/` on the server, which holds only the newest published installer. Without it, the add-in never checks for updates.

Put them in `secrets\build.env` (ignored by Git, one `NAME=value` per line) or set them as environment variables, then build as usual: `Build.ps1` prints whether each one was included and writes them, scrambled, into `src\JocoRobos.Cad\Generated\BuildSecrets.g.cs` (also ignored by Git). For GitHub Actions, add them as repository secrets with the same names: on a `v*` tag, a build that has them is staged on the CAD server (never kept as a downloadable artifact); without them nothing is staged.

**Anyone who has this installer can dig the key out of it.** Hand it only to your team, and keep the shared Onshape allowance in mind: each computer may bring in 12 new parts a day, but nothing limits the team's total (2,500 Onshape calls a year on a free or education plan; a part costs about 2, an assembly up to 10). If the installer leaks, make a new Onshape key and update code, change them on the server, and hand out a new installer: old installers then stop getting updates by themselves.

## Troubleshooting

- **The add-in doesn't load:** keep every output file (especially `Clipper2Lib.dll`) beside `JocoRobos.Cad.dll`. SOLIDWORKS' Tools → Add-Ins must have **CAD Hub** ticked.
- **"This copy of CAD Hub has no Onshape key":** the installer was built without `secrets\build.env`; build it again (the script prints which values it included).
- **Which copy is SOLIDWORKS loading?** The panel's footer says "(dev)" for a development copy. From PowerShell: `(Get-ItemProperty "Registry::HKEY_CLASSES_ROOT\CLSID\{E219FE9C-5919-4BE5-98B7-A518C11AD901}\InprocServer32").CodeBase`.
- **An automatic update didn't install:** the installer log is in `%LOCALAPPDATA%\JocoRobos.Cad\updates\`. Errors are logged in `%LOCALAPPDATA%\JocoRobos.Cad\` too; **Diagnostics** in the panel includes the latest ones.

Testing steps are in [TESTING.md](../TESTING.md).
