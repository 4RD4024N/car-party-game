using System.Globalization;
using UnityEngine;

namespace CarParty.Localization
{
    /// <summary>
    /// A language the game can be played in: table, native name, number culture, Steam and Unity names. Adding one = a
    /// table + a line in <see cref="Loc.All"/> (+ a plural rule, + a fallback font if Barlow lacks the glyphs).
    /// </summary>
    public sealed class LocLanguage
    {
        public readonly string Code;
        public readonly string NativeName;
        public readonly CultureInfo Culture;
        public readonly string SteamName;
        public readonly SystemLanguage System;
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

        /// <summary>Resources font (<c>@font</c> in the table) for glyphs Barlow lacks, or null.</summary>
        public string FallbackFont => Loc.TableOf(this)?.Meta("@font");

        public override string ToString() => Code;
    }
}
