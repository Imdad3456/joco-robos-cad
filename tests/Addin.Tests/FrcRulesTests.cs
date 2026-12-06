// FRCDesignLib rules for imports made without the team server (FrcRules.cs). The same cases as server/tests/frcdesign_test.py,
// so the add-in and the server agree on configurations and file names; the reference strings come from the server's code.
using System;
using System.Collections.Generic;
using System.Linq;
using JocoRobos.Cad;

static class FrcRulesTests
{
    static Dictionary<string, object> P(string json) { return (Dictionary<string, object>)MiniJson.Parse(json.Replace('\'', '"')); }

    static Dictionary<string, string> D(params string[] pairs)
    {
        var result = new Dictionary<string, string>();
        for (int i = 0; i < pairs.Length; i += 2) result[pairs[i]] = pairs[i + 1];
        return result;
    }

    static bool Same(Dictionary<string, string> a, Dictionary<string, string> b)
    {
        return a.Count == b.Count && a.All(pair => b.ContainsKey(pair.Key) && b[pair.Key] == pair.Value);
    }

    static string Show(Dictionary<string, string> d) { return "{" + String.Join(", ", d.Select(p => p.Key + "=" + p.Value)) + "}"; }

    static bool Refused(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    internal static void Run(Action<bool, string> check)
    {
        var size = P("{'id': 'Size', 'name': 'Size', 'type': 'enum', 'default': 'S', 'options': [{'id': 'S', 'name': 'Small'}, {'id': 'M', 'name': 'Medium'}, {'id': 'L', 'name': 'Large'}, {'id': 'XL', 'name': 'Extra'}]}");
        // "Big hex" only for L..XL; "Hex" only when Size is M.
        var bore = P("{'id': 'Bore', 'name': 'Bore', 'type': 'enum', 'default': 'Round', 'options': [{'id': 'Round', 'name': 'Round'}, {'id': 'Hex', 'name': 'Hex'}, {'id': 'Big', 'name': 'Big hex'}]," +
            "'optionConditions': [{'type': 'range', 'start': 'Big', 'end': 'Big', 'condition': {'type': 'range', 'id': 'Size', 'start': 'L', 'end': 'XL'}}," +
            "{'type': 'list', 'controlledOptions': ['Hex'], 'condition': {'type': 'equal', 'id': 'Size', 'value': 'M'}}]}");
        var flange = P("{'id': 'Flange', 'name': 'Flange', 'type': 'boolean', 'default': 'true', 'condition': {'type': 'logical', 'operation': 'OR', 'children': " +
            "[{'type': 'equal', 'id': 'Size', 'value': 'M'}, {'type': 'range', 'id': 'Size', 'start': 'L', 'end': 'XL'}]}}");
        var width = P("{'id': 'Width', 'name': 'Width', 'type': 'quantity', 'default': '0.5 in'}"); // No unit data: stays fixed.
        var length = P("{'id': 'Length', 'name': 'Length', 'type': 'quantity', 'quantityType': 'LENGTH', 'default': '0.0254 m', 'defaultValue': 1, 'min': 0, 'max': 36, 'unit': 'inch'}");
        var teeth = P("{'id': 'Teeth', 'name': 'Teeth', 'type': 'quantity', 'quantityType': 'INTEGER', 'default': '64', 'defaultValue': 64, 'min': 0, 'max': 255, 'unit': ''}");
        var parameters = new List<Dictionary<string, object>> { size, bore, flange, width };
        var choices = parameters.Select(FrcRules.Choice).ToList();
        Func<string, string> boreFor = s => String.Join(",", choices[1].VisibleOptions(D("Size", s), choices).Select(o => o.Id));
        check(boreFor("S") == "Round", "small: only round bore");
        check(boreFor("M") == "Round,Hex", "medium: hex appears");
        check(boreFor("XL") == "Round,Big", "range rule: big hex for L..XL");
        check(Same(FrcRules.Normalize(parameters, D()), D("Size", "S", "Bore", "Round", "Width", "0.5 in")), "defaults; flange hidden for S: " + Show(FrcRules.Normalize(parameters, D())));
        check(Same(FrcRules.Normalize(parameters, D("Size", "L", "Bore", "Big")), D("Size", "L", "Bore", "Big", "Flange", "true", "Width", "0.5 in")), "big hex allowed for L");
        check(FrcRules.Normalize(parameters, D("Size", "S", "Bore", "Big"))["Bore"] == "Round", "hidden option falls back to default");
        check(FrcRules.Normalize(parameters, D("Size", "M", "Flange", "false"))["Flange"] == "false", "visible boolean honored");
        check(Refused(() => FrcRules.Normalize(parameters, D("Size", "Nope"))) && Refused(() => FrcRules.Normalize(parameters, D("Width", "2 in"))), "bad choices refused");

        // Custom lengths: typed in inches, sent to Onshape in meters; the default keeps its exact text.
        var numbers = new List<Dictionary<string, object>> { length, teeth };
        var lengthChoice = FrcRules.Choice(length);
        check(lengthChoice.Kind == "number" && lengthChoice.Unit == "in" && lengthChoice.Default == "1" && lengthChoice.Max == "36", "length choice in inches");
        check(FrcRules.Choice(width).Kind == "fixed", "quantity without unit data stays fixed");
        check(Same(FrcRules.Normalize(numbers, D()), D("Length", "0.0254 m", "Teeth", "64")), "number defaults unchanged");
        check(FrcRules.Normalize(numbers, D("Length", "1.0"))["Length"] == "0.0254 m", "typed default = default text");
        check(Same(FrcRules.Normalize(numbers, D("Length", "2.5", "Teeth", "36")), D("Length", "0.0635 m", "Teeth", "36")), "custom length in meters");
        check(FrcRules.Normalize(numbers, D("Length", "0,196"))["Length"] == "0.0049784 m", "decimal comma accepted");
        foreach (var bad in new[] { D("Length", "40"), D("Length", "-1"), D("Length", "abc"), D("Length", "nan"), D("Teeth", "3.5") })
            check(Refused(() => FrcRules.Normalize(numbers, bad)), "accepted " + Show(bad));

        check(FrcRules.LibraryPath("Hex Shaft (VEX)", "Shafts", numbers, D("Length", "0.0635 m", "Teeth", "64"), "abcdef") ==
            "FRCDesignLib/Shafts/Hex Shaft (VEX) (Length 2.5in).SLDPRT", "custom length in the file name");
        check(FrcRules.LibraryPath("Hex Shaft (VEX)", "Shafts", numbers, D("Length", "0.0254 m"), "abcdef") == "FRCDesignLib/Shafts/Hex Shaft (VEX).SLDPRT", "default length: plain name");

        // Box tubes mark Length "cosmetic": editable, but left out at its default.
        var cosmetic = P("{'id': 'Length', 'name': 'Length', 'type': 'quantity', 'quantityType': 'LENGTH', 'default': '0.0762 m', 'defaultValue': 3, 'min': 0, 'max': 47, 'unit': 'inch', 'isCosmetic': true}");
        var typeParameter = P("{'id': 'Type', 'name': 'Size', 'type': 'enum', 'default': 'S', 'options': [{'id': 'S', 'name': 'Small'}, {'id': 'M', 'name': 'Medium'}]}");
        var tube = new List<Dictionary<string, object>> { typeParameter, cosmetic };
        check(Same(FrcRules.Normalize(tube, D("Length", "3")), D("Type", "S")), "cosmetic default not sent");
        check(Same(FrcRules.Normalize(tube, D("Length", "24")), D("Type", "S", "Length", "0.6096 m")), "custom tube length sent");

        // Since late 2026 FRCDesignLib writes defaults in the parameter's unit ("3 in"), not meters: still editable, same results.
        var inchLength = P("{'id': 'Length', 'name': 'Length', 'type': 'quantity', 'quantityType': 'LENGTH', 'default': '3 in', 'defaultValue': 3, 'min': 0, 'max': 47, 'unit': 'inch', 'isCosmetic': true}");
        var offset = P("{'id': 'Hole_Offset', 'name': 'Hole Offset', 'type': 'quantity', 'quantityType': 'LENGTH', 'default': '0.5 in', 'defaultValue': 0.5, 'min': 0, 'max': 0.5, 'unit': 'inch'}");
        var inches = new List<Dictionary<string, object>> { typeParameter, inchLength, offset };
        check(FrcRules.Choice(inchLength).Kind == "number" && FrcRules.Choice(inchLength).Default == "3" && FrcRules.Choice(offset).Max == "0.5", "inch defaults are editable");
        check(Same(FrcRules.Normalize(inches, D("Length", "24", "Hole_Offset", "0.25")), D("Type", "S", "Length", "0.6096 m", "Hole_Offset", "0.00635 m")), "inch-default lengths sent in meters");
        check(Same(FrcRules.Normalize(inches, D()), D("Type", "S", "Hole_Offset", "0.5 in")), "defaults kept as FRCDesignLib wrote them");
        check(FrcRules.LibraryPath("Hex Shaft (VEX)", "Shafts", inches.Skip(1).ToList(), D("Length", "0.6096 m", "Hole_Offset", "0.5 in"), "abcdef") ==
            "FRCDesignLib/Shafts/Hex Shaft (VEX) (Length 24in).SLDPRT", "file name from an inch default");
        string rangeMessage = null;
        try { FrcRules.Normalize(inches, D("Hole_Offset", "2")); } catch (InvalidOperationException exception) { rangeMessage = exception.Message; }
        check(rangeMessage != null && rangeMessage.Contains("between 0 and 0.5 in"), "range still enforced: " + rangeMessage);

        // Reference values computed with server/frcdesign.py.
        check(FrcRules.Fingerprint("x", "m", D("Length", "0.0635 m", "Teeth", "64")) == "a2e2af1dcdcebbb213e559ee", "fingerprint matches the server");
        var sizes = new List<Dictionary<string, object>> { P("{'id': 'Size', 'name': 'Size', 'type': 'enum', 'default': 'S', 'options': [{'id': 'S', 'name': 'Small'}, {'id': 'L', 'name': 'Large: 2.5\\u0022'}]}") };
        string longName = "A Very Long Name For A Swerve Module Kit With Lots Of Extra Words In It";
        check(FrcRules.LibraryPath(longName, "Swerve / Modules", sizes, D("Size", "L"), FrcRules.Fingerprint("x", "m", D("Size", "L"))) ==
            "FRCDesignLib/Swerve - Modules/A Very Long Name For A Swerve Module Kit With Lots Of Extra (Large- 2.5).SLDPRT", "long names cleaned like the server");
        string query = FrcRules.Query(new[] { new KeyValuePair<string, string>("configuration", FrcRules.ConfigurationString(D("Type", "S/M x", "Length", "0.0635 m"))) });
        check(query == "configuration=Length%3D0.0635%20m%3BType%3DS%2FM%20x", "query encoded like the server: " + query);
        check(FrcRules.Authorization("KEY", "SeCrEt", "GET", "abc123", "Mon, 07 Dec 2026 01:02:03 GMT", "application/json", "/api/v10/partstudios/d/D/v/V/e/E/parasolid", query) ==
            "On KEY:HmacSHA256:qs8iPHZuG/tHaho1ORA/qXgtB7hjynlnshn5+e5zSAg=", "Onshape signature matches the server's");

        // Catalog search: every word must match; name matches rank first.
        var catalog = P("{'groups': {'g1': {'name': 'Shafts'}, 'g2': {'name': 'Motors'}}, 'insertables': {" +
            "'a': {'id': 'a', 'name': 'Hex Shaft', 'vendors': ['VEX'], 'groupId': 'g1', 'elementType': 'PARTSTUDIO'}," +
            "'b': {'id': 'b', 'name': 'Kraken X60', 'vendors': ['WCP'], 'groupId': 'g2', 'elementType': 'ASSEMBLY', 'isConfigurable': true}," +
            "'c': {'id': 'c', 'name': 'Hidden', 'vendors': [], 'groupId': 'g1', 'isVisible': false}}}");
        var found = FrcRules.Search(catalog, "vex shaft");
        check(found.Count == 1 && found[0].Id == "a" && found[0].Group == "Shafts" && found[0].Vendor == "VEX" && found[0].Kind == "part", "search by vendor and name");
        check(FrcRules.Search(catalog, "motors").Single().Kind == "assembly" && FrcRules.Search(catalog, "hidden").Count == 0, "group search; hidden parts left out");
        check(FrcRules.Str(MiniJson.Parse("1.0")) == "1.0" && FrcRules.Str(MiniJson.Parse("64")) == "64" && FrcRules.Str(MiniJson.Parse("true")) == "True", "values written like the server");
        check((string)((Dictionary<string, object>)MiniJson.Parse("{\"a\": \"x\\\"y\\u00e9\"}"))["a"] == "x\"yé", "JSON strings with escapes");
    }
}
