using System.Collections.Generic;
using System.Linq;
using CarParty.EditorTools;
using CarParty.Fx;
using CarParty.ParkGen.EditorTools;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.PitchGen.EditorTools
{
    /// <summary>
    /// FOOTBALL's Map_Pitch_Fjord: a rink on a frozen cove in Lofoten, late on a clear winter afternoon. Red fishermen's cabins on the shore (+Z), racks of
    /// drying cod, open water with boats on the other side, sheer white peaks all round.
    /// </summary>
    public static class PitchFjord
    {
        public const string Scene = "Map_Pitch_Fjord";
        const string Folder = "Assets/_Game/PitchGen/Fjord", Assets = Folder + "/Fjord_Meshes.asset";
        const float SeaLevel = -0.75f;
        static readonly Color32 White = new(240, 242, 242, 255), SnowTop = new(244, 247, 252, 255), Falu = new(158, 40, 32, 255), Ochre = new(214, 158, 62, 255), Tar = new(74, 56, 46, 255), Log = new(134, 104, 78, 255), Lit = new(255, 206, 132, 255), Fish = new(172, 142, 100, 255), Stone = new(112, 114, 120, 255), Copper = new(52, 118, 104, 255);

        [MenuItem("Car Party/Maps/Football/Build Map_Pitch_Fjord")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => PitchPlace.Scene(Scene, Folder, root =>
        {
            PitchKit.Build(root, new PitchKit.Look
            {
                assets = Assets, ground = "Ice", edge = "Wood",
                floor = PitchKit.Painted("M_Fjord_Pitch", Color.white, Or(Folder + "/T_Fjord_Pitch.png", p => PitchKit.Rink(p, Hex("DCE8EE"), Hex("8DBDD4"), Hex("4E86A8"))), 0f, 0f, 0f),
                rampRed = PitchKit.Painted("M_Fjord_RampRed", Color.white, Or(Folder + "/T_Fjord_Red.png", p => PitchKit.RinkBoards(p, Hex("C2322C"), Hex("F0F0EA"), Hex("EDB72E"))), 0f, 0f, 0f),
                rampBlue = PitchKit.Painted("M_Fjord_RampBlue", Color.white, Or(Folder + "/T_Fjord_Blue.png", p => PitchKit.RinkBoards(p, Hex("1F4FA8"), Hex("F0F0EA"), Hex("EDB72E"))), 0f, 0f, 0f),
                lines = PitchKit.Painted("M_Fjord_Lines", Hex("1C3357"), null, 0f, 0f, 0f),
                glass = PitchKit.ClearPane(), net = PitchKit.Net(), coping = new Color32(238, 240, 240, 255), outside = new Color32(122, 84, 56, 255), steel = new Color32(92, 104, 116, 255),
            });
            var land = Copy(Folder + "/M_Fjord_Land.mat", "Assets/_Game/ParkGen/Uludag/M_Park_Uludag_Land.mat", new[] { ("_RockColor", "6E7888"), ("_RockDark", "3A4252") }, ("_SnowLine", -40f), ("_Strata", 0.1f), ("_SlopeRock", 1f));
            // bare rock wherever the snow cannot lie
            land.SetTexture("_Control", Or(Folder + "/T_Fjord_Rock.png", p => PitchKit.Picture(p, 8, 8, true, (u, v) => new Color(0f, 0f, 1f))));
            Land(root, "Land", Assets, land, LandAt, 23f, 980f, 300, 74, SeaLevel - 1.6f, 1.3f);
            var water = Copy(Folder + "/M_Fjord_Water.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Water.mat", new[] { ("_ShallowColor", "4FA0B4"), ("_DeepColor", "1D6FA2"), ("_SkyZenith", "5C96D4") }, ("_FoamStrength", 0.5f), ("_Reflection", 0.3f));
            ParkThings.Sea(root, Assets, water, SeaLevel, Rect.MinMaxRect(-1000f, -1000f, 1000f, -66f));
            Village(root);
            Water(root);
            Stand(root);
            // the sun low over the open water, warm on the cabins and the peaks behind them, blue in the snow's shade
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.GoldenHour).Configure(new Vector3(20f, 214f, 0f), new Color(1f, 0.87f, 0.7f), 1.12f,
                new Color(0.7f, 0.76f, 0.82f), 0.00035f, new Color(0.2f, 0.46f, 0.8f), new Color(0.44f, 0.6f, 0.78f), new Color(0.6f, 0.64f, 0.66f), new Color(0.5f, 0.57f, 0.62f), 1f);
        });

        // where the peaks stand (x, z), how wide and how high
        static readonly Vector4[] Peaks =
        {
            new(-650f, -400f, 210f, 230f), new(-105f, -580f, 190f, 250f), new(95f, -500f, 230f, 390f), new(330f, -470f, 230f, 310f), new(430f, 40f, 240f, 350f), new(540f, -190f, 210f, 270f), new(-440f, 60f, 250f, 370f), new(-600f, -120f, 220f, 290f),
            new(-190f, 370f, 230f, 310f), new(70f, 420f, 250f, 420f), new(290f, 310f, 200f, 270f), new(-400f, 330f, 220f, 280f), new(-20f, 270f, 110f, 90f),
        };

        static float LandAt(float x, float z)
        {
            // the cove is ice; the shore rises behind the cabins, open water lies past the ice's edge
            float y = -0.05f, bay = Mathf.Sin(x / 37f) * 5f + Mathf.Sin(x / 13f + 1f) * 1.6f;
            float land = z - (58f + bay + 0.0011f * x * x * (Mathf.Abs(x) > 60f ? 0.4f : 0.1f));
            if (land > 0f) y += Mathf.SmoothStep(0f, 1f, land / 11f) * 2.3f + Mathf.Max(0f, land - 16f) * 0.09f;
            float sides = Mathf.Abs(x) - 118f;
            if (sides > 0f && z > -86f) y = Mathf.Max(y, sides * 0.1f);
            float open = -78f + bay * 0.7f - z;
            if (open > 0f) y = Mathf.Lerp(-0.05f, -4f, Mathf.Clamp01(open / 9f));
            float drift = Mathf.PerlinNoise(x / 9f + 30f, z / 9f + 30f) * 0.6f * Mathf.Clamp01((Mathf.Max(Mathf.Abs(x) - 54f, Mathf.Abs(z) - 34f)) / 14f);
            if (open < 0f) y += drift;
            float crag = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x / 85f + 11f, z / 85f + 17f) - 1f), rough = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x / 31f + 5f, z / 31f + 2f) - 1f);
            foreach (var p in Peaks)
            {
                float r = new Vector2(x - p.x, z - p.y).magnitude / p.z;
                if (r >= 1f) continue;
                float up = Mathf.Pow(1f - r, 1.45f) * (0.7f + 0.42f * crag + 0.14f * rough) * p.w;
                // peaks stand in the sea across the water: their feet come out of it
                y = Mathf.Max(y, (open > 0f ? -4f : y) + up);
            }
            return y;
        }

        // ---------- the fishing village ----------

        // a cabin of upright boards under a steep white roof; its door and most of its windows toward -Z, lit
        static void Cabin(Shape s, Vector3 at, float yaw, float w, float d, float wall, Color32 paint, float stilts, System.Random random)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            void Box(float x, float y, float z, float sx, float sy, float sz, Color32 c, float lamp = 0f, Quaternion? tilt = null) => s.Box(P(x, y, z), new Vector3(sx, sy, sz), c, turn * (tilt ?? Quaternion.identity), lamp > 0f ? 0.6f : 0.15f, lamp);
            float hw = w * 0.5f, hd = d * 0.5f, rise = hw * 1.02f;
            if (stilts > 0f)
            {
                foreach (float x in new[] { -hw + 0.3f, 0f, hw - 0.3f }) foreach (float z in new[] { -hd + 0.3f - 1.6f, 0f, hd - 0.3f }) Box(x, -stilts * 0.5f - 0.1f, z, 0.26f, stilts + 0.4f, 0.26f, Tar);
                Box(0f, -0.1f, -0.9f, w + 0.5f, 0.2f, d + 1.9f, Log);
                foreach (float y in new[] { 0.5f, 0.95f }) Box(0f, y, -hd - 1.75f, w + 0.4f, 0.09f, 0.08f, Log);
                foreach (float x in new[] { -hw, -hw * 0.33f, hw * 0.33f, hw }) Box(x, 0.5f, -hd - 1.75f, 0.1f, 1f, 0.1f, Log);
            }
            else Box(0f, -0.7f, 0f, w + 0.3f, 1.7f, d + 0.3f, Stone);
            Box(0f, wall * 0.5f, 0f, w, wall, d, paint);
            // the gables, and battens down every wall
            foreach (int k in new[] { -1, 1 })
            {
                Vector3 a = P(-hw, wall, k * hd), b = P(0f, wall + rise, k * hd), c = P(hw, wall, k * hd);
                Facing(s, paint, 0.15f, 0f, turn * Vector3.forward * k, a, b, c);
                for (float x = -hw + 0.45f; x < hw - 0.2f; x += 0.62f)
                {
                    float top = wall + (hw - Mathf.Abs(x)) * 1.02f - 0.1f;
                    Box(x, top * 0.5f, k * hd, 0.07f, top, 0.07f, paint);
                }
                foreach (int e in new[] { -1, 1 }) Box(e * hw, wall * 0.5f, k * hd, 0.24f, wall, 0.24f, White);
                // roof: boards, then snow with a round lip
                var slope = Quaternion.Euler(0f, 0f, k * -45.6f);
                float len = hw * 1.43f + 0.6f;
                Box(k * (hw * 0.5f + 0.12f), wall + rise * 0.5f - 0.05f, 0f, len, 0.14f, d + 0.9f, Tar, 0f, slope);
                Box(k * (hw * 0.5f + 0.2f), wall + rise * 0.5f + 0.2f, 0f, len, 0.32f, d + 0.8f, SnowTop, 0f, slope);
                foreach (int e in new[] { -1, 1 }) Box(k * (hw * 0.5f + 0.14f), wall + rise * 0.5f - 0.1f, e * (hd + 0.42f), len, 0.26f, 0.09f, White, 0f, slope);
            }
            Box(0f, wall + rise + 0.3f, 0f, 0.7f, 0.34f, d + 0.7f, SnowTop);
            void Window(float x, float y, float z, bool side)
            {
                float lamp = random.Next(5) == 0 ? 0f : 1.5f;
                var c = lamp > 0f ? Lit : Glass;
                if (side) { Box(x, y, z, 0.12f, 1.24f, 1.24f, White); Box(x + Mathf.Sign(x) * 0.04f, y, z, 0.1f, 1f, 1f, c, lamp); Box(x + Mathf.Sign(x) * 0.07f, y, z, 0.1f, 1f, 0.07f, White); return; }
                Box(x, y, z, 1.24f, 1.24f, 0.14f, White);
                Box(x, y, z + Mathf.Sign(z) * 0.04f, 1f, 1f, 0.14f, c, lamp);
                Box(x, y, z + Mathf.Sign(z) * 0.07f, 0.07f, 1f, 0.14f, White);
                Box(x, y + 0.1f, z + Mathf.Sign(z) * 0.07f, 1f, 0.07f, 0.14f, White);
            }
            Box(hw * 0.02f, 1.1f, -hd, 1.3f, 2.3f, 0.16f, White);
            Box(hw * 0.02f, 1.08f, -hd - 0.03f, 1.02f, 2.06f, 0.16f, Tar);
            Window(-hw * 0.58f, 1.6f, -hd, false);
            Window(hw * 0.62f, 1.6f, -hd, false);
            Window(0f, wall + rise * 0.32f, -hd, false);
            for (float z = -hd + 1.7f; z < hd - 1f; z += 2.6f) foreach (int k in new[] { -1, 1 }) Window(k * hw, 1.6f, z, true);
            Box(hw * 0.35f, wall + rise + 0.25f, hd * 0.3f, 0.7f, 1.7f, 0.7f, Stone);
            Box(hw * 0.35f, wall + rise + 1.15f, hd * 0.3f, 0.86f, 0.18f, 0.86f, SnowTop);
        }

        static void Village(Transform root)
        {
            var random = new System.Random(12);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Color32[] paints = { Falu, Falu, Ochre, Falu, Falu, White, Falu };
            var parts = new[] { new Shape(), new Shape(), new Shape() };
            Shape At(float x) => parts[x < -38f ? 0 : x < 38f ? 1 : 2];
            var placed = new List<Vector3>();
            // the front row on stilts over the ice
            int n = 0;
            for (float x = -104f; x <= 106f; x += Next(12.5f, 15.5f))
            {
                float z = 57f + Mathf.Sin(x / 37f) * 5f + Next(-0.8f, 0.8f), w = Next(6.4f, 7.8f);
                Cabin(At(x), new Vector3(x, 1.7f, z), Next(-5f, 5f), w, 9f, 3.1f, paints[n++ % 5 == 2 ? 2 : 0], 1.8f, random);
                placed.Add(new Vector3(x, z, 7f));
            }
            // others up the slope behind
            foreach (var (z0, step, from) in new[] { (80f, 19f, -120f), (102f, 23f, -108f), (128f, 31f, -96f) })
                for (float x = from; x <= -from; x += step * Next(0.85f, 1.2f))
                {
                    float z = z0 + Next(-4f, 4f), w = Next(6.6f, 8.6f), foot = LandAt(x, z);
                    if (new Vector2(x - 34f, z - 112f).magnitude < 17f) continue;
                    Cabin(At(x), new Vector3(x, foot + 0.6f, z), Next(-14f, 14f), w, Next(8.5f, 11f), Next(3f, 4.4f), paints[random.Next(paints.Length)], 0f, random);
                    placed.Add(new Vector3(x, z, 8f));
                }
            // the white church over them
            {
                var s = parts[1];
                var foot = new Vector3(34f, LandAt(34f, 112f) + 0.8f, 112f);
                Cabin(s, foot, 0f, 10f, 19f, 6.2f, White, 0f, random);
                s.Box(foot + new Vector3(0f, 6.5f, -11f), new Vector3(4.6f, 14f, 4.6f), White, null, 0.15f);
                foreach (float y in new[] { 8.4f, 11.6f }) s.Box(foot + new Vector3(0f, y, -13.32f), new Vector3(1.2f, 1.9f, 0.12f), Lit, null, 0.5f, 1.4f);
                s.Turned(foot + new Vector3(0f, 13.4f, -11f), Quaternion.Euler(0f, 45f, 0f), 4, 0.15f, (3.7f, 0f, White), (3.7f, 0.5f, Copper), (0.12f, 9.5f, Copper), (0f, 9.6f, Copper));
                s.Box(foot + new Vector3(0f, 23.6f, -11f), new Vector3(0.16f, 1.8f, 0.16f), Ochre, null, 0.5f);
                s.Box(foot + new Vector3(0f, 23.8f, -11f), new Vector3(0.95f, 0.16f, 0.16f), Ochre, null, 0.5f);
            }
            for (int i = 0; i < 3; i++) Show(root, "Village " + (i + 1), Keep(parts[i].Loose("Village" + i), Assets), true, CoatBaker.Coat(true));

            // racks of cod drying in the wind, at both ends of the ice
            var r = new Shape();
            foreach (var (x, z, yaw) in new[] { (-74f, 14f, 8f), (-82f, -16f, -4f), (76f, 12f, -7f), (84f, -18f, 5f) })
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 P(float a, float y, float b) => new Vector3(x, LandAt(x, z), z) + turn * new Vector3(a, y, b);
                const float half = 11f, high = 6.4f;
                for (float b = -half; b <= half + 0.1f; b += 5.5f)
                {
                    foreach (int k in new[] { -1, 1 }) r.Bar(P(k * 4.2f, -0.3f, b), P(k * -0.25f, high + 0.5f, b), 0.14f, 0.1f, Log, 6);
                    r.Bar(P(-3f, 1.85f, b), P(3f, 1.85f, b), 0.08f, 0.08f, Log, 5);
                }
                foreach (var (a, y) in new[] { (0f, high), (-1f, 4.9f), (1f, 4.9f), (-1.95f, 3.4f), (1.95f, 3.4f), (-2.85f, 1.9f), (2.85f, 1.9f) })
                {
                    r.Bar(P(a, y, -half - 0.6f), P(a, y, half + 0.6f), 0.07f, 0.07f, Log, 5);
                    for (float b = -half + 0.5f; b < half; b += 0.7f)
                    {
                        float len = Next(0.95f, 1.25f);
                        r.Box(P(a, y - len * 0.5f, b), new Vector3(0.16f, len, 0.38f), Fish, turn * Quaternion.Euler(Next(-7f, 7f), 0f, Next(-7f, 7f)), 0.2f, 0f, 0.3f);
                    }
                }
            }
            Show(root, "Fish racks", Keep(r.Loose("FishRacks"), Assets), true, CoatBaker.Coat(true));

            // firs where the slope is sheltered
            var trees = new List<(string, Vector3, float, float)>();
            var stood = new List<Vector2>();
            for (int i = 0; i < 4000 && stood.Count < 110; i++)
            {
                var p = new Vector2(Next(-190f, 190f), Next(-60f, 185f));
                bool slope = p.y > 74f || Mathf.Abs(p.x) > 122f;
                if (!slope || LandAt(p.x, p.y) > 46f || Mathf.PerlinNoise(p.x / 38f + 3f, p.y / 38f + 9f) < 0.42f || placed.Any(q => Vector2.Distance(p, new Vector2(q.x, q.y)) < q.z + 2f) || stood.Any(q => Vector2.Distance(p, q) < 4.5f) || new Vector2(p.x - 34f, p.y - 110f).magnitude < 17f) continue;
                stood.Add(p);
                trees.Add((i % 4 == 0 ? "Assets/_Game/ParkGen/Kit/Plants/Snowed_Spruce1.prefab" : $"Assets/_Game/Art/Drift/TeaGenerated/Vegetation/Spruce{i % 2}.prefab", new Vector3(p.x, LandAt(p.x, p.y) - 0.25f, p.y), Next(0f, 360f), Next(7f, 13f)));
            }
            // their models are a metre high
            Merged(root, "Firs", Assets, false, trees, 1);
        }

        // boats at the ice's edge, floes on the water, lamps over the landing
        static void Water(Transform root)
        {
            var random = new System.Random(4);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Color32[] hulls = { new(38, 96, 158, 255), new(196, 58, 44, 255), new(238, 238, 232, 255) };
            var meshes = hulls.Select((h, i) => Keep(ParkThings.Boat(h, i == 2 ? hulls[0] : White).Loose("Boat" + i), Assets)).ToArray();
            int n = 0;
            foreach (var (x, z, yaw, size) in new[] { (-58f, -96f, 84f, 2f), (-20f, -102f, -78f, 1.6f), (12f, -97f, 96f, 2.2f), (52f, -104f, 70f, 1.7f), (88f, -99f, -100f, 2f), (-96f, -150f, 30f, 2.4f), (40f, -190f, 110f, 2.6f) })
            {
                var boat = Show(root, "Boat", meshes[n++ % 3], false, CoatBaker.Coat());
                boat.transform.SetLocalPositionAndRotation(new Vector3(x, SeaLevel, z), Quaternion.Euler(0f, yaw, 0f));
                boat.transform.localScale = Vector3.one * size;
            }
            var s = new Shape();
            for (int i = 0; i < 46; i++)
            {
                Vector2 at = new(Next(-190f, 190f), -96f - Mathf.Pow(Next(0f, 1f), 1.6f) * 130f);
                float r = Next(1.6f, 5.5f);
                int k = random.Next(5, 8);
                var shape = Enumerable.Range(0, k).Select(q => new Vector2(Mathf.Cos(-q * Mathf.PI * 2f / k), Mathf.Sin(-q * Mathf.PI * 2f / k)) * (r * Next(0.75f, 1.15f))).ToArray();
                for (int q = 0; q < k; q++)
                {
                    Vector3 a = new(at.x + shape[q].x, SeaLevel + 0.28f, at.y + shape[q].y), b = new(at.x + shape[(q + 1) % k].x, SeaLevel + 0.28f, at.y + shape[(q + 1) % k].y), low = Vector3.down * 0.7f;
                    Facing(s, new Color32(170, 206, 222, 255), 0.4f, 0f, (a + b) * 0.5f - new Vector3(at.x, a.y, at.y), a, b, b + low, a + low);
                }
                Facing(s, SnowTop, 0.15f, 0f, Vector3.up, shape.Select(v => new Vector3(at.x + v.x, SeaLevel + 0.28f, at.y + v.y)).ToArray());
            }
            Show(root, "Floes", Keep(s.Loose("Floes"), Assets), false, CoatBaker.Coat(true));
            ParkThings.Gulls(root, Assets, new Vector3(20f, 17f, -84f), 4, 20f);
        }

        // plank stands with their backs to the water
        static void Stand(Transform root)
        {
            Material seat = PitchStands.Seats("SeatPlank", new Color(0.62f, 0.44f, 0.28f), new Color(0.86f, 0.88f, 0.9f));
            Color r = new(0.8f, 0.13f, 0.11f), b = new(0.11f, 0.3f, 0.74f), wool = new(0.9f, 0.88f, 0.82f), dark = new(0.16f, 0.18f, 0.24f), gold = new(0.9f, 0.66f, 0.18f);
            Material red = PitchStands.Fans("FjordFansRed", 0.25f, r, r, wool, dark, gold), blue = PitchStands.Fans("FjordFansBlue", 0.25f, b, b, wool, dark, new Color(0.4f, 0.66f, 0.88f));
            var s = new Shape();
            (Color32, Color32)[] ads = { (new(28, 64, 120, 255), White), (White, new(196, 58, 44, 255)), (Ochre, new(40, 44, 60, 255)), (new(24, 112, 122, 255), White), (White, new(28, 64, 120, 255)) };
            foreach (int k in new[] { -1, 1 })
            {
                // seen from the pitch the red end is on the other hand here
                var line = PitchStands.Along(t => new Vector2(k < 0 ? Mathf.Lerp(-1.2f, -31f, t) : Mathf.Lerp(31f, 1.2f, t), -33.6f), 30f);
                PitchStands.Show(root, k < 0 ? "Stand red" : "Stand blue", Assets, k < 0 ? red : blue, 17 + k, (line, PitchStands.Tier(8, 0.45f, 0.85f, 4.2f, 0.8f, seat), true));
                PitchStands.Boards(s, line, -0.12f, 3f, 4f, ads, 0f, k < 0 ? 0 : 2);
            }
            Show(root, "Boards", Keep(s.Loose("Boards"), Assets), false, CoatBaker.Coat());
        }
    }
}
