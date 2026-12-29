using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The dirt derby's arena and fair, and the skate park's shore (Resources/DerbyLook, made by DerbyKit from ArtSource/Derby/derby.py).</summary>
    public class DerbyLook : PieceLook
    {
        static DerbyLook loaded;
        public static DerbyLook Instance => loaded ? loaded : loaded = Resources.Load<DerbyLook>("DerbyLook");
    }
}
