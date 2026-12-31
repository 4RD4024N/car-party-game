using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>With shadows on low or medium the small things of a map throw none: each is drawn again for every slice of the sun's shadow,
    /// for a patch of a few pixels. High and ultra keep them all.</summary>
    public static class MapShadows
    {
        // m, the longest side: under this no shadow, by the Shadows setting (off, low, medium)
        static readonly float[] Smallest = { 0f, 1.6f, 0.8f };
        const float Largest = 1.6f;

        struct Small
        {
            public MeshRenderer renderer;
            public ShadowCastingMode own;
            public float size;
            public bool off;
        }

        static readonly List<Small> small = new();
        static readonly List<MeshRenderer> found = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            small.Clear();
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            GraphicsOptions.Changed -= Apply;
            GraphicsOptions.Changed += Apply;
        }

        // the maps come on top of the game's own scene, built by the time they count as loaded
        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            small.RemoveAll(s => !s.renderer);
            if (mode != LoadSceneMode.Additive) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, found);
                foreach (var r in found)
                {
                    if (r.shadowCastingMode is ShadowCastingMode.Off or ShadowCastingMode.ShadowsOnly) continue;
                    var size = r.bounds.size;
                    float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                    if (longest >= Largest || r.GetComponentInParent<CarController>(true)) continue;
                    small.Add(new Small { renderer = r, own = r.shadowCastingMode, size = longest });
                }
            }
            found.Clear();
            Apply();
        }

        static void Apply()
        {
            int setting = GraphicsOptions.Shadows.Index;
            float least = setting < Smallest.Length ? Smallest[setting] : 0f;
            for (int i = 0; i < small.Count; i++)
            {
                var s = small[i];
                bool off = s.size < least;
                if (!s.renderer || off == s.off) continue;
                s.renderer.shadowCastingMode = off ? ShadowCastingMode.Off : s.own;
                s.off = off;
                small[i] = s;
            }
        }
    }
}
