using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>The host's last modes, maps and rules, put back in the next room. Practice keeps its own.</summary>
    public static class RoomSetup
    {
        const string RoomKey = "carparty.room.setup", PracticeKey = "carparty.practice.setup";

        /// <summary>Set by test runs and benches: rooms start on the game's defaults and nothing is written.</summary>
        public static bool Off { get; set; }

        /// <summary>A mode by its class and its maps by their name keys, so a new mode or map moves nobody's choice.</summary>
        public readonly struct ModeInfo
        {
            public readonly string Name;
            public readonly string[] Maps;

            public ModeInfo(string name, string[] maps)
            {
                Name = name;
                Maps = maps;
            }
        }

        [Serializable]
        class Saved
        {
            // all: also the modes a later version adds
            public bool all = true;
            public List<string> modes = new();
            public List<SavedMaps> maps = new();
            public MatchRules rules;
        }

        [Serializable]
        class SavedMaps
        {
            public string mode;
            public List<string> maps = new();
        }

        public static string Write(IReadOnlyList<ModeInfo> modes, int modeMask, IReadOnlyList<int> mapPicks, MatchRules rules)
        {
            var saved = new Saved { rules = rules };
            for (int i = 0; i < modes.Count; i++)
            {
                if ((modeMask & (1 << i)) != 0) saved.modes.Add(modes[i].Name);
                int picks = i < mapPicks.Count ? mapPicks[i] : 0;
                if (picks == 0) continue;
                var maps = new SavedMaps { mode = modes[i].Name };
                for (int m = 0; m < modes[i].Maps.Length; m++)
                    if ((picks & (1 << m)) != 0) maps.maps.Add(modes[i].Maps[m]);
                saved.maps.Add(maps);
            }
            // none picked: a room that can't start is not worth keeping
            saved.all = saved.modes.Count == modes.Count || saved.modes.Count == 0;
            if (saved.all) saved.modes.Clear();
            return JsonUtility.ToJson(saved);
        }

        /// <summary>False when there is nothing readable; modes and maps that are gone are left out.</summary>
        public static bool Read(string json, IReadOnlyList<ModeInfo> modes, out int modeMask, out int[] mapPicks, out MatchRules rules)
        {
            modeMask = ~0;
            mapPicks = new int[modes.Count];
            rules = default;
            if (string.IsNullOrEmpty(json)) return false;
            Saved saved;
            try
            {
                saved = JsonUtility.FromJson<Saved>(json);
            }
            catch (ArgumentException)
            {
                return false;
            }
            if (saved == null) return false;
            rules = saved.rules;
            int mask = 0;
            for (int i = 0; i < modes.Count; i++)
            {
                string name = modes[i].Name;
                if (saved.modes.Contains(name)) mask |= 1 << i;
                var maps = saved.maps.Find(m => m.mode == name);
                if (maps == null) continue;
                int picks = 0;
                for (int m = 0; m < modes[i].Maps.Length; m++)
                    if (maps.maps.Contains(modes[i].Maps[m])) picks |= 1 << m;
                // every map is the same as any map
                mapPicks[i] = picks == (1 << modes[i].Maps.Length) - 1 ? 0 : picks;
            }
            if (!saved.all && mask != 0) modeMask = mask;
            return true;
        }

        public static string Stored(bool practice) => PlayerPrefs.GetString(practice ? PracticeKey : RoomKey, string.Empty);

        public static void Store(bool practice, string json)
        {
            PlayerPrefs.SetString(practice ? PracticeKey : RoomKey, json);
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Off = false;
    }
}
