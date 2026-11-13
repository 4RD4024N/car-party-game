using System.Globalization;
using UnityEngine;

namespace CarParty.Localization
{
    /// <summary>
    /// A language the game can be played in: its table (<c>Resources/Loc/&lt;Code&gt;.json</c>), its own name (shown
    /// untranslated in the picker), the culture its numbers and times are written in, and the names Steam and Unity
    /// give it. Adding a language = a table + a line in <see cref="Loc.All"/> (+ a plural rule in <see cref="LocPlural"/>
    /// if it needs one, + a fallback font if Barlow has no glyphs for it).
    /// </summary>
    public sealed class LocLanguage
    {
        public readonly string Code;
        public readonly string NativeName;
        public readonly CultureInfo Culture;
        /// <summary>What <c>SteamApps.GetCurrentGameLanguage()</c> calls it (Steam's API language code).</summary>
        public readonly string SteamName;
        public readonly SystemLanguage System;
        /// <summary>Only in the editor and development builds (the pseudo-language).</summary>
        public readonly bool DevOnly;

        public LocLanguage(string code, string nativeName, string culture, string steamName, SystemLanguage system, bool devOnly = false)
        {
            Code = code;
            NativeName = nativeName;
            Culture = CultureInfo.GetCultureInfo(culture);
            SteamName = steamName;
            System = system;
            DevOnly = devOnly;
        }

        /// <summary>
        /// The font hook: a font in Resources (<c>@font</c> in the language's table) to fall back on for the glyphs
        /// Barlow lacks (Cyrillic, CJK...), or null. Whoever styles the UI reads it on <see cref="Loc.Changed"/>.
        /// </summary>
        public string FallbackFont => Loc.TableOf(this)?.Meta("@font");

        public override string ToString() => Code;
    }
}
