using CarParty.Localization;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Played-mode tracking (PlayerPrefs) and a mode's intro text.</summary>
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

        /// <summary>The rules' first sentence: the goal.</summary>
        public static string Goal(GameMode mode) => mode ? FirstSentence(mode.Instructions) : string.Empty;

        /// <summary>Loc key of the mode's keys line, null when none.</summary>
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
                "CopsAndRobbersMode" => "cops",
                "DynoMode" => "dyno",
                "StuntRaceMode" => "stunt",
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
