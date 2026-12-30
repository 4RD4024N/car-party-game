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
    /// FOOTBALL's Map_Pitch_Beach: a pitch of boards on Copacabana's sand by day. The sea on one side (-Z), the promenade with its waves of black and white
    /// stone, the avenue and its white hotels on the other, the Sugarloaf over the blue goal.
    /// </summary>
    public static class PitchBeach
    {
        public const string Scene = "Map_Pitch_Beach";
        const string Folder = "Assets/_Game/PitchGen/Beach", Assets = Folder + "/Beach_Meshes.asset", Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/";
        const float SeaLevel = -1.3f, WalkZ = 46f, RoadZ = 58f, FrontZ = 84f, Deck = 0.35f, Half = 330f;
        static Vector2Int C(int x, int y) => new(x, y);
        static readonly Color32 White = new(242, 240, 232, 255), Timber = new(168, 116, 68, 255), Sun = new(250, 196, 44, 255), Leaf = new(40, 150, 84, 255), Sky = new(40, 150, 196, 255), Orange = new(240, 122, 44, 255), Pink = new(232, 92, 132, 255);

        [MenuItem("Car Party/Maps/Football/Build Map_Pitch_Beach")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => PitchPlace.Scene(Scene, Folder, root =>
        {
            PitchKit.Build(root, new PitchKit.Look
            {
                assets = Assets, ground = "Sand", edge = "Wood",
                floor = PitchKit.Painted("M_Beach_Pitch", Color.white, Or(Folder + "/T_Beach_Pitch.png", p => PitchKit.Sand(p, Hex("E2C795"), Hex("D3B27C"), Hex("B08A58"))), 4f, 0.5f, 0.2f),
                rampRed = PitchKit.Painted("M_Beach_RampRed", Color.white, Or(Folder + "/T_Beach_Red.png", p => PitchKit.Planks(p, Hex("CC3A30"), Hex("F2E8D2"))), 0f, 0f, 0f),
                rampBlue = PitchKit.Painted("M_Beach_RampBlue", Color.white, Or(Folder + "/T_Beach_Blue.png", p => PitchKit.Planks(p, Hex("2468C4"), Hex("F2E8D2"))), 0f, 0f, 0f),
                lines = PitchKit.Painted("M_Beach_Lines", Hex("1E3A6E"), null, 0f, 0f, 0f),
                glass = PitchKit.ClearPane(), net = PitchKit.Net(), coping = new Color32(236, 226, 202, 255), outside = new Color32(150, 108, 68, 255), steel = new Color32(226, 224, 214, 255),
            });
            Shore(root);
            City(root);
            Life(root);
            Stand(root);
            // mid-morning, the sun out over the sea
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1500f).ClearToSky().Sky(SkyStyle.Day).Configure(new Vector3(47f, 208f, 0f), new Color(1f, 0.95f, 0.86f), 1.3f,
                new Color(0.76f, 0.87f, 0.94f), 0.0004f, new Color(0.16f, 0.45f, 0.86f), new Color(0.48f, 0.62f, 0.86f), new Color(0.72f, 0.72f, 0.68f), new Color(0.5f, 0.44f, 0.35f), 1f);
        });

        // the bay's line: a crescent, its ends reaching out to sea
        static float ShoreAt(float x) => -60f - 46f * (x / Half) * (x / Half) + 2.4f * Mathf.Sin(x / 21f);

        static float SandAt(float x, float z)
        {
            float inland = z - ShoreAt(x);
            float y = inland < 0f ? SeaLevel + inland * 0.09f - 0.0016f * inland * inland : Mathf.Lerp(SeaLevel, -0.05f, Mathf.SmoothStep(0f, 1f, inland / 15f));
            // trodden hummocks away from the boards
            float off = Mathf.Max(Mathf.Abs(x) - 52f, Mathf.Abs(z) - 32f);
            return y + (Mathf.PerlinNoise(x / 5.5f + 40f, z / 5.5f + 40f) - 0.35f) * 0.34f * Mathf.Clamp01(off / 8f) * Mathf.Clamp01(inland / 12f) * Mathf.Clamp01((WalkZ - z) / 3f);
        }

        // granite domes: where, how wide, how high
        static readonly Vector4[] Domes =
        {
            new(505f, -205f, 92f, 205f), new(392f, -118f, 104f, 92f), new(640f, -90f, 150f, 120f), new(-440f, -60f, 120f, 84f), new(-560f, -230f, 130f, 118f), new(-170f, 470f, 150f, 270f), new(60f, 560f, 190f, 210f), new(290f, 420f, 150f, 185f),
            new(-400f, 330f, 170f, 200f), new(470f, 220f, 170f, 165f), new(60f, -640f, 90f, 46f), new(-200f, -700f, 120f, 62f),
        };

        static float LandAt(float x, float z)
        {
            float y = -9f;
            foreach (var d in Domes)
            {
                float wobble = 1f + 0.16f * (Mathf.PerlinNoise(x / 46f + 8f, z / 46f + 3f) - 0.5f) * 2f, r = new Vector2(x - d.x, z - d.y).magnitude / (d.z * wobble);
                if (r < 1f) y = Mathf.Max(y, -9f + (d.w + 9f) * Mathf.Pow(1f - Mathf.Pow(r, 2.3f), 0.85f));
            }
            // woods climb behind the city
            float back = Mathf.SmoothStep(0f, 1f, (z - 190f) / 220f), ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x / 170f + 21f, z / 170f + 5f) - 1f);
            if (back > 0f) y = Mathf.Max(y, back * (34f + 74f * ridge));
            // and where the crescent ends the land goes on
            float end = Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x) - Half + 10f) / 90f) * Mathf.SmoothStep(0f, 1f, (z - ShoreAt(x)) / 60f);
            return end > 0f ? Mathf.Max(y, -2f + end * (12f + 40f * ridge)) : y;
        }

        static void Shore(Transform root)
        {
            var sand = PitchKit.Painted("M_Beach_Sand", Hex("DDC08C"), null, 4f, 0.7f, 0.5f);
            Field(root, "Sand", Assets, sand, Rect.MinMaxRect(-Half - 60f, -180f, Half + 60f, WalkZ + 0.5f), 7.5f, SandAt, 8f, SeaLevel - 9f);
            var land = Copy(Folder + "/M_Beach_Land.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Land.mat", new[] { ("_GrassLush", "3F7A35"), ("_GrassDry", "6E8A44"), ("_GrassDark", "28562C"), ("_RockColor", "9A9288"), ("_RockDark", "6A6660") }, ("_Flowers", 0f), ("_Strata", 0.12f), ("_DryAmount", 0.25f), ("_Lichen", 0.12f), ("_SlopeRock", 1f));
            Land(root, "Hills", Assets, land, LandAt, 120f, 960f, 240, 52, SeaLevel - 1.5f);
            Woods(root, "Hill woods", Assets, LandAt, (x, z, up) => LandAt(x, z) < 1f || z < 200f && z > 40f && Mathf.Abs(x) < Half + 20f ? 0f : Mathf.Clamp01((up - 0.6f) * 6f) * Mathf.Clamp01(3.4f * Mathf.PerlinNoise(x / 48f + 3f, z / 48f + 9f) - 1.35f), 150f, 640f, 1750, new Vector2(6f, 10.5f),
                new Color32(62, 128, 56, 255), new Color32(88, 146, 60, 255), new Color32(48, 108, 58, 255));
            var water = Copy(Folder + "/M_Beach_Water.mat", "Assets/_Game/ParkGen/Canakkale/M_Park_Canakkale_Water.mat", new[] { ("_ShallowColor", "46C0B8"), ("_DeepColor", "12648E"), ("_SkyZenith", "5C9ADA"), ("_FoamColor", "F4F8F6") }, ("_DepthFade", 3.2f), ("_Clarity", 2.2f), ("_FoamWidth", 0.7f), ("_FoamStrength", 1.1f), ("_Reflection", 0.5f));
            ParkThings.Sea(root, Assets, water, SeaLevel, Rect.MinMaxRect(-1500f, -1500f, 1500f, -40f));
        }

        // ---------- the promenade, the avenue, the hotels ----------

        static void City(Transform root)
        {
            var random = new System.Random(27);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            // waves of black and white stone, as wide as the walk
            const float wave = 7f;
            var waves = PitchKit.Painted("M_Beach_Waves", Color.white, Or(Folder + "/T_Beach_Waves.png", path => PitchKit.Picture(path, 1024, 1024, true, (u, v) =>
            {
                // small cut stones, each one black or white
                const int stones = 72;
                float su = (Mathf.Floor(u * stones) + 0.5f) / stones, sv = (Mathf.Floor(v * stones) + 0.5f) / stones;
                bool dark = Mathf.Repeat(sv * 2f + 0.42f * Mathf.Sin(su * Mathf.PI * 2f), 1f) < 0.5f;
                float dice = Mathf.Repeat(Mathf.Sin(su * 917f + sv * 3119f) * 43758.5f, 1f);
                float joint = Mathf.Min(Mathf.Min(Mathf.Repeat(u * stones, 1f), 1f - Mathf.Repeat(u * stones, 1f)), Mathf.Min(Mathf.Repeat(v * stones, 1f), 1f - Mathf.Repeat(v * stones, 1f)));
                return (dark ? new Color(0.2f, 0.2f, 0.22f) : new Color(0.88f, 0.86f, 0.8f)) * (0.88f + 0.14f * dice) * Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(joint / 0.12f));
            })), 0f, 0f, 0f);
            Field(root, "Promenade", Assets, waves, Rect.MinMaxRect(-Half, WalkZ + 0.6f, Half, RoadZ - 0.3f), 40f, (x, z) => Deck, wave);

            Cells g = new(), lines = new();
            g.Box(new Vector3(0f, -0.4f, WalkZ + 0.3f), new Vector3(Half * 2f, 1.6f, 0.7f), StonePale);
            g.Rect(Asphalt, 0.2f, -Half, Half, RoadZ, FrontZ - 6f);
            g.Rect(Slabs, Deck, -Half, Half, FrontZ - 6f, FrontZ + 2f);
            g.Rect(Paving, 0.24f, -Half - 40f, Half + 40f, FrontZ + 2f, 232f);
            float middle = (RoadZ + FrontZ - 6f) * 0.5f;
            g.Box(new Vector3(0f, 0.24f, middle), new Vector3(Half * 2f, 0.26f, 2.2f), Kerb, null, false, Turf);
            foreach (float z in new[] { RoadZ, FrontZ - 6f }) g.Box(new Vector3(0f, 0.24f, z), new Vector3(Half * 2f, 0.28f, 0.4f), Kerb);
            foreach (int k in new[] { -1, 1 })
            {
                for (float x = -Half; x < Half; x += 8f) lines.Rect(ParkKit.White, 0.215f, x, x + 3f, middle + k * 5.4f - 0.08f, middle + k * 5.4f + 0.08f);
                lines.Rect(Yellow, 0.215f, -Half, Half, middle + k * 1.5f - 0.07f, middle + k * 1.5f + 0.07f);
                for (int i = 0; i < 9; i++) lines.Rect(ParkKit.White, 0.216f, k * 62f - 2.4f, k * 62f + 2.4f, middle + (i - 4) * 2.2f - 0.55f, middle + (i - 4) * 2.2f + 0.55f);
            }
            Show(root, "Avenue", Keep(g.Loose("Avenue"), Assets), false, ParkKit.Ground);
            Show(root, "Avenue lines", Keep(lines.Loose("AvenueLines"), Assets), false, Paint);

            // hotels and flats shoulder to shoulder along the front, taller ones behind
            (float w, float d, int floors, Vector2Int plaster, Vector2Int trim)[] kinds =
            {
                (24f, 14f, 11, C(15, 15), C(6, 12)), (18f, 14f, 12, C(6, 12), C(15, 15)), (28f, 15f, 10, C(13, 3), C(15, 15)), (16f, 14f, 13, C(15, 15), C(8, 13)), (22f, 14f, 9, C(8, 13), C(15, 15)), (20f, 14f, 12, C(11, 4), C(15, 15)), (26f, 15f, 14, C(15, 15), C(10, 13)),
            };
            var close = kinds.Select((k, i) => ParkFlats.Block("HotelNear" + i, k.w, k.d, k.floors, k.plaster, k.trim, true)).ToArray();
            var far = kinds.Select((k, i) => ParkFlats.Block("HotelFar" + i, k.w, k.d, k.floors + (i % 3) * 2, k.plaster, k.trim, false)).ToArray();
            int n = 0;
            IEnumerable<(Mesh, Vector3, float)> Along(Mesh[] look, float x0, float x1, float z)
            {
                for (float at = x0; at < x1;)
                {
                    int k = (n++ * 3 + random.Next(3)) % kinds.Length;
                    float w = kinds[k].w;
                    // side streets on the zebra's lines
                    if (Mathf.Abs(Mathf.Abs(at + w * 0.5f) - 62f) < w * 0.5f + 5f) { at += 2f; continue; }
                    yield return (look[k], new Vector3(at + w * 0.5f, 0.3f, z), 180f);
                    at += w + Next(0.1f, 0.6f);
                }
            }
            ParkFlats.Row(root, Assets, "Front red", Along(close, -128f, 0f, FrontZ + 9.5f).ToArray());
            ParkFlats.Row(root, Assets, "Front blue", Along(close, 2f, 128f, FrontZ + 9.5f).ToArray());
            ParkFlats.Row(root, Assets, "Front far red", Along(far, -Half, -134f, FrontZ + 9.5f).ToArray());
            ParkFlats.Row(root, Assets, "Front far blue", Along(far, 134f, Half - 10f, FrontZ + 9.5f).ToArray());
            ParkFlats.Row(root, Assets, "Behind", Along(far, -250f, 250f, FrontZ + 44f).Select(b => (b.Item1, b.Item2 + Vector3.up * Next(0f, 9f), b.Item3)).ToArray());
            foreach (var m in close.Concat(far)) Object.DestroyImmediate(m);

            // palms on the walk and between the carriageways, lamps
            List<(string, Vector3, float, float)> near = new(), away = new(), lamps = new();
            string Palm(int i) => Flora + "Plants/ShorePalm" + new[] { "Tall", "", "Tall", "Short" }[i % 4] + ".prefab";
            int p = 0;
            for (float x = -240f; x <= 240f; x += 13f)
            {
                (Mathf.Abs(x) < 90f ? near : away).Add((Palm(p++), new Vector3(x + Next(-1.5f, 1.5f), Deck, WalkZ + 2.4f), Next(0f, 360f), Next(0.95f, 1.2f)));
                (Mathf.Abs(x) < 90f ? near : away).Add((Palm(p++), new Vector3(x + 6f, 0.35f, middle), Next(0f, 360f), Next(0.9f, 1.15f)));
                if (p % 4 == 0) lamps.Add((Street + "CityLampDouble.prefab", new Vector3(x + 6.5f, Deck, RoadZ - 1f), 0f, 1.2f));
            }
            Merged(root, "Palms", Assets, true, near, 1);
            Merged(root, "Palms far", Assets, false, away, 2);
            Merged(root, "Lamps", Assets, false, lamps);
            foreach (var (x, z, body, yaw) in new[] { (-74f, middle - 7.6f, Sun, 90f), (96f, middle + 7.6f, Sky, -90f) })
            {
                var bus = ParkThings.Bus(root, Assets, body.r > 100 ? "Yellow bus" : "Sky bus", 12.2f, body, White);
                bus.transform.SetLocalPositionAndRotation(new Vector3(x, 0.2f, z), Quaternion.Euler(0f, yaw, 0f));
            }
        }

        // ---------- the beach's life ----------

        static void Life(Transform root)
        {
            var random = new System.Random(5);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Color32[] cloths = { Sun, Leaf, Orange, Sky, Pink, new(238, 238, 230, 255) };
            var s = new Shape();
            Vector3 On(float x, float z) => new(x, SandAt(x, z), z);

            void Parasol(float x, float z, Color32 cloth)
            {
                var foot = On(x, z);
                var lean = Quaternion.Euler(Next(-7f, 7f), Next(0f, 360f), Next(-7f, 7f));
                Vector3 P(float r, float a, float y) => foot + lean * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                s.Bar(foot - Vector3.up * 0.1f, P(0f, 0f, 2.35f), 0.05f, 0.05f, White, 5);
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI / 5f, b = a + Mathf.PI / 5f;
                    var c = i % 2 == 0 ? cloth : White;
                    s.Face(c, 0.2f, 0f, P(0f, 0f, 2.45f), P(1.45f, b, 1.95f), P(1.45f, a, 1.95f));
                    s.Face(c, 0.2f, 0f, P(0f, 0f, 2.4f), P(1.45f, a, 1.93f), P(1.45f, b, 1.93f));
                }
                // a deck chair or a towel in its shade
                var turn = Quaternion.Euler(0f, 180f + Next(-30f, 30f), 0f);
                var at = foot + turn * new Vector3(0.9f, 0f, 0.5f);
                var own = cloths[random.Next(cloths.Length)];
                if (random.Next(3) == 0) { s.Box(at + Vector3.up * 0.05f, new Vector3(0.95f, 0.05f, 1.9f), own, turn, 0.1f); return; }
                s.Box(at + turn * new Vector3(0f, 0.34f, 0.25f), new Vector3(0.66f, 0.06f, 1.2f), own, turn, 0.2f);
                s.Box(at + turn * new Vector3(0f, 0.62f, -0.55f), new Vector3(0.66f, 0.06f, 0.85f), own, turn * Quaternion.Euler(48f, 0f, 0f), 0.2f);
                foreach (float o in new[] { -0.32f, 0.32f }) foreach (float e in new[] { -0.25f, 0.75f }) s.Box(at + turn * new Vector3(o, 0.16f, e), new Vector3(0.06f, 0.34f, 0.06f), Timber, turn, 0.2f);
            }
            var stood = new List<Vector2>();
            for (int i = 0; i < 2600 && stood.Count < 118; i++)
            {
                var p = new Vector2(Next(-215f, 215f), Next(-68f, 42f));
                bool beside = Mathf.Abs(p.x) > 60f;
                if (p.y - ShoreAt(p.x) < 13f || !beside && p.y > -34f || beside && Mathf.Abs(Mathf.Abs(p.x) - 86f) < 15f && Mathf.Abs(p.y + 8f) < 12f || stood.Any(q => Vector2.Distance(p, q) < 4.6f)) continue;
                stood.Add(p);
                Parasol(p.x, p.y, cloths[random.Next(cloths.Length)]);
            }
            // volleyball at either end of the pitch
            foreach (int k in new[] { -1, 1 })
            {
                Vector3 a = On(k * 86f, -13f), b = On(k * 86f, -3f);
                foreach (var foot in new[] { a, b }) s.Bar(foot, foot + Vector3.up * 2.6f, 0.09f, 0.09f, Sun, 8);
                s.Net(a + Vector3.up * 1.5f, b + Vector3.up * 1.5f, 1f);
                foreach (float y in new[] { 1.5f, 2.5f }) s.Bar(a + Vector3.up * y, b + Vector3.up * y, 0.04f, 0.04f, White, 4);
                foreach (var (x0, z0, x1, z1) in new[] { (-8f, -13f, 8f, -13f), (-8f, -3f, 8f, -3f), (-8f, -13f, -8f, -3f), (8f, -13f, 8f, -3f) })
                {
                    Vector3 p = On(k * 86f + x0, z0) + Vector3.up * 0.06f, q = On(k * 86f + x1, z1) + Vector3.up * 0.06f;
                    s.Box((p + q) * 0.5f, new Vector3(0.08f, 0.03f, Vector3.Distance(p, q)), Sky, Quaternion.LookRotation(q - p), 0.2f);
                }
            }
            // the lifeguards' round posts on the walk
            foreach (float x in new[] { -98f, 76f })
            {
                var foot = new Vector3(x, Deck, WalkZ + 1.4f);
                s.Turned(foot, Quaternion.identity, 16, 0.3f, (1.5f, 0f, White), (1.35f, 3.4f, White), (2.5f, 4.2f, White), (2.6f, 4.4f, Sun), (2.6f, 5.2f, Sun), (2.3f, 5.2f, Glass), (2.3f, 6.6f, Glass), (2.9f, 6.7f, White), (2.9f, 7f, White), (0f, 7.4f, White));
                s.Bar(foot + Vector3.up * 7.2f, foot + Vector3.up * 10.4f, 0.06f, 0.05f, White, 6);
                s.Box(foot + new Vector3(0.85f, 9.9f, 0f), new Vector3(1.6f, 0.9f, 0.05f), Leaf, null, 0.2f);
            }
            // feather flags at the pitch's corners in its ends' colours
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    for (int i = 0; i < 3; i++)
                    {
                        var foot = On(x * (43f + i * 3.4f), z * (31.5f - i * 1.8f));
                        Color32 team = x < 0 ? PitchKit.TeamRed : PitchKit.TeamBlue;
                        s.Bar(foot, foot + Vector3.up * 7.4f, 0.07f, 0.04f, White, 5);
                        for (int side = 0; side < 2; side++)
                            for (int j = 0; j < 6; j++)
                            {
                                float y0 = 2.4f + j * 0.8f, y1 = y0 + 0.8f;
                                float W(float y) => 1.15f * Mathf.Sqrt(Mathf.Clamp01((7.6f - y) / 2.2f));
                                Vector3 o = foot + Vector3.forward * (side == 0 ? 0.01f : -0.01f);
                                Vector3 a = o + new Vector3(0.07f, y0, 0f), b = o + new Vector3(0.07f, y1, 0f), c = o + new Vector3(0.07f + W(y1), y1, 0f), d = o + new Vector3(0.07f + W(y0), y0, 0f);
                                Facing(s, j % 3 == 1 ? White : team, 0.2f, 0f, side == 0 ? Vector3.forward : Vector3.back, a, b, c, d);
                            }
                    }
            // refreshments on the walk, their counters to the sea
            var nobody = new GameObject("Stalls' solids").transform;
            foreach (var (x, cloth) in new[] { (-118f, Leaf), (-60f, Sun), (54f, Orange), (112f, Sky) }) ParkThings.Stalls(s, nobody, new Vector3(x, Deck, WalkZ + 5.5f), 180f, 9f, cloth, 3);
            Object.DestroyImmediate(nobody.gameObject);
            Show(root, "Beach life", Keep(s.Loose("BeachLife"), Assets), true, CoatBaker.Coat(true));

            // boats lying off, gulls over the water's edge
            Color32[] hulls = { new(206, 70, 50, 255), new(40, 110, 170, 255), Sun };
            var boats = hulls.Select((h, i) => Keep(Named(ParkThings.Boat(h, White), "Boat" + i), Assets)).ToArray();
            foreach (var (x, z, yaw) in new[] { (-36f, -94f, 70f), (24f, -112f, -60f), (74f, -98f, 100f), (-110f, -128f, 40f), (150f, -160f, -110f) })
            {
                var boat = Show(root, "Boat", boats[Mathf.Abs((int)x) % 3], false, CoatBaker.Coat());
                boat.transform.SetLocalPositionAndRotation(new Vector3(x, SeaLevel, z), Quaternion.Euler(0f, yaw, 0f));
                boat.transform.localScale = Vector3.one * 1.3f;
            }
            ParkThings.Gulls(root, Assets, new Vector3(-10f, 21f, -66f), 5, 22f);
        }

        static Mesh Named(Shape shape, string name) => shape.Loose(name);

        // low stands with their backs to the promenade; the sea's side stays open
        static void Stand(Transform root)
        {
            Material seat = PitchStands.Seats("SeatSand", new Color(0.86f, 0.8f, 0.66f), new Color(0.95f, 0.93f, 0.86f));
            Color r = new(0.86f, 0.14f, 0.11f), b = new(0.12f, 0.34f, 0.82f), cream = new(0.95f, 0.93f, 0.86f), gold = new(0.96f, 0.76f, 0.16f), leaf = new(0.16f, 0.58f, 0.34f), sky = new(0.35f, 0.7f, 0.92f);
            Material red = PitchStands.Fans("BeachFansRed", 0.3f, r, r, cream, gold, leaf), blue = PitchStands.Fans("BeachFansBlue", 0.3f, b, b, cream, sky, gold);
            var s = new Shape();
            (Color32, Color32)[] ads = { (Leaf, Sun), (Sun, Leaf), (White, Sky), (Sky, White), (Orange, White), (White, Leaf) };
            foreach (int k in new[] { -1, 1 })
            {
                var line = PitchStands.Along(t => new Vector2(k < 0 ? Mathf.Lerp(-31f, -1.2f, t) : Mathf.Lerp(1.2f, 31f, t), 33.6f), 30f);
                PitchStands.Show(root, k < 0 ? "Stand red" : "Stand blue", Assets, k < 0 ? red : blue, 7 + k, (line, PitchStands.Tier(8, 0.45f, 0.85f, 4.2f, 0.85f, seat), true));
                PitchStands.Boards(s, line, -0.12f, 3f, 4f, ads, 0f, k < 0 ? 0 : 3);
            }
            Show(root, "Boards", Keep(s.Loose("Boards"), Assets), false, CoatBaker.Coat());
        }
    }
}
