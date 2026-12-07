# Test sheet: CAD Hub 2.0 (one person, about 40 minutes)

Use a Windows PC with SOLIDWORKS 2026 and **the team installer** (built with `secrets\build.env`, so it has the Onshape key and update code). Tick ☐ → ☑. If anything doesn't match "Expect", write the step and the exact message under [Problems found](#problems-found) and keep going.

## 1. Updating from 1.x

| # | Do | Expect | ✓ |
|---|---|---|---|
| 1.1 | On a computer with 1.x (signed in, robot downloaded), run the 2.0 installer, then start SOLIDWORKS | No sign-in window. The CAD Hub panel shows the FRCDesignLib search, nothing about the robot | ☐ |
| 1.2 | Look at the **CAD Hub tab** and **Tools → CAD Hub** | Tab: FRCDesignLib · Lighten Plate, Mounting Pattern · Spur Gear, Sprocket, Timing Pulley, Shaft · Belt and Chain, Gear Ratio. Menu: the same plus Install Add-in Update and Copy Diagnostics. No Open Robot, Edit, Submit, Sign In | ☐ |
| 1.3 | `C:\Program Files\JOCO ROBOS CAD` | No `SharpSvn*` files left | ☐ |
| 1.4 | `C:\JOCO-ROBOS` | Still there, untouched | ☐ |

## 2. FRCDesignLib

| # | Do | Expect | ✓ |
|---|---|---|---|
| 2.1 | Toolbar → **FRCDesignLib** | The panel opens with the cursor in the search box | ☐ |
| 2.2 | With nothing open: search "hex shaft", pick one, Length 7.5 → **Insert** | "Getting … from FRCDesignLib (first time only)", then it opens; the file is in `Documents\CAD Hub\FRCDesignLib\…` with "Length 7.5in" in its name | ☐ |
| 2.3 | New assembly (saved anywhere) → insert the same shaft and length with **×** 3 | Three copies inserted at once (no "Getting…"); the search result shows ⚡ "on this computer" | ☐ |
| 2.4 | Clear the search box | "⚡ Parts you've used on this computer", with the shaft | ☐ |
| 2.5 | Insert a FRCDesignLib *assembly* (a Kraken X60) into the assembly | It comes in as one part after a short wait | ☐ |
| 2.6 | Type 40 in a length box whose maximum is 36 → Insert | Says the allowed range next to the box; nothing downloaded | ☐ |
| 2.7 | Turn Wi-Fi off. Search "hex shaft" | The search still works from the cached catalog; inserting the 7.5" shaft again works. A size never used says it can't reach Onshape, in plain words | ☐ |
| 2.8 | **Open the parts folder** link | Explorer opens `Documents\CAD Hub\FRCDesignLib` | ☐ |

## 3. Modeling tools

| # | Do | Expect | ✓ |
|---|---|---|---|
| 3.1 | New part → **Spur Gear** → 36T, 20 DP, 1/2" hex → ✓ | "CAD Hub Spur Gear1" in the tree; right-click → Edit Feature reopens the page with the same values | ☐ |
| 3.2 | In an assembly: **Spur Gear** → ✓ | The gear is saved in `Documents\CAD Hub\Stock\Gears` and inserted. Do it again with the same numbers: the same file is reused | ☐ |
| 3.3 | New part → **Sprocket**: #35, 22T, 1/2" hex → ✓ | "CAD Hub Sprocket1"; each roller seat wraps the roller, teeth reach 2.83" across; Edit Feature reopens it | ☐ |
| 3.4 | New part → **Timing Pulley**: HTD 5 mm, 24T, flanges both sides → ✓ | A pulley with flanges; the result line said 1.5" pitch diameter | ☐ |
| 3.5 | New part → **Shaft**: 1/2" hex, 6", turned both ends to 0.5 for 0.5 → ✓ | A hex shaft with round ends | ☐ |
| 3.6 | Spur Gear → Advanced: hub 1", length 0.25 → ✓ | The hub is on the back, with the same bore | ☐ |
| 3.7 | **Gear Ratio**: NEO Vortex, 12:60, 18:36, 4" wheel | "Ratio 10:1 → 678 rpm … 11.8 ft/s" | ☐ |
| 3.8 | **Belt and Chain**: HTD, 18T/36T, 100T → click a plate face → ✓ | A sketch "HTD 5mm 18T-36T 100T layout": two construction pitch circles with the center distance dimensioned, and the belt path | ☐ |
| 3.9 | Open a sketch with a center distance → **Belt and Chain** → click the dimension into the box → ✓ | The dimension is set | ☐ |
| 3.10 | A plate part → **Lighten Plate** → click its face | The result line says how many pockets and how much is removed, and changes as you change Pocket size. ✓ cuts them: arcs around round holes and curved edges | ☐ |
| 3.11 | **Mounting Pattern** → click the plate where a NEO goes → Motor face, 4 holes → turn 45 → ✓ | Preview pins on a 2" circle and the center, turning with the angle; the cut matches. A NEO from FRCDesignLib lines up with it | ☐ |
| 3.12 | Click an existing 1.125" hole's edge → 1/2" grid, 2" square | 20 holes on the grid around it, none breaking into the hole | ☐ |
| 3.13 | Open a 1.x robot part from `C:\JOCO-ROBOS` → Lighten Plate | Says it's read-only and to Save As a copy | ☐ |
| 3.14 | Open a part with a "CAD Hub Bearing Hole" from an earlier version | It still rebuilds | ☐ |

## 4. Updates and Diagnostics

| # | Do | Expect | ✓ |
|---|---|---|---|
| 4.1 | Publish a newer team installer on the mentor page (Add-in → Upload manually → Publish). Restart SOLIDWORKS | Offered once ("CAD Hub x is available…"); **No** leaves "CAD Hub x is available." and **Install update** in the panel | ☐ |
| 4.2 | **Install update** → Yes, then close SOLIDWORKS | It installs and SOLIDWORKS reopens with the new version in the panel's footer | ☐ |
| 4.3 | Tools → CAD Hub → **Install Add-in Update** | "CAD Hub x is the newest version." | ☐ |
| 4.4 | Panel → **Diagnostics** | "✓ Diagnostics copied"; Explorer shows the file. It says "Onshape key built in: yes" and "Automatic updates: yes", and contains no key or code | ☐ |

## Problems found

| Step | What happened (exact message) |
|---|---|
| | |
