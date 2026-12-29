using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Car curling's models (Resources/CurlingLook, made by CurlingKit from ArtSource/Curling/curling.py) and the stand its crowd sits in.</summary>
    public class CurlingLook : PieceLook
    {
        [Tooltip("24 m wide, its front edge on the pivot, looking along +Z.")]
        public GameObject stand;

        static CurlingLook loaded;
        public static CurlingLook Instance => loaded ? loaded : loaded = Resources.Load<CurlingLook>("CurlingLook");
    }
}
