<p align="center"><img src="docs/images/cad-hub-logo.png" alt="CAD Hub" width="220"></p>

# CAD Hub

A SOLIDWORKS add-in for FRC teams, built and used by [FRC Team 5919 (JOCO ROBOS)](https://cad.team5919.org/). It does two things:

- **FRCDesignLib in SOLIDWORKS.** Search [FRCDesignLib](https://frcdesign.org/resources/frcdesignlib/) (motors, bearings, gears, tube, gussets…), pick the size and options, and click **Insert**. The part comes from Onshape the first time this computer uses it, is saved as a normal SOLIDWORKS part, and is instant (and works offline) after that.
- **FRC modeling tools:** Spur Gear, Sprocket, Timing Pulley, Shaft, Lighten Plate, Mounting Pattern, Belt and Chain, and Gear Ratio.

Nothing to sign in to, and no server to run. (Before 2.0 CAD Hub also shared the team's robot through a server, with locks and Submit; that was removed in 2.0. See [What changed in 2.0](#what-changed-in-20).)

## For students

1. **Install:** run the `JOCO-ROBOS-CAD-Setup-x.y.z.exe` your mentor gives you. Windows warns about an unknown publisher; click **More info → Run anyway**.
2. **Start SOLIDWORKS.** The **CAD Hub tab** has the modeling tools, and the **CAD Hub panel** on the right side finds FRCDesignLib parts.
3. **Getting a part:** in the panel, type what you want ("kraken", "hex shaft", "1/2 bearing"), pick a result, set its options (custom lengths work too), and click **Insert**. With an assembly open, it goes straight into it; the **×** box next to Insert adds several at once. Otherwise the part opens on its own.
   - Parts are saved in `Documents\CAD Hub\FRCDesignLib`. **⚡** marks parts already on this computer: those are instant and work without internet.
   - Each computer can bring in 12 *new* parts a day (the team shares one Onshape allowance). ⚡ parts never count.
4. **Updates install themselves:** when a mentor publishes a new version, CAD Hub offers it (once, and then in the panel). It installs when you close SOLIDWORKS, and SOLIDWORKS reopens.

**Modeling tools** (CAD Hub tab) open in SOLIDWORKS' left side panel, remember your last settings, and need no internet:
- **Lighten Plate**: click a plate's face; pockets with ribs between its holes (close holes count as one group) and its corners, following round holes and curved edges with arcs, rounded for your router bit. ✓ cuts them as an ordinary cut and says the weight saved.
- **Spur Gear**, **Sprocket** (#25/#35), **Timing Pulley** (HTD 5 mm, GT2 3 mm, flanges) and **Shaft** (hex or round, turned ends): editable **CAD Hub features** in a part (right-click → Edit Feature to change them), with bore, hub and backlash options. With an assembly open, the part is saved in `Documents\CAD Hub\Stock` and inserted.
- **Gear Ratio**: motor, up to three stages and a wheel → ratio, output speed and robot speed.
- **Mounting Pattern**: click a face (or a round hole's edge to center on it) → motor face (NEO, NEO Vortex, Kraken X60, Falcon 500, CIM: #10 on the 2" circle with the 3/4" pilot), VersaPlanetary face, or the REV MAX / ThriftyBot 1/2" grid around a 1.125" bearing bore; turn it, preview it, ✓ cuts it.
- **Belt and Chain**: center distance for HTD/GT2 belts and #25/#35 chain as you change the numbers, or the lengths either side of a distance you want; click a dimension into its box and ✓ sets it, or a flat face or plane and ✓ draws the layout sketch (pitch circles and belt path).

**Something wrong?** Click **Diagnostics** at the bottom of the panel (or Tools → CAD Hub → Copy Diagnostics). It copies a report (no keys or passwords) to paste to whoever helps you, and saves it as a file.

## For mentors

**The team's installer** has two things built in that the public source doesn't: your **Onshape API key** (so FRCDesignLib works) and an **update code** (so updates install by themselves). Build it yourself and hand it to your team; never post it publicly. How: [docs/DEVELOPING.md](docs/DEVELOPING.md#the-teams-installer-onshape-key-and-update-code).

**Releasing a new version:** bump `<Version>` in `src/JocoRobos.Cad/JocoRobos.Cad.csproj`, commit, build the team installer (`.\scripts\Build-Installer.ps1`), and publish it on your server's mentor page (**Add-in → Upload manually** with the SHA-256 the script printed → **Publish**). Every copy with the update code is offered it within an hour.

**Updates need a server.** Team 5919's is `cad.team5919.org` (a Steam Deck). It's the `server/` folder in this repository: [docs/SETUP.md](docs/SETUP.md) sets one up. 2.0 only uses its `team-updates/` folder (behind the update code) and the mentor page's Add-in tab. Without a server, hand out each new installer yourself.

## What changed in 2.0

2.0 removed everything about sharing the robot: Open Robot, Edit, Submit, Update, locks, the bell, Robot Files, the Submit window, recovery copies, Parts List, Where Used, File History, sign-in, and the team Library. What's left works on each computer by itself.

- **Files from 1.x stay where they were.** The robot copy in `C:\JOCO-ROBOS` is untouched, but its files are read-only (that's how 1.x locked them). To keep working on them, copy the folder somewhere else and clear Read-only (right-click the folder → Properties), or open a file and **File → Save As**.
- **Locks held when someone updated stay on the server** until a mentor releases them on the mentor page (Locks tab). Nobody needs them any more, so this only matters if you keep using 1.x.
- 1.x's docs are in [docs/history](docs/history/).

## What's in this repository

| Folder | What it is |
|---|---|
| `src/JocoRobos.Cad/` | The SOLIDWORKS add-in (C#, .NET Framework 4.8). `Addin.cs` holds the commands and FRCDesignLib inserts, `LocalFrc.cs`/`FrcRules.cs` FRCDesignLib and Onshape, `FrcLibraryPanel.cs`/`CadHubPane.cs` the panel, `AddinTools.cs`/`CadHubTools.cs`/`ToolPage.cs` the modeling tools, `UpdateFeed.cs`/`Updater.cs` updates. |
| `server/` | The team server (Docker): the mentor page and the update feed. It still contains 1.x's robot sharing (Subversion, locks), which 2.0 doesn't use. |
| `installer/` | Inno Setup script for the installer. |
| `scripts/` | Windows PowerShell: build, build the installer, register a development copy. |
| `tests/Addin.Tests/` | Add-in checks that run without SOLIDWORKS. |
| `lib/solidworks/` | Where SOLIDWORKS' API files go when building without SOLIDWORKS. They're Dassault's, so they aren't in this repository ([why and how](lib/solidworks/README.md)). |
| `tools/` | Helpers: `make-icons.py` rebuilds the toolbar icons from `src/JocoRobos.Cad/Icons/source`; `deploy-server.sh` deploys `server/` to Team 5919's Deck. |
| `docs/` | [Set up a server](docs/SETUP.md), [how it works](docs/HOW-IT-WORKS.md), [developer setup](docs/DEVELOPING.md), and [history](docs/history/). |
| `.github/workflows/build.yml` | On every push: build and test everything and build the installer. |
| [`TESTING.md`](TESTING.md) | The hands-on test sheet. |

The repository is public. It contains **no keys or passwords**: the Onshape key and update code live only in each team's `secrets\build.env` (ignored by Git), its own installer, and its server.

**License:** [MIT](LICENSE). SOLIDWORKS is a trademark of Dassault Systèmes; this project isn't affiliated with them. FRCDesignLib is by FRC Design.

## Known limits

- FRCDesignLib options that take text stay at their defaults (numbers such as custom lengths work).
- FRCDesignLib assemblies come in as one part.
- New parts need internet and the team's Onshape key; parts already on the computer don't.
