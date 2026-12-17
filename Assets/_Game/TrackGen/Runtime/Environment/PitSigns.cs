using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The words on a pit bay (GV_PitGarage, the race tracks' and the lobby's): the team's or the player's name across the band over the
    /// balcony, the box's number on the panel over the door. The model's own frame: its front faces +z, its floor at y 0
    /// (gulf_venue.py's -y and z).
    /// </summary>
    public static class PitSigns
    {
        // the band: 1.2 m of the team's colour at y 10.55..11.75, its face 1.3 m out; the panel's dark inset: 0.62 m at
        // y 5.9..6.52, 0.85 m out, 1.5 m short of the bay's sides
        const float BandY = 11.15f, BandOut = 1.32f, BandHeight = 0.62f;
        const float PanelY = 6.21f, PanelOut = 0.87f, PanelHeight = 0.34f;

        /// <summary>Fun names for the bays nobody is in, and for the race tracks' teams.</summary>
        public static readonly string[] Teams =
        {
            "PISTON PIRATES", "SKID ROW RACING", "NITRO NOMADS", "BUMPER CREW", "CRUMPLE ZONE", "OIL SLICK GP",
            "TOW TRUCK TITANS", "BURNOUT BROS", "LUGNUT LEGENDS", "HANDBRAKE HEROES", "TURBO TORTOISE", "SPARKPLUG SQUAD",
        };

        public readonly struct Signs
        {
            public readonly TextMesh band, panel;
            public Signs(TextMesh band, TextMesh panel)
            {
                this.band = band;
                this.panel = panel;
            }
        }

        /// <summary>Writes both on a bay <paramref name="halfWidth"/> wide either side of its middle.</summary>
        public static Signs Dress(Transform bay, float halfWidth, string name, int box, Font font, Material material, Color? team = null)
        {
            if (!bay || !font) return default;
            var old = bay.Find("Signs");
            if (old) Remove(old.gameObject);
            var root = new GameObject("Signs").transform;
            root.SetParent(bay, false);
            var band = Line(root, "Band", new Vector3(0f, BandY, BandOut), BandHeight, font, material);
            var panel = Line(root, "Panel", new Vector3(0f, PanelY, PanelOut), PanelHeight, font, material);
            if (team.HasValue) Ink(band, team.Value);
            var signs = new Signs(band, panel);
            Set(signs.band, name, (halfWidth - 0.5f) * 2f, BandHeight);
            Set(signs.panel, $"BOX {box}", (halfWidth - 1.7f) * 2f, PanelHeight);
            return signs;
        }

        /// <summary>A line's words, shrunk to fit <paramref name="width"/> when they are long.</summary>
        public static void Set(TextMesh line, string words, float width, float height)
        {
            if (!line) return;
            words = string.IsNullOrEmpty(words) ? "" : words.Trim().ToUpperInvariant();
            if (line.text == words) return;
            line.text = words;
            // capitals are about 0.7 of the size and as wide as 0.62 of it, bold a little more
            float wanted = Mathf.Max(1, words.Length) * height * 0.66f;
            float fit = wanted > width ? width / wanted : 1f;
            line.characterSize = height * fit / (12f * 0.7f);
        }

        /// <summary>White on the band, dark navy where the band is pale (silver, pink).</summary>
        public static void Ink(TextMesh line, Color band)
        {
            if (!line) return;
            float light = band.r * 0.3f + band.g * 0.59f + band.b * 0.11f;
            line.color = light > 0.55f ? new Color(0.09f, 0.12f, 0.2f) : Color.white;
        }

        static TextMesh Line(Transform parent, string name, Vector3 at, float height, Font font, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            // read from in front of the bay, looking at it along -z
            go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.fontSize = 120;
            mesh.characterSize = height / (12f * 0.7f);
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = Color.white;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material ? material : font.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        static void Remove(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }
    }
}
