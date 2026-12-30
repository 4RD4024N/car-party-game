using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // behind the quay's wall: the pier house the tractors come out of, the wooden horse, the clock tower, the town up the hill; across the water the castle and the bridge
    public static partial class ParkCanakkale
    {
        const string Homes = "Assets/_Game/CityGen/Houses/", Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/";

        // two storeys round a tall middle with the portal, in the manner of the old ferry houses: arches, tile bands, broad eaves
        static void PierHouse(Transform root, Transform solid)
        {
            const float wing = 22f, mid = 8.4f, half = 8f, low = 7.4f, high = 11.4f;
            Vector2Int glass = CityFacades.GlassCell, wall = C(14, 3), trim = C(15, 15), tile = C(1, 13), roof = C(13, 3);
            var d = new CityHouseKit.Draft();
            foreach (float yaw in new[] { 0f, 180f })
            {
                d.On(yaw, half);
                foreach (int k in new[] { -1, 1 })
                {
                    float a = Mathf.Min(k * mid, k * wing), b = Mathf.Max(k * mid, k * wing);
                    d.Pane(a, b, 0f, low, 0f, wall);
                    d.Box(a, b, 0f, 0.75f, 0f, 0.16f, StonePale);
                    d.Box(a, b, 3.72f, 3.98f, 0f, 0.18f, trim);
                    d.Box(a, b, 4f, 4.42f, 0f, 0.07f, tile);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = Mathf.Lerp(a, b, (i + 0.5f) / 4f);
                        // tall arched windows below, pairs above
                        d.Arch(x, 2.16f, 0.98f, 2.32f, 0.07f, trim);
                        d.Arch(x, 1.8f, 1.1f, 2.32f, 0.1f, glass);
                        d.Box(x - 1.15f, x + 1.15f, 0.82f, 0.98f, 0f, 0.24f, trim);
                        foreach (float o in new[] { -0.55f, 0.55f }) d.Window(x + o, 4.95f, 0.8f, 1.5f, trim);
                    }
                }
                // the middle, round the portal
                float side = 4.6f, top = 5.3f;
                foreach (int k in new[] { -1, 1 }) d.Pane(Mathf.Min(k * side, k * mid), Mathf.Max(k * side, k * mid), 0f, top, 0f, wall);
                d.Pane(-mid, mid, top, high, 0f, wall);
                foreach (int k in new[] { -1, 1 })
                {
                    d.Box(k * 4.95f - 0.35f, k * 4.95f + 0.35f, 0f, top, 0f, 0.22f, StonePale);
                    d.Box(k * (mid - 0.35f) - 0.4f, k * (mid - 0.35f) + 0.4f, 0f, high - 0.5f, 0f, 0.2f, StonePale);
                    d.Arch(k * 6.6f, 1.1f, 1.4f, 3f, 0.06f, tile);
                }
                d.Box(-5.3f, 5.3f, top, top + 0.55f, 0f, 0.3f, StonePale);
                d.Box(-mid, mid, 6.02f, 6.5f, 0f, 0.08f, tile);
                for (int i = 0; i < 5; i++)
                {
                    float x = -5.2f + i * 2.6f;
                    d.Arch(x, 1.7f, 7.95f, 9.3f, 0.07f, trim);
                    d.Arch(x, 1.36f, 8.06f, 9.3f, 0.1f, glass);
                }
            }
            foreach (int k in new[] { -1, 1 })
            {
                d.On(k * 90f, wing);
                d.Pane(-half, half, 0f, low, 0f, wall);
                d.Box(-half, half, 0f, 0.75f, 0f, 0.16f, StonePale);
                d.Box(-half, half, 4f, 4.42f, 0f, 0.07f, tile);
                foreach (float x in new[] { -4.6f, 0f, 4.6f })
                {
                    d.Arch(x, 2.16f, 0.98f, 2.32f, 0.07f, trim);
                    d.Arch(x, 1.8f, 1.1f, 2.32f, 0.1f, glass);
                    d.Window(x, 4.95f, 1.2f, 1.5f, trim);
                }
                d.On(k * 90f, mid);
                d.Pane(-half, half, low - 0.2f, high, 0f, wall);
            }
            d.Free();
            foreach (int k in new[] { -1, 1 }) d.Hip(k > 0 ? mid - 0.1f : -wing - 1.1f, k > 0 ? wing + 1.1f : -mid + 0.1f, -half - 1.1f, half + 1.1f, low, low + 2.5f, roof, 7f);
            d.Hip(-mid - 1.3f, mid + 1.3f, -half - 1.3f, half + 1.3f, high, high + 3.3f, roof, 7.6f);
            var whole = d.Loose("PierHouse");
            var split = CityFacades.Split(whole, "PierHouse");
            Object.DestroyImmediate(whole);
            var house = Show(root, "Pier house", Keep(split, Assets), true, ParkKit.Ground, Windows);
            // its front in the wall's line, looking at the water
            house.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, Wall + 0.25f + half), Quaternion.Euler(0f, 180f, 0f));
            foreach (int k in new[] { -1, 1 }) Solid(solid, "Pier house", new Vector3(k * 13.5f, 5f, Wall + 0.25f + half), new Vector3(17.8f, 10f, half * 2f), Surface("Stone"));

            var s = new Shape();
            float z = Wall - 0.05f;
            // the way through: a dark hall with its lamps, the tractors waiting at its far end
            Color32 hall = new(58, 62, 70, 255), floor = new(44, 46, 52, 255);
            float back = Wall + 0.25f + half * 2f - 0.3f;
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 4.7f, 2.65f, (Wall + 0.3f + back) * 0.5f), new Vector3(0.2f, 5.3f, back - Wall - 0.3f), hall, null, 0.2f);
                s.Box(new Vector3(k * 4.58f, 0.5f, (Wall + 0.3f + back) * 0.5f), new Vector3(0.1f, 0.3f, back - Wall - 0.3f), Amber, null, 0.2f);
                for (int i = 0; i < 3; i++) s.Box(new Vector3(k * 2.6f, 5.2f, Wall + 3f + i * 4.6f), new Vector3(0.24f, 0.08f, 2.2f), Warm, null, 0.4f, 2.2f);
            }
            s.Box(new Vector3(0f, 5.36f, (Wall + 0.3f + back) * 0.5f), new Vector3(9.6f, 0.16f, back - Wall - 0.3f), hall, null, 0.2f);
            s.Box(new Vector3(0f, 2.65f, back), new Vector3(9.6f, 5.3f, 0.2f), Coal, null, 0.2f);
            s.Box(new Vector3(0f, -0.04f, (Wall + 0.2f + back) * 0.5f), new Vector3(9.2f, 0.1f, back - Wall - 0.2f), floor, null, 0.2f);
            // lanterns either side of the portal, flags on the roof
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(k * 4.95f, 4.5f, z - 0.35f), new Vector3(0.3f, 0.46f, 0.3f), Warm, null, 0.4f, 2.4f);
                s.Box(new Vector3(k * 4.95f, 4.78f, z - 0.35f), new Vector3(0.42f, 0.1f, 0.42f), Coal);
                s.Bar(new Vector3(k * 6.4f, 11.6f, Wall + 1f), new Vector3(k * 6.4f, 17.4f, Wall + 1f), 0.09f, 0.06f, Snow, 6);
                s.Box(new Vector3(k * 6.4f + 1.35f, 16.4f, Wall + 1f), new Vector3(2.6f, 1.7f, 0.05f), new Color32(200, 24, 34, 255), Quaternion.Euler(0f, 7f, 0f), 0.15f);
            }
            Horse(s, new Vector3(-54f, 0f, 60f));
            Clock(s, new Vector3(46f, 0f, 59f));
            Show(root, "Landmarks", Keep(s.Loose("Landmarks"), Assets), true, CoatBaker.Coat(true));
        }

        // the wooden horse of the waterfront, 12 m high, on its plinth
        static void Horse(Shape s, Vector3 at)
        {
            Color32 wood = new(140, 92, 52, 255), pale = new(172, 120, 72, 255), dark = new(92, 58, 34, 255), stone = new(190, 180, 162, 255);
            var random = new System.Random(3);
            // planks laid over a form: each one its own tone
            void Planks(Vector3 middle, Vector3 size, Quaternion turn, float board)
            {
                int n = Mathf.Max(2, Mathf.RoundToInt(size.y / board));
                for (int i = 0; i < n; i++)
                {
                    float y = -size.y * 0.5f + (i + 0.5f) * size.y / n, bulge = 1f + 0.14f * Mathf.Sin((i + 0.5f) / n * Mathf.PI);
                    s.Box(at + middle + turn * new Vector3(0f, y, 0f), new Vector3(size.x * bulge, size.y / n - 0.05f, size.z * (1f + (float)random.NextDouble() * 0.015f)), (i + random.Next(2)) % 3 == 0 ? pale : wood, turn, 0.2f);
                }
            }
            s.Box(at + Vector3.up * 0.45f, new Vector3(6f, 0.9f, 10f), stone, null, 0.2f);
            s.Box(at + Vector3.up * 1f, new Vector3(5.2f, 0.3f, 9.2f), Cream, null, 0.2f);
            foreach (int k in new[] { -1, 1 })
                foreach (float z in new[] { -2.7f, 2.3f })
                {
                    Planks(new Vector3(k * 1.05f, 3f, z), new Vector3(0.95f, 3.9f, 1.05f), Quaternion.Euler(z < 0f ? -5f : 5f, 0f, k * 3f), 0.5f);
                    s.Box(at + new Vector3(k * 1.12f, 1.3f, z + (z < 0f ? 0.2f : -0.2f)), new Vector3(1.15f, 0.36f, 1.3f), dark);
                }
            Planks(new Vector3(0f, 6f, -0.2f), new Vector3(2.7f, 2.9f, 6.6f), Quaternion.identity, 0.42f);
            // toward the water: neck, head, ears, mane
            var neck = Quaternion.Euler(-34f, 0f, 0f);
            Planks(new Vector3(0f, 8.7f, -3.5f), new Vector3(1.5f, 4.4f, 1.9f), neck, 0.44f);
            Planks(new Vector3(0f, 10.5f, -5.6f), new Vector3(1.15f, 1.35f, 3f), Quaternion.Euler(24f, 0f, 0f), 0.4f);
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(at + new Vector3(k * 0.36f, 11.75f, -4.6f), new Vector3(0.26f, 0.9f, 0.34f), dark, Quaternion.Euler(-12f, 0f, k * -8f), 0.2f, 0f, 0.7f);
                s.Box(at + new Vector3(k * 0.62f, 10.9f, -5.3f), new Vector3(0.08f, 0.26f, 0.36f), Coal, Quaternion.Euler(24f, 0f, 0f), 0.7f);
            }
            for (int i = 0; i < 9; i++) s.Box(at + new Vector3(0f, 7.7f + i * 0.46f, -1.75f - i * 0.3f), new Vector3(0.34f, 0.5f, 0.8f), dark, neck, 0.15f);
            for (int i = 0; i < 6; i++) s.Box(at + new Vector3(0f, 6.7f - i * 0.6f, 3.4f + Mathf.Sin(i * 0.5f) * 0.6f), new Vector3(0.5f - i * 0.04f, 0.7f, 0.5f), dark, Quaternion.Euler(-14f + i * 5f, 0f, 0f), 0.15f);
            // the hatch in its flank
            s.Box(at + new Vector3(0f, 7.6f, 0.4f), new Vector3(1.6f, 0.5f, 2f), pale, null, 0.2f);
        }

        // five storeys of cut stone, a dial to each side
        static void Clock(Shape s, Vector3 at)
        {
            Color32 stone = new(214, 192, 150, 255), shade = new(182, 158, 118, 255);
            float y = 0f;
            for (int i = 0; i < 5; i++)
            {
                float half = 2.3f - i * 0.17f, high = i == 0 ? 4.4f : 3.5f;
                s.Box(at + Vector3.up * (y + high * 0.5f), new Vector3(half * 2f, high, half * 2f), stone, null, 0.2f);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                    for (int k = 0; k < 6; k++) s.Box(at + new Vector3(a * half, y + (k + 0.5f) * high / 6f, b * half), new Vector3(k % 2 == 0 ? 0.7f : 0.46f, high / 6f - 0.03f, k % 2 == 0 ? 0.46f : 0.7f), shade, null, 0.2f);
                y += high;
                s.Box(at + Vector3.up * y, new Vector3(half * 2f + 0.5f, 0.3f, half * 2f + 0.5f), shade, null, 0.2f);
                for (int q = 0; q < 4; q++)
                {
                    var turn = Quaternion.Euler(0f, q * 90f, 0f);
                    if (i < 4) s.Box(at + turn * new Vector3(0f, y - high * 0.5f, half), new Vector3(0.8f, 1.7f, 0.1f), i == 0 ? new Color32(96, 62, 38, 255) : Glass, turn, i == 0 ? 0.2f : 0.85f);
                    else
                    {
                        Vector3 dial = at + turn * new Vector3(0f, y - high * 0.5f, half);
                        s.Bar(dial, dial + turn * Vector3.forward * 0.12f, 1.2f, 1.2f, shade, 20, 0.3f);
                        s.Bar(dial, dial + turn * Vector3.forward * 0.16f, 1.02f, 1.02f, Cream, 20, 0.3f, 0.9f);
                        foreach (var (angle, length) in new[] { (-70f, 0.62f), (150f, 0.84f) })
                            s.Box(dial + turn * (Quaternion.Euler(0f, 0f, angle) * new Vector3(0f, length * 0.42f, 0.19f)), new Vector3(0.09f, length, 0.04f), Coal, turn * Quaternion.Euler(0f, 0f, angle));
                    }
                }
            }
            s.Box(at + Vector3.up * (y + 1.3f), new Vector3(2.5f, 2.4f, 2.5f), stone, null, 0.2f);
            for (int q = 0; q < 4; q++) s.Box(at + Quaternion.Euler(0f, q * 90f, 0f) * new Vector3(0f, 1.3f, 1.25f) + Vector3.up * y, new Vector3(1.2f, 1.6f, 0.08f), Coal, Quaternion.Euler(0f, q * 90f, 0f));
            s.Turned(at + Vector3.up * (y + 2.5f), Quaternion.identity, 12, 0.35f, (1.9f, 0f, shade), (1.7f, 0.2f, Steel), (1.5f, 0.8f, Steel), (0.9f, 1.5f, Steel), (0.12f, 1.9f, Steel), (0.1f, 3f, Steel), (0f, 3.05f, Steel));
        }

        // ---------- the town ----------

        static readonly string[] Models = { "ModaApartment", "ModaCumba", "ModaStone", "ModaCafe", "ModaGardenFlats", "ModaCumba", "ModaBlock", "ModaMansion", "ModaShop", "ModaStone", "ModaApartment", "ModaCumba", "ModaBlock" };
        static readonly (float x, float z, float yaw, string model)[] Homesteads = Homestead().ToArray();

        const int Rows = 5;
        static float RowZ(int row) => 99f + row * 25f;
        static float RowFrom(int row) => row == 0 ? -84f : -122f + row * 9f;
        static float RowTo(int row) => row == 0 ? 146f : 176f;

        // rows along the hill's foot, looking at the water; a lane up the middle, a few gaps for gardens
        static IEnumerable<(float, float, float, string)> Homestead()
        {
            var random = new System.Random(12);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            int n = 0;
            for (int row = 0; row < Rows; row++)
                for (float x = RowFrom(row); x < RowTo(row); x += Next(16.5f, 21f))
                {
                    var model = Models[n++ % Models.Length];
                    float z = RowZ(row) + Next(-1.5f, 2f), yaw = Next(-7f, 7f);
                    if (Mathf.Abs(x - 12f) >= 9f && random.Next(9) != 0) yield return (x, z, yaw, model);
                }
        }

        static void Town(Transform root, TrackBuildResult road)
        {
            var samples = road.samples;
            Cells strips = new(), lines = new(), feet = new();
            foreach (int k in new[] { -1, 1 })
            {
                float a = RoadHalf - 0.1f, b = a + 0.32f, c = a + 2.8f;
                ParkRoad.Extrude(strips, samples, k > 0 ? new[] { (a, 0f), (a, 0.15f), (b, 0.17f), (c, 0.17f), (c, -0.8f) } : new[] { (-c, -0.8f), (-c, 0.17f), (-b, 0.17f), (-a, 0.15f), (-a, 0f) }, k > 0 ? new[] { Kerb, Kerb, Paving, Kerb } : new[] { Kerb, Paving, Kerb, Kerb });
                ParkRoad.Line(lines, samples, k * (RoadHalf - 0.5f), 0.14f, White);
            }
            ParkRoad.Line(lines, samples, 0f, 0.14f, White, new Vector2(3f, 9f));
            Show(root, "Road strips", Keep(strips.Loose("RoadStrips"), Assets), false, ParkKit.Ground);
            Show(root, "Road lines", Keep(lines.Loose("RoadLines"), Assets), false, Paint);
            ParkRoad.Traffic(root, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 2.2f, speed = 11f, cars = 7 }, new ParkTraffic.Lane { offset = -2.2f, speed = -11f, cars = 7 });

            // the square between the wall and the road
            strips = new Cells();
            strips.Rect(Paving, 0.03f, -88f, 88f, Wall + 0.7f, 72.4f);
            Show(root, "Square", Keep(strips.Loose("Square"), Assets), false, ParkKit.Ground);

            var land = road.terrain;
            float High(float x, float z) => land.SampleHeight(root.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.position.y;
            // rows of houses up the hill, each on a stone foot
            var random = new System.Random(12);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            var boxes = Models.Distinct().ToDictionary(m => m, m =>
            {
                var b = new Bounds();
                foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>(Homes + m + ".prefab").GetComponentsInChildren<Renderer>()) if (b.size == Vector3.zero) b = r.bounds; else b.Encapsulate(r.bounds);
                return b;
            });
            int n = 0;
            foreach (var (x, z, yaw, model) in Homesteads)
                {
                    var box = boxes[model];
                    n++;
                    float top = float.MinValue, foot = float.MaxValue;
                    foreach (float a in new[] { box.min.x, 0f, box.max.x })
                        foreach (float b in new[] { box.min.z, 0f, box.max.z })
                        {
                            float h = High(x + a, z + b);
                            (top, foot) = (Mathf.Max(top, h), Mathf.Min(foot, h));
                        }
                    float at = Mathf.Lerp(foot, top, 0.7f) + 0.15f;
                    Prop(root, Homes + model + ".prefab", new Vector3(x, at, z), yaw);
                    var turn = Quaternion.Euler(0f, yaw, 0f);
                    feet.Box(new Vector3(x, (at + foot) * 0.5f - 0.4f, z) + turn * new Vector3(box.center.x, 0f, box.center.z), new Vector3(box.size.x + 0.6f, at - foot + 0.84f, box.size.z + 0.6f), n % 2 == 0 ? StonePale : Stone, turn);
                }
            Show(root, "House feet", Keep(feet.Loose("HouseFeet"), Assets), false, ParkKit.Ground);

            // planes and palms on the square, lamps along the road
            List<(string, Vector3, float, float)> trees = new(), lamps = new(), shrubs = new();
            foreach (float x in new[] { -80f, -70f, -40f, -30f, 28f, 36f, 58f, 68f, 78f }) trees.Add((Flora + (Mathf.RoundToInt(x) % 4 == 0 ? "StreetTree_Round" : "StreetTree_Umbrella") + ".prefab", new Vector3(x, 0f, 58f + Next(-3f, 5f)), Next(0f, 360f), Next(0.95f, 1.2f)));
            foreach (int k in new[] { -1, 1 }) foreach (float x in new[] { 26f, 42f, 62f, 76f }) trees.Add((Flora + "Plants/ShorePalmTall.prefab", new Vector3(k * x, 0f, 52.6f), Next(0f, 360f), Next(0.85f, 1.05f)));
            for (int i = 0; i < 40; i++)
            {
                float x = -86f + i * 4.4f;
                if (Mathf.Abs(x) > 24f) shrubs.Add((Flora + (i % 3 == 0 ? "Bush_Round" : "Bush_Flowering") + ".prefab", new Vector3(x, 0f, 50f), Next(0f, 360f), Next(0.7f, 1f)));
            }
            float next = 20f;
            foreach (var p in samples)
            {
                if (p.distance < next || Mathf.Abs(p.position.x) > 230f) continue;
                next = p.distance + 26f;
                lamps.Add((Street + "CityLamp.prefab", p.position + p.right * (RoadHalf + 0.9f) + p.up * 0.16f, Quaternion.LookRotation(-p.right).eulerAngles.y, 1f));
            }
            Merged(root, "Square trees", Assets, true, trees, 1);
            Merged(root, "Square shrubs", Assets, false, shrubs, 1);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Street + "CityLamp.prefab")) Merged(root, "Road lamps", Assets, false, lamps);
        }

        // ---------- across the water ----------

        static void Strait(Transform root, Terrain land)
        {
            var strait = Object.FindFirstObjectByType<ParkStrait>();
            float High(float x, float z) => land.SampleHeight(root.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.position.y;
            // where the far shore stands at a place along it
            float ShoreAt(float x)
            {
                float z = Across + 60f;
                while (z > Across - 80f && strait.Beyond(new Vector2(x, z)) < 0f) z -= 1f;
                return z;
            }
            var s = new Shape();
            // the castle: a three-lobed keep inside a low wall with round towers
            Color32 stone = new(196, 176, 140, 255), shade = new(164, 144, 110, 255);
            {
                float x = 40f, z = ShoreAt(x) - 34f, y = High(x, z) - 1.5f;
                Vector3 at = new(x, y, z);
                void Round(Vector3 foot, float r, float high)
                {
                    s.Turned(foot, Quaternion.identity, 14, 0.15f, (r * 1.06f, 0f, shade), (r, 1.5f, stone), (r * 0.97f, high, stone), (r * 1.05f, high + 0.2f, shade), (r * 1.05f, high + 1.2f, stone), (r * 0.8f, high + 1.2f, shade), (r * 0.8f, high + 0.2f, shade), (0f, high + 0.2f, shade));
                    for (int i = 0; i < 14; i += 2)
                    {
                        float a = i * Mathf.PI * 2f / 14f;
                        s.Box(foot + new Vector3(Mathf.Cos(a) * r * 0.95f, high + 1.7f, Mathf.Sin(a) * r * 0.95f), new Vector3(1.1f, 1.1f, 1.1f), stone, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 0.15f);
                    }
                }
                foreach (float a in new[] { 90f, 210f, 330f }) Round(at + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 8f), 8.5f, 21f);
                Round(at, 7f, 27f);
                var ring = Enumerable.Range(0, 6).Select(i => at + Quaternion.Euler(0f, i * 60f + 30f, 0f) * new Vector3(0f, 0f, 30f)).ToArray();
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = ring[i], q = ring[(i + 1) % 6];
                    Round(p + Vector3.down * 3f, 4f, 14f);
                    s.Box((p + q) * 0.5f + Vector3.up * 3f, new Vector3(1.8f, 13f, Vector3.Distance(p, q)), stone, Quaternion.LookRotation(q - p), 0.15f);
                }
            }
            // the bridge down the strait: two red towers, white deck, cables
            {
                const float x = -560f, deck = 24f, tower = 96f;
                float z1 = 330f, z0 = Across - 40f, a = 170f, b = -330f;
                Color32 red = new(196, 44, 40, 255), white = new(232, 232, 226, 255);
                s.Box(new Vector3(x, deck, (z0 + z1) * 0.5f), new Vector3(16f, 1.8f, z1 - z0), white, null, 0.3f);
                s.Box(new Vector3(x, deck - 1.4f, (z0 + z1) * 0.5f), new Vector3(9f, 1.2f, z1 - z0), Pale, null, 0.3f);
                foreach (float z in new[] { a, b })
                {
                    foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(x + k * 9.5f, tower * 0.5f - 6f, z), new Vector3(4.6f, tower + 12f, 6f), red, null, 0.3f, 0f, 0.16f);
                    foreach (float y in new[] { deck - 6f, 52f, 76f, tower - 4f }) s.Box(new Vector3(x, y, z), new Vector3(16f, 4f, 4f), red, null, 0.3f);
                    s.Box(new Vector3(x, -3f, z), new Vector3(32f, 8f, 18f), Grey, null, 0.15f);
                }
                foreach (int k in new[] { -1, 1 })
                {
                    float side = x + k * 8.6f;
                    float Cable(float z) => z > a ? Mathf.Lerp(tower, deck, (z - a) / (z1 - a)) : z < b ? Mathf.Lerp(tower, deck, (b - z) / (b - z0)) : deck + 5f + (tower - deck - 5f) * Mathf.Pow((z - (a + b) * 0.5f) / ((a - b) * 0.5f), 2f);
                    for (float z = z0; z < z1 - 1f; z += 20f)
                    {
                        float to = Mathf.Min(z1, z + 20f);
                        s.Bar(new Vector3(side, Cable(z), z), new Vector3(side, Cable(to), to), 0.7f, 0.7f, white, 5, 0.3f);
                        if (z > b && z < a) s.Box(new Vector3(side, (deck + Cable(z)) * 0.5f, z), new Vector3(0.4f, Cable(z) - deck, 0.4f), white);
                    }
                }
            }
            // a ship going down to the sea
            {
                Vector3 at = new(230f, SeaLevel, -300f);
                Color32 hull = new(150, 44, 40, 255);
                s.Box(at + new Vector3(0f, 3f, 0f), new Vector3(120f, 9f, 18f), hull, null, 0.35f);
                s.Box(at + new Vector3(-66f, 4.4f, 0f), new Vector3(14f, 7f, 12f), hull, Quaternion.Euler(0f, 0f, -8f), 0.35f);
                s.Box(at + new Vector3(46f, 14f, 0f), new Vector3(16f, 14f, 16f), Snow, null, 0.35f);
                s.Box(at + new Vector3(44f, 22.5f, 0f), new Vector3(12f, 3f, 19f), Glass, null, 0.8f);
                s.Box(at + new Vector3(54f, 24f, 0f), new Vector3(6f, 8f, 6f), Navy, null, 0.35f);
                for (int i = 0; i < 6; i++)
                    for (int k = 0; k < 2; k++) s.Box(at + new Vector3(-50f + i * 14.4f, 9.6f + k * 4.2f, 0f), new Vector3(13f, 4f, 15f), new[] { Navy, Sea, Oxide, Amber, Green }[(i * 2 + k) % 5], null, 0.25f);
            }
            Show(root, "Strait", Keep(s.Loose("Strait"), Assets), false, CoatBaker.Coat(true));
            for (int i = 0; i < 13; i++)
            {
                float x = -76f + i * 19f + (i * 7 % 5) * 2f, z = ShoreAt(x) - 30f - i * 11 % 4 * 9f;
                if (Mathf.Abs(x - 40f) < 48f) continue;
                Prop(root, Homes + new[] { "ModaStone", "ModaCumba", "ModaCafe", "ModaApartment" }[i % 4] + ".prefab", new Vector3(x, High(x, z) - 0.3f, z), 180f);
            }
        }
    }
}
