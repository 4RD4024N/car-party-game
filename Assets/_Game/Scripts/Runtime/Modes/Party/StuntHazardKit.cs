using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The modelled parts of the stunt courses' obstacles (Resources/StuntHazardKit; made by StuntKitBuilder from ArtSource/StuntKit), found by name.</summary>
    public class StuntHazardKit : ScriptableObject
    {
        [Serializable]
        public struct Part
        {
            public string name;
            public Mesh near, far;
            public Material[] nearPaints, farPaints;
        }

        public Part[] parts;

        static StuntHazardKit loaded;
        public static StuntHazardKit Instance => loaded ? loaded : loaded = Resources.Load<StuntHazardKit>("StuntHazardKit");

        // share of the screen's height under which the plain mesh does, and under which nothing is drawn
        const float FarUnder = 0.13f, GoneUnder = 0.006f;

        Dictionary<string, Part> byName;

        /// <summary>A part under a parent, at its origin unless told; it only shows, solids are the caller's.</summary>
        public Transform Place(Transform parent, string name, Vector3 at = default, bool shadows = true, float scale = 1f)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, Part>();
                foreach (var p in parts) byName[p.name] = p;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = Vector3.one * scale;
            if (!byName.TryGetValue(name, out var part))
            {
                Debug.LogError("[Stunt] No part named " + name + " in StuntHazardKit.");
                return go.transform;
            }
            Renderer Show(GameObject on, Mesh mesh, Material[] paints)
            {
                on.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shown = on.AddComponent<MeshRenderer>();
                shown.sharedMaterials = paints;
                if (!shadows) shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return shown;
            }
            var near = Show(go, part.near, part.nearPaints);
            if (!part.far) return go.transform;
            var plain = new GameObject("Far");
            plain.transform.SetParent(go.transform, false);
            var far = Show(plain, part.far, part.farPaints);
            var group = go.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(FarUnder, new[] { near }), new LOD(GoneUnder, new[] { far }) });
            group.RecalculateBounds();
            return go.transform;
        }
    }
}
