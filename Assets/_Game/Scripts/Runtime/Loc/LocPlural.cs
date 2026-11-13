using System;

namespace CarParty.Localization
{
    /// <summary>
    /// Which plural form a count takes in a language (the CLDR categories: zero, one, two, few, many, other).
    /// A table writes one key per form it needs (<c>hud.laps.one</c>, <c>hud.laps.other</c>); <c>other</c> is always
    /// there. A language added later brings its rule here, nowhere else.
    /// </summary>
    public static class LocPlural
    {
        public const string Zero = "zero", One = "one", Two = "two", Few = "few", Many = "many", Other = "other";

        public static string Category(string language, double count)
        {
            double n = Math.Abs(count);
            bool whole = n == Math.Floor(n);
            long i = (long)Math.Floor(n);
            long mod10 = i % 10, mod100 = i % 100;
            switch (Base(language))
            {
                // No plural forms at all.
                case "ja":
                case "zh":
                case "ko":
                case "th":
                case "vi":
                case "id":
                    return Other;

                // 0 and 1 are both singular.
                case "fr":
                    return i is 0 or 1 ? One : Other;

                case "ru":
                case "uk":
                    if (!whole) return Other;
                    if (mod10 == 1 && mod100 != 11) return One;
                    if (mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14) return Few;
                    return Many;

                case "pl":
                    if (!whole) return Other;
                    if (i == 1) return One;
                    if (mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14) return Few;
                    return Many;

                case "cs":
                case "sk":
                    if (!whole) return Many;
                    if (i == 1) return One;
                    if (i is >= 2 and <= 4) return Few;
                    return Other;

                case "ar":
                    if (!whole) return Other;
                    if (i == 0) return Zero;
                    if (i == 1) return One;
                    if (i == 2) return Two;
                    if (mod100 is >= 3 and <= 10) return Few;
                    if (mod100 is >= 11 and <= 99) return Many;
                    return Other;

                // Turkish, English, German, Spanish, Italian, Portuguese, Dutch, the Nordic languages...: 1 is singular.
                default:
                    return whole && i == 1 ? One : Other;
            }
        }

        static string Base(string language)
        {
            if (string.IsNullOrEmpty(language)) return string.Empty;
            int dash = language.IndexOfAny(new[] { '-', '_' });
            return (dash > 0 ? language.Substring(0, dash) : language).ToLowerInvariant();
        }
    }
}
