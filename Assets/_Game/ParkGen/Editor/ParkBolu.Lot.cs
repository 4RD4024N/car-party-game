using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Cities.EditorTools;
using CarParty.Core;
using CarParty.Modes;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the lot itself: metres from its middle, the ground at 0. Bays, starts, lane and solid shapes stand where Map_Park_Stop has them.
    public static partial class ParkBolu
    {
        const float HalfX = 84.7f, HalfZ = 54.7f, Cut = 12f, LaneHalf = 3.5f, GateX = 83.9f, TunnelMouth = 106f, TunnelEnd = 151f;
        static string Assets => Folder + "/Bolu_Meshes.asset";

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("RestStop");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);

            var lamps = Layout(hall);
            BayLamps(hall, lamps, Assets);
            Ground(hall, solid);
            Walls(root.transform, solid);
            var trucks = ParkTrucks.Build();
            var lodge = new GameObject("Lodge").transform;
            lodge.SetParent(root.transform, false);
            Lodge(lodge, solid);
            Fuel(root.transform, solid);
            Street(root.transform, solid);
            Trees(root.transform, solid);
            Cage(root.transform, solid);
            foreach (float x in new[] { 72f, 58f, 44f, 30f })
            {
                var parked = PutTruck(root.transform, trucks[(int)(x / 14f) % 3], "Parked truck", new Vector3(x, 0f, -33f), 340f);
                parked.AddComponent<BoxCollider>();
                Box(parked);
            }
            Motorway(root.transform, road, trucks);
            Rig(root.transform, hall, trucks);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Park_Stop ----------

        static Vector3[] Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            var lamps = new List<Vector3>();
            void Row(int count, Vector3 from, Vector3 step, Vector3 into)
            {
                into = into.normalized;
                var right = new Vector3(into.z, 0f, -into.x);
                for (int i = 0; i < count; i++)
                {
                    var at = from + step * i;
                    bays.Add(new ParkingHallView.Bay { position = at, into = into, indicators = Array.Empty<Renderer>() });
                    lamps.Add(at + into * 2.85f + right * 1.35f);
                }
            }
            Row(41, new Vector3(64f, 0f, 49.5f), new Vector3(-3.2f, 0f, 0f), Vector3.forward);
            Row(18, new Vector3(50f, 0f, 29f), new Vector3(-3.2f, 0f, 0f), Vector3.back);
            Row(18, new Vector3(50f, 0f, 23f), new Vector3(-3.2f, 0f, 0f), Vector3.forward);
            Row(12, new Vector3(80f, 0f, 36f), new Vector3(0f, 0f, -3.2f), Vector3.right);
            Row(12, new Vector3(-80f, 0f, 36f), new Vector3(0f, 0f, -3.2f), Vector3.left);
            Row(13, new Vector3(19.2f, 0f, -31f), new Vector3(-3.2f, 0f, 0f), Vector3.back);
            const float slant = 3.2f * 1.41421356f;
            Row(9, new Vector3(-34f, 0f, -24f), new Vector3(-slant, 0f, 0f), new Vector3(-1f, 0f, -1f));
            Row(9, new Vector3(-30f, 0f, -43f), new Vector3(-slant, 0f, 0f), new Vector3(1f, 0f, -1f));
            hall.Bays = bays.ToArray();
            hall.Starts = Enumerable.Range(0, 12).Select(i => new ParkingHallView.StartPose
            {
                position = new Vector3(44f - i * 5f, 0.6f, i % 2 == 0 ? 11f : 4f),
                forward = i % 2 == 0 ? Vector3.left : Vector3.right,
            }).ToArray();
            return lamps.ToArray();
        }

        // ---------- ground ----------

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), paint = new(), marks = new();
            floor.Flat(Asphalt, 0f, new(-HalfX + Cut, -HalfZ), new(-HalfX, -HalfZ + Cut), new(-HalfX, HalfZ - Cut), new(-HalfX + Cut, HalfZ), new(HalfX - Cut, HalfZ), new(HalfX, HalfZ - Cut), new(HalfX, -HalfZ + Cut), new(HalfX - Cut, -HalfZ));
            foreach (int s in new[] { -1, 1 })
            {
                floor.Rect(Asphalt, 0f, Mathf.Min(s * HalfX, s * TunnelEnd), Mathf.Max(s * HalfX, s * TunnelEnd), LaneZ - 5.1f, LaneZ + 5.1f);
                // kerbs along the service road up to the tunnel
                foreach (int side in new[] { -1, 1 })
                    floor.Box(new Vector3(s * (HalfX + TunnelMouth) * 0.5f, 0.02f, LaneZ + side * 5.2f), new Vector3(TunnelMouth - HalfX, 0.24f, 0.34f), Kerb);
            }
            // islands with trees, the lodge's forecourt, the pumps' islands
            floor.Island(Round(53f, 61f, 20f, 32f, 2f), Rise, Turf);
            floor.Island(Round(-14.6f, -6.6f, 20f, 32f, 2f), Rise, Turf);
            floor.Island(Round(-23f, 23f, -38.6f, -34.1f, 0.7f), Rise, Paving);
            foreach (float z in new[] { 34f, 22f, 10f }) floor.Island(Round(-52f, -36f, z - 1.2f, z + 1.2f, 1.1f), 0.22f, Slabs, 0.24f);
            // the fuel court is concrete slabs
            for (int i = 0; i < 8; i++)
            for (int k = 0; k < 7; k++)
                floor.Rect(Slabs, 0.008f, -60f + i * 4f + 0.02f, -56f + i * 4f - 0.02f, 7f + k * 4.4f + 0.02f, 11.4f + k * 4.4f - 0.02f);

            Bays(hall.Bays, paint, floor, marks, i => i < 41 || i >= 77 && i < 114);
            ParkKit.Wear(hall, Assets);
            Lines(paint);
            Tracks(marks);
            Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));

            var asphalt = Surface("Asphalt");
            Solid(solid, "Floor", new Vector3(0f, -2f, 0f), new Vector3(HalfX * 2f + 2f, 4f, HalfZ * 2f + 2f), asphalt);
            foreach (var (name, x0, x1, z0, z1, high, surface) in new[]
            {
                ("Island", 53f, 61f, 20f, 32f, Rise, "Grass"), ("Island", -14.6f, -6.6f, 20f, 32f, Rise, "Grass"), ("Forecourt", -23f, 23f, -38.6f, -34.1f, Rise, "Stone"),
                ("Pump island", -52f, -36f, 32.8f, 35.2f, 0.22f, "Concrete"), ("Pump island", -52f, -36f, 20.8f, 23.2f, 0.22f, "Concrete"), ("Pump island", -52f, -36f, 8.8f, 11.2f, 0.22f, "Concrete"),
            })
                Solid(solid, name, new Vector3((x0 + x1) * 0.5f, high * 0.5f - 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, high + 1f, z1 - z0), Surface(surface));
        }

        static void Lines(Cells paint)
        {
            const float y = PaintHeight;
            // the trucks' lane: solid yellow edges, hatched where the gates' arms come down
            foreach (int side in new[] { -1, 1 })
            {
                foreach (var (a, b) in new[] { (-TunnelEnd, -8f), (8f, TunnelEnd) }) paint.Line(new Vector2(a, LaneZ + side * LaneHalf), new Vector2(b, LaneZ + side * LaneHalf), 0.2f, y, Yellow);
                for (int i = 0; i < 7; i++)
                {
                    float x = side * (72f + i * 1.6f);
                    paint.Line(new Vector2(x - 0.9f, LaneZ - LaneHalf + 0.3f), new Vector2(x + 0.9f, LaneZ + LaneHalf - 0.3f), 0.26f, y, Yellow);
                }
                // what comes along it, for whoever drives in toward the middle; drawn out along the road, as such signs are
                var toward = new Vector3(-side, 0f, 0f);
                Sign(Symbol.Warning, new Vector3(side * 31f, y, LaneZ), Right(toward), toward * 2.2f, 1.9f, f => paint.Face(Yellow, f));
                // a walk across it from the lot to the lodge
                paint.Line(new Vector2(side * 4.4f, LaneZ - 5f), new Vector2(side * 4.4f, LaneZ + 5f), 0.2f, y, White);
            }
            for (float x = -3.6f; x <= 3.7f; x += 1.2f) paint.Rect(White, y, x - 0.32f, x + 0.32f, LaneZ - LaneHalf - 0.4f, LaneZ + LaneHalf + 0.4f);
            // which way the aisles run
            foreach (float x in new[] { 40f, 12f, -26f }) Arrow(paint, new Vector2(x, 39.5f), Vector2.left);
            foreach (float x in new[] { 30f, -2f }) Arrow(paint, new Vector2(x, 14.5f), Vector2.right);
            foreach (float x in new[] { -28f, -64f }) Arrow(paint, new Vector2(x, 30f), Vector2.down);
            foreach (float x in new[] { 10f, -20f }) Arrow(paint, new Vector2(x, -17f), Vector2.left);
            Arrow(paint, new Vector2(66f, 10f), Vector2.up);
            // the trucks' own places
            var ahead = new Vector2(Mathf.Sin(340f * Mathf.Deg2Rad), Mathf.Cos(340f * Mathf.Deg2Rad));
            for (float x = 23f; x <= 80f; x += 14f)
                paint.Line(new Vector2(x, -33f) - ahead * 9f, new Vector2(x, -33f) + ahead * 9.5f, 0.16f, y, White);
            // the pumps' stopping lines
            foreach (float z in new[] { 28f, 16f }) paint.Line(new Vector2(-52f, z), new Vector2(-36f, z), 0.14f, y + 0.004f, Yellow);
        }

        // where tyres always go: down the trucks' lane, round the ends of the rows
        static void Tracks(Cells marks)
        {
            void Path(float width, float strength, params Vector2[] p) => Track(marks, width, strength, p);
            foreach (float wheel in new[] { -1.05f, 1.05f })
                for (float x = -100f; x < 100f; x += 50f) Path(0.5f, 0.3f, new Vector2(x - 4f, LaneZ + wheel), new Vector2(x + 27f, LaneZ + wheel + 0.05f), new Vector2(x + 54f, LaneZ + wheel));
            foreach (float r in new[] { 5.2f, 6.7f })
            {
                Path(0.24f, 0.42f, new Vector2(48f, 37.6f + r - 5.2f), new Vector2(57f, 34.5f + r - 1f), new Vector2(57f + r + 1f, 26f), new Vector2(57f, 17f - r + 3f), new Vector2(47f, 14.4f - r + 5.2f));
                Path(0.24f, 0.36f, new Vector2(-4f, 37.6f + r - 5.2f), new Vector2(-11f, 34.5f + r - 1f), new Vector2(-11f - r - 1f, 26f), new Vector2(-10f, 17f - r + 3f), new Vector2(0f, 14.4f - r + 5.2f));
                Path(0.24f, 0.4f, new Vector2(8f, 6f + r), new Vector2(-14f, 5f + r), new Vector2(-24f + r, -4f), new Vector2(-26f + r, -16f));
                Path(0.24f, 0.34f, new Vector2(-72f + r, 20f), new Vector2(-73f + r, 4f), new Vector2(-66f, -8f - r), new Vector2(-50f, -14f - r + 3f));
            }
        }

        // ---------- walls, gates, tunnels ----------

        static void Walls(Transform root, Transform solid)
        {
            var cells = new Cells();
            var stone = Surface("Stone");
            const float x = 84.35f, z = 54.35f;
            Vector2 P(float px, float pz) => new(px, pz);
            float c = Cut + 0.15f;
            foreach (int s in new[] { -1, 1 })
            {
                Wall(cells, solid, stone, P(-x + c, s * z), P(x - c, s * z));
                Wall(cells, solid, stone, P(s * x, s * (z - c)), P(s * (x - c), s * z));
                Wall(cells, solid, stone, P(-s * x, s * (z - c)), P(-s * (x - c), s * z));
                Wall(cells, solid, stone, P(s * x, -3.7f), P(s * x, z - c));
                Wall(cells, solid, stone, P(s * x, -z + c), P(s * x, -12.3f));
                // the gate: two stone piers under a timber lintel
                foreach (var (z0, z1) in new[] { (-4.6f, -3.7f), (-12.3f, -11.4f) })
                {
                    cells.Masonry(new Vector3(s * 84.2f, 2.85f, (z0 + z1) * 0.5f), new Vector3(1.2f, 5.7f, z1 - z0), null, 0.52f, 0.7f);
                    Solid(solid, "Gate pier", new Vector3(s * 84.2f, 3.1f, (z0 + z1) * 0.5f), new Vector3(1.2f, 6.2f, z1 - z0), stone);
                }
                cells.Box(new Vector3(s * 84.2f, 6.02f, LaneZ), new Vector3(0.8f, 0.7f, 10.4f), WoodDark, null, true);
                cells.Box(new Vector3(s * 84.2f, 6.5f, LaneZ), new Vector3(1.7f, 0.2f, 11.2f), Kerb, null, true);
                Solid(solid, "Gate box", new Vector3(s * 84f, 0.6f, -3.275f), new Vector3(0.6f, 1.2f, 0.75f), Surface("Metal"));
                Tunnel(cells, s);
            }
            Show(root, "Walls", Keep(cells.Loose("Walls"), Assets), true, ParkKit.Ground);
        }

        static void Tunnel(Cells cells, int s)
        {
            float mouth = s * TunnelMouth;
            Vector3 At(float x, float y, float off) => new(mouth + s * x, y, LaneZ + off);
            void Block(float x0, float x1, float y0, float y1, float o0, float o1, Vector2Int cell, bool under = false, Vector2Int? top = null) =>
                cells.Box(At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (o0 + o1) * 0.5f), new Vector3(x1 - x0, y1 - y0, o1 - o0), cell, null, under, top);
            void Stones(float x0, float x1, float y0, float y1, float o0, float o1) => cells.Masonry(At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (o0 + o1) * 0.5f), new Vector3(x1 - x0, y1 - y0, o1 - o0), null, 0.55f, 0.95f);
            const float half = ParkShaper.Clear, thick = 3.7f, high = ParkShaper.Roof, length = TunnelEnd - TunnelMouth;
            foreach (int side in new[] { -1, 1 })
            {
                float a = side < 0 ? -half - thick : half, b = a + thick;
                // lighter at the mouth, black where the hill has it
                foreach (var (x0, x1, cell) in new[] { (0f, 9f, C(14, 1)), (9f, 18f, Dark), (18f, length, Black) }) Block(x0, x1, -0.4f, high, a, b, cell);
                // the front: stone piers, wings stepping down into the bank
                Stones(-0.9f, 0.1f, -0.1f, high + 1.1f, side < 0 ? -half - 1.5f : half, side < 0 ? -half : half + 1.5f);
                for (int i = 0; i < 4; i++)
                {
                    float o0 = half + 1.5f + i * 2.1f;
                    Stones(-0.5f, 0.3f, -0.1f, high + 0.5f - i * 1.5f, side < 0 ? -o0 - 2.1f : o0, side < 0 ? -o0 : o0 + 2.1f);
                    Block(-0.6f, 0.4f, high + 0.5f - i * 1.5f, high + 0.68f - i * 1.5f, side < 0 ? -o0 - 2.15f : o0, side < 0 ? -o0 : o0 + 2.15f, Kerb, true);
                }
            }
            foreach (var (x0, x1, cell) in new[] { (0f, 9f, C(14, 1)), (9f, 18f, Dark), (18f, length, Black) }) Block(x0, x1, high - 0.45f, high + 0.2f, -half - thick, half + thick, cell, true, Turf);
            Block(-0.7f, 0.1f, high - 0.6f, high + 1.1f, -half, half, StoneGrey, true);
            Stones(-0.82f, 0f, high - 0.6f, high + 1.1f, -half, half);
            Block(-0.95f, 0.3f, high + 1.1f, high + 1.3f, -half - 1.6f, half + 1.6f, Kerb, true);
            Block(length - 0.5f, length, -0.4f, high, -half, half, Black);
        }

        // ---------- the lodge ----------

        static void Lodge(Transform root, Transform solid)
        {
            const float x0 = -22f, x1 = 22f, back = -53.7f, front = -38f, wall = 4.3f;
            Vector2Int plaster = CityHouseKit.Wall, tile = C(13, 3), glass = CityFacades.GlassCell, trim = WoodDark, board = C(0, 13);
            var d = new CityHouseKit.Draft();
            // the front: bays of glass between timber posts on a stone foot, the way in under a gable
            d.On(0f, front);
            d.Pane(x0, x1, 0f, wall, 0f, plaster);
            for (int i = 0; i < 12; i++)
            {
                float a = x0 + 0.5f + i * 3.583f, b = a + 3.583f;
                bool door = i == 6;
                d.Pane(a + 0.2f, b - 0.2f, door ? 0.14f : 0.95f, 3.25f, 0.05f, glass);
                d.Box(a - 0.16f, a + 0.16f, 0.14f, 3.5f, 0f, 0.22f, Wood);
                if (!door)
                {
                    d.Box(a + 0.16f, b - 0.16f, 0.14f, 0.85f, 0f, 0.3f, Stone);
                    d.Box(a + 0.1f, b - 0.1f, 0.85f, 0.95f, 0f, 0.36f, Kerb, "b");
                    d.Box((a + b) * 0.5f - 0.05f, (a + b) * 0.5f + 0.05f, 0.95f, 3.25f, 0.05f, 0.12f, trim);
                    d.Box(a + 0.16f, b - 0.16f, 2.5f, 2.6f, 0.05f, 0.12f, trim);
                }
                else foreach (float x in new[] { a + 0.25f, (a + b) * 0.5f, b - 0.25f }) d.Box(x - 0.08f, x + 0.08f, 0.14f, 3.25f, 0.05f, 0.14f, trim);
            }
            d.Box(x1 - 0.68f, x1 - 0.36f, 0.14f, 3.5f, 0f, 0.22f, Wood);
            // a deep roof edge over the forecourt
            d.Box(x0 - 0.36f, x1 + 0.36f, 3.5f, 3.68f, 0f, 2.6f, trim, "b");
            d.Box(x0 - 0.36f, x1 + 0.36f, 3.68f, 4.3f, 2.3f, 2.6f, Wood, "");
            d.Face(tile, new Vector3(x0 - 0.36f, 4.32f, 2.6f), new Vector3(x1 + 0.36f, 4.32f, 2.6f), new Vector3(x1 + 0.36f, 4.62f, 0f), new Vector3(x0 - 0.36f, 4.62f, 0f));
            for (int i = 0; i <= 12; i++)
            {
                float x = x0 + 0.5f + i * 3.583f;
                d.Box(x - 0.1f, x + 0.1f, 3.3f, 3.5f, 0f, 2.3f, Wood, "u");
            }
            // porch posts, where the old map's stand
            foreach (float x in new[] { -0.45f, 3.95f }) d.Box(x - 0.16f, x + 0.16f, 0.14f, 3.5f, 2.64f, 2.96f, Wood, "ud");
            d.Gable(-4.6f, 8.1f, 4.4f, 8.3f, -7f, 2.75f, Wood, tile, 0.5f);
            d.Box(-3.2f, 6.7f, 4.3f, 4.75f, 2.4f, 2.8f, trim, "b");
            // sides and back
            foreach (var (yaw, out1, width, middle) in new[] { (90f, x1, front - back, (front + back) * 0.5f), (-90f, -x0, front - back, (front + back) * 0.5f), (180f, -back, x1 - x0, 0f) })
            {
                d.On(yaw, out1);
                float sign = yaw > 0f && yaw < 100f ? -1f : 1f, m = yaw == 180f ? 0f : middle * sign;
                d.Pane(m - width * 0.5f, m + width * 0.5f, 0f, wall, 0f, plaster);
                d.Box(m - width * 0.5f - 0.05f, m + width * 0.5f + 0.05f, 0f, 0.95f, 0f, 0.14f, Stone);
                int n = Mathf.RoundToInt(width / 3.6f);
                for (int i = 0; i < n; i++) d.Window(m - width * 0.5f + width * (i + 0.5f) / n, 1.5f, 1.7f, 1.5f, trim, true);
                for (int i = 0; i <= n; i++) d.Box(m - width * 0.5f + width * i / n - 0.12f, m - width * 0.5f + width * i / n + 0.12f, 0.95f, wall, 0f, 0.1f, Wood, "bd");
            }
            d.Free();
            TiledHip(d, x0 - 0.9f, x1 + 0.9f, back - 0.8f, front + 0.5f, 4.3f, 8.9f, tile);
            // chimney of field stone, dormers' vents
            d.Box(-15.6f, -13.8f, 5f, 9.9f, -47.6f, -46f, StoneGrey, "d");
            d.Box(-15.8f, -13.6f, 9.9f, 10.15f, -47.8f, -45.8f, Kerb, "");
            foreach (float x in new[] { 13f, 17f }) d.Box(x - 0.5f, x + 0.5f, 6f, 7.7f, -49.5f, -48.5f, Dark, "d");
            var whole = d.Loose("Lodge");
            var split = CityFacades.Split(whole, "Lodge");
            UnityEngine.Object.DestroyImmediate(whole);
            var go = Show(root, "Lodge", Keep(split, Assets), true, ParkKit.Ground, Windows);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            CarParty.Surfaces.DriveSurfaceTag.Set(go, Surface("Stone"));

            // two peaks cut out of pale wood on the gable, lit from below
            var signs = new Shape();
            Sign(Symbol.Peaks, new Vector3(1.75f, 6.05f, front + 2.93f), Vector3.left, Vector3.up, 1.9f, f => signs.Face(Cream, 0.3f, 0.9f, f));
            // lamps under the edge
            for (int i = 0; i < 12; i++) signs.Box(new Vector3(x0 + 2.3f + i * 3.583f, 3.47f, front + 1.4f), new Vector3(0.5f, 0.07f, 0.22f), Warm, null, 0.4f, 2.2f);
            Show(root, "Signs", Keep(signs.Loose("LodgeSigns"), Assets), false, CoatBaker.Coat(true));

            foreach (var (prop, x, yaw) in new[] { ("CityPlanter", -18.5f, 0f), ("CityPlanter", -8.3f, 0f), ("CityPlanter", 10.6f, 0f), ("CityPlanter", 19f, 0f), ("CityBin", -3.4f, 0f), ("CityBin", 7f, 0f), ("CityMenuBoard", -5.4f, 15f) })
            {
                var thing = Prop(root, $"Assets/_Game/CityGen/Props/{prop}.prefab", new Vector3(x, Rise, front + 0.95f), yaw);
                if (prop == "CityPlanter") Solid(solid, "Planter", new Vector3(x, 0.55f, front + 0.95f), new Vector3(3.1f, 1f, 1.2f), Surface("Stone"));
            }
        }

        // a hipped roof in courses of tiles, each a hand over the one below, with caps along its edges
        static void TiledHip(CityHouseKit.Draft d, float x0, float x1, float z0, float z1, float y0, float y1, Vector2Int cell)
        {
            const int courses = 11;
            const float lip = 0.055f;
            float run = (z1 - z0) * 0.5f;
            Vector3[] Ring(float t, float up)
            {
                float r = run * t, y = Mathf.Lerp(y0, y1, t) + up;
                return new[] { new Vector3(x0 + r, y, z1 - r), new Vector3(x1 - r, y, z1 - r), new Vector3(x1 - r, y, z0 + r), new Vector3(x0 + r, y, z0 + r) };
            }
            for (int k = 0; k < courses; k++)
            {
                Vector3[] a = Ring(k / (float)courses, 0f), b = Ring(k / (float)courses, lip), c = Ring((k + 1f) / courses, 0f);
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    d.Face(k % 2 == 0 ? cell : C(12, 3), a[i], a[j], b[j], b[i]);
                    if (k == courses - 1 && i % 2 == 1) d.Face(cell, b[i], b[j], c[j]);
                    else d.Face(cell, b[i], b[j], c[j], c[i]);
                }
            }
            var under = Ring(0f, 0f);
            d.Face(WoodDark, under[0], under[3], under[2], under[1]);
            d.Box(x0 + run - 0.1f, x1 - run + 0.1f, y1 - 0.06f, y1 + 0.14f, (z0 + z1) * 0.5f - 0.16f, (z0 + z1) * 0.5f + 0.16f, C(12, 3), "");
        }

        // ---------- fuel ----------

        static void Fuel(Transform root, Transform solid)
        {
            Color32 brand = new(30, 62, 118, 255), dash = new(240, 118, 36, 255);
            var s = new Shape();
            // the canopy: a flat box with a rounded edge in the brand's bands, lamps let in underneath
            const float cx = -44f, cz = 22f, w = 32f, l = 31.4f;
            s.Box(new Vector3(cx, 6.5f, cz), new Vector3(w - 0.4f, 1.1f, l - 0.4f), Cream, null, 0.4f);
            s.Box(new Vector3(cx, 6.72f, cz), new Vector3(w, 0.62f, l), brand, null, 0.5f);
            s.Box(new Vector3(cx, 6.3f, cz), new Vector3(w + 0.04f, 0.16f, l + 0.04f), dash, null, 0.5f, 0.7f);
            for (int i = 0; i < 4; i++)
            for (int k = 0; k < 5; k++)
                s.Box(new Vector3(cx - 11.4f + i * 7.6f, 5.93f, cz - 12f + k * 6f), new Vector3(1.3f, 0.06f, 1.3f), Cream, null, 0.4f, 3f);
            foreach (float x in new[] { -38.5f, -49.5f })
            foreach (float z in new[] { 34f, 22f, 10f })
            {
                s.Box(new Vector3(x, 3.1f, z), new Vector3(0.54f, 5.8f, 0.54f), Cream, null, 0.4f);
                s.Box(new Vector3(x, 0.72f, z), new Vector3(0.7f, 1f, 0.7f), brand, null, 0.4f);
                s.Box(new Vector3(x, 1.28f, z), new Vector3(0.72f, 0.12f, 0.72f), dash, null, 0.4f);
                Solid(solid, "Canopy post", new Vector3(x, 3.1f, z), new Vector3(0.6f, 5.8f, 0.6f), Surface("Metal"));
            }
            foreach (float z in new[] { 34f, 22f, 10f })
            {
                foreach (float x in new[] { -41.25f, -44f, -46.75f }) Pump(s, new Vector3(x, 0.22f, z), brand, dash);
                Solid(solid, "Pumps", new Vector3(-44f, 1.35f, z), new Vector3(6.6f, 2.3f, 0.85f), Surface("Metal"));
                foreach (float side in new[] { -7.4f, 7.4f }) s.Bar(new Vector3(cx + side, 0.2f, z), new Vector3(cx + side, 1.05f, z), 0.14f, 0.14f, dash, 10);
            }
            PriceSign(s, new Vector3(-20f, 0f, 2.5f), brand, dash);
            Solid(solid, "Price sign", new Vector3(-20f, 3.6f, 2.5f), new Vector3(1.6f, 7.2f, 0.8f), Surface("Metal"));
            // the tall sign to the motorway, on two legs behind the wall
            var tall = new Vector3(-44f, 0f, -60.5f);
            foreach (float x in new[] { -1.7f, 1.7f }) s.Box(tall + new Vector3(x, 6.5f, 0f), new Vector3(0.55f, 13.6f, 0.55f), Steel, null, 0.4f);
            s.Box(tall + Vector3.up * 14.6f, new Vector3(6.6f, 4f, 0.7f), brand, null, 0.4f);
            s.Box(tall + Vector3.up * 12.45f, new Vector3(6.62f, 0.3f, 0.72f), dash, null, 0.4f, 0.7f);
            foreach (float side in new[] { -1f, 1f }) Sign(Symbol.Peaks, tall + new Vector3(0f, 14.75f, side * 0.37f), new Vector3(-side, 0f, 0f), Vector3.up, 2.6f, f => s.Face(Cream, 0.4f, 1.6f, f));
            Show(root, "Fuel", Keep(s.Loose("Fuel"), Assets), true, CoatBaker.Coat(true));
        }

        static void Pump(Shape s, Vector3 foot, Color32 brand, Color32 dash)
        {
            s.Box(foot + Vector3.up * 0.08f, new Vector3(1.1f, 0.16f, 0.84f), Grey);
            s.Box(foot + Vector3.up * 0.95f, new Vector3(0.92f, 1.6f, 0.6f), Cream, null, 0.5f);
            s.Box(foot + Vector3.up * 0.55f, new Vector3(0.94f, 0.5f, 0.62f), brand, null, 0.5f);
            s.Box(foot + Vector3.up * 1.98f, new Vector3(1.02f, 0.46f, 0.7f), brand, null, 0.5f);
            s.Box(foot + Vector3.up * 1.77f, new Vector3(1.03f, 0.06f, 0.71f), dash, null, 0.5f, 0.6f);
            foreach (float side in new[] { -1f, 1f })
            {
                s.Box(foot + new Vector3(0f, 1.36f, side * 0.305f), new Vector3(0.62f, 0.44f, 0.03f), Coal, null, 0.8f);
                s.Box(foot + new Vector3(0f, 1.4f, side * 0.32f), new Vector3(0.46f, 0.1f, 0.02f), Amber, null, 0.4f, 1.6f);
                // the hose from high on the side to its nozzle
                foreach (float x in new[] { -0.52f, 0.52f })
                {
                    Vector3 a = foot + new Vector3(x, 1.75f, side * 0.14f), b = foot + new Vector3(x * 1.32f, 0.75f, side * 0.24f), c = foot + new Vector3(x * 1.06f, 1.02f, side * 0.22f);
                    s.Bar(a, b, 0.035f, 0.035f, Coal, 6);
                    s.Bar(b, c, 0.035f, 0.035f, Coal, 6);
                    s.Box(c + Vector3.up * 0.1f, new Vector3(0.08f, 0.3f, 0.12f), x < 0f ? Red : brand, null, 0.5f);
                }
            }
        }

        static void PriceSign(Shape s, Vector3 foot, Color32 brand, Color32 dash)
        {
            s.Box(foot + Vector3.up * 0.25f, new Vector3(1.9f, 0.5f, 1.05f), Grey);
            s.Box(foot + Vector3.up * 3.8f, new Vector3(1.6f, 6.7f, 0.56f), Cream, null, 0.45f);
            s.Box(foot + Vector3.up * 6.2f, new Vector3(1.66f, 1.9f, 0.62f), brand, null, 0.45f);
            foreach (float y in new[] { 5.2f, 1.6f }) s.Box(foot + Vector3.up * y, new Vector3(1.67f, 0.12f, 0.63f), dash, null, 0.45f, 0.8f);
            s.Box(foot + Vector3.up * 1f, new Vector3(1.66f, 1.1f, 0.62f), brand, null, 0.45f);
            foreach (float side in new[] { -1f, 1f }) Sign(Symbol.Peaks, foot + new Vector3(0f, 6.25f, side * 0.325f), new Vector3(-side, 0f, 0f), Vector3.up, 0.86f, f => s.Face(Cream, 0.4f, 1.6f, f));
        }

        // ---------- lamps, trees ----------

        static void Street(Transform root, Transform solid)
        {
            var masts = new Shape();
            var metal = Surface("Metal");
            void Put(float x, float y, float z, float high, params float[] yaws)
            {
                Mast(masts, new Vector3(x, y, z), high, yaws);
                Solid(solid, "Mast", new Vector3(x, y + high * 0.5f, z), new Vector3(0.4f, high, 0.4f), metal);
            }
            foreach (float x in new[] { 38.8f, 19.6f, 3.6f })
            {
                Put(x, 0f, 26f, 8.5f, 90f, -90f);
                // one plinth with the two bay posts that stand against it
                masts.Box(new Vector3(x, 0.17f, 26f), new Vector3(0.56f, 0.34f, 1.7f), Grey, null, 0.15f, 0f, 0.05f);
            }
            foreach (float x in new[] { -42f, -64f }) Put(x, 0f, -29.2f, 8.5f, 0f);
            foreach (float x in new[] { 50f, 65f }) Put(x, 0f, -47f, 8.5f, 0f);
            foreach (float x in new[] { 20.5f, -20.5f }) Put(x, Rise, -35.6f, 5.4f, 0f);
            // the gates' arms' boxes and a warning head on each pier
            foreach (int s in new[] { -1, 1 })
            {
                masts.Box(new Vector3(s * 84f, 0.6f, -3.275f), new Vector3(0.6f, 1.2f, 0.75f), Amber, null, 0.4f);
                masts.Box(new Vector3(s * 84f, 1.23f, -3.275f), new Vector3(0.66f, 0.08f, 0.8f), Coal);
                foreach (float z in new[] { -4.15f, -11.85f }) masts.Box(new Vector3(s * 83.5f, 4.6f, z), new Vector3(0.22f, 1.2f, 0.66f), Coal, null, 0.4f);
            }
            Show(root, "Masts", Keep(masts.Loose("Masts"), Assets), true, CoatBaker.Coat(true));
        }

        static void Trees(Transform root, Transform solid)
        {
            const string tea = "Assets/_Game/Art/Drift/TeaGenerated/Vegetation/", flora = "Assets/_Game/Art/Flora/";
            var wood = Surface("Wood");
            foreach (var (model, x, z, yaw, size) in new[]
            {
                (tea + "KitSpruceMid", -10.6f, 22.9f, 20f, 0.85f), (tea + "KitAlderB", -10.6f, 29.1f, 80f, 0.8f), (tea + "KitAlderB", 57f, 22.9f, 200f, 0.86f), (tea + "KitSpruceMid", 57f, 29.1f, 130f, 0.95f),
            })
            {
                Prop(root, model + ".prefab", new Vector3(x, Rise - 0.03f, z), yaw, size);
                Solid(solid, "Trunk", new Vector3(x, 1.3f, z), new Vector3(0.42f, 2.4f, 0.42f), wood);
            }
            foreach (var (model, x, z, yaw, size) in new[]
            {
                ("Bush_Wide", -12.6f, 25.9f, 0f, 0.8f), ("Bush_Round", -8.4f, 26.2f, 60f, 0.75f), ("Bush_Flowering", -12.4f, 21.8f, 90f, 0.7f), ("Bush_Wide", 55f, 26f, 30f, 0.85f), ("Bush_Flowering", 59f, 26.4f, 10f, 0.75f), ("Bush_Round", 58.8f, 30.2f, 45f, 0.7f),
            })
                Prop(root, flora + model + ".prefab", new Vector3(x, Rise - 0.03f, z), yaw, size);
        }

        // ---------- motorway ----------

        static void Motorway(Transform root, TrackBuildResult road, GameObject[] trucks)
        {
            var samples = road.samples;
            var middle = new Cells();
            Vector3 On(int i, float side, float up) => samples[i].position + samples[i].right * side + samples[i].up * up;
            // a concrete barrier down the middle
            var profile = new[] { (0.34f, 0f), (0.34f, 0.1f), (0.17f, 0.36f), (0.1f, 0.92f) };
            for (int i = 0; i < samples.Length - 1; i++)
            {
                foreach (int s in new[] { -1, 1 })
                    for (int k = 0; k < profile.Length - 1; k++)
                    {
                        Vector3 a = On(i, s * profile[k].Item1, profile[k].Item2), b = On(i + 1, s * profile[k].Item1, profile[k].Item2), c = On(i + 1, s * profile[k + 1].Item1, profile[k + 1].Item2), d = On(i, s * profile[k + 1].Item1, profile[k + 1].Item2);
                        if (s < 0) middle.Face(Concrete, a, b, c, d);
                        else middle.Face(Concrete, b, a, d, c);
                    }
                middle.Face(Concrete, On(i, -0.1f, 0.92f), On(i + 1, -0.1f, 0.92f), On(i + 1, 0.1f, 0.92f), On(i, 0.1f, 0.92f));
            }
            Show(root, "Median", Keep(middle.Loose("Median"), Assets), false, ParkKit.Ground);

            var lines = new Cells();
            for (int i = 0; i < samples.Length - 1; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    void Strip(float side, float wide, Vector2Int cell) =>
                        lines.Face(cell, On(i, side - wide, PaintHeight), On(i + 1, side - wide, PaintHeight), On(i + 1, side + wide, PaintHeight), On(i, side + wide, PaintHeight));
                    Strip(s * 0.95f, 0.08f, Yellow);
                    Strip(s * 8.5f, 0.08f, White);
                    if (Mathf.Repeat(samples[i].distance, 12f) < 5f) Strip(s * 4.7f, 0.08f, White);
                }
            Show(root, "Motorway lines", Keep(lines.Loose("MotorwayLines"), Assets), false, Paint);

            ParkRoad.Gantry(root, samples, 46f, 12.2f, Assets, "MotorwaySign");

            var go = new GameObject("Traffic");
            go.transform.SetParent(root, false);
            go.AddComponent<ParkTraffic>().Set(samples.Where((_, i) => i % 3 == 0).Select(s => s.position).ToArray(), new[]
            {
                new ParkTraffic.Lane { offset = 6.6f, speed = 22f, cars = 2, trucks = 3 }, new ParkTraffic.Lane { offset = 2.9f, speed = 31f, cars = 5 },
                new ParkTraffic.Lane { offset = -6.6f, speed = -22f, cars = 2, trucks = 3 }, new ParkTraffic.Lane { offset = -2.9f, speed = -30f, cars = 5 },
            }, AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset"), trucks);
        }

        // ---------- what the game needs ----------

        static void Box(GameObject truck)
        {
            var box = truck.GetComponent<BoxCollider>();
            (box.center, box.size) = (new Vector3(0f, 2f, 0f), new Vector3(3f, 4f, 16f));
        }

        // the unseen shell round the lot, the old map's own
        static void Cage(Transform root, Transform solid)
        {
            const float T = 2f, H = 40f, y = H * 0.5f - 1f;
            void Unseen(string name, Vector3 middle, Vector3 size, Quaternion? turn = null) => Solid(solid, name, middle, size, null, turn).AddComponent<CameraPassThrough>();
            foreach (int s in new[] { -1, 1 })
            {
                Unseen("Shell X", new Vector3(s * (HalfX + T * 0.5f), y, 0f), new Vector3(T, H, HalfZ * 2f + T * 2f));
                Unseen("Shell Z", new Vector3(0f, y, s * (HalfZ + T * 0.5f)), new Vector3(HalfX * 2f, H, T));
                foreach (int k in new[] { -1, 1 }) Unseen("Shell corner", new Vector3(s * 79.2f, y, k * 49.2f), new Vector3(T, H, 19f), Quaternion.LookRotation(new Vector3(-s, 0f, k)));
                Unseen("Gate barrier", new Vector3(s * 84.35f, 6f, LaneZ), new Vector3(0.7f, 12f, 7.2f));
            }
            // named so, and under the hall, the hall view adds no garage ceiling
            var ceiling = Solid(root, "CeilingCollision", new Vector3(0f, 26f, 0f), new Vector3(HalfX * 2f + 4f, 2f, HalfZ * 2f + 4f), null);
            ceiling.AddComponent<CameraPassThrough>();
            var kill = Solid(root, "KillVolume", Vector3.down * 30f, new Vector3(1400f, 10f, 1000f), null);
            kill.layer = 2; // Ignore Raycast
            kill.GetComponent<BoxCollider>().isTrigger = true;
        }

        static void Rig(Transform root, ParkingHallView hall, GameObject[] trucks)
        {
            var coat = CoatBaker.Coat(true);
            var moving = new[] { trucks[0], trucks[2] }.Select((prefab, i) =>
            {
                var shell = PutTruck(root, prefab, i == 0 ? "Lane truck" : "Lane tanker", new Vector3(-142f, 0f, LaneZ), 90f);
                shell.AddComponent<BoxCollider>();
                Box(shell);
                var body = shell.AddComponent<Rigidbody>();
                (body.isKinematic, body.useGravity) = (true, false);
                return new ParkStopRig.Truck { body = body, wheels = shell.GetComponentsInChildren<Transform>().Where(t => t.name.Contains("_wheel_")).ToArray() };
            }).ToArray();

            var arm = Keep(Boom(6.8f).Loose("Boom"), Assets);
            var booms = new[] { -1, 1 }.Select(s =>
            {
                var boom = Show(root, s < 0 ? "Boom in" : "Boom out", arm, true, coat).transform;
                boom.localPosition = new Vector3(s * GateX, 1.1f, -4.6f);
                return boom;
            }).ToArray();

            // two red lamps to a head, all in one mesh the rig blinks
            var warn = new Shape();
            foreach (int s in new[] { -1, 1 })
            foreach (float z in new[] { -4.15f, -11.85f })
            foreach (float y in new[] { 4.33f, 4.87f })
                warn.Bar(new Vector3(s * 83.4f, y, z), new Vector3(s * 83.34f, y, z), 0.2f, 0.2f, new Color32(255, 40, 24, 255), 12, 0.4f, 4f);
            var lamps = Show(root, "Warning lamps", Keep(warn.Loose("WarnLamps"), Assets), false, coat).GetComponent<Renderer>();
            var lights = new[] { -1, 1 }.Select(s =>
            {
                var light = new GameObject("Gate warning").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = new Vector3(s * 82f, 4.6f, LaneZ);
                (light.type, light.color, light.range, light.intensity, light.shadows) = (LightType.Point, new Color(1f, 0.16f, 0.08f), 24f, 26f, LightShadows.None);
                light.enabled = false;
                return light;
            }).ToArray();

            var rig = new GameObject("ParkStopRig").AddComponent<ParkStopRig>();
            rig.transform.SetParent(root, false);
            Vector3 W(float x) => root.TransformPoint(new Vector3(x, 0f, LaneZ));
            rig.Configure(hall, moving, W(-142f), W(142f), W(-84f), W(84f), booms[0], booms[1], lamps, lights, null, Array.Empty<Renderer>(), null, Array.Empty<Transform>(), Array.Empty<Transform>(), Array.Empty<Transform>());

            Links(hall);
        }

        static Vector2Int C(int x, int y) => new(x, y);
    }
}
