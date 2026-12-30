using System;
using System.Collections.Generic;
using System.IO;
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
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.PitchGen.EditorTools
{
    /// <summary>
    /// FOOTBALL's Map_Pitch_Stadium: a floodlit evening match in a stadium with open corners in the middle of a town. Two-tier stands down the sides, the
    /// red and the blue ends behind the goals, streets of lit flats beyond.
    /// </summary>
    public static class PitchStadium
    {
        public const string Scene = "Map_Pitch_Stadium";
        const string Folder = "Assets/_Game/PitchGen/Stadium", Assets = Folder + "/Stadium_Meshes.asset";
        const string Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/", Towers = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/";
        const float Lamp = 2500f;
        static Vector2Int C(int x, int y) => new(x, y);
        static readonly Color32 White = new(238, 238, 232, 255), Under = new(196, 204, 214, 255), Navy = new(30, 40, 66, 255), Lit = new(255, 220, 160, 255);

        [MenuItem("Car Party/Maps/Football/Build Map_Pitch_Stadium")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory("Assets/_Game/PitchGen/Kit");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Stadium").transform;
            root.SetPositionAndRotation(PrototypeBuilder.PitchCentre, PrototypeBuilder.PitchTurn);

            static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;
            string grass = Folder + "/T_Stadium_Pitch.png", red = Folder + "/T_Ramp_Red.png", blue = Folder + "/T_Ramp_Blue.png";
            Texture2D Or(string path, Func<Texture2D> make) => AssetDatabase.LoadAssetAtPath<Texture2D>(path) is { } kept && kept ? kept : make();
            PitchKit.Build(root, new PitchKit.Look
            {
                assets = Assets,
                floor = PitchKit.Painted("M_Stadium_Pitch", Color.white, Or(grass, () => PitchKit.Turf(grass, Hex("4F8F3E"), Hex("3A7434"), Hex("7C7A4C"))), 2f, 0.85f, 0.3f),
                rampRed = PitchKit.Painted("M_Stadium_RampRed", Color.white, Or(red, () => PitchKit.Ramp(red, Hex("C2322C"), Hex("ECE8DE"))), 8f, 0.6f, 0.2f),
                rampBlue = PitchKit.Painted("M_Stadium_RampBlue", Color.white, Or(blue, () => PitchKit.Ramp(blue, Hex("2A62C0"), Hex("ECE8DE"))), 8f, 0.6f, 0.2f),
                lines = Paint, glass = PitchKit.ClearPane(), net = PitchKit.Net(),
            });
            Bowl(root);
            Town(root);
            Light(root);
            PrototypeBuilder.PitchGame(root, PitchKit.Starts);
            PrototypeBuilder.SavePitch(scene, Scene);
            AssetDatabase.SaveAssets();
            return $"[PitchStadium] built in {watch.ElapsedMilliseconds} ms";
        }

        // ---------- the stands ----------

        // fronts bow away from the pitch in the middle
        static CurvedStand Side(int z, float from, float to) => PitchStands.Along(t =>
        {
            float x = Mathf.Lerp(from, to, t) * z;
            return new Vector2(x, z * (36.4f - 2.6f * (x / 43f) * (x / 43f)));
        }, Mathf.Abs(to - from));

        static CurvedStand End(int x) => PitchStands.Along(t =>
        {
            float z = Mathf.Lerp(26f, -26f, t) * x;
            return new Vector2(x * (54.6f - 2.2f * (z / 26f) * (z / 26f)), z);
        }, 52f);

        static void Bowl(Transform root)
        {
            Material seatRed = PitchStands.Seats("SeatRed", new Color(0.62f, 0.07f, 0.06f), new Color(0.88f, 0.88f, 0.86f)), seatBlue = PitchStands.Seats("SeatBlue", new Color(0.05f, 0.2f, 0.62f), new Color(0.88f, 0.88f, 0.86f));
            Color cream = new(0.92f, 0.91f, 0.87f), dark = new(0.14f, 0.15f, 0.2f), gold = new(0.95f, 0.72f, 0.12f), r = new(0.86f, 0.14f, 0.11f), b = new(0.12f, 0.34f, 0.82f);
            Material fansRed = PitchStands.Fans("FansRed", 0.38f, r, r, cream, new Color(0.62f, 0.09f, 0.1f), gold), fansBlue = PitchStands.Fans("FansBlue", 0.38f, b, b, cream, new Color(0.1f, 0.2f, 0.5f), new Color(0.35f, 0.66f, 0.95f));
            var s = new Shape();
            (Color32, Color32)[] ads =
            {
                (new(24, 70, 190, 255), White), (White, new(200, 36, 34, 255)), (new(250, 186, 30, 255), new(26, 30, 44, 255)), (new(200, 36, 34, 255), White), (new(18, 140, 120, 255), White), (new(26, 30, 44, 255), new(250, 186, 30, 255)), (new(110, 60, 190, 255), White),
            };
            foreach (int z in new[] { 1, -1 })
            {
                // each half of a side sits with its own end
                foreach (int k in new[] { -1, 1 })
                {
                    var line = k < 0 ? Side(z, -43f, 0f) : Side(z, 0f, 43f);
                    bool home = line.front.Average(p => p.x) < 0f;
                    var seat = home ? seatRed : seatBlue;
                    PitchStands.Show(root, $"Stand {(z > 0 ? "north" : "south")} {(home ? "red" : "blue")}", Assets, home ? fansRed : fansBlue, 11 + z * 3 + k,
                        (line, PitchStands.Tier(9, 0.45f, 0.85f, 4.4f, 0.9f, seat), true), (PitchStands.Back(line, 8.8f), PitchStands.Tier(12, 0.6f, 0.8f, 11.2f, 0.86f, seat), false));
                }
                var whole = Side(z, -43f, 43f);
                PitchStands.Boards(s, whole, -0.12f, 3f, 4.15f, ads, 1.5f, z > 0 ? 0 : 3);
                Boxes(s, whole, 8.7f);
                PitchStands.Roof(s, whole, new Vector2(19.8f, 22.4f), new Vector2(4.6f, 24.6f), White, Under, Navy, White);
                Outside(s, whole, 18.6f, 19.2f);
            }
            foreach (int x in new[] { 1, -1 })
            {
                var line = End(x);
                PitchStands.Show(root, x > 0 ? "End blue" : "End red", Assets, x > 0 ? fansBlue : fansRed, 31 + x, (line, PitchStands.Tier(14, 0.5f, 0.85f, 4.4f, 0.96f, x > 0 ? seatBlue : seatRed), true));
                PitchStands.Boards(s, line, -0.12f, 3f, 4.15f, ads, 1.5f, x > 0 ? 1 : 4);
                PitchStands.Roof(s, line, new Vector2(13.4f, 14.8f), new Vector2(3.4f, 16.4f), White, Under, Navy, x > 0 ? PitchKit.TeamBlue : PitchKit.TeamRed);
                Outside(s, line, 12f, 12.2f);
            }
            Show(root, "Stand works", Keep(s.Loose("StandWorks"), Assets), true, CoatBaker.Coat(true));
        }

        // lit boxes in the wall between the tiers
        static void Boxes(Shape s, CurvedStand line, float off)
        {
            for (int i = 0; i < line.front.Count - 1; i++)
            {
                Vector3 a = line.front[i] + line.outward[i] * off, b = line.front[i + 1] + line.outward[i + 1] * off, on = -line.outward[i] * 0.02f, up = Vector3.up;
                s.Face(Lit, 0.6f, i % 7 == 3 ? 0.7f : 1.3f, a + on + up * 9.85f, a + on + up * 11f, b + on + up * 11f, b + on + up * 9.85f);
                s.Box(a + up * 10.4f, new Vector3(0.16f, 1.3f, 0.3f), White, Quaternion.LookRotation(line.outward[i]), 0.3f);
                s.Box((a + b) * 0.5f + up * 11.12f, new Vector3(Vector3.Distance(a, b) + 0.05f, 0.26f, 0.5f), White, Quaternion.LookRotation(line.outward[i]), 0.3f);
            }
        }

        // the back seen from the street: fins, and glass over the gates
        static void Outside(Shape s, CurvedStand line, float off, float high)
        {
            for (int i = 0; i < line.front.Count - 1; i++)
            {
                Vector3 a = line.front[i] + line.outward[i] * off, b = line.front[i + 1] + line.outward[i + 1] * off, on = line.outward[i] * 0.05f, up = Vector3.up;
                foreach (var (y0, y1) in new[] { (0.2f, 3.4f), (5f, high - 1.6f) }) s.Face(y0 < 1f ? Lit : Glass, 0.8f, y0 < 1f ? 0.9f : 0f, b + on + up * y0, b + on + up * y1, a + on + up * y1, a + on + up * y0);
                if (i % 2 == 0) s.Box(a + line.outward[i] * 0.4f + up * (high * 0.5f + 0.4f), new Vector3(0.3f, high + 0.8f, 0.9f), White, Quaternion.LookRotation(line.outward[i]), 0.3f);
                s.Box((a + b) * 0.5f + line.outward[i] * 0.9f + up * 4.2f, new Vector3(Vector3.Distance(a, b) + 0.1f, 0.5f, 2f), Navy, Quaternion.LookRotation(line.outward[i]), 0.3f);
            }
        }

        // ---------- the town ----------

        static void Town(Transform root)
        {
            var random = new System.Random(8);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            const float plazaX = 86f, plazaZ = 74f, road = 13f, walk = 4f;
            float outX = plazaX + road, outZ = plazaZ + road;

            Cells ground = new(), lines = new();
            // round the pitch: a running strip, then the plaza in two stones
            void Frame(Vector2Int cell, float y, float x0, float z0, float x1, float z1)
            {
                ground.Rect(cell, y, -x1, x1, z0, z1);
                ground.Rect(cell, y, -x1, x1, -z1, -z0);
                ground.Rect(cell, y, -x1, -x0, -z0, z0);
                ground.Rect(cell, y, x0, x1, -z0, z0);
            }
            ground.Rect(Paving, -0.06f, -62f, 62f, -52f, 52f);
            Frame(Slabs, -0.05f, 62f, 52f, plazaX, plazaZ);
            Frame(Asphalt, -0.19f, plazaX, plazaZ, outX, outZ);
            Frame(Paving, -0.05f, outX, outZ, outX + walk, outZ + walk);
            foreach (int k in new[] { -1, 1 })
            {
                // kerbs, the crown line of the street
                foreach (float x in new[] { plazaX, outX }) ground.Box(new Vector3(k * x, -0.12f, 0f), new Vector3(0.4f, 0.17f, 2f * (x - plazaX + plazaZ)), Kerb);
                foreach (float z in new[] { plazaZ, outZ }) ground.Box(new Vector3(0f, -0.12f, k * z), new Vector3(2f * (z - plazaZ + plazaX), 0.17f, 0.4f), Kerb);
                for (float x = -plazaX; x < plazaX; x += 7f) lines.Rect(ParkKit.White, -0.17f, x, x + 3f, k * (plazaZ + road * 0.5f) - 0.08f, k * (plazaZ + road * 0.5f) + 0.08f);
                for (float z = -plazaZ; z < plazaZ; z += 7f) lines.Rect(ParkKit.White, -0.17f, k * (plazaX + road * 0.5f) - 0.08f, k * (plazaX + road * 0.5f) + 0.08f, z, z + 3f);
                // streets off the corners, into the town
                foreach (int q in new[] { -1, 1 })
                {
                    ground.Rect(Asphalt, -0.04f, Mathf.Min(k * outX, k * 420f), Mathf.Max(k * outX, k * 420f), q * 36f - 5f, q * 36f + 5f);
                    ground.Rect(Asphalt, -0.04f, k * 48f - 5f, k * 48f + 5f, Mathf.Min(q * outZ, q * 420f), Mathf.Max(q * outZ, q * 420f));
                }
            }
            Frame(Paving, -0.08f, outX + walk, outZ + walk, 420f, 420f);
            Frame(C(12, 9), -0.4f, 420f, 420f, 1100f, 1100f);
            Show(root, "Town ground", Keep(ground.Loose("TownGround"), Assets), false, ParkKit.Ground);
            Show(root, "Street lines", Keep(lines.Loose("StreetLines"), Assets), false, Paint);

            // flats: a row round the square, two behind it
            (float w, float d, int floors, Vector2Int plaster, Vector2Int trim)[] kinds =
            {
                (20f, 13f, 7, C(11, 3), C(15, 15)), (16f, 13f, 8, C(12, 13), C(6, 12)), (24f, 14f, 6, C(6, 12), C(13, 3)), (15f, 13f, 9, C(8, 13), C(15, 15)), (19f, 13f, 7, C(10, 13), C(6, 12)), (17f, 13f, 6, C(13, 3), C(6, 12)), (22f, 13f, 8, C(4, 13), C(15, 15)),
            };
            var close = kinds.Select((k, i) => ParkFlats.Block("FlatsNear" + i, k.w, k.d, k.floors, k.plaster, k.trim, true)).ToArray();
            var far = kinds.Select((k, i) => ParkFlats.Block("FlatsFar" + i, k.w, k.d, k.floors, k.plaster, k.trim, false)).ToArray();
            int n = 0;
            IEnumerable<(Mesh, Vector3, float)> Along(Mesh[] look, Vector2 from, Vector2 to, float yaw)
            {
                float length = Vector2.Distance(from, to);
                for (float at = 0f; at < length;)
                {
                    int k = (n++ * 3 + random.Next(3)) % kinds.Length;
                    float w = kinds[k].w;
                    if (at + w > length + 3f) yield break;
                    var p = Vector2.Lerp(from, to, (at + w * 0.5f) / length);
                    // the side streets stay open
                    bool x = Mathf.Abs(from.y - to.y) < 1f;
                    float across = x ? Mathf.Abs(Mathf.Abs(p.x) - 48f) : Mathf.Abs(Mathf.Abs(p.y) - 36f);
                    if (across < w * 0.5f + 6f) { at += 3f; continue; }
                    at += w + Next(0.3f, 1.2f);
                    yield return (look[k], new Vector3(p.x, -0.05f, p.y), yaw);
                }
            }
            float rowX = outX + walk + 7f, rowZ = outZ + walk + 7f;
            foreach (int k in new[] { -1, 1 })
            {
                ParkFlats.Row(root, Assets, k > 0 ? "Flats north" : "Flats south", Along(close, new(-rowX - 6f, k * rowZ), new(rowX + 6f, k * rowZ), k > 0 ? 180f : 0f).ToArray());
                ParkFlats.Row(root, Assets, k > 0 ? "Flats east" : "Flats west", Along(close, new(k * rowX, -rowZ + 14f), new(k * rowX, rowZ - 14f), -k * 90f).ToArray());
                ParkFlats.Row(root, Assets, k > 0 ? "Flats behind east" : "Flats behind west", Along(far, new(k * (rowX + 38f), -190f), new(k * (rowX + 38f), 190f), -k * 90f).Concat(Along(far, new(k * (rowX + 78f), -210f), new(k * (rowX + 78f), 210f), -k * 90f)).ToArray());
                ParkFlats.Row(root, Assets, k > 0 ? "Flats behind north" : "Flats behind south", Along(far, new(-130f, k * (rowZ + 38f)), new(130f, k * (rowZ + 38f)), k > 0 ? 180f : 0f).ToArray());
            }
            foreach (var m in close.Concat(far)) UnityEngine.Object.DestroyImmediate(m);

            // high-rises over the ends and in the open corners
            var kept = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            int t = 0;
            foreach (var (x, z, size) in new[] { (248f, 18f, 1.05f), (292f, -54f, 1.2f), (262f, 96f, 0.95f), (228f, -128f, 1f), (300f, 170f, 1.15f), (-250f, -22f, 1.1f), (-296f, 48f, 1.2f), (-262f, -104f, 0.95f), (-230f, 132f, 1f), (-304f, -176f, 1.15f), (120f, 240f, 1f), (-110f, 250f, 1.1f), (130f, -246f, 1.1f), (-140f, -236f, 1f) })
            {
                string model = "GV_Tower" + t++ % 3;
                if (!kept.TryGetValue(model, out var look)) kept[model] = look = Coated(Towers + model + ".fbx", Assets);
                var go = Show(root, "High-rise", look.mesh, false, look.materials);
                go.transform.SetLocalPositionAndRotation(new Vector3(x, -0.4f, z), Quaternion.Euler(0f, Mathf.Atan2(-x, -z) * Mathf.Rad2Deg + Next(-14f, 14f), 0f));
                go.transform.localScale = Vector3.one * size;
            }

            // trees in the corners and along the pavements, lamps between them
            List<(string, Vector3, float, float)> trees = new(), lamps = new(), shrubs = new();
            string Tree(int i) => Flora + new[] { "StreetTree_Round", "StreetTree_Tall", "StreetTree_Umbrella" }[i % 3] + ".prefab";
            int p1 = 0;
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    foreach (var (a, b) in new[] { (66f, 46f), (75f, 41f), (72f, 55f), (62f, 60f), (80f, 64f), (81f, 50f), (54f, 66f) })
                    {
                        trees.Add((Tree(p1++), new Vector3(x * a, -0.05f, z * b), Next(0f, 360f), Next(1.05f, 1.35f)));
                        for (int k = 0; k < 4; k++) shrubs.Add((Flora + (k % 2 == 0 ? "Bush_Round" : "Bush_Flowering") + ".prefab", new Vector3(x * a + Next(-1.7f, 1.7f), -0.05f, z * b + Next(-1.7f, 1.7f)), Next(0f, 360f), Next(0.7f, 1f)));
                    }
            for (float x = -92f; x <= 92f; x += 11.5f) foreach (int z in new[] { -1, 1 }) if (Mathf.Abs(Mathf.Abs(x) - 48f) > 8f) trees.Add((Tree(p1++), new Vector3(x, -0.05f, z * (outZ + 1.6f)), Next(0f, 360f), Next(0.85f, 1.1f)));
            for (float z = -80f; z <= 80f; z += 11.5f) foreach (int x in new[] { -1, 1 }) if (Mathf.Abs(Mathf.Abs(z) - 36f) > 8f) trees.Add((Tree(p1++), new Vector3(x * (outX + 1.6f), -0.05f, z), Next(0f, 360f), Next(0.85f, 1.1f)));
            for (float x = -78f; x <= 78f; x += 26f) foreach (int z in new[] { -1, 1 }) lamps.Add((Street + "CityLampDouble.prefab", new Vector3(x, -0.05f, z * (plazaZ - 1.4f)), 0f, 1.1f));
            for (float z = -52f; z <= 52f; z += 26f) foreach (int x in new[] { -1, 1 }) lamps.Add((Street + "CityLampDouble.prefab", new Vector3(x * (plazaX - 1.4f), -0.05f, z), 90f, 1.1f));
            // stalls round the corners, the teams' buses outside their own ends
            var stalls = new Shape();
            var nobody = new GameObject("Stalls' solids").transform; // nobody drives out here
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    ParkThings.Stalls(stalls, nobody, new Vector3(x * 68f, -0.05f, z * 68f), z > 0 ? 180f : 0f, 15f, x < 0 ? Red : new Color32(34, 96, 206, 255), 5);
            UnityEngine.Object.DestroyImmediate(nobody.gameObject);
            Show(root, "Stalls", Keep(stalls.Loose("Stalls"), Assets), false, CoatBaker.Coat(true));
            foreach (int x in new[] { -1, 1 })
            {
                var bus = ParkThings.Bus(root, Assets, x < 0 ? "Red bus" : "Blue bus", 12.2f, x < 0 ? PitchKit.TeamRed : PitchKit.TeamBlue, White);
                bus.transform.SetLocalPositionAndRotation(new Vector3(x * 80f, -0.05f, x * 12f), Quaternion.identity);
            }
            Merged(root, "Trees", Assets, false, trees, 1);
            Merged(root, "Shrubs", Assets, false, shrubs, 1);
            Merged(root, "Street lamps", Assets, false, lamps);
        }

        // ---------- light ----------

        static void Light(Transform root)
        {
            // the sun is down, the sky still burns low in the west; the pitch is the brightest thing there is
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Glow(1f).Sky(SkyStyle.Dusk).OwnSun().Configure(new Vector3(42f, -30f, 0f), new Color(0.84f, 0.88f, 1f), 0.5f,
                new Color(0.55f, 0.31f, 0.24f), 0.0005f, new Color(0.06f, 0.17f, 0.4f), new Color(0.36f, 0.43f, 0.56f), new Color(0.5f, 0.46f, 0.42f), new Color(0.2f, 0.2f, 0.19f), 1f);
            // a mast in each open corner, its light across its own quarter and past the middle
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    PitchPlace.Mast(root, new Vector3(x * 55f, -0.05f, z * 41.5f), new Vector3(x * 13f, 0f, z * 9f), Lamp, 170f, 92f);
                }
        }
    }
}
