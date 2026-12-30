using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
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
    /// FOOTBALL's Map_Pitch_Street: a floodlit asphalt court in a wire cage at the bottom of an old Istanbul quarter, by night. Coloured houses climb the
    /// slopes all round, the stone tower over the blue goal, the mosque over the red one, strings of bulbs over the steps where the neighbours sit.
    /// </summary>
    public static class PitchStreet
    {
        public const string Scene = "Map_Pitch_Street";
        const string Folder = "Assets/_Game/PitchGen/Street", Assets = Folder + "/Street_Meshes.asset", Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/", Homes = "Assets/_Game/CityGen/Houses/";
        const float RowZ = 53f, RowX = 65f, Behind = 17f, Lamp = 1900f;
        static readonly Vector2 TowerAt = new(176f, 16f), MosqueAt = new(-212f, 0f);
        static readonly Color32 Bulb = new(255, 206, 128, 255), Iron = new(38, 66, 58, 255), White = new(236, 232, 222, 255);

        [MenuItem("Car Party/Maps/Football/Build Map_Pitch_Street")]
        static void Menu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(Build());
        }

        public static string Build() => PitchPlace.Scene(Scene, Folder, root =>
        {
            PitchKit.Build(root, new PitchKit.Look
            {
                assets = Assets, ground = "Asphalt", edge = "Concrete",
                floor = PitchKit.Painted("M_Street_Pitch", Color.white, Or(Folder + "/T_Street_Pitch.png", p => PitchKit.Court(p, Hex("5C5E66"), Hex("2F7F78"), Hex("D09A3E"), Hex("2F7F78"))), 1f, 0.75f, 0.4f),
                rampRed = PitchKit.Painted("M_Street_RampRed", Color.white, Or(Folder + "/T_Street_Red.png", p => PitchKit.Mural(p, Hex("C2322C"), Hex("EFE3CC"), Hex("8C8880"))), 8f, 0.6f, 0.2f),
                rampBlue = PitchKit.Painted("M_Street_RampBlue", Color.white, Or(Folder + "/T_Street_Blue.png", p => PitchKit.Mural(p, Hex("2A62C0"), Hex("EFE3CC"), Hex("8C8880"))), 8f, 0.6f, 0.2f),
                lines = Paint, glass = PitchKit.ChainLink(), glassHigh = 3.9f, net = PitchKit.Net(), steel = Iron, coping = new Color32(196, 188, 174, 255), outside = new Color32(148, 140, 128, 255),
            });
            Quarter(root);
            Corner(root);
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1300f).ClearToSky().Glow(1f).Sky(SkyStyle.Night).OwnSun().Configure(new Vector3(44f, 140f, 0f), new Color(0.78f, 0.82f, 1f), 0.5f,
                new Color(0.2f, 0.18f, 0.27f), 0.0006f, new Color(0.03f, 0.06f, 0.2f), new Color(0.3f, 0.36f, 0.54f), new Color(0.44f, 0.4f, 0.4f), new Color(0.26f, 0.23f, 0.21f), 1f);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 }) Mast(root, new Vector3(x * 50.5f, 0f, z * 36.5f), new Vector3(x * 13f, 0f, z * 8f), Lamp, 160f, 96f, 0.85f);
        });

        // how far outside the ring of the first houses
        static float Out(float x, float z) => Mathf.Max(Mathf.Abs(x) - RowX + 6f, Mathf.Abs(z) - RowZ + 6f);

        static float HillAt(float x, float z)
        {
            float d = Out(x, z);
            if (d <= 0f) return 0f;
            float y = Mathf.Min(d, 105f) * (z > 0f ? 0.3f : 0.2f) * Mathf.SmoothStep(0.5f, 1f, d / 40f);
            foreach (var (at, high) in new[] { (TowerAt, 27f), (MosqueAt, 30f) })
            {
                float r = Vector2.Distance(new Vector2(x, z), at);
                y = Mathf.Lerp(y, high, Mathf.SmoothStep(0f, 1f, 1.55f - r / 62f));
            }
            return y;
        }

        // the city's old houses with lit windows, each model in some coats of plaster
        static (Mesh mesh, Vector3 half)[] Houses(params string[] names)
        {
            Vector2Int[] plasters = { new(8, 13), new(6, 12), new(10, 13), new(13, 3) };
            var all = new List<(Mesh, Vector3)>();
            for (int n = 0; n < names.Length; n++)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Homes + names[n] + ".prefab").GetComponentInChildren<MeshFilter>().sharedMesh;
                for (int k = 0; k < 3; k++)
                {
                    var mesh = CityFacades.Split(source, names[n] + k);
                    if (k > 0)
                    {
                        // the wall's own cell: the one most of the upright faces have
                        var (v, normal, uv, tri) = CityFacades.Read(mesh);
                        var walls = mesh.GetTriangles(0);
                        var areas = new Dictionary<Vector2Int, float>();
                        for (int i = 0; i < walls.Length; i += 3)
                        {
                            if (Mathf.Abs(normal[walls[i]].y) > 0.3f) continue;
                            var cell = CityFacades.Cell(uv[walls[i]]);
                            areas.TryGetValue(cell, out float a);
                            areas[cell] = a + Vector3.Cross(v[walls[i + 1]] - v[walls[i]], v[walls[i + 2]] - v[walls[i]]).magnitude;
                        }
                        var wall = areas.OrderByDescending(a => a.Value).First().Key;
                        var other = plasters[(n + k * 2) % plasters.Length] == wall ? plasters[(n + k * 2 + 1) % plasters.Length] : plasters[(n + k * 2) % plasters.Length];
                        foreach (int i in walls.Distinct()) if (CityFacades.Cell(uv[i]) == wall) uv[i] += new Vector2(other.x - wall.x, other.y - wall.y) / 16f;
                        mesh.uv = uv;
                    }
                    var box = source.bounds;
                    all.Add((mesh, new Vector3(box.extents.x, box.max.y, box.extents.z)));
                }
            }
            return all.ToArray();
        }

        static void Quarter(Transform root)
        {
            var random = new System.Random(34);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var land = PitchKit.Painted("M_Street_Land", Hex("6E655C"), null, 8f, 0.8f, 0.6f);
            Land(root, "Slopes", Assets, land, (x, z) => HillAt(x, z) - 0.12f, 40f, 420f, 144, 30, -5f, 1f, 8);

            var front = Houses("ModaApartment", "ModaCumba", "ModaStone", "ModaShop", "ModaBlock", "ModaCafe");
            var back = Houses("ModaCumba", "ModaCafe", "ModaGardenFlats", "ModaMansion", "ModaShop");
            var rows = new Dictionary<string, List<(Mesh, Vector3, float)>>();
            var feet = new Cells();
            int n = 0;
            for (int ring = 0; ring < 4; ring++)
            {
                float z = RowZ + ring * Behind, x = RowX + ring * Behind;
                foreach (var (a, b, yaw, side) in new[]
                {
                    (new Vector2(-x + 9f, z), new Vector2(x - 9f, z), 180f, "north"), (new Vector2(-x + 9f, -z), new Vector2(x - 9f, -z), 0f, "south"),
                    (new Vector2(x, -z + 2f), new Vector2(x, z - 2f), -90f, "east"), (new Vector2(-x, -z + 2f), new Vector2(-x, z - 2f), 90f, "west"),
                })
                {
                    float length = Vector2.Distance(a, b);
                    if (!rows.TryGetValue(side + (ring < 1 ? " near" : " far"), out var row)) rows[side + (ring < 1 ? " near" : " far")] = row = new();
                    for (float at = 0f; at < length;)
                    {
                        var (mesh, half) = (ring == 0 ? front : back)[(n += random.Next(1, 4)) % (ring == 0 ? front : back).Length];
                        if (at + half.x * 2f > length + 3f) break;
                        var p = Vector2.Lerp(a, b, (at + half.x) / length);
                        // a street climbs away behind either goal, steps go up beside the middle
                        bool street = side is "east" or "west" && Mathf.Abs(p.y) < half.x + 5.5f, steps = side is "north" or "south" && Mathf.Abs(Mathf.Abs(p.x) - 30f) < half.x + 1.6f;
                        if (street || steps || Vector2.Distance(p, TowerAt) < 24f || Vector2.Distance(p, MosqueAt) < 46f) { at += 1.5f; continue; }
                        float y = HillAt(p.x, p.y) + 0.35f, turn = yaw + Next(-2f, 2f);
                        row.Add((mesh, new Vector3(p.x, y, p.y), turn));
                        feet.Box(new Vector3(p.x, y - 2.2f, p.y), new Vector3(half.x * 2f + 0.3f, 4.5f, half.z * 2f + 0.3f), n % 2 == 0 ? StonePale : Stone, Quaternion.Euler(0f, turn, 0f));
                        at += half.x * 2f + (random.Next(5) == 0 ? Next(2.5f, 4f) : Next(0.1f, 0.5f));
                    }
                }
            }
            var lit = Copy(Folder + "/M_Street_Windows.mat", AssetDatabase.GetAssetPath(Windows), new[] { ("_Warm", "FFB45E") }, ("_LitNight", 0.72f), ("_Glow", 2.6f));
            foreach (var (name, houses) in rows)
            {
                ParkFlats.Row(root, Assets, "Houses " + name, houses.ToArray());
                root.Find("Houses " + name).GetComponent<Renderer>().sharedMaterials = new[] { ParkKit.Ground, lit };
            }
            foreach (var (mesh, _) in front.Concat(back)) Object.DestroyImmediate(mesh);

            // the lane round the court, its walks, the streets behind the goals, the steps up the slopes
            Cells g = new(), lines = new();
            // the walks lie a little under the court, which covers its own part of them
            g.Rect(Slabs, -0.04f, -54f, 54f, -39.5f, 39.5f);
            foreach (int k in new[] { -1, 1 })
            {
                g.Rect(Asphalt, 0f, -60f, 60f, Mathf.Min(k * 39.5f, k * 47f), Mathf.Max(k * 39.5f, k * 47f));
                g.Rect(Asphalt, 0f, Mathf.Min(k * 54f, k * 60f), Mathf.Max(k * 54f, k * 60f), -47f, 47f);
                g.Box(new Vector3(0f, 0.03f, k * 39.5f), new Vector3(108.3f, 0.2f, 0.32f), Kerb);
                g.Box(new Vector3(k * 54f, 0.03f, 0f), new Vector3(0.32f, 0.2f, 79f), Kerb);
                for (int i = 0; i < 26; i++)
                {
                    float x0 = k * (59f + i * 3f), x1 = k * (62f + i * 3f), y0 = HillAt(x0, 0f) + 0.06f, y1 = HillAt(x1, 0f) + 0.06f;
                    var p = new[] { new Vector3(x0, y0, -4.2f), new Vector3(x0, y0, 4.2f), new Vector3(x1, y1, 4.2f), new Vector3(x1, y1, -4.2f) };
                    g.Face(Asphalt, k > 0 ? p : p.Reverse().ToArray());
                }
                foreach (int x in new[] { -30, 30 })
                    for (int i = 0; i < 44; i++)
                    {
                        float z = k * (47.4f + i * 0.9f);
                        g.Box(new Vector3(x, HillAt(x, z) - 0.2f, z), new Vector3(2.6f, 0.9f, 0.9f), StonePale);
                    }
            }
            Show(root, "Lanes", Keep(g.Loose("Lanes"), Assets), false, ParkKit.Ground);
            Show(root, "House feet", Keep(feet.Loose("HouseFeet"), Assets), false, ParkKit.Ground);

            var old = new Shape();
            ParkIstanbul.Tower(old, new Vector3(TowerAt.x, 26.4f, TowerAt.y));
            Show(root, "Stone tower", Keep(old.Loose("StoneTower"), Assets), false, CoatBaker.Coat(true));
            var holy = new Shape();
            ParkIstanbul.Mosque(holy, Vector3.zero);
            var mosque = Show(root, "Mosque", Keep(holy.Loose("Mosque"), Assets), false, CoatBaker.Coat(true));
            mosque.transform.SetLocalPositionAndRotation(new Vector3(MosqueAt.x, 29.6f, MosqueAt.y), Quaternion.Euler(0f, 90f, 0f));
        }

        // the steps with the neighbours, bulbs over them, tea and corn at the corners, trees, lamps
        static void Corner(Transform root)
        {
            var random = new System.Random(9);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            Material seat = PitchStands.Seats("SeatStone", new Color(0.5f, 0.47f, 0.43f), new Color(0.6f, 0.56f, 0.5f));
            Color r = new(0.84f, 0.14f, 0.12f), b = new(0.12f, 0.32f, 0.8f), cream = new(0.92f, 0.88f, 0.78f), ink = new(0.18f, 0.18f, 0.22f), mustard = new(0.86f, 0.62f, 0.2f), green = new(0.22f, 0.46f, 0.36f);
            Material red = PitchStands.Fans("StreetFansRed", 0.3f, r, r, cream, ink, mustard), blue = PitchStands.Fans("StreetFansBlue", 0.3f, b, b, cream, ink, green);
            var s = new Shape();
            var nobody = new GameObject("Stalls' solids").transform;
            foreach (int z in new[] { -1, 1 })
            {
                foreach (int k in new[] { -1, 1 })
                {
                    float from = k * z < 0 ? -27f : 1.5f, to = from + 25.5f;
                    var line = PitchStands.Along(t => new Vector2(Mathf.Lerp(from, to, t) * z, z * 32.6f), 25.5f);
                    PitchStands.Show(root, $"Steps {(k < 0 ? "red" : "blue")} {(z < 0 ? "south" : "north")}", Assets, k < 0 ? red : blue, 23 + k + z * 3, (line, PitchStands.Tier(6, 0.45f, 0.85f, 3.1f, 0.62f, seat), true));
                }
                // bulbs on sagging lines from post to post
                for (int i = 0; i < 6; i++)
                {
                    Vector3 a = new(-36f + i * 12f, 9.2f, z * 38.4f), c = a + Vector3.right * 12f;
                    foreach (var post in i == 5 ? new[] { a, c } : new[] { a }) s.Bar(new Vector3(post.x, 0f, post.z), post, 0.09f, 0.07f, Iron, 7);
                    Vector3 last = a;
                    for (int q = 1; q <= 12; q++)
                    {
                        float t = q / 12f;
                        var at = Vector3.Lerp(a, c, t) + Vector3.down * 1.3f * 4f * t * (1f - t);
                        s.Bar(last, at, 0.022f, 0.022f, Coal, 3);
                        if (q < 12) s.Turned(at + Vector3.down * 0.32f, Quaternion.identity, 6, 0.5f, 3f, (0f, 0f, Bulb), (0.12f, 0.12f, Bulb), (0.05f, 0.3f, Bulb), (0f, 0.32f, Bulb));
                        last = at;
                    }
                }
            }
            ParkThings.Stalls(s, nobody, new Vector3(-44f, 0.02f, 37.4f), 180f, 7f, new Color32(196, 52, 44, 255), 2);
            ParkThings.Stalls(s, nobody, new Vector3(44f, 0.02f, -37.4f), 0f, 7f, new Color32(40, 104, 172, 255), 2);
            Object.DestroyImmediate(nobody.gameObject);
            // tables with stools and glasses of tea beside them
            foreach (var (x0, z0) in new[] { (-44f, 33.6f), (44f, -33.6f), (-38f, 41.8f), (38f, -41.8f) })
                for (int i = 0; i < 3; i++)
                {
                    var at = new Vector3(x0 + (i - 1) * 2.6f, 0.02f, z0 + Next(-0.4f, 0.4f));
                    s.Bar(at, at + Vector3.up * 0.7f, 0.06f, 0.06f, Coal, 6);
                    s.Disc(at + Vector3.up * 0.74f, 0.5f, White);
                    for (int q = 0; q < 4; q++)
                    {
                        var d = Quaternion.Euler(0f, q * 90f + i * 25f, 0f) * Vector3.forward;
                        s.Box(at + d * 0.95f + Vector3.up * 0.22f, new Vector3(0.36f, 0.44f, 0.36f), q % 2 == 0 ? new Color32(150, 96, 52, 255) : new Color32(176, 60, 48, 255), Quaternion.Euler(0f, q * 90f + i * 25f, 0f));
                    }
                }
            // washing across the gaps between the first houses
            Color32[] cloths = { White, new(204, 74, 62, 255), new(82, 132, 190, 255), new(232, 184, 88, 255), new(120, 168, 132, 255), White };
            foreach (var (x, z) in new[] { (-30f, 47.6f), (30f, 47.6f), (-30f, -47.6f), (30f, -47.6f) })
                foreach (float y in new[] { 5.2f, 7.6f })
                {
                    Vector3 a = new(x - 3f, y, z), c = new(x + 3f, y + 0.2f, z);
                    s.Bar(a, c, 0.02f, 0.02f, White, 3);
                    for (float q = 0.5f; q < 5.4f; q += 0.95f) s.Box(Vector3.Lerp(a, c, q / 6f) + Vector3.down * 0.45f, new Vector3(Next(0.5f, 0.8f), Next(0.7f, 1f), 0.04f), cloths[random.Next(cloths.Length)], Quaternion.Euler(Next(-6f, 6f), Next(-8f, 8f), 0f), 0.1f);
                }
            Show(root, "Corner life", Keep(s.Loose("CornerLife"), Assets), false, CoatBaker.Coat(true));

            List<(string, Vector3, float, float)> trees = new(), lamps = new();
            foreach (int k in new[] { -1, 1 })
            {
                foreach (float x in new[] { -52f, -34f, 34f, 52f }) trees.Add((Flora + "StreetTree_" + (x * k > 0f ? "Round" : "Umbrella") + ".prefab", new Vector3(x, 0f, k * (Mathf.Abs(x) > 40f ? 30f : 41.6f)), Next(0f, 360f), Next(0.8f, 1f)));
                foreach (float x in new[] { -18f, 18f }) lamps.Add((Street + "CityLamp.prefab", new Vector3(x, 0.02f, k * 40.4f), k > 0 ? 0f : 180f, 1.1f));
                foreach (float z in new[] { -22f, 22f }) lamps.Add((Street + "CityLamp.prefab", new Vector3(k * 53f, 0.02f, z), k * 90f, 1.1f));
                for (int i = 0; i < 6; i++) lamps.Add((Street + "CityLamp.prefab", new Vector3(k * (68f + i * 13f), HillAt(68f + i * 13f, 5.2f), i % 2 == 0 ? 4.8f : -4.8f), i % 2 == 0 ? 180f : 0f, 1f));
                foreach (float x in new[] { -46f, 0f, 46f }) lamps.Add((Street + "CityPlanter.prefab", new Vector3(x, 0.02f, k * 38.6f), 0f, 1f));
                lamps.Add((Street + "CityBin.prefab", new Vector3(k * 29f, 0.02f, k * 38.4f), 0f, 1f));
            }
            Merged(root, "Street trees", Assets, true, trees, 1);
            Merged(root, "Lamps", Assets, false, lamps);
        }
    }
}
