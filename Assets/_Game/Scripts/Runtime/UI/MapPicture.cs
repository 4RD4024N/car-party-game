using UnityEngine;

namespace CarParty.UI
{
    /// <summary>The loading screen's picture of a map, by the map's name key. Only the one on screen is in memory. Editor: MapPictures takes them.</summary>
    public static class MapPicture
    {
        /// <summary>Under a Resources folder.</summary>
        public const string Folder = "MapPictures/";

        static string shownKey;
        static ResourceRequest asked;
        static Texture2D still;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() => (shownKey, asked, still) = (null, null, null);

        public static string FileFor(string key) => key.Replace('.', '_');

        /// <summary>The picture for this map, null while it is read or when there is none (<see cref="Missing"/>).</summary>
        public static Texture2D For(string key)
        {
            if (key != shownKey)
            {
                Release();
                shownKey = key;
                if (string.IsNullOrEmpty(key)) return null;
                // the UI gallery draws without playing: nothing would finish the request there
                if (!Application.isPlaying) still = Resources.Load<Texture2D>(Folder + FileFor(key));
                else asked = Resources.LoadAsync<Texture2D>(Folder + FileFor(key));
            }
            return still ? still : asked != null && asked.isDone ? asked.asset as Texture2D : null;
        }

        /// <summary>The map asked for last has no picture.</summary>
        public static bool Missing => !still && (asked == null || asked.isDone && !asked.asset);

        public static void Release()
        {
            if (asked != null && asked.isDone && asked.asset) Resources.UnloadAsset(asked.asset);
            (shownKey, asked, still) = (null, null, null);
        }
    }
}
