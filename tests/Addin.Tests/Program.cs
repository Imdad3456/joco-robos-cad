// Add-in checks that run without SOLIDWORKS or Windows: FRCDesignLib's rules and Onshape signing, update offers, diagnostics, and
// the math behind the modeling tools. Run: dotnet run --project tests/Addin.Tests (CI runs this on every push). SOLIDWORKS behavior
// itself is tested by hand with TESTING.md.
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

    static void Main()
    {
        FrcRulesTests.Run(Check);
        UpdateChecks();
        FrcChoiceChecks();
        DiagnosticsChecks();
        ToolChecks();
        FeatureChecks();
        PowertrainChecks();
        MountingChecks();
        Console.WriteLine("PASS: " + assertions + " add-in checks");
    }

    // Which published installers are offered, and the update feed's latest.json (server/joco.py writes it).
    static void UpdateChecks()
    {
        string sha = new string('a', 64);
        Func<string, string, string, AddinRelease> release = (v, f, h) => new AddinRelease { Version = v, File = f, Sha256 = h };
        var v05 = new Version(0, 5, 0);
        Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.6.0.exe", sha), v05) != null, "Newer add-in not offered");
        Check(Updater.Offer(release("0.10.0", "JOCO-ROBOS-CAD-Setup-0.10.0.exe", sha), new Version(0, 9, 0)) != null, "Version compared as text");
        Check(Updater.Offer(release("0.5.0", "JOCO-ROBOS-CAD-Setup-0.5.0.exe", sha), v05) == null, "Same version offered");
        Check(Updater.Offer(release("0.4.0", "JOCO-ROBOS-CAD-Setup-0.4.0.exe", sha), v05) == null, "Downgrade offered");
        Check(Updater.Offer(release("0.6.0", "..\\evil.exe", sha), v05) == null, "Unsafe installer name offered");
        Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.7.0.exe", sha), v05) == null, "Mismatched installer version offered");
        Check(Updater.Offer(release("0.6.0", "JOCO-ROBOS-CAD-Setup-0.6.0.exe", "xyz"), v05) == null, "Missing checksum offered");
        Check(Updater.Offer(null, v05) == null, "Nothing published but offered");
        var latest = UpdateFeed.Parse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "{\"version\": \"2.1.0\", \"file\": \"JOCO-ROBOS-CAD-Setup-2.1.0.exe\", \"sha256\": \"" + sha + "\", \"size\": 123, \"required\": false}")));
        Check(latest.Version == "2.1.0" && latest.File == "JOCO-ROBOS-CAD-Setup-2.1.0.exe" && latest.Sha256 == sha && !latest.Required, "latest.json read");
        Check(Updater.Offer(latest, new Version(2, 0, 0)) != null, "Published 2.1.0 offered to 2.0.0");
        Check(UpdateFeed.Parse(new MemoryStream(new byte[0])) == null, "Empty latest.json: nothing published");
    }

    // FRCDesignLib's option rules as the parts browser shows them.
    static void FrcChoiceChecks()
    {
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
    }

    static void DiagnosticsChecks()
    {
        string report = Diagnostics.Sanitize("Authorization: Basic c2FyYWg6c2VjcmV0MTIz\npassword=hunter2hunter2 ok\ncode K7QM-3XRP-9TDW here\n" +
            "https://sarah:pw123@cad.imdad.stream/svn\nX-Joco-Token: abcdef0123456789\nr42 sarah: Added camera mount");
        Check(!report.Contains("c2FyYWg6") && !report.Contains("hunter2") && !report.Contains("K7QM") && !report.Contains("pw123") &&
            !report.Contains("abcdef0123456789") && report.Contains("Added camera mount") && report.Contains("cad.imdad.stream"), "Diagnostics keep no secrets: " + report);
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

    // Stored feature settings, team standards, bearing hole sizes.
    static void FeatureChecks()
    {
        var p = new FeatureParams();
        p["kind"] = "gear";
        p.Set("teeth", 36);
        p["name"] = "a;b=c%d";
        var back = FeatureParams.Decode(p.Encode());
        Check(back["kind"] == "gear" && back.Number("teeth", 0) == 36 && back["name"] == "a;b=c%d" && back["missing"] == null && back.Number("missing", 7) == 7,
            "Feature settings survive storing, even with ; = % in them");
        var standards = new TeamStandards { Easy = 0.004, Normal = 0.002 };
        standards.Bearings.Add(new BearingPreset { Name = "Swerve bearing", OutsideDiameter = 1.375 });
        var presets = BearingHoles.Presets(standards);
        Check(presets[0].Team && presets[0].Name.Contains("Swerve") && presets.Count > 5, "Team bearings listed first");
        Check(BearingHoles.Bore(1.125, "Normal fit", TeamStandards.Defaults) == 1.1265 && BearingHoles.Bore(1.125, "Press fit", TeamStandards.Defaults) == 1.1255 &&
            BearingHoles.Bore(1.125, "Easy fit", TeamStandards.Defaults) == 1.1285 && BearingHoles.Bore(1.125, "Normal fit", standards) == 1.127,
            "Bearing bores: outside diameter plus the team's clearance for the fit");
    }
}
