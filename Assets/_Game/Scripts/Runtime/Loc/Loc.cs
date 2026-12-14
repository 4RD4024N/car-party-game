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
    /// Every text the player reads, by key. Tables are flat JSON in <c>Resources/Loc/</c> (tr is the source, en the first
    /// target); a missing key shows as <c>⟦key⟧</c> in editor/dev builds and falls back to Turkish in release.
    /// <para>Placeholders: <c>{player}</c> named (<c>Loc.T(key, ("player", name))</c>), <c>{player|gen}</c> with a Turkish case
    /// ending (<see cref="LocSuffix"/>), <c>{0}</c> positional, <c>{Boost}</c> an input action drawn via <see cref="ActionText"/>,
    /// <c>{{</c> and <c>}}</c> for braces. Numbers use the language's culture.</para>
    /// <para>Plurals: <c>Loc.Plural("hud.laps", n)</c> reads <c>hud.laps.one</c>/<c>.few</c>/<c>.many</c>/<c>.other</c> per
    /// <see cref="LocPlural"/>; <c>{n}</c> is the count.</para>
    /// <para>No sentences glued from pieces, no ToUpper at run time (Turkish i/İ); player, chat, room and bot names are never keys.</para>
    /// </summary>
    public static class Loc
    {
        public const string Source = "tr";
        public const string Pseudo = "qps";

        /// <summary>Languages in picker order; the pseudo-language stretches and accents English to catch overflow and hardcoded text.</summary>
        public static readonly LocLanguage[] All =
        {
            new("tr", "Türkçe", "tr-TR", "turkish", SystemLanguage.Turkish),
            new("en", "English", "en-US", "english", SystemLanguage.English),
            new(Pseudo, "[Pšéûďö]", "en-US", null, SystemLanguage.Unknown, devOnly: true),
        };

        public static event Action Changed;

        /// <summary>Input action name (<c>Boost</c>) to what to draw for it on the current device; null leaves the placeholder.</summary>
        public static Func<string, string> ActionText;

        static LocLanguage current;
        static readonly Dictionary<string, LocTable> tables = new();
        static readonly HashSet<string> warned = new();
        static ConditionalWeakTable<TextElement, Binding> bindings = new();
        static readonly List<WeakReference<TextElement>> bound = new();
        static bool decided;  // set after the first scene's Awake, when Steam's language is known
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

        public static bool Has(string key) => Lookup(key, Current, out _);

        public static string T(string key) => Fill(Template(key), null, null);

        public static string T(string key, params object[] args) => Fill(Template(key), args, null);

        public static string T(string key, params (string name, object value)[] args) => Fill(Template(key), null, args);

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

        public static string Number(double value, int decimals = 0) =>
            value.ToString(decimals > 0 ? "N" + decimals : "N0", Culture);

        public static string Seconds(double seconds, int decimals = 0) => T("unit.seconds", ("v", Number(seconds, decimals)));

        public static string Clock(double seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt((float)seconds));
            int h = total / 3600, m = total / 60 % 60, s = total % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        /// <summary>A lap's time: minutes, seconds and parts of one ("1:02,34").</summary>
        public static string LapTime(double seconds, int decimals = 2)
        {
            double unit = Math.Pow(10, decimals);
            // rounded first, so 59.996 is a minute and not "0:60,00"
            double rounded = Math.Round(Math.Max(0.0, seconds) * unit) / unit;
            int minutes = (int)(rounded / 60.0);
            return $"{minutes}:{(rounded - minutes * 60.0).ToString("00." + new string('0', decimals), Culture)}";
        }

        public static string Distance(double metres, int decimals = 0) => T("unit.metres", ("v", Number(metres, decimals)));

        public static string Speed(double kmh) => T("unit.kmh", ("v", Number(kmh)));

        /// <summary>Sets the element's text now and on every language change; bindings are held weakly.</summary>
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

        public static TElement Bind<TElement>(TElement element, string key) where TElement : TextElement =>
            Bind(element, () => T(key));

        sealed class Binding
        {
            public Func<string> text;
        }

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
            // pseudo-language falls back to Turkish where English has no key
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

        const string Plain = "AaBCcDdEeGgHhIiKkLlNnOoRrSsTtUuWwYyZz";
        const string Accented = "ÅåßÇçĎďÉéĜĝĤĥÎîĶķĻļÑñÖöŘřŠšŢţÛûŴŵÝýŽž";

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

        // after the first scene's Awake, when Steam's language is known; the first time it becomes the player's choice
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

        public static void UseTablesForTesting(Dictionary<string, string> codeToJson, string language)
        {
            ResetStatics();
            testTables = codeToJson;
            decided = true;
            current = Find(language) ?? Find(Source);
        }

        public static void ResetForTesting()
        {
            ResetStatics();
            Decide();
        }
    }
}
