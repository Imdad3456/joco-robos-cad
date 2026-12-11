# Test sheet: CAD Hub 2.1 (the team robot is optional again)

Do part A first on one computer with the 2.1 team installer. The rest of this file is the 1.x release sheet: run its sections that matter if you changed the team robot.

## A. 2.1: optional team robot (one person, about 20 minutes)

| # | Do | Expect | ✓ |
|---|---|---|---|
| A.1 | On a 2.0 computer that **never** signed in, install 2.1, start SOLIDWORKS | No sign-in window. The panel opens on the **Library** tab. The Robot tab says "Team robot: not set up (optional)" with a **Set up team robot** button | ☐ |
| A.2 | FRCDesignLib: insert a 7.5" hex shaft; Spur Gear in a new part | Both work as in 2.0, nothing about signing in | ☐ |
| A.3 | In a saved assembly: **Spur Gear** → ✓ | The gear is saved in `Documents\CAD Hub\Stock\Gears` and inserted; no sign-in | ☐ |
| A.4 | Tools → CAD Hub → **Submit** | "That's part of the team robot, which isn't set up…" Yes/No. **No**: nothing else happens | ☐ |
| A.5 | Panel → **Set up team robot** | Asks for the server, then Discord sign-in in the browser, then downloads and opens the robot. The button becomes **Open Robot** | ☐ |
| A.6 | Edit a robot part, save, Submit | Works as in 1.17 | ☐ |
| A.7 | In the robot's assembly: **Spur Gear** → ✓ | Saved into `90_COTS\Stock\Gears` in the robot and inserted (goes with the next Submit) | ☐ |
| A.8 | Tools → CAD Hub → **Stop Using Team Robot** → Yes | The panel goes back to "not set up (optional)"; FRCDesignLib and the tools still work | ☐ |
| A.9 | A computer that was signed in under 1.x, then updated to 2.0, then 2.1 | Still signed in: Open Robot updates `C:\JOCO-ROBOS` and opens the robot without asking anything | ☐ |
| A.10 | `C:\Program Files\JOCO ROBOS CAD` | `SharpSvn*` files are back | ☐ |

---

# 1.x sheet: the 1.0 release gate (two people about 1 hour, a 20-minute uncoached student, then a one-week pilot)

**A** = mentor (Imdad). **B** = a teammate on their own Windows PC with SOLIDWORKS 2026. **Both** = each of you on your own computer.

Already confirmed in real use, so not repeated here: installing and automatic add-in updates, signing in, Open Robot, Edit/Release Edit, Submit and the Submit window, FRCDesignLib inserts (including custom lengths), inserting into the right assembly, and Upgrade Robot Files.

