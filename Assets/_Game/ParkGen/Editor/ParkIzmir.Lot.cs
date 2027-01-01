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
    // the rings: bays, roads and the train's track round a kiosk, inside the fair's fence. In metres from ParkingMode's middle.
    public static partial class ParkIzmir
    {
        // from the middle out, as in ArtSource/Maps/_build/ParkFair.py
        const float Kiosk = 6f, BaysA = 12.6f, RoadA = 20.6f, BaysB = 26.6f, TrackIn = 26.6f, TrackOut = 33f, Rail = 29.8f, Gauge = 1.2f, BaysC = 39f, RoadB = 47f, BaysD = 53f, Fence = 53.94f, Spoke = 4f;
        const int Sides = 32;
        const float SideLength = 10.63f;
        static string Assets => Folder + "/Izmir_Meshes.asset";
        static Vector2Int C(int x, int y) => new(x, y);
        static readonly Vector2Int Worn = C(5, 11), Flag = C(11, 4), Ballast = C(9, 6), Sleeper = C(12, 13), Brick = C(6, 3);
        static readonly Color32 Rose = new(246, 92, 150, 255), Aqua = new(70, 214, 220, 255), Gold = new(255, 196, 84, 255), Violet = new(120, 84, 190, 255), Navy = new(38, 50, 104, 255), Wood = new(150, 98, 54, 255), Brass = new(222, 170, 76, 255), Glow = new(255, 214, 142, 255);

        // degrees from +Z toward +X
        static Vector2 On(float turn, float r) => new(Mathf.Sin(turn * Mathf.Deg2Rad) * r, Mathf.Cos(turn * Mathf.Deg2Rad) * r);
        static Vector3 At(float turn, float r, float y = 0f) => new(Mathf.Sin(turn * Mathf.Deg2Rad) * r, y, Mathf.Cos(turn * Mathf.Deg2Rad) * r);
        static readonly Vector3[] Ways = { Vector3.left, Vector3.back, Vector3.right, Vector3.forward };

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Fair");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);

            Layout(hall);
            Ground(hall, solid);
            var s = new Shape();
            var bulbs = new Cells();
            Middle(solid, s, bulbs);
            Strings(solid, s, bulbs);
            Edge(root.transform, solid, s, bulbs);
            Booths(solid, s);
            Show(root.transform, "Fair things", Keep(s.Loose("FairThings"), Assets), true, CoatBaker.Coat(true));
            Show(root.transform, "Bulbs", Keep(bulbs.Loose("StringBulbs"), Assets), false, Bulbs("Strings", root.transform.TransformPoint(Vector3.up * 12.5f), Vector3.up, 0.085f, 0f, 0.45f, 0.5f, 0.35f));
            var rig = new GameObject("Rig").AddComponent<ParkFairRig>();
            rig.transform.SetParent(root.transform, false);
            var (lamps, lights) = Crossings(root.transform, solid);
            var cars = Train(root.transform);
            var rides = Rides(root.transform);
            Vector3 World(Vector3 p) => root.transform.TransformPoint(p);
            rig.Configure(hall, cars, World(Vector3.zero), World(Vector3.left * Rail), World(Vector3.back * Rail), Ways.Select(w => World(w * Rail)).ToArray(), lamps, lights, 16.6f, 43f,
                rides.wheel, rides.cabins, World(Hub), Vector3.forward, rides.carousel, World(Carousel));
            Lights(root.transform);
            City(root.transform, road);
            Lid(root.transform, -59f, 59f, -59f, 59f);
            Links(hall);
            return Check(hall);
        }

        static Material Bulbs(string name, Vector3 centre, Vector3 axis, float radial, float swirl, float speed, float duty, float dim, float glow = 4.6f)
        {
            var m = Copy("M_Park_Izmir_Bulbs" + name, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkFair_BulbsStrings.mat"));
            m.SetFloat("_Glow", glow);
            m.SetVector("_Centre", centre);
            m.SetVector("_Axis", axis);
            m.SetFloat("_Radial", radial);
            m.SetFloat("_Swirl", swirl);
            m.SetFloat("_Speed", speed);
            m.SetFloat("_Duty", duty);
            m.SetFloat("_Dim", dim);
            EditorUtility.SetDirty(m);
            return m;
        }

        // colours of the strings' bulbs
        static readonly Vector2Int[] Sweets = { C(0, 6), C(5, 10), C(12, 10), C(9, 7), C(14, 10), C(6, 10), C(10, 10) };

        // ---------- bays and starts, as in Map_Park_Fair ----------

        static void Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            float[] quarters = { -90f, 180f, 90f, 0f };
            void Arc(float quarter, float r, int each, float from, float step, bool outward)
            {
                for (int i = 0; i < each; i++)
                {
                    var way = At(quarter - from - i * step, 1f);
                    bays.Add(new ParkingHallView.Bay { position = way * r, into = outward ? way : -way, indicators = Array.Empty<Renderer>() });
                }
            }
            foreach (float q in quarters) Arc(q, 9.6f, 3, 15f, 30f, false);
            foreach (float q in quarters)
            {
                Arc(q, 23.6f, 7, 18f, 9f, true);
                Arc(q, 36f, 13, 10.8f, 5.7f, false);
                Arc(q, 50f, 19, 9f, 4f, true);
            }
            hall.Bays = bays.ToArray();
            hall.Starts = new (float x, float z, float fx, float fz)[]
            {
                (-15.34f, -6.35f, 0.3827f, -0.9239f), (15.34f, 6.35f, -0.3827f, 0.9239f), (6.35f, -15.34f, 0.9239f, 0.3827f), (-6.35f, 15.34f, -0.9239f, -0.3827f), (-6.35f, -15.34f, 0.9239f, -0.3827f), (6.35f, 15.34f, -0.9239f, 0.3827f),
                (15.34f, -6.35f, 0.3827f, 0.9239f), (-15.34f, 6.35f, -0.3827f, -0.9239f), (-43f, 0f, 0f, -1f), (0f, -43f, 1f, 0f), (43f, 0f, 0f, 1f), (0f, 43f, -1f, 0f),
            }.Select(p => new ParkingHallView.StartPose { position = new Vector3(p.x, 0.6f, p.z), forward = new Vector3(p.fx, 0f, p.fz) }).ToArray();
        }

        // ---------- ground ----------

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), extras = new(), paint = new(), marks = new();
            // a ring in four quarters between the spokes; whole where no spoke crosses it
            void Ring(Vector2Int cell, float r0, float r1, int steps, bool whole = false)
            {
                for (int q = 0; q < 4; q++)
                    for (int i = 0; i < steps; i++)
                    {
                        Vector3 P(float t, float r)
                        {
                            float edge = whole ? 0f : Mathf.Asin(Spoke / r) * Mathf.Rad2Deg;
                            return At(q * 90f + Mathf.Lerp(edge, 90f - edge, t), r);
                        }
                        float a = i / (float)steps, b = (i + 1f) / steps;
                        floor.Face(cell, P(a, r0), P(a, r1), P(b, r1), P(b, r0));
                    }
            }
            void Way(Vector2Int cell, float r0, float r1)
            {
                for (int q = 0; q < 4; q++)
                    for (float u = -Spoke; u < Spoke - 0.1f; u += 2f)
                    {
                        Vector3 P(float x, float r) => Quaternion.Euler(0f, q * 90f, 0f) * new Vector3(x, 0f, Mathf.Sqrt(r * r - x * x));
                        floor.Face(cell, P(u, r0), P(u, r1), P(u + 2f, r1), P(u + 2f, r0));
                    }
            }
            for (int i = 0; i < 48; i++) floor.Face(Flag, Vector3.zero, At(i * 7.5f, Kiosk + 0.2f), At((i + 1) * 7.5f, Kiosk + 0.2f));
            Ring(Worn, Kiosk + 0.2f, BaysA, 12, true);
            Ring(Flag, BaysA, RoadA, 16, true);
            Ring(Worn, RoadA, BaysB, 18);
            Way(Flag, RoadA, TrackIn + 0.6f);
            Ring(Ballast, TrackIn, TrackOut, 24);
            Way(Brick, TrackIn + 0.6f, TrackOut - 0.6f);
            Way(Flag, TrackOut - 0.6f, BaysC);
            Ring(Worn, TrackOut, BaysC, 28);
            Ring(Flag, BaysC, RoadB, 32, true);
            Ring(Worn, RoadB, BaysD, 36);
            Way(Flag, RoadB, BaysD);
            Ring(Flag, BaysD, 56f, 32, true);

            // flat stones between road and bays; not a kerb, cars cross them
            void Edge(float r, bool whole = false)
            {
                for (int q = 0; q < 4; q++)
                {
                    float edge = whole ? 0f : Mathf.Asin(Spoke / r) * Mathf.Rad2Deg;
                    int n = Mathf.RoundToInt(r * 0.9f);
                    for (int i = 0; i < n; i++)
                    {
                        float a = q * 90f + Mathf.Lerp(edge, 90f - edge, i / (float)n), b = q * 90f + Mathf.Lerp(edge, 90f - edge, (i + 1f) / n);
                        extras.Face(Kerb, At(a, r - 0.16f, 0.014f), At(a, r + 0.16f, 0.014f), At(b, r + 0.16f, 0.014f), At(b, r - 0.16f, 0.014f));
                    }
                }
            }
            Edge(BaysA, true);
            foreach (float r in new[] { RoadA, TrackIn, TrackOut, BaysC, RoadB }) Edge(r);

            // the track: sleepers, two rails; boards between them where the roads cross
            for (int i = 0; i < 168; i++)
            {
                float a = i * 360f / 168f, off = Mathf.Abs(Mathf.DeltaAngle(a, Mathf.Round(a / 90f) * 90f)) * Mathf.Deg2Rad * Rail;
                if (off > Spoke + 0.3f) extras.Box(At(a, Rail, 0.02f), new Vector3(0.26f, 0.08f, 2.3f), Sleeper, Quaternion.Euler(0f, a, 0f));
            }
            foreach (float side in new[] { -Gauge * 0.5f, Gauge * 0.5f })
                for (int i = 0; i < 90; i++)
                {
                    float a = i * 4f, r = Rail + side;
                    foreach (var (r0, y0, r1, y1) in new[] { (r - 0.05f, 0f, r - 0.05f, 0.1f), (r - 0.05f, 0.1f, r + 0.05f, 0.1f), (r + 0.05f, 0.1f, r + 0.05f, 0f) })
                        extras.Face(C(10, 0), At(a, r0, y0), At(a, r1, y1), At(a + 4f, r1, y1), At(a + 4f, r0, y0));
                }
            foreach (var w in Ways)
                foreach (float r in new[] { Rail - 1f, Rail, Rail + 1f })
                    for (int i = -3; i <= 3; i++) extras.Box(w * r + Quaternion.LookRotation(w) * new Vector3(i * 1.14f, 0.03f, 0f), new Vector3(1.1f, 0.09f, r == Rail ? 0.9f : 0.7f), Sleeper, Quaternion.LookRotation(w));

            Bays(hall.Bays, paint, extras, marks, _ => true);
            ParkKit.Wear(hall, Assets);
            Stripes(paint, marks);
            var go = Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            DriveSurfaceTag.Set(go, Surface("Asphalt"));
            Show(hall.transform, "Edges and track", Keep(extras.Loose("Edges"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));
            BayLamps(hall, hall.Bays.Select(b => b.position + b.into * 2.85f + Vector3.Cross(Vector3.up, b.into) * 1.35f).ToArray(), Assets);
            Solid(solid, "Floor slab", new Vector3(0f, -2.03f, 0f), new Vector3(116f, 4f, 116f), Surface("Asphalt")).AddComponent<Cameras.CameraPassThrough>();
        }

        static void Stripes(Cells paint, Cells marks)
        {
            // round the roundabout one way, both ways round the outer road
            foreach (float t in new[] { 45f, 135f, 225f, 315f }) Arrow(paint, On(t, 16.6f), On(t - 90f, 1f));
            for (int i = 0; i < 90; i++)
                paint.Face(White, At(i * 4f, 42.93f, PaintHeight), At(i * 4f, 43.07f, PaintHeight), At(i * 4f + 1.8f, 43.07f, PaintHeight), At(i * 4f + 1.8f, 42.93f, PaintHeight));
            foreach (float t in new[] { 22f, 68f, 112f, 158f, 202f, 248f, 292f, 338f })
            {
                Arrow(paint, On(t, 41f), On(t + 90f, 1f));
                Arrow(paint, On(t, 45f), On(t - 90f, 1f));
            }
            // a stop line either side of the track
            foreach (var w in Ways)
                foreach (float r in new[] { TrackIn - 0.4f, TrackOut + 0.4f })
                {
                    Vector2 m = new(w.x * r, w.z * r), side = new(w.z, -w.x);
                    paint.Line(m - side * 3.8f, m + side * 3.8f, 0.36f, PaintHeight, White);
                }
            foreach (var (r, w) in new[] { (15.4f, 0.26f), (17f, 0.3f), (18.2f, 0.26f), (40.4f, 0.26f), (41.9f, 0.3f), (44.2f, 0.3f), (45.7f, 0.26f) })
                for (int part = 0; part < 4; part++)
                    marks.Skid(Enumerable.Range(0, 25).Select(i => On(part * 90f + i * 3.9f + r * 7f, r + 0.25f * Mathf.Sin(i * 0.5f + r))).ToArray(), 0.24f, w);
        }

        // ---------- striped roofs, stars ----------

        static void Facing(Shape s, Color32 colour, float smooth, float lamp, Vector3 toward, params Vector3[] p)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), toward) < 0f) Array.Reverse(p);
            s.Face(colour, smooth, lamp, p);
        }

        // a cone of cloth in two colours, a scalloped edge hanging from it; lit a little from inside
        static void Tent(Shape s, Vector3 at, float r, float eave, float top, int sides, Color32 a, Color32 b, float lamp = 0.25f, float turn = 0f, bool under = true)
        {
            for (int i = 0; i < sides; i++)
            {
                float t0 = turn + i * 360f / sides, t1 = turn + (i + 1) * 360f / sides, tm = (t0 + t1) * 0.5f;
                var colour = i % 2 == 0 ? a : b;
                Vector3 out1 = At(tm, 1f), p = at + At(t0, r, eave), q = at + At(t1, r, eave), k = Mathf.Lerp(eave, top, 0.42f) * Vector3.up, p1 = at + At(t0, r * 0.5f) + k, q1 = at + At(t1, r * 0.5f) + k, tip = at + Vector3.up * top;
                Facing(s, colour, 0.2f, lamp, out1 + Vector3.up, p, q, q1, p1);
                Facing(s, colour, 0.2f, lamp, out1 + Vector3.up, p1, q1, tip);
                Vector3 low = at + At(tm, r * 1.01f, eave - 0.42f);
                foreach (int f in new[] { 1, -1 }) Facing(s, colour, 0.2f, lamp, out1 * f, p, q, low);
                if (under) Facing(s, colour, 0.2f, lamp + 0.3f, Vector3.down, p, q, tip - Vector3.up * (top - eave) * 0.4f);
            }
            s.Bar(at + Vector3.up * (top - 0.1f), at + Vector3.up * (top + 0.7f), 0.07f, 0.05f, Brass, 6, 0.6f);
            s.Turned(at + Vector3.up * (top + 0.8f), Quaternion.identity, 8, 0.6f, 1.6f, (0f, -0.2f, Gold), (0.2f, 0f, Gold), (0f, 0.2f, Gold));
        }

        static void Star(Shape s, Vector3 at, Quaternion turn, float r, Color32 colour, float lamp)
        {
            foreach (int f in new[] { 1, -1 })
                for (int i = 0; i < 10; i++)
                {
                    Vector3 P(int k) => at + turn * new Vector3(Mathf.Sin(k * Mathf.PI / 5f) * (k % 2 == 0 ? r : r * 0.42f), Mathf.Cos(k * Mathf.PI / 5f) * (k % 2 == 0 ? r : r * 0.42f), 0f);
                    Facing(s, colour, 0.5f, lamp, turn * Vector3.forward * f, at + turn * Vector3.forward * (f * r * 0.24f), P(i), P(i + 1));
                }
        }

        static void Bulb(Cells c, Vector3 at, float size, int which)
        {
            var cell = Sweets[(which % Sweets.Length + Sweets.Length) % Sweets.Length];
            float r = size * 0.72f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = at + At(i * 90f, r), b = at + At(i * 90f + 90f, r);
                c.Face(cell, b, at + Vector3.up * r, a);
                c.Face(cell, a, at + Vector3.down * r, b);
            }
        }

        // ---------- the kiosk in the middle, the strings from its mast ----------

        static void Middle(Transform solid, Shape s, Cells bulbs)
        {
            var c = new Cells();
            c.Island(Enumerable.Range(0, 40).Select(i => On(i * 9f, Kiosk)).ToArray(), 0.16f, Flag);
            var go = Show(solid.parent, "Island", Keep(c.Loose("Island"), Assets), false, ParkKit.Ground);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            DriveSurfaceTag.Set(go, Surface("Stone"));
            // a railing round it
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = At(i * 22.5f, 5f), q = At(i * 22.5f + 22.5f, 5f);
                s.Box(p + Vector3.up * 0.6f, new Vector3(0.16f, 0.9f, 0.16f), Cream, Quaternion.Euler(0f, i * 22.5f, 0f), 0.4f);
                foreach (float y in new[] { 0.5f, 0.92f }) s.Bar(p + Vector3.up * y, q + Vector3.up * y, 0.05f, 0.05f, Brass, 6, 0.6f);
                Solid(solid, "Railing", (p + q) * 0.5f + Vector3.up * 0.55f, new Vector3(Vector3.Distance(p, q) + 0.1f, 1f, 0.3f), Surface("Metal"), Quaternion.Euler(0f, i * 22.5f + 11.25f, 0f));
            }
            // eight-sided, windows lit, a striped roof
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f, b = a + 45f, m = a + 22.5f;
                Vector3 P(float t, float r, float y) => At(t, r, y);
                Facing(s, i % 2 == 0 ? Rose : Cream, 0.4f, 0f, At(m, 1f), P(a, 2.5f, 0.1f), P(b, 2.5f, 0.1f), P(b, 2.5f, 1.2f), P(a, 2.5f, 1.2f));
                Facing(s, Glow, 0.6f, 1.1f, At(m, 1f), P(a, 2.4f, 1.2f), P(b, 2.4f, 1.2f), P(b, 2.4f, 2.7f), P(a, 2.4f, 2.7f));
                Facing(s, Navy, 0.4f, 0f, At(m, 1f), P(a, 2.5f, 2.7f), P(b, 2.5f, 2.7f), P(b, 2.5f, 3.3f), P(a, 2.5f, 3.3f));
                s.Box(At(a, 2.48f, 1.7f), new Vector3(0.18f, 3.2f, 0.18f), Cream, Quaternion.Euler(0f, a, 0f), 0.4f);
                s.Box(At(m, 2.52f, 1.2f), new Vector3(2.1f, 0.1f, 0.5f), Wood, Quaternion.Euler(0f, m, 0f), 0.3f);
            }
            Tent(s, Vector3.zero, 3.6f, 3.2f, 5.4f, 16, Red, Cream, 0.45f);
            Solid(solid, "Kiosk", new Vector3(0f, 1.8f, 0f), new Vector3(4.6f, 3.6f, 4.6f), Surface("Wood"));
            // the mast, a star on it
            s.Bar(new Vector3(0f, 5f, 0f), new Vector3(0f, 12.6f, 0f), 0.2f, 0.12f, Cream, 10, 0.5f);
            for (int i = 0; i < 5; i++) s.Turned(new Vector3(0f, 6.4f + i * 1.3f, 0f), Quaternion.identity, 10, 0.5f, (0.24f, -0.25f, Red), (0.22f, 0.25f, Red));
            foreach (float yaw in new[] { 0f, 90f }) Star(s, new Vector3(0f, 13.7f, 0f), Quaternion.Euler(0f, yaw, 0f), 1.2f, Gold, 2.6f);
        }

        static IEnumerable<Vector3> Poles => Enumerable.Range(0, 4).SelectMany(q => new[] { 18f, 45f, 72f }.Select(a => At(q * 90f + a, 27.2f)));

        static void Strings(Transform solid, Shape s, Cells bulbs)
        {
            int n = 0;
            void String(Vector3 a, Vector3 b, float sag, float every, bool flags)
            {
                int count = Mathf.Max(3, Mathf.RoundToInt(Vector3.Distance(a, b) / every));
                Vector3 P(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                for (int k = 0; k < 6; k++) s.Bar(P(k / 6f), P((k + 1) / 6f), 0.03f, 0.03f, Coal, 3, 0.2f);
                for (int k = 1; k < count; k++) Bulb(bulbs, P(k / (float)count) + Vector3.down * 0.16f, 0.24f, n++);
            }
            var poles = Poles.ToArray();
            for (int i = 0; i < poles.Length; i++)
            {
                var p = poles[i];
                float turn = Quaternion.LookRotation(p).eulerAngles.y;
                // a painted pole on a plinth, its lantern over the bays inside
                s.Box(p + Vector3.up * 0.35f, new Vector3(0.5f, 0.7f, 0.5f), Grey, Quaternion.Euler(0f, turn, 0f), 0.15f, 0f, 0.14f);
                s.Bar(p + Vector3.up * 0.7f, p + Vector3.up * 7.8f, 0.14f, 0.11f, Cream, 8, 0.45f);
                foreach (float y in new[] { 1.6f, 3f, 4.4f }) s.Turned(p + Vector3.up * y, Quaternion.identity, 8, 0.45f, (0.155f, -0.35f, i % 2 == 0 ? Red : Aqua), (0.145f, 0.35f, i % 2 == 0 ? Red : Aqua));
                Vector3 arm = p - p.normalized * 1.3f + Vector3.up * 6.8f;
                s.Bar(p + Vector3.up * 6.7f, arm, 0.06f, 0.06f, Cream, 6, 0.45f);
                s.Turned(arm + Vector3.down * 0.35f, Quaternion.identity, 10, 0.5f, 3f, (0f, -0.36f, Glow), (0.26f, -0.2f, Glow), (0.32f, 0.05f, Glow), (0.2f, 0.26f, Glow));
                s.Turned(arm + Vector3.down * 0.1f, Quaternion.identity, 10, 0.5f, (0.36f, 0f, Navy), (0.1f, 0.24f, Navy), (0f, 0.26f, Navy));
                Solid(solid, "Pole", p + Vector3.up * 2.4f, new Vector3(0.5f, 5f, 0.5f), Surface("Metal"), Quaternion.Euler(0f, turn, 0f));
                String(new Vector3(0f, 12.3f, 0f), p + Vector3.up * 7.7f, 1.6f, 1.5f, false);
                // on to the fence
                var post = At(Mathf.Round((turn - 5.625f) / 11.25f) * 11.25f + 5.625f, 54.1f, 4.2f);
                String(p + Vector3.up * 7.7f, post, 1.1f, 1.7f, false);
                String(p + Vector3.up * 7.4f, poles[(i + 1) % poles.Length] + Vector3.up * 7.4f, 0.9f, 1.6f, false);
            }
        }

        // ---------- the fence and the gate ----------

        static void Edge(Transform root, Transform solid, Shape s, Cells bulbs)
        {
            var c = new Cells();
            Color32[] paints = { Red, Cream, Aqua, Cream, Gold, Cream };
            for (int k = 0; k < Sides; k++)
            {
                float a = k * 11.25f;
                var turn = Quaternion.Euler(0f, a, 0f);
                Vector3 On1(float x, float y, float out1) => turn * new Vector3(x, y, Fence + out1);
                bool gate = k == 16;
                Solid(solid, "Fence", On1(0f, 1.7f, 0.55f), new Vector3(SideLength + 0.5f, 4.4f, 1.1f), Surface("Wood"), turn);
                Unseen(solid, "Shell", On1(0f, 19f, 1.05f), new Vector3(SideLength + 1.2f, 40f, 2f), turn);
                // a post in each corner, a globe on it
                var post = At(a + 5.625f, 54.35f);
                c.Box(post + Vector3.up * 1.6f, new Vector3(0.6f, 3.2f, 0.6f), Flag, Quaternion.Euler(0f, a + 5.625f, 0f));
                c.Box(post + Vector3.up * 3.26f, new Vector3(0.76f, 0.16f, 0.76f), Kerb, Quaternion.Euler(0f, a + 5.625f, 0f), true);
                s.Turned(post + Vector3.up * 3.75f, Quaternion.identity, 10, 0.5f, 3f, (0f, -0.4f, Glow), (0.3f, -0.26f, Glow), (0.4f, 0f, Glow), (0.3f, 0.26f, Glow), (0f, 0.4f, Glow));
                if (gate)
                {
                    // closed for the night: bars and two big stars
                    for (float x = -3.9f; x <= 3.95f; x += 0.39f) s.Box(On1(x, 1.6f, 0.45f), new Vector3(0.1f, 3f + 0.5f * Mathf.Cos(x * 0.4f), 0.1f), Brass, turn, 0.6f);
                    foreach (float y in new[] { 0.35f, 2.6f }) s.Box(On1(0f, y, 0.45f), new Vector3(8f, 0.14f, 0.16f), Brass, turn, 0.6f);
                    foreach (int f in new[] { -1, 1 }) Star(s, On1(f * 1.95f, 1.5f, 0.3f), turn, 0.8f, Gold, 1.6f);
                    continue;
                }
                c.Box(On1(0f, 0.2f, 0.42f), new Vector3(SideLength, 0.8f, 0.5f), Flag, turn);
                const int n = 8;
                float each = (SideLength - 0.6f) / n;
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * each, w = each * 0.47f;
                    var board = new List<Vector2> { new(-w, 0f), new(w, 0f) };
                    for (int j = 0; j <= 4; j++) board.Add(new Vector2(Mathf.Cos(j * Mathf.PI / 4f) * w, 1.75f + Mathf.Sin(j * Mathf.PI / 4f) * 0.42f));
                    s.Slab(On1(x, 0.6f, 0.4f), board.ToArray(), 0.1f, paints[(k * n + i) % paints.Length], turn, 0.35f);
                    if (i % 2 == 0) Star(s, On1(x, 2.15f, 0.34f), turn, 0.26f, Cream, 0.6f);
                }
                foreach (float y in new[] { 1f, 2f }) s.Box(On1(0f, y, 0.5f), new Vector3(SideLength - 0.5f, 0.14f, 0.1f), Wood, turn, 0.2f);
                for (float x = -SideLength * 0.5f + 0.7f; x < SideLength * 0.5f - 0.5f; x += 0.93f) Bulb(bulbs, On1(x, 3.05f, 0.4f), 0.2f, k + Mathf.RoundToInt(x));
                s.Box(On1(0f, 3f, 0.44f), new Vector3(SideLength - 0.4f, 0.08f, 0.08f), Brass, turn, 0.6f);
            }
            Show(root, "Fence foot", Keep(c.Loose("FenceFoot"), Assets), true, ParkKit.Ground);

            // the gate's two towers and the arch between them
            foreach (int f in new[] { -1, 1 })
            {
                var at = new Vector3(f * 5.2f, 0f, -53.2f);
                for (int i = 0; i < 5; i++) s.Turned(at + Vector3.up * (i * 1.5f), Quaternion.identity, 12, 0.4f, (i % 2 == 0 ? 0.95f : 0.9f, 0f, i % 2 == 0 ? Rose : Cream), (i % 2 == 0 ? 0.95f : 0.9f, 1.5f, Cream), (0.8f, 1.5f, Cream));
                s.Turned(at + Vector3.up * 7.5f, Quaternion.identity, 12, 0.4f, (0.95f, 0f, Brass), (1.15f, 0.12f, Brass), (1.15f, 0.34f, Brass), (0.9f, 0.34f, Brass));
                Tent(s, at, 1.3f, 7.9f, 10.8f, 12, Red, Cream, 0.4f);
                foreach (float y in new[] { 2.4f, 5.3f }) for (int k = 0; k < 4; k++) s.Box(at + Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(0f, y, 0.93f), new Vector3(0.5f, 0.9f, 0.1f), Glow, Quaternion.Euler(0f, k * 90f, 0f), 0.6f, 1.4f);
                Solid(solid, "Tower", at + Vector3.up * 3.9f, new Vector3(1.8f, 7.8f, 1.8f), Surface("Stone"));
            }
            for (int i = 0; i < 12; i++)
            {
                Vector3 P(float t, float up) => new(Mathf.Lerp(-4.4f, 4.4f, t), 4.7f + Mathf.Sin(t * Mathf.PI) * 1.5f + up, -53.2f);
                float a = i / 12f, b = (i + 1f) / 12f;
                foreach (float z in new[] { -0.35f, 0.35f }) Facing(s, i % 2 == 0 ? Navy : Violet, 0.4f, 0.25f, new Vector3(0f, 0f, z), P(a, 0f) + Vector3.forward * z, P(a, 1.7f) + Vector3.forward * z, P(b, 1.7f) + Vector3.forward * z, P(b, 0f) + Vector3.forward * z);
                foreach (float up in new[] { 0f, 1.7f })
                {
                    Facing(s, Brass, 0.6f, 0f, up > 0f ? Vector3.up : Vector3.down, P(a, up) + Vector3.forward * 0.4f, P(b, up) + Vector3.forward * 0.4f, P(b, up) + Vector3.back * 0.4f, P(a, up) + Vector3.back * 0.4f);
                    foreach (float z in new[] { -0.42f, 0.42f }) Bulb(bulbs, P((a + b) * 0.5f, up) + Vector3.forward * z, 0.24f, i);
                }
            }
            foreach (float z in new[] { -52.7f, -53.7f }) Star(s, new Vector3(0f, 7f, z), Quaternion.identity, 1.15f, Gold, 3f);
        }

        // ---------- booths and the cart ----------

        static void Booths(Transform solid, Shape s)
        {
            foreach (int f in new[] { -1, 1 })
            {
                var at = new Vector3(f * 50.9f, 0f, 0f);
                Color32 body = f < 0 ? Aqua : Rose, dark = f < 0 ? new Color32(30, 120, 130, 255) : Violet;
                s.Box(at + Vector3.up * 0.2f, new Vector3(3.6f, 0.4f, 4.6f), Grey, null, 0.2f);
                s.Box(at + Vector3.up * 0.85f, new Vector3(3.4f, 0.9f, 4.4f), body, null, 0.4f);
                s.Box(at + new Vector3(f * 0.1f, 1.85f, 0f), new Vector3(3.1f, 1.1f, 4.1f), Glow, null, 0.6f, 0.7f);
                foreach (int x in new[] { -1, 1 }) foreach (float z in new[] { -2.1f, -0.7f, 0.7f, 2.1f }) s.Box(at + new Vector3(x * 1.6f, 1.85f, z), new Vector3(0.16f, 1.2f, 0.16f), Cream, null, 0.4f);
                s.Box(at + Vector3.up * 2.62f, new Vector3(3.4f, 0.44f, 4.4f), dark, null, 0.4f);
                s.Box(at + new Vector3(-f * 1.9f, 1.32f, 0f), new Vector3(0.6f, 0.1f, 3.4f), Wood, null, 0.3f);
                for (int i = -2; i <= 2; i++) Star(s, at + new Vector3(-f * 1.74f, 0.86f, i * 0.85f), Quaternion.Euler(0f, 90f, 0f), 0.26f, Cream, 0.5f);
                // a roof of cloth over it, and what it sells on the roof: a ticket's star, a balloon bunch
                Tent(s, at, 3.1f, 2.95f, 4.7f, 12, f < 0 ? Aqua : Rose, Cream, 0.2f);
                Solid(solid, "Booth", at + Vector3.up * 1.5f, new Vector3(3.6f, 3f, 4.6f), Surface("Wood"));
            }
            // the popcorn cart
            var cart = new Vector3(0f, 0f, 50.6f);
            s.Box(cart + Vector3.up * 1.05f, new Vector3(2.5f, 0.95f, 1.6f), Red, null, 0.45f);
            s.Box(cart + Vector3.up * 1.55f, new Vector3(2.66f, 0.1f, 1.76f), Brass, null, 0.6f);
            s.Box(cart + Vector3.up * 2.1f, new Vector3(1.9f, 1f, 1.1f), Glow, null, 0.6f, 1.3f);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    s.Turned(cart + new Vector3(x * 0.8f, 0.55f, z * 0.83f), Quaternion.Euler(90f, 0f, 0f), 14, 0.5f, (0f, -0.05f, Brass), (0.12f, -0.05f, Cream), (0.52f, -0.05f, Brass), (0.52f, 0.05f, Cream), (0.12f, 0.05f, Brass), (0f, 0.05f, Brass));
                    s.Box(cart + new Vector3(x * 1.12f, 2.2f, z * 0.7f), new Vector3(0.09f, 1.3f, 0.09f), Brass, null, 0.6f);
                }
            for (int i = -2; i <= 2; i++) s.Box(cart + new Vector3(i * 0.5f, 1.05f, 0f), new Vector3(0.24f, 0.96f, 1.62f), Cream, null, 0.45f);
            Tent(s, cart, 1.75f, 2.8f, 3.7f, 12, Red, Cream, 0.5f);
            Solid(solid, "Cart", cart + Vector3.up * 0.8f, new Vector3(2.6f, 1.6f, 1.7f), Surface("Wood"));
        }

        // ---------- where the roads cross the track ----------

        static (Renderer[], Light[]) Crossings(Transform root, Transform solid)
        {
            var s = new Shape();
            var lamp = new Shape();
            Color32 fire = new(255, 60, 30, 255);
            var lamps = new List<Renderer>();
            var lights = new List<Light>();
            var coat = CoatBaker.Coat(true);
            foreach (int k in new[] { 0, 1 })
            {
                // the two posts of the crossing toward +Z: inside the track on one side, outside it on the other
                var at = new Vector3(k == 0 ? 4.6f : -4.55f, 0f, k == 0 ? 26.9f : 32.2f);
                float look = k == 0 ? -1f : 1f;
                foreach (int x in new[] { -1, 1 }) lamp.Turned(at + new Vector3(x * 0.36f, 2.18f, look * 0.17f), Quaternion.Euler(look * 90f, 0f, 0f), 12, 0.5f, 4f, (0.2f, -0.06f, fire), (0.18f, 0.05f, fire), (0f, 0.08f, fire));
            }
            var red = Keep(lamp.Loose("WarnLamps"), Assets);
            foreach (var w in Ways)
            {
                var turn = Quaternion.LookRotation(w);
                foreach (int k in new[] { 0, 1 })
                {
                    var at = turn * new Vector3(k == 0 ? 4.6f : -4.55f, 0f, k == 0 ? 26.9f : 32.2f);
                    float look = k == 0 ? -1f : 1f;
                    s.Box(at + Vector3.up * 0.45f, new Vector3(0.36f, 0.9f, 0.36f), Red, turn, 0.4f, 0f, 0.1f);
                    s.Bar(at + Vector3.up * 0.9f, at + Vector3.up * 3.5f, 0.09f, 0.08f, Cream, 8, 0.45f);
                    foreach (float lean in new[] { 45f, -45f })
                    {
                        var across = turn * Quaternion.Euler(0f, 0f, lean);
                        s.Box(at + Vector3.up * 3f + turn * Vector3.forward * (look * 0.12f), new Vector3(1.7f, 0.26f, 0.06f), Cream, across, 0.4f);
                        foreach (float x in new[] { -0.62f, 0.62f }) s.Box(at + Vector3.up * 3f + turn * Vector3.forward * (look * 0.125f) + across * new Vector3(x, 0f, 0f), new Vector3(0.36f, 0.27f, 0.062f), Red, across, 0.4f);
                    }
                    s.Box(at + Vector3.up * 2.18f, new Vector3(1.2f, 0.52f, 0.2f), Coal, turn, 0.4f);
                    Solid(solid, "Crossing post", at + Vector3.up * 1.7f, new Vector3(0.36f, 3.4f, 0.36f), Surface("Metal"), turn);
                }
                var glow = Show(root, "Warning lamps", red, false, coat);
                glow.transform.localRotation = turn;
                GameObjectUtility.SetStaticEditorFlags(glow, 0);
                lamps.Add(glow.GetComponent<Renderer>());
                glow.GetComponent<Renderer>().enabled = false; // the rig lights them for the train
                var light = new GameObject("Warning light").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = w * Rail + Vector3.up * 3.2f;
                (light.type, light.color, light.range, light.intensity, light.shadows, light.enabled) = (LightType.Point, new Color(1f, 0.16f, 0.08f), 18f, 24f, LightShadows.None, false);
                lights.Add(light);
            }
            Show(root, "Crossing posts", Keep(s.Loose("CrossingPosts"), Assets), true, coat);
            return (lamps.ToArray(), lights.ToArray());
        }

        // ---------- lights ----------

        static void Lights(Transform root)
        {
            var all = new GameObject("Lights").transform;
            all.SetParent(root, false);
            void Point(string name, Vector3 at, Color colour, float range, float intensity)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(all, false);
                light.transform.localPosition = at;
                (light.type, light.color, light.range, light.intensity, light.shadows) = (LightType.Point, colour, range, intensity, LightShadows.None);
            }
            foreach (var p in Poles) Point("Lantern", p - p.normalized * 1.3f + Vector3.up * 6.2f, new Color(1f, 0.78f, 0.52f), 24f, 60f);
            for (int i = 0; i < 16; i++) if (i != 8) Point("Fence globe", At(i * 22.5f + 5.625f, 51.4f, 5f), new Color(1f, 0.8f, 0.56f), 21f, 42f);
            Point("Kiosk", new Vector3(0f, 6.5f, 0f), new Color(1f, 0.74f, 0.4f), 24f, 60f);
            Point("Gate", new Vector3(0f, 4.6f, -50.2f), new Color(1f, 0.36f, 0.7f), 22f, 30f);
            Point("Booth", new Vector3(-47f, 2.7f, 0f), new Color(0.35f, 0.9f, 1f), 20f, 17f);
            Point("Booth", new Vector3(47f, 2.7f, 0f), new Color(1f, 0.36f, 0.7f), 20f, 17f);
            Point("Cart", new Vector3(0f, 4.2f, 47.2f), new Color(1f, 0.74f, 0.4f), 20f, 20f);
            // the rides light the lawns round them
            Point("Carousel", Carousel + new Vector3(10.5f, 4f, 0f), new Color(1f, 0.74f, 0.44f), 26f, 70f);
            Point("Swinging ship", Ship + new Vector3(-5f, 5f, 7f), new Color(1f, 0.82f, 0.5f), 26f, 70f);
            Point("Dodgems", Dodgems + new Vector3(7f, 3.6f, 10f), new Color(0.62f, 0.66f, 1f), 28f, 80f);
            Point("Flying chairs", Chairs + new Vector3(6f, 4f, -6f), new Color(0.5f, 0.92f, 1f), 26f, 64f);
            Point("Wheel", Hub + new Vector3(0f, -20f, 8f), new Color(1f, 0.72f, 0.5f), 32f, 110f);
            Point("Tents", new Vector3(36f, 5f, 68f), new Color(1f, 0.8f, 0.52f), 28f, 80f);
            Point("Tents", new Vector3(-24f, 5f, 68f), new Color(1f, 0.62f, 0.5f), 28f, 80f);
            all.gameObject.AddComponent<CarParty.Fx.FarLightCull>();
        }
    }
}
