using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Which mini games this player has played (PlayerPrefs), and what a mode's intro says: its first rule sentence and the keys it uses.</summary>
    public static class ModeIntro
    {
        static string Key(GameMode mode) => "CarParty.SeenMode." + mode.GetType().Name;

        public static bool IsNew(GameMode mode) => mode && PlayerPrefs.GetInt(Key(mode), 0) == 0;

        public static void MarkSeen(GameMode mode)
        {
            if (!mode || !IsNew(mode)) return;
            PlayerPrefs.SetInt(Key(mode), 1);
            PlayerPrefs.Save();
        }

        /// <summary>What to do, in one sentence: the rules' first sentence, which every language writes as the goal.</summary>
        public static string Goal(GameMode mode) => mode ? FirstSentence(mode.Instructions) : string.Empty;

        /// <summary>The loc key of the mode's own keys line ("{Horn} throw the bomb"), null when it has none.</summary>
        public static string KeysKey(GameMode mode)
        {
            if (!mode) return null;
            string id = mode.GetType().Name switch
            {
                "RaceMode" => "race",
                "CombatRaceMode" => "combat",
                "BombMode" => "bomb",
                "DriftMode" => "drift",
                "LabyrinthMode" => "maze",
                "NightHuntMode" => "night",
                "TronMode" => "tron",
                _ => null,
            };
            return id != null && Loc.Has($"mode.{id}.keys") ? $"mode.{id}.keys" : null;
        }

        public static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int end = text.IndexOfAny(new[] { '!', '.', '?' });
            return end > 0 ? text.Substring(0, end + 1) : text;
        }
    }
}
