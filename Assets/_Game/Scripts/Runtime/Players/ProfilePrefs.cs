using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>PlayerPrefs for what the player picks. While <see cref="Trying"/> (the editor's UI gallery) changes stay in memory and
    /// are dropped at the end: clicking through the garage there never touches the real save.</summary>
    public static class ProfilePrefs
    {
        // a null value: deleted
        static Dictionary<string, object> tried;

        public static bool Trying
        {
            get => tried != null;
            set => tried = value ? tried ?? new Dictionary<string, object>() : null;
        }

        public static int GetInt(string key, int fallback) =>
            tried != null && tried.TryGetValue(key, out var v) ? v is int i ? i : fallback : PlayerPrefs.GetInt(key, fallback);

        public static string GetString(string key, string fallback) =>
            tried != null && tried.TryGetValue(key, out var v) ? v as string ?? fallback : PlayerPrefs.GetString(key, fallback);

        public static void SetInt(string key, int value)
        {
            if (tried != null) tried[key] = value;
            else PlayerPrefs.SetInt(key, value);
        }

        public static void SetString(string key, string value)
        {
            if (tried != null) tried[key] = value;
            else PlayerPrefs.SetString(key, value);
        }

        public static void DeleteKey(string key)
        {
            if (tried != null) tried[key] = null;
            else PlayerPrefs.DeleteKey(key);
        }

        public static void Save()
        {
            if (tried == null) PlayerPrefs.Save();
        }
    }
}
