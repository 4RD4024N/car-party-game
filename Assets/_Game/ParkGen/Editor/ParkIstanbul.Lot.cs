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
    // the two decks, the street between them and the mall's front: metres from ParkingMode's middle, the floor at 0. Bays, starts, columns, kerbs and walls stand
    // where Map_Parking has them.
    public static partial class ParkIstanbul
    {
        const float X0 = -22.5f, X1 = 67.5f, Z0 = -69f, Z1 = 23f, HalfX = 45f, HalfZ = 46f, Under = 6f, DeckTop = 6.5f, Slab = 5.4f, Lift = 0.16f;
        const string Flora = "Assets/_Game/Art/Flora/", StreetProps = "Assets/_Game/CityGen/Props/", Homes = "Assets/_Game/CityGen/Houses/";
        static string Assets => Folder + "/Istanbul_Meshes.asset";
        static Vector2Int C(int x, int y) => new(x, y);
        static readonly Vector2Int Epoxy = C(13, 1), Pour = C(5, 8), Render = C(4, 11), Shade = C(6, 11), Hedge = C(7, 15), Bed = C(15, 9), Rail = C(13, 4);

        // the decks: x from, to; and the four of them with their colours, as the old map's zones
        static readonly (float x0, float x1)[] Wings = { (X0, 15.6f), (29.4f, X1) };
        static readonly (float z0, float z1)[] Halves = { (Z0, -25f), (-21f, Z1) };
        static readonly float[] ColumnsX = { -14.8f, -4.8f, 4.8f, 14.8f, 30.2f, 40.2f, 49.8f, 59.8f }, ColumnsZ = { 22f, 0f, -22f, -24f, -46f, -68f };
        static readonly (Color32 paint, Vector2Int cell)[] Zones =
        {
            (new Color32(18, 124, 132, 255), C(1, 13)), (new Color32(240, 150, 30, 255), C(10, 14)), (new Color32(36, 88, 196, 255), C(4, 14)), (new Color32(134, 66, 158, 255), C(1, 9)),
        };
        static int Zone(float x, float z) => (x > 22f ? 1 : 0) + (z < -23f ? 2 : 0);

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Mall");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);

            BayLamps(hall, Layout(hall), Assets, 5.75f);
            Ground(hall, solid);
            Decks(root.transform, solid);
            Services(root.transform);
            Lamps(root.transform);
            Edges(root.transform, solid);
            Entry(root.transform, solid);
            Mall(root.transform, solid);
            Planting(root.transform, solid);
            Town(root.transform, road);
            Cage(root.transform, solid);
            Links(hall);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Parking ----------

        static Vector3[] Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            var lamps = new List<Vector3>();
            foreach (float half in new[] { 0f, -46f })
                foreach (float x in new[] { -12.8f, 32.2f })
                    foreach (var (z, into) in new[] { (-18f, -1f), (-4f, 1f), (4f, -1f), (18f, 1f) })
                        for (int i = 0; i < 9; i++)
                        {
                            Vector3 at = new(x + i * BayWidth, 0f, z + half), ahead = new(0f, 0f, into);
                            bays.Add(new ParkingHallView.Bay { position = at, into = ahead, indicators = Array.Empty<Renderer>() });
                            lamps.Add(at + ahead * 3.35f);
                        }
            hall.Bays = bays.ToArray();
            hall.Starts = new[] { -11f, -57f }.SelectMany(z => new[] { -10f, 0f, 35f, 45f }.Select(x => new ParkingHallView.StartPose { position = new Vector3(x, 0.65f, z), forward = Vector3.right })).ToArray();
            return lamps.ToArray();
        }

        // ---------- ground ----------

        static readonly (float x0, float x1)[] IslandX = { (-15.2f, 15.2f), (29.8f, 60.2f) };
        static readonly (float z0, float z1, bool planted)[] IslandZ = { (21f, 22.95f, false), (-1f, 1f, false), (-25f, -21f, true), (-47f, -45f, false), (-68.95f, -67f, false) };

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), paint = new(), marks = new();
            // a dark bed that shows as the joints, the pours on it: sealed grey under the decks, pale slabs down the street
            floor.Rect(C(8, 9), -0.012f, X0 - 0.3f, X1 + 0.3f, Z0 - 0.3f, Z1 + 0.3f);
            foreach (var (x0, x1) in Wings)
            {
                int n = Mathf.RoundToInt((x1 - x0) / 6.4f);
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < 14; k++)
                    {
                        float a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n, c = Z0 + (Z1 - Z0) * k / 14f, d = Z0 + (Z1 - Z0) * (k + 1) / 14f;
                        floor.Rect(Epoxy, 0f, a + 0.015f, b - 0.015f, c + 0.015f, d - 0.015f);
                    }
            }
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 27; k++)
                {
                    float w = 13.8f / 4f, d = (Z1 - Z0) / 27f;
                    floor.Rect(Pour, 0f, 15.6f + i * w + 0.015f, 15.6f + (i + 1) * w - 0.015f, Z0 + k * d + 0.015f, Z0 + (k + 1) * d - 0.015f);
                }
            foreach (var (x0, x1) in IslandX)
                foreach (var (z0, z1, planted) in IslandZ)
                {
                    floor.Island(Round(x0, x1, z0, z1, 0.5f), Lift, planted ? Bed : Paving);
                    Solid(solid, "Island", new Vector3((x0 + x1) * 0.5f, Lift * 0.5f - 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, Lift + 1f, z1 - z0), Surface(planted ? "Grass" : "Stone"));
                }
            // the zone's colour: a band along the mouths of its bays
            foreach (var bay in hall.Bays)
            {
                float z = bay.position.z - bay.into.z * 3.25f;
                paint.Rect(Zones[Zone(bay.position.x, bay.position.z)].cell, 0.013f, bay.position.x - 1.6f, bay.position.x + 1.6f, z - 0.17f, z + 0.17f);
            }
            Bays(hall.Bays, paint, floor, marks, _ => true);
            ParkKit.Wear(hall, Assets);
            // the aisles' arrows, both ways; the street's
            foreach (float z in new[] { 11f, -11f, -35f, -57f })
                foreach (float x in new[] { -8f, 8f, 37f, 53f })
                {
                    Arrow(paint, new Vector2(x, z - 1.7f), Vector2.right);
                    Arrow(paint, new Vector2(x + 3f, z + 1.7f), Vector2.left);
                }
            foreach (float z in new[] { 4f, -20f, -45f, -64f })
            {
                Arrow(paint, new Vector2(19.6f, z), Vector2.up);
                Arrow(paint, new Vector2(25.4f, z), Vector2.down);
            }
            for (float z = -66f; z < 12f; z += 4f)
                if (new[] { 11f, -11f, -35f, -57f }.All(a => Mathf.Abs(a - z) > 5.4f)) paint.Rect(Yellow, PaintHeight, 22.43f, 22.57f, z - 1f, z + 1f);
            // the walk to the doors, and stripes where the wings let people out
            for (int i = 0; i < 11; i++) paint.Rect(White, PaintHeight, 16.4f + i * 1.2f, 17f + i * 1.2f, 16.6f, 20.2f);
            foreach (float x in new[] { X0 + 3.6f, 63.9f })
                for (int k = 0; k < 6; k++) paint.Line(new Vector2(x - 1.6f, Z0 + 4f + k * 0.9f), new Vector2(x + 1.6f, Z0 + 4.8f + k * 0.9f), 0.22f, PaintHeight, Yellow);
            var way = new System.Random(5);
            foreach (float z in new[] { 11f, -11f, -35f, -57f })
                foreach (float side in new[] { -1.9f, 1.6f })
                    foreach (float wheel in new[] { -0.75f, 0.75f })
                        Track(marks, 0.24f, 0.3f, new Vector2(X0 + 2f, z + side + wheel + (float)way.NextDouble()), new Vector2(0f, z + side + wheel), new Vector2(22f, z + side + wheel), new Vector2(45f, z + side + wheel), new Vector2(X1 - 2f, z + side + wheel - (float)way.NextDouble()));
            foreach (float x in new[] { 18.9f, 20.4f, 24.7f, 26.2f }) Track(marks, 0.24f, 0.3f, new Vector2(x, Z0 + 2f), new Vector2(x, -40f), new Vector2(x + 0.3f, -10f), new Vector2(x, 18f));
            Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));
            Solid(solid, "Floor", new Vector3(22.5f, -2f, -23f), new Vector3(HalfX * 2f + 2f, 4f, HalfZ * 2f + 10f), Surface("Concrete"));
        }

        // ---------- the decks ----------

        static void Decks(Transform root, Transform solid)
        {
            var c = new Cells();
            var paint = new Shape();
            foreach (var (x0, x1) in Wings)
                foreach (var (z0, z1) in Halves)
                {
                    float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f, w = x1 - x0, l = z1 - z0;
                    c.Box(new Vector3(mx, (Under + DeckTop) * 0.5f, mz), new Vector3(w, DeckTop - Under, l), Render, null, true, Shade);
                    // ribs along, beams on the columns across
                    int ribs = Mathf.RoundToInt(w / 3.2f);
                    for (int i = 0; i <= ribs; i++)
                    {
                        float x = Mathf.Lerp(x0 + 0.2f, x1 - 0.2f, i / (float)ribs);
                        c.Box(new Vector3(x, Under - 0.17f, mz), new Vector3(0.32f, 0.34f, l), Render, null, true);
                    }
                    foreach (float z in ColumnsZ)
                        if (z > z0 && z < z1) c.Box(new Vector3(mx, Under - 0.29f, z), new Vector3(w, 0.58f, 0.66f), Render, null, true);
                    // the edge all round: a deep white band with the zone's line under it, a low wall above
                    foreach (int k in new[] { -1, 1 })
                    {
                        c.Box(new Vector3(mx + k * (w * 0.5f), 6.45f, mz), new Vector3(0.36f, 2f, l + 0.36f), White, null, true);
                        c.Box(new Vector3(mx, 6.45f, mz + k * (l * 0.5f)), new Vector3(w + 0.36f, 2f, 0.36f), White, null, true);
                        var colour = Zones[Zone(mx, mz)].paint;
                        paint.Box(new Vector3(mx + k * (w * 0.5f), 5.6f, mz), new Vector3(0.42f, 0.2f, l + 0.42f), colour, null, 0.45f);
                        paint.Box(new Vector3(mx, 5.6f, mz + k * (l * 0.5f)), new Vector3(w + 0.42f, 0.2f, 0.42f), colour, null, 0.45f);
                    }
                    // on top: sun sails over the parked, seen from above and over the edge
                    for (int i = 0; i < 2; i++)
                        for (int k = 0; k < 3; k++)
                        {
                            Vector3 at = new(x0 + w * (0.27f + i * 0.46f), 0f, z0 + l * (k + 0.5f) / 3f);
                            paint.Box(at + Vector3.up * 8.7f, new Vector3(13f, 0.16f, 7f), new Color32(24, 40, 72, 255), Quaternion.Euler(-9f, 0f, 0f), 0.85f);
                            // the panels' joints
                            for (int j = 0; j < 9; j++) paint.Box(at + Quaternion.Euler(-9f, 0f, 0f) * (j < 6 ? new Vector3(-5.4f + j * 2.16f, 0.09f, 0f) : new Vector3(0f, 0.09f, -1.75f + (j - 6) * 1.75f)) + Vector3.up * 8.7f, j < 6 ? new Vector3(0.09f, 0.03f, 7f) : new Vector3(13f, 0.03f, 0.09f), Pale, Quaternion.Euler(-9f, 0f, 0f), 0.6f);
                            foreach (int s in new[] { -5, 5 }) paint.Box(at + new Vector3(s, 7.5f, 0f), new Vector3(0.24f, 2.2f, 0.24f), Pale, null, 0.4f);
                        }
                }
            foreach (float x in ColumnsX)
                foreach (float z in ColumnsZ)
                {
                    var colour = Zones[Zone(x, z)].cell;
                    c.Box(new Vector3(x, 3f, z), new Vector3(0.64f, 6f, 0.64f), Render);
                    c.Box(new Vector3(x, 1.15f, z), new Vector3(0.7f, 1.9f, 0.7f), colour);
                    c.Box(new Vector3(x, 0.19f, z), new Vector3(0.78f, 0.1f, 0.78f), Dark);
                    Solid(solid, "Column", new Vector3(x, 3f, z), new Vector3(0.65f, 6f, 0.65f), Surface("Concrete"));
                }
            // rubber corners in black and yellow on the columns' lower half
            foreach (float x in ColumnsX)
                foreach (float z in ColumnsZ)
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                        for (int k = 0; k < 3; k++) paint.Box(new Vector3(x + a * 0.34f, 0.5f + k * 0.36f, z + b * 0.34f), new Vector3(0.1f, 0.34f, 0.1f), k % 2 == 0 ? Coal : Amber, null, 0.2f);
            Bridge(paint);
            Show(root, "Decks", Keep(c.Loose("Decks"), Assets), true, ParkKit.Ground);
            Show(root, "Deck paint", Keep(paint.Loose("DeckPaint"), Assets), true, CoatBaker.Coat(true));
        }

        // from deck to deck over the street, glazed
        static void Bridge(Shape s)
        {
            Color32 white = new(240, 240, 234, 255);
            const float z = -23f;
            s.Box(new Vector3(22.5f, 7f, z), new Vector3(14.6f, 0.5f, 4.4f), white, null, 0.4f);
            s.Box(new Vector3(22.5f, 10f, z), new Vector3(15.4f, 0.36f, 4.9f), white, null, 0.4f);
            s.Box(new Vector3(22.5f, 8.55f, z), new Vector3(14.4f, 2.6f, 3.9f), Glass, null, 0.9f);
            for (int i = 0; i <= 6; i++) foreach (int k in new[] { -1, 1 }) s.Box(new Vector3(15.5f + i * 14f / 6f, 8.55f, z + k * 2f), new Vector3(0.2f, 2.7f, 0.16f), white, null, 0.4f);
            for (int i = 0; i < 3; i++) s.Box(new Vector3(18f + i * 4.5f, 6.72f, z), new Vector3(2.4f, 0.06f, 0.4f), Warm, null, 0.4f, 2f);
        }

        // what hangs under a car park's roof: two red mains, silver ducts, a tray of cables
        static void Services(Transform root)
        {
            var s = new Shape();
            Color32 silver = new(176, 184, 190, 255);
            foreach (var (x0, x1) in Wings)
                foreach (float z in new[] { 11f, -11f, -35f, -57f })
                {
                    float mx = (x0 + x1) * 0.5f, w = x1 - x0;
                    s.Bar(new Vector3(x0 + 0.3f, 5.5f, z + 3.3f), new Vector3(x1 - 0.3f, 5.5f, z + 3.3f), 0.1f, 0.1f, Red, 8, 0.45f);
                    for (int i = 0; i < 5; i++)
                    {
                        float x = x0 + w * (i + 0.5f) / 5f;
                        s.Bar(new Vector3(x, 5.5f, z + 3.3f), new Vector3(x, 5.5f, z - 5f), 0.05f, 0.05f, Red, 6, 0.45f);
                    }
                    s.Box(new Vector3(mx, 5.5f, z - 4f), new Vector3(w - 3f, 0.4f, 0.8f), silver, null, 0.55f);
                    for (int i = 0; i < 9; i++) s.Box(new Vector3(x0 + 1.6f + (w - 3.2f) * i / 8f, 5.5f, z - 4f), new Vector3(0.12f, 0.46f, 0.86f), Pale, null, 0.45f);
                }
            Show(root, "Services", Keep(s.Loose("Services"), Assets), false, CoatBaker.Coat(true));
        }

        // long lamps over the aisles; every other one throws light for real
        static void Lamps(Transform root)
        {
            var s = new Shape();
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            Color32 glow = new(255, 240, 214, 255);
            foreach (var (x0, x1) in Wings)
                foreach (float z in new[] { 11f, -11f, -35f, -57f })
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float x = Mathf.Lerp(x0 + 3.6f, x1 - 3.6f, i / 5f);
                        s.Box(new Vector3(x, 5.42f, z), new Vector3(3.2f, 0.12f, 0.5f), Pale, null, 0.4f);
                        s.Box(new Vector3(x, 5.35f, z), new Vector3(3f, 0.06f, 0.36f), glow, null, 0.4f, 3.4f);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        var light = new GameObject("Aisle lamp").AddComponent<Light>();
                        light.transform.SetParent(lights, false);
                        light.transform.SetLocalPositionAndRotation(new Vector3(Mathf.Lerp(x0 + 6.5f, x1 - 6.5f, i / 2f), 5.3f, z), Quaternion.Euler(90f, 0f, 0f));
                        (light.type, light.color, light.range, light.intensity, light.spotAngle, light.innerSpotAngle, light.shadows) = (LightType.Spot, new Color(1f, 0.9f, 0.74f), 15f, 70f, 150f, 70f, LightShadows.None);
                    }
                }
            Show(root, "Aisle lamps", Keep(s.Loose("AisleLamps"), Assets), false, CoatBaker.Coat(true));
            lights.gameObject.AddComponent<CarParty.Fx.FarLightCull>();
        }

        // ---------- round the decks ----------

        // a low wall with posts to the roof, open above it but where shrubs stand on it
        static void Edges(Transform root, Transform solid)
        {
            var c = new Cells();
            var troughs = new List<(string, Vector3, float, float)>();
            void Side(Vector3 a, Vector3 b, int climbs)
            {
                var d = (b - a).normalized;
                float length = Vector3.Distance(a, b);
                var turn = Quaternion.LookRotation(d);
                var mid = (a + b) * 0.5f;
                c.Box(mid + Vector3.up * 0.6f, new Vector3(0.3f, 1.2f, length), Render, turn);
                c.Box(mid + Vector3.up * 1.25f, new Vector3(0.44f, 0.12f, length + 0.1f), Kerb, turn, true);
                Solid(solid, "Wall", mid + Vector3.up * 0.65f, new Vector3(0.34f, 1.3f, length), Surface("Concrete"), turn);
                int n = Mathf.Max(1, Mathf.RoundToInt(length / 3.92f));
                for (int i = 0; i <= n; i++)
                {
                    var at = a + d * (length * i / n);
                    c.Box(at + Vector3.up * 3.6f, new Vector3(0.3f, 4.7f, 0.46f), White, turn);
                    Solid(solid, "Post", at + Vector3.up * 3.05f, new Vector3(0.32f, 6.1f, 0.46f), Surface("Concrete"), turn);
                    if (i == n || climbs == 0 || (i * 7 + climbs) % 5 != 0) continue;
                    // a trough of shrubs on the wall
                    var m = a + d * (length * (i + 0.5f) / n);
                    c.Box(m + Vector3.up * 1.52f, new Vector3(0.62f, 0.44f, 3f), C(9, 5), turn);
                    for (int k = 0; k < 3; k++) troughs.Add((Flora + new[] { "Bush_Flowering", "Bush_Round", "Bush_Wide" }[(i + k) % 3] + ".prefab", m + turn * new Vector3(0f, 1.66f, (k - 1) * 0.95f), i * 71f + k * 120f, 0.72f));
                }
            }
            Side(new Vector3(X0 - 0.15f, 0f, Z0), new Vector3(X0 - 0.15f, 0f, Z1), 2);
            Side(new Vector3(X0, 0f, Z0 - 0.15f), new Vector3(X1, 0f, Z0 - 0.15f), 0);
            Side(new Vector3(X1 + 0.15f, 0f, Z0), new Vector3(X1 + 0.15f, 0f, -15f), 4);
            Side(new Vector3(X1 + 0.15f, 0f, -7f), new Vector3(X1 + 0.15f, 0f, Z1), 1);
            // the closed wall to the mall: pale render, a strip of the zone's colour, a rail to spare the cars
            foreach (var (x0, x1) in new[] { (X0 - 0.3f, 18.5f), (26.5f, X1 + 0.3f) })
            {
                float mx = (x0 + x1) * 0.5f;
                c.Box(new Vector3(mx, 3.2f, Z1 + 0.15f), new Vector3(x1 - x0, 6.4f, 0.34f), Render);
                c.Box(new Vector3(mx, 0.95f, Z1 - 0.05f), new Vector3(x1 - x0, 0.3f, 0.12f), Dark);
                c.Box(new Vector3(mx, 2.7f, Z1 - 0.03f), new Vector3(x1 - x0, 0.9f, 0.04f), Zones[mx > 22f ? 1 : 0].cell);
                Solid(solid, "Mall wall", new Vector3(mx, 3.2f, Z1 + 0.15f), new Vector3(x1 - x0, 6.4f, 0.34f), Surface("Concrete"));
            }
            Show(root, "Edges", Keep(c.Loose("Edges"), Assets), true, ParkKit.Ground);
            Merged(root, "Troughs", Assets, false, troughs, 1);
        }

        // the way in from the street: a portal in the deck's edge, two arms down, a booth between the lanes
        static void Entry(Transform root, Transform solid)
        {
            var c = new Cells();
            c.Rect(C(3, 10), 0.004f, X1 + 0.3f, 80.2f, -15.2f, -6.8f);
            foreach (float z in new[] { -15.4f, -6.6f }) c.Box(new Vector3(74f, 0.06f, z), new Vector3(12.4f, 0.3f, 0.36f), Kerb);
            c.Island(Round(70.4f, 75.2f, -11.8f, -10.2f, 0.7f), 0.16f, Paving);
            Show(root, "Drive", Keep(c.Loose("Drive"), Assets), false, ParkKit.Ground);
            var s = new Shape();
            Color32 white = new(238, 238, 232, 255), blue = Zones[1].paint;
            s.Box(new Vector3(73.2f, 0.72f, -11f), new Vector3(2.4f, 1.1f, 1.1f), blue, null, 0.4f);
            s.Box(new Vector3(73.2f, 1.8f, -11f), new Vector3(2.3f, 1.1f, 1f), Glass, null, 0.88f);
            s.Box(new Vector3(73.2f, 2.42f, -11f), new Vector3(2.8f, 0.16f, 1.5f), white, null, 0.4f);
            foreach (float z in new[] { -15.3f, -6.7f }) s.Box(new Vector3(X1 + 0.35f, 2.75f, z), new Vector3(0.9f, 5.5f, 0.6f), white, null, 0.4f);
            foreach (int k in new[] { -1, 1 })
            {
                s.Box(new Vector3(68.6f, 0.55f, -11f + k * 0.6f), new Vector3(0.44f, 1.1f, 0.44f), Amber, null, 0.4f);
                for (int i = 0; i < 4; i++) s.Box(new Vector3(68.6f, 1f, -11f + k * (1.2f + i * 0.86f)), new Vector3(0.12f, 0.2f, 0.86f), i % 2 == 0 ? Red : white, null, 0.45f);
            }
            // over it the free lane's arrow and the shut one's cross
            s.Box(new Vector3(X1 + 0.36f, 4.95f, -11f), new Vector3(0.5f, 1.1f, 8.2f), Coal, null, 0.35f);
            foreach (int k in new[] { -1, 1 })
            {
                Color32 colour = k > 0 ? new Color32(60, 230, 110, 255) : new Color32(235, 50, 40, 255);
                foreach (int face in new[] { -1, 1 })
                    Sign(k > 0 ? Symbol.Arrow : Symbol.Cross, new Vector3(X1 + 0.36f + face * 0.27f, 4.95f, -11f + k * 2.1f), new Vector3(0f, 0f, -face), Vector3.down, 0.74f, f => s.Face(colour, 0.4f, 3f, f));
            }
            Show(root, "Way in", Keep(s.Loose("WayIn"), Assets), true, CoatBaker.Coat(true));
            Solid(solid, "Way in", new Vector3(X1 + 0.3f, 3f, -11f), new Vector3(0.5f, 6f, 8.2f), Surface("Metal"));
        }

        // ---------- the mall ----------

        static void Mall(Transform root, Transform solid)
        {
            const float front = 27.2f, back = 76f, west = -22.8f, east = 67.8f, high = 21f;
            Vector2Int glass = CityFacades.GlassCell, stone = C(14, 3), warm = C(14, 15), frame = C(14, 1), timber = C(4, 1), white = White;
            var d = new CityHouseKit.Draft();
            // the front, over the car park's roof
            d.On(180f, -front);
            // the wall, open where the porch is
            d.Pane(-east, -30.5f, 0f, high, 0f, stone);
            d.Pane(-14.5f, -west, 0f, high, 0f, stone);
            d.Pane(-30.5f, -14.5f, 5.55f, high, 0f, stone);
            for (int i = 0; i < 18; i++)
            {
                float a = -east + i * (east - west) / 18f, b = a + (east - west) / 18f;
                if (b > -33f && a < -12f) continue;
                d.Box(a + 0.03f, b - 0.03f, 6.6f, 11.3f, 0f, 0.16f, i % 3 == 0 ? warm : stone, "b");
                d.Box(a + 0.03f, b - 0.03f, 16.2f, high, 0f, 0.16f, i % 3 == 2 ? warm : stone, "b");
                d.Pane(a + 0.16f, b - 0.16f, 11.6f, 13.6f, 0.05f, glass);
                d.Pane(a + 0.16f, b - 0.16f, 13.8f, 15.9f, 0.05f, glass);
                if (i % 2 == 0) d.Box(a - 0.14f, a + 0.14f, 11.3f, 16.2f, 0f, 0.7f, timber, "bu");
            }
            d.Box(-east, -west, 11.3f, 11.55f, 0f, 0.5f, white);
            d.Box(-east, -west, 16f, 16.25f, 0f, 0.5f, white);
            d.Box(-east - 0.3f, -west + 0.3f, high, high + 0.8f, -0.4f, 0.5f, white);
            // the hall over the doors: glass from the ground to above the roof, in a white frame that stands out
            const float l = -32.5f, r = -12.5f, top = 25.5f;
            d.Box(l, r, 5.6f, top, -6f, 0.5f, frame, "");
            for (int i = 0; i < 8; i++)
                for (int k = 0; k < 6; k++)
                {
                    float a = l + 0.9f + i * (r - l - 1.8f) / 8f, b = a + (r - l - 1.8f) / 8f, y = 7f + k * 2.95f;
                    d.Pane(a + 0.07f, b - 0.07f, y + 0.07f, y + 2.88f, 0.54f, glass);
                }
            foreach (float x in new[] { l, r }) d.Box(x - 0.5f, x + 0.5f, 0f, top + 0.9f, -6f, 1.5f, white, "b");
            d.Box(l - 0.5f, r + 0.5f, top, top + 1f, -6f, 1.5f, white, "");
            d.Box(l, r, 5.6f, 6.6f, 0f, 1.5f, white, "");
            // the sides: shops along the street, awnings, two bands of windows
            foreach (var (yaw, out1, s) in new[] { (90f, east, -1f), (-90f, -west, 1f) })
            {
                d.On(yaw, out1);
                float a = Mathf.Min(front * s, back * s), b = Mathf.Max(front * s, back * s);
                d.Pane(a, b, 0f, high, 0f, stone);
                d.Box(a, b, 0f, 0.5f, 0f, 0.18f, StonePale);
                for (int i = 0; i < 7; i++)
                {
                    float x = a + 3.5f + i * (b - a) / 7f, w = 2.6f;
                    d.Pane(x - w, x + w, 0.55f, 3.6f, 0.06f, glass);
                    foreach (float o in new[] { -w, 0f, w }) d.Box(x + o - 0.08f, x + o + 0.08f, 0.5f, 3.65f, 0f, 0.2f, timber, "b");
                    d.Awning(x - w - 0.1f, x + w + 0.1f, 4.3f, 3.7f, 1.5f, i % 2 == 0);
                    d.Box(x - 3.2f, x + 3.2f, 6.6f, 11.1f, 0f, 0.14f, i % 3 == 1 ? warm : stone, "b");
                    foreach (float y in new[] { 7.2f, 12f, 16.4f }) d.Pane(x - 2.7f, x + 2.7f, y, y + 3f, 0.2f, glass);
                }
                d.Box(a, b, 5.4f, 5.9f, 0f, 0.4f, white);
                d.Box(a, b, high, high + 0.8f, -0.4f, 0.5f, white);
            }
            d.On(0f, back);
            d.Pane(west, east, 0f, high, 0f, stone);
            for (int i = 0; i < 14; i++) foreach (float y in new[] { 3f, 8.5f, 14f }) d.Pane(west + 2f + i * 6.4f, west + 6.4f + i * 6.4f, y, y + 3f, 0.05f, glass);
            d.Free();
            d.Face(C(6, 11), new Vector3(west, high + 0.02f, back), new Vector3(east, high + 0.02f, back), new Vector3(east, high + 0.02f, front), new Vector3(west, high + 0.02f, front));
            for (int i = 0; i < 6; i++) d.Box(west + 8f + i * 14f, west + 14f + i * 14f, high, high + 2.2f, 44f + i % 2 * 9f, 49f + i % 2 * 9f, i % 2 == 0 ? C(4, 11) : C(4, 3));
            var whole = d.Loose("MallHouse");
            var split = CityFacades.Split(whole, "MallHouse");
            UnityEngine.Object.DestroyImmediate(whole);
            Show(root, "Mall", Keep(split, Assets), true, ParkKit.Ground, Windows);

            // the porch the old map's cars nose into, and the hall behind its doors, which stand open
            var c = new Cells();
            c.Rect(C(9, 5), 0.006f, 14.5f, 30.5f, Z1, 26.7f);
            for (int i = 0; i < 8; i++) c.Rect(i % 2 == 0 ? C(14, 15) : C(9, 5), 0.01f, 14.5f + i * 2f, 16.5f + i * 2f, 27f, 36f);
            foreach (float x in new[] { 14.4f, 30.6f }) c.Box(new Vector3(x, 2.8f, 30f), new Vector3(0.24f, 5.6f, 14f), C(9, 5));
            c.Box(new Vector3(22.5f, 2.8f, 36.5f), new Vector3(16.4f, 5.6f, 0.3f), C(9, 5));
            c.Box(new Vector3(22.5f, 5.55f, 30f), new Vector3(16.4f, 0.2f, 14f), White, null, true);
            Show(root, "Porch", Keep(c.Loose("Porch"), Assets), false, ParkKit.Ground);
            var g = new Shape();
            Color32 snow = new(240, 240, 234, 255), wood = new(150, 98, 54, 255), brass = new(206, 158, 84, 255);
            for (int i = 0; i <= 5; i++) g.Box(new Vector3(15f + i * 3f, 2f, 26.8f), new Vector3(0.18f, 4f, 0.24f), wood, null, 0.4f);
            g.Box(new Vector3(22.5f, 3.98f, 26.8f), new Vector3(16f, 0.24f, 0.34f), wood, null, 0.4f);
            g.Box(new Vector3(22.5f, 4.8f, 26.86f), new Vector3(16f, 1.5f, 0.1f), Glass, null, 0.9f);
            // two lifts with their lamps, a bench, trees in tubs, lamps in the ceiling
            foreach (float x in new[] { 19.4f, 25.6f })
            {
                g.Box(new Vector3(x, 1.75f, 36.2f), new Vector3(3.4f, 3.5f, 0.3f), brass, null, 0.6f);
                foreach (int k in new[] { -1, 1 }) g.Box(new Vector3(x + k * 0.66f, 1.4f, 36f), new Vector3(1.26f, 2.7f, 0.12f), Pale, null, 0.8f);
                Sign(Symbol.Arrow, new Vector3(x, 3.1f, 36.02f), Vector3.right, Vector3.up, 0.42f, f => g.Face(Amber, 0.4f, 3f, f));
            }
            foreach (float x in new[] { 16.4f, 22.5f, 28.6f })
            {
                g.Turned(new Vector3(x, 0f, 32.5f), Quaternion.identity, 12, 0.4f, (0.5f, 0f, snow), (0.66f, 0.8f, snow), (0.56f, 0.8f, wood), (0f, 0.76f, wood));
                g.Bar(new Vector3(x, 0.7f, 32.5f), new Vector3(x, 2.1f, 32.5f), 0.08f, 0.06f, wood, 6);
                g.Turned(new Vector3(x, 1.6f, 32.5f), Quaternion.identity, 9, 0.2f, (0.2f, 0f, Green), (0.8f, 0.5f, Green), (0.72f, 1.2f, new Color32(60, 142, 62, 255)), (0.3f, 1.8f, new Color32(60, 142, 62, 255)), (0f, 1.9f, Green));
            }
            for (int i = 0; i < 4; i++) foreach (float z in new[] { 25f, 29.5f, 33.5f }) g.Box(new Vector3(16.5f + i * 4f, 5.42f, z), new Vector3(1.6f, 0.07f, 0.5f), Warm, null, 0.4f, 3f);
            Show(root, "Porch hall", Keep(g.Loose("PorchHall"), Assets), false, CoatBaker.Coat(true));
            // a frame of pale wood round the way in, lit inside
            var p = new Shape();
            foreach (float x in new[] { 18.2f, 26.8f }) p.Box(new Vector3(x, 2.6f, Z1 - 0.15f), new Vector3(0.7f, 5.2f, 1.1f), wood, null, 0.4f);
            p.Box(new Vector3(22.5f, 5.25f, Z1 - 0.15f), new Vector3(9.9f, 0.7f, 1.1f), wood, null, 0.4f);
            p.Box(new Vector3(22.5f, 4.87f, Z1 - 0.15f), new Vector3(7.8f, 0.07f, 0.3f), Warm, null, 0.4f, 3f);
            Show(root, "Portal", Keep(p.Loose("Portal"), Assets), true, CoatBaker.Coat(true));
            foreach (float x in new[] { 14.4f, 30.6f }) Solid(solid, "Porch side", new Vector3(x, 3f, 25f), new Vector3(0.2f, 6f, 4.3f), Surface("Concrete"));
            Solid(solid, "Porch hall", new Vector3(22.5f, 2.6f, 27f), new Vector3(16f, 5.2f, 0.5f), Surface("Metal"));
            foreach (float x in new[] { 18.2f, 26.8f }) Solid(solid, "Portal", new Vector3(x, 2.6f, Z1 - 0.15f), new Vector3(0.7f, 5.2f, 1.1f), Surface("Wood"));
            var warmth = new GameObject("Porch lamp").AddComponent<Light>();
            warmth.transform.SetParent(root, false);
            warmth.transform.localPosition = new Vector3(22.5f, 4.4f, 25.2f);
            (warmth.type, warmth.color, warmth.range, warmth.intensity, warmth.shadows) = (LightType.Point, new Color(1f, 0.8f, 0.55f), 12f, 5f, LightShadows.None);
        }

        // ---------- what grows ----------

        static void Planting(Transform root, Transform solid)
        {
            var random = new System.Random(8);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            string Bush(int i) => Flora + new[] { "Bush_Flowering", "Bush_Wide", "Bush_Round" }[i % 3] + ".prefab";
            List<(string, Vector3, float, float)> shrubs = new(), trees = new(), hanging = new();
            // under the gap between the decks: a hedge, and trees that reach for the light, each between two columns
            foreach (var (x0, x1) in IslandX)
                for (int i = 0; i < 15; i++) shrubs.Add((Bush(i), new Vector3(x0 + 1.2f + i * 2f, Lift - 0.05f, -23f + Next(-0.35f, 0.35f)), Next(0f, 360f), Next(0.6f, 0.8f)));
            foreach (float x in new[] { -14.8f, -4.8f, 4.8f, 14.8f, 30.2f, 40.2f, 49.8f, 59.8f })
            {
                trees.Add((Flora + "StreetTree_Tall.prefab", new Vector3(x, Lift - 0.05f, -23f), Next(0f, 360f), Next(1f, 1.12f)));
                Solid(solid, "Trunk", new Vector3(x, 1.6f, -23f), new Vector3(0.4f, 3.2f, 1.4f), Surface("Wood"));
            }
            // over the street's edges, up on the decks
            for (int i = 0; i < 26; i++)
                foreach (float x in new[] { 15.1f, 29.9f })
                {
                    float z = Z0 + 2f + i * 3.5f;
                    if (Mathf.Abs(z + 23f) > 4f) hanging.Add((Bush(i + (x > 20f ? 1 : 0)), new Vector3(x, 7.15f, z), Next(0f, 360f), Next(0.95f, 1.25f)));
                }
            Merged(root, "Hedges", Assets, false, shrubs, 1);
            Merged(root, "Trees", Assets, true, trees, 1);
            Merged(root, "Deck gardens", Assets, true, hanging, 1);
        }

        static void Cage(Transform root, Transform solid)
        {
            foreach (var (x0, x1) in Wings) Unseen(solid, "Deck", new Vector3((x0 + x1) * 0.5f, 15.5f, -23f), new Vector3(x1 - x0 + 1f, 20.6f, 94f));
            foreach (float z in new[] { Z0 - 1f, 27.9f }) Unseen(solid, "Shell Z", new Vector3(22.5f, 14f, z), new Vector3(94f, 30f, 1.5f));
            foreach (float x in new[] { X0 - 1.1f, X1 + 1.1f }) Unseen(solid, "Shell X", new Vector3(x, 14f, -21f), new Vector3(1.5f, 30f, 100f));
            Lid(root, X0 - 2f, X1 + 2f, Z0 - 2f, 29f);
        }
    }
}
