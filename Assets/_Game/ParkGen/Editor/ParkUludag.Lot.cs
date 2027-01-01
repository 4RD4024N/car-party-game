using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cities.EditorTools;
using CarParty.Modes;
using CarParty.Surfaces;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the two terraces, the ramp, the ice and what stands on them: metres from ParkingMode's middle, the lower terrace at 0. Where Map_Park_Ski has them.
    public static partial class ParkUludag
    {
        const float LowerX = 68f, UpperX = 60f, South = 50f, Step = -2f, North = -52f, Rise = 2.4f, RampHalf = 8f, RampTop = -16f, Gate = 6.5f;
        static string Assets => Folder + "/Uludag_Meshes.asset";
        static Vector2Int C(int x, int y) => new(x, y);
        // asphalt paled by salt and the plough
        static readonly Vector2Int Ploughed = C(5, 11);
        static Material snow;

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Resort");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);
            snow = Copy("M_Park_Uludag_Snow", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/Palette_ParkSki_Snow.mat"));
            snow.SetFloat("_Grit", 0.12f);
            snow.SetFloat("_DriftSize", 2.6f);

            var land = road.terrain;
            float High(float x, float z) => land.SampleHeight(root.transform.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.transform.position.y;

            BayLamps(hall, Layout(hall), Assets);
            Ground(hall, solid);
            Ice(root.transform);
            Walls(root.transform, solid);
            Banks(root.transform, solid, High);
            Things(root.transform, solid);
            Hotel(root.transform, solid);
            Village(root.transform, High);
            Mountain(root.transform, road, hall, High);
            Air(root.transform);
            Cage(root.transform, solid);
            Links(hall);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Park_Ski ----------

        static Vector3[] Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            const float d = 0.70710678f;
            void Row(int n, float x, float step, float y, float z, Vector3 into)
            {
                for (int i = 0; i < n; i++) bays.Add(new ParkingHallView.Bay { position = new Vector3(x + step * i, y, z), into = into, indicators = Array.Empty<Renderer>() });
            }
            Row(17, 60.8f, -3.2f, 0f, 46.5f, Vector3.forward);
            Row(17, -9.6f, -3.2f, 0f, 46.5f, Vector3.forward);
            foreach (int s in new[] { 1, -1 })
            {
                Row(14, s * 12.8f, s * 3.2f, 0f, 33f, Vector3.back);
                Row(14, s * 12.8f, s * 3.2f, 0f, 27f, Vector3.forward);
                Row(10, s * 14.4f, s * 3.2f, 0f, 1.5f, Vector3.back);
                Row(11, s * 13.6f, s * 3.2f, Rise, -6.7f, Vector3.forward);
                Row(6, s * 33f, s * 3.2f / d, Rise, -22f, new Vector3(s * d, 0f, -d));
                Row(8, s * 27.2f, s * 3.2f, Rise, -48.5f, Vector3.back);
            }
            hall.Bays = bays.ToArray();
            hall.Starts = new[] { 21f, 14.4f, 7.8f }.SelectMany(z => new[] { 10.5f, 3.5f, -3.5f, -10.5f }.Select(x => new ParkingHallView.StartPose { position = new Vector3(x, 0.6f, z), forward = Vector3.back })).ToArray();
            return bays.Select(b => b.position + b.into * 2.85f + ParkKit.Right(b.into) * 1.35f).ToArray();
        }

        // ---------- ground ----------

        // kerbed islands: x0, x1, z0, z1 and whether on the upper terrace
        static readonly (float x0, float x1, float z0, float z1, bool up)[] Islands =
        {
            (9.7f, 11.1f, 24.6f, 35.4f, false), (-11.1f, -9.7f, 24.6f, 35.4f, false), (56.1f, 57.5f, 24.6f, 35.4f, false), (-57.5f, -56.1f, 24.6f, 35.4f, false),
            (53f, 57f, 6.7f, 10.8f, false), (-53f, -47f, 11.8f, 16.2f, false), (22.6f, 25.4f, -25.2f, -17.3f, true), (-25.4f, -22.6f, -25.2f, -17.3f, true),
        };

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), up = new(), paint = new(), high = new(), marks = new(), marksUp = new();
            floor.Rect(Ploughed, 0f, -LowerX - 1.5f, LowerX + 1.5f, Step, South + 1.5f);
            floor.Rect(Ploughed, 0.004f, -Gate, Gate, South, 69.5f);
            foreach (int s in new[] { -1, 1 }) up.Rect(Ploughed, 0f, Mathf.Min(s * RampHalf, s * (UpperX + 1.5f)), Mathf.Max(s * RampHalf, s * (UpperX + 1.5f)), RampTop, Step - 0.3f);
            up.Rect(Ploughed, 0f, -UpperX - 1.5f, UpperX + 1.5f, North - 1.5f, RampTop);
            floor.Face(Ploughed, new Vector3(-RampHalf, 0f, Step), new Vector3(RampHalf, 0f, Step), new Vector3(RampHalf, Rise, RampTop), new Vector3(-RampHalf, Rise, RampTop));
            foreach (var (x0, x1, z0, z1, above) in Islands)
            {
                (above ? up : floor).Island(Round(x0, x1, z0, z1, 0.55f), 0.16f, Paving);
                Solid(solid, "Island", new Vector3((x0 + x1) * 0.5f, (above ? Rise : 0f) - 0.42f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 1.16f, z1 - z0), Surface("Stone"));
            }
            Bays(hall.Bays, paint, floor, marks, _ => true);
            ParkKit.Wear(hall, Assets);
            // the way round: up the ramp's right side, down its left
            foreach (float z in new[] { 40f, 20f }) { Arrow(paint, new Vector2(3.4f, z), Vector2.down); Arrow(paint, new Vector2(-3.4f, z), Vector2.up); }
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float x in new[] { 24f, 44f }) { Arrow(paint, new Vector2(s * x, 41.4f), new Vector2(s, 0f)); Arrow(paint, new Vector2(s * x, 38.2f), new Vector2(-s, 0f)); Arrow(paint, new Vector2(s * x, 21.6f), new Vector2(-s, 0f)); }
                foreach (float x in new[] { 18f, 44f }) { Arrow(high, new Vector2(s * x, -13.4f), new Vector2(s, 0f)); Arrow(high, new Vector2(s * x, -33.6f), new Vector2(-s, 0f)); }
                for (int k = 0; k < 6; k++) paint.Line(new Vector2(s * (8.8f + k * 0.6f), -1.5f), new Vector2(s * (9.8f + k * 0.6f), 3.6f), 0.2f, PaintHeight, Yellow);
                // the ramp's edges
                paint.Face(Yellow, Slope(s > 0 ? 7.4f : -7.6f, Step), Slope(s > 0 ? 7.6f : -7.4f, Step), Slope(s > 0 ? 7.6f : -7.4f, RampTop), Slope(s > 0 ? 7.4f : -7.6f, RampTop));
            }
            for (int k = 0; k < 4; k++) paint.Face(White, Slope(-0.07f, Step - 1f - k * 3.4f), Slope(0.07f, Step - 1f - k * 3.4f), Slope(0.07f, Step - 2.8f - k * 3.4f), Slope(-0.07f, Step - 2.8f - k * 3.4f));
            for (int i = 0; i < 9; i++) high.Rect(White, PaintHeight, -4.7f + i * 1.1f, -4.15f + i * 1.1f, -34.6f, -31.4f);
            foreach (float x in new[] { -4.2f, -2.7f, 2.7f, 4.2f }) Track(marks, 0.24f, 0.34f, new Vector2(x, 60f), new Vector2(x, 44f), new Vector2(x * 1.1f, 20f), new Vector2(x, 0f));
            foreach (int s in new[] { -1, 1 })
                foreach (float w in new[] { -0.75f, 0.75f })
                {
                    Track(marks, 0.24f, 0.32f, new Vector2(s * 4f, 43f + w), new Vector2(s * 20f, 39.8f + w), new Vector2(s * 45f, 39.8f + w), new Vector2(s * (62f + w), 30f), new Vector2(s * (55f + w), 19f), new Vector2(s * 30f, 18f + w), new Vector2(s * 5f, 12f + w));
                    Track(marksUp, 0.24f, 0.32f, new Vector2(s * 3f, -17f + w), new Vector2(s * 20f, -13.6f + w), new Vector2(s * 48f, -14f + w), new Vector2(s * (57f + w), -26f), new Vector2(s * 48f, -36f + w), new Vector2(s * 20f, -32.5f + w), new Vector2(s * 3f, -22f + w));
                }
            var marked = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat");
            Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, marked);
            foreach (var go in new[]
            {
                Show(hall.transform, "Upper ground", Keep(up.Loose("UpperGround"), Assets), false, ParkKit.Ground), Show(hall.transform, "Upper lines", Keep(high.Loose("UpperLines"), Assets), false, Paint),
                Show(hall.transform, "Upper marks", Keep(marksUp.Loose("UpperMarks"), Assets), false, marked),
            }) go.transform.localPosition = new Vector3(0f, Rise, 0f);

            var asphalt = Surface("Asphalt");
            Solid(solid, "Floor", new Vector3(0f, -2f, (South + 4f + Step) * 0.5f), new Vector3(LowerX * 2f + 4f, 4f, South + 4f - Step), asphalt);
            Solid(solid, "Floor", new Vector3(0f, Rise - 2f, (North - 3f + RampTop) * 0.5f), new Vector3(UpperX * 2f + 4f, 4f, RampTop - North + 3f), asphalt);
            foreach (int s in new[] { -1, 1 }) Solid(solid, "Floor", new Vector3(s * (RampHalf + UpperX + 2f) * 0.5f, Rise - 2f, (RampTop + Step) * 0.5f), new Vector3(UpperX + 2f - RampHalf, 4f, Step - RampTop), asphalt);
            var tilt = Quaternion.LookRotation(Slope(0f, Step) - Slope(0f, RampTop));
            Solid(solid, "Ramp", (Slope(0f, Step) + Slope(0f, RampTop)) * 0.5f - Vector3.up * PaintHeight + tilt * Vector3.down, new Vector3(RampHalf * 2f, 2f, Vector3.Distance(Slope(0f, Step), Slope(0f, RampTop))), asphalt, tilt);
        }

        static Vector3 Slope(float x, float z) => new(x, Rise * (z - Step) / (RampTop - Step) + PaintHeight, z);

        // a patch without corners inside the box named, seen from above
        static Vector2[] Blob(float x0, float x1, float z0, float z1, int seed, float grow = 1f)
        {
            const int n = 64;
            var ring = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, r = (0.82f + 0.18f * Mathf.Sin(a * 3f + seed) * Mathf.Cos(a * 2f + seed * 1.7f) - 0.07f * Mathf.Abs(Mathf.Sin(a * 5f + seed * 2.3f))) * grow;
                ring[i] = new Vector2((x0 + x1) * 0.5f + Mathf.Cos(a) * r * (x1 - x0) * 0.5f, (z0 + z1) * 0.5f + Mathf.Sin(a) * r * (z1 - z0) * 0.5f);
            }
            return ring;
        }

        static void Fill(Cells cells, Vector2Int cell, float y, Vector2[] ring)
        {
            var middle = ring.Aggregate(Vector2.zero, (a, b) => a + b) / ring.Length;
            for (int i = 0; i < ring.Length; i++) cells.Flat(cell, y, middle, ring[i], ring[(i + 1) % ring.Length]);
        }

        static readonly (float x0, float x1, float y, float z0, float z1)[] Patches =
        {
            (31.87f, 49.25f, 0f, 35.44f, 44.36f), (-39.34f, -20.01f, 0f, 34.64f, 44.53f), (27.64f, 43.47f, 0f, 15.42f, 25.49f), (-44.38f, -27.65f, 0f, 3.35f, 11.78f), (17.68f, 29.43f, 0f, 3.15f, 11.46f), (-66.54f, -57.77f, 0f, 9.03f, 23.33f),
            (58.67f, 66.38f, 0f, 31.73f, 44.45f), (19.76f, 39.74f, Rise, -17.09f, -7.75f), (-48.17f, -31.86f, Rise, -34.08f, -25.6f), (32.14f, 47.5f, Rise, -47.36f, -37.79f), (-58.2f, -48.95f, Rise, -15.89f, -4.29f),
        };

        // black ice where the melt froze again, each patch its own ground for the tyres, in a crust of old snow
        static void Ice(Transform root)
        {
            var look = Copy("M_Park_Uludag_Ice", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/Palette_ParkSki_Ice.mat"));
            var slippery = AssetDatabase.LoadAssetAtPath<DriveSurface>("Assets/_Game/Art/Arenas/ParkSki_Ice.asset");
            var crust = new Cells();
            for (int i = 0; i < Patches.Length; i++)
            {
                var (x0, x1, y, z0, z1) = Patches[i];
                var ice = new Cells();
                Fill(ice, White, 0.026f, Blob(x0, x1, z0, z1, i + 1));
                Fill(crust, White, y + 0.018f, Blob(x0, x1, z0, z1, i + 1, 1.07f));
                var go = Show(root, "Ice", Keep(ice.Loose("Ice" + i), Assets), false, look);
                go.transform.localPosition = new Vector3(0f, y, 0f);
                go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                DriveSurfaceTag.Set(go, slippery);
            }
            // what the plough left along the edges
            var random = new System.Random(4);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            void Left(float x, float z, float y, bool alongX)
            {
                float a = Next(2.4f, 5f), b = Next(0.7f, 1.5f);
                Fill(crust, White, y + 0.02f, Blob(x - (alongX ? a : b), x + (alongX ? a : b), z - (alongX ? b : a), z + (alongX ? b : a), random.Next(60)));
            }
            foreach (int s in new[] { -1, 1 })
            {
                for (float z = 2f; z < 47f; z += Next(5f, 9f)) Left(s * (LowerX - 0.3f), z, 0f, false);
                for (float z = -49f; z < -6f; z += Next(5f, 9f)) Left(s * (UpperX - 0.3f), z, Rise, false);
                for (float x = 10f; x < 66f; x += Next(6f, 9f)) Left(s * x, South - 0.1f, 0f, true);
                for (float x = 24f; x < 58f; x += Next(6f, 9f)) Left(s * x, North + 0.2f, Rise, true);
                for (float x = 12f; x < 58f; x += Next(6f, 10f)) Left(s * x, Step + 0.3f, 0f, true);
                for (float x = 13f; x < 58f; x += Next(6f, 10f)) Left(s * x, Step - 1.6f, Rise, true);
            }
            Show(root, "Crust", Keep(crust.Loose("Crust"), Assets), false, snow);
        }

        // ---------- snow, heaped ----------

        // a smooth skin through cross sections
        sealed class Heap
        {
            readonly List<Vector3> points = new();
            readonly List<int> triangles = new();

            public void Skin(IReadOnlyList<Vector3[]> sections)
            {
                int from = points.Count, wide = sections[0].Length;
                foreach (var s in sections) points.AddRange(s);
                for (int i = 0; i < sections.Count - 1; i++)
                    for (int k = 0; k < wide - 1; k++)
                    {
                        int a = from + i * wide + k, b = a + 1, c = a + wide, e = c + 1;
                        bool flip = Vector3.Cross(points[b] - points[a], points[c] - points[a]).y < 0f;
                        triangles.AddRange(flip ? new[] { a, c, b, b, c, e } : new[] { a, b, c, b, e, c });
                    }
            }

            public void Mound(Vector3 foot, float rx, float rz, float high, int seed)
            {
                var rings = new List<Vector3[]>();
                foreach (var (r, h) in new[] { (1f, -0.04f), (0.93f, 0.28f), (0.76f, 0.62f), (0.5f, 0.88f), (0.24f, 0.98f), (0.001f, 1f) })
                {
                    var ring = new Vector3[19];
                    for (int i = 0; i < 19; i++)
                    {
                        float a = i % 18 * Mathf.PI / 9f, w = 1f + 0.12f * Mathf.Sin(a * 3f + seed) + 0.07f * Mathf.Sin(a * 5f + seed * 2f);
                        ring[i] = foot + new Vector3(Mathf.Cos(a) * rx * r * w, h * high * (h < 0f ? 1f : 1f + 0.1f * Mathf.Sin(a * 2f + seed) * (1f - h)), Mathf.Sin(a) * rz * r * w);
                    }
                    rings.Add(ring);
                }
                Skin(rings);
            }

            public Mesh Loose(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = points.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(points);
                mesh.SetUVs(0, points.Select(_ => new Vector2((White.x + 0.5f) / 16f, (White.y + 0.5f) / 16f)).ToList());
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // a ploughed bank along a line of its inner foot; the outside lies to the left of the way it runs. Its outer foot goes down to the land.
        static void Bank(Heap heap, Vector2[] corners, float inner, Func<float, float, float> land, float high, int seed)
        {
            // corners taken round
            var line = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Length - 1; i++)
            {
                Vector2 a = corners[i] + (corners[i - 1] - corners[i]).normalized * 3.4f, b = corners[i] + (corners[i + 1] - corners[i]).normalized * 3.4f;
                for (int k = 0; k <= 5; k++) line.Add(Vector2.Lerp(Vector2.Lerp(a, corners[i], k / 5f), Vector2.Lerp(corners[i], b, k / 5f), k / 5f));
            }
            line.Add(corners[^1]);
            var path = new List<Vector2>();
            for (int i = 0; i < line.Count - 1; i++)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(line[i], line[i + 1]) / 1.7f));
                for (int k = 0; k < n; k++) path.Add(Vector2.Lerp(line[i], line[i + 1], k / (float)n));
            }
            path.Add(line[^1]);
            var sections = new List<Vector3[]>();
            float along = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) along += Vector2.Distance(path[i - 1], path[i]);
                var way = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var out1 = Vector2.Perpendicular(way);
                float Noise(float scale, float shift) => Mathf.PerlinNoise(along / scale + seed * 3.7f, shift + seed);
                float end = Mathf.Clamp01(Mathf.Min(i, path.Count - 1 - i) / 2f), top = high * (0.68f + 0.7f * Noise(6.5f, 1.3f)) * Mathf.Lerp(0.15f, 1f, end);
                float back = 0.45f * Noise(4f, 7.1f);
                var section = new List<Vector3>();
                foreach (var (o, h) in new[] { (0f, -0.03f), (0.22f, 0.34f), (0.7f, 0.72f), (1.35f, 0.96f), (2.1f, 1f), (3.1f, 0.74f), (4.4f, 0.3f), (5.8f, -0.12f) })
                {
                    var p = path[i] + out1 * (o + back * Mathf.Clamp01(o * 2f + 0.5f));
                    float ground = Mathf.Lerp(inner, land(p.x, p.y), Mathf.Clamp01((o - 1f) / 3.4f));
                    section.Add(new Vector3(p.x, ground + (h < 0f ? h : h * top * (1f + 0.25f * (Mathf.PerlinNoise(p.x * 0.8f + seed, p.y * 0.8f) - 0.5f))), p.y));
                }
                sections.Add(section.ToArray());
            }
            heap.Skin(sections);
        }

        static void Banks(Transform root, Transform solid, Func<float, float, float> land)
        {
            var heap = new Heap();
            var cold = Surface("Snow");
            Bank(heap, new Vector2[] { new(Gate + 0.3f, South), new(LowerX, South), new(LowerX, Step - 0.3f), new(UpperX - 0.4f, Step - 0.3f) }, 0f, land, 1.35f, 1);
            Bank(heap, new Vector2[] { new(-UpperX + 0.4f, Step - 0.3f), new(-LowerX, Step - 0.3f), new(-LowerX, South), new(-Gate - 0.3f, South) }, 0f, land, 1.35f, 2);
            Bank(heap, new Vector2[] { new(UpperX, Step - 1.6f), new(UpperX, North), new(-UpperX, North), new(-UpperX, Step - 1.6f) }, Rise, land, 1.3f, 3);
            foreach (int s in new[] { -1, 1 })
            {
                Solid(solid, "Bank", new Vector3(s * (LowerX + Gate) * 0.5f, 1.8f, South + 1.2f), new Vector3(LowerX - Gate + 2.4f, 4.6f, 2f), cold);
                Solid(solid, "Bank", new Vector3(s * (LowerX + 1.2f), 1.8f, (South + Step) * 0.5f), new Vector3(2f, 4.6f, South - Step + 4f), cold);
                Solid(solid, "Bank", new Vector3(s * (LowerX + UpperX) * 0.5f, 1.8f, Step - 1.5f), new Vector3(LowerX - UpperX + 2f, 4.6f, 2f), cold);
                Solid(solid, "Bank", new Vector3(s * (UpperX + 1.2f), 4.2f, (North + Step) * 0.5f - 1f), new Vector3(2f, 4.6f, Step - North), cold);
                foreach (var (x, y, z, yaw) in new[] { (LowerX, 1.8f, South, 45f), (LowerX, 1.8f, Step - 0.3f, -45f), (UpperX, 4.2f, North, -45f) })
                    Solid(solid, "Bank", new Vector3(s * (x - 0.4f), y, z + (z > 0f ? -0.4f : 0.4f)), new Vector3(4.6f, 4.6f, 1.6f), cold, Quaternion.Euler(0f, s * yaw, 0f));
                // the heaps the plough pushed into the corners
                foreach (var (x, y, z, r, h) in new[] { (56f, 0f, 1.6f, 4.1f, 2f), (56.2f, Rise, -48.4f, 2.46f, 1.9f) })
                {
                    heap.Mound(new Vector3(s * x, y, z), r, 2.46f, h, s + 3);
                    Solid(solid, "Heap", new Vector3(s * x, y + h * 0.5f, z), new Vector3(r * 1.7f, h, 4.2f), cold);
                }
                heap.Skin(Cap(new Vector3(s * 8.62f, 3.36f, -16f), new Vector3(s * 8.62f, 3.36f, -3.1f), 1.3f, 0.34f));
                heap.Skin(Cap(new Vector3(s * 8f, 3.36f, -2.62f), new Vector3(s * 60f, 3.36f, -2.62f), 1.3f, 0.36f));
            }
            Solid(solid, "Bank", new Vector3(0f, 4.2f, North - 1.2f), new Vector3(UpperX * 2f + 4f, 4.6f, 2f), cold);
            // small drifts on the islands
            int n = 0;
            foreach (var (x0, x1, z0, z1, up) in Islands)
                heap.Mound(new Vector3((x0 + x1) * 0.5f, (up ? Rise : 0f) + 0.13f, (z0 + z1) * 0.5f), (x1 - x0) * 0.4f, (z1 - z0) * 0.4f, 0.3f, ++n);
            Show(root, "Snow banks", Keep(heap.Loose("SnowBanks"), Assets), true, snow);
        }

        // snow lying along a wall's top
        static List<Vector3[]> Cap(Vector3 a, Vector3 b, float wide, float high)
        {
            var sections = new List<Vector3[]>();
            var way = (b - a).normalized;
            var side = new Vector3(way.z, 0f, -way.x);
            int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                float h = high * (0.75f + 0.5f * Mathf.PerlinNoise(p.x * 0.35f + 9f, p.z * 0.35f)) * (i == 0 || i == n ? 0.5f : 1f), w = wide * 0.5f;
                sections.Add(new[] { p - side * w - Vector3.up * 0.04f, p - side * (w + 0.05f) + Vector3.up * h * 0.5f, p - side * w * 0.6f + Vector3.up * h * 0.95f, p + Vector3.up * h, p + side * w * 0.6f + Vector3.up * h * 0.95f, p + side * (w + 0.05f) + Vector3.up * h * 0.5f, p + side * w - Vector3.up * 0.04f });
            }
            return sections;
        }

        // ---------- walls and the gate ----------

        static void Walls(Transform root, Transform solid)
        {
            var c = new Cells();
            var stone = Surface("Stone");
            foreach (int s in new[] { -1, 1 })
            {
                // the terrace's wall: field stone between timber piers under a coping
                c.Masonry(new Vector3(s * 34f, 1.6f, -2.62f), new Vector3(52f, 3.3f, 1f), null, 0.55f, 1.5f);
                c.Box(new Vector3(s * 34f, 3.3f, -2.62f), new Vector3(52.2f, 0.14f, 1.24f), Kerb, null, true);
                for (int i = 0; i <= 13; i++) c.Box(new Vector3(s * (8.7f + i * 3.92f), 1.66f, -2.1f), new Vector3(0.36f, 3.3f, 0.3f), WoodDark);
                c.Box(new Vector3(s * 34f, 0.62f, -2.04f), new Vector3(51f, 0.26f, 0.16f), Wood, null, true);
                Solid(solid, "Terrace wall", new Vector3(s * 34f, 2.05f, -2.62f), new Vector3(52f, 4.1f, 1.16f), stone);
                c.Masonry(new Vector3(s * 8.62f, 1.6f, -9.6f), new Vector3(1f, 3.3f, 12.9f), null, 0.55f, 1.4f);
                c.Box(new Vector3(s * 8.62f, 3.3f, -9.6f), new Vector3(1.24f, 0.14f, 13.1f), Kerb, null, true);
                Solid(solid, "Ramp wall", new Vector3(s * 8.62f, 2.05f, -9.6f), new Vector3(1.16f, 4.1f, 12.9f), stone);
                // a heavy post with a lantern at the ramp's top and foot
                foreach (float z in new[] { -2.62f, -16.1f }) c.Masonry(new Vector3(s * 8.62f, 2.1f, z), new Vector3(1.24f, 4.2f, 1.24f), null, 0.55f, 0.8f);
                // the gate's piers
                c.Masonry(new Vector3(s * (Gate + 0.2f), 1.5f, South + 1f), new Vector3(1.4f, 3f, 1.4f), null, 0.5f, 0.9f);
                c.Box(new Vector3(s * (Gate + 0.2f), 3.08f, South + 1f), new Vector3(1.7f, 0.18f, 1.7f), Kerb, null, true);
            }
            Show(root, "Walls", Keep(c.Loose("Walls"), Assets), true, ParkKit.Ground);

            var g = new Shape();
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float z in new[] { -2.62f, -16.1f })
                {
                    g.Box(new Vector3(s * 8.62f, 4.5f, z), new Vector3(0.5f, 0.56f, 0.5f), Warm, null, 0.5f, 1.8f);
                    g.Box(new Vector3(s * 8.62f, 4.86f, z), new Vector3(0.8f, 0.16f, 0.8f), Coal, null, 0.4f);
                }
                g.Box(new Vector3(s * 5.4f, 0.55f, South + 1f), new Vector3(0.5f, 1.1f, 0.5f), Amber, null, 0.4f);
                for (int i = 0; i < 6; i++) g.Box(new Vector3(s * (4.8f - i * 0.84f), 1f, South + 1f), new Vector3(0.84f, 0.22f, 0.12f), i % 2 == 0 ? Red : Cream, null, 0.45f);
            }
            Show(root, "Gate", Keep(g.Loose("Gate"), Assets), true, CoatBaker.Coat(true));
            Solid(solid, "Gate", new Vector3(0f, 1.8f, South + 1f), new Vector3(Gate * 2f + 1f, 4.6f, 0.6f), Surface("Metal"));
        }

        // ---------- what stands on the terraces ----------

        static void Things(Transform root, Transform solid)
        {
            var s = new Shape();
            foreach (var (x, y, z, yaws) in new[]
            {
                (10.4f, 0f, 30f, new[] { 0f, 180f }), (-10.4f, 0f, 30f, new[] { 0f, 180f }), (56.8f, 0f, 30f, new[] { 0f, 180f }), (-56.8f, 0f, 30f, new[] { 0f, 180f }), (-50f, 0f, 14f, new[] { 90f, -90f }),
                (24f, Rise, -21.4f, new[] { 90f, -90f }), (-22.2f, Rise, -35.6f, new[] { 0f }), (22.2f, Rise, -35.6f, new[] { 0f }),
            })
            {
                Mast(s, new Vector3(x, y + 0.1f, z), 7.6f, yaws);
                Solid(solid, "Mast", new Vector3(x, y + 2.4f, z), new Vector3(0.46f, 5.2f, 0.46f), Surface("Metal"));
            }
            Show(root, "Masts", Keep(s.Loose("Masts"), Assets), true, CoatBaker.Coat(true));

            var firs = new List<(string, Vector3, float, float)>();
            string Fir(int i) => $"Assets/_Game/ParkGen/Kit/Plants/Snowed_{new[] { "Spruce0", "Spruce1", "Pine0" }[i % 3]}.prefab";
            int n = 0;
            foreach (var (x, y, z, high) in new[] { (-48.4f, 0f, 14f, 5.6f), (-51.8f, 0f, 13.6f, 4.6f), (24f, Rise, -19f, 5f), (24f, Rise, -23.6f, 5.8f), (-24f, Rise, -23.4f, 6f) })
            {
                firs.Add((Fir(n % 2), new Vector3(x, y + 0.1f, z), n++ * 73f, high));
                Solid(solid, "Trunk", new Vector3(x, y + 1.6f, z), new Vector3(0.6f, 3.2f, 0.6f), Surface("Wood"));
            }
            Merged(root, "Island firs", Assets, true, firs, 0);
        }

        static void Cage(Transform root, Transform solid)
        {
            foreach (int s in new[] { -1, 1 })
            {
                Unseen(solid, "Shell X", new Vector3(s * (LowerX + 1.8f), 14f, 23f), new Vector3(2f, 30f, 56f));
                Unseen(solid, "Shell step", new Vector3(s * (LowerX + UpperX + 2f) * 0.5f, 14f, Step - 2f), new Vector3(LowerX - UpperX + 2f, 30f, 2f));
                Unseen(solid, "Shell X", new Vector3(s * (UpperX + 1.8f), 14f, -29f), new Vector3(2f, 30f, 52f));
            }
            Unseen(solid, "Shell Z", new Vector3(0f, 14f, South + 1.8f), new Vector3(142f, 30f, 1.8f));
            Unseen(solid, "Shell Z", new Vector3(0f, 14f, North - 1.8f), new Vector3(126f, 30f, 2f));
            Lid(root, -LowerX - 3f, LowerX + 3f, North - 3f, South + 3f);
        }
    }
}