This sheet covers what's **new since 0.13** and the **safety paths nobody has needed yet**. Everything runs in **2099-Robot, a disposable full copy of the 2026 robot** (same files and history, no locks), so nothing you do can touch the real robot, and the copy is removed at the end. Tick ☐ → ☑. If anything doesn't match "Expect", write the step and the exact message under [Problems found](#problems-found) and keep going. **Freeze features while testing**: only fix what this sheet finds.

---

## 0. Before you start (A)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 0.1 | A | https://cad.team5919.org/admin → **Add-in** → **Release to students** for the newest version. Both: install it when SOLIDWORKS offers it | The panel header shows the same version on both computers | ☐ |
| 0.2 | A | Create the test season (ask Claude, or on the Linux PC: `ssh deck@100.97.7.84 podman exec -u www-data joco-svn python3 /opt/joco/joco.py test-season create 2099-Robot 2026-Robot`) | "Created 2099-Robot as a copy of 2026-Robot … without locks" | ☐ |
| 0.3 | Both | Close all documents → **Tools → CAD Hub → Choose Robot** → **2099-Robot** → **Open Robot** | It downloads the copy (a few minutes) and opens it; the panel header says 2099-Robot. Every file named below is in `C:\JOCO-ROBOS\2099-Robot` | ☐ |

## 1. New account (a third person, or B on a spare Windows user)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 1.0a | New student | Start SOLIDWORKS (this Windows user never used JOCO) | **Team Server** asks which server. Type `cad.team5919.orgg` → Continue: "Couldn't reach…"; type `example.com`: "isn't a CAD Hub server"; type `cad.team5919.org`: **Sign in to CAD Hub** | ☐ |
| 1.0b | A | On your own (already set-up) PC, after installing this version | Never asked for a server. The first CAD Hub command asks once: "CAD Hub now signs in with Discord"; Cancel keeps working with the old sign-in until SOLIDWORKS restarts | ☐ |
| 1.1 | New student (in the Discord server) | **Sign in with Discord** | The browser opens Discord; approve. Browser: "You're signed in to CAD Hub as <your Discord username>". SOLIDWORKS: the window closes by itself, "You're signed in as …", then Open Robot starts | ☐ |
| 1.2 | Someone not in the Discord server | **Sign in with Discord** and approve | Browser and the sign-in window: "… isn't in JoCo RoBos. Join it …"; nothing saved | ☐ |
| 1.3 | New student | **Sign in with Discord**, then **Cancel** in Discord (or close the browser tab) | "Sign-in was cancelled in Discord" (or, after 10 minutes, "took too long"); **Sign in with Discord** works again | ☐ |
| 1.4 | New student, second computer | Sign in with Discord there too | Same username; the first computer still works | ☐ |
| 1.5 | A | Mentor page (signed out): **Sign in with Discord** | The mentor page opens; your name and **Sign out** at the top right | ☐ |
| 1.6 | A | **Accounts** → the student → **Sign out everywhere** | The student's next CAD Hub command: "didn't accept your sign-in"; **Sign In** with Discord again works | ☐ |
| 1.7 | A | **Accounts** → **Delete** the test student (no locks) | Deleted | ☐ |

## 2. The panel does the work

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 2.1 | Both | Close all documents | Panel: "✓ Up to date" and only **Open Robot** | ☐ |
| 2.2 | Both | **Open Robot**, then open `80_Unsorted\Part1test.SLDPRT` (A) or `80_Unsorted\18ish.SLDPRT` (B) | The open-file row: "Part1test · Free to edit · **Edit**" (hover explains); the file is selected in Robot Files | ☐ |
| 2.3 | Both | Wait 10 seconds, then change a dimension **without** clicking Edit | No question. The row says "✎ Editing · unsaved" (locked by itself); **My work** says "1 unsaved"; your change is still there | ☐ |
| 2.4 | Both | Save | **My work** says "1 ready" with **Submit 1** on the same line | ☐ |
| 2.5 | Both | Open your assembly (A: `50_Electrical\battery holder`, B: `motor cover asssewmbly`) read-only and drag a component | Assemblies still ask "Lock it for editing now?" → **No**. Close it without saving | ☐ |
| 2.5b | Both | Open your assembly read-only, change a mate right away (first 5 seconds), and click **No** if asked to lock. Then Submit something else | The panel keeps warning about the unsaved assembly changes; you can't easily forget them (write down anything that felt too quiet) | ☐ |
| 2.6 | Both | Close the part from 2.3 (it stays yours: it has a saved change). Open `80_Unsorted\id2_1.SLDPRT`, click **Edit**, change nothing, close it | id2_1 leaves **My work** within a few seconds (unchanged → given back); the part from 2.3 is still there | ☐ |
| 2.7 | Both | A: Edit a part and keep it. B: look at Robot Files | B sees A's part as "🔒 *name* · A" (A's username after the name, readable without hovering); its folder shows 🔒1 while collapsed. Hover: "A is editing this since …" | ☐ |
| 2.8 | B | Right-click A's part in Robot Files | **Ask A for it** is in the menu (not for free files). Click it: "✓ Asked A…". A's header shows the bell with **1**, and **My work** shows "✋ B is waiting for …" even when collapsed; both stay (they don't disappear after 15 seconds), and nothing pops up over A's modeling | ☐ |
| 2.9 | A | Click the bell → **Not yet** on that row | The row goes; the bell disappears when nothing is left. (The **Not yet** on My work answers every request at once) | ☐ |
| 2.9b | B | After A submits the part (2.4–2.5 style) | B's bell shows "✓ *part* is free now (A gave it back)" with **Open** and **×**, until B clicks one; it goes by itself if someone else locks the part first | ☐ |
| 2.10 | A | Submit a change to a part B has open read-only | Within 3 minutes (or ↻), B's sync line says "⬇ 1 update waiting" (or "Getting…" with nothing open; hover lists it); the part shows "⬇ *name* · newer from A" in Robot Files; with it open, the row says "⬇ Newer version from A" | ☐ |
| 2.11 | Both | Lock 2 parts with Edit and change nothing | **My work** says "2 unchanged"; expanded, it lists both and offers **Give back 2 unchanged**; clicking it releases both | ☐ |
| 2.12 | Both | Switch between open documents (Ctrl+Tab) | The open-file row and the Robot Files selection follow the active document; the tree doesn't jump while you're typing in its search box | ☐ |
| 2.14 | Both | Click **▸ My work**, restart SOLIDWORKS | It stays expanded (and collapsed after collapsing it). With a teammate's request, the ✋ line shows either way | ☐ |
| 2.15 | Both | Right-click the open file in Robot Files | **File History** and **Where Used** are there (the History link left the panel) | ☐ |
| 2.16 | Both | Look at the panel with a monochrome / grayscale filter (Windows Settings → Accessibility → Color filters) | Every state still reads: ✓ ⬇ ⚠ ✎ ● ✋ icons and words, never color alone | ☐ |
| 2.17 | Both | Select a file in Robot Files, then widen and narrow the pane | No leftover text next to the selected row (seen faintly in the test harness) | ☐ |
| 2.18 | Both | Make the pane 250 px wide. Select a long-named file in Robot Files | Under the tree: its full name, folder, who has it, and Open · Ask *owner* (when someone else has it) · History · Where used. Hovering any shortened name shows it in full. With My work expanded in a short pane, the strip steps aside so the tree keeps its rows | ☐ |
| 2.19 | Both | Open an assembly; click one component (graphics area or FeatureManager tree) that a teammate is editing; then a free one; then click empty space | The row becomes "*Part* (selected) · Locked by *owner* · Ask *owner*", then "Free to edit · Edit" (Edit locks that part, as before), then back to the assembly. The tree selects the component. The assembly title gets no `*` and nothing in its tree changes; selecting stays instant on the full robot | ☐ |
| 2.20 | Both | Select two different components, then a virtual (^) component | The row stays on the assembly (Edit and Ask need one robot file) | ☐ |
| 2.21 | A | Edit a part, add a feature that fails to rebuild (e.g. a fillet too big), Save | Its My work row shows "⚠ 1 rebuild problem" (hover: what to do), and collapsed My work starts "⚠ 1 to check". Submit still works (its window warns as before). Fix it and Save: the warning goes | ☐ |
| 2.22 | A | Edit an assembly, delete one of its part files in Explorer, reopen it, Save | "⚠ 1 missing file" on its row, naming the file on hover. Saving doesn't get slower on the full robot (errors.log has no "slow: health check" over 2 s) | ☐ |
| 2.23 | Both | Open a free part (read-only). Change a dimension by double-clicking it, then press **Ctrl+S** on the keyboard | No Save As window. The panel briefly shows locking, then "✓ Saved 1 file (locked *part* for you)". The robot's file has the change; the title has no `*`. (docs/EDITING.md) | ☐ |
| 2.24 | Both | Open another free part; right-click a feature → **Edit Feature** (or Edit Sketch); change it; click the toolbar **Save** button | As soon as the editor opens: "✎ Locked *part* for you" (no window, the editor stays open). Save saves the original | ☐ |
| 2.25 | B | Open a part A is editing; change it; Ctrl+S | No Save As window: "Saved 0 files · 1 not saved: A is editing it…", still open with the change; a warning once when you first changed it | ☐ |
| 2.26 | Both | Open the robot assembly, Ctrl+Q (rebuild everything), then **Save All** | Nothing gets locked, no SOLIDWORKS read-only window; files only rebuilt are listed as left unsaved in the panel line | ☐ |
| 2.27 | Both | In the robot assembly, Edit Part on a free component, change it, Ctrl+S in the assembly window | The component is locked and saved; CAD Hub asks once whether to lock the assembly (No leaves it as is); no read-only window. Write down what SOLIDWORKS says when Edit Part starts on a read-only component | ☐ |
| 2.28 | Both | With a changed team part open: **File → Save As** | CAD Hub's Save As: save the team's file / experimental copy / new team part. Experimental copy: lands in `C:\JOCO-ROBOS\Experiments` as "*part* (experiment)"; the window stays the team's part; the panel says "Experimental copy" when you open it | ☐ |
| 2.29 | Both | **File → Save As → Create a new team part**, a name another robot file already has; then a new name, ticking **Use it in** *assembly* | The used name is refused (saying where it is). The new name creates the part (● new in My work); the assembly is locked and uses it after you save it; without the tick the assembly is unchanged | ☐ |
| 2.30 | Both | Turn Wi-Fi off, change a free part, Ctrl+S; Wi-Fi on, Ctrl+S | First: "not saved: Can't reach the team server…", still open with the change, nothing written. Second: locked and saved, with the change | ☐ |
| 2.13 | Both | Make the task pane narrow, then wide | Nothing is cut off on the right; long file names shorten (…) before the owner's name does | ☐ |

## 3. Library tab

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3.1 | A | Mentor page → **Library** → upload a small part you'd want in the team Library anyway (the Library is shared, not part of the test season) | Uploaded | ☐ |
| 3.2 | A | SOLIDWORKS toolbar → **Library** | The panel jumps to the Library tab with the cursor in the search box | ☐ |
| 3.3 | A | Search the bracket's name | It's listed first, marked "Team Library", then FRCDesignLib results | ☐ |
| 3.4 | A | With **no document open**, pick it → **Insert** | It opens by itself; the panel says it's in your robot (90_COTS). Close it | ☐ |
| 3.5 | B | Download any vendor `.SLDPRT` (McMaster) → Library tab → **Import a downloaded CAD file…**, with your assembly being edited | Copied into `90_COTS\Imported\…` and inserted into the assembly | ☐ |
| 3.6 | Both | **Submit** everything so far (comment "TEST"); uncheck A's bracket copy if you don't want it | "✓ Submitted N files (#…)" in the panel | ☐ |

## 3b. Robot Files (Robot tab)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3b.1 | Both | Robot tab, below the status: **ROBOT FILES** | The robot's top folders (00_Master, 10_Drivetrain…). On a computer without the robot: "Open Robot to download the robot files." | ☐ |
| 3b.2 | Both | Expand `30_Shooter` (or any folder), double-click a part, an assembly, and a drawing | Each opens in SOLIDWORKS, read-only as usual; nothing gets locked by opening. Double-clicking one that's already open just switches to it | ☐ |
| 3b.3 | Both | Type `motor` in the search box | Matching files from anywhere in the robot appear within a moment, each with its folder; double-click one to open it | ☐ |
| 3b.4 | A | **Edit** a part. B: wait for the status check (or **Check now**) | A sees ✎ on that file; B sees 🔒 with "imdad is editing this since …" in the tooltip | ☐ |
| 3b.5 | Both | Save a new part into `80_Unsorted` | It appears with ● within a few seconds | ☐ |
| 3b.6 | Both | **Choose Robot** → another season and back | The list switches with it; it never shows the other season's files | ☐ |
| 3b.7 | A | Full robot: open and close folders quickly, and type in search while rotating the model | SOLIDWORKS never hitches | ☐ |
| 3b.8 | Both | Look at the Robot tab with nothing open, then with a part open, then after changing and saving it | Nothing open: robot name and ✓ status on one line, then the files. A part open: a light card with its name, status and Edit appears above ROBOT FILES. Saved changes: Submit appears in that card. Close the part: the card goes away | ☐ |
| 3b.9 | Both | Look at the file tree, then type `frame` | Folder, part, assembly and drawing icons; roomy rows; no heavy border. Results start with "Search results for "frame"", each with its folder in grey. **Esc** clears the search; **↻** (tooltip "Refresh robot files") reloads | ☐ |
| 3b.10 | Both | Footer at the bottom of the Robot tab | **Check now · Diagnostics** on the left, the version on the right; both links work | ☐ |

## 3c. Parts list

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3c.1 | A | Open the robot → **Tools → CAD Hub → Parts List** | A spreadsheet opens: Buy lines by vendor (AndyMark, WCP, REV…) with part numbers, then Make lines; a flash with the counts. Suppressed parts aren't in it; a COTS gearbox is one line | ☐ |
| 3c.2 | A | Mentor page → **Parts** | The same list, sent by A, with **Download spreadsheet** | ☐ |
| 3c.3 | A | Add two of any COTS part to the robot, save, **Parts List** again, reload **Parts** | That part shows **+2** (or **new**) | ☐ |
| 3c.4 | A | In the Parts List window, double-click a line | SOLIDWORKS selects every copy of that part in the assembly | ☐ |
| 3c.5 | A | Copy a COTS part's file to `Collar (1).SLDPRT`, use it in the robot, **Parts List** | "⚠ Possible duplicates" lists both files | ☐ |
| 3c.6 | A | Robot Files → right-click a part → **Where Used…** (first time on the full robot: note how long) | Its assemblies, nearest first, up to Robot.SLDASM; double-click opens one. A second time is near-instant | ☐ |
| 3c.7 | A | **Tools → CAD Hub → Check This Computer** | "✓ Healthy" with each check listed. Then delete a part in Explorer and run it again: "deleted on this computer" with what to do | ☐ |
| 3c.8 | A | After an afternoon of normal work: **Diagnostics** | "How long things took this session" lists status checks, Submit, Parts List, Where Used, Library search | ☐ |

## 3d. Modeling tools

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3d.1 | A | Library tab with nothing typed | "⚡ The team's most-used parts" with the FRCDesignLib parts the team has used; searching shows ⚡ on those, first | ☐ |
| 3d.6 | A | Open a sketch with a center distance → **Belt and Chain** | Side panel: belt/chain, teeth, length; the center distance updates as you type. Click the center dimension into the box → ✓ sets it | ☐ |
| 3d.7 | A | A plate part (Edit it) → **Lighten Plate** → click its face | Side panel; the result line says how many pockets and how much is removed, and changes as you change Pocket size. ✓ cuts them: arcs around round holes and curved edges, clusters solid, no long slot along an edge lined with holes, no big open areas | ☐ |

## 3e. CAD Hub tab

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3e.1 | A | Restart SOLIDWORKS after updating | The **CAD Hub** tab: Lighten Plate · Spur Gear, Sprocket, Timing Pulley, Shaft · Belt and Chain, Gear Ratio (no Sign In, Bearing Hole or Hole Pattern on it). Open Robot / Edit / Submit are in the panel and Tools menu | ☐ |
| 3e.2 | A | New part → **Spur Gear** → 36T, 20 DP, 1/2" hex → ✓ | "CAD Hub Spur Gear1" in the tree; right-click → Edit Feature reopens the page with the same values | ☐ |
| 3e.3 | A | In an assembly: **Spur Gear** | The gear part is made in `90_COTS/Stock/Gears` and inserted; it's in your next Submit | ☐ |
| 3e.5 | A | New part → **Sprocket**: #35, 22T, 1/2" hex → ✓ | "CAD Hub Sprocket1"; each roller seat wraps the roller, teeth reach 2.83" across; Edit Feature reopens it | ☐ |
| 3e.6 | A | New part → **Timing Pulley**: HTD 5 mm, 24T, flanges both sides → ✓ | A pulley with flanges; the result line said 1.5" pitch diameter | ☐ |
| 3e.7 | A | New part → **Shaft**: 1/2" hex, 6", turned both ends to 0.5 for 0.5 → ✓ | A hex shaft with round ends | ☐ |
| 3e.9 | A | In an assembly → **Sprocket** → ✓ | A new part opens with the side panel; on ✓ it's saved in `90_COTS/Stock/Sprockets` and inserted into the assembly | ☐ |
| 3e.10 | A | **Gear Ratio**: NEO Vortex, 12:60, 18:36, 4" wheel | "Ratio 10:1 → 678 rpm … 11.8 ft/s" | ☐ |
| 3e.11 | A | **Belt and Chain**: HTD, 18T/36T, 100T → click a plate face → ✓ | A sketch "HTD 5mm 18T-36T 100T layout": two construction pitch circles with the center distance dimensioned, and the belt path | ☐ |
| 3e.12 | A | Spur Gear → Advanced: hub 1", length 0.25 → ✓ | The hub is on the back, with the same bore | ☐ |
| 3e.4 | A | Open a part with a "CAD Hub Bearing Hole" from an earlier version | It still rebuilds (the tool was removed, not the feature) | ☐ |

## 4. Together: nobody overwrites anybody

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 4.1 | A | Open `ABS_MotorCover_v2` → **Edit** | "✎ You're editing" | ☐ |
| 4.2 | B | Open `ABS_MotorCover_v2` | "🔒 imdad is editing this. You can still look, measure, and reference it", and no Edit button | ☐ |
| 4.2b | B | In the panel card, click **Ask imdad for it** | "✓ Asked imdad…"; the card now says you asked. A: within 3 min (or **Check now**) "✋ B is waiting for ABS_MotorCover_v2" in A's panel | ☐ |
| 4.3 | B | Change something in it anyway | A warning right away that imdad is editing it. Close without saving | ☐ |
| 4.4 | A | Change it, save, **Submit** | Submitted | ☐ |
| 4.4b | B | After A's Submit, wait up to 3 min (or **Check now**) | "✓ ABS_MotorCover_v2 is free now… Open it and click Edit." A's panel no longer shows the request | ☐ |
| 4.4c | A | Web mentor page → **Seasons** → **Who's working** | A and B with "online", their robot "up to date" (or "N submits behind"), and what each is editing | ☐ |
| 4.5 | B | Keep `Robot.SLDASM`, a sub-assembly and a part open in their own windows, part active. Wait up to 3 min (or **Check now**) | "⬇ 1 update waiting", "Close the robot's files to get them.", **Close & Update** on the same line; A's comment on hover | ☐ |
| 4.6 | B | **Close & Update** | All three close, update, and reopen, with the part active again; "✓ Up to date" | ☐ |
| 4.7 | A | Close **all** documents. B: change and **Submit** any small file | Within 3 min A's panel says "Getting 1 new change…" then "✓ Got 1 new change", with no clicks | ☐ |
| 4.8 | B | **Edit** `TPU_MotorCover_v2`, change it, save, don't Submit | | ☐ |
| 4.9 | A | Web **Locks**: B's `TPU_MotorCover_v2` shows since when. Click **Release** without ticking "they're done", then tick it and **Release**. Then **Edit** it in SOLIDWORKS | First refused ("Tick the box first"), then released; A holds it | ☐ |
| 4.10 | B | **Submit** | A yellow note that TPU_MotorCover_v2 can't be submitted because imdad is editing it; nothing else blocked. **Cancel** | ☐ |
| 4.11 | B | Close it → **Tools → Set Aside My Changes** → check it → Set aside | A copy in `C:\JOCO-ROBOS\Set Aside\…`; the team's version is back. A: **Tools → Release Edit** it | ☐ |
| 4.11b | B | Open `ABS_MotorCover_v2` → Tools → **File History** | A's submits with time and comment. Pick an older one → **Save this version as a copy…** → Desktop | A copy named "… (version N)" on the Desktop; saving it into `C:\JOCO-ROBOS` is refused | ☐ |
| 4.12 | Both | Close documents. In Explorer delete `80_Unsorted\pvc1intube.SLDPRT` → **Tools → Restore Deleted Files** | Listed → Restore → back | ☐ |

## 5. When things go wrong

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 5.1 | B | Change and save a part you're editing. Turn Wi-Fi off → **Submit** | The window says it didn't complete; edits and locks are kept | ☐ |
| 5.2 | B | Wi-Fi on → **Submit** again | Submitted. A: **Seasons** → Recent submits shows it **once** | ☐ |
| 5.2e | B | Change and save a part, click **Submit** in the window, and while it says "Submitting…" turn Wi-Fi off. Wait | Within about 2 minutes: "The team server stopped responding…", and every other CAD Hub command works again. Wi-Fi on → **Submit** again: it says whether the first one reached the team, then submits; Recent submits shows it **once** | ☐ |
| 5.2f | B | Change and save a part, click **Submit**, and click **Stop** (beside the status) while it says "Checking your changes…" or "Submitting…" | "You clicked Stop." in the window; edits and locks are kept; other commands work. **Submit** again → submitted once | ☐ |
| 5.2b | B | Change and save a part. Click **Submit** in the window, and the moment it says "Submitting…" end SOLIDWORKS in Task Manager. Restart | The panel says "An earlier Submit was interrupted" with a **Submit** button → it explains whether it reached the team; nothing is lost or sent twice | ☐ |
| 5.2d | B | Change and save a part, open **Submit**, type a comment, click **Submit**, and while it says "Checking file references…" close the window with **X** | The window closes. A: **Seasons** → Recent submits in 2099-Robot shows **nothing new** (closing never commits). B: Submit again normally → submitted once | ☐ |
| 5.2c | B | Edit an assembly, insert a part from a USB stick or Desktop, save it, then delete or rename that original file in Explorer → **Submit** | "…uses a file that isn't on this computer", naming it; Submit is off until you fix it or click **Submit anyway** | ☐ |
| 5.3 | A | **Edit** a part, then end SOLIDWORKS in Task Manager. Restart | Still yours; the panel's "Give back the ones I didn't change" releases it | ☐ |
| 5.4 | Both | Save a change without submitting, then close SOLIDWORKS | Asks once "Submit now before exiting?" → **No** closes normally | ☐ |
| 5.4b | A | Sign in as the same account on a second computer (or a second Windows user). Submit a small change on computer 1 | Computer 2's panel shows "⬇ 1 update…" (hover: from "you (another computer)"), and gets it | ☐ |
| 5.4c | A | Mentor page → **Add-in** → set the team SOLIDWORKS version to `2025` → Save. In SOLIDWORKS, **Check now**, then try **Edit** on a part | Red panel note "This computer has SOLIDWORKS 2026, but the team uses 2025…"; Edit refuses. Set it back to `2026`: editing works again | ☐ |
| 5.4d | A | Publish a new add-in as **required** while B has a saved, unsubmitted change | B can still **Submit** it; new Edits ask to install the update first | ☐ |
| 5.4e | Both | Panel → **Diagnostics**, then paste into Notepad. A: mentor page → **Diagnostics** → View | "Sent to your mentors"; the same report on the mentor page and in Notepad: versions, account name, robot state, recent errors; no password, no setup code | ☐ |
| 5.5 | Both | Wi-Fi off, then look at the panel and try **Edit** | "Can't reach the server" with a reason; nothing becomes writable. Wi-Fi back on | ☐ |

| 5.9 | A | Make a new part in a **new folder**, Submit with the network off (it fails), turn the network on, Submit again | The second Submit succeeds (new folders marked by the failed try are included); Open Robot / Update work afterwards | ☐ |

## 5b. Recovery copies (1.14)

Copies go to `%LOCALAPPDATA%\JocoRobos.Cad\Recovery\<Season>\<time>\<path in robot>`. Paste that path in Explorer to watch them appear.

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 5b.1 | A | **Edit** a part, change it (don't save), keep working for 5 minutes, then leave the mouse and keyboard alone for 30 s | A copy of the part appears under Recovery. SOLIDWORKS doesn't pause while you're moving the mouse; the part is still unsaved (title has `*`) and the panel doesn't count it as saved | ☐ |
| 5b.2 | A | Leave SOLIDWORKS alone 10 more minutes | No new copy (nothing changed since the last one) | ☐ |
| 5b.3 | A | Open a sketch on the part, change it, pause 30 s after 5 minutes. Then do the same with an Extrude PropertyManager open, then with a CAD Hub side panel (Spur Gear) open | No copy while the sketch, the PropertyManager, or the side panel is open; one appears after you close it and pause again. The sketch/feature isn't closed or changed by CAD Hub | ☐ |
| 5b.4 | A | Edit the robot assembly, move a component, pause after 5 minutes. Also edit a part **in context** (Edit Part inside the assembly) | Assembly copy appears; nothing is copied while you're editing a part inside the assembly | ☐ |
| 5b.5 | A | Change a part you **haven't** clicked Edit on (read-only) and pause | No copy (only files you're editing) | ☐ |
| 5b.5b | A | After a copy is taken (5b.1), look next to it in the Recovery folder | A `.base` file beside each copy (which saved version it was made from) | ☐ |
| 5b.6 | A | With an unsaved change copied (5b.1), end SOLIDWORKS in Task Manager. Restart | No window pops up. A few seconds after start the panel's sync line says "⚠ Recovered work: 1 file" with **Review**; updates wait meanwhile. The part's lock is still yours | ☐ |
| 5b.7 | A | **Review** → **Preview** | Opens read-only as "*Part* (recovered *time*)" (not the robot file's name), from outside the robot, with your unsaved change in it. The robot file isn't touched. For an assembly: first a note that it uses the robot's current parts | ☐ |
| 5b.8 | A | Close the preview. **Restore** while the part is open | Refused: "Close *Part* in SOLIDWORKS first…" | ☐ |
| 5b.9 | A | Close the part, **Restore** | Asks to confirm (default **No**) and says where the current file will be kept. **Yes**: "✓ Restored …"; open the part: your change is there; the old version is in `C:\JOCO-ROBOS\Set Aside\<time>\…`; Save → Submit works as usual | ☐ |
| 5b.10 | A | Repeat 5b.6, but before restoring have a mentor release your lock (mentor page → Locks) and B Edit the part. **Restore** | Refused: "B is editing *Part* now…"; **Save a copy** puts it on the Desktop as "*Part* (recovered *time*)" and refuses the robot folder | ☐ |
| 5b.11 | A | Recover a copy, then Save the robot part normally, then open **Recovery Copies** | That part isn't listed (its copy is older than what's saved, compared by content); the window says how many such files it left out | ☐ |
| 5b.11b | A | In Review, look at a row for a file a teammate now holds (5b.10) | **Restore** is greyed out and the row says why; **Save a copy** works. A row that can be restored still checks with the server when clicked | ☐ |
| 5b.12 | A | **Done** | The sync line goes back to normal; updates come in again | ☐ |
| 5b.13 | A | Close SOLIDWORKS normally (Don't Save), restart | No recovered-work line | ☐ |
| 5b.14 | Both | Tools → CAD Hub → **Recovery Copies**; then panel → **Diagnostics** | The same Review window for any copy newer than its file (or says there's nothing to recover). Diagnostics has a "Recovery copies" line | ☐ |
| 5b.15 | A | On a big assembly, note how long SOLIDWORKS pauses when a copy is taken (errors.log has "slow: recovery copies" over 5 s) | A pause only when idle; if copies are slow, they're spaced further apart | ☐ |

## 6. Timing on the real robot (A)

Write the times down; anything that makes SOLIDWORKS look stuck for more than a few seconds is a 1.0 bug. Slow operations are also logged automatically (see Copy Diagnostics).

| # | Do | Seconds |
|---|---|---|
| 6.1 | **Open Robot** with everything closed (already downloaded) | |
| 6.2 | Click **Edit** on a part | |
| 6.3 | **Submit** with 3 changed files: from click until "✓ Ready to submit" | |
| 6.4 | **Close & Update** with Robot.SLDASM open | |
| 6.5 | Library tab: type `kraken` until results appear; insert one already in the Library | |
| 6.6 | Switch between two open documents: does the panel update instantly? | |
| 6.7 | **Edit** `00_Master\Robot.SLDASM`, move one component, save → **Submit**: seconds of "Checking file references" | |
| 6.8 | During 6.7, click in SOLIDWORKS (rotate the model): does it respond, or freeze? | yes / no |

## 7. Uncoached student (a teammate who hasn't seen JOCO)

Give them only the installer link and one sentence: "Install this, then use SOLIDWORKS as usual; the JOCO panel on the right tells you what to do." Then **don't explain anything**. Watch and write down every moment they ask "what do I click?", hesitate, or misunderstand something: each one is a 1.0 bug. Don't redesign things they understood.

| # | They should | Where they got stuck (write it down) | ✓ |
|---|---|---|---|
| 7.1 | Install, start SOLIDWORKS, ask for an account (you give the code when they ask) | | ☐ |
| 7.2 | Open the robot | | ☐ |
| 7.3 | Change one part in `80_Unsorted` | | ☐ |
| 7.4 | Add a part from the Library tab (FRCDesignLib or team Library) | | ☐ |
| 7.5 | Save and Submit | | ☐ |
| 7.6 | Open a file you're editing (A: **Edit** it first) and try to change it | | ☐ |
| 7.7 | Recover from one problem you set up on purpose (for example: you delete a file they need, or turn off their Wi-Fi during Submit) | | ☐ |

## 8. Finish (A)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 8.1 | A | Web **Seasons** → Recent submits → **Undo…** on the **newest** 2099-Robot submit → **Undo** | "Undid … as new revision". B: close documents; the automatic update brings the undone version back | ☐ |
| 8.2 | Both | Submit or Set Aside anything left; give back anything still locked | The panel shows no changes waiting and nothing you're editing | ☐ |
| 8.3 | Both | Close all documents → **Choose Robot** → **Current season** → **Open Robot** | Back on 2026-Robot, which nothing in this sheet touched | ☐ |
| 8.4 | A | Remove the test season (ask Claude, or: `ssh deck@100.97.7.84 podman exec -u www-data joco-svn python3 /opt/joco/joco.py test-season remove 2099-Robot`). Both: delete `C:\JOCO-ROBOS\2099-Robot` | Gone from Choose Robot; 2026-Robot unchanged | ☐ |

## 9. Pilot (a week, 2–3 students, features frozen)

After this sheet passes, 2–3 students use 0.14.x on the real robot for normal work for about a week. Nobody adds features. Write down every problem and every "why did I have to click that?" below; fix only what could lose or overwrite work, break someone else's robot, block recovery, or make Open → CAD → Submit confusing. Then tag 1.0.0.

| Date | Who | What happened |
|---|---|---|
| | | |
| | | |

---

## Problems found

| Step | Who | What happened (exact message, or a screenshot name) |
|---|---|---|
| | | |
| | | |
| | | |

Send this list to Claude; each problem gets fixed and you retest just that step.

## 3g. Mounting patterns (a plate part you've clicked Edit on)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3g.1 | A | **Mounting Pattern** → click the plate where a NEO goes → Motor face, 4 holes | Preview pins at four holes on a 2" circle and the center; the panel: "4 × ⌀0.196 on a 2\" circle … center ⌀0.760. From: REV NEO and WCP Kraken X60 docs …" | ☐ |
| 3g.2 | A | Turn 45 | The preview turns | ☐ |
| 3g.3 | A | ✓, then put a NEO (from the Library) on it | The NEO's holes and pilot line up with the cut | ☐ |
| 3g.4 | A | Click an existing 1.125" hole's edge → 1/2" grid, 2" square | 20 holes on the grid around it, none breaking into the hole | ☐ |
| 3g.5 | A | Custom bolt circle: 3 holes on 1.5" | The panel shows it; ✓ cuts it | ☐ |


## 3h. Working on your own (1.17, a Windows user that has never signed in, with the team's installer)

| # | Who | Do | Expect | ✓ |
|---|---|---|---|---|
| 3h.1 | B | Install the team's installer (built with `secrets\build.env`), start SOLIDWORKS | No sign-in or server window. The panel says "Working on your own" with **Open Robot** | ☐ |
| 3h.2 | B | Spur Gear, Lighten Plate, Belt and Chain, Parts List on any assembly | All work, no sign-in asked | ☐ |
| 3h.3 | B | Library tab → search "hex shaft" → pick one, set Length 7.5 → **Insert** with a part open | "Getting … from FRCDesignLib (first time only)", then it opens; the file is in `Documents\CAD Hub\FRCDesignLib\…` with "Length 7.5in" in its name | ☐ |
| 3h.4 | B | Open a new assembly (saved anywhere), insert the same shaft and length again | Inserted at once (no "Getting…"); the result shows ⚡ "on this computer" | ☐ |
| 3h.5 | B | Insert a FRCDesignLib *assembly* (a motor) into that assembly | It comes in as one part after a short wait | ☐ |
| 3h.6 | A | Publish a newer installer on the mentor page and **Release to students**. B: restart SOLIDWORKS | B is offered the update without signing in, and it installs | ☐ |
| 3h.7 | B | **Open Robot** | Asks for the server, then Discord; the robot downloads. The Library tab now shows the team Library again | ☐ |
| 3h.8 | B | **Edit** a part, then **Tools → CAD Hub → Sign Out** | Warns that the part stays locked to B and names it. **No** keeps B signed in | ☐ |
| 3h.9 | B | Release Edit, then Sign Out → **Yes** | "Signed out. Working on your own." The panel is back to 3h.1; the tools and Library tab still work | ☐ |
