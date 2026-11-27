using System;
using System.Globalization;

namespace CarParty.Localization
{
    /// <summary>
    /// Case endings glued to a placeholder in the tables: <c>{player|gen} odası</c> → "Arda'nın odası", "Mehmet'in
    /// odası"; <c>Seviye {n|loc}</c> → "Seviye 6'da", "Seviye 5'te". Turkish picks the ending by vowel harmony and the
    /// last sound (numbers by how they are said); every other language writes the value as it is.
    /// <para>Cases: <c>gen</c> (-in), <c>loc</c> (-de), <c>abl</c> (-den), <c>dat</c> (-e), <c>acc</c> (-i).</para>
    /// </summary>
    public static class LocSuffix
    {
        /// <summary><paramref name="value"/> with the ending <paramref name="kind"/> in <paramref name="language"/>.</summary>
        public static string Apply(string value, string kind, string language)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(kind) || language != "tr") return value;
            string spoken = Spoken(value);
            char vowel = LastVowel(spoken);
            bool endsInVowel = IsVowel(spoken[spoken.Length - 1]);
            bool hard = "fstkçşhp".IndexOf(spoken[spoken.Length - 1]) >= 0;
            char two = "eiöü".IndexOf(vowel) >= 0 ? 'e' : 'a';
            char four = vowel switch
            {
                'a' or 'ı' => 'ı',
                'o' or 'u' => 'u',
                'ö' or 'ü' => 'ü',
                _ => 'i',
            };
            string ending = kind switch
            {
                "gen" => (endsInVowel ? "n" : string.Empty) + four + "n",
                "acc" => (endsInVowel ? "y" : string.Empty) + four,
                "dat" => (endsInVowel ? "y" : string.Empty) + two,
                "loc" => (hard ? "t" : "d") + two.ToString(),
                "abl" => (hard ? "t" : "d") + two.ToString() + "n",
                _ => null,
            };
            return ending == null ? value : value + "'" + ending;
        }

        static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        // The word as it ends when said: a number by its last spoken word, letters lower-cased the Turkish way.
        static string Spoken(string value)
        {
            string trimmed = value.Trim();
            string digits = trimmed.Replace(".", string.Empty).Replace(",", string.Empty);
            if (digits.Length > 0 && long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out long n))
                return NumberWord(n);
            string lower = trimmed.ToLower(Turkish);
            // Trailing marks ("Ali!", "Ece)") do not change the sound.
            int end = lower.Length;
            while (end > 1 && !char.IsLetterOrDigit(lower[end - 1])) end--;
            lower = lower.Substring(0, end);
            if (lower.Length > 0 && char.IsDigit(lower[lower.Length - 1]))
            {
                int start = lower.Length;
                while (start > 0 && char.IsDigit(lower[start - 1])) start--;
                if (long.TryParse(lower.Substring(start), NumberStyles.None, CultureInfo.InvariantCulture, out long tail))
                    return NumberWord(tail);
            }
            return lower.Length > 0 ? lower : "e";
        }

        static readonly string[] Ones = { "sıfır", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz" };
        static readonly string[] Tens = { "", "on", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş", "seksen", "doksan" };

        static string NumberWord(long n)
        {
            n = Math.Abs(n);
            if (n == 0) return "sıfır";
            if (n % 10 != 0) return Ones[n % 10];
            if (n % 100 != 0) return Tens[n / 10 % 10];
            if (n % 1000 != 0) return "yüz";
            if (n % 1000000 != 0) return "bin";
            if (n % 1000000000 != 0) return "milyon";
            return "milyar";
        }

        static bool IsVowel(char c) => "aeıioöuü".IndexOf(c) >= 0;

        // The word's last vowel; a word without one (an abbreviation) goes as front vowels do.
        static char LastVowel(string word)
        {
            for (int i = word.Length - 1; i >= 0; i--)
                if (IsVowel(word[i])) return word[i];
            return 'e';
        }
    }
}
