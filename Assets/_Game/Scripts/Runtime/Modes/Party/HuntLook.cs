using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The night hunt's cursed village: its models (Resources/HuntLook, made by HuntKit from ArtSource/NightHunt/village.py).</summary>
    public class HuntLook : PieceLook
    {
        static HuntLook loaded;
        public static HuntLook Instance => loaded ? loaded : loaded = Resources.Load<HuntLook>("HuntLook");
    }
}
