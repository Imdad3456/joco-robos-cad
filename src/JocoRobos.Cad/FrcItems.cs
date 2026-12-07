using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace JocoRobos.Cad
{
    [DataContract]
    internal sealed class FrcOption
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "name")] public string Name { get; set; }
        public override string ToString() { return Name; }
    }

    [DataContract]
    internal sealed class FrcCondition
    {
        [DataMember(Name = "mode")] public string Mode { get; set; }
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "value")] public string Value { get; set; }
        [DataMember(Name = "children")] public List<FrcCondition> Children { get; set; }
        [DataMember(Name = "start")] public string Start { get; set; }
        [DataMember(Name = "end")] public string End { get; set; }

        /// <summary>Same rules as FRCDesignApp (and the JOCO server): all / any / equals / range over an enum's option order.</summary>
        internal bool Holds(IDictionary<string, string> chosen, IList<FrcChoice> choices)
        {
            string current;
            if (Mode == "equals") return chosen.TryGetValue(Id ?? "", out current) && current == Value;
            if (Mode == "range")
            {
                var target = choices.FirstOrDefault(c => c.Id == Id && c.Kind == "enum");
                if (target == null) return true;
                var ids = (target.Options ?? new List<FrcOption>()).Select(o => o.Id).ToList();
                int start = ids.IndexOf(Start), end = ids.IndexOf(End);
                if (start < 0 || end < start) return true;
                return chosen.TryGetValue(Id ?? "", out current) && ids.GetRange(start, end - start + 1).Contains(current);
            }
            var results = (Children ?? new List<FrcCondition>()).Select(c => c.Holds(chosen, choices)).ToList();
            if (results.Count == 0) return true;
            return Mode == "any" ? results.Any(x => x) : results.All(x => x);
        }
    }

    [DataContract]
    internal sealed class FrcOptionRule
    {
        [DataMember(Name = "options")] public List<string> Options { get; set; }
        [DataMember(Name = "visibleWhen")] public FrcCondition VisibleWhen { get; set; }
    }

    [DataContract]
    internal sealed class FrcChoice
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "kind")] public string Kind { get; set; }
        [DataMember(Name = "default")] public string Default { get; set; }
        [DataMember(Name = "options")] public List<FrcOption> Options { get; set; }
        [DataMember(Name = "visibleWhen")] public FrcCondition VisibleWhen { get; set; }
        [DataMember(Name = "optionRules")] public List<FrcOptionRule> OptionRules { get; set; }
        // Number options (custom lengths): typed in Unit, between Min and Max; the server converts for Onshape.
        [DataMember(Name = "unit")] public string Unit { get; set; }
        [DataMember(Name = "min")] public string Min { get; set; }
        [DataMember(Name = "max")] public string Max { get; set; }
        [DataMember(Name = "integer")] public bool Integer { get; set; }

        /// <summary>For a number option: null and the value to send, or a message saying what's wrong. The server checks again.</summary>
        internal string CheckNumber(string text, out string value)
        {
            value = null;
            double number, low, high;
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            string clean = (text ?? "").Trim().Replace(',', '.');
            string unit = String.IsNullOrEmpty(Unit) ? "" : " " + Unit;
            if (!Double.TryParse(clean, System.Globalization.NumberStyles.Float, invariant, out number) || Double.IsNaN(number) || Double.IsInfinity(number))
                return Name + " must be a number" + (unit.Length > 0 ? " (in" + unit + ")" : "") + ".";
            if ((Double.TryParse(Min, System.Globalization.NumberStyles.Float, invariant, out low) && number < low - 1e-9) ||
                (Double.TryParse(Max, System.Globalization.NumberStyles.Float, invariant, out high) && number > high + 1e-9))
                return Name + " must be between " + Min + " and " + Max + unit + ".";
            if (Integer && number != Math.Floor(number)) return Name + " must be a whole number.";
            value = number.ToString("0.######", invariant);
            return null;
        }

        /// <summary>Options no rule names are always offered; a named option shows while any of its rules holds.</summary>
        internal List<FrcOption> VisibleOptions(IDictionary<string, string> chosen, IList<FrcChoice> choices)
        {
            var controlled = new HashSet<string>();
            var shown = new HashSet<string>();
            foreach (var rule in OptionRules ?? new List<FrcOptionRule>())
            {
                bool holds = rule.VisibleWhen == null || rule.VisibleWhen.Holds(chosen, choices);
                foreach (string option in rule.Options ?? new List<string>())
                {
                    controlled.Add(option);
                    if (holds) shown.Add(option);
                }
            }
            return (Options ?? new List<FrcOption>()).Where(o => !controlled.Contains(o.Id) || shown.Contains(o.Id)).ToList();
        }
    }

    [DataContract]
    internal sealed class FrcItem
    {
        [DataMember(Name = "id")] public string Id { get; set; }
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "vendor")] public string Vendor { get; set; }
        [DataMember(Name = "group")] public string Group { get; set; }
        [DataMember(Name = "kind")] public string Kind { get; set; }
        [DataMember(Name = "configurable")] public bool Configurable { get; set; }
        [DataMember(Name = "partNumber")] public string PartNumber { get; set; }
        [DataMember(Name = "choices")] public List<FrcChoice> Choices { get; set; }
        // Already on this computer (in at least one size): instant, no Onshape calls.
        [DataMember(Name = "inLibrary")] public bool InLibrary { get; set; }
        [DataMember(Name = "uses")] public int Uses { get; set; }
    }

    [DataContract]
    internal sealed class FrcBudget
    {
        [DataMember(Name = "used")] public int Used { get; set; }
        [DataMember(Name = "limit")] public int Limit { get; set; }
    }

    [DataContract]
    internal sealed class FrcSearch
    {
        [DataMember(Name = "results")] public List<FrcItem> Results { get; set; }
        [DataMember(Name = "budget")] public FrcBudget Budget { get; set; }
    }

    /// <summary>What the Library tab reads FRCDesignLib through (LocalFrc; a fake in tests).</summary>
    internal interface IFrcSource
    {
        FrcSearch SearchWithBudget(string query);
        FrcItem Details(string id);
        byte[] Thumbnail(string id, bool large);
    }

    internal static class FrcCache
    {
        /// <summary>Where FRCDesignLib's catalog and pictures are cached on this computer.</summary>
        internal static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JocoRobos.Cad", "cache", "frcdesign"); }
        }
    }
}
