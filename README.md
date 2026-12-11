<p align="center"><img src="docs/images/cad-hub-logo.png" alt="CAD Hub" width="220"></p>

# CAD Hub

A SOLIDWORKS add-in for FRC teams, built and used by [FRC Team 5919 (JOCO ROBOS)](https://cad.team5919.org/). Out of the box it gives every student:

- **FRCDesignLib in SOLIDWORKS:** search [FRCDesignLib](https://frcdesign.org/resources/frcdesignlib/) (motors, bearings, gears, tube…), pick the size, click **Insert**.
- **FRC modeling tools:** Spur Gear, Sprocket, Timing Pulley, Shaft, Lighten Plate, Mounting Pattern, Belt and Chain, Gear Ratio.
- **Automatic updates.**

**The team robot is optional.** Students who want it click **Set up team robot** (Discord sign-in) and then the whole team works on one robot without overwriting each other's work: **Open Robot → CAD normally → Submit**. Everyone keeps a full copy of the robot on their own computer (fast); the team server keeps the history and hands out **exclusive edit locks**. Students who don't set it up never see a sign-in window. (2.0 removed the team robot; 2.1 brought it back as an option.)

**Want it for your team?** It's free and open source (MIT). A mentor runs the server on any Linux computer with Docker: see **[Set up for your team](docs/SETUP.md)**.

## For students

1. **Install:** run the `JOCO-ROBOS-CAD-Setup-x.y.z.exe` your mentor gives you. Windows warns about an unknown publisher; click **More info → Run anyway**.
2. **The team robot is optional.** FRCDesignLib (the Library tab), the modeling tools and updates work without it, and nothing asks you to sign in. To work on the team's robot, click **Set up team robot** in the CAD Hub panel (or **Open Robot**): it asks for the team's server address (your mentor tells you; Team 5919: `cad.team5919.org`), then **Sign in with Discord** in your browser. You need to be in the team's Discord server; your CAD username is your Discord username. Each computer remembers it. **Tools → CAD Hub → Stop Using Team Robot** turns it off again. Everything below about the robot only applies once it's set up.
3. **Daily work:**
   - **Open Robot** gets teammates' latest work and opens the robot. Everything is read-only until you change it.
   - **Just start CADing, and press Ctrl+S.** Saving a team file locks it for you first (opening a feature or sketch to edit locks it right away), and saves the team's own file: no Save As window, no duplicates. If a teammate is editing it, you're told right away, and **Ask … for it** lets them know you're waiting. **Edit** still locks a file (or the selected part) any time.
   - **File → Save As** on a team file offers: save the team's file, an **experimental copy** outside the robot (for trying ideas; the robot keeps using the team's file), or a **new team part** with its own name. New parts go anywhere inside your robot folder. Details: [docs/EDITING.md](docs/EDITING.md).
   - **Submit** when you're done: one window lists your files and fixes any problems. The panel confirms it.
4. **The CAD Hub panel** (right side) shows only what you need right now, in a top part that never scrolls. First the sync state in words and an icon, with what to do: *✓ Up to date*, *⬇ 2 updates waiting* (Submit your work first, or **Close & Update**), *⚠ Offline* (keep working on files you've locked); hover for what's new. Then the open file in one line, e.g. "Flywheel Plate · Locked by sarah · **Ask sarah**" or "Free to edit · **Edit**". Then **My work** in one line ("1 unsaved · 2 ready · 1 new" and **Submit 3**); click it for each file (it remembers), and "✋ sarah is waiting for …" shows either way. The bell (🔔 with a count, only when there's something to answer) holds teammates waiting for your files (**Not yet**) and files you asked for that are free now (**Open**); they stay until you handle them and never pop up over your work. Everything below is **Robot Files** lists the robot's folders and parts with who's working on what right on each row (✎ you, 🔒 a teammate's name, ● new, ⬇ a newer version from a teammate; folders add it up): search by name or folder, double-click to open, right-click to ask for a file or see its File History and Where Used. Teammates' changes come in by themselves whenever none of your robot documents are open. The **Library** tab finds any part: the team Library and [FRCDesignLib](https://frcdesign.org/resources/frcdesignlib/) (motors, bearings, tube…) in one search, plus "Import a downloaded CAD file" for vendor downloads.

**Modeling tools** live on the **CAD Hub tab** in SOLIDWORKS' CommandManager; team work (Open Robot, Edit, Submit, Library) stays in the CAD Hub panel. They open in the left side panel (PropertyManager), remember your last settings, and need no Onshape calls:
- **Lighten Plate**: click a plate's face; pockets with ribs between its holes (close holes count as one group) and its corners, following round holes and curved edges with arcs, rounded for your router bit. ✓ cuts them as an ordinary cut and says the weight saved.
- **Spur Gear**, **Sprocket** (#25/#35), **Timing Pulley** (HTD 5 mm, GT2 3 mm, flanges) and **Shaft** (hex or round, turned ends): editable **CAD Hub features** in a part (right-click → Edit Feature to change them), with bore, hub and backlash options. In an assembly, the part is saved into the robot (`90_COTS/Stock/…`) and inserted; without the team robot, into `Documents\CAD Hub\Stock`.
- **Gear Ratio**: motor, up to three stages and a wheel → ratio, output speed and robot speed.
- **Mounting Pattern**: click a face (or a round hole's edge to center on it) → motor face (NEO, NEO Vortex, Kraken X60, Falcon 500, CIM: #10 on the 2" circle with the 3/4" pilot), VersaPlanetary face, or the REV MAX / ThriftyBot 1/2" grid around a 1.125" bearing bore; turn it, preview it, ✓ cuts it. The panel says what's cut and where the numbers come from.
- **Belt and Chain**: center distance for HTD/GT2 belts and #25/#35 chain as you change the numbers, or the lengths either side of a distance you want; click a dimension into its box and ✓ sets it, or a flat face or plane and ✓ draws the layout sketch (pitch circles and belt path).

In search, **⚡** marks FRCDesignLib parts the team Library already has (instant); with nothing typed, the Library tab shows the team's most-used parts. The **×** box next to Insert adds several at once.

Everything else is in **Tools → CAD Hub**, in sections: everyday extras (Update, Release Edit, Choose Robot, Open Old Robot, File History, Parts List, Where Used), the team robot (Set Up Team Robot, Stop Using Team Robot, Test Connection, Check This Computer, Copy Diagnostics), and recovery tools (Set Aside My Changes, Recovery Copies, Restore Deleted Files, Import Outside References, Repair Moved References, Upgrade Robot Files).

**Recovery copies:** while you're editing a part or assembly and haven't saved, CAD Hub quietly keeps a copy every few minutes (only when you pause), outside the robot folder. If SOLIDWORKS closes unexpectedly, the panel says "⚠ Recovered work" with **Review**: **Preview** opens a copy read-only under a different name, **Restore** puts it back only while you still hold that file's lock, nothing newer is on the server, and the file is closed (after you confirm; the current file is kept in Set Aside), and **Save a copy** keeps it anywhere else. Nothing is ever replaced automatically. Tools → CAD Hub → **Recovery Copies** opens the same window any time; copies are kept 14 days.

**Something wrong?** Click **Diagnostics** at the bottom of the panel (or Tools → Copy Diagnostics). It goes straight to your mentors' Diagnostics tab, and is also copied so you can paste it. It never includes passwords or sign-in keys.

## For mentors

Everything is on your server's mentor page, **https://*your server*/admin** (Team 5919: https://cad.team5919.org/admin):

| Tab | Use it to |
|---|---|
| **Seasons** | Check health (backups, disk), see **who's working** (online, how current their robot is, what they're editing), create the next season, choose which season students open, archive old ones, see recent submits and **undo** a bad one |
| **Parts** | The robot's parts list (sent from SOLIDWORKS with **Tools → CAD Hub → Parts List**): what to buy by vendor with part numbers, what to make, quantities, what changed since the last list, and a spreadsheet download |
| **Locks** | See who's editing what and since when; release a lock someone abandoned (after they've confirmed they're done: releasing doesn't keep their unsubmitted changes) |
| **Library** | Add reusable parts; see what's been imported from FRCDesignLib |
| **Accounts** | Everyone who signed in with Discord: make or remove mentors, **Sign out everywhere** (a lost laptop), delete accounts, see add-in versions. Anyone who leaves the Discord server loses access within a day |
| **Diagnostics** | Read the reports students send with the panel's **Diagnostics** link (what they run, what's changed and locked, recent errors; never passwords) |
| **Add-in** | Release a new add-in version to everyone; set the team's **approved SOLIDWORKS version** (a newer SOLIDWORKS can look but not edit or submit, so nobody upgrades the shared files by accident) |

**New add-in versions:** the installer is the team's own: it has your **Onshape API key** (FRCDesignLib) and **update code** (updates) built in, so it's never posted publicly. Bump `<Version>` in `src/JocoRobos.Cad/JocoRobos.Cad.csproj`, commit, build it with `.\scripts\Build-Installer.ps1` (with `secrets\build.env`, see [docs/DEVELOPING.md](docs/DEVELOPING.md)), and publish it on the Add-in tab with the SHA-256 the script printed. Or push a `v*` tag: with the team's secrets set in GitHub, CI builds it and stages it on the server, where you click **Release to students**.

## What's in this repository

| Folder | What it is |
|---|---|
| `src/JocoRobos.Cad/` | The SOLIDWORKS add-in (C#, .NET Framework 4.8). `Addin.cs` holds the commands, `SvnWorkspace.cs`/`SvnSubmit.cs` the version-control work (Subversion), `SubmitWindow.cs`/`SubmitCheck.cs` the Submit window and its checks, `StatusPane.cs`/`FrcLibraryPanel.cs` the panel, and `Catalog.cs` the season list. |
| `server/` | The team server: the container (`Containerfile`, `svn.conf`, `entrypoint.sh`, `compose.yaml`, `team.env.example`), the mentor page and APIs (`joco.py`), FRCDesignLib (`frcdesign.py`), lock rules (`pre-*.py`), and backups. [docs/SETUP.md](docs/SETUP.md) sets one up; [server/README.md](server/README.md) is Team 5919's own server (a Steam Deck). |
| `installer/` | Inno Setup script for the student installer. |
| `scripts/` | Windows PowerShell: build, build the installer, register a development copy. |
| `tests/Addin.Tests/` | Add-in checks that run without SOLIDWORKS. |
| `server/tests/` | Server checks: the mentor page and APIs, plus lock rules with a real SVN client. |
| `lib/solidworks/` | Where SOLIDWORKS' API files go when building without SOLIDWORKS. They're Dassault's, so they aren't in this repository ([why and how](lib/solidworks/README.md)). |
| `tools/` | Helpers: `make-icons.py` rebuilds the toolbar icons from `src/JocoRobos.Cad/Icons/source`, and the script that sorted the 2026 robot into folders. |
| `docs/` | [Set up for your team](docs/SETUP.md), [how it works](docs/HOW-IT-WORKS.md), [developer setup](docs/DEVELOPING.md), and [the original design notes](docs/history/ORIGINAL-DESIGN.md). |
| `.github/workflows/build.yml` | On every push: build and test everything and build the installer. On `v*` tags: publish a Release and stage it on Team 5919's server. |
| [`TESTING.md`](TESTING.md) | The hands-on test sheet for two people. |

The repository is public so other teams can build and run it. It contains **no passwords or keys**: the Onshape key and update code live only in each team's `secrets\build.env` (ignored by Git), its installer, its server and GitHub's encrypted secrets.

**License:** [MIT](LICENSE). SOLIDWORKS is a trademark of Dassault Systèmes; this project isn't affiliated with them.

## Status

**In daily use by Team 5919 since 1.0.0**, confirmed by the two-person release test, an uncoached student, and team use in SOLIDWORKS 2026. Fix releases anything that could lose or overwrite work, break someone else's robot, block recovery, or make Open → CAD → Submit confusing; new features come in 1.1 and later.

**Known limits (on purpose, for 1.0):**
- Only SOLIDWORKS files (parts, assemblies, drawings) are shared. Excel design tables, decals, textures and Toolbox data aren't synced; Submit doesn't check them.
- Renaming, moving or deleting team CAD is a mentor task.
- Locking an assembly doesn't lock the parts inside it.
- Locks never expire by themselves; a mentor releases abandoned ones.
- Teammates' changes can't come in while you have unsubmitted work (Submit first).
- No working offline beyond files you already locked; no branches or "experiment copies" (File History can save an older version as a separate copy to look at).
- FRCDesignLib options that take text stay at their defaults (numbers such as custom lengths work).
