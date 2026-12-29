using UnityEngine;

namespace CarParty.UI
{
    /// <summary>The podium's model (Resources/PodiumLook, made by PodiumKit): Set, Halo and Trophy from ArtSource/Podium/podium.py.</summary>
    public class PodiumLook : ScriptableObject
    {
        public GameObject model;

        static PodiumLook loaded;
        public static PodiumLook Instance => loaded ? loaded : loaded = Resources.Load<PodiumLook>("PodiumLook");
    }
}
