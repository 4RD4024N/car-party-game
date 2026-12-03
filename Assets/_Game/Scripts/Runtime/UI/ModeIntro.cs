using CarParty.Modes;
using UnityEngine;

namespace CarParty.UI
{
    /// <summary>Which mini games this player has played (PlayerPrefs): a new one gets a ribbon and a rules box in its first round.</summary>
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
