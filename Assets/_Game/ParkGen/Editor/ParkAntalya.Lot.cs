using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cameras;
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
    // the lot and the terminal: metres from the lot's middle, the ground at 0. Bays, starts, gates and solid shapes stand where Map_Park_Airport has them.
    public static partial class ParkAntalya
    {
        const float HalfX = 88.7f, SouthZ = 56.7f, Front = -57f, Cut = 16.2f, Kerbside = -50.3f, EntryZ = 22f, FenceX = 44f, FenceN = -36f, FenceS = 4f;
        const string Flora = "Assets/_Game/Art/Flora/", Street = "Assets/_Game/CityGen/Props/", Planes3D = "Assets/_Game/TrackGen/Biomes/GulfNight/Models/", Homes = "Assets/_Game/CityGen/Houses/";
        static string Assets => Folder + "/Antalya_Meshes.asset";
        static readonly Vector2Int Render = C(14, 4), RoofWhite = C(15, 15), RoofShade = C(3, 3), Blue = C(1, 7), Hedge = C(7, 15), Bed = C(15, 9), Sand = C(10, 4), Rail = C(13, 4);

        // two streets of houses across the boulevard
        static readonly (float x, float z, string model)[] Houses = new[] { "ModaApartment", "ModaShop", "ModaGardenFlats", "ModaCafe", "ModaBlock", "ModaCumba", "ModaApartment", "ModaStone", "ModaShop", "ModaBlock", "ModaGardenFlats", "ModaCafe",
                "ModaMansion", "ModaApartment", "ModaCumba", "ModaBlock", "ModaShop", "ModaGardenFlats", "ModaApartment" }
            .SelectMany((m, i) => new[] { (m, i, 0), (m, (i * 7 + 3) % 19, 1) }).Where(h => h.Item3 == 0 || h.Item2 % 4 != 1)
            .Select(h => (x: -190f + h.Item2 * 21f + h.Item3 * 9f, z: 128f + h.Item3 * 32f + (h.Item2 * 5 % 4) * 1.6f + Mathf.Abs(-190f + h.Item2 * 21f) * 0.075f, h.m)).ToArray();

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Airport");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);

            BayLamps(hall, Layout(hall), Assets);
            Ground(hall, solid);
            Walls(root.transform, solid);
            Terminal(root.transform, solid);
            var gates = Gates(root.transform, solid);
            Entry(root.transform, solid);
            BusStop(root.transform, solid);
            Masts(root.transform, solid);
            Gardens(root.transform, solid);
            Boulevard(root.transform, road);
            Cage(root.transform, solid);
            Rig(root.transform, hall, gates);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Park_Airport ----------

        static Vector3[] Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            var lamps = new List<Vector3>();
            void Row(int count, float x, float z, Vector3 step, Vector3 into)
            {
                for (int i = 0; i < count; i++)
                {
                    var at = new Vector3(x, 0f, z) + step * i;
                    bays.Add(new ParkingHallView.Bay { position = at, into = into, indicators = Array.Empty<Renderer>() });
                    lamps.Add(at + into * 2.85f + Right(into) * 1.35f);
                }
            }
            foreach (int s in new[] { -1, 1 })
            {
                var step = new Vector3(s * BayWidth, 0f, 0f);
                foreach (var (count, z, into) in new[] { (11, -32.5f, -1), (8, -19.5f, 1), (8, -13.5f, -1), (11, -0.5f, 1), (8, 7.5f, -1), (12, 33f, 1), (12, 39f, -1) }) Row(count, s * 5.6f, z, step, new Vector3(0f, 0f, into));
                Row(8, s * 84.5f, 1.6f, new Vector3(0f, 0f, -BayWidth), new Vector3(s, 0f, 0f));
            }
            foreach (var (count, x) in new[] { (9, 67.2f), (11, 35.2f), (11, -3.2f), (9, -41.6f) }) Row(count, x, 52.5f, new Vector3(-BayWidth, 0f, 0f), Vector3.forward);
            hall.Bays = bays.ToArray();
            hall.Starts = new[] { 10f, 5f, -10f, -15f, 30f, 25f, -30f, -35f, 50f, 45f, -50f, -55f }.Select((x, i) => new ParkingHallView.StartPose
            {
                position = new Vector3(x, 0.6f, i % 2 == 0 ? -41.5f : -46.8f), forward = i % 2 == 0 ? Vector3.left : Vector3.right,
            }).ToArray();
            return lamps.ToArray();
        }

        // ---------- ground ----------

        // where the old map's kerbs stand: x0, x1, z0, z1
        static readonly (float x0, float x1, float z0, float z1, Vector2Int fill, string surface)[] Islands =
        {
            (30.2f, 32.6f, -22.2f, -10.8f, Bed, "Grass"), (-32.6f, -30.2f, -22.2f, -10.8f, Bed, "Grass"), (43f, 45.4f, 30.3f, 41.7f, Bed, "Grass"), (-45.4f, -43f, 30.3f, 41.7f, Bed, "Grass"),
            (5f, 46f, 20.6f, 22.4f, Paving, "Stone"), (-46f, -5f, 20.6f, 22.4f, Paving, "Stone"), (55f, 69f, -30f, -6f, Turf, "Grass"), (-69f, -55f, -30f, -6f, Turf, "Grass"), (56f, 78f, 23.4f, 27.4f, Paving, "Stone"),
        };

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), paint = new(), marks = new();
            floor.Flat(Asphalt, 0f, new(-HalfX, Front), new(-HalfX, SouthZ - Cut), new(-HalfX + Cut, SouthZ), new(HalfX - Cut, SouthZ), new(HalfX, SouthZ - Cut), new(HalfX, Front));
            // the way in, off the boulevard
            var way = new Vector2[] { new(-88f, 22f), new(-104f, 22f), new(-120f, 24.5f), new(-134f, 32f), new(-144f, 44f), new(-150f, 60f), new(-153f, 74f), new(-154f, 92.5f) };
            for (int i = 0; i < way.Length - 1; i++)
            {
                Vector2 Side(int k) => Vector2.Perpendicular((way[Mathf.Min(k + 1, way.Length - 1)] - way[Mathf.Max(k - 1, 0)]).normalized);
                Vector2 a = way[i], b = way[i + 1], u = Side(i), v = Side(i + 1);
                floor.Flat(Asphalt, 0.01f, a - u * 5f, a + u * 5f, b + v * 5f, b - v * 5f);
                foreach (int s in new[] { -1, 1 })
                {
                    paint.Flat(White, PaintHeight + 0.01f, a + u * (s * 4.6f - 0.07f), a + u * (s * 4.6f + 0.07f), b + v * (s * 4.6f + 0.07f), b + v * (s * 4.6f - 0.07f));
                    var mid = (a + b) * 0.5f + (u + v) * 0.5f * s * 5.2f;
                    var d = b + v * (s * 5.2f) - (a + u * (s * 5.2f));
                    floor.Box(new Vector3(mid.x, 0.05f, mid.y), new Vector3(0.34f, 0.24f, d.magnitude), Kerb, Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
                }
            }
            // the kerbside: where cars stop to let people out, in concrete slabs
            for (float x = -88f; x < 87f; x += 5.5f)
                floor.Rect(Slabs11, 0.008f, x + 0.02f, x + 5.48f, Kerbside + 0.05f, -44.4f);
            floor.Island(new Vector2[] { new(-88f, Front), new(-88f, Kerbside), new(88f, Kerbside), new(88f, Front) }, Rise, Paving);
            // a band of warm stone along the doors
            floor.Rect(Sand, Rise + 0.004f, -87f, 87f, -56.9f, -54.2f);
            foreach (var i in Islands) floor.Island(Round(i.x0, i.x1, i.z0, i.z1, Mathf.Min(1.1f, (i.z1 - i.z0) * 0.45f)), Rise, i.fill);

            // four wide bays by the terminal for those who need them, on blue
            for (int i = 0; i < 2; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * (5.6f + i * BayWidth);
                    paint.Rect(Blue, 0.012f, x - 1.5f, x + 1.5f, -35.4f, -29.6f);
                }
            Bays(hall.Bays, paint, floor, marks, i => Mathf.Abs(hall.Bays[i].position.z) > 30f || Mathf.Abs(hall.Bays[i].position.x) > 80f || Mathf.Approximately(hall.Bays[i].position.z, 7.5f));
            ParkKit.Wear(hall, Assets);
            Lines(paint);
            Tracks(marks);
            Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));

            Solid(solid, "Floor", new Vector3(0f, -2f, 0f), new Vector3(HalfX * 2f + 2f, 4f, SouthZ * 2f + 2f), Surface("Asphalt"));
            Solid(solid, "Walk", new Vector3(0f, Rise * 0.5f - 0.5f, (Front + Kerbside) * 0.5f), new Vector3(176f, Rise + 1f, Kerbside - Front), Surface("Stone"));
            foreach (var i in Islands)
                Solid(solid, "Island", new Vector3((i.x0 + i.x1) * 0.5f, Rise * 0.5f - 0.5f, (i.z0 + i.z1) * 0.5f), new Vector3(i.x1 - i.x0, Rise + 1f, i.z1 - i.z0), Surface(i.surface));
        }

        static readonly Vector2Int Slabs11 = C(9, 3);

        static void Lines(Cells paint)
        {
            const float y = PaintHeight;
            // the terminal's road: the stopping strip, three lanes' dashes, walks to the doors
            paint.Line(new Vector2(-87f, -44.3f), new Vector2(87f, -44.3f), 0.16f, y, White);
            for (float x = -86f; x < 84f; x += 8f) paint.Line(new Vector2(x, -39.2f), new Vector2(x + 3.4f, -39.2f), 0.14f, y, White);
            for (float x = -84f; x <= 84.1f; x += 12f)
                if (Mathf.Abs(Mathf.Abs(x) - 24f) > 3f) paint.Line(new Vector2(x, -49.8f), new Vector2(x, -44.6f), 0.12f, y, White);
            foreach (float x in new[] { -24f, 24f })
                for (float z = -49.6f; z < -37f; z += 1.2f) paint.Rect(White, y + 0.004f, x - 2f, x + 2f, z, z + 0.62f);
            foreach (float x in new[] { 66f, 38f, 14f, -12f, -40f, -68f })
            {
                Arrow(paint, new Vector2(x, -41.8f), Vector2.left);
            }
            // which way the aisles run
            foreach (float x in new[] { 26f, -10f })
            {
                Arrow(paint, new Vector2(x, -26f), Vector2.left);
                Arrow(paint, new Vector2(x, -7f), Vector2.right);
                Arrow(paint, new Vector2(x, 15f), Vector2.left);
                Arrow(paint, new Vector2(x, 26.4f), Vector2.right);
                Arrow(paint, new Vector2(x, 45.6f), Vector2.left);
            }
            foreach (float x in new[] { -50f, 50f }) Arrow(paint, new Vector2(x, -2f), x < 0f ? Vector2.down : Vector2.up);
            foreach (float x in new[] { -76f, 76f }) Arrow(paint, new Vector2(x, 9f), x < 0f ? Vector2.down : Vector2.up);
            // the gates' waiting lines and a hatched box under each arm
            foreach (var g in GateSpots)
            {
                var ahead = Quaternion.Euler(0f, g.yaw, 0f) * Vector3.forward;
                var side = Right(ahead);
                Vector2 F(float along, float across) => new(g.at.x + ahead.x * along + side.x * across, g.at.z + ahead.z * along + side.z * across);
                foreach (int s in new[] { -1, 1 }) paint.Line(F(s * 3.6f, -3f), F(s * 3.6f, 3f), 0.36f, y, White);
                for (float a = -2.6f; a < 2.7f; a += 1.3f) paint.Line(F(-1.6f, a - 0.5f), F(1.6f, a + 0.5f), 0.2f, y, Yellow);
            }
            // the bus's place and the way in
            foreach (float z in new[] { 18.4f, 22.3f }) paint.Line(new Vector2(58f, z), new Vector2(76f, z), 0.16f, y, Yellow);
            paint.Line(new Vector2(-79f, EntryZ - 5f), new Vector2(-79f, EntryZ + 5f), 0.36f, y, White);
            foreach (float z in new[] { 19f, 25f }) Arrow(paint, new Vector2(-74.5f, z), z < 22f ? Vector2.right : Vector2.left);
        }

        static void Tracks(Cells marks)
        {
            void Path(float width, float strength, params Vector2[] p) => Track(marks, width, strength, p);
            foreach (float wheel in new[] { -0.8f, 0.8f })
            {
                for (float x = -84f; x < 60f; x += 42f)
                {
                    Path(0.34f, 0.26f, new Vector2(x, -41.8f + wheel), new Vector2(x + 26f, -41.7f + wheel), new Vector2(x + 50f, -41.9f + wheel));
                    Path(0.3f, 0.3f, new Vector2(x + 5f, -46.9f + wheel), new Vector2(x + 14f, -47f + wheel), new Vector2(x + 24f, -43.5f + wheel), new Vector2(x + 36f, -41.5f + wheel));
                }
                foreach (int s in new[] { -1, 1 })
                {
                    // round the fenced part's corners, through its gates, about the big islands
                    Path(0.24f, 0.4f, new Vector2(s * (50f + wheel), -30f), new Vector2(s * (50f + wheel), 2f), new Vector2(s * (46f + wheel), 12f), new Vector2(s * 34f, 15f + wheel));
                    Path(0.24f, 0.42f, new Vector2(s * 54f, -16f + wheel), new Vector2(s * 44f, -16f + wheel), new Vector2(s * 36f, -14f + wheel), new Vector2(s * (24f + wheel), -7f), new Vector2(s * 8f, -7f + wheel));
                    Path(0.24f, 0.36f, new Vector2(s * (0.5f + wheel), -42f), new Vector2(wheel, -33f), new Vector2(s * 3f + wheel, -27f), new Vector2(s * 16f, -26f + wheel));
                    Path(0.24f, 0.4f, new Vector2(s * (76f + wheel), -30f), new Vector2(s * (76f + wheel), 4f), new Vector2(s * (72f + wheel), 18f), new Vector2(s * 54f, 27f + wheel), new Vector2(s * 40f, 27f + wheel));
                    Path(0.24f, 0.34f, new Vector2(s * 30f, 46f + wheel), new Vector2(s * 46f, 45.6f + wheel), new Vector2(s * (51f + wheel), 38f), new Vector2(s * (49f + wheel), 24f), new Vector2(s * (50f + wheel), 8f));
                }
            }
        }

        // ---------- the wall round the lot ----------

        static void Walls(Transform root, Transform solid)
        {
            var cells = new Cells();
            void Run(Vector2 a, Vector2 b) => ParkThings.Parapet(cells, solid, a, b, Render, Rail);
            const float x = 88.35f, z = 56.35f, c = Cut + 0.1f;
            foreach (int s in new[] { -1, 1 }) Run(new Vector2(s * x, z - c), new Vector2(s * (x - c), z));
            Run(new Vector2(-x + c, z), new Vector2(x - c, z));
            Run(new Vector2(x, Front + 0.3f), new Vector2(x, z - c));
            Run(new Vector2(-x, Front + 0.3f), new Vector2(-x, 17f));
            Run(new Vector2(-x, 27f), new Vector2(-x, z - c));
            Show(root, "Walls", Keep(cells.Loose("Walls"), Assets), true, ParkKit.Ground);
        }

        // ---------- the terminal ----------

        // the roof's underside over the kerb, the halls and the airside: z, height
        static readonly Vector2[] Roof = { new(-47.6f, 9.7f), new(-52f, 10f), new(-57f, 10.8f), new(-63f, 12.3f), new(-70f, 13.7f), new(-77f, 14.3f), new(-84f, 13.9f), new(-91f, 12.7f), new(-98f, 10.8f), new(-103f, 9.4f) };

        static float Under(float z)
        {
            for (int i = 0; i < Roof.Length - 1; i++)
                if (z <= Roof[i].x && z >= Roof[i + 1].x) return Mathf.Lerp(Roof[i].y, Roof[i + 1].y, (z - Roof[i].x) / (Roof[i + 1].x - Roof[i].x));
            return Roof[0].y;
        }

        static void Terminal(Transform root, Transform solid)
        {
            const float half = 88f, back = -99f;
            Vector2Int glass = CityFacades.GlassCell, frame = C(14, 1), timber = C(4, 1), slat = C(3, 1);
            var d = new CityHouseKit.Draft();
            // the front: three storeys of glass in 3 m bays behind a stone foot; the doors are glazed boxes that stand out of it
            d.On(0f, Front);
            d.Pane(-half, half, 0f, Under(Front), 0f, frame);
            float[] doors = { -60f, -36f, -12f, 12f, 36f, 60f };
            const int bays = 58;
            for (int i = 0; i < bays; i++)
            {
                float a = -87f + i * 3f, b = a + 3f, m = (a + b) * 0.5f;
                bool door = doors.Any(x => Mathf.Abs(m - x) < 3.1f);
                if (!door)
                {
                    d.Box(a, b, Rise, 0.62f, 0f, 0.22f, StonePale);
                    d.Pane(a + 0.09f, b - 0.09f, 0.66f, 3.35f, 0.06f, glass);
                }
                d.Pane(a + 0.09f, b - 0.09f, 3.95f, 6.85f, 0.06f, glass);
                d.Pane(a + 0.09f, b - 0.09f, 6.99f, 9.85f, 0.06f, glass);
                d.Box(a - 0.06f, a + 0.06f, 3.95f, 10.6f, 0f, 0.3f, RoofWhite, "bud");
            }
            d.Box(-half, half, 3.4f, 3.9f, 0f, 0.42f, RoofWhite);
            d.Box(-half, half, 3.32f, 3.4f, 0f, 0.46f, Rail, "b");
            d.Box(-half, half, 9.88f, 10.4f, 0f, 0.34f, RoofWhite);
            foreach (float x in doors)
            {
                d.Box(x - 3.3f, x + 3.3f, 3.05f, 3.6f, 0f, 0.95f, timber, "b");
                foreach (float s in new[] { -3.15f, 0f, 3.15f }) d.Box(x + s - 0.15f, x + s + 0.15f, Rise, 3.05f, 0f, 0.85f, timber, "bu");
                foreach (float s in new[] { -1.575f, 1.575f })
                {
                    d.Pane(x + s - 1.42f, x + s - 0.03f, 0.22f, 2.98f, 0.62f, glass);
                    d.Pane(x + s + 0.03f, x + s + 1.42f, 0.22f, 2.98f, 0.62f, glass);
                    d.Box(x + s - 1.42f, x + s + 1.42f, Rise, 0.22f, 0f, 0.68f, Rail, "bd");
                }
            }
            // the ends and the airside
            foreach (int s in new[] { -1, 1 })
            {
                d.On(s * 90f, half);
                // on the wall x runs along z, backwards at the left end
                float X(float z) => s > 0 ? -z : z;
                for (int k = 0; k < 7; k++)
                {
                    float z0 = Front - k * 6f, z1 = z0 - 6f, a = Mathf.Min(X(z0), X(z1)), b = Mathf.Max(X(z0), X(z1));
                    float ha = Under(s > 0 ? z0 : z1), hb = Under(s > 0 ? z1 : z0);
                    d.Face(frame, new Vector3(a, 0f, 0f), new Vector3(b, 0f, 0f), new Vector3(b, hb, 0f), new Vector3(a, ha, 0f));
                    d.Box(a, b, 0f, 0.62f, 0f, 0.2f, StonePale);
                    foreach (var (y0, y1) in new[] { (0.7f, 3.35f), (3.95f, 6.85f), (6.99f, 9.4f) })
                        foreach (float o in new[] { 0f, 3f }) d.Pane(a + o + 0.09f, a + o + 2.91f, y0, y1, 0.06f, glass);
                    d.Box(a, b, 3.4f, 3.9f, 0f, 0.3f, RoofWhite);
                    d.Box(a - 0.1f, a + 0.1f, 0.62f, Mathf.Min(ha, 10.6f), 0f, 0.26f, RoofWhite, "bud");
                }
            }
            d.On(180f, -back);
            d.Pane(-half, half, 0f, Under(back), 0f, frame);
            for (int i = 0; i < 44; i++)
                foreach (var (y0, y1) in new[] { (4.2f, 6.9f), (7.05f, 9.8f) }) d.Pane(-87.5f + i * 4f, -87.5f + i * 4f + 3f, y0, y1, 0.06f, glass);

            // the roof: one long wave in white standing-seam metal, timber slats beneath where people walk
            d.Free();
            const float over = 90.4f, thick = 0.62f;
            for (int i = 0; i < Roof.Length - 1; i++)
            {
                Vector2 p = Roof[i], q = Roof[i + 1];
                Vector3 V(float x, Vector2 w, float up) => new(x, w.y + up, w.x);
                for (int k = 0; k < 30; k++)
                {
                    float a = -over + k * over * 2f / 30f, b = a + over * 2f / 30f;
                    // roof lights in every fifth panel over the halls
                    bool light = k % 5 == 2 && (i == 3 || i == 4);
                    d.Face(light ? RoofShade : k % 2 == 0 ? RoofWhite : C(4, 11), V(a, p, thick), V(b, p, thick), V(b, q, thick), V(a, q, thick));
                    Vector3 up = Vector3.up * 0.16f;
                    d.Face(RoofShade, V(a - 0.06f, p, thick) + up, V(a + 0.06f, p, thick) + up, V(a + 0.06f, q, thick) + up, V(a - 0.06f, q, thick) + up);
                    d.Face(RoofShade, V(a - 0.06f, q, thick), V(a - 0.06f, p, thick), V(a - 0.06f, p, thick) + up, V(a - 0.06f, q, thick) + up);
                    d.Face(RoofShade, V(a + 0.06f, p, thick), V(a + 0.06f, q, thick), V(a + 0.06f, q, thick) + up, V(a + 0.06f, p, thick) + up);
                }
                d.Face(i < 2 ? slat : RoofWhite, V(-over, q, 0f), V(over, q, 0f), V(over, p, 0f), V(-over, p, 0f));
                d.Face(RoofWhite, V(-over, q, 0f), V(-over, p, 0f), V(-over, p, thick), V(-over, q, thick));
                d.Face(RoofWhite, V(over, p, 0f), V(over, q, 0f), V(over, q, thick), V(over, p, thick));
            }
            // its front edge, a hand deeper than the sheet, and the slats' shadow gaps
            d.Box(-over, over, Roof[0].y - 0.12f, Roof[0].y + 0.86f, Roof[0].x, Roof[0].x + 0.3f, RoofWhite, "");
            d.Box(-over, over, Roof[0].y - 0.13f, Roof[0].y + 0.02f, Roof[0].x + 0.3f, Roof[0].x + 0.34f, C(1, 13), "b");
            for (int k = 0; k <= 88; k++)
            {
                float x = -88f + k * 2f;
                foreach (int i in new[] { 0, 1 })
                {
                    Vector2 p = Roof[i], q = Roof[i + 1];
                    d.Face(timber, new Vector3(x - 0.16f, q.y - 0.08f, q.x), new Vector3(x + 0.16f, q.y - 0.08f, q.x), new Vector3(x + 0.16f, p.y - 0.08f, p.x), new Vector3(x - 0.16f, p.y - 0.08f, p.x));
                }
            }
            var whole = d.Loose("Terminal");
            var split = CityFacades.Split(whole, "Terminal");
            UnityEngine.Object.DestroyImmediate(whole);
            Show(root, "Terminal", Keep(split, Assets), true, ParkKit.Ground, Windows);
            Solid(solid, "Terminal", new Vector3(0f, 5f, -74.5f), new Vector3(178f, 10f, 35f), Surface("Stone"));

            var s1 = new Shape();
            Color32 snow = new(240, 240, 234, 255), sign = new(16, 64, 92, 255), way = new(250, 196, 30, 255), ink = new(26, 28, 32, 255);
            // columns that branch under the roof, where the old map's stand
            for (int k = -6; k < 6; k++)
            {
                float x = 6f + k * 12f;
                if (Mathf.Abs(x) > 67f) continue;
                Column(s1, x, snow);
                Solid(solid, "Column", new Vector3(x, 4.3f, -52.6f), new Vector3(0.6f, 8.4f, 0.6f), Surface("Concrete"));
            }
            foreach (float x in new[] { -78f, 78f }) Column(s1, x, snow);
            for (int k = 0; k < 15; k++) s1.Box(new Vector3(-84f + k * 12f, Under(-51.4f) - 0.16f, -51.4f), new Vector3(1.5f, 0.09f, 0.5f), Warm, null, 0.4f, 1.6f);
            Kerbside3D(s1, solid);
            Show(root, "Terminal front", Keep(s1.Loose("TerminalFront"), Assets), true, CoatBaker.Coat(true));
        }

        static void Column(Shape s, float x, Color32 colour)
        {
            var foot = new Vector3(x, Rise, -52.6f);
            s.Box(foot + Vector3.up * 0.24f, new Vector3(0.62f, 0.48f, 0.62f), Grey, null, 0.15f, 0f, 0.1f);
            s.Bar(foot + Vector3.up * 0.4f, foot + Vector3.up * 5.4f, 0.27f, 0.21f, colour, 12, 0.45f);
            foreach (float a in new[] { -2.6f, 2.6f })
            foreach (float z in new[] { -49f, -56.2f })
                s.Bar(foot + Vector3.up * 5.3f, new Vector3(x + a, Under(z) + 0.05f, z), 0.17f, 0.11f, colour, 8, 0.45f);
        }

        // bollards, benches with planting, trolleys, low lamps: what the walk has, at the old map's places
        static void Kerbside3D(Shape s, Transform solid)
        {
            var metal = Surface("Metal");
            for (int k = -14; k <= 14; k++)
            {
                float x = k * 6f;
                if (Mathf.Abs(Mathf.Abs(x) - 24f) < 0.1f) continue;
                s.Bar(new Vector3(x, Rise, -51.05f), new Vector3(x, Rise + 0.85f, -51.05f), 0.13f, 0.13f, Steel, 10, 0.5f);
                s.Bar(new Vector3(x, Rise + 0.66f, -51.05f), new Vector3(x, Rise + 0.76f, -51.05f), 0.136f, 0.136f, Cream, 10, 0.5f);
                Solid(solid, "Bollard", new Vector3(x, 0.56f, -51.05f), new Vector3(0.22f, 0.85f, 0.22f), metal);
            }
            for (int k = 0; k < 6; k++)
            {
                float x = 62.5f - k * 24f;
                s.Box(new Vector3(x, 0.42f, -55.4f), new Vector3(1.4f, 0.56f, 1f), Pale, null, 0.2f);
                Solid(solid, "Planter", new Vector3(x, 0.42f, -55.4f), new Vector3(1.4f, 0.56f, 1f), Surface("Stone"));
                // a rank of trolleys pushed into each other beside it
                for (int i = 0; i < 6; i++)
                {
                    float at = x + 3f + i * 0.42f;
                    s.Box(new Vector3(at, 0.42f, -55.7f), new Vector3(0.5f, 0.06f, 0.62f), Pale, null, 0.5f);
                    s.Box(new Vector3(at + 0.28f, 0.78f, -55.7f), new Vector3(0.05f, 0.76f, 0.6f), Pale, Quaternion.Euler(0f, 0f, -8f), 0.5f);
                    s.Box(new Vector3(at + 0.36f, 1.16f, -55.7f), new Vector3(0.09f, 0.08f, 0.66f), i % 2 == 0 ? Teal : Red, null, 0.5f);
                    foreach (float z in new[] { -55.95f, -55.45f }) s.Box(new Vector3(at, 0.25f, z), new Vector3(0.4f, 0.22f, 0.06f), Coal);
                }
            }
            foreach (float x in new[] { 11f, 33f, 55f, 77f })
                foreach (int side in new[] { -1, 1 })
                {
                    var foot = new Vector3(side * x, Rise, -51.7f);
                    s.Box(foot + Vector3.up * 0.15f, new Vector3(0.4f, 0.3f, 0.4f), Grey);
                    s.Bar(foot, foot + Vector3.up * 4.9f, 0.11f, 0.08f, Steel, 8);
                    s.Box(foot + new Vector3(0f, 4.95f, 0.5f), new Vector3(0.3f, 0.13f, 1.3f), Steel);
                    s.Box(foot + new Vector3(0f, 4.87f, 0.6f), new Vector3(0.22f, 0.05f, 1f), Warm, null, 0.3f, 1.6f);
                    Solid(solid, "Kerb lamp", foot + Vector3.up * 2.5f, new Vector3(0.24f, 5f, 0.24f), metal);
                }
        }

        // ---------- the fenced part and its gates ----------

        // the gate's middle and the way out of the fence there
        static readonly (string name, Vector3 at, float yaw, Vector3 arm, float armYaw, float offset)[] GateSpots =
        {
            ("N", new(0f, 0f, FenceN), 180f, new(3.45f, 1.02f, -35.46f), 90f, 0f), ("S", new(0f, 0f, FenceS), 0f, new(3.45f, 1.02f, 3.46f), 90f, 0f),
            ("E", new(-FenceX, 0f, -16f), 270f, new(-43.46f, 1.02f, -12.55f), 0f, 0.5f), ("W", new(FenceX, 0f, -16f), 90f, new(43.46f, 1.02f, -12.55f), 0f, 0.5f),
        };

        static ParkAirportRig.Gate[] Gates(Transform root, Transform solid)
        {
            Shape s = new();
            var cells = new Cells();
            var metal = Surface("Metal");
            // the fence: a low white wall with two broad rails
            void Fence(Vector2 a, Vector2 b)
            {
                var d = (b - a).normalized;
                var turn = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
                float length = Vector2.Distance(a, b);
                Vector3 On(float along, float y) => new(a.x + d.x * along, y, a.y + d.y * along);
                cells.Box(On(length * 0.5f, 0.2f), new Vector3(0.32f, 0.4f, length), Render, turn);
                cells.Box(On(length * 0.5f, 0.43f), new Vector3(0.38f, 0.08f, length + 0.04f), Kerb, turn, true);
                int n = Mathf.Max(1, Mathf.RoundToInt(length / 2.6f));
                for (int i = 0; i <= n; i++) cells.Box(On(length * i / n, 0.84f), new Vector3(0.12f, 0.8f, 0.12f), Rail, turn);
                foreach (float y in new[] { 0.72f, 1.14f }) cells.Box(On(length * 0.5f, y), new Vector3(0.08f, 0.16f, length), Rail, turn, true);
                Solid(solid, "Fence", On(length * 0.5f, 0.7f), new Vector3(0.34f, 1.4f, length), metal, turn);
            }
            foreach (int k in new[] { -1, 1 })
            {
                foreach (float z in new[] { FenceN, FenceS }) Fence(new Vector2(k * 3.72f, z), new Vector2(k * 44.1f, z));
                Fence(new Vector2(k * FenceX, FenceN + 0.18f), new Vector2(k * FenceX, -19.72f));
                Fence(new Vector2(k * FenceX, -12.28f), new Vector2(k * FenceX, FenceS - 0.18f));
            }
            Show(root, "Fence", Keep(cells.Loose("Fence"), Assets), true, ParkKit.Ground);

            Color32 blue = new(22, 78, 132, 255), white = new(238, 238, 232, 255);
            var coat = CoatBaker.Coat(true);
            var arm = Keep(Boom(6.6f).Loose("Boom"), Assets);
            var gates = new List<ParkAirportRig.Gate>();
            foreach (var g in GateSpots)
            {
                var turn = Quaternion.Euler(0f, g.yaw, 0f);
                Vector3 At(float x, float y, float z) => g.at + turn * new Vector3(x, y, z);
                // a portal: two box posts, a deep beam with the lot's name to those who come
                foreach (int k in new[] { -1, 1 })
                {
                    s.Box(At(k * 3.45f, 0.4f, 0f), new Vector3(0.58f, 0.8f, 0.58f), Amber, turn, 0.4f);
                    s.Box(At(k * 3.45f, 2.6f, 0f), new Vector3(0.44f, 4.6f, 0.44f), white, turn, 0.4f);
                    Solid(solid, "Gate post", At(k * 3.45f, 2.5f, 0f), new Vector3(0.5f, 5f, 0.5f), metal, turn);
                    // the machine that gives the ticket, on its own little island
                    var foot = At(k * 3.45f, 0f, k * 1.6f);
                    s.Box(foot + Vector3.up * 0.07f, new Vector3(0.84f, 0.14f, 0.84f), Grey, turn);
                    s.Box(foot + Vector3.up * 0.74f, new Vector3(0.42f, 1.2f, 0.42f), Teal, turn, 0.45f);
                    s.Box(foot + turn * new Vector3(0f, 1.06f, 0f), new Vector3(0.32f, 0.3f, 0.46f), Coal, turn, 0.7f);
                    s.Box(foot + turn * new Vector3(0f, 1.06f, 0f), new Vector3(0.22f, 0.14f, 0.48f), Green, turn, 0.5f, 1.6f);
                    Solid(solid, "Ticket machine", foot + Vector3.up * 0.66f, new Vector3(0.5f, 1.32f, 0.5f), metal, turn);
                }
                s.Box(At(0f, 4.72f, 0f), new Vector3(7.9f, 1.25f, 0.5f), blue, turn, 0.45f);
                s.Box(At(0f, 5.42f, 0f), new Vector3(8.3f, 0.16f, 0.9f), white, turn, 0.45f);
                s.Box(new Vector3(g.arm.x, 0.6f, g.arm.z) + (g.armYaw == 0f ? new Vector3(0f, 0f, 0.35f) : new Vector3(0.35f, 0f, 0f)), new Vector3(0.44f, 1.2f, 0.44f), Amber, turn, 0.4f);

                // red and green in the beam, both ways; the rig shows one or the other
                Renderer Light(string name, Color32 colour, Symbol symbol)
                {
                    var l = new Shape();
                    foreach (int k in new[] { -1, 1 })
                    {
                        var right = turn * new Vector3(-k, 0f, 0f);
                        l.Box(At(0f, 4.72f, k * 0.262f), new Vector3(5.6f, 0.98f, 0.04f), Coal, turn);
                        // a red cross or a green arrow down onto the lane, three abreast
                        foreach (float x in new[] { -1.7f, 0f, 1.7f }) Sign(symbol, At(0f, 4.72f, k * 0.295f) + right * x, -right, Vector3.down, 0.74f, f => l.Face(colour, 0.4f, 3.2f, f));
                    }
                    return Show(root, name, Keep(l.Loose(name.Replace(" ", "")), Assets), false, coat).GetComponent<Renderer>();
                }
                var boom = Show(root, "Boom " + g.name, arm, true, coat).transform;
                boom.SetLocalPositionAndRotation(g.arm, Quaternion.Euler(0f, g.armYaw, 0f));
                var block = Solid(solid, "Gate block " + g.name, g.at + Vector3.up * 1.5f, new Vector3(6.4f, 3f, 0.4f), null, turn);
                block.AddComponent<CameraPassThrough>();
                gates.Add(new ParkAirportRig.Gate
                {
                    boom = boom, armAlong = boom.rotation * Vector3.back, block = block.GetComponent<BoxCollider>(), stop = Light("Gate stop " + g.name, Red, Symbol.Cross), go = Light("Gate go " + g.name, new Color32(60, 230, 110, 255), Symbol.Arrow),
                    offset = g.offset * ParkAirportRig.Period,
                });
            }
            foreach (var g in gates) g.stop.enabled = false; // the rig shows one or the other; the editor the open one
            Show(root, "Gates", Keep(s.Loose("Gates"), Assets), true, coat);
            return gates.ToArray();
        }

        // ---------- the way in, shut for the game ----------

        static void Entry(Transform root, Transform solid)
        {
            var s = new Shape();
            var metal = Surface("Metal");
            Color32 blue = new(22, 78, 132, 255), white = new(238, 238, 232, 255);
            void Put(string name, Vector3 middle, Vector3 size, bool draw, Color32 colour)
            {
                if (draw) s.Box(middle, size, colour, null, 0.35f);
                Solid(solid, name, middle, size, metal);
            }
            Put("Booth island", new Vector3(-83.3f, 0.08f, EntryZ), new Vector3(5.4f, 0.16f, 1.4f), true, Grey);
            Solid(solid, "Booth", new Vector3(-83.7f, 1.33f, EntryZ), new Vector3(3f, 2.34f, 1.2f), metal);
            s.Box(new Vector3(-83.7f, 0.7f, EntryZ), new Vector3(3f, 1.08f, 1.2f), blue, null, 0.4f);
            s.Box(new Vector3(-83.7f, 1.8f, EntryZ), new Vector3(2.86f, 1.1f, 1.06f), Glass, null, 0.85f);
            foreach (float x in new[] { -1.45f, 0f, 1.45f }) foreach (float z in new[] { -0.55f, 0.55f }) s.Box(new Vector3(-83.7f + x, 1.8f, EntryZ + z), new Vector3(0.1f, 1.14f, 0.1f), white, null, 0.4f);
            s.Box(new Vector3(-83.7f, 2.42f, EntryZ), new Vector3(3.3f, 0.16f, 1.5f), white, null, 0.4f);
            foreach (float z in new[] { 21.55f, 22.45f }) Put("Ticket machine", new Vector3(-81.25f, 0.68f, z), new Vector3(0.5f, 1.04f, 0.44f), true, Teal);
            foreach (float z in new[] { 27.25f, 16.75f }) Put("Gate pier", new Vector3(-88.35f, 1.65f, z), new Vector3(1f, 3.3f, 0.6f), true, white);
            foreach (float z in new[] { 27.9f, 16.1f }) Put("Canopy post", new Vector3(-84f, 2.3f, z), new Vector3(0.36f, 4.6f, 0.36f), true, white);
            for (int i = 0; i < 8; i++) Put("Bollard", new Vector3(-88.3f, 0.48f, 17.91f + i * 1.17f), new Vector3(0.28f, 0.95f, 0.28f), true, i % 2 == 0 ? Red : white);
            // the roof over both lanes
            s.Box(new Vector3(-84f, 4.95f, EntryZ), new Vector3(8.4f, 0.8f, 14.6f), blue, null, 0.45f);
            s.Box(new Vector3(-84f, 5.4f, EntryZ), new Vector3(8.8f, 0.14f, 15f), white, null, 0.45f);
            foreach (float z in new[] { -3.6f, 3.6f }) foreach (float x in new[] { -2f, 2f }) s.Box(new Vector3(-84f + x, 4.53f, EntryZ + z), new Vector3(1.1f, 0.06f, 1.1f), Warm, null, 0.4f, 2.2f);
            Show(root, "Way in", Keep(s.Loose("WayIn"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- the shuttle's stop ----------

        static void BusStop(Transform root, Transform solid)
        {
            var s = new Shape();
            var metal = Surface("Metal");
            Color32 white = new(238, 238, 232, 255), sea = new(18, 132, 150, 255), sun = new(244, 150, 34, 255);
            var bus = ParkThings.Bus(root, Assets, "ShuttleBus", 12.2f, white, sea);
            bus.transform.SetLocalPositionAndRotation(new Vector3(67f, 0f, 20.3f), Quaternion.Euler(0f, 90f, 0f));
            Solid(solid, "Shuttle bus", new Vector3(67f, 1.6f, 20.3f), new Vector3(12.2f, 3f, 2.6f), metal);

            // the shelter: a thin folded roof on three posts, a glass back
            foreach (float x in new[] { 62f, 68f, 74f })
            {
                s.Box(new Vector3(x, 1.4f, 26.5f), new Vector3(0.2f, 2.6f, 0.2f), white, null, 0.4f);
                Solid(solid, "Shelter post", new Vector3(x, 1.3f, 26.5f), new Vector3(0.2f, 2.5f, 0.2f), metal);
            }
            s.Box(new Vector3(68f, 2.78f, 25.7f), new Vector3(14f, 0.2f, 2.9f), sea, Quaternion.Euler(-5f, 0f, 0f), 0.5f);
            s.Box(new Vector3(68f, 2.63f, 25.5f), new Vector3(12.6f, 0.05f, 0.24f), Warm, Quaternion.Euler(-5f, 0f, 0f), 0.4f, 1.8f);
            s.Box(new Vector3(68f, 1.45f, 26.52f), new Vector3(11.8f, 1.7f, 0.05f), new Color32(96, 134, 148, 255), null, 0.9f);
            foreach (float x in new[] { 65f, 71f }) s.Box(new Vector3(x, 0.62f, 26.1f), new Vector3(3.4f, 0.1f, 0.46f), new Color32(150, 98, 54, 255), null, 0.3f);
            foreach (float x in new[] { 63.6f, 66.4f, 69.6f, 72.4f }) s.Box(new Vector3(x, 0.36f, 26.1f), new Vector3(0.12f, 0.46f, 0.4f), Steel);
            s.Box(new Vector3(58f, 1.6f, 25.4f), new Vector3(0.14f, 3f, 0.14f), Steel);
            s.Box(new Vector3(58f, 2.75f, 25.4f), new Vector3(0.9f, 1.1f, 0.1f), sun, null, 0.4f, 0.4f);
            foreach (int k in new[] { -1, 1 }) Sign(Symbol.Bus, new Vector3(58f, 2.75f, 25.4f + k * 0.065f), new Vector3(-k, 0f, 0f), Vector3.up, 0.8f, f => s.Face(white, 0.4f, 0f, f));
            Solid(solid, "Stop sign", new Vector3(58f, 1.6f, 25.4f), new Vector3(0.14f, 3f, 0.14f), metal);

            // trolley pens at the south row
            foreach (float x in new[] { 38.4f, 0f, -38.4f })
            {
                foreach (float o in new[] { -1.15f, 1.15f })
                {
                    foreach (float z in new[] { 50f, 52.5f, 55f }) s.Box(new Vector3(x + o, 0.52f, z), new Vector3(0.12f, 1.04f, 0.12f), Steel);
                    foreach (float y in new[] { 0.55f, 1.02f }) s.Box(new Vector3(x + o, y, 52.5f), new Vector3(0.09f, 0.12f, 5.1f), Amber, null, 0.4f);
                    Solid(solid, "Trolley pen", new Vector3(x + o, 0.54f, 52.5f), new Vector3(0.12f, 1.08f, 5.1f), metal);
                }
                s.Box(new Vector3(x, 0.8f, 55.29f), new Vector3(2.4f, 0.5f, 0.08f), sea, null, 0.4f);
                Solid(solid, "Trolley pen", new Vector3(x, 0.54f, 55.29f), new Vector3(2.4f, 1.08f, 0.1f), metal);
                for (int i = 0; i < 5; i++)
                {
                    float z = 54.4f - i * 0.46f;
                    s.Box(new Vector3(x, 0.42f, z), new Vector3(0.62f, 0.06f, 0.5f), Pale, null, 0.5f);
                    s.Box(new Vector3(x, 0.78f, z - 0.28f), new Vector3(0.6f, 0.76f, 0.05f), Pale, Quaternion.Euler(-8f, 0f, 0f), 0.5f);
                    s.Box(new Vector3(x, 1.16f, z - 0.36f), new Vector3(0.66f, 0.08f, 0.09f), Red, null, 0.5f);
                }
            }
            Show(root, "Shuttle stop", Keep(s.Loose("ShuttleStop"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- lamps and planting ----------

        static readonly Vector2[] MastSpots =
        {
            new(31.4f, -16.5f), new(-31.4f, -16.5f), new(44.2f, 36f), new(-44.2f, 36f), new(33f, 21.5f), new(11f, 21.5f), new(-11f, 21.5f), new(-33f, 21.5f), new(62f, -18f), new(-62f, -18f), new(70f, 38f), new(-70f, 38f), new(74f, 25.4f),
        };

        static void Masts(Transform root, Transform solid)
        {
            var s = new Shape();
            foreach (var p in MastSpots)
            {
                bool kerbed = Islands.Any(i => p.x > i.x0 && p.x < i.x1 && p.y > i.z0 && p.y < i.z1);
                Mast(s, new Vector3(p.x, kerbed ? Rise : 0f, p.y), 11f, 90f, -90f);
                Solid(solid, "Mast", new Vector3(p.x, 5.5f, p.y), new Vector3(0.52f, 11f, 0.6f), Surface("Metal"));
            }
            Show(root, "Masts", Keep(s.Loose("Masts"), Assets), true, CoatBaker.Coat(true));
        }

        static void Gardens(Transform root, Transform solid)
        {
            var plants = new List<(string, Vector3, float, float)>();
            var random = new System.Random(5);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            string Palm(int i) => Flora + "Plants/ShorePalm" + new[] { "", "Tall", "Short" }[i % 3] + ".prefab";
            string Bush(int i) => Flora + new[] { "Bush_Flowering", "Bush_Wide", "Bush_Round" }[i % 3] + ".prefab";

            // palms where the old map's trees stand
            int n = 0;
            foreach (var (x, z) in new[] { (31.4f, -13.2f), (31.4f, -19.8f), (-31.4f, -13.2f), (-31.4f, -19.8f), (44.2f, 39.3f), (44.2f, 32.7f), (-44.2f, 39.3f), (-44.2f, 32.7f),
                         (-58f, -10f), (-65.5f, -15f), (-59f, -25.5f), (-66.2f, -26.4f), (66f, -10f), (58.5f, -15f), (65f, -25.5f), (57.8f, -26.4f) })
            {
                bool big = Mathf.Abs(x) > 50f;
                plants.Add((Palm(big ? n + 1 : n % 2 * 2), new Vector3(x, Rise - 0.05f, z), Next(0f, 360f), big ? Next(0.95f, 1.12f) : Next(0.82f, 0.95f)));
                Solid(solid, "Trunk", new Vector3(x, big ? 1.4f : 1.2f, z), Vector3.one * (big ? 0.36f : 0.3f) + Vector3.up * 2f, Surface("Wood"));
                n++;
            }
            Merged(root, "Palms", Assets, true, plants);

            // the long beds: low white troughs full of oleander, a gap where the lamps stand; the big islands' borders the same
            plants.Clear();
            var troughs = new Cells();
            void Trough(float x0, float x1, float z, float wide)
            {
                float m = (x0 + x1) * 0.5f, length = x1 - x0;
                troughs.Box(new Vector3(m, Rise + 0.2f, z), new Vector3(length, 0.4f, wide), Render);
                troughs.Box(new Vector3(m, Rise + 0.42f, z), new Vector3(length + 0.08f, 0.07f, wide + 0.08f), Kerb, null, true);
                troughs.Box(new Vector3(m, Rise + 0.44f, z), new Vector3(length - 0.16f, 0.06f, wide - 0.16f), Bed);
                int count = Mathf.RoundToInt(length / 1.05f);
                for (int i = 0; i < count; i++) plants.Add((Bush(n), new Vector3(x0 + (i + 0.5f) * length / count, Rise + 0.3f, z + Next(-0.05f, 0.05f)), Next(0f, 360f), Next(0.5f, 0.62f))); 
                n++;
                Solid(solid, "Planting", new Vector3(m, 0.6f, z), new Vector3(length, 0.92f, wide), Surface("Stone"));
            }
            foreach (int side in new[] { -1, 1 })
                foreach (float x in new[] { 7.5f, 14.7f, 18.3f, 21.9f, 25.5f, 29.1f, 36.3f, 39.9f, 43.5f })
                    Trough(side * x - 1.6f, side * x + 1.6f, 21.5f, 0.9f);
            foreach (int side in new[] { -1, 1 })
                foreach (float z in new[] { -7.1f, -28.9f }) Trough(side * 62f - 6f, side * 62f + 6f, z, 0.8f);
            // looser ones on the lawns between the palms, a plant in each bench by the doors
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 12; i++, n++) plants.Add((Bush(n), new Vector3(side * 62f + Next(-5.4f, 5.4f), Rise - 0.03f, Next(-26.5f, -9.5f)), Next(0f, 360f), Next(0.55f, 0.9f)));
            for (int k = 0; k < 6; k++) plants.Add((Flora + "Bush_Round.prefab", new Vector3(62.5f - k * 24f, 0.62f, -55.4f), k * 70f, 0.6f));
            foreach (var i in Islands.Take(4))
                for (float z = i.z0 + 1.2f; z < i.z1 - 0.6f; z += 1.9f, n++)
                    if (Mathf.Abs(z - (i.z0 + i.z1) * 0.5f) > 1f) plants.Add((Bush(n), new Vector3((i.x0 + i.x1) * 0.5f + Next(-0.3f, 0.3f), Rise - 0.03f, z), Next(0f, 360f), Next(0.5f, 0.7f)));
            Show(root, "Troughs", Keep(troughs.Loose("Troughs"), Assets), true, ParkKit.Ground);
            Merged(root, "Shrubs", Assets, true, plants, 1);
        }

        // ---------- outside ----------

        static void Boulevard(Transform root, TrackBuildResult road)
        {
            var samples = road.samples;
            Cells strips = new(), lines = new();
            // a planted middle and kerbed walks either side
            ParkRoad.Extrude(strips, samples, new[] { (-1.6f, 0f), (-1.6f, 0.17f), (-1.26f, 0.19f), (1.26f, 0.19f), (1.6f, 0.17f), (1.6f, 0f) }, new[] { Kerb, Kerb, Turf, Kerb, Kerb });
            foreach (int s in new[] { -1, 1 })
            {
                // the walk by the lot opens where the way in leaves the road
                int from = s > 0 ? samples.ToList().FindIndex(p => p.position.x > -146f) : 0;
                float a = RoadHalf - 0.1f, b = a + 0.34f, c = a + 3.2f;
                var profile = s > 0 ? new[] { (a, 0f), (a, 0.16f), (b, 0.18f), (c, 0.18f), (c, -0.2f) } : new[] { (-c, -0.2f), (-c, 0.18f), (-b, 0.18f), (-a, 0.16f), (-a, 0f) };
                ParkRoad.Extrude(strips, samples, profile, s > 0 ? new[] { Kerb, Kerb, Paving, Kerb } : new[] { Kerb, Paving, Kerb, Kerb }, from);
                ParkRoad.Line(lines, samples, s * 2.1f, 0.16f, Yellow);
                ParkRoad.Line(lines, samples, s * 9.8f, 0.16f, White);
                ParkRoad.Line(lines, samples, s * 5.95f, 0.16f, White, new Vector2(4f, 10f));
            }
            Show(root, "Boulevard strips", Keep(strips.Loose("BoulevardStrips"), Assets), false, ParkKit.Ground);
            Show(root, "Boulevard lines", Keep(lines.Loose("BoulevardLines"), Assets), false, Paint);
            ParkRoad.Gantry(root, samples, 62f, 14.6f, Assets, "BoulevardSign");
            ParkRoad.Traffic(root, samples, ParkTrucks.Build(), new ParkTraffic.Lane { offset = 7.9f, speed = 13f, cars = 5, trucks = 1 }, new ParkTraffic.Lane { offset = 4f, speed = 18f, cars = 5 },
                new ParkTraffic.Lane { offset = -7.9f, speed = -13f, cars = 5, trucks = 1 }, new ParkTraffic.Lane { offset = -4f, speed = -18f, cars = 5 });

            var random = new System.Random(8);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            List<(string, Vector3, float, float)> palms = new(), lamps = new(), shrubs = new();
            string Palm(int i) => Flora + "Plants/ShorePalm" + new[] { "Tall", "", "Tall", "Short" }[i % 4] + ".prefab";
            float next = 6f;
            int n = 0;
            foreach (var p in samples)
            {
                if (p.distance < next || Mathf.Abs(p.position.x) > 330f) continue;
                next = p.distance + 12f;
                float yaw = Quaternion.LookRotation(p.right).eulerAngles.y;
                if (n % 3 == 0) lamps.Add((Street + "CityLampDouble.prefab", p.position + p.up * 0.18f, yaw, 1.15f));
                else palms.Add((Palm(n), p.position + p.up * 0.14f, Next(0f, 360f), Next(0.9f, 1.15f)));
                n++;
            }
            // a row behind the lot's wall and in the corners by the terminal
            for (float x = -66f; x <= 66.1f; x += 13.2f, n++) palms.Add((Palm(n), new Vector3(x + Next(-1f, 1f), -0.1f, 63.5f + Next(-1f, 1f)), Next(0f, 360f), Next(0.95f, 1.2f)));
            foreach (int s in new[] { -1, 1 })
            {
                for (float z = -44f; z <= 40f; z += 14f, n++)
                    if (s > 0 || Mathf.Abs(z - EntryZ) > 10f) palms.Add((Palm(n), new Vector3(s * (94.5f + Next(-0.6f, 0.6f)), -0.1f, z), Next(0f, 360f), Next(0.9f, 1.1f)));
                for (int i = 0; i < 30; i++) shrubs.Add((Flora + (i % 3 == 0 ? "Bush_Wide" : "Bush_Flowering") + ".prefab", new Vector3(s * (91.4f + Next(-0.4f, 0.5f)), -0.1f, -52f + i * 3.1f), Next(0f, 360f), Next(0.9f, 1.3f)));
            }
            shrubs.RemoveAll(b => b.Item2.x < 0f && Mathf.Abs(b.Item2.z - EntryZ) < 8f);
            for (int i = 0; i < 44; i++) shrubs.Add((Flora + (i % 3 == 0 ? "Bush_Round" : "Bush_Flowering") + ".prefab", new Vector3(-70f + i * 3.25f, -0.1f, 59.6f + Next(-0.4f, 0.6f)), Next(0f, 360f), Next(0.9f, 1.35f)));
            Merged(root, "Avenue palms", Assets, true, palms);
            Merged(root, "Avenue lamps", Assets, false, lamps);
            Merged(root, "Hedges", Assets, false, shrubs, 1);
            foreach (var h in Houses) Prop(root, Homes + h.model + ".prefab", new Vector3(h.x, -0.05f, h.z), 0f);
        }

        static void Cage(Transform root, Transform solid)
        {
            const float T = 2f, H = 40f, y = H * 0.5f - 1f;
            foreach (int s in new[] { -1, 1 })
            {
                Unseen(solid, "Shell X", new Vector3(s * 89.7f, y, 0.1f), new Vector3(T, H, 117.2f));
                Unseen(solid, "Shell Z", new Vector3(0f, y, 0.1f + s * 57.6f), new Vector3(177.4f, H, T));
                Unseen(solid, "Shell corner", new Vector3(s * 81.202f, y, 49.202f), new Vector3(19.536f, H, 19.536f), Quaternion.Euler(0f, 45f, 0f));
            }
            Unseen(solid, "Entry barrier", new Vector3(-88.35f, 6f, EntryZ), new Vector3(0.7f, 12f, 10.6f));
            Lid(root, -90.7f, 90.7f, -58.5f, 58.7f);
        }

        // ---------- the airfield's own and what the game needs ----------

        static void Rig(Transform root, ParkingHallView hall, ParkAirportRig.Gate[] gates)
        {
            var kept = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            GameObject Put(string model, string name, Vector3 at, float yaw, bool shadow = true)
            {
                if (!kept.TryGetValue(model, out var look)) kept[model] = look = Coated(Planes3D + model + ".fbx", Assets, model == "GV_HangarShut" ? "GV_TeamNavy" : null);
                var go = Show(root, name, look.mesh, shadow, look.materials);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                return go;
            }
            foreach (var (x, z, yaw, plane) in Planes) Put(plane, "Airliner", new Vector3(x, 0f, z), yaw);
            foreach (var (model, x, z, yaw) in new[]
            {
                ("GV_JetBridge", -42f, -99f, 180f), ("GV_JetBridge", 10f, -99f, 180f), ("GV_AirStairs", 118.5f, -53f, 250f), ("GV_AirStairs", -118.5f, -53f, 110f), ("GV_BagTrain", 108f, -44f, 30f), ("GV_BagTrain", -108f, -42f, -24f),
                ("GV_FuelTruck", 146f, -58f, 170f), ("GV_PushTug", -148f, -46f, 194f), ("GV_FuelTruck", -150f, -72f, 12f), ("GV_ApronBus", 104f, -82f, 5f), ("GV_ApronBus", -106f, -88f, 172f), ("GV_ControlTower", 56f, -132f, 180f),
                ("GV_HangarShut", 262f, -96f, -90f), ("GV_HangarShut", -262f, -96f, 90f), ("GV_HangarShut", 262f, -48f, -90f),
            })
                Put(model, model.Substring(3), new Vector3(x, 0f, z), yaw);

            // the radar on the tower, the lamp above it, the windsock by the runway end of the lot
            var coat = CoatBaker.Coat(true);
            var dish = new Shape();
            dish.Box(new Vector3(0f, 0f, 0f), new Vector3(0.4f, 0.8f, 0.4f), Steel);
            dish.Box(new Vector3(0f, 0.9f, 0f), new Vector3(5.4f, 1.3f, 0.3f), Cream, Quaternion.Euler(-10f, 0f, 0f), 0.4f);
            dish.Box(new Vector3(0f, 0.7f, 0.8f), new Vector3(0.5f, 0.3f, 1.4f), Red);
            var radar = Show(root, "Radar", Keep(dish.Loose("Radar"), Assets), false, coat).transform;
            radar.localPosition = new Vector3(63f, 13.2f, -124f);
            var lamp = new Shape();
            lamp.Box(Vector3.zero, new Vector3(0.7f, 0.7f, 0.7f), new Color32(255, 60, 40, 255), null, 0.4f, 4f);
            var beacon = Show(root, "Beacon", Keep(lamp.Loose("Beacon"), Assets), false, coat);
            beacon.transform.localPosition = new Vector3(56f, 49.6f, -132f);

            var pole = new Shape();
            pole.Bar(new Vector3(-104f, 0f, -16f), new Vector3(-104f, 8.2f, -16f), 0.16f, 0.1f, Cream, 8);
            Show(root, "Windsock pole", Keep(pole.Loose("SockPole"), Assets), false, CoatBaker.Coat());
            var cloth = new Shape();
            for (int i = 0; i < 5; i++) cloth.Bar(new Vector3(-0.9f * i, -0.05f * i * i, 0f), new Vector3(-0.9f * (i + 1), -0.05f * (i + 1) * (i + 1), 0f), 0.62f - i * 0.07f, 0.55f - i * 0.07f, i % 2 == 0 ? new Color32(250, 120, 30, 255) : Cream, 10, 0.2f);
            var sock = Show(root, "Windsock", Keep(cloth.Loose("Windsock"), Assets), false, CoatBaker.Coat()).transform;
            sock.localPosition = new Vector3(-104f, 8f, -16f);

            var jet = Put("GV_AirlinerA", "Departing jet", new Vector3(-540f, 0f, RunwayZ), 90f);
            jet.isStatic = false;
            var rig = new GameObject("ParkAirportRig").AddComponent<ParkAirportRig>();
            rig.transform.SetParent(root, false);
            rig.Configure(hall, gates, radar, sock, beacon.GetComponent<Renderer>(), jet.transform, root.TransformPoint(new Vector3(-540f, 0f, RunwayZ)), root.TransformPoint(new Vector3(700f, 0f, RunwayZ)), Vector3.right);
            Links(hall);
        }

        static Vector2Int C(int x, int y) => new(x, y);
    }
}
