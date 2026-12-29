using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Rising lava's models (Resources/LavaLook, made by LavaKit from ArtSource/Lava/lava.py).</summary>
    public class LavaLook : PieceLook
    {
        static LavaLook loaded;
        public static LavaLook Instance => loaded ? loaded : loaded = Resources.Load<LavaLook>("LavaLook");
    }
}
