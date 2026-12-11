// Add-in unit checks that run without SOLIDWORKS or Windows: path safety, lock ownership, file naming,
// the season catalog, update offers, library copy rules, and the Submit window's checks. Run: dotnet run --project tests/Addin.Tests
// (CI runs this on every push). SOLIDWORKS behavior itself is tested by hand with TESTING.md.
using System;
using System.IO;
using System.Linq;
using JocoRobos.Cad;

static class Program
{
    private static int assertions;
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        assertions++;
    }

    static void Denied(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { assertions++; return; }
        throw new Exception(message);
    }

    // Discord sign-in: what the add-in sends the browser to, and how it reads the team server's answers (server/discord_auth.py).
    static void DiscordChecks()
    {
        var first = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        var second = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        var challenge = System.Text.RegularExpressions.Regex.Match(first.StartUrl, "challenge=([A-Za-z0-9_-]+)$").Groups[1].Value;
        Check(first.StartUrl.StartsWith("https://cad.team5919.org/account/discord/start?kind=addin&challenge=") && challenge.Length == 43,
            "Sign-in starts at the team server with a 43-character challenge (the server checks its shape)");
        Check(first.StartUrl != second.StartUrl, "Every sign-in has its own secret");
        Check(DiscordSignIn.Base64Url(new byte[] { 0xfb, 0xff, 0xfe }) == "-__-", "URL-safe base64 without padding");
        var signIn = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        signIn.Apply("{\"status\": \"pending\"}");
        Check(signIn.Result == DiscordSignIn.State.Pending && signIn.Login == null, "Still waiting for Discord");
        signIn.Apply("{\"status\": \"done\", \"username\": \"sarah.k\", \"key\": \"Ab-_9xyz\"}");
        Check(signIn.Result == DiscordSignIn.State.Done && signIn.Login.UserName == "sarah.k" && signIn.Login.Password == "Ab-_9xyz", "Signed in: username and key");
        signIn = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        // Python's json.dumps writes non-ASCII as \uXXXX.
        signIn.Apply("{\"status\": \"error\", \"message\": \"sam isn\\u2019t in \\\"JoCo RoBos\\\". Join it.\"}");
        Check(signIn.Result == DiscordSignIn.State.Failed && signIn.Problem == "sam isn’t in \"JoCo RoBos\". Join it.", "Refusal shown with the server's reason");
        signIn = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        signIn.Apply("{\"status\": \"unknown\"}");
        Check(signIn.Result == DiscordSignIn.State.Expired && signIn.Problem.Contains("again"), "Expired sign-in asks to start again");
        signIn = new DiscordSignIn(new Uri("https://cad.team5919.org/"));
        signIn.Apply("{\"status\": \"done\", \"username\": \"\"}");
        Check(signIn.Result == DiscordSignIn.State.Failed, "Incomplete answer isn't a sign-in");
    }

    static void Main()
    {
        // Never the real C:\JOCO-ROBOS: resolving it creates the folder and claims it for this Windows user.
        WorkspaceInfo.TestBaseFolder = Path.Combine(Path.GetTempPath(), "joco-tests-robots");
        TeamServer.Use(new Uri(TeamServer.Original)); // The fixtures below are Team 5919's server.
        FrcRulesTests.Run(Check);
        string temp = Path.Combine(Path.GetTempPath(), "joco-policy-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string root = Path.Combine(temp, "Robot");
            Directory.CreateDirectory(root);
            string part = Path.Combine(root, "Intake", "Plate.SLDPRT");
            Check(WorkspacePolicy.RequireInside(root, part) == part, "Normal CAD path refused");
            Denied(() => WorkspacePolicy.RequireInside(root, Path.Combine(temp, "Robot-other", "Plate.SLDPRT")), "Sibling-prefix bypass");
            Denied(() => WorkspacePolicy.RequireInside(root, Path.Combine(root, "..", "outside.SLDPRT")), "Traversal bypass");
            Denied(() => WorkspacePolicy.RequireInside(root, Path.Combine(root, ".svn", "metadata.SLDPRT")), "Metadata bypass");
            if (!OperatingSystem.IsWindows())
            {
                Directory.CreateSymbolicLink(Path.Combine(root, "linked"), temp);
                Denied(() => WorkspacePolicy.RequireInside(root, Path.Combine(root, "linked", "outside.SLDPRT")), "Symlink bypass");
            }
            Check(WorkspacePolicy.IsCad("Part.sLdPrT"), "Mixed-case CAD extension rejected");
            Check(!WorkspacePolicy.IsCad("Part.SLDPRT.bak"), "Backup misidentified as CAD");
            Check(WorkspacePolicy.OwnsLock("sarah", "token-1", "token-1", "sarah"), "Valid lock rejected");
            Check(!WorkspacePolicy.OwnsLock("sarah", null, "token-1", "sarah"), "Same username without local token accepted");
            Check(!WorkspacePolicy.OwnsLock("sarah", "token-1", "token-2", "sarah"), "Stale token accepted");
            Check(!WorkspacePolicy.OwnsLock("sarah", "token-1", null, null), "Missing server lock accepted");
            Check(!WorkspacePolicy.OwnsLock("imdad", "token-1", "token-1", "sarah"), "Other user's lock accepted");
            Check(WorkspacePolicy.IsSubmittableCad(Path.Combine(root, "CameraMount.SLDPRT")), "New part not submittable");
            Check(!WorkspacePolicy.IsSubmittableCad(Path.Combine(root, "~$CameraMount.SLDPRT")), "SOLIDWORKS owner file submittable");
            Check(WorkspacePolicy.IsConversionMessage("Convert all files to the current SOLIDWORKS format (Upgrade Robot Files)") &&
                WorkspacePolicy.IsConversionMessage("convert files to solidworks 2026 (part 1)") && !WorkspacePolicy.IsConversionMessage("Converted intake to hex"), "Conversion submit detection");
            Check(WorkspacePolicy.IsOwnerFile(Path.Combine(root, "00_Master", "~$Robot.SLDASM")) && !WorkspacePolicy.IsOwnerFile(Path.Combine(root, "Robot.SLDASM")), "Leftover lock file not recognized");
            Check(!WorkspacePolicy.IsSubmittableCad(Path.Combine(root, "notes.txt")), "Non-CAD submittable");
            string shooter = Path.Combine(root, "30_Shooter");
            string nested = Path.Combine(shooter, "Camera", "Mounts", "Bracket.SLDPRT");
            var versioned = new System.Collections.Generic.HashSet<string> { root, shooter };
            var parents = WorkspacePolicy.UnversionedParents(root, nested, versioned.Contains);
            Check(parents.Count == 2 && parents[0] == Path.Combine(shooter, "Camera") && parents[1] == Path.Combine(shooter, "Camera", "Mounts"), "New parent folders wrong or unordered");
            Check(WorkspacePolicy.UnversionedParents(root, Path.Combine(shooter, "Plate.SLDPRT"), versioned.Contains).Count == 0, "Versioned folder scheduled for add");
            Denied(() => WorkspacePolicy.UnversionedParents(root, Path.Combine(temp, "Plate.SLDPRT"), _ => false), "Parents escaped workspace");
            Check(WorkspacePolicy.RequireComment("  Added camera mount \n") == "Added camera mount", "Comment not trimmed");
            Denied(() => WorkspacePolicy.RequireComment("  "), "Blank comment accepted");
            Check(WorkspacePolicy.IsRepositoryName("2028-Robot") && WorkspacePolicy.IsRepositoryName("Library"), "Valid repository names refused");
            Check(!WorkspacePolicy.IsRepositoryName("../2028-Robot") && !WorkspacePolicy.IsRepositoryName("2028-Robot\\x") && !WorkspacePolicy.IsRepositoryName(""), "Unsafe repository name accepted");
            string library = Path.Combine(temp, "Library");
            string motor = Path.Combine(library, "Motors", "Kraken X60.SLDPRT");
            Check(WorkspacePolicy.LibraryCopyPath(library, root, motor) == Path.Combine(root, "90_COTS", "Motors", "Kraken X60.SLDPRT"), "Library copy location wrong");
            Denied(() => WorkspacePolicy.LibraryCopyPath(library, root, Path.Combine(root, "Plate.SLDPRT")), "Non-library file copied as library part");
            // Shape served by the Deck's joco.py.
            string json = "{\"version\": 1, \"active\": \"2028-Robot\", \"robots\": [" +
                "{\"name\": \"2027-Robot\", \"uuid\": \"b8f359f6-f382-4c21-998e-c00f2827aa38\", \"archived\": true}," +
                "{\"name\": \"2028-Robot\", \"uuid\": \"a4daad86-5e49-4ac4-9daf-de98891b87c4\", \"archived\": false}]," +
                "\"library\": {\"name\": \"Library\", \"uuid\": \"16dfa156-0828-4b34-a789-87ab9d9cff6b\"}}";
            var catalog = Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
            Check(catalog.Active == "2028-Robot" && catalog.Robots.Count == 2 && catalog.Robots[0].Archived && !catalog.Robots[1].Archived, "Catalog robots misread");
            Check(catalog.Library != null && catalog.Library.IsLibrary && catalog.Library.Id == new Guid("16dfa156-0828-4b34-a789-87ab9d9cff6b"), "Catalog library misread");
            Check(catalog.Robots[1].Repository.AbsoluteUri == "https://cad.team5919.org/svn/2028-Robot/", "Repository URL wrong");
            Denied(() => Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"version\": 1, \"active\": \"x\", \"robots\": [{\"name\": \"../evil\", \"uuid\": \"b8f359f6-f382-4c21-998e-c00f2827aa38\"}]}"))), "Unsafe robot name accepted");
            Denied(() => Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("not json"))), "Garbage catalog accepted");
            string sha = new string('a', 64);
            Func<string, string, string, Catalog.AddinRelease> release = (v, f, h) => new Catalog.AddinRelease { Version = v, File = f, Sha256 = h };
            var v05 = new Version(0, 5, 0);
            Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.6.0.exe", sha), v05) != null, "Newer add-in not offered");
            Check(Updater.Offer(release("0.10.0", "JOCO-ROBOS-CAD-Setup-0.10.0.exe", sha), new Version(0, 9, 0)) != null, "Version compared as text");
            Check(Updater.Offer(release("0.5.0", "JOCO-ROBOS-CAD-Setup-0.5.0.exe", sha), v05) == null, "Same version offered");
            Check(Updater.Offer(release("0.4.0", "JOCO-ROBOS-CAD-Setup-0.4.0.exe", sha), v05) == null, "Downgrade offered");
            Check(Updater.Offer(release("0.6.0", "..\\evil.exe", sha), v05) == null, "Unsafe installer name offered");
            Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.7.0.exe", sha), v05) == null, "Mismatched installer version offered");
            Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.6.0.exe", "xyz"), v05) == null, "Missing checksum offered");
            Check(Updater.Offer(null, v05) == null, "Nothing published but offered");
            var withAddin = Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json.Substring(0, json.Length - 1) +
                ", \"addin\": {\"version\": \"0.6.0\", \"file\": \"JOCO-ROBOS-CAD-Setup-0.6.0.exe\", \"sha256\": \"" + sha + "\", \"required\": true}}")));
            Check(withAddin.Addin != null && withAddin.Addin.Required && withAddin.Addin.Version == "0.6.0", "Catalog add-in release misread");
            string tempRoot = Path.Combine(temp, "Temp");
            Check(WorkspacePolicy.IsTemporary(Path.Combine(tempRoot, "swx14316", "IC~~", "Screw3.step.SLDPRT"), tempRoot), "Imported temp part not recognized");
            Check(!WorkspacePolicy.IsTemporary(Path.Combine(temp, "Temporary", "Plate.SLDPRT"), tempRoot), "Sibling-prefix folder treated as temp");
            Check(!WorkspacePolicy.IsTemporary(part, tempRoot), "Robot part treated as temp");
            // Set Aside folders never collide, even twice in the same second.
            string aside = Path.Combine(temp, "Set Aside");
            var now = new DateTime(2026, 9, 30, 10, 43, 5);
            string first = WorkspacePolicy.UniqueFolder(aside, now);
            Directory.CreateDirectory(first);
            string second = WorkspacePolicy.UniqueFolder(aside, now);
            Check(first.EndsWith("2026-09-30 104305") && second.EndsWith("2026-09-30 104305 (2)"), "Set Aside folder collision");
            Check(WorkspacePolicy.TooLong(@"C:\" + new string('a', 250)) && !WorkspacePolicy.TooLong(@"C:\JOCO-ROBOS\2026-Robot\x.SLDPRT"), "Path length rule");
            // FRCDesignLib rules match FRCDesignApp: range conditions and per-option visibility.
            var size = new FrcChoice { Id = "Size", Kind = "enum", Default = "S", Options = new System.Collections.Generic.List<FrcOption> {
                new FrcOption { Id = "S" }, new FrcOption { Id = "M" }, new FrcOption { Id = "L" }, new FrcOption { Id = "XL" } } };
            var bore = new FrcChoice { Id = "Bore", Kind = "enum", Default = "Round", Options = new System.Collections.Generic.List<FrcOption> {
                new FrcOption { Id = "Round" }, new FrcOption { Id = "Hex" }, new FrcOption { Id = "Big" } },
                OptionRules = new System.Collections.Generic.List<FrcOptionRule> {
                    new FrcOptionRule { Options = new System.Collections.Generic.List<string> { "Big" }, VisibleWhen = new FrcCondition { Mode = "range", Id = "Size", Start = "L", End = "XL" } },
                    new FrcOptionRule { Options = new System.Collections.Generic.List<string> { "Hex" }, VisibleWhen = new FrcCondition { Mode = "equals", Id = "Size", Value = "M" } } } };
            var all = new System.Collections.Generic.List<FrcChoice> { size, bore };
            Func<string, string> visible = s => String.Join(",", bore.VisibleOptions(new System.Collections.Generic.Dictionary<string, string> { { "Size", s } }, all).Select(o => o.Id));
            Check(visible("S") == "Round" && visible("M") == "Round,Hex" && visible("XL") == "Round,Big", "Option visibility rules");
            Check(new FrcCondition { Mode = "any", Children = new System.Collections.Generic.List<FrcCondition>() }.Holds(new System.Collections.Generic.Dictionary<string, string>(), all), "Empty rule never hides");
            // Custom lengths from FRCDesignLib: checked in the panel, sent in the option's unit.
            var shaft = new FrcChoice { Id = "Length", Name = "Length", Kind = "number", Unit = "in", Min = "0", Max = "36", Default = "1" };
            string typed;
            Check(shaft.CheckNumber(" 2,5 ", out typed) == null && typed == "2.5", "Decimal comma length");
            Check(shaft.CheckNumber("40", out typed) == "Length must be between 0 and 36 in." && typed == null, "Length over the maximum");
            Check(shaft.CheckNumber("abc", out typed) != null && shaft.CheckNumber("NaN", out typed) != null, "Non-number length");
            Check(new FrcChoice { Name = "Teeth", Integer = true, Min = "0", Max = "255" }.CheckNumber("3.5", out typed) != null, "Fractional whole number");
            Check(WorkspacePolicy.SolidWorksYear("34.1.0") == 2026 && WorkspacePolicy.SolidWorksYear("x") == 0, "SOLIDWORKS year from revision number");
            Check(WorkspacePolicy.SolidWorksProblem(0, "2026") != null && WorkspacePolicy.SolidWorksProblem(0, null) == null, "Unknown SOLIDWORKS version fails safe");
            Check(WorkspacePolicy.SolidWorksProblem(2026, "2026") == null && WorkspacePolicy.SolidWorksProblem(2026, null) == null &&
                WorkspacePolicy.SolidWorksProblem(2027, "2026").Contains("not edit") && WorkspacePolicy.SolidWorksProblem(2025, "2026").Contains("Update SOLIDWORKS"),
                "Team SOLIDWORKS version rule");
            string report = Diagnostics.Sanitize("Authorization: Basic c2FyYWg6c2VjcmV0MTIz\npassword=hunter2hunter2 ok\ncode K7QM-3XRP-9TDW here\n" +
                "https://sarah:pw123@cad.imdad.stream/svn\nX-Joco-Token: abcdef0123456789\nr42 sarah: Added camera mount");
            Check(!report.Contains("c2FyYWg6") && !report.Contains("hunter2") && !report.Contains("K7QM") && !report.Contains("pw123") &&
                !report.Contains("abcdef0123456789") && report.Contains("Added camera mount") && report.Contains("cad.imdad.stream"), "Diagnostics keep no secrets: " + report);
            ServerChecks();
            TeamServer.Use(new Uri(TeamServer.Original));
            Check(WorkspacePolicy.IsOldAddress(new Uri("https://cad.imdad.stream/svn/2026-Robot/"), new Uri("https://cad.team5919.org/svn/2026-Robot/"), WorkspaceInfo.OldServerHosts) &&
                !WorkspacePolicy.IsOldAddress(new Uri("https://cad.imdad.stream/svn/2026-Robot/"), new Uri("https://cad.team5919.org/svn/Library/"), WorkspaceInfo.OldServerHosts) &&
                !WorkspacePolicy.IsOldAddress(new Uri("https://evil.example/svn/2026-Robot/"), new Uri("https://cad.team5919.org/svn/2026-Robot/"), WorkspaceInfo.OldServerHosts),
                "Robot copies move only from this server's old address, same repository");
            SubmitChecks(temp);
            PaneChecks();
            RobotFileChecks(temp);
            PartsChecks(temp);
            WhereUsedChecks();
            ToolChecks();
            FeatureChecks();
            PowertrainChecks();
            MountingChecks();
            HealthChecks();
            RecoveryChecks(temp);
            SaveChecks(temp);
            DiscordChecks();
            Console.WriteLine("PASS: " + assertions + " add-in checks");
        }

        finally { Directory.Delete(temp, true); }
    }

    // Ctrl+S, Save All and Save As on team files: what gets locked, saved, skipped or refused, and what happens when steps fail.
    static void SaveChecks(string temp)
    {
        string robot = Path.Combine(temp, "Saves", "JOCO-ROBOS", "2026-Robot");
        Func<string, DocKind, OpenDocState> doc = (name, kind) => new OpenDocState { Path = Path.Combine(robot, "30_Shooter", name), Kind = kind, Dirty = true, ReadOnly = true, InTeam = true };
        Func<System.Collections.Generic.List<SavePlanItem>, string> steps = plan => String.Join(", ", plan.Select(i => i.Doc.Name + ":" + i.Step));

        Check(SaveRules.Classify(2) == SaveCommand.Save && SaveRules.Classify(19) == SaveCommand.SaveAll && SaveRules.Classify(620) == SaveCommand.SaveAs &&
            SaveRules.Classify(17) == SaveCommand.None, "Save commands recognized; rebuild isn't one");
        Check(SaveRules.ModelingCommands.Contains(45) && SaveRules.ModelingCommands.Contains(859) && !SaveRules.ModelingCommands.Contains(17) &&
            !SaveRules.ModelingCommands.Contains(3200), "Sketch and Edit Sketch count as intent; rebuilds don't");

        // Ctrl+S in a changed read-only part: lock it, then save the original (never Save As).
        var plate = doc("Plate.SLDPRT", DocKind.Part); plate.Active = true;
        var plan = SaveRules.Plan(SaveCommand.Save, new[] { plate });
        Check(steps(plan) == "Plate:LockThenSave" && SaveRules.MustTakeOver(plan), "Ctrl+S on a changed read-only part: lock, then save the original");
        plate.ReadOnly = false;
        plan = SaveRules.Plan(SaveCommand.Save, new[] { plate });
        Check(steps(plan) == "Plate:SaveNow" && !SaveRules.MustTakeOver(plan), "Ctrl+S on a part already being edited: SOLIDWORKS saves it as usual");
        var outside = new OpenDocState { Path = Path.Combine(temp, "Desktop", "Bracket.SLDPRT"), Kind = DocKind.Part, Dirty = true, ReadOnly = true, Active = true };
        Check(!SaveRules.MustTakeOver(SaveRules.Plan(SaveCommand.Save, new[] { outside })), "Files outside the robot are left to SOLIDWORKS");
        Check(SaveRules.Plan(SaveCommand.Save, new[] { new OpenDocState { Kind = DocKind.Part, Dirty = true, Active = true } })[0].Step == SaveStep.Skip,
            "A never-saved document is left for Save As");

        // Locks owned by another student, the same student elsewhere, and stale revisions: refused before anything is changed.
        var theirs = doc("Flywheel.SLDPRT", DocKind.Part); theirs.Active = true; theirs.LockedBy = "sarah";
        plan = SaveRules.Plan(SaveCommand.Save, new[] { theirs });
        Check(plan[0].Step == SaveStep.Blocked && plan[0].Reason.StartsWith("sarah is editing it") && plan[0].Reason.Contains("Experimental copy") && SaveRules.MustTakeOver(plan),
            "Another student's lock: refused, with a way to keep the work (and SOLIDWORKS' Save As is still stopped)");
        var elsewhere = doc("Hood.SLDPRT", DocKind.Part); elsewhere.Active = true; elsewhere.MineElsewhere = true; elsewhere.LockedBy = "sam";
        Check(SaveRules.Plan(SaveCommand.Save, new[] { elsewhere })[0].Reason.Contains("another computer"), "Own lock from another computer: refused, says where");
        var stale = doc("Gear.SLDPRT", DocKind.Part); stale.Active = true; stale.NewerFrom = "ben";
        plan = SaveRules.Plan(SaveCommand.Save, new[] { stale });
        Check(plan[0].Step == SaveStep.Blocked && plan[0].Reason.StartsWith("ben submitted a newer version"), "Stale revision: refused before locking");
        stale.Mine = true;
        Check(SaveRules.Plan(SaveCommand.Save, new[] { stale })[0].Step == SaveStep.LockThenSave, "Already locked by this computer: nobody else can have changed it");

        // Assemblies: never locked because a rebuild marked them changed; asked once when saved on purpose.
        var shooter = doc("Shooter.SLDASM", DocKind.Assembly); shooter.Active = true;
        var arm = doc("Arm.SLDPRT", DocKind.Part);
        var rebuiltOnly = doc("Spacer.SLDPRT", DocKind.Part);
        var editing = doc("Bracket.SLDPRT", DocKind.Part); editing.Intent = true;
        var writable = doc("Roller.SLDPRT", DocKind.Part); writable.ReadOnly = false; writable.Mine = true;
        var clean = doc("Shaft.SLDPRT", DocKind.Part); clean.Dirty = false;
        var all = new[] { shooter, arm, rebuiltOnly, editing, writable, clean };
        Check(steps(SaveRules.Plan(SaveCommand.Save, all)) == "Shooter:AskThenLock, Arm:Skip, Spacer:Skip, Bracket:LockThenSave, Roller:SaveNow",
            "Ctrl+S in an assembly: ask about the assembly, lock what's being edited, save what's writable, skip what only a rebuild changed: " + steps(SaveRules.Plan(SaveCommand.Save, all)));
        var saveAll = SaveRules.Plan(SaveCommand.SaveAll, all);
        Check(steps(saveAll) == "Shooter:Skip, Arm:Skip, Spacer:Skip, Bracket:LockThenSave, Roller:SaveNow" && saveAll[0].Reason.Contains("rebuild"),
            "Save All never locks an assembly (or a part) only a rebuild may have changed: " + steps(saveAll));
        shooter.Active = false; arm.Active = true;
        Check(SaveRules.Plan(SaveCommand.Save, all).Single().Doc == arm, "Ctrl+S in a part's window saves only that part");

        // Multiple modified documents with an interrupted save: the network fails for one lock, a save fails for another.
        var asked = new System.Collections.Generic.List<string>();
        var locked = new System.Collections.Generic.List<string>();
        var savedFiles = new System.Collections.Generic.List<string>();
        var a1 = doc("A1.SLDPRT", DocKind.Part); a1.Intent = true;
        var a2 = doc("A2.SLDPRT", DocKind.Part); a2.Intent = true;
        var a3 = doc("A3.SLDPRT", DocKind.Part); a3.Intent = true;
        var w1 = doc("W1.SLDPRT", DocKind.Part); w1.ReadOnly = false;
        var asmDoc = doc("Top.SLDASM", DocKind.Assembly); asmDoc.Active = true;
        var job = SaveRules.Plan(SaveCommand.Save, new[] { asmDoc, a1, a2, a3, w1, theirs });
        var outcome = SaveRules.Run(job,
            d => { asked.Add(d.Name); return false; },
            d => { if (d.Name == "A2") throw new InvalidOperationException("Can't reach the team server: timed out."); locked.Add(d.Name); },
            d => { if (d.Name == "A3") return "SOLIDWORKS couldn't save it (error 2)"; savedFiles.Add(d.Name); return null; });
        Check(asked.SequenceEqual(new[] { "Top" }) && locked.SequenceEqual(new[] { "A1", "A3" }), "Asked about the assembly only; locked the parts being edited");
        Check(outcome.Saved.OrderBy(x => x).SequenceEqual(new[] { "A1", "W1" }) && savedFiles.OrderBy(x => x).SequenceEqual(new[] { "A1", "W1" }),
            "Everything that could be saved was saved: " + String.Join(",", outcome.Saved));
        Func<string, string> why = name => outcome.NotSaved.Where(n => n.Item1 == name).Select(n => n.Item2).SingleOrDefault() ?? "";
        Check(why("A2").StartsWith("Can't reach the team server") && why("A2").EndsWith("(still open with your changes)"), "A failed lock: reported, work kept: " + why("A2"));
        Check(why("A3").StartsWith("SOLIDWORKS couldn't save it") && why("Flywheel").StartsWith("sarah is editing it"), "A failed save and a teammate's file: each reported as a problem");
        Check(outcome.Skipped.Single().Item1 == "Top" && outcome.Skipped[0].Item2.Contains("you chose not to"), "A declined assembly is left alone, not reported as a failure");
        Check(outcome.NotSaved.Count == 3 && SaveRules.Summary(outcome.Saved.Count, outcome.NotSaved.Count) == "Saved 2 files · 3 not saved", "One summary line");
        arm.Active = false;
        var quiet = SaveRules.Run(SaveRules.Plan(SaveCommand.SaveAll, new[] { arm, writable }), d => true, d => { }, d => null);
        Check(quiet.NotSaved.Count == 0 && quiet.Skipped.Single().Item1 == "Arm" && quiet.Saved.Single() == "Roller",
            "A part only a rebuild changed is left alone quietly (no warning after every Ctrl+S)");
        var crashing = SaveRules.Run(SaveRules.Plan(SaveCommand.Save, new[] { plate }), d => { throw new Exception("boom"); }, d => { }, d => { throw new Exception("boom"); });
        Check(crashing.Saved.Count == 0 && crashing.NotSaved.Single().Item2.StartsWith("couldn't be saved"), "A save step that throws is reported, never thrown");

        // One save at a time: a second Ctrl+S while CAD Hub is locking doesn't start another.
        var gate = new SaveGate();
        Check(gate.TryBegin() && !gate.TryBegin() && gate.Running, "A second save waits for the first");
        gate.End();
        Check(gate.TryBegin(), "After it finishes, saving works again");

        // Save As: experimental copies outside the robot, new team parts with unique names, never over a file.
        string baseFolder = Path.Combine(temp, "Saves", "JOCO-ROBOS"), original = Path.Combine(robot, "30_Shooter", "Plate.SLDPRT");
        var existing = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.Combine(baseFolder, "Experiments", "Plate (experiment).SLDPRT") };
        string experiment = SaveRules.ExperimentPath(baseFolder, original, existing.Contains);
        Check(experiment == Path.Combine(baseFolder, "Experiments", "Plate (experiment 2).SLDPRT"), "Experimental copy: its own name, numbered, outside the robot: " + experiment);
        Check(SaveRules.IsExperiment(baseFolder, experiment) && !SaveRules.IsExperiment(baseFolder, original), "Experimental copies are recognized as such");
        var open = new[] { "Plate.SLDPRT", "Shooter.SLDASM" };
        Check(SaveRules.WhyNotExperiment(experiment, baseFolder, existing.Contains, open) == null, "A fresh experiment path is fine");
        Check(SaveRules.WhyNotExperiment(Path.Combine(robot, "Plate copy.SLDPRT"), baseFolder, existing.Contains, open).StartsWith("That's inside 2026-Robot"), "Never inside the robot");
        Check(SaveRules.WhyNotExperiment(Path.Combine(baseFolder, "Experiments", "Plate (experiment).SLDPRT"), baseFolder, existing.Contains, open).Contains("never saves over"),
            "Never over an existing file");
        Check(SaveRules.WhyNotExperiment(Path.Combine(temp, "Desktop", "Plate.SLDPRT"), baseFolder, p => false, open).Contains("can't hold two files with one name"),
            "Never the name of a file SOLIDWORKS has open");
        Check(SaveRules.WhyNotExperiment(Path.Combine(temp, "Desktop", "Plate.step"), baseFolder, p => false, open).StartsWith("Keep the SOLIDWORKS file type"), "Stays a SOLIDWORKS file");
        var names = new[] { Path.Combine(robot, "30_Shooter", "Plate.SLDPRT"), Path.Combine(robot, "90_COTS", "Spacer.SLDPRT") }.ToLookup(Path.GetFileName, StringComparer.OrdinalIgnoreCase);
        string folder = Path.Combine(robot, "30_Shooter");
        Check(SaveRules.WhyNotNewTeamFile("Plate v2", folder, robot, ".SLDPRT", names, p => false) == null, "A new unique team part name is fine");
        Check(SaveRules.WhyNotNewTeamFile("spacer", folder, robot, ".SLDPRT", names, p => false).Contains("(in 90_COTS)"), "Same name anywhere in the robot: refused, says where");
        Check(SaveRules.WhyNotNewTeamFile("Plate v2", Path.Combine(temp, "Desktop"), robot, ".SLDPRT", names, p => false) == "Choose a folder inside the robot.", "New team parts go inside the robot");
        Check(SaveRules.WhyNotNewTeamFile("Plate v2", folder, robot, ".SLDPRT", names, p => true).Contains("already exists"), "Never over an existing file");
        Check(SaveRules.WhyNotNewTeamFile("a:b", folder, robot, ".SLDPRT", names, p => false).StartsWith("A file name can't") &&
            SaveRules.WhyNotNewTeamFile("Part^Asm", folder, robot, ".SLDPRT", names, p => false).Contains("^") &&
            SaveRules.WhyNotNewTeamFile("  ", folder, robot, ".SLDPRT", names, p => false).StartsWith("Type a name"), "Bad names refused with why");
    }

    // Recovery copies: only robot files, kept outside the robot, taken when the student pauses, pruned, and offered after a crash.
    static void RecoveryChecks(string temp)
    {
        string robotBase = Path.Combine(temp, "JOCO-ROBOS"), recovery = Path.Combine(temp, "Recovery");
        string season, seasonRoot;
        string plate = Path.Combine(robotBase, "2027-Robot", "20_Intake", "Plate.SLDPRT");
        Check(Recovery.Locate(robotBase, plate, out season, out seasonRoot) && season == "2027-Robot" && seasonRoot == Path.Combine(robotBase, "2027-Robot"), "Robot file not located");
        Check(Recovery.Locate(robotBase, Path.Combine(robotBase, "Library", "Motors", "NEO.SLDPRT"), out season, out seasonRoot) && season == "Library", "Library file not located");
        Check(!Recovery.Locate(robotBase, Path.Combine(robotBase, "Set Aside", "x", "Plate.SLDPRT"), out season, out seasonRoot), "Set Aside copy treated as robot work");
        Check(!Recovery.Locate(robotBase, Path.Combine(robotBase, "2027-Robot", "notes.txt"), out season, out seasonRoot), "Non-CAD file copied");
        Check(!Recovery.Locate(robotBase, Path.Combine(robotBase, "2027-Robot", "~$Plate.SLDPRT"), out season, out seasonRoot), "Owner file copied");
        Check(!Recovery.Locate(robotBase, Path.Combine(temp, "JOCO-ROBOS-old", "2027-Robot", "Plate.SLDPRT"), out season, out seasonRoot), "Sibling-prefix folder accepted");
        Check(!Recovery.Locate(robotBase, Path.Combine(robotBase, "2027-Robot", ".svn", "pristine", "Plate.SLDPRT"), out season, out seasonRoot), "SVN bookkeeping copied");
        Recovery.Locate(robotBase, plate, out season, out seasonRoot);
        var at = new DateTime(2027, 2, 10, 14, 5, 9);
        string copy = Recovery.CopyPath(recovery, season, seasonRoot, plate, at);
        Check(copy == Path.Combine(recovery, "2027-Robot", "2027-02-10 140509", "20_Intake", "Plate.SLDPRT"), "Copy path: " + copy);

        // Due: only after activity, after the interval, once the student has paused; slow copies wait longer.
        var round = at;
        Check(!Recovery.Due(round.AddMinutes(10), round, round.AddSeconds(-1), TimeSpan.Zero), "Copy taken with nothing done since");
        Check(!Recovery.Due(round.AddMinutes(4), round, round.AddMinutes(1), TimeSpan.Zero), "Copy before the interval");
        Check(!Recovery.Due(round.AddMinutes(6), round, round.AddMinutes(6).AddSeconds(-5), TimeSpan.Zero), "Copy while the student is working");
        Check(Recovery.Due(round.AddMinutes(6), round, round.AddMinutes(5), TimeSpan.Zero), "Copy not taken after a pause");
        Check(!Recovery.Due(round.AddMinutes(6), round, round.AddMinutes(5), TimeSpan.FromSeconds(30)), "Slow copies not spaced out");
        Check(Recovery.Due(round.AddMinutes(11), round, round.AddMinutes(5), TimeSpan.FromSeconds(30)), "Slow copies never taken again");

        // Listing, pruning, and what's newer than the saved file.
        Func<DateTime, string, string> make = (when, relative) =>
        {
            string file = Path.Combine(recovery, "2027-Robot", when.ToString("yyyy-MM-dd HHmmss"), relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, "cad");
            return file;
        };
        for (int i = 0; i < 7; i++) make(at.AddMinutes(5 * i), Path.Combine("20_Intake", "Plate.SLDPRT"));
        make(at.AddDays(-20), Path.Combine("30_Shooter", "Hood.SLDPRT"));
        make(at.AddMinutes(20), Path.Combine("00_Master", "Robot.SLDASM"));
        Directory.CreateDirectory(Path.Combine(recovery, "Not a season", "2027-02-10 140509"));
        File.WriteAllText(Path.Combine(recovery, "Not a season", "2027-02-10 140509", "Keep.SLDPRT"), "not ours");
        var all = Recovery.List(recovery, robotBase);
        Check(all.Count == 9 && all[0].TakenAt == at.AddMinutes(30) && all[0].Original == plate, "Copies listed newest first with their robot file");
        Check(Recovery.Prune(recovery, robotBase, at.AddMinutes(31)) == 3, "Prune keeps the newest five per file and drops old ones");
        var kept = Recovery.List(recovery, robotBase);
        Check(kept.Count(c => c.Relative.EndsWith("Plate.SLDPRT")) == Recovery.KeepPerFile && kept.Min(c => c.TakenAt) >= at.AddMinutes(10), "Wrong copies pruned");
        Check(!Directory.Exists(Path.Combine(recovery, "2027-Robot", at.AddDays(-20).ToString("yyyy-MM-dd HHmmss"))), "Empty folders left behind");
        Check(File.Exists(Path.Combine(recovery, "Not a season", "2027-02-10 140509", "Keep.SLDPRT")), "Prune touched a folder that isn't CAD Hub's");
        // The plate was saved after its last copy; the robot assembly wasn't; the hood copy is from before this session.
        string robot = Path.Combine(robotBase, "2027-Robot", "00_Master", "Robot.SLDASM");
        var saved = new System.Collections.Generic.Dictionary<string, DateTime?>(StringComparer.OrdinalIgnoreCase)
        {
            [plate] = at.AddMinutes(31), [robot] = at.AddMinutes(1),
        };
        // These copies have no recorded base (made before it was recorded): their time against the file's last save decides.
        Func<RecoveryCopy, CopyState> legacy = c => Recovery.Classify(c, saved.TryGetValue(c.Original, out var t) && t != null
            ? new FileFingerprint { Length = 1, WrittenUtcTicks = t.Value.ToUniversalTime().Ticks } : null);
        var lost = Recovery.Unsaved(kept, at, legacy);
        Check(lost.Count == 1 && lost[0].Original == robot, "Only work newer than the saved file is offered");
        saved[plate] = at.AddMinutes(29);
        lost = Recovery.Unsaved(kept, at, legacy);
        Check(lost.Count == 2 && lost.Any(c => c.Original == plate && c.TakenAt == at.AddMinutes(30)), "The newest copy of an unsaved file not offered");
        Check(Recovery.Unsaved(kept, at.AddHours(1), c => CopyState.RobotFileGone).Count == 0, "Copies from before the crashed session offered");

        // With a recorded base, the robot file's content decides, never the clock.
        string robotFile = Path.Combine(temp, "Base", "Arm.SLDPRT"), copyFile = Path.Combine(temp, "Base", "copy", "Arm.SLDPRT");
        Directory.CreateDirectory(Path.GetDirectoryName(copyFile));
        File.WriteAllText(robotFile, "saved version 1");
        File.WriteAllText(copyFile, "saved version 1 + unsaved changes");
        Recovery.RecordBase(copyFile, robotFile);
        var armCopy = new RecoveryCopy { Copy = copyFile, Original = robotFile, TakenAt = DateTime.Now.AddHours(-3),
            Base = FileFingerprint.Decode(File.ReadAllText(copyFile + Recovery.BaseSuffix)) };
        Check(armCopy.Base != null && armCopy.Base.Sha256 != null, "The base is recorded with its content hash");
        File.SetLastWriteTime(robotFile, DateTime.Now.AddHours(1)); // touched later, same content (an Update that changed nothing, a copy back)
        Check(Recovery.Classify(armCopy, FileFingerprint.Of(robotFile)) == CopyState.UnsavedWork, "Same content: the copy still holds unsaved work, whatever the times say");
        var stamp = File.GetLastWriteTimeUtc(robotFile);
        File.WriteAllText(robotFile, "saved version 2");  // same length, saved again
        File.SetLastWriteTimeUtc(robotFile, stamp);       // and even the same time
        Check(Recovery.Classify(armCopy, FileFingerprint.Of(robotFile)) == CopyState.OlderThanSaved, "Saved again (same size and time): the copy is older, by content");
        File.Delete(robotFile);
        Check(Recovery.Classify(armCopy, FileFingerprint.Of(robotFile)) == CopyState.RobotFileGone, "Robot file gone: the copy is all there is");
        Check(FileFingerprint.Decode("12 34 -").Sha256 == null && FileFingerprint.Decode("junk") == null, "Unreadable bases are ignored");

        // Restoring: only when nobody else's work can be lost, refused with what to do otherwise.
        Func<RestoreFacts> safe = () => new RestoreFacts { Name = "Shooter Hood.SLDPRT", CopyExists = true, InCurrentRobot = true, LockedByMe = true,
            SavedAt = at.AddMinutes(-30), State = CopyState.UnsavedWork };
        Check(RecoveryRestore.WhyNot(safe()) == null, "A safe restore refused");
        var unsafeCases = new Func<RestoreFacts, RestoreFacts>[]
        {
            f => { f.CopyExists = false; return f; },
            f => { f.InCurrentRobot = false; return f; },
            f => { f.OpenInSolidWorks = true; return f; },
            f => { f.LockedByMe = false; f.LockedBy = "sarah"; return f; },
            f => { f.LockedByMe = false; return f; },
            f => { f.NewerFrom = "ben"; return f; },
            f => { f.ReadOnlyOnDisk = true; return f; },
            f => { f.State = CopyState.OlderThanSaved; return f; },
            f => { f.State = CopyState.OlderThanSaved; f.SavedAt = null; return f; },
        };
        var reasons = unsafeCases.Select(c => RecoveryRestore.WhyNot(c(safe()))).ToList();
        Check(reasons.All(r => r != null && r.Contains("Shooter Hood")), "Every unsafe restore refused, naming the file");
        Check(reasons[2].StartsWith("Close Shooter Hood") && reasons[3].StartsWith("sarah is editing") && reasons[4].Contains("lock was released") &&
            reasons[5].StartsWith("ben submitted") && reasons[7].Contains("after this copy"), "Each refusal says what to do");
        Check(RecoveryRestore.WhyNot(new RestoreFacts { Name = "New Part.SLDPRT", CopyExists = true, InCurrentRobot = true, LockedByMe = true, State = CopyState.RobotFileGone }) == null,
            "A file that's gone from disk can be restored from its copy while locked");
        Check(RecoveryRestore.RecoveredName(plate, new DateTime(2027, 2, 10, 14, 45, 0)) == "Plate (recovered 2-45 PM).SLDPRT", "Recovered copy name");
        var pane = new PaneState { Sync = "✓ Up to date", CanAutoUpdate = true };
        pane.ShowRecovered(0);
        Check(pane.Sync == "✓ Up to date" && pane.CanAutoUpdate, "No recovered work: sync line untouched");
        pane.ShowRecovered(2);
        Check(pane.Sync == "⚠ Recovered work: 2 files" && pane.SyncAction == SyncAction.ReviewRecovery && !pane.CanAutoUpdate && pane.SyncTone == Tone.Bad,
            "Recovered work leads the sync line with Review; updates wait");

        // Crash detection: a marker left by a process that's gone means the last session didn't close normally.
        string markers = Path.Combine(temp, "Markers");
        Check(Recovery.StartSession(markers, at, 100, pid => false) == null, "First start reported as a crash");
        Recovery.EndSession(markers, 100);
        Check(Recovery.StartSession(markers, at.AddHours(1), 101, pid => false) == null, "Normal close reported as a crash");
        Check(Recovery.StartSession(markers, at.AddHours(2), 102, pid => false) == at.AddHours(1), "Crash not detected");
        Check(Recovery.StartSession(markers, at.AddHours(3), 103, pid => pid == 102) == null, "A second SOLIDWORKS reported as a crash");
        Recovery.EndSession(markers, 103);
        Check(File.Exists(Path.Combine(markers, "running.txt")), "Another SOLIDWORKS's marker removed");
        Recovery.EndSession(markers, 102);
        Check(!File.Exists(Path.Combine(markers, "running.txt")), "Marker kept after a normal close");
    }

    // Any team's server: what a student types becomes https://host/, and nothing else gets through.
    static void ServerChecks()
    {
        Uri server;
        foreach (var typed in new[] { "cad.example.org", " CAD.Example.org ", "https://cad.example.org", "https://cad.example.org/", "cad.example.org/" })
            Check(WorkspacePolicy.TryServerAddress(typed, out server) && server.AbsoluteUri == "https://cad.example.org/", "Server address accepted: '" + typed + "'");
        Check(WorkspacePolicy.TryServerAddress("cad.example.org:8443", out server) && server.AbsoluteUri == "https://cad.example.org:8443/", "Server with a port");
        foreach (var typed in new[] { "", "   ", "http://cad.example.org", "ftp://cad.example.org", "https://cad.example.org/svn/2026-Robot",
            "https://user:pw@cad.example.org", "https://cad.example.org/?x=1", "localhost", "192.168.1.20", "cad example.org", "https://cad.example.org/#a" })
            Check(!WorkspacePolicy.TryServerAddress(typed, out server), "Server address refused: '" + typed + "'");
        // Only Team 5919's server has an old address to move robot copies from; any other team's has none.
        TeamServer.Use(new Uri("https://cad.example.org/"));
        Check(WorkspaceInfo.OldServerHosts.Length == 0 && new WorkspaceInfo("2026-Robot", Guid.NewGuid(), false, false).Repository.AbsoluteUri ==
            "https://cad.example.org/svn/2026-Robot/", "Another team's server: its own address, nothing moved from 5919's old one");
        TeamServer.Use(new Uri(TeamServer.Original));
        Check(WorkspaceInfo.OldServerHosts.Length == 1, "Team 5919 keeps moving copies from its old address");
    }

    // Where used: every assembly above a file, nearest first; what an assembly uses; loops can't hang it.
    static void WhereUsedChecks()
    {
        string R(string name) { return Path.Combine(Path.GetTempPath(), "wu", name); }
        var graph = new ReferenceGraph(new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>
        {
            [R("Robot.SLDASM")] = new System.Collections.Generic.List<string> { R("Shooter.SLDASM"), R("Drive.SLDASM") },
            [R("Shooter.SLDASM")] = new System.Collections.Generic.List<string> { R("Plate.SLDPRT"), R("Flywheel.SLDASM") },
            [R("Flywheel.SLDASM")] = new System.Collections.Generic.List<string> { R("Plate.SLDPRT"), R("Wheel.SLDPRT") },
            [R("Drive.SLDASM")] = new System.Collections.Generic.List<string> { R("Wheel.SLDPRT") },
            [R("LoopA.SLDASM")] = new System.Collections.Generic.List<string> { R("LoopB.SLDASM") },
            [R("LoopB.SLDASM")] = new System.Collections.Generic.List<string> { R("LoopA.SLDASM") },
        });
        var plate = graph.UsedBy(R("Plate.SLDPRT"));
        Check(plate.Count == 3 && plate[0].Item2 == 1 && plate.Count(x => x.Item2 == 1) == 2 && plate.Any(x => x.Item1 == R("Robot.SLDASM") && x.Item2 == 2),
            "Where used: direct users first, then up to the robot, each once");
        Check(graph.UsedBy(R("Robot.SLDASM")).Count == 0 && graph.Uses(R("Robot.SLDASM")).Count == 2, "The robot: used by nothing, uses its subsystems");
        Check(graph.UsedBy(R("LoopA.SLDASM")).Count == 1, "Circular references don't hang or repeat");
    }

    // Hole layout, belt and chain calculator, gears, and plate lightening: the math behind the SOLIDWORKS tools.
    static void ToolChecks()
    {
        Check(StockParts.ParseInches("23.75") == 23.75 && StockParts.ParseInches("23 3/4\"") == 23.75 && StockParts.ParseInches("3/4") == 0.75 &&
            StockParts.ParseInches("abc") == null && StockParts.ParseInches("") == null, "Lengths typed as decimals, fractions, mixed numbers");
        var htd = BeltChain.Kinds[0];
        double c = BeltChain.CenterDistance(htd, 30, 30, 100);
        Check(Math.Abs(c - (500 - 150) / 2.0 / 25.4) < 1e-6, "Equal pulleys: center = (belt − half the wrap) / 2 → " + c);
        double c2 = BeltChain.CenterDistance(htd, 18, 36, 120);
        Check(Math.Abs(BeltChain.Length(c2, BeltChain.PitchDiameter(htd, 18), BeltChain.PitchDiameter(htd, 36)) - 120 * htd.Pitch) < 1e-6, "Unequal pulleys: the belt fits exactly");
        Check(double.IsNaN(BeltChain.CenterDistance(htd, 60, 60, 61)), "A belt too short to go around is refused");
        var chain = BeltChain.Kinds.First(k => k.Name == "#25 chain");
        var near = BeltChain.NearestLengths(chain, 16, 32, 6.0);
        Check(near.Item1 % 2 == 0 && near.Item2 == near.Item1 + 2 && BeltChain.CenterDistance(chain, 16, 32, near.Item1) <= 6.0 &&
            BeltChain.CenterDistance(chain, 16, 32, near.Item2) >= 6.0, "Chain: the even link counts either side of the wanted center");

        var gear = SpurGear.Outline(36, 20, 20, 6);
        double pitch = 36 / 20.0 / 2, outside = 38 / 20.0 / 2, root = pitch - 1.25 / 20;
        var radii = gear.Select(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1])).ToList();
        Check(radii.Max() <= outside + 1e-9 && radii.Max() > outside - 1e-6 && radii.Min() >= root - 1e-9, "Gear: teeth reach the outside diameter, roots at the dedendum");
        Check(PlateLighten.SignedArea(gear) > 0 && Math.Abs(PlateLighten.SignedArea(gear) - Math.PI * pitch * pitch) < 0.1, "Gear outline counterclockwise, about the pitch circle's area");
        Check(SpurGear.Problem(36, 20, 20) == null && SpurGear.Problem(4, 20, 20) != null, "Gear sizes checked");

        // A 6×4 plate with four corner holes and one in the middle: pockets between, clear of the edge and every hole.
        var outline = new System.Collections.Generic.List<double[]> { new[] { 0.0, 0 }, new[] { 6.0, 0 }, new[] { 6.0, 4 }, new[] { 0.0, 4 } };
        var plateHoles = new System.Collections.Generic.List<Circle2> { new Circle2 { X = 0.5, Y = 0.5, R = 0.1 }, new Circle2 { X = 5.5, Y = 0.5, R = 0.1 },
            new Circle2 { X = 5.5, Y = 3.5, R = 0.1 }, new Circle2 { X = 0.5, Y = 3.5, R = 0.1 }, new Circle2 { X = 3, Y = 2, R = 0.25 } };
        var settings = new LightenSettings();
        var lighten = PlateLighten.Plan(outline, plateHoles, null, settings);
        Check(lighten.Pockets.Count >= 4 && lighten.Percent > 20 && lighten.Percent < 80, "Plate: several pockets, a sensible share removed (" + lighten.Pockets.Count + ", " + lighten.Percent.ToString("0") + "%)");
        var points = lighten.Pockets.SelectMany(p => p.Segments.SelectMany(seg => new[] { new[] { seg.X1, seg.Y1 }, new[] { seg.X2, seg.Y2 } })).ToList();
        Check(points.All(p => p[0] >= settings.Border - 1e-4 && p[0] <= 6 - settings.Border + 1e-4 && p[1] >= settings.Border - 1e-4 && p[1] <= 4 - settings.Border + 1e-4),
            "Pockets stay a border width from the edge");
        Check(points.All(p => plateHoles.All(h => Math.Sqrt((p[0] - h.X) * (p[0] - h.X) + (p[1] - h.Y) * (p[1] - h.Y)) >= h.R + settings.Ring - 1e-3)), "Pockets keep a ring around every hole");
        // Round holes and curved edges: the pockets' edges near them are arcs around the hole's center, not straight cuts.
        var round = new System.Collections.Generic.List<double[]>();
        for (int i = 0; i < 180; i++) round.Add(new[] { 4 * Math.Cos(2 * Math.PI * i / 180), 4 * Math.Sin(2 * Math.PI * i / 180) });
        var bearing = new System.Collections.Generic.List<Circle2> { new Circle2 { X = 0, Y = 0, R = 0.75 } };
        var disc = PlateLighten.Plan(round, bearing, null, settings);
        var arcs = disc.Pockets.SelectMany(p => p.Segments).Where(seg => seg.Arc).ToList();
        Check(disc.Count >= 4 && arcs.Any(seg => Math.Abs(seg.Cx) < 0.01 && Math.Abs(seg.Cy) < 0.01 && Math.Abs(Math.Sqrt(seg.X1 * seg.X1 + seg.Y1 * seg.Y1) - 0.9) < 0.01) &&
            arcs.Any(seg => Math.Abs(Math.Sqrt(seg.X1 * seg.X1 + seg.Y1 * seg.Y1) - 3.75) < 0.002 && Math.Abs(Math.Sqrt(seg.X2 * seg.X2 + seg.Y2 * seg.Y2) - 3.75) < 0.002 &&
                Math.Sqrt((seg.X2 - seg.X1) * (seg.X2 - seg.X1) + (seg.Y2 - seg.Y1) * (seg.Y2 - seg.Y1)) > 0.5),
            "Round plate with a bearing: pockets follow the ring around the bearing and the curved edge as arcs (" + disc.Count + " pockets)");
        Check(disc.Pockets.All(p => p.Segments.Count < 30), "Pocket outlines are a few lines and arcs, not hundreds of tiny pieces");
        var fitted = PlateLighten.Fit(round, 0.001);
        Check(fitted.Count <= 3 && fitted.All(seg => seg.Arc && !seg.Clockwise), "A sampled circle fits back to arcs, counterclockwise");
        Check(lighten.Pockets.All(p => p.Segments.Where(seg => seg.Arc).All(seg => Math.Abs(Math.Sqrt((seg.X1 - seg.Cx) * (seg.X1 - seg.Cx) + (seg.Y1 - seg.Cy) * (seg.Y1 - seg.Cy)) -
            Math.Sqrt((seg.X2 - seg.Cx) * (seg.X2 - seg.Cx) + (seg.Y2 - seg.Cy) * (seg.Y2 - seg.Cy))) < 1e-9)), "Every corner is a true arc");
        Check(PlateLighten.Plan(outline, plateHoles, null, new LightenSettings { Rib = 3 }).Pockets.Count == 0, "Ribs too wide for the plate: nothing cut");
        Check(PlateLighten.Triangulate(new System.Collections.Generic.List<double[]> { new[] { 0.0, 0 }, new[] { 1.0, 0 }, new[] { 0.0, 1 }, new[] { 1.0, 1 } }).Count == 2, "Four points: two triangles");
    }

    // Sprockets, pulleys and ratios: the shapes the powertrain tools extrude.
    static void PowertrainChecks()
    {
        Func<System.Collections.Generic.List<double[]>, double> maxR = o => o.Max(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1]));
        Func<System.Collections.Generic.List<double[]>, double> minR = o => o.Min(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1]));
        var chain = Powertrain.Chains[1];
        var sprocket = Powertrain.SprocketOutline(chain, 30);
        double pd = Powertrain.SprocketPitchDiameter(chain, 30), seat = (1.005 * chain.Roller + 0.003) / 2;
        Check(Math.Abs(pd - 3.5876) < 0.001 && PlateLighten.SignedArea(sprocket) > 0, "#35 30T sprocket: pitch diameter 3.588\"");
        Check(maxR(sprocket) <= Powertrain.SprocketOutsideDiameter(chain, 30) / 2 + 1e-3 && Math.Abs(minR(sprocket) - (pd / 2 - seat)) < 0.005,
            "Sprocket teeth reach the outside diameter at most, roots at the roller seats");
        bool rollersFit = Enumerable.Range(0, 30).All(k => sprocket.All(p => Math.Sqrt(Math.Pow(p[0] - pd / 2 * Math.Cos(2 * Math.PI * k / 30), 2) +
            Math.Pow(p[1] - pd / 2 * Math.Sin(2 * Math.PI * k / 30), 2)) >= seat - 1e-3));
        Check(rollersFit, "Every roller sits in its seat (no tooth inside a seat)");
        Check(Powertrain.SprocketProblem(7) != null && Powertrain.SprocketProblem(22) == null, "Sprocket tooth counts checked");

        var htd = Powertrain.Belts[0];
        var pulley = Powertrain.PulleyOutline(htd, 24);
        double od = Powertrain.PulleyOutsideDiameter(htd, 24);
        Check(Math.Abs(Powertrain.PulleyPitchDiameter(htd, 24) - 24 * 5 / Math.PI / 25.4) < 1e-9 && maxR(pulley) <= od / 2 + 1e-3 && maxR(pulley) > od / 2 - 0.01 &&
            Math.Abs(minR(pulley) - (od / 2 - htd.Depth)) < 0.005, "HTD 24T pulley: outside " + od.ToString("0.000") + "\", grooves the belt tooth's depth");

        double ratio = Powertrain.Ratio(new[] { new[] { 12, 60 }, new[] { 18, 36 }, new[] { 0, 0 } });
        Check(Math.Abs(ratio - 10) < 1e-9 && Math.Abs(Powertrain.WheelSpeed(6000, 10, 4) - 6000 / 10.0 * Math.PI * 4 / 12 / 60) < 1e-9, "Gear ratio across stages and wheel speed");
        Check(Bores.Size(0) > 0.5 && Bores.Loop(4) == null && Math.Abs(Bores.Size(2) - 0.502) < 0.01 && Bores.Loop(5).Max(p => p[1]) > 0.25 + 0.06,
            "Bores: hex, round, none, and a keyway that reaches past the bore");
        var thin = SpurGear.Outline(36, 20, 20, 8, 0.01);
        var full = SpurGear.Outline(36, 20, 20, 8, 0);
        Check(PlateLighten.SignedArea(thin) < PlateLighten.SignedArea(full), "Backlash thins the teeth");
        var path = BeltChain.Path(1.5, 3.0, 6.0);
        double drawn = 0;
        foreach (var seg in path)
        {
            if (!seg.Arc) { drawn += Math.Sqrt((seg.X2 - seg.X1) * (seg.X2 - seg.X1) + (seg.Y2 - seg.Y1) * (seg.Y2 - seg.Y1)); continue; }
            double r = Math.Sqrt((seg.X1 - seg.Cx) * (seg.X1 - seg.Cx) + (seg.Y1 - seg.Cy) * (seg.Y1 - seg.Cy));
            double sweep = Math.Atan2(seg.Y1 - seg.Cy, seg.X1 - seg.Cx) - Math.Atan2(seg.Y2 - seg.Cy, seg.X2 - seg.Cx); // clockwise
            while (sweep <= 0) sweep += 2 * Math.PI;
            drawn += r * sweep;
        }
        Check(Math.Abs(drawn - BeltChain.Length(6.0, 1.5, 3.0)) < 1e-6 && path.Count == 4 && BeltChain.Path(1, 3, 0.5) == null,
            "Belt layout path is exactly the calculator's belt length (" + drawn.ToString("0.0000") + " in)");
    }

    // Mounting patterns: holes where the vendors put them.
    static void MountingChecks()
    {
        var neo = Mounting.Holes(Mounting.Patterns[0], 0, 4, 2, 0.76, 0.196);
        Check(neo.Count == 4 && neo.All(p => Math.Abs(Math.Sqrt(p[0] * p[0] + p[1] * p[1]) - 1) < 1e-9) && neo.Any(p => Math.Abs(p[0] - 1) < 1e-9 && Math.Abs(p[1]) < 1e-9),
            "NEO/Kraken face: 4 holes on the 2\" circle, the first along the X axis");
        var falcon = Mounting.Holes(Mounting.Patterns[1], 0, 6, 2, 0.76, 0.196);
        // Kraken X60's 11 holes every 30°: the 4- and 6-hole sets must land on its holes (multiples of 30°) at 0°.
        Check(falcon.Count == 6 && falcon.Concat(neo).All(p => { double a = Math.Atan2(p[1], p[0]) * 180 / Math.PI; return Math.Abs(a / 30 - Math.Round(a / 30)) < 1e-6; }),
            "Falcon face: 6 holes; both motor sets line up with Kraken X60's 30° holes");
        var turned = Mounting.Holes(Mounting.Patterns[2], 45, 2, 2, 0.76, 0.196);
        Check(Math.Abs(turned[0][0] - Math.Sqrt(0.5)) < 1e-6 && Math.Abs(turned[0][1] - Math.Sqrt(0.5)) < 1e-6, "Turning the pattern turns the holes");
        var grid = Mounting.Holes(Mounting.Patterns[4], 0, 0, 0, 1.125, 0.196);
        Check(grid.Count == 20 && grid.All(p => Math.Sqrt(p[0] * p[0] + p[1] * p[1]) - 0.098 >= 1.125 / 2 + 0.03 - 1e-9) &&
            grid.All(p => Math.Abs(p[0] * 2 - Math.Round(p[0] * 2)) < 1e-9 && Math.Abs(p[1] * 2 - Math.Round(p[1] * 2)) < 1e-9 && Math.Abs(p[0]) <= 1 && Math.Abs(p[1]) <= 1),
            "MAX/ThriftyBot grid: #10 holes on the 1/2\" grid in a 2\" square, clear of the 1.125\" bearing bore (" + grid.Count + " holes)");
        Check(Mounting.Describe(Mounting.Patterns[0], 0, 4, 2, 0.76, 0.196, 4).StartsWith("4 × ⌀0.196 on a 2\" circle"), "The panel says exactly what's cut");
    }

    static Clipper2Lib.PathD Poly(System.Collections.Generic.List<double[]> points) { return new Clipper2Lib.PathD(points.Select(p => new Clipper2Lib.PointD(p[0], p[1]))); }
    static double[] Rotate(double[] p, double a) { return new[] { p[0] * Math.Cos(a) - p[1] * Math.Sin(a), p[0] * Math.Sin(a) + p[1] * Math.Cos(a) }; }
    static double Overlap(Clipper2Lib.PathD a, Clipper2Lib.PathsD b)
    {
        return Math.Abs(Clipper2Lib.Clipper.Area(Clipper2Lib.Clipper.Intersect(new Clipper2Lib.PathsD { a }, b, Clipper2Lib.FillRule.NonZero, 5)));
    }

    // Phase 1 framework: stored feature settings, team standards from the catalog, bearing hole sizes.
    static void FeatureChecks()
    {
        var p = new FeatureParams();
        p["kind"] = "gear";
        p.Set("teeth", 36);
        p["name"] = "a;b=c%d";
        var back = FeatureParams.Decode(p.Encode());
        Check(back["kind"] == "gear" && back.Number("teeth", 0) == 36 && back["name"] == "a;b=c%d" && back["missing"] == null && back.Number("missing", 7) == 7,
            "Feature settings survive storing, even with ; = % in them");
        string json = "{\"version\": 1, \"active\": \"2028-Robot\", \"robots\": [{\"name\": \"2028-Robot\", \"uuid\": \"a4daad86-5e49-4ac4-9daf-de98891b87c4\"}]," +
            "\"standards\": {\"fits\": {\"easy\": 0.004, \"normal\": 0.002, \"press\": 0.0005}, \"bearings\": [{\"name\": \"Swerve bearing\", \"od\": 1.375}, {\"name\": \"\", \"od\": 1}]}}";
        var catalog = Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)));
        Check(catalog.Standards.Normal == 0.002 && catalog.Standards.Easy == 0.004 && catalog.Standards.Bearings.Count == 1 &&
            catalog.Standards.Bearings[0].Name == "Swerve bearing", "Team standards read from the catalog; blank bearings dropped");
        var old = Catalog.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"version\": 1, \"active\": \"x\", \"robots\": []}")));
        Check(old.Standards.Normal == 0.0015 && old.Standards.Bearings.Count == 0, "A server without standards: defaults");
        var presets = BearingHoles.Presets(catalog.Standards);
        Check(presets[0].Team && presets[0].Name.Contains("Swerve") && presets.Count > 5, "Team bearings listed first");
        Check(BearingHoles.Bore(1.125, "Normal fit", TeamStandards.Defaults) == 1.1265 && BearingHoles.Bore(1.125, "Press fit", TeamStandards.Defaults) == 1.1255 &&
            BearingHoles.Bore(1.125, "Easy fit", TeamStandards.Defaults) == 1.1285 && BearingHoles.Bore(1.125, "Normal fit", catalog.Standards) == 1.127,
            "Bearing bores: outside diameter plus the team's clearance for the fit");
    }

    static void HealthChecks()
    {
        var healthy = HealthCheck.Evaluate(new HealthFacts { RobotDownloaded = true });
        Check(healthy.All(f => !f.Problem), "Nothing wrong: Healthy");
        var sick = HealthCheck.Evaluate(new HealthFacts { RobotDownloaded = true, UpdateAvailable = "9.0.0 (required)", FreeBytes = 100 * 1024 * 1024,
            WorkspaceProblems = { "30_Shooter/Plate.SLDPRT: deleted on this computer" }, MissingReferences = { @"C:\Users\x\Part1.SLDPRT" } });
        Check(sick.Count(f => f.Problem) == 4 && sick.TakeWhile(f => f.Problem).Count() == 4 && sick.Any(f => f.Text.Contains("Part1.SLDPRT")) &&
            sick.Any(f => f.Text.Contains("100 MB")), "Problems listed first, each with what to do");
        Check(HealthCheck.Evaluate(new HealthFacts { ServerProblem = "unreachable" }).Count(f => f.Problem) == 2, "Not downloaded: robot checks skipped");
        Timings.Record("Test op", 1500);
        Timings.Record("Test op", 500);
        Check(Timings.Report().Contains("Test op: last 0.5 s, slowest 1.5 s, average 1.0 s (2×)"), "Timings report " + Timings.Report());
    }

    // Parts list: buy (by vendor, part number) vs make, quantities, configurations, bought assemblies counted once.
    static void PartsChecks(string temp)
    {
        string root = Path.Combine(temp, "Parts", "2026-Robot");
        Func<string, string, PartUse> use = (relative, config) => new PartUse { Path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)), Configuration = config };
        var uses = new System.Collections.Generic.List<PartUse>();
        for (int i = 0; i < 3; i++) uses.Add(use("90_COTS/AndyMark/am-1635 500Hex Thin Collar Clamp.SLDPRT", "Default"));
        uses.Add(use("90_COTS/Hardware/Fasteners/97145A104_Retaining Ring.SLDPRT", null));
        uses.Add(use("90_COTS/REV/Motors/NEOmotor.SLDPRT", null));
        uses.Add(use("30_Shooter/Plate.SLDPRT", "Default"));
        uses.Add(use("30_Shooter/Plate.SLDPRT", "Default"));
        uses.Add(use("30_Shooter/Bracket^Shooter.SLDPRT", null));
        uses.Add(use("10_Drivetrain/Tube.SLDPRT", "Default"));
        uses.Add(use("10_Drivetrain/Tube.SLDPRT", "24in"));
        uses.Add(use("40_Climber/am-4668 2 Stage Climber.SLDASM", null));
        var rows = PartsSheet.Build(root, uses);
        Func<string, string, PartsRow> row = (name, config) => rows.Single(r => r.Name == name && r.Configuration == config);
        var collar = row("am-1635 500Hex Thin Collar Clamp", "");
        Check(collar.Buy && collar.Vendor == "AndyMark" && collar.PartNumber == "am-1635" && collar.Quantity == 3, "COTS part: vendor folder, part number, quantity");
        var ring = row("97145A104_Retaining Ring", "");
        Check(ring.Buy && ring.Vendor == "McMaster-Carr" && ring.PartNumber == "97145A104", "Hardware folder: the part number names the vendor");
        Check(row("NEOmotor", "").Vendor == "REV" && row("NEOmotor", "").PartNumber == "", "Vendor from the folder when there's no part number");
        Check(!row("Plate", "").Buy && row("Plate", "").Quantity == 2 && row("Plate", "").Vendor == "Team-made", "Team part: make, counted");
        Check(!row("Bracket", "").Buy && row("Bracket", "").Folder.Contains("inside its assembly"), "Virtual component: team-made, saved in its assembly");
        Check(row("Tube", "").Quantity == 1 && row("Tube", "24in").Quantity == 1, "Configurations are separate lines");
        Check(row("am-4668 2 Stage Climber", "").Buy && row("am-4668 2 Stage Climber", "").Vendor == "AndyMark", "Vendor-numbered assembly bought as one");
        Check(rows.TakeWhile(r => r.Buy).Count() == rows.Count(r => r.Buy), "Buy lines first");
        Check(PartsSheet.IsBoughtAssembly(root, Path.Combine(root, "90_COTS", "AndyMark", "Gearbox.SLDASM")) &&
            !PartsSheet.IsBoughtAssembly(root, Path.Combine(root, "30_Shooter", "Shooter.SLDASM")), "COTS assemblies counted once, team assemblies opened up");
        // Duplicates: the same item in two files, but not numbered pieces of one item.
        var dupUses = new System.Collections.Generic.List<PartUse> { use("90_COTS/AndyMark/am-1635 Collar.SLDPRT", null), use("90_COTS/AndyMark/am-1635 Collar (1).SLDPRT", null),
            use("30_Shooter/am-1635 Collar.SLDPRT", null), use("90_COTS/WCP/WCP-0940_1.SLDPRT", null), use("90_COTS/WCP/WCP-0940_2.SLDPRT", null),
            use("90_COTS/REV/Copy of NEO.SLDPRT", null), use("90_COTS/REV/NEO.SLDPRT", null) };
        var dups = PartsSheet.Duplicates(PartsSheet.Build(root, dupUses));
        Check(dups.Count == 2 && dups.Any(d => d.Count == 3 && d.All(r => r.Name.StartsWith("am-1635"))) && dups.Any(d => d.Any(r => r.Name == "Copy of NEO")) &&
            !dups.Any(d => d.Any(r => r.Name.StartsWith("WCP-0940"))), "Duplicates: copies and same name in two folders, not numbered pieces");
        Check(PartsSheet.Build(root, uses).Single(r => r.Name == "Plate").Uses.Count == 2, "Each line keeps its component instances (to select them)");
        string csv = PartsSheet.Csv(new[] { new PartsRow { Name = "=HYPERLINK(1)", Vendor = "A, B", Quantity = 1 } });
        Check(csv.Contains("'=HYPERLINK(1)") && csv.Contains("\"A, B\""), "CSV: no formulas, commas quoted");
    }

    // The Robot tab's file browser: only robot CAD, real folders, searchable by name or folder.
    static void RobotFileChecks(string temp)
    {
        string robot = Path.Combine(temp, "Browse", "2096-Robot");
        Action<string> make = relative =>
        {
            string path = Path.Combine(robot, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "x");
        };
        foreach (string f in new[] { Path.Combine("00_Master", "Robot.SLDASM"), Path.Combine("30_Shooter", "Shooter.SLDASM"),
            Path.Combine("30_Shooter", "Structure", "ShooterPlate.SLDPRT"), Path.Combine("30_Shooter", "Structure", "Plate.SLDDRW"),
            Path.Combine(".svn", "pristine", "Hidden.SLDPRT"), Path.Combine("30_Shooter", "~$Shooter.SLDASM"),
            Path.Combine("30_Shooter", "notes.txt"), Path.Combine("70_Docs", "readme.txt"), Path.Combine("90_COTS", "Motors", "Kraken X60.SLDPRT") })
            make(f);
        var index = RobotFileIndex.Build(robot);
        Check(index.Files.Count == 5 && !index.Files.Any(f => f.Contains(".svn") || f.Contains("~$") || f.EndsWith(".txt")), "Only robot CAD is listed: " + String.Join(", ", index.Files));
        Check(index.SubfoldersOf("").SequenceEqual(new[] { "00_Master", "30_Shooter", "90_COTS" }), "Folders without CAD (and .svn) are left out");
        Check(index.FilesIn("30_Shooter").SequenceEqual(new[] { "Shooter.SLDASM" }) && index.SubfoldersOf("30_Shooter").SequenceEqual(new[] { "Structure" }), "Folder contents");
        var shooter = index.Search("shooter");
        Check(shooter.Count == 3 && Path.GetFileName(shooter[0]) == "Shooter.SLDASM" && Path.GetFileName(shooter[1]) == "ShooterPlate.SLDPRT" && shooter[2].EndsWith("Plate.SLDDRW"),
            "Search by name first, then by folder: " + String.Join(", ", shooter));
        Check(index.Search("STRUCTURE plate").Count == 2 && index.Search("kraken").Single().EndsWith("Kraken X60.SLDPRT") && index.Search("zzz").Count == 0, "Case-insensitive, all words, folder names");
        Check(WorkspacePolicy.IsRobotFile(robot, Path.Combine(robot, "30_Shooter", "Shooter.SLDASM")) &&
            !WorkspacePolicy.IsRobotFile(robot, Path.Combine(robot, "30_Shooter", "~$Shooter.SLDASM")) &&
            !WorkspacePolicy.IsRobotFile(robot, Path.Combine(robot, "30_Shooter", "notes.txt")) &&
            !WorkspacePolicy.IsRobotFile(robot, Path.Combine(temp, "Browse", "2095-Robot", "Other.SLDPRT")) &&
            !WorkspacePolicy.IsRobotFile(robot, Path.Combine(robot, "..", "2095-Robot", "Sneaky.SLDPRT")) &&
            !WorkspacePolicy.IsRobotFile(robot, Path.Combine(robot, ".svn", "pristine", "Hidden.SLDPRT")), "Only this robot's CAD can be opened");
    }

    // The panel shows one obvious next action for the situation, never a wall of commands.
    static void PaneChecks()
    {
        var season = new WorkspaceInfo("1997-Robot", Guid.NewGuid(), false, false);
        string part = Path.Combine(season.Root, "30_Shooter", "ShooterPlate.SLDPRT");
        string asm = Path.Combine(season.Root, "30_Shooter", "Shooter.SLDASM");
        Func<WorkspaceSnapshot> fresh = () => new WorkspaceSnapshot { Info = season, Local = 10, Head = 10 };
        var now = DateTime.Now;

        var s = PaneState.Describe(null, null, null, null, false, null, now);
        Check(s.ShowOpen && s.SubmitCount == 0 && s.EditTarget == null, "Not signed in: only Open Robot");
        Check(s.NotSetUp && s.Sync.Contains("optional"), "Not signed in: the team robot is offered as optional");
        var snap = fresh();
        s = PaneState.Describe("sam", snap, null, null, false, null, now);
        Check(!s.NotSetUp, "Signed in: the team robot is set up");
        Check(s.ShowOpen && s.SyncAction == SyncAction.None && s.ActiveAction == FileAction.None && s.SubmitCount == 0 && s.Sync == "✓ Up to date" && s.SyncNote == "", "Nothing open: Open Robot; up to date needs no note");
        s = PaneState.Describe("sam", snap, null, part, true, null, now, robotOpen: true);
        Check(!s.ShowOpen && s.ActiveAction == FileAction.Edit && s.EditTarget == "ShooterPlate" && s.ActiveFile == "ShooterPlate" && s.ActiveStatus == "Free to edit" && s.ActiveHint == "" && s.ActiveTip.Contains("Start changing it"), "Free read-only part: one row, Edit, the how-to on hover");
        s = PaneState.Describe("sam", snap, null, asm, true, null, now, robotOpen: true);
        Check(s.EditTarget == "", "Assembly: generic Edit (may lock the selected part)");
        snap.Locks[part] = "sarah";
        snap.LockedSince[part] = now.AddMinutes(-5);
        s = PaneState.Describe("sam", snap, null, part, true, null, now, robotOpen: true);
        Check(s.ActiveAction == FileAction.Ask && s.ActiveStatus == "Locked by sarah" && s.ActiveTip.Contains("since") && s.ActiveHint == "" && s.ActiveTone == Tone.Bad, "Teammate's file: who, one row, since when on hover");
        Check(s.AskOwner == "sarah", "Teammate's file: offer to ask sarah for it");
        // Requests to this student come from the server; only well-formed ones are shown.
        var asked = EditRequests.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"requests\": [" +
            "{\"id\": \"a1\", \"season\": \"2026-Robot\", \"path\": \"30_Shooter/Plate.SLDPRT\", \"from\": \"sarah\"}," +
            "{\"id\": \"a2\", \"season\": \"../x\", \"path\": \"Plate.SLDPRT\", \"from\": \"eve\"}," +
            "{\"id\": \"a3\", \"season\": \"2026-Robot\", \"path\": \"../../Windows/x.SLDPRT\", \"from\": \"eve\"}]}")));
        Check(asked.Count == 1 && asked[0].From == "sarah" && asked[0].Path == "30_Shooter/Plate.SLDPRT", "Edit requests parsed, bad ones dropped");
        snap = fresh(); snap.Locks[part] = "sam"; snap.Mine.Add(part); snap.Changed.Add(part);
        s = PaneState.Describe("sam", snap, null, part, false, null, now, robotOpen: true);
        Check(s.ActiveAction == FileAction.None && s.SubmitCount == 1 && s.ActiveStatus == "✎ Editing · saved" && s.Work.Single().Name == "ShooterPlate.SLDPRT" && s.Work[0].State == "ready" && s.WorkSummary == "1 ready", "Editing: Submit 1");
        snap = fresh(); snap.Head = 12; snap.Incoming.Add("r11 sarah: intake"); snap.Incoming.Add("r12 sarah: arm");
        s = PaneState.Describe("sam", snap, null, part, true, null, now, robotOpen: true);
        Check(s.SyncAction == SyncAction.CloseAndUpdate && !s.CanAutoUpdate && s.Sync == "⬇ 2 updates waiting" && s.SyncNote == "Close the robot's files to get them." && s.SyncTip.Contains("r11"), "Teammate changes with robot open: Close & Update");
        s = PaneState.Describe("sam", snap, null, null, false, null, now);
        Check(s.CanAutoUpdate && s.SyncAction == SyncAction.None && s.Sync == "⬇ Getting 2 updates…", "Nothing open: teammate changes come in by themselves");
        // A new Library part (mentor upload) with nothing new in the robot still comes down.
        var librarySeason = new WorkspaceInfo("Library", Guid.NewGuid(), false, true);
        var lib = new WorkspaceSnapshot { Info = librarySeason, Local = 5, Head = 6 };
        lib.Incoming.Add("#6 mentor1: Add bracket");
        var robotNow = fresh();
        s = PaneState.Describe("sam", robotNow, lib, null, false, null, now);
        Check(s.CanAutoUpdate && s.Sync == "⬇ Getting 1 update…" && s.SyncTip.Contains("Library #6"), "Library-only news is fetched too");
        s = PaneState.Describe("sam", robotNow, lib, part, true, null, now, robotOpen: true);
        Check(s.SyncAction == SyncAction.CloseAndUpdate, "Library-only news with the robot open: Close & Update");
        lib.New.Add(Path.Combine(librarySeason.Root, "Mine.SLDPRT"));
        s = PaneState.Describe("sam", robotNow, lib, null, false, null, now);
        Check(!s.CanAutoUpdate && s.SyncNote.Contains("Submit your Library changes first"), "Library news waits for the Library's own unsubmitted work");
        snap.PendingSubmit = true;
        s = PaneState.Describe("sam", snap, null, null, false, null, now);
        Check(s.InterruptedSubmit, "Interrupted Submit is shown with Submit to settle it");
        snap.PendingSubmit = false;
        snap.New.Add(Path.Combine(season.Root, "New.SLDPRT"));
        s = PaneState.Describe("sam", snap, null, null, false, null, now);
        Check(!s.CanAutoUpdate && s.SyncAction == SyncAction.None && s.SyncNote == "Submit your work first, then they come in." && s.SubmitCount == 1, "Own unsubmitted work: Submit first, said plainly");
        WorkChecks(season, part, asm, fresh);
    }

    // My work, the open file's one-line status, and the file tree's marks: what a student sees at a glance.
    static void WorkChecks(WorkspaceInfo season, string part, string asm, Func<WorkspaceSnapshot> fresh)
    {
        var now = DateTime.Now;
        string hood = Path.Combine(season.Root, "30_Shooter", "Hood.SLDPRT"), mount = Path.Combine(season.Root, "50_Vision", "Camera Mount.SLDPRT");
        string gear = Path.Combine(season.Root, "30_Shooter", "Hood Gear.SLDPRT"), flywheel = Path.Combine(season.Root, "30_Shooter", "Flywheel Plate.SLDPRT");
        var snap = fresh();
        foreach (string f in new[] { part, hood, asm }) { snap.Mine.Add(f); snap.Locks[f] = "sam"; }
        snap.Changed.Add(hood);
        snap.New.Add(mount);
        var requests = new[] { new EditRequests.Request { Id = "r1", Season = season.Name, Path = "30_Shooter/Hood.SLDPRT", From = "sarah" } };
        var s = PaneState.Describe("sam", snap, null, part, false, null, now, activeDirty: true, robotOpen: true, requests: requests, unsaved: new[] { asm });
        Check(String.Join(",", s.Work.Select(w => w.Name + ":" + w.State)) == "Shooter.SLDASM:unsaved,ShooterPlate.SLDPRT:unsaved,Hood.SLDPRT:ready,Camera Mount.SLDPRT:new",
            "My work: unsaved first, then what Submit sends: " + String.Join(",", s.Work.Select(w => w.Name + ":" + w.State)));
        Check(s.SubmitCount == 2 && s.Unchanged == 0 && s.HasLocks, "Submit counts saved and new files; unsaved locked files aren't 'unchanged'");
        Check(s.WorkSummary == "2 unsaved · 1 ready · 1 new", "My work collapsed: one summary line, " + s.WorkSummary);
        Check(s.Requests == "✋ sarah is waiting for Hood" && s.AnyoneWaiting, "A request shows even while My work is collapsed");
        Check(s.Work.Single(w => w.WaitingFor != null).Name == "Hood.SLDPRT" && s.AnyoneWaiting && s.Work.First(w => w.Name == "Hood.SLDPRT").WaitingFor == "sarah",
            "A teammate's request shows on the file it's about");
        Check(s.ActiveStatus == "✎ Editing · unsaved" && s.ActiveHint == "" && s.ActiveFile == "ShooterPlate", "Editing a part: one row, no hint");
        s = PaneState.Describe("sam", snap, null, asm, false, null, now, activeDirty: true, robotOpen: true);
        Check(s.ActiveStatus == "✎ Editing · unsaved" && s.ActiveHint == "", "Editing an assembly: no save tip (CAD Hub handles read-only parts a rebuild changed)");
        s = PaneState.Describe("sam", snap, null, asm, false, null, now, robotOpen: true);
        Check(s.ActiveHint == "" && s.Unchanged == 2, "No save tip when nothing's unsaved; locked untouched files can be given back");
        Check(s.Work.Last().State == "unchanged" && s.Work.Last().Tone == Tone.Muted && s.WorkSummary == "1 ready · 1 new · 2 unchanged", "Untouched locked files last, muted");

        // Health from the last save: on the file's row and first in the summary, never anything that stops Submit.
        var health = new System.Collections.Generic.Dictionary<string, FileHealth>(StringComparer.OrdinalIgnoreCase)
        {
            [hood] = new FileHealth { RebuildProblems = 2 },
            [mount] = new FileHealth(),
        };
        health[hood].Missing.Add(Path.Combine(season.Root, "Gone", "Spacer.SLDPRT"));
        s = PaneState.Describe("sam", snap, null, null, false, null, now, health: health);
        var hoodRow = s.Work.Single(w => w.Path == hood);
        Check(hoodRow.Health != null && hoodRow.Health.Summary == "2 rebuild problems, 1 missing file" && hoodRow.Health.Advice.Contains("Spacer.SLDPRT"),
            "A saved file's problems show on its row, with what to do");
        Check(s.Work.Single(w => w.Path == mount).Health == null && s.WorkSummary.StartsWith("⚠ 1 to check · "), "Healthy files say nothing; the summary leads with what to check");
        Check(s.SubmitCount == 2, "Health never changes what Submit sends");

        // The bell: only what can be acted on, and only while it still can be.
        s = PaneState.Describe("sam", snap, null, null, false, null, now, requests: requests);
        Check(s.Notices.Count == 1 && s.Notices[0].Kind == NoticeKind.Request && s.Notices[0].RequestId == "r1" && s.Notices[0].Text == "sarah is waiting for Hood",
            "A teammate's request is under the bell");
        string gearbox = Path.Combine(season.Root, "10_Drivetrain", "Gearbox Plate.SLDPRT"), taken = Path.Combine(season.Root, "10_Drivetrain", "Bellypan.SLDPRT");
        snap.Locks[taken] = "ben";
        var freed = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [gearbox] = "sarah", [taken] = "sarah" };
        s = PaneState.Describe("sam", snap, null, null, false, null, now, requests: requests, freed: freed);
        Check(s.Notices.Count == 2 && s.Notices[1].Kind == NoticeKind.Freed && s.Notices[1].Path == gearbox && s.Notices[1].Text == "Gearbox Plate is free now (sarah gave it back)",
            "A freed file is under the bell until someone else takes it");
        snap.Mine.Remove(hood);
        s = PaneState.Describe("sam", snap, null, null, false, null, now, requests: requests, freed: freed);
        Check(s.Notices.All(n => n.Kind == NoticeKind.Freed), "A request goes once the file isn't this student's any more");
        Check(PaneState.Describe("sam", fresh(), null, null, false, null, now).Notices.Count == 0, "Nothing to act on: no notices");

        // A teammate's newer version: on the open file and in the tree.
        snap = fresh();
        snap.Head = 11;
        snap.Incoming.Add("#11 sarah: hood gear");
        snap.IncomingFiles[gear] = "sarah";
        s = PaneState.Describe("sam", snap, null, gear, true, null, now, robotOpen: true);
        Check(s.ActiveStatus == "⬇ Newer version from sarah" && s.ActiveHint == "" && s.ActiveTip.Contains("get it before you change this") && s.EditTarget == "Hood Gear", "Out-of-date file says so");
        s = PaneState.Describe("sam", snap, null, gear, true, "timed out", now.AddMinutes(-3), robotOpen: true);
        Check(s.Sync == "⚠ Offline" && s.SyncNote.StartsWith("Keep working on files you've locked") && s.SyncTip.Contains("timed out") && !s.CanAutoUpdate, "Offline: what still works, the reason on hover");
        s = PaneState.Describe("sam", null, null, null, false, "no route", now);
        Check(s.Sync == "⚠ Offline" && s.SyncNote.Contains("Submit and updates wait"), "Offline before any check: same state, same words");
        snap = fresh(); snap.Locks[gear] = "sarah";
        s = PaneState.Describe("sam", snap, null, gear, true, null, now, activeDirty: true, robotOpen: true);
        Check(s.ActiveTone == Tone.Warn && s.ActiveHint.StartsWith("⚠ Your changes here can't be saved") && s.ActiveAction == FileAction.Ask, "Changed a teammate's file: the problem gets its own line");
        snap = fresh();
        s = PaneState.Describe("sam", snap, null, gear, true, null, now, activeDirty: true, robotOpen: true);
        Check(s.ActiveStatus == "Changed · Ctrl+S locks it" && s.ActiveHint == "" && s.ActiveTone == Tone.Info && s.ActiveAction == FileAction.Edit,
            "Changed but not locked: Ctrl+S will lock it (no warning, no Save As), Edit still there");
        snap = fresh(); snap.Mine.Add(gear); snap.Locks[gear] = "sam";
        s = PaneState.Describe("sam", snap, null, gear, true, null, now, robotOpen: true);
        Check(s.ActiveStatus == "✎ Editing · locked for you" && s.ActiveHint == "" && s.ActiveAction == FileAction.None, "Locked when editing started: no warning, nothing to click");
        string experiment = Path.Combine(WorkspaceInfo.BaseFolder, "Experiments", "Gear (experiment).SLDPRT");
        s = PaneState.Describe("sam", snap, null, experiment, false, null, now, robotOpen: true);
        Check(s.ActiveStatus == "Experimental copy · not part of the robot" && s.ActiveTone == Tone.Muted && s.ActiveHint == "", "An experimental copy says what it is");

        // The file tree: who, on the row; folders add it up.
        snap = fresh();
        snap.Mine.Add(hood); snap.Locks[hood] = "sam"; snap.Changed.Add(hood);
        snap.Locks[flywheel] = "sarah"; snap.LockedSince[flywheel] = now.AddMinutes(-30);
        snap.Locks[part] = "sam"; // the same account, another computer
        snap.IncomingFiles[gear] = "ben";
        snap.IncomingFiles[Path.Combine(season.Root, "30_Shooter")] = "ben"; // a folder change isn't a file
        snap.New.Add(mount);
        Func<string, FileStatus> of = p => RobotFileStatus.Of(snap, p, "sam", now);
        Check(of(hood).Mark == FileMark.Mine && of(hood).Detail == "you · not submitted", "Tree: mine, with unsubmitted changes");
        Check(of(flywheel).Mark == FileMark.Theirs && of(flywheel).Detail == "sarah" && of(flywheel).Owner == "sarah" && of(flywheel).Tip.Contains("since"), "Tree: teammate's name on the row");
        Check(of(part).Mark == FileMark.MineElsewhere, "Tree: my lock from another computer");
        Check(of(gear).Mark == FileMark.Incoming && of(gear).Detail == "newer from ben", "Tree: newer version waiting");
        Check(of(mount).Mark == FileMark.New && of(asm).Mark == FileMark.None && of(asm).Detail == "", "Tree: new file; untouched file plain");
        var shooter = RobotFileStatus.Summarize(snap, Path.Combine(season.Root, "30_Shooter"), "sam");
        Check(shooter.Mine == 1 && shooter.Theirs == 1 && shooter.Incoming == 1 && shooter.New == 0 && shooter.Text == "✎1  🔒1  ⬇1",
            "Folder summary: " + shooter.Text);
        Check(RobotFileStatus.Summarize(snap, Path.Combine(season.Root, "30_Shoot"), "sam").Text == "", "Folder summary doesn't match a longer sibling name");
    }

    // The Submit window's preflight: every predictable problem, as structured issues with the right fix buttons.
    static void SubmitChecks(string temp)
    {
        string previous = Environment.CurrentDirectory;
        Environment.CurrentDirectory = temp; // Off Windows the base folder is relative; keep it inside the test folder.
        var season = new WorkspaceInfo("1999-Robot", Guid.NewGuid(), false, false);
        string root = season.Root;
        try
        {
            Func<string, string> file = relative =>
            {
                string path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "cad");
                return path;
            };
            string existing = file(Path.Combine("10_Drivetrain", "Frame", "24in2x1.SLDPRT"));
            string duplicate = file(Path.Combine("30_Shooter", "Bearings", "24in2x1.SLDPRT"));
            string shooter = file(Path.Combine("30_Shooter", "Shooter.SLDASM"));
            string camera = file(Path.Combine("30_Shooter", "CameraMount.SLDPRT"));
            string plate = file(Path.Combine("30_Shooter", "ShooterPlate.SLDPRT"));
            string outside = Path.Combine(temp, "Desktop", "REV_Gearbox.SLDASM");
            Directory.CreateDirectory(Path.GetDirectoryName(outside));
            File.WriteAllText(outside, "cad");
            string interconnect = Path.Combine(temp, "swtemp", "Imported.SLDPRT");

            var plan = new SubmitPlan();
            plan.Items.Add(new SubmitItem { Kind = SubmitKind.Modified, Path = shooter, Workspace = season });
            plan.Items.Add(new SubmitItem { Kind = SubmitKind.New, Path = camera, Workspace = season });
            plan.Items.Add(new SubmitItem { Kind = SubmitKind.ReleaseOnly, Path = plate, Workspace = season });
            var references = new System.Collections.Generic.Dictionary<string, string[]> { { shooter, new[] { camera, outside } } };
            var teamReferences = new System.Collections.Generic.Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var documents = new System.Collections.Generic.List<OpenDocument>();
            var locks = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var acknowledged = new System.Collections.Generic.HashSet<string>();
            Func<string[], System.Collections.Generic.List<SubmitIssue>> run = chosen => SubmitCheck.Run(new SubmitCheckInput
            {
                Plan = plan, Selected = new System.Collections.Generic.HashSet<string>(chosen, StringComparer.OrdinalIgnoreCase),
                Workspaces = new[] { season }, Documents = documents, LockedBy = locks, User = "sarah", Acknowledged = acknowledged,
                References = path => references.ContainsKey(path) ? references[path] : new string[0],
                TeamReferences = path => teamReferences.ContainsKey(path) ? teamReferences[path] : new string[0], TempFolder = Path.Combine(temp, "swtemp"),
            });

            var issues = run(new[] { shooter, plate });
            Check(issues.Count == 2 && issues.All(x => x.Blocking), "Expected outside reference + unchecked new file");
            var needs = issues.Single(x => x.Key == "needs:" + camera);
            Check(needs.Actions.SequenceEqual(new[] { IssueAction.IncludeFile }) && needs.Title == "Shooter.SLDASM needs CameraMount.SLDPRT",
                "Unchecked referenced file must offer Include, never Leave it out");
            var away = issues.Single(x => x.Key == "outside:" + shooter);
            Check(away.Actions.Contains(IssueAction.ImportIntoRobot) && away.Other == outside, "Outside reference must offer Import into robot");

            references[shooter] = new[] { camera };
            Check(run(new[] { shooter, camera, plate }).Count == 0, "Clean submission reported issues");
            Check(SubmitCheck.SubmitLabel(plan.Items) == "Submit 2" && SubmitCheck.SubmitLabel(plan.Items.Where(x => x.Kind == SubmitKind.ReleaseOnly)) == "Release 1",
                "Submit button count");

            plan.Items.Add(new SubmitItem { Kind = SubmitKind.New, Path = duplicate, Workspace = season });
            var same = run(new[] { duplicate }).Single();
            Check(same.Blocking && same.Other == existing && same.Actions.SequenceEqual(new[] { IssueAction.ShowFile, IssueAction.ShowOther }),
                "Duplicate name: show both files, no automatic rename");
            Check(run(new[] { shooter, camera }).Count == 0, "Unchecked duplicate still reported");

            // Only writable robot documents are saved; read-only team files are locked first; unrelated files are left alone.
            documents.Add(new OpenDocument { Path = shooter, Title = "Shooter", Dirty = true });
            documents.Add(new OpenDocument { Path = plate, Title = "ShooterPlate", Dirty = true, ReadOnly = true });
            documents.Add(new OpenDocument { Path = existing, Title = "24in2x1", Dirty = true, ReadOnly = true });
            documents.Add(new OpenDocument { Path = Path.Combine(root, "00_Master", "Robot.SLDASM"), Title = "Robot", Dirty = true, ReadOnly = true });
            documents.Add(new OpenDocument { Path = outside, Title = "REV_Gearbox", Dirty = true });
            locks[existing] = "imdad";
            issues = run(new[] { shooter, camera });
            var save = issues.Single(x => x.Key == "save");
            Check(save.Blocking && save.Files.SequenceEqual(new[] { shooter }) && save.Actions.SequenceEqual(new[] { IssueAction.SaveDocuments }),
                "Save must cover only writable robot documents");
            var readOnly = issues.Single(x => x.Key == "readonly:" + plate);
            Check(!readOnly.Blocking && readOnly.Actions.SequenceEqual(new[] { IssueAction.LockFile }), "Read-only unsaved part must offer Lock, not Save");
            Check(!issues.Single(x => x.Key == "locked:" + existing).Actions.Any(), "Someone else's file offered a fix");
            Check(issues.Count == 3, "Rebuilt read-only assembly or outside document reported");
            documents.Clear();

            // A reference to a CAD file that exists nowhere is reported, never skipped silently; "Submit anyway" acknowledges it.
            references[shooter] = new[] { camera, Path.Combine(temp, "Gone", "Lost Bracket.SLDPRT") };
            var lost = run(new[] { shooter, camera }).Single();
            Check(lost.Blocking && lost.Key.StartsWith("missing:" + shooter + ":") && lost.Title.Contains("isn't on this computer") && lost.Description.Contains("Lost Bracket"),
                "Unresolved reference reported");
            acknowledged.Add(lost.Key);
            Check(run(new[] { shooter, camera }).Count == 0, "Acknowledged missing reference");
            references[shooter] = new[] { camera, Path.Combine(temp, "Gone", "Other Bracket.SLDPRT") };
            Check(run(new[] { shooter, camera }).Single().Description.Contains("Other Bracket"), "Submit anyway doesn't cover a different missing file found later");
            references[shooter] = new[] { camera, Path.Combine(temp, "Gone", "table.xlsx") };
            Check(run(new[] { shooter, camera }).Count == 0, "Non-CAD dependency is a documented limit, not an issue");
            // Problems already in the team's version of a changed file aren't the student's doing: they never block.
            string inherited = Path.Combine(temp, "Elsewhere", "Part1.SLDPRT"), imported = Path.Combine(Path.GetDirectoryName(interconnect), "PDH.step.SLDPRT");
            references[shooter] = new[] { camera, inherited, imported };
            teamReferences[shooter] = new[] { inherited, imported };
            Check(run(new[] { shooter, camera }).Count == 0, "Missing/temporary references inherited from the team's version blocked Submit");
            references[shooter] = new[] { camera, inherited, imported, Path.Combine(temp, "Gone", "My New Bracket.SLDPRT") };
            var added = run(new[] { shooter, camera }).Single();
            Check(added.Description.Contains("My New Bracket") && !added.Description.Contains("Part1"), "Only the newly added missing reference is reported");
            teamReferences.Clear();
            // Rebuild problems: a warning about the file being submitted, never blocking.
            documents.Add(new OpenDocument { Path = shooter, Title = "Shooter.SLDASM", RebuildProblems = 3 });
            var rebuild = run(new[] { shooter, camera }).Where(x => x.Key.StartsWith("rebuild:")).ToList();
            Check(rebuild.Count == 1 && !rebuild[0].Blocking && rebuild[0].Title.Contains("3 rebuild problems"), "Rebuild problems shown, not blocking");
            Check(!run(new[] { camera }).Any(x => x.Key.StartsWith("rebuild:")), "Rebuild problems only for files being submitted");
            documents.Clear();
            // Virtual components live inside their assembly (SOLIDWORKS unpacks them to temp while it's open): never an issue.
            references[shooter] = new[] { camera, Path.Combine(Path.GetDirectoryName(interconnect), "Belt1-4^Shooter.SLDPRT"),
                Path.Combine(temp, "Gone", "Part6^Shooter.SLDPRT") };
            Check(run(new[] { shooter, camera }).Count == 0, "Virtual components flagged as temporary or missing");
            // Imported-only parts need an explicit "Submit anyway"; missing files and mentor problems never block the rest.
            references[shooter] = new[] { camera, interconnect };
            var temporary = run(new[] { shooter, camera }).Single();
            Check(temporary.Key.StartsWith(SubmitCheck.TemporaryKey) && temporary.Blocking && temporary.Actions.SequenceEqual(new[] { IssueAction.SubmitAnyway }), "Temporary reference");
            acknowledged.Add(temporary.Key);
            Check(run(new[] { shooter, camera }).Count == 0, "Acknowledged warning still blocks");
            plan.Restore.Add(new SubmitItem { Kind = SubmitKind.Modified, Path = Path.Combine(root, "Gone.SLDPRT"), Workspace = season, Reason = "Missing" });
            plan.Blocked.Add("Odd — needs mentor repair");
            issues = run(new[] { shooter, camera });
            Check(issues.Count == 2 && !issues.Any(x => x.Blocking) && issues.Any(x => x.Actions.Contains(IssueAction.RestoreFiles)), "Missing files must offer Restore without blocking");
        }
        finally
        {
            Environment.CurrentDirectory = previous;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
