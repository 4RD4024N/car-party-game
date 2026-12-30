using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.ParkGen.EditorTools;
using CarParty.PitchGen.EditorTools;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.FlagGen.EditorTools
{
    // what stands on the links and round them, and the town
    public static partial class FlagGolf
    {
        static readonly Color32 White = new(238, 236, 228, 255), Slate = new(78, 86, 98, 255), SlateWarm = new(104, 96, 96, 255), Sandstone = new(196, 176, 138, 255), Greystone = new(158, 152, 140, 255), Harl = new(226, 214, 188, 255), Rose = new(204, 158, 130, 255),
            Oak = new(146, 102, 62, 255), Dark = new(38, 40, 44, 255), Lit = new(255, 214, 146, 255), Lead = new(96, 118, 112, 255);
        const string Tea = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/", Plants = "Assets/_Game/ParkGen/Kit/Plants/";

        // ---------- cover ----------

        static void Cover(Transform root)
        {
            var solid = new GameObject("Cover").transform;
            solid.SetParent(root, false);
            var s = new Shape();
            FlagStone beds = new(2.4f), crags = new(1f);
            var gorse = new List<(string, Vector3, float, float)>();
            var trees = new List<(string, Vector3, float, float)>();
            var random = new System.Random(5);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Shape cart = Cart(), mower = Mower();
            Mesh cartMesh = Keep(cart.Loose("GolfCart"), Assets), mowerMesh = Keep(mower.Loose("Mower"), Assets);

            foreach (int k in new[] { 1, -1 })
            {
                Vector3 At(float x, float z) => new(x * k, Lawn(x * k, z * k), z * k);
                Quaternion Turn(float degrees) => Quaternion.Euler(0f, -degrees + (k < 0 ? 180f : 0f), 0f);

                // gorse in long stone beds, high enough to hide a car
                foreach (var (x, z, r) in new[] { (18f, 9f, 60f), (19f, -9f, -60f) })
                {
                    var at = At(x, z);
                    var turn = Turn(r);
                    beds.Box(at + Vector3.up * 0.42f, new Vector3(12.4f, 1.36f, 2.3f), turn, 0.03f);
                    for (float u = -6f; u <= 6.01f; u += 0.75f)
                        foreach (int e in new[] { -1, 1 })
                            s.Box(at + turn * new Vector3(u, 1.16f, e * 1.02f), new Vector3(0.7f, 0.2f, 0.34f), Color32.Lerp(Cope, CopeDark, Next(0f, 1f)), turn, 0.08f);
                    for (float u = -5.4f; u <= 5.5f; u += 1.2f)
                        gorse.Add((Plants + "Park_Bush_Flowering.prefab", at + turn * new Vector3(u, 0.95f, Next(-0.3f, 0.3f)), Next(0f, 360f), Next(1.25f, 1.45f)));
                    Solid(solid, "Gorse bed", at + Vector3.up * 1.4f, new Vector3(12.4f, 3.6f, 2.3f), Surface("Stone"), turn);
                }

                // the starter's hut: harled walls, a slate roof, a counter under an awning
                {
                    var at = At(29f, 30.5f);
                    var turn = Turn(20f);
                    Hut(s, at, turn);
                    Solid(solid, "Hut", at + Vector3.up * 2.4f, new Vector3(7.8f, 5.2f, 5.4f), Surface("Stone"), turn);
                    // a table under a parasol round the corner
                    var table = At(24.5f, 28.5f);
                    s.Bar(table, table + Vector3.up * 2.45f, 0.08f, 0.07f, White, 8);
                    s.Turned(table, Quaternion.identity, 14, 0.2f, (0.36f, 0f, Greystone), (0.36f, 0.1f, Greystone), (0.1f, 0.14f, White), (0.1f, 0.74f, White), (0.72f, 0.75f, Oak), (0.72f, 0.82f, Oak), (0f, 0.83f, Oak));
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 Rim(int c) => table + new Vector3(Mathf.Cos(c * Mathf.PI / 4f) * 1.35f, 2.12f, Mathf.Sin(c * Mathf.PI / 4f) * 1.35f);
                        var c = i % 2 == 0 ? new Color32(32, 92, 70, 255) : White;
                        Facing(s, c, 0.12f, 0f, Vector3.up, Rim(i), Rim(i + 1), table + Vector3.up * 2.6f);
                        Facing(s, c, 0.12f, 0f, Vector3.down, Rim(i), Rim(i + 1), table + Vector3.up * 2.57f);
                    }
                    FlagKit.Round(solid, "Parasol", table, 0.8f, 2.4f, "Wood");
                    Solid(solid, "Counter", at + turn * new Vector3(0f, 1.4f, 3.4f), new Vector3(5.4f, 3f, 1.5f), Surface("Wood"), turn);
                }

                // a beehive dovecote, and a sycamore in a ring of stone
                {
                    var at = At(50f, -30f);
                    Dovecote(s, at, Turn(120f));
                    FlagKit.Round(solid, "Dovecote", at, 2f, 5f, "Stone");
                    at = At(46f, 31f);
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * 360f / 14f;
                        s.Box(at + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.5f, 1.72f), new Vector3(0.8f, 1.2f, 0.5f), Color32.Lerp(Greystone, CopeDark, Next(0f, 1f)), Quaternion.Euler(0f, a, 0f), 0.08f, 0f, 0.06f);
                        s.Box(at + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 1.18f, 1.7f), new Vector3(0.84f, 0.18f, 0.62f), Cope, Quaternion.Euler(0f, a, 0f), 0.08f);
                    }
                    s.Turned(at + Vector3.up * 1.02f, Quaternion.identity, 14, 0.05f, (1.6f, 0f, Moss), (0f, 0.12f, Moss));
                    trees.Add((Tea + "KitChestnut.prefab", at + Vector3.up * 0.9f, Next(0f, 360f), 0.72f));
                    FlagKit.Round(solid, "Tree ring", at, 2f, 3.4f, "Stone");
                }

                // a crag the course was laid round
                {
                    var at = At(5f, 13.5f);
                    // beds of rock tipped the same way, split along their joints
                    var tip = Quaternion.Euler(0f, k < 0 ? 205f : 25f, 0f) * Quaternion.Euler(0f, 0f, 14f);
                    foreach (var (x, y, z, w, h, d, yaw) in new[] { (0f, 0.55f, 0f, 4.1f, 1.7f, 3.6f, 0f), (0.25f, 1.5f, -0.2f, 3.3f, 1.1f, 2.9f, 9f), (-0.35f, 2.25f, 0.1f, 2.3f, 0.95f, 2f, -7f), (0.5f, 2.75f, -0.3f, 1.2f, 0.6f, 1.3f, 16f), (1.7f, 0.5f, 1f, 1.5f, 1.5f, 1.6f, 31f), (-1.6f, 0.6f, -1.2f, 1.6f, 1.7f, 1.5f, -24f), (1.2f, 0.7f, -1.5f, 1.4f, 1.3f, 1.2f, 12f), (-1.5f, 0.3f, 1.4f, 1.3f, 1f, 1.2f, 44f) })
                        crags.Box(at + Quaternion.Euler(0f, k < 0 ? 180f : 0f, 0f) * new Vector3(x, y, z), new Vector3(w, h, d), tip * Quaternion.Euler(0f, yaw, 0f), 0.16f);
                    FlagKit.Round(solid, "Crag", at, 2.3f, 2.9f, "Stone");
                }

                foreach (var (x, z, r) in new[] { (63f, -24f, 100f), (14f, 34f, -70f) })
                {
                    var at = At(x, z);
                    var go = Show(root, "Golf cart", cartMesh, true, CoatBaker.Coat());
                    go.transform.SetLocalPositionAndRotation(at, Turn(r));
                    Solid(solid, "Golf cart", at + Vector3.up * 1.05f, new Vector3(1.5f, 2.1f, 2.7f), Surface("Metal"), Turn(r));
                }
                {
                    var at = At(58f, 24f);
                    var go = Show(root, "Mower", mowerMesh, true, CoatBaker.Coat());
                    go.transform.SetLocalPositionAndRotation(at, Turn(30f));
                    Solid(solid, "Mower", at + Vector3.up * 0.8f, new Vector3(2.2f, 1.6f, 3.7f), Surface("Metal"), Turn(30f));
                }

                // each base's own colours on poles, outside the dyke where no car meets them
                for (int i = 0; i < 5; i++)
                {
                    float t = Mathf.PI + (i - 2) * 0.2f + (k > 0 ? Mathf.PI : 0f);
                    var p = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (Edge(t) + 2.1f);
                    FlagKit.Banner(root, Assets, new Vector3(p.x, LandAt(p.x, p.y) - 0.1f, p.y), k * 90f, FlagKit.Team(p.x), White);
                }
            }
            Show(root, "Cover stone", Keep(beds.Loose("Beds"), Assets), true, Masonry);
            Show(root, "Crags", Keep(crags.Loose("Crags"), Assets), true, FlagKit.Matt(Folder + "/M_Golf_Crag.mat", "A09888", 6, 0.9f, 0.7f));
            Show(root, "Cover things", Keep(s.Loose("CoverThings"), Assets), true, CoatBaker.Coat());
            Merged(root, "Trees", Assets, true, trees);

            Blooming(Merged(root, "Gorse", Assets, true, gorse), 0.3f);
            // more of it on the dunes behind the dyke
            var wild = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < 2400 && wild.Count < 150; i++)
            {
                float t = Next(0f, Mathf.PI * 2f), beyond = Next(2.6f, 34f), x = Mathf.Cos(t) * (Edge(t) + beyond), z = Mathf.Sin(t) * (Edge(t) + beyond);
                if (Mathf.PerlinNoise(x / 13f + 50f, z / 13f + 50f) < 0.56f || !Free(x, z, 2f) || Mathf.Abs(beyond - 9f) < 2.6f || z > Coast(x) - 24f) continue;
                wild.Add((Plants + "Park_Bush_Flowering.prefab", new Vector3(x, LandAt(x, z) - 0.2f, z), Next(0f, 360f), Next(1f, 1.9f)));
            }
            Blooming(Merged(root, "Wild gorse", Assets, true, wild, 1), 0.3f);
        }

        /// <summary>Bushes turned to gorse: dark thorny green, <paramref name="share"/> of their upper leaves yellow flowers.</summary>
        static void Blooming(GameObject bushes, float share)
        {
            var renderer = bushes.GetComponent<Renderer>();
            renderer.sharedMaterials = System.Array.ConvertAll(renderer.sharedMaterials, m =>
            {
                var own = Copy($"{Folder}/M_Golf_Gorse_{m.name}.mat", AssetDatabase.GetAssetPath(m), System.Array.Empty<(string, string)>());
                own.enableInstancing = m.enableInstancing;
                foreach (var (name, hex) in new[] { ("_BaseColor", "6F8A3A"), ("_DeepColor", "2A4322"), ("_BloomColor", "F2B91A") }) if (own.HasProperty(name)) own.SetColor(name, Hex(hex));
                return own;
            });
            var mesh = bushes.GetComponent<MeshFilter>().sharedMesh;
            var colours = mesh.colors32;
            var normals = mesh.normals;
            var tris = mesh.triangles;
            // a leaf card's two triangles share corners: what is one card turns as one
            var card = Enumerable.Range(0, colours.Length).ToArray();
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int low = Mathf.Min(card[tris[i]], Mathf.Min(card[tris[i + 1]], card[tris[i + 2]]));
                    card[tris[i]] = card[tris[i + 1]] = card[tris[i + 2]] = low;
                }
            for (int i = 0; i < colours.Length; i++)
                if (colours[i].b < 64 && FlagStone.Hash(card[i], 11) < share * Mathf.Clamp01(0.7f + normals[card[i]].y)) colours[i].b = 128;
            mesh.colors32 = colours;
            EditorUtility.SetDirty(mesh);
        }

        static bool Free(float x, float z, float margin) => Burn.Off(x, z) > 5f + margin && Flats.All(f => Mathf.Abs(x - f.x) > f.w * 0.5f + margin || Mathf.Abs(z - f.z) > f.d * 0.5f + margin) && new Vector2(x - Pond.x, z - Pond.y).magnitude > 14f + margin;

        static void Hut(Shape s, Vector3 at, Quaternion turn)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            void Box(float x, float y, float z, float sx, float sy, float sz, Color32 c, float lamp = 0f, Quaternion? tilt = null, float smooth = 0.12f) => s.Box(P(x, y, z), new Vector3(sx, sy, sz), c, turn * (tilt ?? Quaternion.identity), smooth, lamp);
            const float w = 7.2f, d = 4.9f, wall = 2.9f, rise = 1.9f;
            Box(0f, 0.15f, 0f, w + 0.3f, 0.7f, d + 0.3f, Greystone);
            Box(0f, wall * 0.5f, 0f, w, wall, d, White);
            foreach (int k in new[] { -1, 1 })
            {
                Facing(s, White, 0.1f, 0f, turn * Vector3.right * k, P(k * w * 0.5f, wall, -d * 0.5f), P(k * w * 0.5f, wall + rise, 0f), P(k * w * 0.5f, wall, d * 0.5f));
                float slope = Mathf.Atan2(rise, d * 0.5f) * Mathf.Rad2Deg, len = Mathf.Sqrt(rise * rise + d * d * 0.25f) + 0.5f;
                Box(0f, wall + rise * 0.5f - 0.02f, k * (d * 0.25f + 0.1f), w + 0.6f, 0.16f, len, Slate, 0f, Quaternion.Euler(k * slope, 0f, 0f), 0.25f);
                Box(k * (w * 0.5f - 0.35f), wall + rise + 0.05f, 0f, 0.7f, 1.1f, 0.9f, Greystone);
                foreach (int e in new[] { -1, 1 }) Box(k * w * 0.5f, wall * 0.5f, e * d * 0.5f, 0.42f, wall, 0.42f, Greystone);
                Box(k * (w * 0.5f + 0.02f), 1.7f, 0f, 0.14f, 1.3f, 1.4f, Oak);
                Box(k * (w * 0.5f + 0.05f), 1.7f, 0f, 0.14f, 1.1f, 1.2f, Glass, 0f, null, 0.8f);
            }
            Box(0f, wall + rise + 0.06f, 0f, w + 0.6f, 0.16f, 0.34f, SlateWarm);
            // the side towards the field: two windows and a door
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                Box(x, 1.75f, -d * 0.5f, 1.4f, 1.3f, 0.14f, Oak);
                Box(x, 1.75f, -d * 0.5f - 0.03f, 1.2f, 1.1f, 0.14f, Glass, 0f, null, 0.8f);
                Box(x, 1.75f, -d * 0.5f - 0.06f, 0.07f, 1.1f, 0.12f, White);
            }
            Box(0f, 1.15f, -d * 0.5f, 1.3f, 2.3f, 0.16f, Oak);
            Box(0f, 1.12f, -d * 0.5f - 0.03f, 1.05f, 2.1f, 0.16f, new Color32(32, 92, 70, 255), 0f, null, 0.3f);
            // the open front, its counter, a striped awning
            Box(0f, 1.75f, d * 0.5f, 4.8f, 1.5f, 0.12f, Dark);
            Box(0f, 1.9f, d * 0.5f - 0.02f, 4.4f, 0.9f, 0.18f, Lit, 1.1f);
            Box(0f, 0.55f, d * 0.5f + 0.55f, 5.2f, 1.1f, 0.9f, Oak);
            Box(0f, 1.13f, d * 0.5f + 0.6f, 5.4f, 0.1f, 1.15f, new Color32(190, 146, 96, 255));
            for (int i = 0; i < 9; i++) Box(-2.4f + i * 0.6f, 2.62f, d * 0.5f + 0.72f, 0.6f, 0.07f, 1.6f, i % 2 == 0 ? new Color32(32, 92, 70, 255) : White, 0f, Quaternion.Euler(16f, 0f, 0f));
            foreach (int k in new[] { -1, 1 }) Box(k * 2.6f, 1.2f, d * 0.5f + 1.38f, 0.14f, 2.4f, 0.14f, Oak);
        }

        static void Dovecote(Shape s, Vector3 at, Quaternion turn)
        {
            Color32 a = Greystone, b = new(138, 132, 120, 255);
            s.Turned(at - Vector3.up * 0.4f, turn, 18, 0.08f, (2.02f, 0f, b), (1.98f, 1.7f, b), (2.1f, 1.72f, Cope), (2.1f, 1.88f, Cope), (1.9f, 1.9f, a), (1.8f, 3f, a), (1.9f, 3.02f, Cope), (1.9f, 3.16f, Cope), (1.7f, 3.18f, a), (1.5f, 4.1f, a), (1.05f, 4.8f, a), (1.1f, 4.82f, Cope), (1.1f, 4.95f, Cope), (0.5f, 5.2f, Cope), (0f, 5.24f, Cope));
            s.Box(at + turn * new Vector3(0f, 0.75f, 1.95f), new Vector3(1.05f, 1.8f, 0.3f), Cope, turn, 0.08f);
            s.Box(at + turn * new Vector3(0f, 0.68f, 2.02f), new Vector3(0.74f, 1.56f, 0.26f), Oak, turn, 0.1f);
            for (int i = 0; i < 9; i++) s.Box(at + turn * Quaternion.Euler(0f, 40f * i + 20f, 0f) * new Vector3(0f, 3.25f, 1.62f), new Vector3(0.24f, 0.3f, 0.2f), Dark, turn * Quaternion.Euler(0f, 40f * i + 20f, 0f), 0.05f);
        }

        static void Wheel(Shape s, Vector3 at, float r, float wide)
        {
            foreach (int k in new[] { -1, 1 })
                s.Turned(at, Quaternion.Euler(0f, 0f, -90f * k), 14, 0.2f, (r, 0f, Dark), (r, wide * 0.5f, Dark), (r * 0.62f, wide * 0.5f + 0.01f, White), (0.05f, wide * 0.5f - 0.03f, Pale), (0f, wide * 0.5f - 0.03f, Pale));
        }

        // two seats, a roof on four posts, bags at the back; along +Z
        static Shape Cart()
        {
            var s = new Shape();
            foreach (int k in new[] { -1, 1 })
            {
                foreach (float z in new[] { -0.82f, 0.88f }) Wheel(s, new Vector3(k * 0.6f, 0.25f, z), 0.25f, 0.2f);
                s.Bar(new Vector3(k * 0.58f, 0.7f, 0.86f), new Vector3(k * 0.56f, 1.92f, 0.5f), 0.035f, 0.035f, Dark, 6);
                s.Bar(new Vector3(k * 0.58f, 0.8f, -0.75f), new Vector3(k * 0.56f, 1.92f, -0.7f), 0.035f, 0.035f, Dark, 6);
                s.Box(new Vector3(k * 0.6f, 0.52f, 0.88f), new Vector3(0.26f, 0.1f, 0.7f), Cream, null, 0.6f);
                s.Box(new Vector3(k * 0.6f, 0.52f, -0.82f), new Vector3(0.26f, 0.1f, 0.7f), Cream, null, 0.6f);
                s.Box(new Vector3(k * 0.42f, 0.62f, 1.27f), new Vector3(0.24f, 0.12f, 0.06f), White, null, 0.8f, 0.6f);
                s.Turned(new Vector3(k * 0.3f, 0.5f, -1.12f), Quaternion.Euler(-8f, 0f, 0f), 10, 0.2f, (0.16f, 0f, k < 0 ? new Color32(36, 74, 120, 255) : new Color32(140, 44, 40, 255)), (0.17f, 0.86f, Dark), (0f, 0.8f, Dark));
                for (int i = 0; i < 3; i++) s.Bar(new Vector3(k * 0.3f + (i - 1) * 0.07f, 1.2f, -1.2f), new Vector3(k * 0.3f + (i - 1) * 0.08f, 1.6f + 0.05f * i, -1.27f), 0.02f, 0.045f, Pale, 5, 0.6f);
            }
            s.Box(new Vector3(0f, 0.36f, 0.1f), new Vector3(1.1f, 0.14f, 2.2f), Dark);
            s.Box(new Vector3(0f, 0.6f, 1.02f), new Vector3(1.12f, 0.46f, 0.5f), Cream, Quaternion.Euler(-10f, 0f, 0f), 0.6f, 0f, 0.12f);
            s.Box(new Vector3(0f, 0.56f, -0.35f), new Vector3(1.12f, 0.36f, 0.7f), Cream, null, 0.6f);
            s.Box(new Vector3(0f, 0.79f, -0.3f), new Vector3(1.06f, 0.14f, 0.62f), new Color32(178, 148, 108, 255), null, 0.35f);
            s.Box(new Vector3(0f, 1.08f, -0.62f), new Vector3(1.06f, 0.5f, 0.12f), new Color32(178, 148, 108, 255), Quaternion.Euler(-10f, 0f, 0f), 0.35f);
            s.Box(new Vector3(0f, 0.5f, -1.08f), new Vector3(1.1f, 0.12f, 0.5f), Dark);
            s.Box(new Vector3(0f, 1.96f, -0.1f), new Vector3(1.34f, 0.09f, 1.9f), Cream, null, 0.5f, 0f, 0.05f);
            s.Bar(new Vector3(-0.28f, 0.8f, 0.72f), new Vector3(-0.28f, 1.12f, 0.42f), 0.03f, 0.03f, Dark, 6);
            s.Turned(new Vector3(-0.28f, 1.12f, 0.42f), Quaternion.Euler(-45f, 0f, 0f), 12, 0.3f, (0.2f, -0.02f, Dark), (0.2f, 0.02f, Dark), (0.15f, 0.02f, Dark), (0.15f, -0.02f, Dark));
            return s;
        }

        // a ride-on with three reels ahead; along +Z
        static Shape Mower()
        {
            var s = new Shape();
            Color32 red = new(188, 60, 36, 255);
            foreach (int k in new[] { -1, 1 })
            {
                Wheel(s, new Vector3(k * 0.78f, 0.42f, 0.35f), 0.42f, 0.34f);
                s.Bar(new Vector3(k * 0.55f, 1f, -0.35f), new Vector3(k * 0.55f, 1.56f, -0.4f), 0.045f, 0.045f, Dark, 6);
            }
            Wheel(s, new Vector3(0f, 0.32f, -1.35f), 0.32f, 0.3f);
            s.Box(new Vector3(0f, 0.66f, -0.95f), new Vector3(1.05f, 0.66f, 1.3f), red, null, 0.5f, 0f, 0.1f);
            s.Box(new Vector3(0f, 1.02f, -1f), new Vector3(0.7f, 0.06f, 0.9f), Dark);
            s.Box(new Vector3(0f, 0.5f, 0.35f), new Vector3(1.2f, 0.16f, 1.2f), Dark);
            s.Box(new Vector3(0f, 0.82f, -0.1f), new Vector3(0.6f, 0.18f, 0.55f), Dark, null, 0.3f);
            s.Box(new Vector3(0f, 1.12f, -0.36f), new Vector3(0.6f, 0.5f, 0.13f), Dark, Quaternion.Euler(-10f, 0f, 0f), 0.3f);
            s.Bar(new Vector3(0f, 0.55f, 0.75f), new Vector3(0f, 1.12f, 0.5f), 0.05f, 0.04f, red, 6);
            s.Turned(new Vector3(0f, 1.12f, 0.5f), Quaternion.Euler(-35f, 0f, 0f), 12, 0.3f, (0.21f, -0.02f, Dark), (0.21f, 0.03f, Dark), (0.15f, 0.03f, Dark), (0.15f, -0.02f, Dark));
            foreach (var (x, z) in new[] { (-0.72f, 1.25f), (0.72f, 1.25f), (0f, 1.6f) })
            {
                s.Bar(new Vector3(x - 0.36f, 0.19f, z), new Vector3(x + 0.36f, 0.19f, z), 0.17f, 0.17f, Steel, 9, 0.6f);
                s.Box(new Vector3(x, 0.36f, z - 0.05f), new Vector3(0.8f, 0.1f, 0.42f), red, Quaternion.Euler(18f, 0f, 0f), 0.5f);
                foreach (int e in new[] { -1, 1 }) s.Box(new Vector3(x + e * 0.38f, 0.22f, z), new Vector3(0.05f, 0.34f, 0.42f), red, null, 0.5f);
                s.Bar(new Vector3(x, 0.4f, z), new Vector3(x * 0.6f, 0.55f, 0.7f), 0.04f, 0.04f, Dark, 6);
            }
            return s;
        }

        // ---------- loose things ----------

        static void Knocked(Transform root)
        {
            (float, float, float)[] Both(params (float x, float z, float yaw)[] at) => at.SelectMany(p => new[] { p, (-p.x, -p.z, p.yaw + 180f) }).ToArray();
            var bench = new Shape();
            foreach (int k in new[] { -1, 1 })
            {
                bench.Box(new Vector3(k * 0.72f, 0.22f, 0f), new Vector3(0.1f, 0.44f, 0.5f), Steel);
                bench.Box(new Vector3(k * 0.72f, 0.66f, -0.24f), new Vector3(0.1f, 0.56f, 0.09f), Steel, Quaternion.Euler(-10f, 0f, 0f));
            }
            for (int i = 0; i < 3; i++) bench.Box(new Vector3(0f, 0.46f, -0.16f + i * 0.17f), new Vector3(1.8f, 0.06f, 0.14f), Oak);
            for (int i = 0; i < 2; i++) bench.Box(new Vector3(0f, 0.66f + i * 0.2f, -0.24f - i * 0.03f), new Vector3(1.8f, 0.15f, 0.06f), Oak, Quaternion.Euler(-10f, 0f, 0f));
            FlagKit.Loose(root, Assets, "bench", bench, Both((37.5f, 34.6f, 355f), (68f, -13f, 105f)));

            var bin = new Shape();
            bin.Turned(Vector3.zero, Quaternion.identity, 12, 0.3f, (0.27f, 0f, new Color32(32, 84, 62, 255)), (0.31f, 0.72f, Dark), (0.33f, 0.74f, Dark), (0.33f, 0.8f, Dark), (0.2f, 0.88f, Dark), (0f, 0.86f, Dark));
            FlagKit.Loose(root, Assets, "bin", bin, Both((35f, 35.6f, 0f)));

            var bucket = new Shape();
            bucket.Turned(Vector3.zero, Quaternion.identity, 12, 0.3f, (0.25f, 0f, Amber), (0.32f, 0.56f, Amber), (0.34f, 0.57f, White), (0.34f, 0.62f, White), (0.3f, 0.62f, Dark), (0.28f, 0.52f, White), (0f, 0.6f, White));
            var balls = new System.Random(3);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f + 0.2f, r = i == 0 ? 0f : 0.2f;
                bucket.Turned(new Vector3(Mathf.Cos(a) * r, 0.55f + (float)balls.NextDouble() * 0.05f, Mathf.Sin(a) * r), Quaternion.identity, 6, 0.4f, (0.085f, 0f, White), (0.06f, 0.07f, White), (0f, 0.1f, White));
            }
            FlagKit.Loose(root, Assets, "bucket", bucket, Both((21.5f, 25.5f, 0f), (23.2f, 24f, 330f)));

            var pin = new Shape();
            pin.Turned(Vector3.zero, Quaternion.identity, 10, 0.3f, (0.17f, 0f, White), (0.17f, 0.05f, White), (0.06f, 0.08f, Dark), (0.045f, 0.1f, White));
            for (int i = 0; i < 5; i++) pin.Bar(new Vector3(0f, 0.08f + i * 0.42f, 0f), new Vector3(0f, 0.5f + i * 0.42f, 0f), 0.045f, 0.04f, i % 2 == 0 ? White : Red, 8);
            foreach (int k in new[] { -1, 1 }) Facing(pin, Amber, 0.15f, 0f, Vector3.forward * k, new(0.03f, 2.16f, 0.01f * k), new(0.62f, 1.96f, 0.01f * k), new(0.03f, 1.72f, 0.01f * k));
            FlagKit.Loose(root, Assets, "flagpin", pin, Both((21f, -17f, 0f), (23.6f, -15.4f, 256f), (19.6f, -19.8f, 296f)));

            // sacks of sand and seed the greenkeepers fill divots from
            var sack = new Shape();
            Color32 jute = new(186, 158, 112, 255);
            sack.Box(new Vector3(0f, 0.13f, 0f), new Vector3(0.92f, 0.26f, 0.52f), jute, null, 0.05f, 0f, 0.1f);
            sack.Box(new Vector3(0.03f, 0.37f, 0.02f), new Vector3(0.88f, 0.24f, 0.5f), new Color32(202, 176, 130, 255), Quaternion.Euler(0f, 9f, 0f), 0.05f, 0f, 0.12f);
            foreach (int k in new[] { -1, 1 }) sack.Box(new Vector3(k * 0.44f, 0.38f, 0.02f), new Vector3(0.14f, 0.12f, 0.36f), jute, Quaternion.Euler(0f, 9f, 0f), 0.05f);
            FlagKit.Loose(root, Assets, "sandbag", sack, Both((13f, 5.2f, 100f), (14.2f, 7.6f, 110f), (13.2f, -5.4f, 260f)));

            // which way over the bridge: an arrow, no words
            var sign = new Shape();
            sign.Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.12f, 0.34f), Greystone, null, 0.08f, 0f, 0.15f);
            sign.Box(new Vector3(0f, 0.7f, 0f), new Vector3(0.14f, 1.4f, 0.14f), Oak);
            sign.Box(new Vector3(0f, 1.15f, 0f), new Vector3(1.15f, 0.42f, 0.15f), new Color32(30, 84, 62, 255), null, 0.2f);
            foreach (int k in new[] { -1, 1 })
                Sign(Symbol.Arrow, new Vector3(0f, 1.15f, k * 0.082f), Vector3.up, Vector3.left, 0.72f, p => Facing(sign, White, 0.2f, 0f, Vector3.forward * k, p.Select(q => new Vector3(q.x, 1.15f + (q.y - 1.15f) * 0.42f / 0.6f, q.z)).ToArray()));
            FlagKit.Loose(root, Assets, "sign", sign, Both((24f, 3.2f, 0f), (12.5f, -3.4f, 0f)));

            var stake = new Shape();
            stake.Box(new Vector3(0f, 0.04f, 0f), new Vector3(0.34f, 0.08f, 0.34f), Dark, null, 0.1f, 0f, 0.3f);
            foreach (var (y0, y1, c) in new[] { (0.06f, 0.62f, Red), (0.62f, 0.78f, White), (0.78f, 1f, Red) }) stake.Box(new Vector3(0f, (y0 + y1) * 0.5f, 0f), new Vector3(0.14f, y1 - y0, 0.14f), c, null, 0.3f);
            FlagKit.Loose(root, Assets, "stake", stake, (14.32f, -31.46f, 0f), (15.6f, -16.45f, 0f), (8.83f, -8.76f, 0f), (0.27f, -15.01f, 0f), (-5.24f, 20.97f, 0f), (-12.93f, 13.68f, 0f), (-20.66f, 22.1f, 0f), (-14.32f, 31.46f, 0f));
        }

        // ---------- outside the dyke ----------

        static void Around(Transform root)
        {
            var random = new System.Random(8);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            // carts still go round, over two plank bridges
            var loop = new GameObject("Cart loop").transform;
            loop.SetParent(root, false);
            var way = Ring(9f, 28).Select(p => new Vector3(p.x, Burn.Off(p.x, p.y) < 6f ? 0.24f : LandAt(p.x, p.y), p.y)).ToArray();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Assets).OfType<Mesh>().First(m => m.name == "GolfCart");
            for (int i = 0; i < 5; i++)
            {
                var cart = Show(loop, "Cart", mesh, true, CoatBaker.Coat());
                GameObjectUtility.SetStaticEditorFlags(cart, 0);
                int at = i * way.Length / 5;
                cart.transform.SetLocalPositionAndRotation(way[at], Quaternion.LookRotation(way[(at + 1) % way.Length] - way[at]));
            }
            loop.gameObject.AddComponent<DriftCableway>().Configure(way, 4.2f);
            var s = new Shape();
            foreach (int e in new[] { -1, 1 })
            {
                var ring = Ring(9f, 720);
                var at = ring.Where(p => Mathf.Sign(p.y) == e).OrderBy(p => Burn.Off(p.x, p.y)).First();
                int i = System.Array.IndexOf(ring, at);
                var d = ring[(i + 1) % 720] - ring[i];
                var turn = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
                var mid = new Vector3(at.x, 0f, at.y);
                for (float z = -5.6f; z <= 5.61f; z += 0.4f) s.Box(mid + turn * new Vector3(0f, 0.14f, z), new Vector3(3f, 0.12f, 0.35f), Color32.Lerp(Oak, new Color32(118, 86, 58, 255), Next(0f, 1f)), turn, 0.1f);
                foreach (int k in new[] { -1, 1 })
                {
                    s.Box(mid + turn * new Vector3(k * 1.3f, 0f, 0f), new Vector3(0.24f, 0.24f, 11.6f), Oak, turn, 0.1f);
                    for (float z = -5.4f; z <= 5.5f; z += 2.7f) s.Box(mid + turn * new Vector3(k * 1.44f, 0.6f, z), new Vector3(0.16f, 1.2f, 0.16f), Oak, turn, 0.1f);
                    s.Box(mid + turn * new Vector3(k * 1.44f, 1.16f, 0f), new Vector3(0.14f, 0.12f, 11.2f), Oak, turn, 0.1f);
                }
            }
            // other holes on either hand, their flags in the wind's direction
            foreach (var (x, z) in new[] { (-128f, 34f), (-150f, -30f), (130f, 34f), (156f, -34f), (-70f, 58f), (74f, 56f) })
            {
                float y = LandAt(x, z);
                s.Bar(new Vector3(x, y, z), new Vector3(x, y + 3.2f, z), 0.07f, 0.06f, White, 6);
                foreach (int k in new[] { -1, 1 }) Facing(s, Red, 0.15f, 0f, Vector3.forward * k, new(x, y + 3.15f, z + 0.01f * k), new(x + 1.1f, y + 2.85f, z + 0.01f * k), new(x, y + 2.5f, z + 0.01f * k));
            }
            // a jetty of old groynes down the beach
            foreach (float x in new[] { -140f, -78f, 46f, 104f })
                for (float t = -6f; t < 30f; t += 1.5f)
                {
                    float z = Coast(x) + t, y = SandAt(x, z);
                    s.Box(new Vector3(x, y + 0.3f, z), new Vector3(0.24f, 1.7f, 0.24f), new Color32(96, 84, 70, 255), Quaternion.Euler(Next(-4f, 4f), 0f, Next(-4f, 4f)), 0.1f);
                    s.Box(new Vector3(x + 0.18f, y + 0.35f, z + 0.75f), new Vector3(0.1f, 0.7f, 1.5f), new Color32(112, 98, 80, 255), null, 0.1f);
                }
            Show(root, "Round the links", Keep(s.Loose("RoundTheLinks"), Assets), true, CoatBaker.Coat());

            // marram on the dunes
            var straw = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < 9000 && straw.Count < 620; i++)
            {
                float t = Next(0f, Mathf.PI * 2f), beyond = Next(1.6f, 40f), x = Mathf.Cos(t) * (Edge(t) + beyond), z = Mathf.Sin(t) * (Edge(t) + beyond);
                float chance = z > 0f ? 0.8f : 0.3f;
                if (Next(0f, 1f) > chance || !Free(x, z, 0f) || Mathf.Abs(beyond - 9f) < 2.2f || z > Coast(x) - 14f) continue;
                straw.Add((Plants + "Park_StrawTuft_Tree.prefab", new Vector3(x, LandAt(x, z) - 0.06f, z), Next(0f, 360f), Next(0.9f, 1.7f)));
            }
            Merged(root, "Marram", Assets, false, straw);

            // the crowd, each lot behind its own base
            Material seat = PitchStands.Seats("SeatLinks", new Color(0.16f, 0.36f, 0.27f), new Color(0.86f, 0.86f, 0.82f));
            Color r = new(0.8f, 0.13f, 0.11f), b = new(0.11f, 0.3f, 0.74f), wool = new(0.9f, 0.88f, 0.82f), dark = new(0.2f, 0.24f, 0.24f), gold = new(0.9f, 0.7f, 0.24f);
            Material red = PitchStands.Fans("LinksFansRed", 0.22f, r, r, wool, dark, gold), blue = PitchStands.Fans("LinksFansBlue", 0.22f, b, b, wool, dark, new Color(0.4f, 0.66f, 0.88f));
            foreach (int k in new[] { -1, 1 })
            {
                var line = PitchStands.Along(t => new Vector2(k * 85.5f, k * Mathf.Lerp(24f, -8f, t)), 32f, 0.1f);
                PitchStands.Show(root, k < 0 ? "Stand red" : "Stand blue", Assets, k < 0 ? red : blue, 23 + k, (line, PitchStands.Tier(9, 0.45f, 0.85f, 1.6f, 0.82f, seat), true));
            }

            Color32[] hulls = { new(38, 96, 158, 255), new(196, 58, 44, 255), new(238, 238, 232, 255) };
            var boats = hulls.Select((h, i) => Keep(ParkThings.Boat(h, i == 2 ? hulls[0] : White).Loose("Boat" + i), Assets)).ToArray();
            int n = 0;
            foreach (var (x, z, yaw, size) in new[] { (-120f, 190f, 80f, 2f), (-30f, 230f, -70f, 2.4f), (90f, 176f, 100f, 1.8f), (210f, 260f, 40f, 2.6f) })
            {
                var boat = Show(root, "Boat", boats[n++ % 3], false, CoatBaker.Coat());
                boat.transform.SetLocalPositionAndRotation(new Vector3(x, SeaLevel, z), Quaternion.Euler(0f, yaw, 0f));
                boat.transform.localScale = Vector3.one * size;
            }
            ParkThings.Gulls(root, Assets, new Vector3(10f, 17f, 74f), 5, 24f);
        }

        // ---------- the town ----------

        static readonly Vector3 Castle = new(196f, 0f, 62f);

        /// <summary>A house along x, its street side towards +Z of <paramref name="turn"/>: stone or harled walls, crow-stepped gables, slates, chimneys at both ends.</summary>
        static void House(Shape s, Vector3 at, float yaw, float w, float d, int floors, Color32 skin, Color32 slate, System.Random random, bool plain = false)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            void Box(float x, float y, float z, float sx, float sy, float sz, Color32 c, float lamp = 0f, Quaternion? tilt = null, float smooth = 0.1f) => s.Box(P(x, y, z), new Vector3(sx, sy, sz), c, turn * (tilt ?? Quaternion.identity), smooth, lamp);
            const float storey = 3.1f;
            float wall = floors * storey + 0.4f, rise = d * 0.62f, hw = w * 0.5f, hd = d * 0.5f, slope = Mathf.Atan2(rise, hd) * Mathf.Rad2Deg, len = Mathf.Sqrt(rise * rise + hd * hd) + 0.35f;
            Color32 trim = Color32.Lerp(skin, White, 0.45f), edge = Color32.Lerp(skin, Dark, 0.18f);
            Box(0f, wall * 0.5f - 0.8f, 0f, w, wall + 1.6f, d, skin);
            foreach (int k in new[] { -1, 1 })
            {
                Facing(s, skin, 0.1f, 0f, turn * Vector3.right * k, P(k * hw, wall, -hd), P(k * hw, wall + rise, 0f), P(k * hw, wall, hd));
                Box(0f, wall + rise * 0.5f, k * hd * 0.52f, w - 0.3f, 0.22f, len, slate, 0f, Quaternion.Euler(k * slope, 0f, 0f), 0.28f);
                Box(k * (hw - 0.45f), wall + rise + 0.3f, 0f, 0.9f, 1.7f, 1.5f, edge);
                if (plain) continue;
                for (int i = 0; i < 5; i++)
                    foreach (int e in new[] { -1, 1 }) Box(k * (hw - 0.14f), wall + rise * (i + 0.5f) / 5f - 0.2f, e * hd * (1f - (i + 0.35f) / 5f), 0.36f, rise / 5f + 0.55f, hd / 5f + 0.05f, edge);
                foreach (float z in new[] { -0.4f, 0.4f }) s.Bar(P(k * (hw - 0.45f), wall + rise + 1.1f, z), P(k * (hw - 0.45f), wall + rise + 1.7f, z), 0.17f, 0.13f, Rose, 6);
            }
            int bays = Mathf.Max(2, Mathf.RoundToInt(w / 2.6f)), door = random.Next(bays);
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < bays; i++)
                {
                    float x = (i + 0.5f) / bays * w - hw, y = f * storey + 1.75f;
                    if (f == 0 && i == door)
                    {
                        Box(x, 1.15f, hd, 1.4f, 2.5f, 0.16f, trim);
                        Box(x, 1.1f, hd + 0.03f, 1.06f, 2.2f, 0.16f, random.Next(2) == 0 ? new Color32(34, 74, 60, 255) : new Color32(120, 40, 36, 255), 0f, null, 0.3f);
                        continue;
                    }
                    Box(x, y, hd, 1.3f, 1.75f, 0.14f, trim);
                    Box(x, y, hd + 0.03f, 1f, 1.45f, 0.14f, Glass, 0f, null, 0.75f);
                    if (!plain) { Box(x, y, hd + 0.06f, 1f, 0.08f, 0.12f, White); Box(x, y, hd + 0.06f, 0.07f, 1.45f, 0.12f, White); }
                }
            if (!plain && random.Next(3) > 0)
                foreach (float x in w > 8f ? new[] { -w * 0.22f, w * 0.22f } : new[] { 0f })
                {
                    float y = wall + rise * 0.36f, z = hd * 0.62f;
                    Box(x, y, z, 1.5f, 1.5f, 1.4f, trim);
                    Box(x, y, z + 0.7f, 1f, 1.05f, 0.1f, Glass, 0f, null, 0.75f);
                    foreach (int k in new[] { -1, 1 }) Box(x + k * 0.45f, y + 1.02f, z, 1.15f, 0.12f, 1.75f, slate, 0f, Quaternion.Euler(0f, 0f, -k * 38f), 0.28f);
                }
        }

        static void Crenels(Shape s, Vector3 middle, float half, float y, Color32 c, float yaw = 0f)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            for (int side = 0; side < 4; side++)
                for (int i = 0; i < 4; i++) s.Box(middle + turn * Quaternion.Euler(0f, side * 90f, 0f) * new Vector3(Mathf.Lerp(-half, half, i / 3f), y, half), new Vector3(half * 0.34f, half * 0.4f, 0.5f), c, turn * Quaternion.Euler(0f, side * 90f, 0f), 0.08f);
        }

        static void Town(Transform root)
        {
            var random = new System.Random(19);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Color32[] skins = { Sandstone, Greystone, Harl, Sandstone, White, Greystone, Rose, Harl };
            Color32[] slates = { Slate, Slate, SlateWarm, new(66, 74, 86, 255) };
            var near = new Shape();
            var far = new[] { new Shape(), new Shape() };
            // the street that looks on to the links, on both sides of the clubhouse and past the pond
            foreach (var (from, to, z) in new[] { (-150f, -64f, -70f), (8f, 21f, -76f), (54f, 150f, -76f) })
                for (float x = from; x < to;)
                {
                    float w = Next(7.5f, 12f);
                    float set = z - Next(0f, 1.6f);
                    House(near, new Vector3(x + w * 0.5f, LandAt(x + w * 0.5f, set) + 0.1f, set), 0f, w, Next(8f, 9.5f), random.Next(2, 4), skins[random.Next(skins.Length)], slates[random.Next(slates.Length)], random);
                    x += w + (random.Next(4) == 0 ? 3.5f : 0.02f);
                }
            foreach (var (z, step) in new[] { (-98f, 0), (-119f, 1), (-141f, 1), (-166f, 1) })
                for (float x = -160f + Next(0f, 9f); x < 178f;)
                {
                    float w = Next(8f, 14f), at = z + Next(-3f, 3f);
                    var p = new Vector2(x + w * 0.5f, at);
                    if (new Vector2(p.x - 20f, p.y + 122f).magnitude > 20f && new Vector2(p.x - 104f, p.y + 118f).magnitude > 32f && random.Next(9) > 0)
                        House(far[x < 0f ? 0 : 1], new Vector3(p.x, LandAt(p.x, p.y) + 0.1f, p.y), Next(-5f, 5f), w, Next(8f, 10f), random.Next(2, 4), skins[random.Next(skins.Length)], slates[random.Next(slates.Length)], random, true);
                    x += w + Next(0.2f, 5f);
                }

            // the kirk and its spire
            {
                float x = 20f, z = -122f, y = LandAt(x, z);
                var s = far[1];
                House(s, new Vector3(x + 13f, y, z), 0f, 26f, 12f, 3, Greystone, Slate, random, true);
                s.Box(new Vector3(x - 3.5f, y + 11f, z), new Vector3(7.4f, 24f, 7.4f), Greystone, null, 0.08f);
                foreach (int k in new[] { -1, 1 }) foreach (float h in new[] { 9f, 17f }) s.Box(new Vector3(x - 3.5f + k * 1.4f, y + h, z + 3.72f), new Vector3(1.1f, 4f, 0.12f), Dark, null, 0.4f);
                s.Turned(new Vector3(x - 3.5f, y + 20.6f, z + 3.7f), Quaternion.Euler(90f, 0f, 0f), 16, 0.3f, (1.4f, 0f, White), (1.4f, 0.12f, White), (0f, 0.14f, White));
                s.Box(new Vector3(x - 3.5f, y + 23.2f, z), new Vector3(8.2f, 0.7f, 8.2f), Cope, null, 0.08f);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) s.Turned(new Vector3(x - 3.5f + a * 3.5f, y + 23.4f, z + b * 3.5f), Quaternion.identity, 4, 0.08f, (0.8f, 0f, Greystone), (0.7f, 2f, Greystone), (0f, 4.4f, Greystone));
                s.Turned(new Vector3(x - 3.5f, y + 23.4f, z), Quaternion.Euler(0f, 22.5f, 0f), 8, 0.2f, (3.5f, 0f, Lead), (0.12f, 19f, Lead), (0f, 19.1f, Lead));
            }
            // a square old tower, and what is left of the cathedral beside it: one gable between two turrets
            {
                float x = 92f, z = -116f, y = LandAt(x, z);
                var s = far[1];
                s.Box(new Vector3(x, y + 16f, z), new Vector3(7f, 34f, 7f), Sandstone, null, 0.08f);
                foreach (float h in new[] { 12f, 22f, 29f }) s.Box(new Vector3(x, y + h, z + 3.52f), new Vector3(1.2f, 3f, 0.14f), Dark, null, 0.2f);
                s.Box(new Vector3(x, y + 33.2f, z), new Vector3(7.8f, 0.6f, 7.8f), Cope, null, 0.08f);
                Crenels(s, new Vector3(x, 0f, z), 3.6f, y + 34.1f, Sandstone);
                foreach (int k in new[] { -1, 1 })
                {
                    s.Box(new Vector3(x + 26f + k * 7.6f, y + 12f, z), new Vector3(3.6f, 26f, 3.6f), Sandstone, null, 0.08f);
                    s.Turned(new Vector3(x + 26f + k * 7.6f, y + 25f, z), Quaternion.Euler(0f, 22.5f, 0f), 8, 0.08f, (2f, 0f, Greystone), (2f, 0.8f, Sandstone), (0f, 6.5f, Sandstone));
                    s.Box(new Vector3(x + 26f + k * 4.4f, y + 9f, z), new Vector3(3f, 20f, 1.6f), Sandstone, null, 0.08f);
                    s.Box(new Vector3(x + 26f + k * 1.6f, y + 18.6f, z), new Vector3(3.8f, 1.6f, 1.5f), Sandstone, Quaternion.Euler(0f, 0f, -k * 44f), 0.08f);
                }
                s.Box(new Vector3(x + 26f, y + 2.4f, z), new Vector3(8f, 6.4f, 1.5f), Sandstone, null, 0.08f);
                for (int i = 0; i < 5; i++) s.Box(new Vector3(x + 38f + i * 6f, y + 3f - i * 0.5f, z + 2f), new Vector3(1.6f, 9f - i * 1.3f, 1.6f), Greystone, Quaternion.Euler(0f, 12f * i, 0f), 0.08f, 0f, 0.1f);
            }
            Clubhouse(root, near);
            Show(root, "Town front", Keep(near.Loose("TownFront"), Assets), true, CoatBaker.Coat(true));
            for (int i = 0; i < 2; i++) Show(root, "Town " + (i + 1), Keep(far[i].Loose("Town" + i), Assets), false, CoatBaker.Coat(true));

            // the castle on its rock, half gone
            var c = new Shape();
            {
                float y = 7.6f;
                Vector3 At(float x, float h, float z) => new(Castle.x + x, y + h, Castle.z + z);
                c.Turned(At(-13f, -1f, -9f), Quaternion.identity, 14, 0.08f, (4.4f, 0f, Greystone), (4f, 11f, Greystone), (4.4f, 11.4f, Cope), (4.4f, 13f, Greystone), (3.6f, 13f, Dark), (0f, 12f, Dark));
                c.Turned(At(14f, -1f, 6f), Quaternion.identity, 12, 0.08f, (3.8f, 0f, Greystone), (3.4f, 7f, Greystone), (2.6f, 7.4f, Dark), (0f, 6f, Dark));
                c.Box(At(0f, 3.5f, -10f), new Vector3(22f, 9f, 1.8f), Greystone, null, 0.08f);
                c.Box(At(-14f, 3f, 2f), new Vector3(1.8f, 8f, 17f), Greystone, null, 0.08f);
                c.Box(At(-4f, 2f, 10f), new Vector3(16f, 6f, 1.8f), Greystone, Quaternion.Euler(0f, 4f, 0f), 0.08f);
                c.Box(At(5f, 6f, -4f), new Vector3(10f, 14f, 9f), Greystone, null, 0.08f);
                c.Box(At(8.2f, 13.6f, -4f), new Vector3(3.4f, 4f, 8f), Greystone, null, 0.08f, 0f, 0.2f);
                foreach (var (x, h) in new[] { (2.5f, 5f), (6.5f, 5f), (3f, 9.5f), (7f, 9.5f) }) foreach (int k in new[] { -1, 1 }) c.Box(At(x, h, -4f + k * 4.5f), new Vector3(1f, 2f, 0.16f), Dark, null, 0.1f);
                foreach (float z in new[] { -6.5f, -1.5f }) c.Box(At(-0.02f, 7f, z), new Vector3(0.16f, 2.2f, 1.1f), Dark, null, 0.1f);
                for (int i = 0; i < 9; i++) c.Box(At(-10.5f + i * 2.4f, 8.5f, -10f), new Vector3(1.2f, 1.3f, 1.8f), Greystone, null, 0.08f);
            }
            Show(root, "Castle", Keep(c.Loose("Castle"), Assets), false, CoatBaker.Coat(true));

            // trees between the roofs and down the lanes
            var trees = new List<(string, Vector3, float, float)>();
            foreach (var (x, z) in new[] { (-58f, -62f), (4f, -60f), (2f, -84f), (20f, -58f), (52f, -58f), (24f, -90f), (50f, -92f), (-66f, -84f), (-110f, -58f), (96f, -62f), (124f, -58f), (-2f, -106f), (72f, -108f), (-40f, -108f), (140f, -104f), (-120f, -108f), (62f, -88f) })
                trees.Add((Tea + (trees.Count % 3 == 0 ? "KitChestnut" : trees.Count % 3 == 1 ? "KitAlderA" : "KitAlderB") + ".prefab", new Vector3(x, LandAt(x, z) - 0.1f, z), Next(0f, 360f), Next(0.75f, 1.1f)));
            Merged(root, "Town trees", Assets, false, trees, 1);
            Woods(root, "Far woods", Lands, LandAt, (x, z, up) => z > -190f || LandAt(x, z) < 6f ? 0f : Mathf.Clamp01(3.2f * Mathf.PerlinNoise(x / 60f + 3f, z / 60f + 9f) - 1.45f), 200f, 640f, 900, new Vector2(7f, 11f),
                new Color32(70, 112, 58, 255), new Color32(96, 128, 62, 255), new Color32(56, 96, 60, 255));
        }

        // three floors of sandstone with a porch and bays, a terrace before it, flags on its roof
        static void Clubhouse(Transform root, Shape s)
        {
            const float x0 = -27f, z0 = -75f, w = 36f, d = 13f, wall = 10.6f;
            float y = 1.3f;
            void Box(float x, float h, float z, float sx, float sy, float sz, Color32 c, float lamp = 0f, float smooth = 0.1f, Quaternion? turn = null) => s.Box(new Vector3(x0 + x, y + h, z0 + z), new Vector3(sx, sy, sz), c, turn, smooth, lamp);
            Color32 trim = new(226, 212, 182, 255);
            // terrace, steps, balustrade
            Box(0f, -0.7f, 5.6f, w + 14f, 1.5f, 13f, Greystone);
            for (int i = 0; i < 4; i++) Box(0f, -0.15f - i * 0.32f, 12.5f + i * 0.5f, 8f, 0.32f, 0.9f, Cope);
            foreach (int k in new[] { -1, 1 })
            {
                Box(k * 14.6f, 0.95f, 11.9f, 20.6f, 0.16f, 0.4f, trim);
                for (int i = 0; i < 26; i++) Box(k * (4.7f + i * 0.8f), 0.48f, 11.9f, 0.22f, 0.9f, 0.22f, trim);
                foreach (float x in new[] { 4.3f, 14.6f, 24.8f }) Box(k * x, 0.6f, 11.9f, 0.6f, 1.3f, 0.6f, trim);
            }
            Box(0f, wall * 0.5f, 0f, w, wall, d, Sandstone);
            foreach (float h in new[] { 0.4f, 3.9f, 7.3f }) Box(0f, h, 0f, w + 0.3f, 0.28f, d + 0.3f, trim);
            Box(0f, wall, 0f, w + 0.9f, 0.5f, d + 0.9f, trim);
            // a low hipped roof behind a parapet
            s.Turned(new Vector3(x0, y + wall + 0.3f, z0), Quaternion.Euler(0f, 45f, 0f), 4, 0.25f, (8.6f, 0f, Slate), (3.2f, 3.8f, Slate), (0f, 3.9f, Slate));
            foreach (int k in new[] { -1, 1 })
            {
                s.Turned(new Vector3(x0 + k * 11.5f, y + wall + 0.3f, z0), Quaternion.Euler(0f, 45f, 0f), 4, 0.25f, (8.6f, 0f, Slate), (3.2f, 3.8f, Slate), (0f, 3.9f, Slate));
                Box(k * 16.4f, wall + 2.4f, 0f, 1.4f, 4.6f, 2.2f, Sandstone);
                Box(k * 16.4f, wall + 4.8f, 0f, 1.7f, 0.3f, 2.5f, trim);
                foreach (float z in new[] { -0.6f, 0f, 0.6f }) s.Bar(new Vector3(x0 + k * 16.4f, y + wall + 4.9f, z0 + z), new Vector3(x0 + k * 16.4f, y + wall + 5.7f, z0 + z), 0.2f, 0.16f, Rose, 6);
                // a round bay at each end
                s.Turned(new Vector3(x0 + k * 13.4f, y, z0 + d * 0.5f), Quaternion.Euler(0f, 22.5f, 0f), 8, 0.1f, (3.3f, 0f, Sandstone), (3.3f, 7.2f, trim), (3.6f, 7.25f, trim), (3.6f, 7.6f, Slate), (0f, 9.4f, Slate));
                for (int f = 0; f < 2; f++)
                    for (int i = -1; i <= 1; i++)
                    {
                        var turn = Quaternion.Euler(0f, i * 45f, 0f);
                        var p = turn * new Vector3(0f, 0f, 3.06f);
                        Box(k * 13.4f + p.x, 2.1f + f * 3.4f, d * 0.5f + p.z, 1.7f, 2.3f, 0.14f, trim, 0f, 0.1f, turn);
                        Box(k * 13.4f + p.x * 1.012f, 2.1f + f * 3.4f, d * 0.5f + p.z * 1.012f, 1.4f, 2f, 0.14f, Glass, 0f, 0.75f, turn);
                    }
            }
            for (int f = 0; f < 3; f++)
                for (int i = 0; i < 11; i++)
                {
                    float x = -15f + i * 3f;
                    if (f == 0 && i == 5 || f < 2 && Mathf.Abs(x) > 9.5f) continue;
                    Box(x, 2.1f + f * 3.35f, d * 0.5f, 1.7f, 2.2f, 0.16f, trim);
                    Box(x, 2.1f + f * 3.35f, d * 0.5f + 0.04f, 1.36f, 1.9f, 0.16f, Glass, 0f, 0.75f);
                    Box(x, 2.3f + f * 3.35f, d * 0.5f + 0.08f, 1.36f, 0.09f, 0.14f, White);
                }
            // the porch, a clock over it
            Box(0f, 1.4f, d * 0.5f + 0.1f, 2.2f, 2.8f, 0.2f, new Color32(34, 74, 60, 255), 0f, 0.3f);
            foreach (float x in new[] { -2.6f, -1.5f, 1.5f, 2.6f }) s.Bar(new Vector3(x0 + x, y, z0 + d * 0.5f + 2.6f), new Vector3(x0 + x, y + 3.3f, z0 + d * 0.5f + 2.6f), 0.24f, 0.2f, trim, 10);
            Box(0f, 3.6f, d * 0.5f + 1.5f, 6.4f, 0.6f, 3.2f, trim);
            Box(0f, wall + 1.4f, d * 0.5f - 0.4f, 5f, 2.6f, 1.2f, Sandstone);
            Facing(s, Sandstone, 0.1f, 0f, Vector3.forward, new(x0 - 2.8f, y + wall + 2.7f, z0 + d * 0.5f + 0.2f), new(x0, y + wall + 4.2f, z0 + d * 0.5f + 0.2f), new(x0 + 2.8f, y + wall + 2.7f, z0 + d * 0.5f + 0.2f));
            Facing(s, Sandstone, 0.1f, 0f, Vector3.back, new(x0 - 2.8f, y + wall + 2.7f, z0 + d * 0.5f + 0.2f), new(x0, y + wall + 4.2f, z0 + d * 0.5f + 0.2f), new(x0 + 2.8f, y + wall + 2.7f, z0 + d * 0.5f + 0.2f));
            s.Turned(new Vector3(x0, y + wall + 1.6f, z0 + d * 0.5f + 0.18f), Quaternion.Euler(90f, 0f, 0f), 20, 0.3f, (1.05f, 0f, trim), (1.05f, 0.14f, trim), (0.9f, 0.16f, White), (0f, 0.17f, White));
            foreach (var (a, l, thick) in new[] { (60f, 0.5f, 0.1f), (-50f, 0.72f, 0.07f) }) s.Box(new Vector3(x0, y + wall + 1.6f, z0 + d * 0.5f + 0.37f) + Quaternion.Euler(0f, 0f, -a) * Vector3.up * l * 0.45f, new Vector3(thick, l, 0.04f), Dark, Quaternion.Euler(0f, 0f, -a), 0.2f);
            // flagpoles on the terrace in both teams' colours
            foreach (var (x, c) in new[] { (-21f, FlagKit.TeamRed), (-17f, White), (17f, White), (21f, FlagKit.TeamBlue) }) FlagKit.Banner(root, Assets, new Vector3(x0 + x, y, z0 + 10.6f), 0f, c, c.Equals(White) ? new Color32(34, 74, 60, 255) : White, 8f);
        }
    }
}
