using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.Modes;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the hotels, the chairlift up the mountain, the road's banks and what the air carries
    public static partial class ParkUludag
    {
        // the other hotels and chalets: which, where, how it is turned, how big
        static readonly (int kind, float x, float z, float yaw, float size)[] Houses =
        {
            (1, -99f, 14f, 78f, 1f), (2, -97f, 42f, 98f, 1f), (0, 92f, -28f, -62f, 0.9f), (2, 104f, 52f, -100f, 1f), (0, -58f, -92f, 24f, 0.95f), (1, 46f, -90f, -18f, 1.1f), (2, 4f, -96f, 4f, 1.15f),
            (2, -72f, 112f, 196f, 1f), (1, -28f, 106f, 182f, 1f), (2, 22f, 104f, 178f, 1.05f), (1, 70f, 110f, 170f, 1f), (2, 134f, 6f, -84f, 1.1f),
        };

        // ---------- an alpine house: stone foot, plaster, timber balconies, a steep roof under half a metre of snow ----------

        static (Mesh house, Mesh snow) House(string name, float w, float d, int floors, float gable, Vector2Int plaster, bool lobby)
        {
            const float ground = 3.7f, storey = 2.95f, pitch = 34f;
            float hw = w * 0.5f, hd = d * 0.5f, wall = ground + storey * (floors - 1), rise = (hd + 1.1f) * Mathf.Tan(pitch * Mathf.Deg2Rad);
            Vector2Int glass = CityFacades.GlassCell;
            var h = new CityHouseKit.Draft();
            var white = new Cells();
            foreach (var (yaw, out1, half, face) in new[] { (0f, hd, hw, 0), (180f, hd, hw, 1), (90f, hw, hd, 2), (-90f, hw, hd, 3) })
            {
                h.On(yaw, out1);
                h.Pane(-half, half, 0f, wall, 0f, plaster);
                h.Box(-half - 0.06f, half + 0.06f, 0f, face == 0 && lobby ? 0.55f : 1.1f, 0f, 0.2f, StoneGrey);
                foreach (float x in new[] { -half + 0.25f, half - 0.25f }) h.Box(x - 0.3f, x + 0.3f, 0f, ground - 0.1f, 0f, 0.26f, Stone, "b");
                int n = Mathf.Max(1, Mathf.RoundToInt((half * 2f - 1f) / 3.3f));
                float step = (half * 2f - 1f) / n;
                for (int f = 0; f < floors; f++)
                {
                    float y = f == 0 ? 0f : ground + (f - 1) * storey;
                    if (f > 0) h.Box(-half, half, y - 0.16f, y + 0.12f, 0f, 0.14f, WoodDark);
                    for (int i = 0; i < n; i++)
                    {
                        float x = -half + 0.5f + (i + 0.5f) * step;
                        if (f == 0 && face == 0 && lobby)
                        {
                            // the ground floor's glass between timber posts
                            h.Pane(x - step * 0.5f + 0.18f, x + step * 0.5f - 0.18f, 0.55f, 3.1f, 0.05f, glass);
                            h.Box(x - 0.05f, x + 0.05f, 0.55f, 3.1f, 0.05f, 0.13f, WoodDark, "b");
                            h.Box(x - step * 0.5f - 0.17f, x - step * 0.5f + 0.17f, 0.5f, 3.4f, 0f, 0.24f, Wood, "b");
                        }
                        else if (f == 0) h.Window(x, 1.5f, 1.3f, 1.35f, Wood, true);
                        else if (face == 0) { h.Pane(x - 0.95f, x + 0.95f, y + 0.14f, y + 2.35f, 0.04f, glass); foreach (float o in new[] { -1.02f, 0f, 1.02f }) h.Box(x + o - 0.07f, x + o + 0.07f, y + 0.12f, y + 2.42f, 0f, 0.11f, Wood, "b"); h.Box(x - 1.09f, x + 1.09f, y + 2.35f, y + 2.5f, 0f, 0.14f, Wood); }
                        else h.Window(x, y + 0.85f, 1.2f, 1.35f, Wood, true, false, f == floors - 1 ? null : C(5, 13));
                    }
                    if (f == 0 || face > 0) continue;
                    // a balcony the length of the front: planks, a railing of boards, posts; snow lies on its rail
                    h.Box(-half + 0.3f, half - 0.3f, y - 0.1f, y + 0.08f, 0.1f, 1.45f, WoodDark, "");
                    h.Box(-half + 0.3f, half - 0.3f, y + 0.28f, y + 0.92f, 1.34f, 1.43f, Wood, "");
                    h.Box(-half + 0.25f, half - 0.25f, y + 0.94f, y + 1.04f, 1.28f, 1.5f, WoodDark, "");
                    for (int i = 0; i <= n; i += 2) h.Box(-half + 0.5f + i * step - 0.09f, -half + 0.5f + i * step + 0.09f, y - 0.1f, y + storey - 0.1f, 1.3f, 1.48f, WoodDark, "");
                    white.Box(new Vector3(0f, y + 1.1f, hd + 1.39f), new Vector3(w - 0.6f, 0.13f, 0.26f), White);
                }
                if (face >= 2)
                {
                    // boards up in the gable, a window in them
                    float top = hd * Mathf.Tan(pitch * Mathf.Deg2Rad);
                    h.Face(Wood, new Vector3(half, wall, 0f), new Vector3(-half, wall, 0f), new Vector3(0f, wall + top, 0f));
                    for (float x = -half + 0.7f; x < half - 0.4f; x += 0.7f) h.Box(x - 0.03f, x + 0.03f, wall, wall + (half - Mathf.Abs(x)) * Mathf.Tan(pitch * Mathf.Deg2Rad) - 0.05f, 0f, 0.05f, WoodDark, "bu");
                    h.Window(0f, wall + 0.6f, 1.6f, 1.3f, White, true);
                }
            }
            h.Free();
            void Pitched(Vector3 ridge, Vector3 along, float length, float run)
            {
                // two slopes off a ridge: boards, rafters' ends, the snow in two layers so that its edge is round
                var side = new Vector3(along.z, 0f, -along.x);
                float len = run / Mathf.Cos(pitch * Mathf.Deg2Rad);
                foreach (int k in new[] { -1, 1 })
                {
                    var turn = Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, 0f, -k * pitch);
                    var middle = ridge + turn * new Vector3(k * len * 0.5f, 0f, 0f);
                    var up = turn * Vector3.up;
                    white.Box(middle + up * 0.36f, new Vector3(len + 0.1f, 0.4f, length - 0.1f), White, turn, true);
                    white.Box(middle + up * 0.6f, new Vector3(len - 0.35f, 0.2f, length - 0.55f), White, turn);
                    planks.Add((middle + up * 0.07f, new Vector3(len, 0.18f, length), turn));
                    // the barge boards at both ends
                    foreach (int e in new[] { -1, 1 }) planks.Add((middle + along * (e * (length * 0.5f - 0.06f)) - up * 0.16f, new Vector3(len, 0.42f, 0.14f), turn));
                }
                white.Box(ridge + Vector3.up * 0.62f, new Vector3(Mathf.Abs(along.x) > 0.5f ? length - 0.6f : 0.9f, 0.2f, Mathf.Abs(along.x) > 0.5f ? 0.9f : length - 0.6f), White);
            }
            planks.Clear();
            Pitched(new Vector3(0f, wall + rise - 1.1f * Mathf.Tan(pitch * Mathf.Deg2Rad), 0f), Vector3.right, w + 2f, hd + 1.7f);
            if (gable > 0f)
            {
                // the middle comes forward under a gable of its own, glass to the ridge
                float gy = wall + 0.6f, run = gable + 0.9f, top = gy + gable * Mathf.Tan(pitch * Mathf.Deg2Rad);
                h.On(0f, hd);
                h.Box(-gable, gable, ground, gy, 0f, 1.7f, plaster, "");
                h.Face(Wood, new Vector3(gable, gy, 1.7f), new Vector3(-gable, gy, 1.7f), new Vector3(0f, top, 1.7f));
                int n = 5;
                float step = gable * 1.7f / n;
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * step;
                    for (int f = 1; f < floors; f++)
                    {
                        float y = ground + (f - 1) * storey;
                        h.Pane(x - step * 0.5f + 0.1f, x + step * 0.5f - 0.1f, y + 0.35f, y + storey - 0.15f, 1.74f, glass);
                    }
                    float a = Mathf.Max(Mathf.Abs(x) + step * 0.5f, 0f), to = gy + (gable - a) * Mathf.Tan(pitch * Mathf.Deg2Rad) - 0.35f;
                    if (to > gy + 0.6f) h.Pane(x - step * 0.5f + 0.1f, x + step * 0.5f - 0.1f, gy + 0.2f, to, 1.74f, glass);
                }
                for (int i = 0; i <= n; i++) h.Box((i - n * 0.5f) * step - 0.12f, (i - n * 0.5f) * step + 0.12f, ground, gy + 0.1f, 1.7f, 1.95f, Wood, "");
                h.Box(-gable - 0.1f, gable + 0.1f, gy - 0.15f, gy + 0.15f, 1.7f, 2.05f, WoodDark, "");
                h.Free();
                Pitched(new Vector3(0f, top + 0.05f, (hd + 2.9f) * 0.5f), Vector3.forward, hd + 2.9f, run);
            }
            foreach (float x in floors > 2 ? new[] { -hw * 0.6f, hw * 0.6f } : new[] { hw * 0.45f })
            {
                float y = wall + rise;
                h.Box(x - 0.8f, x + 0.8f, wall, y + 1.4f, -hd * 0.45f - 0.7f, -hd * 0.45f + 0.7f, StoneGrey, "d");
                white.Box(new Vector3(x, y + 1.55f, -hd * 0.45f), new Vector3(1.9f, 0.34f, 1.7f), White);
            }
            var bodies = new Cells();
            foreach (var (at, size, turn) in planks) bodies.Box(at, size, WoodDark, turn, true);
            Mesh loose = h.Loose(name + "Walls"), boards = bodies.Loose(name + "Boards"), whole = new() { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            whole.CombineMeshes(new[] { new CombineInstance { mesh = loose, transform = Matrix4x4.identity }, new CombineInstance { mesh = boards, transform = Matrix4x4.identity } }, true, true);
            var split = CityFacades.Split(whole, name);
            foreach (var m in new[] { loose, boards, whole }) UnityEngine.Object.DestroyImmediate(m);
            return (Keep(split, Assets), Keep(white.Loose(name + "Snow"), Assets));
        }

        static readonly List<(Vector3, Vector3, Quaternion)> planks = new();

        static Transform Put(Transform root, string name, (Mesh house, Mesh snow) look, Vector3 at, float yaw, float size, bool shadow)
        {
            var place = new GameObject(name).transform;
            place.SetParent(root, false);
            place.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            place.localScale = Vector3.one * size;
            Show(place, "House", look.house, shadow, ParkKit.Ground, Windows);
            Show(place, "Snow", look.snow, shadow, snow);
            return place;
        }

        // the hotel on the upper terrace, its porch and what waits outside
        static void Hotel(Transform root, Transform solid)
        {
            const float front = -36.93f, back = -50.3f, w = 41f;
            var wood = Surface("Wood");
            Put(root, "Hotel", House("Hotel", w - 0.6f, 12.6f, 4, 6.6f, C(14, 3), true), new Vector3(0f, Rise, -43.6f), 0f, 1f, true);
            Solid(solid, "Hotel", new Vector3(0f, Rise + 6f, (front + back) * 0.5f), new Vector3(w, 12.6f, front - back), Surface("Stone"));
            Solid(solid, "Porch", new Vector3(0f, Rise + 2.9f, -36.6f), new Vector3(11.6f, 6.4f, 1.5f), wood);
            var s = new Shape();
            Color32 timber = new(120, 74, 42, 255), pale = new(196, 140, 84, 255);
            // the door between two posts of whole logs, under the gable
            foreach (float x in new[] { -5.4f, -1.9f, 1.9f, 5.4f })
            {
                s.Bar(new Vector3(x, Rise, -36.15f), new Vector3(x, Rise + 3.6f, -36.15f), 0.24f, 0.21f, timber, 10, 0.25f);
                s.Box(new Vector3(x, Rise + 0.15f, -36.15f), new Vector3(0.7f, 0.3f, 0.5f), Grey, null, 0.2f);
            }
            s.Box(new Vector3(0f, Rise + 3.66f, -36.3f), new Vector3(11.6f, 0.3f, 1.1f), timber, null, 0.25f);
            s.Box(new Vector3(0f, Rise + 1.35f, -37.15f), new Vector3(3.2f, 2.7f, 0.12f), Glass, null, 0.88f);
            foreach (float x in new[] { -1.6f, 0f, 1.6f }) s.Box(new Vector3(x, Rise + 1.35f, -37.06f), new Vector3(0.12f, 2.7f, 0.12f), pale, null, 0.3f);
            foreach (float x in new[] { -3.6f, 0f, 3.6f }) s.Box(new Vector3(x, Rise + 3.44f, -36.4f), new Vector3(0.9f, 0.1f, 0.4f), Warm, null, 0.4f, 2.6f);
            Sign(Symbol.Peaks, new Vector3(0f, Rise + 14.55f, -35.3f), Vector3.left, Vector3.up, 1.5f, f => s.Face(Cream, 0.3f, 1f, f));
            // racks of skis along the front
            var random = new System.Random(3);
            var paints = new[] { new Color32(210, 44, 40, 255), new Color32(28, 104, 200, 255), new Color32(246, 188, 40, 255), new Color32(36, 160, 120, 255), new Color32(236, 236, 230, 255), new Color32(232, 110, 32, 255) };
            foreach (float x in new[] { -16.5f, -11f, 11f, 16.5f })
            {
                foreach (float y in new[] { 0.45f, 1.25f }) s.Box(new Vector3(x, Rise + y, -36.55f), new Vector3(4f, 0.12f, 0.12f), timber, null, 0.25f);
                foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(x + k * 2f, Rise + 0.7f, -36.55f), new Vector3(0.16f, 1.4f, 0.16f), timber, null, 0.25f);
                for (int i = 0; i < 9; i++)
                {
                    var paint = paints[random.Next(paints.Length)];
                    float a = x - 1.75f + i * 0.43f, high = 1.7f + 0.3f * (float)random.NextDouble();
                    foreach (float o in new[] { -0.07f, 0.07f }) s.Box(new Vector3(a + o, Rise + high * 0.5f, -36.42f), new Vector3(0.11f, high, 0.05f), paint, Quaternion.Euler(-9f, 0f, 0f), 0.6f);
                }
                Solid(solid, "Ski rack", new Vector3(x, Rise + 0.8f, -36.55f), new Vector3(4.2f, 1.6f, 0.5f), wood);
            }
            Show(root, "Hotel front", Keep(s.Loose("HotelFront"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- the village on the slopes ----------

        static void Village(Transform root, Func<float, float, float> High)
        {
            var kinds = new[] { House("Lodge", 27f, 12f, 4, 4.8f, C(14, 15), true), House("Chalet", 15f, 11f, 3, 0f, C(14, 3), true), House("Cabin", 12f, 10f, 2, 0f, Wood, false) };
            var sizes = new[] { new Vector2(27f, 12f), new Vector2(15f, 11f), new Vector2(12f, 10f) };
            var feet = new Cells();
            foreach (var (kind, x, z, yaw, size) in Houses)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var half = sizes[kind] * size * 0.5f;
                float top = float.MinValue, foot = float.MaxValue;
                foreach (int a in new[] { -1, 0, 1 }) foreach (int b in new[] { -1, 0, 1 })
                {
                    var q = turn * new Vector3(a * half.x, 0f, b * half.y);
                    float y = High(x + q.x, z + q.z);
                    (top, foot) = (Mathf.Max(top, y), Mathf.Min(foot, y));
                }
                float at = Mathf.Lerp(foot, top, 0.6f) + 0.1f;
                Put(root, "House", kinds[kind], new Vector3(x, at, z), yaw, size, false);
                feet.Box(new Vector3(x, (at + foot) * 0.5f - 0.5f, z), new Vector3(half.x * 2f + 0.5f, at - foot + 1.04f, half.y * 2f + 0.5f), StoneGrey, turn);
            }
            Show(root, "House feet", Keep(feet.Loose("HouseFeet"), Assets), false, ParkKit.Ground);
        }

        // ---------- the road and the lift ----------

        static readonly Vector2[] Line = { new(88f, 20f), new(55f, 8.75f), new(21.7f, -2.6f), new(-24f, -18.18f), new(-63.6f, -31.68f), new(-106f, -45.8f), new(-150f, -61.1f), new(-195f, -76.5f), new(-240f, -91.8f), new(-285f, -107f), new(-330f, -122.5f) };

        static void Mountain(Transform root, TrackBuildResult road, ParkingHallView hall, Func<float, float, float> High)
        {
            // banks the plough left along the road, open at the gate
            var samples = road.samples;
            var heap = new Heap();
            foreach (int k in new[] { -1, 1 })
            {
                var sections = new List<Vector3[]>();
                void Flush() { if (sections.Count > 2) heap.Skin(sections); sections = new List<Vector3[]>(); }
                float next = 0f;
                foreach (var p in samples)
                {
                    if (p.distance < next) continue;
                    next = p.distance + (Mathf.Abs(p.position.x) < 150f ? 2.4f : 6f);
                    var foot = p.position + p.right * (k * (RoadHalf + 0.5f));
                    bool open = Mathf.Abs(foot.x) < Gate + 1f && foot.z < 72f;
                    if (open) { Flush(); continue; }
                    float high = 0.95f * (0.55f + 0.8f * Mathf.PerlinNoise(p.distance / 9f + k * 5f, 3.3f)) * Mathf.Clamp01((Mathf.Abs(foot.x) - Gate) / 5f + (foot.z < 72f ? 0f : 1f));
                    sections.Add(new[] { (0f, -0.04f), (0.3f, 0.4f), (0.9f, 0.85f), (1.7f, 1f), (2.6f, 0.62f), (4f, -0.16f) }.Select(o =>
                    {
                        var q = foot + p.right * (k * o.Item1);
                        float land = Mathf.Lerp(p.position.y, High(q.x, q.z), Mathf.Clamp01(o.Item1 / 3f));
                        return new Vector3(q.x, land + (o.Item2 < 0f ? o.Item2 : o.Item2 * high), q.z);
                    }).ToArray());
                }
                Flush();
            }
            Show(root, "Road banks", Keep(heap.Loose("RoadBanks"), Assets), false, snow);
            var lines = new Cells();
            foreach (int k in new[] { -1, 1 }) ParkRoad.Line(lines, samples, k * (RoadHalf - 0.45f), 0.14f, White);
            ParkRoad.Line(lines, samples, 0f, 0.13f, White, new Vector2(2.4f, 6f));
            Show(root, "Road lines", Keep(lines.Loose("RoadLines"), Assets), false, Paint);
            ParkRoad.Traffic(root, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 2.5f, speed = 9f, cars = 6 }, new ParkTraffic.Lane { offset = -2.5f, speed = -9f, cars = 6 });

            // the lift: over the lot where its towers always stood, then as high above the slope as it needs
            float[] low = { 9f, 10.6f, 12.2f, 13.8f, 15.6f };
            var top = new Vector3[Line.Length];
            for (int i = 0; i < Line.Length; i++)
            {
                float y = i < low.Length ? low[i] : High(Line[i].x, Line[i].y) + 10.5f;
                top[i] = new Vector3(Line[i].x, y, Line[i].y);
            }
            // nothing on the way up comes near the chairs
            for (int pass = 0; pass < 3; pass++)
                for (int i = low.Length - 1; i < Line.Length - 1; i++)
                    for (int k = 1; k < 12; k++)
                    {
                        var p = Vector3.Lerp(top[i], top[i + 1], k / 12f);
                        float lack = High(p.x, p.z) + 6.5f - p.y;
                        if (lack > 0f) top[i + 1].y += lack * 0.7f;
                    }
            const float half = 2.4f;
            var across = Vector3.Cross(Vector3.up, (top[^1] - top[0]).normalized).normalized * half;
            var loop = top.Select(p => p + across).Concat(top.Reverse().Select(p => p - across)).ToArray();
            var s = new Shape();
            Color32 red = new(206, 44, 38, 255);
            for (int i = 0; i < loop.Length; i++) s.Bar(loop[i], loop[(i + 1) % loop.Length], 0.045f, 0.045f, Coal, 4, 0.3f);
            var yaw = Quaternion.LookRotation(across);
            for (int i = 1; i < top.Length - 1; i++)
            {
                float foot = i switch { 1 => 0f, 2 => Rise, 3 => Rise, _ => High(top[i].x, top[i].z) - 1f };
                var at = new Vector3(top[i].x, foot, top[i].z);
                if (i is > 0 and < 4)
                {
                    s.Box(at + Vector3.up * 0.75f, new Vector3(1.5f, 1.5f, 1.5f), Grey, null, 0.15f);
                    s.Turned(at + Vector3.up * 1.5f, Quaternion.identity, 14, 0.4f, (0.5f, 0f, Amber), (0.5f, 1.5f, Amber), (0f, 1.5f, Amber));
                    Solid(root.Find("Solid"), "Lift tower", at + Vector3.up * 2.5f, new Vector3(1.5f, 5.4f, 1.5f), Surface("Metal"));
                }
                s.Bar(at, new Vector3(top[i].x, top[i].y + 0.4f, top[i].z), 0.44f, 0.3f, Pale, 12, 0.45f);
                s.Box(top[i] + Vector3.up * 0.42f, new Vector3(0.42f, 0.36f, half * 2f + 1.2f), red, yaw, 0.4f);
                foreach (int k in new[] { -1, 1 }) s.Box(top[i] + across * k + Vector3.up * 0.16f, new Vector3(2.6f, 0.2f, 0.24f), red, yaw, 0.4f);
            }
            // both ends: the great wheel under a roof on a stone house
            var ends = new Cells();
            var caps = new Cells();
            for (int e = 0; e < 2; e++)
            {
                var p = e == 0 ? top[0] : top[^1];
                float foot = High(p.x, p.z) - 0.6f, floor = p.y - 4.4f;
                ends.Masonry(new Vector3(p.x, (foot + floor) * 0.5f, p.z), new Vector3(8f, Mathf.Max(0.8f, floor - foot), 8.6f), yaw * Quaternion.Euler(0f, 90f, 0f), 0.6f, 1.6f);
                ends.Box(new Vector3(p.x, floor + 0.12f, p.z), new Vector3(9f, 0.24f, 9.6f), WoodDark, yaw, true);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) ends.Box(new Vector3(p.x, floor + 3f, p.z) + yaw * new Vector3(a * 3.7f, 0f, b * 4.1f), new Vector3(0.44f, 6f, 0.44f), Wood, yaw);
                s.Turned(p - Vector3.up * 0.1f, Quaternion.identity, 26, 0.5f, (half - 0.25f, -0.12f, red), (half, 0f, red), (half, 0.12f, red), (half - 0.25f, 0.24f, red), (0.5f, 0.24f, Pale), (0.5f, 1.2f, Pale), (0f, 1.2f, Pale));
                s.Box(p + Vector3.up * 1.15f, new Vector3(7.8f, 0.6f, 1.4f), red, yaw, 0.4f);
                foreach (int k in new[] { -1, 1 })
                {
                    var turn = yaw * Quaternion.Euler(k * 26f, 0f, 0f);
                    var mid = new Vector3(p.x, floor + 7.1f, p.z) + yaw * new Vector3(0f, 0f, k * 2.6f);
                    ends.Box(mid, new Vector3(9.6f, 0.2f, 6.2f), WoodDark, turn, true);
                    caps.Box(mid + turn * Vector3.up * 0.3f, new Vector3(9.5f, 0.42f, 6.3f), White, turn, true);
                }
            }
            Show(root, "Lift", Keep(s.Loose("Lift"), Assets), true, CoatBaker.Coat());
            Show(root, "Lift stations", Keep(ends.Loose("LiftStations"), Assets), false, ParkKit.Ground);
            Show(root, "Station snow", Keep(caps.Loose("StationSnow"), Assets), false, snow);

            // the chairs, all one small mesh
            var chair = new Shape();
            Color32 blue = new(24, 96, 196, 255);
            chair.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.16f, 0.26f, 0.5f), Coal, null, 0.4f);
            chair.Bar(new Vector3(0f, 0f, 0f), new Vector3(0f, -1.9f, -0.32f), 0.05f, 0.05f, Pale, 6, 0.5f);
            chair.Box(new Vector3(0f, -1.92f, -0.32f), new Vector3(1.9f, 0.09f, 0.09f), Pale, null, 0.5f);
            foreach (int k in new[] { -1, 1 })
            {
                chair.Box(new Vector3(k * 0.92f, -2.5f, -0.32f), new Vector3(0.07f, 1.2f, 0.07f), Pale, null, 0.5f);
                chair.Box(new Vector3(k * 0.92f, -3.1f, 0f), new Vector3(0.07f, 0.07f, 0.7f), Pale, null, 0.5f);
                chair.Box(new Vector3(k * 0.92f, -2.72f, 0.02f), new Vector3(0.09f, 0.07f, 0.6f), Coal, null, 0.4f);
            }
            chair.Box(new Vector3(0f, -3.06f, 0.02f), new Vector3(1.8f, 0.12f, 0.6f), blue, null, 0.4f);
            chair.Box(new Vector3(0f, -2.68f, -0.32f), new Vector3(1.8f, 0.62f, 0.1f), blue, Quaternion.Euler(-8f, 0f, 0f), 0.4f);
            chair.Box(new Vector3(0f, -2.99f, -0.02f), new Vector3(1.3f, 0.08f, 0.42f), Cream, null, 0.2f);
            var seat = Keep(chair.Loose("Chair"), Assets);
            float total = 0f;
            for (int i = 0; i < loop.Length; i++) total += Vector3.Distance(loop[i], loop[(i + 1) % loop.Length]);
            var line = new GameObject("Chairlift").transform;
            line.SetParent(root, false);
            var chairs = Enumerable.Range(0, Mathf.RoundToInt(total / 26f)).Select(i => Show(line, "Chair", seat, true, CoatBaker.Coat()).transform).ToArray();
            foreach (var c in chairs) GameObjectUtility.SetStaticEditorFlags(c.gameObject, 0);
            var rig = new GameObject("ParkSkiRig").AddComponent<ParkSkiRig>();
            rig.transform.SetParent(root, false);
            rig.Configure(hall, chairs, loop, Array.Empty<Transform>());
            rig.Place(0.0);
            EditorUtility.SetDirty(rig);
        }

        // ---------- the air: glittering crystals, smoke from the chimneys ----------

        static void Air(Transform root)
        {
            ParticleSystem Particles(string name, Vector3 at, string material, int most, Vector2 life, Vector2 size, float rate)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = at;
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = ps.main;
                (m.loop, m.prewarm, m.duration, m.maxParticles, m.simulationSpace, m.startSpeed) = (true, true, 10f, most, ParticleSystemSimulationSpace.World, 0f);
                (m.startLifetime, m.startSize) = (new ParticleSystem.MinMaxCurve(life.x, life.y), new ParticleSystem.MinMaxCurve(size.x, size.y));
                var e = ps.emission;
                e.rateOverTime = rate;
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                var look = go.GetComponent<ParticleSystemRenderer>();
                look.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Materials/{material}.mat");
                (look.shadowCastingMode, look.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
                return ps;
            }
            void Drift(ParticleSystem ps, Vector2 x, Vector2 y, Vector2 z)
            {
                var v = ps.velocityOverLifetime;
                (v.enabled, v.space) = (true, ParticleSystemSimulationSpace.World);
                (v.x, v.y, v.z) = (new ParticleSystem.MinMaxCurve(x.x, x.y), new ParticleSystem.MinMaxCurve(y.x, y.y), new ParticleSystem.MinMaxCurve(z.x, z.y));
            }
            var crystals = Particles("Ice crystals", Vector3.up * 9f, "ParkSkiDust", 420, new Vector2(14f, 14f), new Vector2(0.04f, 0.09f), 28f);
            var box = crystals.shape;
            (box.shapeType, box.scale) = (ParticleSystemShapeType.Box, new Vector3(150f, 12f, 116f));
            Drift(crystals, new Vector2(-0.5f, -0.15f), new Vector2(-0.5f, -0.2f), new Vector2(-0.3f, 0f));
            crystals.Play(true);
            foreach (float x in new[] { -12.1f, 12.1f })
            {
                var smoke = Particles("Chimney smoke", new Vector3(x, Rise + 19.2f, -46.4f), "ParkSkiSmoke", 40, new Vector2(6f, 9f), new Vector2(0.8f, 1.3f), 2.6f);
                var cone = smoke.shape;
                (cone.shapeType, cone.scale) = (ParticleSystemShapeType.Sphere, Vector3.one * 0.3f);
                Drift(smoke, new Vector2(-0.75f, -0.35f), new Vector2(0.8f, 1.4f), new Vector2(-0.5f, -0.2f));
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.6f));
                smoke.Play(true);
            }
        }
    }
}
