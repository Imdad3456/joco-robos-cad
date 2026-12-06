using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace JocoRobos.Cad
{
    /// <summary>
    /// FRCDesignLib's configuration rules for imports made on this computer (no team server). A port of server/frcdesign.py,
    /// kept to the same results so a part imported here and one imported through the server get the same name and settings.
    /// Pure: no network, no SOLIDWORKS (tested in tests/Addin.Tests).
    /// </summary>
    internal static class FrcRules
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // Number options come in the parameter's own unit (inch for FRCDesignLib); Onshape gets lengths in meters,
        // written the way FRCDesignLib writes defaults ("0.0254 m").
        private static readonly Dictionary<string, double> MetersPer = new Dictionary<string, double>
        {
            { "inch", 0.0254 }, { "in", 0.0254 }, { "foot", 0.3048 }, { "ft", 0.3048 }, { "millimeter", 0.001 }, { "mm", 0.001 },
            { "centimeter", 0.01 }, { "cm", 0.01 }, { "meter", 1.0 }, { "m", 1.0 },
        };
        private static readonly Dictionary<string, string> ShortUnit = new Dictionary<string, string>
        {
            { "inch", "in" }, { "foot", "ft" }, { "millimeter", "mm" }, { "centimeter", "cm" }, { "meter", "m" },
        };

        // ---------- JSON values (MiniJson's shapes) ----------

        internal static Dictionary<string, object> Obj(object value) { return value as Dictionary<string, object>; }

        internal static List<object> Items(object value) { return value as List<object> ?? new List<object>(); }

        internal static object Get(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        internal static bool IsNumber(object value, out double number)
        {
            number = 0;
            if (value is long) { number = (long)value; return true; }
            if (value is double) { number = (double)value; return true; }
            return false;
        }

        /// <summary>Python's str() of a JSON value, as the server writes it: True, 64, 0.0254, 1.0.</summary>
        internal static string Str(object value)
        {
            if (value == null) return "None";
            if (value is bool) return (bool)value ? "True" : "False";
            if (value is long) return ((long)value).ToString(Invariant);
            if (value is double)
            {
                string text = ((double)value).ToString("R", Invariant);
                return text.IndexOfAny(new[] { '.', 'E', 'N', 'I' }) < 0 ? text + ".0" : text.Replace("E", "e");
            }
            return Convert.ToString(value, Invariant);
        }

        private static string Text(Dictionary<string, object> map, string key, string fallback = "")
        {
            object value = Get(map, key);
            return value == null ? fallback : Str(value);
        }

        internal static string Plain(double number, int digits = 6)
        {
            string text = number.ToString("F" + digits, Invariant).TrimEnd('0').TrimEnd('.');
            return text == "" || text == "-0" ? "0" : text;
        }

        // ---------- choices ----------

        /// <summary>JOCO's shape for FRCDesignApp visibility rules; null means always shown.</summary>
        internal static FrcCondition Condition(object node)
        {
            var map = Obj(node);
            if (map == null) return null;
            string kind = Text(map, "type");
            if (kind == "logical")
            {
                var children = Items(Get(map, "children")).Select(Condition).Where(c => c != null).ToList();
                if (children.Count == 0) return null; // FRCDesignApp: an empty rule never hides anything.
                return new FrcCondition { Mode = Text(map, "operation") == "AND" ? "all" : "any", Children = children };
            }
            if (kind == "equal") return new FrcCondition { Mode = "equals", Id = Text(map, "id"), Value = Text(map, "value") };
            if (kind == "range") return new FrcCondition { Mode = "range", Id = Text(map, "id"), Start = Text(map, "start"), End = Text(map, "end") };
            return null; // ALWAYS_SHOWN and anything newer.
        }

        private static List<FrcOptionRule> OptionRules(Dictionary<string, object> parameter)
        {
            var ids = Items(Get(parameter, "options")).Select(o => Text(Obj(o), "id")).ToList();
            var rules = new List<FrcOptionRule>();
            foreach (var rule in Items(Get(parameter, "optionConditions")).Select(Obj).Where(r => r != null))
            {
                var condition = Condition(Get(rule, "condition"));
                if (condition == null) continue;
                List<string> controlled;
                string kind = Text(rule, "type"), start = Text(rule, "start"), end = Text(rule, "end");
                if (kind == "list") controlled = Items(Get(rule, "controlledOptions")).Select(Str).ToList();
                else if (kind == "range" && ids.Contains(start) && ids.Contains(end))
                {
                    int from = ids.IndexOf(start), to = ids.IndexOf(end);
                    controlled = to >= from ? ids.GetRange(from, to - from + 1) : new List<string>();
                }
                else continue;
                rules.Add(new FrcOptionRule { Options = controlled, VisibleWhen = condition });
            }
            return rules;
        }

        /// <summary>A length written like Onshape and FRCDesignLib write them ("0.0762 m", "3 in"), in meters; null otherwise.</summary>
        internal static double? Meters(string text)
        {
            var match = Regex.Match(text ?? "", @"^\s*(-?\d+(?:\.\d+)?(?:[eE]-?\d+)?)\s*([a-z]+)\s*$");
            double factor;
            if (!match.Success || !MetersPer.TryGetValue(match.Groups[2].Value, out factor)) return null;
            return Double.Parse(match.Groups[1].Value, Invariant) * factor;
        }

        // ("length" with meters per unit, "integer", "real") for an editable number option; null keeps it at its default.
        private static string NumberKind(Dictionary<string, object> parameter, out double factor)
        {
            factor = 0;
            double ignored;
            if (Text(parameter, "type") != "quantity" || !IsNumber(Get(parameter, "defaultValue"), out ignored)) return null;
            string kind = Text(parameter, "quantityType"), unit = Text(parameter, "unit", null);
            // FRCDesignLib wrote defaults in meters ("0.0762 m") until late 2026, then in the parameter's unit ("3 in"): both work.
            if (kind == "LENGTH" && unit != null && MetersPer.TryGetValue(unit, out factor) && Meters(Text(parameter, "default", null)) != null) return "length";
            if (kind == "INTEGER" || kind == "REAL") return kind.ToLowerInvariant();
            return null;
        }

        private static string UnitLabel(Dictionary<string, object> parameter)
        {
            string unit = Text(parameter, "unit"), label;
            return ShortUnit.TryGetValue(unit, out label) ? label : unit;
        }

        /// <summary>What the add-in shows: dropdowns, checkboxes and numbers are editable; other kinds keep their default.</summary>
        internal static FrcChoice Choice(Dictionary<string, object> parameter)
        {
            string kind = Text(parameter, "type"), id = Text(parameter, "id");
            double factor;
            string number = NumberKind(parameter, out factor);
            var choice = new FrcChoice
            {
                Id = id, Name = Text(parameter, "name", id),
                Kind = kind == "enum" || kind == "boolean" ? kind : number != null ? "number" : "fixed",
                Default = Text(parameter, "default"),
                Options = Items(Get(parameter, "options")).Select(Obj).Where(o => o != null)
                    .Select(o => new FrcOption { Id = Text(o, "id"), Name = Text(o, "name", Text(o, "id")) }).ToList(),
                VisibleWhen = Condition(Get(parameter, "condition")),
                OptionRules = OptionRules(parameter),
            };
            if (number != null)
            {
                double value, low, high;
                IsNumber(Get(parameter, "defaultValue"), out value);
                choice.Default = Plain(value);
                choice.Integer = number == "integer";
                choice.Unit = number == "length" ? UnitLabel(parameter) : "";
                choice.Min = IsNumber(Get(parameter, "min"), out low) ? Plain(low) : "";
                choice.Max = IsNumber(Get(parameter, "max"), out high) ? Plain(high) : "";
            }
            return choice;
        }

        /// <summary>The Onshape value for a number typed in the parameter's unit; the default keeps FRCDesignLib's exact text.</summary>
        internal static string NumberValue(Dictionary<string, object> parameter, string text)
        {
            double factor, value, low, high, fallback;
            string kind = NumberKind(parameter, out factor);
            string name = Text(parameter, "name", Text(parameter, "id"));
            if (!Double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, Invariant, out value) || Double.IsNaN(value) || Double.IsInfinity(value))
                throw new InvalidOperationException(name + " must be a number.");
            bool hasLow = IsNumber(Get(parameter, "min"), out low), hasHigh = IsNumber(Get(parameter, "max"), out high);
            string unit = kind == "length" ? " " + UnitLabel(parameter) : "";
            if ((hasLow && value < low - 1e-9) || (hasHigh && value > high + 1e-9))
                throw new InvalidOperationException(name + " must be between " + (hasLow ? Plain(low) : "") + " and " + (hasHigh ? Plain(high) : "") + unit + ".");
            if (kind == "integer" && value != Math.Truncate(value)) throw new InvalidOperationException(name + " must be a whole number.");
            IsNumber(Get(parameter, "defaultValue"), out fallback);
            if (Math.Abs(value - fallback) < 1e-9) return Text(parameter, "default", "None");
            if (kind == "length") return Plain(value * factor, 10) + " m";
            return kind == "integer" ? ((long)value).ToString(Invariant) : Plain(value);
        }

        private static string NumberLabel(Dictionary<string, object> parameter, string value)
        {
            double factor;
            if (NumberKind(parameter, out factor) == "length") return Plain((Meters(value) ?? 0) / factor, 4) + UnitLabel(parameter);
            return value;
        }

        private static bool Holds(FrcCondition condition, IDictionary<string, string> chosen, IList<FrcChoice> choices)
        {
            return condition == null || condition.Holds(chosen, choices);
        }

        /// <summary>
        /// The configuration FRCDesignLib itself would export: each visible parameter in order, a visible option (the requested one,
        /// else the default, else the first), hidden parameters left out. Throws InvalidOperationException for a value it can't use.
        /// </summary>
        internal static Dictionary<string, string> Normalize(IList<Dictionary<string, object>> parameters, IDictionary<string, string> requested)
        {
            var choices = parameters.Select(Choice).ToList();
            var raw = new Dictionary<string, Dictionary<string, object>>();
            foreach (var p in parameters) raw[Text(p, "id")] = p;
            var chosen = new Dictionary<string, string>();
            for (int round = 0; round <= choices.Count; round++) // Visibility can depend on later choices; settle to a fixed point.
            {
                var previous = chosen;
                chosen = new Dictionary<string, string>();
                foreach (var choice in choices)
                {
                    string id = choice.Id, asked, value;
                    bool isAsked = requested.TryGetValue(id, out asked);
                    if (!isAsked && !previous.TryGetValue(id, out value)) value = choice.Default;
                    else value = isAsked ? asked : previous[id];
                    if (choice.Kind == "enum")
                    {
                        var seen = new Dictionary<string, string>(previous);
                        foreach (var pair in chosen) seen[pair.Key] = pair.Value;
                        var options = choice.VisibleOptions(seen, choices).Select(o => o.Id).ToList();
                        if (options.Count == 0) continue;
                        if (isAsked && !choice.Options.Any(o => o.Id == asked)) throw new InvalidOperationException("Invalid choice for " + choice.Name + ".");
                        chosen[id] = options.Contains(value) ? value : options.Contains(choice.Default) ? choice.Default : options[0];
                    }
                    else if (choice.Kind == "boolean")
                        chosen[id] = new[] { "true", "1", "yes" }.Contains(value.ToLowerInvariant()) ? "true" : "false";
                    else if (choice.Kind == "number")
                        chosen[id] = isAsked ? NumberValue(raw[id], asked) : Text(raw[id], "default", "None");
                    else
                    {
                        if (isAsked && asked != choice.Default) throw new InvalidOperationException(choice.Name + " can only use its default value for now.");
                        chosen[id] = choice.Default;
                    }
                }
                var settled = chosen;
                chosen = settled.Where(pair => Holds(choices.First(c => c.Id == pair.Key).VisibleWhen, settled, choices))
                    .ToDictionary(pair => pair.Key, pair => pair.Value);
                // A cosmetic option at its default isn't sent, exactly as FRCDesignLib exports it.
                chosen = chosen.Where(pair => !(Truthy(Get(raw[pair.Key], "isCosmetic")) && pair.Value == Text(raw[pair.Key], "default", "None")))
                    .ToDictionary(pair => pair.Key, pair => pair.Value);
                if (chosen.Count == previous.Count && chosen.All(pair => previous.ContainsKey(pair.Key) && previous[pair.Key] == pair.Value)) break;
            }
            return chosen;
        }

        private static bool Truthy(object value)
        {
            double number;
            if (value is bool) return (bool)value;
            if (IsNumber(value, out number)) return number != 0;
            return value is string ? ((string)value).Length > 0 : value != null;
        }

        // ---------- names and identities ----------

        internal static string Fingerprint(string id, string microversion, IDictionary<string, string> configuration)
        {
            string text = "frcdesign|" + id + "|" + microversion + "|" +
                String.Join("|", configuration.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value));
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant().Substring(0, 24);
        }

        private static string Clean(string text, int limit, string keep = "")
        {
            string cleaned = Regex.Replace(text ?? "", @"[^A-Za-z0-9 _().&+," + Regex.Escape(keep) + "-]", "-");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim(' ', '.', '-');
            return (cleaned.Length > limit ? cleaned.Substring(0, limit) : cleaned).Trim();
        }

        /// <summary>FRCDesignLib/&lt;group&gt;/&lt;name&gt; [choices].SLDPRT: readable, unique per configuration, and short.</summary>
        internal static string LibraryPath(string name, string group, IList<Dictionary<string, object>> parameters, IDictionary<string, string> configuration, string fingerprint)
        {
            var labels = new List<string>();
            foreach (var parameter in parameters)
            {
                string value;
                if (!configuration.TryGetValue(Text(parameter, "id"), out value) || value == Text(parameter, "default", "None")) continue;
                string kind = Text(parameter, "type");
                double factor;
                if (kind == "enum")
                    labels.Add(Items(Get(parameter, "options")).Select(Obj).Where(o => Text(o, "id") == value).Select(o => Text(o, "name")).FirstOrDefault() ?? value);
                else if (kind == "boolean") labels.Add((value == "true" ? "" : "no ") + Text(parameter, "name"));
                else if (NumberKind(parameter, out factor) != null) labels.Add(Text(parameter, "name") + " " + NumberLabel(parameter, value));
            }
            string file = Clean(name, 60) + (labels.Count > 0 ? " (" + Clean(String.Join(", ", labels), 40, ".") + ")" : "");
            if (file.Length > 72) file = file.Substring(0, 64).TrimEnd() + " " + fingerprint.Substring(0, 6);
            // Assemblies are flattened on export, so every FRCDesignLib item becomes one part file.
            return "FRCDesignLib/" + Clean(group, 40) + "/" + file + ".SLDPRT";
        }

        internal static string ConfigurationString(IDictionary<string, string> configuration)
        {
            return String.Join(";", configuration.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value));
        }

        // ---------- catalog ----------

        internal static FrcItem Summary(Dictionary<string, object> item, Dictionary<string, object> groups)
        {
            return new FrcItem
            {
                Id = Text(item, "id"), Name = Text(item, "name"),
                Vendor = String.Join(", ", Items(Get(item, "vendors")).Select(Str)),
                Group = GroupName(item, groups), Configurable = Truthy(Get(item, "isConfigurable")),
                Kind = Text(item, "elementType") == "ASSEMBLY" ? "assembly" : "part",
            };
        }

        internal static string GroupName(Dictionary<string, object> item, Dictionary<string, object> groups)
        {
            var group = Obj(Get(groups, Text(item, "groupId")));
            return group == null ? "Other" : Text(group, "name", "Other");
        }

        /// <summary>Every word in the name, vendors or group; name matches first, shorter names (usually the base part) before longer.</summary>
        internal static List<FrcItem> Search(Dictionary<string, object> catalog, string query, int limit = 40)
        {
            var words = Regex.Split((query ?? "").ToLowerInvariant(), @"\W+").Where(w => w.Length > 0).ToList();
            var groups = Obj(Get(catalog, "groups"));
            var results = new List<Tuple<double, Dictionary<string, object>>>();
            foreach (var item in (Obj(Get(catalog, "insertables")) ?? new Dictionary<string, object>()).Values.Select(Obj).Where(i => i != null))
            {
                if (Get(item, "isVisible") is bool && !(bool)Get(item, "isVisible")) continue;
                string name = Text(item, "name").ToLowerInvariant(), vendors = String.Join(" ", Items(Get(item, "vendors")).Select(Str)).ToLowerInvariant();
                string text = name + " " + vendors + " " + GroupName(item, groups).ToLowerInvariant();
                if (words.Count > 0 && !words.All(w => text.Contains(w))) continue;
                double score = words.Sum(w => name.Contains(w) ? 3 : 1) - name.Length / 1000.0;
                results.Add(Tuple.Create(score, item));
            }
            return results.OrderByDescending(r => r.Item1).ThenBy(r => Text(r.Item2, "name"), StringComparer.Ordinal)
                .Take(limit).Select(r => Summary(r.Item2, groups)).ToList();
        }

        // ---------- Onshape request signing ----------

        /// <summary>Onshape's HMAC-SHA256 API key signature: the Authorization header's value.</summary>
        internal static string Authorization(string accessKey, string secretKey, string method, string nonce, string date, string contentType, string path, string query)
        {
            string text = (method + "\n" + nonce + "\n" + date + "\n" + contentType + "\n" + path + "\n" + query + "\n").ToLowerInvariant();
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey)))
                return "On " + accessKey + ":HmacSHA256:" + Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        /// <summary>A query string encoded like Python's urlencode(quote_via=quote), which the signature covers byte for byte.</summary>
        internal static string Query(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            return String.Join("&", pairs.Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        }
    }

    /// <summary>A small JSON reader: objects become Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;, numbers long or double.</summary>
    internal static class MiniJson
    {
        internal static object Parse(string text)
        {
            int at = 0;
            object value = Value(text, ref at);
            Space(text, ref at);
            if (at != text.Length) throw new FormatException("Unexpected text after JSON at " + at + ".");
            return value;
        }

        private static void Space(string s, ref int at)
        {
            while (at < s.Length && Char.IsWhiteSpace(s[at])) at++;
        }

        private static object Value(string s, ref int at)
        {
            Space(s, ref at);
            if (at >= s.Length) throw new FormatException("JSON ended early.");
            char c = s[at];
            if (c == '{')
            {
                var map = new Dictionary<string, object>();
                at++;
                Space(s, ref at);
                if (at < s.Length && s[at] == '}') { at++; return map; }
                while (true)
                {
                    Space(s, ref at);
                    string key = ReadString(s, ref at);
                    Space(s, ref at);
                    Expect(s, ref at, ':');
                    map[key] = Value(s, ref at);
                    Space(s, ref at);
                    if (at < s.Length && s[at] == ',') { at++; continue; }
                    Expect(s, ref at, '}');
                    return map;
                }
            }
            if (c == '[')
            {
                var list = new List<object>();
                at++;
                Space(s, ref at);
                if (at < s.Length && s[at] == ']') { at++; return list; }
                while (true)
                {
                    list.Add(Value(s, ref at));
                    Space(s, ref at);
                    if (at < s.Length && s[at] == ',') { at++; continue; }
                    Expect(s, ref at, ']');
                    return list;
                }
            }
            if (c == '"') return ReadString(s, ref at);
            if (Word(s, ref at, "true")) return true;
            if (Word(s, ref at, "false")) return false;
            if (Word(s, ref at, "null")) return null;
            int start = at;
            while (at < s.Length && "+-0123456789.eE".IndexOf(s[at]) >= 0) at++;
            string number = s.Substring(start, at - start);
            long whole;
            double real;
            if (number.IndexOfAny(new[] { '.', 'e', 'E' }) < 0 && Int64.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out whole)) return whole;
            if (Double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out real)) return real;
            throw new FormatException("Unexpected JSON at " + start + ".");
        }

        private static bool Word(string s, ref int at, string word)
        {
            if (String.CompareOrdinal(s, at, word, 0, word.Length) != 0) return false;
            at += word.Length;
            return true;
        }

        private static void Expect(string s, ref int at, char c)
        {
            if (at >= s.Length || s[at] != c) throw new FormatException("Expected '" + c + "' in JSON at " + at + ".");
            at++;
        }

        private static string ReadString(string s, ref int at)
        {
            Expect(s, ref at, '"');
            var builder = new StringBuilder();
            while (true)
            {
                if (at >= s.Length) throw new FormatException("Unfinished JSON string.");
                char c = s[at++];
                if (c == '"') return builder.ToString();
                if (c != '\\') { builder.Append(c); continue; }
                char e = s[at++];
                switch (e)
                {
                    case 'n': builder.Append('\n'); break;
                    case 't': builder.Append('\t'); break;
                    case 'r': builder.Append('\r'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'u': builder.Append((char)Convert.ToInt32(s.Substring(at, 4), 16)); at += 4; break;
                    default: builder.Append(e); break;
                }
            }
        }
    }
}
