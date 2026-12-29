using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Blind valet's models (Resources/ValetLook, made by ValetKit from ArtSource/Valet/valet.py).</summary>
    public class ValetLook : PieceLook
    {
        static ValetLook loaded;
        public static ValetLook Instance => loaded ? loaded : loaded = Resources.Load<ValetLook>("ValetLook");
    }
}
