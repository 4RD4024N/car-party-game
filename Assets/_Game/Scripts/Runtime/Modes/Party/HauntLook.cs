using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The night hunt's own look on palette models: grounds and mushroom flesh drawn by CarParty/Map Night Palette</summary>
    static class HauntLook
    {
        static readonly Dictionary<string, Material> looks = new();
        static readonly int KindId = Shader.PropertyToID("_Kind"), OwnId = Shader.PropertyToID("_Own"), GreenId = Shader.PropertyToID("_Green"),
            WaysId = Shader.PropertyToID("_Ways"), MiddleId = Shader.PropertyToID("_Middle");

        /// <summary>Earth and grass; <paramref name="own"/>: how far the model's own colours say where, <paramref name="ways"/>: trodden ways (z of one along x, x of two along z, half width)</summary>
        public static Material Ground(string name, Vector3 middle, float own, float green, Vector4 ways = default)
        {
            var m = Make(name);
            if (!m) return null;
            m.SetFloat(KindId, 0f);
            m.SetFloat(OwnId, own);
            m.SetFloat(GreenId, green);
            m.SetVector(WaysId, ways);
            m.SetVector(MiddleId, middle);
            return m;
        }

        public static Material Flesh()
        {
            var m = Make("HauntShroomFlesh");
            if (m) m.SetFloat(KindId, 1f);
            return m;
        }

        static Material Make(string name)
        {
            if (looks.TryGetValue(name, out var kept) && kept) return kept;
            var shader = Shader.Find("CarParty/Map Night Palette");
            if (!shader || !shader.isSupported) return null;
            kept = new Material(shader) { name = name };
            if (ArenaKit.PaletteSheet is { } sheet) kept.SetTexture("_BaseMap", sheet);
            looks[name] = kept;
            return kept;
        }

        /// <summary>What the model draws with the arena palette, it draws with the look; a plain box without a model stays as it is</summary>
        public static void Wear(GameObject model, Material look)
        {
            var palette = ArenaKit.Palette;
            if (!model || !look || !palette) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] == palette)
                    {
                        materials[i] = look;
                        any = true;
                    }
                if (any) r.sharedMaterials = materials;
            }
        }
    }
}
