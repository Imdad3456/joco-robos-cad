# How CAD Hub works (2.0)

CAD Hub is a SOLIDWORKS add-in and nothing else runs on a student's computer. It has three parts.

## FRCDesignLib parts

FRCDesignLib is a set of Onshape documents. [FRCDesignApp](https://app.frcdesign.org) publishes a catalog of them (names, groups, options, thumbnails) that anyone can read. CAD Hub:

1. **Searches the catalog** (`LocalFrc`), fetched from `app.frcdesign.org/api` and cached for an hour in `%LOCALAPPDATA%\JocoRobos.Cad\cache\frcdesign\local`. If FRCDesignApp is down, the last cached copy is used.
2. **Shows the part's options** the way FRCDesignApp does: which options apply to which choices, custom numbers with their ranges (`FrcRules`, ported from FRCDesignApp's rules and checked against them in `tests/Addin.Tests/FrcRulesTests.cs`).
3. **Names the result** from the part, its group and the chosen options, plus a fingerprint of the exact Onshape version and configuration, e.g. `Documents\CAD Hub\FRCDesignLib\Shafts\Hex Shaft (Length 7.5in).SLDPRT`. If that file exists, it's used: no internet needed.
4. **Otherwise exports it from Onshape** as Parasolid, signed with the Onshape API key built into the installer (HMAC request signing). Part studios export directly; assemblies go through Onshape's translation service and come in as one part. Every export costs Onshape API calls from the key owner's yearly allowance (2,500 a year on free and education plans; about 2 per part, up to 10 per assembly), so each computer may bring in 12 new parts a day (counted in `HKCU\Software\JOCO ROBOS\CAD`).
5. **Opens the Parasolid in SOLIDWORKS** (with 3D Interconnect off, so the part doesn't keep a link to the download), saves it as a `.SLDPRT`, deletes the download, and inserts it into the open assembly (or opens it).

`Documents\CAD Hub\FRCDesignLib\imported.txt` lists what this computer brought in, for the ⚡ marks and the "parts you've used" list.

## Modeling tools

The tools (`CadHubTools`, `ToolPage`) run in SOLIDWORKS' PropertyManager. The math (gear and sprocket profiles, pocket layout, belt lengths, hole patterns) lives in plain C# classes (`SpurGear`, `Powertrain`, `PlateLighten`, `BeltChain`, `Mounting`) that the tests check without SOLIDWORKS. Gears, sprockets, pulleys and shafts are **CAD Hub features**: SOLIDWORKS macro features whose settings are stored in the feature, so Edit Feature reopens the page with them. A part made from an assembly is saved in `Documents\CAD Hub\Stock\<kind>` under a name that spells out its numbers, so making the same gear again reuses the file.

## Updates

A team installer has an update code built in (`BuildSecrets`, filled in at build time from `secrets\build.env`). Hourly, and when SOLIDWORKS starts, CAD Hub reads `team-updates/latest.json` from the team server with that code (user `team`). It's the newest installer a mentor published on the mentor page's Add-in tab, nothing else. A newer version is offered once, then shown in the panel. Accepting downloads it, checks its SHA-256 against the published one, and starts it with Windows' permission prompt. The installer waits for SOLIDWORKS to close, installs, and reopens SOLIDWORKS. If the server can't be reached, nothing is shown and it tries again an hour later. A build without an update code never checks.

## Secrets

The installer contains the Onshape key and update code, scrambled so they don't show up as plain text, but anyone determined can recover them. That's why the team installer is handed out only to the team, and why both can be replaced: make a new key and code, put them on the server and in `secrets\build.env`, and hand out a new installer. Old installers then stop getting updates. Diagnostics reports pass through `Diagnostics.Sanitize`, which removes anything that looks like a key, password or token.
