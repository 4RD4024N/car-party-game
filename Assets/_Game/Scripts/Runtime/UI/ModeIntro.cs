using CarParty.Modes;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>
    /// Which mini games this machine's player has played (kept in PlayerPrefs): a new one gets a "YENİ OYUN" ribbon on
    /// its card and, through its first round, a box with its full rules.
    /// </summary>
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
    }
}
