using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The comic page's own textures, meshes and materials: gone with its root (the floor is rebuilt per round size).</summary>
    public sealed class PaintComicAssets : MonoBehaviour
    {
        readonly List<Object> owned = new();

        public void Add(Object asset) => owned.Add(asset);

        void OnDestroy()
        {
            foreach (var asset in owned)
                if (asset) Destroy(asset);
            owned.Clear();
        }
    }
}
