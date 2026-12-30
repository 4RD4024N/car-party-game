using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Rising lava's models (Resources/LavaLook, made by LavaKit from ArtSource/Lava/lava.py).</summary>
    public class LavaLook : PieceLook
    {
        public Material road;
        /// <summary>The generated maps' roads, found by the ends of their names.</summary>
        public Material[] roads;

        public Material Road(string name)
        {
            foreach (var one in roads ?? System.Array.Empty<Material>())
                if (one && one.name.EndsWith("_" + name)) return one;
            return road;
        }

        /// <summary>The paint by this name, off whichever piece wears it.</summary>
        public Material Paint(string name)
        {
            if (!model) return null;
            foreach (var piece in model.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var paint in piece.sharedMaterials)
                    if (paint && paint.name.EndsWith("_" + name)) return paint;
            return null;
        }

        static LavaLook loaded;
        public static LavaLook Instance => loaded ? loaded : loaded = Resources.Load<LavaLook>("LavaLook");
    }
}
