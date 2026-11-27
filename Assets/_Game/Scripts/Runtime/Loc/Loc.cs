using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using CarParty.Core;
using CarParty.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.Localization
{
    /// <summary>
    /// Every text the player reads, by key (UI_HUD_PLAN 11). The tables are flat JSON in <c>Resources/Loc/</c>:
    /// <c>tr.json</c> is the source language, <c>en.json</c> the first target; a key missing from the current table
    /// shows as <c>⟦key⟧</c> in the editor and development builds (with a warning, once per key) and falls back to
    /// Turkish in a release build.
    ///
    /// <para><b>Placeholders.</b> <c>{player}</c>: named, filled by <c>Loc.T(key, ("player", name))</c>; every language
    /// may order them as it likes. <c>{player|gen}</c>: the same with a Turkish case ending (<see cref="LocSuffix"/>:
    /// gen, loc, abl, dat, acc; other languages ignore it). <c>{0}</c>, <c>{1}</c>: positional, <c>Loc.T(key, a, b)</c>. <c>{Boost}</c> (a capital
    /// first letter, not passed in): an input action, drawn by the glyph system (G-01) through <see cref="ActionText"/>;
    /// left as it is when nothing is hooked up. <c>{{</c> and <c>}}</c> write a brace. Numbers passed in are written in
    /// the language's culture (4.250 / 4,250).</para>
    ///
    /// <para><b>Plurals.</b> <c>Loc.Plural("hud.laps", n)</c> reads <c>hud.laps.one</c> / <c>.few</c> / <c>.many</c> /
    /// <c>.other</c> as the language's rule (<see cref="LocPlural"/>) picks; <c>{n}</c> is the count.</para>
    ///
    /// <para><b>Rules.</b> No sentence glued together from pieces; capitals written in the table, never ToUpper at run
    /// time (Turkish i/İ). Player names, chat, room names and bot names are never keys.</para>
    ///
    /// <para><b>Language.</b> <see cref="GameSettings.Language"/>; until the player picks one, Steam's language for the
    /// game, else the system's, else Turkish. <see cref="Changed"/> fires on a change: <c>Loc.Bind</c>
    /// keeps a label up to date without rebuilding its screen.</para>
    /// </summary>
    public static class Loc
    {
        public const string Source = "tr";
        public const string Pseudo = "qps";

        /// <summary>The languages, in the picker's order. The pseudo-language stretches and accents the English text
        /// (Turkish where English lacks the key) to catch plates that overflow and text that is not a key.</summary>
        public static readonly LocLanguage[] All =
        {
            new("tr", "Türkçe", "tr-TR", "turkish", SystemLanguage.Turkish),
            new("en", "English", "en-US", "english", SystemLanguage.English),
            new(Pseudo, "[Pšéûďö]", "en-US", null, SystemLanguage.Unknown, devOnly: true),
        };

        /// <summary>Raised after the language changes (and its table is in).</summary>
        public static event Action Changed;

        /// <summary>G-01's hook: an input action's name (<c>Boost</c>) → what to draw for it on the device in use
        /// (a key's label, a glyph's rich text). Null, or null back: the placeholder stays as written.</summary>
        public static Func<string, string> ActionText;

        static LocLanguage current;
        static readonly Dictionary<string, LocTable> tables = new();
        static readonly HashSet<string> warned = new();
        static ConditionalWeakTable<TextElement, Binding> bindings = new();
        static readonly List<WeakReference<TextElement>> bound = new(); // every bound label still alive
        static bool decided; // the language set after the first scene's Awake (Steam's is known by then)
        static Dictionary<string, string> testTables;

        public static LocLanguage Current
        {
            get
            {
                if (current == null) current = Choose(out _);
                return current;
            }
        }

        public static string Language => Current.Code;
        public static CultureInfo Culture => Current.Culture;

        /// <summary>The languages this build offers (the pseudo-language only in the editor and development builds).</summary>
        public static IEnumerable<LocLanguage> Offered
        {
            get
            {
                foreach (var language in All)
                    if (!language.DevOnly || Debug.isDebugBuild) yield return language;
            }
        }

        public static LocLanguage Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            foreach (var language in All)
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase)) return language;
            return null;
        }

        /// <summary>Switches the language (saved as the player's choice unless <paramref name="save"/> is false).</summary>
        public static void SetLanguage(string code, bool save = true)
        {
            var language = Find(code);
            if (language == null)
            {
                Debug.LogWarning($"[Loc] No language '{code}'");
                return;
            }
            if (save) GameSettings.Language = language.Code;
            if (language == current) return;
            current = language;
            Refresh();
        }

        // ================= Text =================

        public static bool Has(string key) => Lookup(key, Current, out _);

        public static string T(string key) => Fill(Template(key), null, null);

        /// <summary>A text with positional placeholders <c>{0}</c>, <c>{1}</c>...</summary>
        public static string T(string key, params object[] args) => Fill(Template(key), args, null);

        /// <summary>A text with named placeholders: <c>Loc.T("feed.bomb", ("player", a), ("target", b))</c>.</summary>
        public static string T(string key, params (string name, object value)[] args) => Fill(Template(key), null, args);

        /// <summary><c>key.one</c>, <c>key.other</c>... as the language counts <paramref name="count"/>; <c>{n}</c> is the count.</summary>
        public static string Plural(string key, double count, params (string name, object value)[] args)
        {
            string category = LocPlural.Category(Language == Pseudo ? "en" : Language, count);
            string full = key + "." + category;
            if (!Lookup(full, Current, out _)) full = key + "." + LocPlural.Other;
            var all = new (string, object)[(args?.Length ?? 0) + 1];
            all[0] = ("n", count);
            if (args != null) Array.Copy(args, 0, all, 1, args.Length);
            return Fill(Template(full), null, all);
        }

        // ================= Numbers, times, distances =================

        public static string Number(double value, int decimals = 0) =>
            value.ToString(decimals > 0 ? "N" + decimals : "N0", Culture);

        /// <summary>A duration in seconds: "1,2 sn" / "1.2 s" (the unit is the table's <c>unit.seconds</c>).</summary>
        public static string Seconds(double seconds, int decimals = 0) => T("unit.seconds", ("v", Number(seconds, decimals)));

        /// <summary>A clock: 4:22, 1:02:05 past the hour; the separator is the same in every language we have.</summary>
        public static string Clock(double seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            int h = total / 3600, m = total / 60 % 60, s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        /// <summary>A distance in metres: "120 m" (the table's <c>unit.metres</c>).</summary>
        public static string Distance(double metres, int decimals = 0) => T("unit.metres", ("v", Number(metres, decimals)));

        /// <summary>A speed: "128 KM/H" (the table's <c>unit.kmh</c>).</summary>
        public static string Speed(double kmh) => T("unit.kmh", ("v", Number(kmh)));

        // ================= Labels that follow the language =================

        /// <summary>
        /// Sets <paramref name="element"/>'s text now and again on every language change: the open screen changes
        /// language without being built again. Binding again replaces the text. Held weakly: a label thrown away is
        /// let go with it.
        /// </summary>
        public static TElement Bind<TElement>(TElement element, Func<string> text) where TElement : TextElement
        {
            if (element == null || text == null) return element;
            if (!bindings.TryGetValue(element, out var binding))
            {
                binding = new Binding();
                bindings.Add(element, binding);
                bound.Add(new WeakReference<TextElement>(element));
            }
            binding.text = text;
            element.text = text();
            return element;
        }

        /// <summary>A label bound to one key.</summary>
        public static TElement Bind<TElement>(TElement element, string key) where TElement : TextElement =>
            Bind(element, () => T(key));

        sealed class Binding
        {
            public Func<string> text;
        }

        // ================= Tables =================

        public static LocTable TableOf(LocLanguage language)
        {
            if (language == null) return null;
            string code = language.Code == Pseudo ? "en" : language.Code;
            if (tables.TryGetValue(code, out var table)) return table;
            string json = null;
            if (testTables != null) testTables.TryGetValue(code, out json);
            else
            {
                var asset = Resources.Load<TextAsset>("Loc/" + code);
                json = asset ? asset.text : null;
            }
            try
            {
                table = json != null ? LocTable.Parse(json, $"Loc/{code}.json") : LocTable.Empty();
            }
            catch (FormatException e)
            {
                Debug.LogError(e.Message);
                table = LocTable.Empty();
            }
            if (json == null) Debug.LogWarning($"[Loc] No table Resources/Loc/{code}.json");
            tables[code] = table;
            return table;
        }

        static bool Lookup(string key, LocLanguage language, out string text)
        {
            if (TableOf(language).TryGet(key, out text)) return true;
            // The pseudo-language reads English, and Turkish where English has nothing yet.
            if (language.Code == Pseudo && TableOf(Find(Source)).TryGet(key, out text)) return true;
            return false;
        }

        static string Template(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            var language = Current;
            if (Lookup(key, language, out string text))
                return language.Code == Pseudo ? Stretch(text) : text;
            if (warned.Add(language.Code + "/" + key))
                Debug.LogWarning($"[Loc] Missing key '{key}' in {language.Code}.json");
            if (!Debug.isDebugBuild && language.Code != Source && TableOf(Find(Source)).TryGet(key, out text)) return text;
            return "⟦" + key + "⟧";
        }

        // ================= Filling the placeholders =================

        static string Fill(string template, object[] positional, (string name, object value)[] named)
        {
            if (template.IndexOf('{') < 0 && template.IndexOf('}') < 0) return template;
            var sb = new StringBuilder(template.Length + 16);
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (c == '}' && i + 1 < template.Length && template[i + 1] == '}')
                {
                    sb.Append('}');
                    i++;
                    continue;
                }
                if (c != '{')
                {
                    sb.Append(c);
                    continue;
                }
                if (i + 1 < template.Length && template[i + 1] == '{')
                {
                    sb.Append('{');
                    i++;
                    continue;
                }
                int end = template.IndexOf('}', i + 1);
                if (end < 0)
                {
                    sb.Append(template, i, template.Length - i);
                    break;
                }
                string name = template.Substring(i + 1, end - i - 1);
                sb.Append(Resolve(name, positional, named) ?? template.Substring(i, end - i + 1));
                i = end;
            }
            return sb.ToString();
        }

        static string Resolve(string name, object[] positional, (string name, object value)[] named)
        {
            // {player|gen}: the value with a case ending (LocSuffix), as the language writes it.
            int bar = name.IndexOf('|');
            if (bar > 0)
            {
                string value = Resolve(name.Substring(0, bar), positional, named);
                return value == null ? null : LocSuffix.Apply(value, name.Substring(bar + 1), Language == Pseudo ? "en" : Language);
            }
            if (named != null)
                foreach (var (n, value) in named)
                    if (n == name) return Format(value);
            if (positional != null && int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                && index < positional.Length)
                return Format(positional[index]);
            if (name.Length > 0 && char.IsUpper(name[0]) && ActionText != null) return ActionText(name);
            return null;
        }

        static string Format(object value) => value switch
        {
            null => string.Empty,
            string s => s,
            int i => i.ToString("N0", Culture),
            long l => l.ToString("N0", Culture),
            float f => f == Mathf.Floor(f) ? f.ToString("N0", Culture) : f.ToString("0.#", Culture),
            double d => d == Math.Floor(d) ? d.ToString("N0", Culture) : d.ToString("0.#", Culture),
            IFormattable formattable => formattable.ToString(null, Culture),
            _ => value.ToString(),
        };

        // ================= Pseudo-localisation =================

        const string Plain = "AaBCcDdEeGgHhIiKkLlNnOoRrSsTtUuWwYyZz";
        const string Accented = "ÅåßÇçĎďÉéĜĝĤĥÎîĶķĻļÑñÖöŘřŠšŢţÛûŴŵÝýŽž";

        /// <summary>A third longer and accented, its placeholders untouched: [Ŝţåŕţ~~~].</summary>
        public static string Stretch(string text)
        {
            var sb = new StringBuilder(text.Length * 2 + 4);
            sb.Append('[');
            int letters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '{')
                {
                    int end = text.IndexOf('}', i);
                    if (end > i)
                    {
                        sb.Append(text, i, end - i + 1);
                        i = end;
                        continue;
                    }
                }
                if (c == '\n')
                {
                    sb.Append(c);
                    continue;
                }
                int at = Plain.IndexOf(c);
                sb.Append(at >= 0 ? Accented[at] : c);
                if (char.IsLetter(c)) letters++;
            }
            sb.Append('~', Mathf.Max(1, Mathf.CeilToInt(letters * 0.35f)));
            sb.Append(']');
            return sb.ToString();
        }

        // ================= Choosing the language =================

        static LocLanguage Choose(out bool fromSteam)
        {
            fromSteam = false;
            var saved = Find(GameSettings.Language);
            if (saved != null && (!saved.DevOnly || Debug.isDebugBuild)) return saved;
            if (SteamBootstrap.IsReady)
            {
                string steam = null;
                try
                {
                    steam = Steamworks.SteamApps.GetCurrentGameLanguage();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Loc] Steam language: {e.Message}");
                }
                foreach (var language in All)
                    if (language.SteamName != null && language.SteamName == steam)
                    {
                        fromSteam = true;
                        return language;
                    }
            }
            foreach (var language in All)
                if (language.System == Application.systemLanguage) return language;
            return Find(Source);
        }

        // After the first scene's Awake (SteamBootstrap's included): Steam's language is known now. The first time,
        // what Steam says becomes the player's choice; they change it in the settings.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Decide()
        {
            if (decided) return;
            decided = true;
            var language = Choose(out bool fromSteam);
            if (fromSteam && string.IsNullOrEmpty(GameSettings.Language)) GameSettings.Language = language.Code;
            if (language == current) return;
            current = language;
            Refresh();
        }

        static void Refresh()
        {
            for (int i = bound.Count - 1; i >= 0; i--)
            {
                if (!bound[i].TryGetTarget(out var element))
                {
                    bound.RemoveAt(i);
                    continue;
                }
                if (bindings.TryGetValue(element, out var binding)) element.text = binding.text();
            }
            Changed?.Invoke();
        }

        // Entering play mode without a domain reload: nothing carried over from the last run.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = null;
            decided = false;
            tables.Clear();
            warned.Clear();
            bound.Clear();
            bindings = new ConditionalWeakTable<TextElement, Binding>();
            Changed = null;
            ActionText = null;
            testTables = null;
        }

        // ================= Tests and tools =================

        /// <summary>Tests: the tables to read instead of Resources (code → JSON), in the given language.</summary>
        public static void UseTablesForTesting(Dictionary<string, string> codeToJson, string language)
        {
            ResetStatics();
            testTables = codeToJson;
            decided = true;
            current = Find(language) ?? Find(Source);
        }

        /// <summary>Tests: back to the real tables and the player's language.</summary>
        public static void ResetForTesting()
        {
            ResetStatics();
            Decide();
        }
    }
}
