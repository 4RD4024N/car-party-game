using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Neon Tokyo's looks-only motion: flickering signs, LED tower screens, the far beacon; owns the materials the map made and frees them with it</summary>
    public sealed class TrafficTokyoRig : MonoBehaviour
    {
        const int ScreenRows = 7;

        readonly List<Object> owned = new();
        readonly List<(Material material, Color color, float strength, float seed)> flickers = new();
        readonly List<Material> screenRows = new();
        Material beacon;

        static readonly Color[][] Ads =
        {
            new[] { new Color(1f, 0.17f, 0.84f), new Color(0.48f, 0.24f, 1f), new Color(0.13f, 0.9f, 1f) },
            new[] { new Color(1f, 0.35f, 0.1f), new Color(1f, 0.8f, 0.1f), new Color(0.95f, 0.15f, 0.3f) },
            new[] { new Color(0.13f, 0.9f, 1f), new Color(0.95f, 0.97f, 1f), new Color(0.3f, 0.6f, 1f) },
            new[] { new Color(0.2f, 1f, 0.5f), new Color(0.1f, 0.6f, 1f), new Color(1f, 0.95f, 0.5f) },
        };

        public T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        public Material ModelGlow(float strength)
        {
            var material = NewLit("TokyoGlow");
            var source = ArenaKit.Palette;
            var texture = source && source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            if (texture)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_EmissionMap", texture);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", Color.white * strength);
            material.SetFloat("_Smoothness", 0.35f);
            return material;
        }

        public Material FlickerGlow(float strength, float seed)
        {
            var material = ModelGlow(strength);
            flickers.Add((material, Color.white, strength, seed));
            return material;
        }

        /// <summary>The towers' walls and windows, drawn by their own shader; the plain glow without it</summary>
        public Material Towers()
        {
            var shader = Shader.Find("CarParty/Tokyo Tower");
            return shader && shader.isSupported ? Own(new Material(shader) { name = "TokyoTower" }) : ModelGlow(0.6f);
        }

        /// <summary>Dry road paint: matte, no wet sheen (docs/ART_DIRECTION.md)</summary>
        public Material Road(Color color)
        {
            if (TrafficLook.Of(color, TrafficLook.Ground.Asphalt, "TokyoRoad") is { } drawn) return drawn;
            var material = NewLit("TokyoRoad");
            material.SetColor("_BaseColor", color);
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_Smoothness", 0.3f);
            material.SetFloat("_Metallic", 0f);
            return material;
        }

        Material NewLit(string name)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = name };
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return Own(material);
        }

        public Material ScreenRow(int row)
        {
            while (screenRows.Count <= row) screenRows.Add(Own(ArenaKit.Glow(Ads[0][screenRows.Count / 3 % 3], 1f)));
            return screenRows[row];
        }

        public int RowCount => ScreenRows;

        public Material Beacon()
        {
            if (!beacon) beacon = Own(ArenaKit.Glow(new Color(1f, 0.1f, 0.08f), 4f));
            return beacon;
        }

        void Update()
        {
            float t = Time.time;
            foreach (var (material, color, strength, seed) in flickers)
            {
                float phase = Mathf.Repeat(t * 0.17f + seed, 1f);
                bool stutter = phase < 0.08f && Mathf.Sin(t * 47f + seed * 19f) > -0.1f;
                material.SetColor("_EmissionColor", color * (stutter ? strength * 0.12f : strength));
            }

            if (screenRows.Count > 0)
            {
                // a new ad every 6 s: colours scrolling up the bands, white flash as it comes
                int ad = Mathf.FloorToInt(t / 6f);
                var colors = Ads[Mathf.Abs(ad) % Ads.Length];
                float since = t - ad * 6f;
                float flash = Mathf.Clamp01(1f - since * 5f);
                for (int row = 0; row < screenRows.Count; row++)
                {
                    float s = Mathf.Repeat(row * 0.33f - t * 0.55f, colors.Length);
                    int a = Mathf.FloorToInt(s) % colors.Length;
                    Color c = Color.Lerp(colors[a], colors[(a + 1) % colors.Length], s - Mathf.Floor(s));
                    ArenaKit.SetGlow(screenRows[row], Color.Lerp(c, Color.white, flash * 0.6f), 1f + flash * 0.4f);
                }
            }

            if (beacon) ArenaKit.SetGlow(beacon, new Color(1f, 0.1f, 0.08f), Mathf.Repeat(t, 1.6f) < 0.45f ? 5f : 0.25f);
        }

        void OnDestroy()
        {
            foreach (var thing in owned)
                if (thing) Destroy(thing);
            owned.Clear();
            flickers.Clear();
            screenRows.Clear();
        }
    }
}
