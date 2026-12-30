using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the streets about the mall, the hill with the mosque and the stone tower, the towers of the new town far behind
    public static partial class ParkIstanbul
    {
        const string Towers = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/";
        static readonly Vector3 MosqueAt = new(20f, 0f, -262f), TowerAt = new(92f, 0f, -236f);
        static readonly Color32 Limestone = new(216, 206, 186, 255), LimeShade = new(186, 174, 152, 255), Lead = new(112, 128, 138, 255), LeadPale = new(134, 150, 158, 255), Gold = new(232, 186, 74, 255);

        // rows of houses (x, z of their ends), all looking at the lot; the street behind the first ones is only guessed at
        static readonly (Vector2 from, Vector2 to, float yaw)[] Rows =
        {
            (new(-56f, -76f), new(-56f, 84f), -90f), (new(-86f, -84f), new(-86f, 96f), -90f), (new(-116f, -70f), new(-116f, 80f), -90f),
            (new(-104f, -127f), new(4f, -127f), 180f), (new(38f, -130f), new(150f, -130f), 180f), (new(-112f, -156f), new(0f, -156f), 180f), (new(42f, -159f), new(160f, -159f), 180f), (new(-96f, -186f), new(-16f, -186f), 180f), (new(52f, -188f), new(150f, -188f), 180f),
            (new(111f, -84f), new(111f, 128f), 90f), (new(140f, -92f), new(140f, 130f), 90f), (new(170f, -80f), new(170f, 120f), 90f),
        };
        static readonly string[] Models = { "ModaApartment", "ModaCumba", "ModaShop", "ModaStone", "ModaCafe", "ModaBlock", "ModaCumba", "ModaGardenFlats", "ModaShop", "ModaStone", "ModaMansion", "ModaApartment", "ModaCafe" };

        static void Town(Transform root, TrackBuildResult road)
        {
            var samples = road.samples;
            Cells strips = new(), lines = new(), feet = new(), walks = new();
            // the road's own middle is the land's
            var street = new GameObject("Street").transform;
            street.SetParent(root, false);
            street.localPosition = Middle;
            foreach (int k in new[] { -1, 1 })
            {
                float a = RoadHalf - 0.1f, b = a + 0.32f, c = a + 3.4f;
                ParkRoad.Extrude(strips, samples, k > 0 ? new[] { (a, 0f), (a, 0.15f), (b, 0.17f), (c, 0.17f), (c, -0.8f) } : new[] { (-c, -0.8f), (-c, 0.17f), (-b, 0.17f), (-a, 0.15f), (-a, 0f) }, k > 0 ? new[] { Kerb, Kerb, Paving, Kerb } : new[] { Kerb, Paving, Kerb, Kerb });
                ParkRoad.Line(lines, samples, k * (RoadHalf - 0.4f), 0.14f, White);
                ParkRoad.Line(lines, samples, k * 3.4f, 0.13f, White, new Vector2(2.4f, 7f));
                ParkRoad.Line(lines, samples, k * 0.14f, 0.12f, Yellow);
            }
            // the walk round the lot and the mall, a back lane to the west
            walks.Flat(Paving, 0.02f, new(X0 - 8f, Z0 - 9f), new(X0 - 8f, 82f), new(X0 - 0.3f, 82f), new(X0 - 0.3f, Z0 - 9f));
            walks.Rect(Paving, 0.021f, X0 - 0.3f, X1 + 0.3f, Z0 - 9f, Z0 - 0.3f);
            walks.Rect(Paving, 0.021f, X1 + 0.3f, 76f, Z0 - 2f, 82f);
            walks.Rect(Asphalt, 0.03f, -43.4f, -36f, -92f, 96f);
            foreach (float x in new[] { -43.6f, -35.8f }) walks.Box(new Vector3(x, 0.06f, 2f), new Vector3(0.34f, 0.26f, 188f), Kerb);
            Show(street, "Road strips", Keep(strips.Loose("RoadStrips"), Assets), false, ParkKit.Ground);
            Show(street, "Road lines", Keep(lines.Loose("RoadLines"), Assets), false, Paint);
            Show(root, "Walks", Keep(walks.Loose("Walks"), Assets), false, ParkKit.Ground);
            ParkRoad.Traffic(street, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 1.9f, speed = 11f, cars = 6 }, new ParkTraffic.Lane { offset = 5f, speed = 9f, cars = 5 }, new ParkTraffic.Lane { offset = -1.9f, speed = -11f, cars = 6 }, new ParkTraffic.Lane { offset = -5f, speed = -9f, cars = 5 });

            var land = road.terrain;
            float High(float x, float z) => land.SampleHeight(root.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.position.y;
            var random = new System.Random(21);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var boxes = Models.Distinct().ToDictionary(m => m, m =>
            {
                var b = new Bounds();
                foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>(Homes + m + ".prefab").GetComponentsInChildren<Renderer>()) if (b.size == Vector3.zero) b = r.bounds; else b.Encapsulate(r.bounds);
                return b;
            });
            int n = 0;
            foreach (var (from, to, yaw) in Rows)
            {
                float length = Vector2.Distance(from, to);
                for (float at = 0f; at <= length;)
                {
                    var model = Models[n++ % Models.Length];
                    var box = boxes[model];
                    var p = Vector2.Lerp(from, to, at / length);
                    var turn = Quaternion.Euler(0f, yaw + Next(-2f, 2f), 0f);
                    at += box.size.x + (random.Next(4) == 0 ? Next(5f, 9f) : Next(1f, 2.6f));
                    float top = float.MinValue, foot = float.MaxValue;
                    foreach (float a in new[] { box.min.x, 0f, box.max.x })
                        foreach (float b in new[] { box.min.z, 0f, box.max.z })
                        {
                            var q = turn * new Vector3(a, 0f, b);
                            float h = High(p.x + q.x, p.y + q.z);
                            (top, foot) = (Mathf.Max(top, h), Mathf.Min(foot, h));
                        }
                    float y = Mathf.Lerp(foot, top, 0.7f) + 0.12f;
                    Prop(root, Homes + model + ".prefab", new Vector3(p.x, y, p.y), turn.eulerAngles.y);
                    feet.Box(new Vector3(p.x, (y + foot) * 0.5f - 0.4f, p.y) + turn * new Vector3(box.center.x, 0f, box.center.z), new Vector3(box.size.x + 0.5f, y - foot + 0.84f, box.size.z + 0.5f), n % 2 == 0 ? StonePale : Stone, turn);
                }
            }
            Show(root, "House feet", Keep(feet.Loose("HouseFeet"), Assets), false, ParkKit.Ground);

            var s = new Shape();
            Mosque(s, new Vector3(MosqueAt.x, High(MosqueAt.x, MosqueAt.z) - 0.3f, MosqueAt.z));
            Tower(s, new Vector3(TowerAt.x, High(TowerAt.x, TowerAt.z) - 0.5f, TowerAt.z));
            Show(root, "Old town", Keep(s.Loose("OldTown"), Assets), false, CoatBaker.Coat(true));
            // the new town, a good way off to the north and east
            var kept = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            foreach (var (model, x, z, yaw, size) in new[]
            {
                ("GV_Tower0", 250f, 190f, 200f, 1f), ("GV_Tower1", 300f, 120f, 240f, 1f), ("GV_Tower2", 268f, 40f, 260f, 0.9f), ("GV_Tower1", 210f, 262f, 190f, 0.9f), ("GV_Tower2", 40f, 300f, 180f, 1.1f), ("GV_Tower0", -40f, 280f, 170f, 0.95f), ("GV_Tower1", -120f, 250f, 160f, 0.85f),
                ("GV_Block0", 212f, 150f, 250f, 1f), ("GV_Block1", 226f, 88f, 262f, 1f), ("GV_Block0", 160f, 232f, 200f, 1f), ("GV_Block1", 4f, 246f, 180f, 1f), ("GV_Block0", 84f, 270f, 186f, 1f), ("GV_Block1", -84f, 222f, 170f, 1f),
            })
            {
                if (!kept.TryGetValue(model, out var look)) kept[model] = look = Coated(Towers + model + ".fbx", Assets);
                var go = Show(root, "High-rise", look.mesh, false, look.materials);
                go.transform.SetLocalPositionAndRotation(new Vector3(x, High(x, z) - 1f, z), Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = Vector3.one * size;
            }

            // planes along the walks, lamps along the street
            List<(string, Vector3, float, float)> trees = new(), lamps = new(), shrubs = new();
            string Tree(int i) => Flora + new[] { "StreetTree_Round", "StreetTree_Tall", "StreetTree_Round", "StreetTree_Umbrella" }[i % 4] + ".prefab";
            string Bush(int i) => Flora + new[] { "Bush_Round", "Bush_Flowering", "Bush_Wide" }[i % 3] + ".prefab";
            for (int i = 0; i < 13; i++) trees.Add((Tree(i), new Vector3(-31.4f, 0f, -72f + i * 11.6f), Next(0f, 360f), Next(0.95f, 1.2f)));
            for (int i = 0; i < 8; i++) trees.Add((Tree(i + 1), new Vector3(-20f + i * 11.6f, 0f, -76.4f), Next(0f, 360f), Next(0.9f, 1.15f)));
            for (int i = 0; i < 12; i++) if (i is not 4 and not 5) trees.Add((Tree(i + 2), new Vector3(73.4f, 0f, -58f + i * 11f), Next(0f, 360f), Next(0.9f, 1.1f)));
            for (int i = 0; i < 38; i++) shrubs.Add((Bush(i), new Vector3(X0 - 1.6f, 0f, Z0 + 1f + i * 2.4f), Next(0f, 360f), Next(0.7f, 1f)));
            for (int i = 0; i < 36; i++) shrubs.Add((Bush(i + 1), new Vector3(X0 + 1.4f + i * 2.5f, 0f, Z0 - 1.7f), Next(0f, 360f), Next(0.7f, 1f)));
            float next = 20f;
            foreach (var p in samples)
            {
                var at = p.position + Middle; // the road is the land's
                if (p.distance < next || at.z > 230f || at.x < -200f) continue;
                next = p.distance + 24f;
                foreach (int k in new[] { -1, 1 })
                {
                    var foot = at + p.right * (k * (RoadHalf + 0.9f)) + p.up * 0.16f;
                    if (k > 0 && Mathf.Abs(foot.z + 11f) < 7f || k < 0 && Mathf.Abs(foot.z + 11f) < 7f && foot.x < 86f) continue;
                    lamps.Add((StreetProps + "CityLamp.prefab", foot, Quaternion.LookRotation(-p.right * k).eulerAngles.y, 1f));
                }
            }
            Merged(root, "Street trees", Assets, true, trees, 1);
            Merged(root, "Street shrubs", Assets, false, shrubs, 1);
            Merged(root, "Street lamps", Assets, false, lamps);
        }

        // a great dome on half domes, a court before it, four minarets; its door to the lot
        public static void Mosque(Shape s, Vector3 at)
        {
            void Dome(Vector3 foot, float r, float drum, Color32 roof)
            {
                var line = new List<(float, float, Color32)> { (r * 1.04f, 0f, Limestone), (r * 1.04f, drum, LimeShade), (r * 1.1f, drum + 0.3f, roof) };
                for (int i = 1; i <= 8; i++) line.Add((r * Mathf.Cos(i * Mathf.PI / 16f), drum + 0.3f + r * 0.92f * Mathf.Sin(i * Mathf.PI / 16f), roof));
                s.Turned(foot, Quaternion.identity, r > 6f ? 28 : 16, 0.4f, line.ToArray());
                float top = drum + 0.3f + r * 0.92f;
                s.Turned(foot + Vector3.up * (top - 0.1f), Quaternion.identity, 8, 0.7f, (0.12f + r * 0.02f, 0f, Gold), (r * 0.05f, r * 0.07f, Gold), (0.05f, r * 0.16f, Gold), (0f, r * 0.34f, Gold));
                if (drum < 2f) return;
                int n = r > 6f ? 24 : 10;
                for (int i = 0; i < n; i++)
                {
                    var turn = Quaternion.Euler(0f, i * 360f / n, 0f);
                    s.Box(foot + turn * new Vector3(0f, drum * 0.5f, r * 1.04f), new Vector3(r * 0.12f, drum * 0.62f, 0.12f), Glass, turn, 0.8f);
                }
            }
            s.Box(at + Vector3.up * 1f, new Vector3(56f, 2.6f, 52f), LimeShade, null, 0.2f);
            s.Box(at + new Vector3(0f, 9f, -6f), new Vector3(34f, 14f, 34f), Limestone, null, 0.2f);
            s.Box(at + new Vector3(0f, 16.2f, -6f), new Vector3(35f, 0.7f, 35f), LimeShade, null, 0.2f);
            s.Box(at + new Vector3(0f, 19f, -6f), new Vector3(24f, 6f, 24f), Limestone, null, 0.2f);
            // the walls' windows in three rows
            for (int q = 0; q < 4; q++)
            {
                var turn = Quaternion.Euler(0f, q * 90f, 0f);
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 7; i++)
                    {
                        var p = at + new Vector3(0f, 0f, -6f) + turn * new Vector3(-13.5f + i * 4.5f, 4.6f + row * 4.2f, 17f);
                        s.Box(p, new Vector3(1.9f, 2.9f, 0.16f), LimeShade, turn, 0.2f);
                        s.Box(p, new Vector3(1.4f, 2.4f, 0.24f), Glass, turn, 0.8f);
                    }
            }
            Dome(at + new Vector3(0f, 21.8f, -6f), 11.4f, 4.2f, Lead);
            foreach (var (x, z) in new[] { (0f, 12.4f), (0f, -12.4f), (12.4f, 0f), (-12.4f, 0f) }) Dome(at + new Vector3(x, 15.8f, z - 6f), 7f, 1.6f, LeadPale);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Dome(at + new Vector3(a * 13f, 16.2f, b * 13f - 6f), 3.4f, 2.4f, Lead);
            // the court: an arcade under small domes
            for (int i = 0; i < 7; i++)
                foreach (float z in new[] { 14f, 24f })
                {
                    if (z < 20f && i is > 0 and < 6) continue;
                    s.Box(at + new Vector3(-18f + i * 6f, 5.2f, z), new Vector3(5.6f, 6.4f, 4.6f), Limestone, null, 0.2f);
                    s.Box(at + new Vector3(-18f + i * 6f, 4.4f, z + 2.3f), new Vector3(3f, 4.4f, 0.16f), new Color32(70, 62, 54, 255), null, 0.2f);
                    Dome(at + new Vector3(-18f + i * 6f, 8.3f, z), 2.3f, 0.5f, Lead);
                }
            foreach (int a in new[] { -1, 1 })
                foreach (float z in new[] { 13f, -25f })
                {
                    var foot = at + new Vector3(a * 20f, 2f, z);
                    s.Box(foot + Vector3.up * 5f, new Vector3(4.4f, 10f, 4.4f), Limestone, null, 0.2f);
                    s.Turned(foot, Quaternion.identity, 14, 0.25f, (2.1f, 10f, Limestone), (1.55f, 13f, Limestone), (1.45f, 28f, LimeShade), (2.4f, 29.4f, LimeShade), (2.4f, 30.6f, Limestone), (1.3f, 30.6f, Limestone), (1.24f, 41f, LimeShade), (2.1f, 42.2f, LimeShade), (2.1f, 43.4f, Limestone),
                        (1.1f, 43.4f, Limestone), (1.06f, 50f, LimeShade), (1.3f, 50.2f, Lead), (0.1f, 60f, Gold), (0f, 63f, Gold));
                }
        }

        // the round stone tower with its cone
        public static void Tower(Shape s, Vector3 at)
        {
            Color32 stone = new(190, 170, 138, 255), dark = new(150, 132, 104, 255), slate = new(84, 100, 116, 255);
            s.Turned(at, Quaternion.identity, 24, 0.15f, (9.4f, 0f, dark), (8.8f, 4f, stone), (8.3f, 32f, dark), (8.9f, 32.8f, stone), (8.9f, 37.5f, dark), (9.8f, 38.3f, dark), (9.8f, 39.6f, stone), (7.6f, 39.6f, stone), (7.6f, 45f, dark), (8.8f, 45.4f, slate), (0.3f, 60f, Gold), (0f, 64f, Gold));
            for (int row = 0; row < 7; row++)
                for (int i = 0; i < (row < 5 ? 8 : 14); i++)
                {
                    int n = row < 5 ? 8 : 14;
                    var turn = Quaternion.Euler(0f, (i + row * 0.5f) * 360f / n, 0f);
                    float y = row < 5 ? 7f + row * 5.2f : row == 5 ? 35.2f : 42.2f, r = row < 5 ? 8.75f - row * 0.1f : row == 5 ? 8.9f : 7.6f;
                    s.Box(at + turn * new Vector3(0f, y, r), new Vector3(row < 5 ? 1f : 1.7f, row < 5 ? 1.8f : 2.8f, 0.2f), Glass, turn, 0.8f);
                }
        }
    }
}
