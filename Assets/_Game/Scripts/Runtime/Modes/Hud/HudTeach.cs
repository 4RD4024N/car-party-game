using System.Collections.Generic;
using CarParty.Core;
using CarParty.Players;
using CarParty.UI;

namespace CarParty.Modes.Hud
{
    /// <summary>Teach, then be quiet: a sign's short words show the first few times the player meets it, after that the sign alone.
    /// The player can have them always or never (GameSettings.Hints).</summary>
    public static class HudTeach
    {
        public const int Times = 3;
        // away for longer than this, it is met anew
        const float Gap = 1.5f;

        static readonly Dictionary<string, (float at, bool words)> met = new();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => met.Clear();

        /// <summary>Ask as long as the sign is up: true while its words should stand beside it. Counts each time it comes up once.</summary>
        public static bool Words(string sign)
        {
            // neither counts as a meeting: back on "first times" the count goes on where it was
            if (GameSettings.Hints != HintWords.FirstTimes) return GameSettings.Hints == HintWords.Always;
            float now = UiClock.Now;
            bool words;
            if (met.TryGetValue(sign, out var last) && now - last.at < Gap) words = last.words;
            else
            {
                string key = "CarParty.HudTaught." + sign;
                int seen = ProfilePrefs.GetInt(key, 0);
                words = seen < Times;
                if (words) ProfilePrefs.SetInt(key, seen + 1);
            }
            met[sign] = (now, words);
            return words;
        }
    }
}
