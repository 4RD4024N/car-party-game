using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The traffic maps' own looks: ground sheets drawn by CarParty/Map Street, houses and trees by CarParty/Map Town. Only materials change, after the map is built</summary>
    static class TrafficLook
    {
        public enum Ground { Asphalt, Paving, Lawn, Concrete, Flagstones }

        static readonly Dictionary<(Color32, Ground), Material> grounds = new();
        static readonly Dictionary<int, Material> towns = new();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), KindId = Shader.PropertyToID("_Kind"), StyleId = Shader.PropertyToID("_Style");

        /// <summary>A ground of this colour, or null without the shader. Named as the plain material is: the surface sounds go by name and colour</summary>
        public static Material Of(Color color, Ground kind, string name = null)
        {
            var key = ((Color32)color, kind);
            if (grounds.TryGetValue(key, out var kept) && kept) return kept;
            var shader = Shader.Find("CarParty/Map Street");
            if (!shader || !shader.isSupported) return null;
            kept = new Material(shader) { name = name ?? ArenaKit.Lit(color).name };
            kept.SetColor(BaseColorId, color);
            kept.SetFloat(KindId, (float)kind);
            grounds[key] = kept;
            return kept;
        }

        static Material Town(int style)
        {
            if (towns.TryGetValue(style, out var kept) && kept) return kept;
            var shader = Shader.Find("CarParty/Map Town");
            var sheet = ArenaKit.PaletteSheet;
            if (!shader || !shader.isSupported || !sheet) return null;
            kept = new Material(shader) { name = "MapTown" + style };
            kept.SetTexture("_BaseMap", sheet);
            kept.SetFloat(StyleId, style);
            towns[style] = kept;
            return kept;
        }

        /// <summary>Every sheet of one of these colours takes its ground; every palette model takes the style <paramref name="style"/> gives its key (below 0: stays as it is)</summary>
        public static void Dress(Transform root, (Color color, Ground kind)[] sheets, System.Func<string, int> style)
        {
            var swap = new Dictionary<Material, Material>();
            foreach (var (color, kind) in sheets)
                if (Of(color, kind) is { } look) swap[ArenaKit.Lit(color)] = look;
            var palette = ArenaKit.Palette;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var material = r.sharedMaterial;
                if (!material) continue;
                if (swap.TryGetValue(material, out var ground)) r.sharedMaterial = ground;
                else if (material == palette)
                {
                    int s = style(KeyOf(r.transform, root));
                    var look = s >= 0 ? Town(s) : null;
                    if (!look) continue;
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++) if (materials[i] == palette) materials[i] = look;
                    r.sharedMaterials = materials;
                }
            }
        }

        // the model's root carries its key as its name
        static string KeyOf(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent)
                if (t.name.StartsWith("Traffic")) return t.name;
            return "";
        }
    }
}
