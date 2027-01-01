using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cameras;
using CarParty.Modes;
using CarParty.TrackGen;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.ParkGen.EditorTools
{
    // the quay: metres from the hall's middle, its surface at 0, the ferry's deck at 1.8
    public static partial class ParkCanakkale
    {
        const float East = 80f, West = -80f, SeaZ = -24f, Wall = 48f, Deck = 1.8f, DeckHalf = 17f, Stern = -40f, Hold = -106f, Lane = 4.5f, SternBays = 7.5f;
        static string Assets => Folder + "/Canakkale_Meshes.asset";
        static readonly Vector2Int Concrete = C(11, 4), Rail = C(13, 4), Render = C(14, 3), Blue = C(1, 7);
        static readonly Color32 Snow = new(240, 239, 232, 255), Navy = new(24, 58, 104, 255), Sea = new(24, 128, 146, 255), Oxide = new(122, 62, 52, 255);

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Ferry");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);

            BayLamps(hall, Layout(hall), Assets);
            Ground(hall, solid);
            Edges(root.transform, solid);
            Booths(root.transform, solid);
            Things(root.transform, solid);
            var radar = Ship(root.transform, solid);
            PierHouse(root.transform, solid);
            Town(root.transform, road);
            Strait(root.transform, road.terrain);
            ParkThings.Sea(root.transform, Assets, Water(), SeaLevel, Rect.MinMaxRect(-1500f, -1300f, 1500f, 700f));
            Cage(root.transform, solid);
            Rig(root.transform, hall, radar);
            Links(hall);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Park_Ferry ----------

        static Vector3[] Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            var lamps = new List<Vector3>();
            void Row(int count, Vector3 from, Vector3 step, Vector3 into)
            {
                for (int i = 0; i < count; i++)
                {
                    var at = from + step * i;
                    bays.Add(new ParkingHallView.Bay { position = at, into = into, indicators = Array.Empty<Renderer>() });
                    lamps.Add(at + into * 2.85f + Right(into) * 1.35f);
                }
            }
            Vector3 x = Vector3.right * BayWidth, z = Vector3.back * BayWidth, slant = new(0.5f, 0f, -0.8660254f), l = Vector3.left * 3.695f;
            Row(12, new(8.6f, 0f, 31.4f), x, Vector3.back);
            Row(12, new(8.6f, 0f, 25.4f), x, Vector3.forward);
            Row(12, new(8.6f, 0f, 5.4f), x, Vector3.back);
            Row(12, new(8.6f, 0f, -0.6f), x, Vector3.forward);
            Row(13, new(-13f, 0f, 30.998f), l, slant);
            Row(13, new(-10f, 0f, 25.802f), l, -slant);
            Row(13, new(-13f, 0f, 4.998f), l, slant);
            Row(13, new(-10f, 0f, -0.198f), l, -slant);
            Row(14, new(-75.4f, 0f, 40f), z, Vector3.left);
            Row(12, new(12f, 0f, -17.6f), x, Vector3.back);
            foreach (int s in new[] { -1, 1 })
                foreach (float from in new[] { -47.6f, -75.6f }) Row(8, new(s * 13.4f, Deck, from), z, Vector3.right * s);
            hall.Bays = bays.ToArray();
            hall.Starts = new[] { (46f, 18.5f), (-16f, 18.5f), (36f, 18.5f), (-26f, 18.5f), (26f, 18.5f), (-36f, 18.5f), (16f, 18.5f), (-46f, 18.5f), (41f, 12f), (-21f, 12f), (31f, 12f), (-31f, 12f), (21f, 12f), (-41f, 12f), (11f, 12f), (-51f, 12f) }
                .Select(p => new ParkingHallView.StartPose { position = new Vector3(p.Item1, 0.6f, p.Item2), forward = p.Item1 > 0f == p.Item2 > 15f ? Vector3.left : Vector3.right }).ToArray();
            return lamps.ToArray();
        }

        // ---------- ground ----------

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), paint = new(), marks = new(), aboard = new();
            // asphalt in the middle, a band of cast slabs along the water and the wall
            floor.Rect(Asphalt, 0f, -72.4f, 74f, -13.6f, 42f);
            void Slabs(float x0, float x1, float z0, float z1, float side)
            {
                int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / side)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / side));
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                        floor.Rect((i * 7 + k * 3) % 5 == 0 ? C(9, 3) : Concrete, 0f, Mathf.Lerp(x0, x1, i / (float)nx) + 0.025f, Mathf.Lerp(x0, x1, (i + 1f) / nx) - 0.025f, Mathf.Lerp(z0, z1, k / (float)nz) + 0.025f, Mathf.Lerp(z0, z1, (k + 1f) / nz) - 0.025f);
            }
            floor.Rect(StoneDark, -0.012f, West, East, SeaZ, Wall);
            Slabs(West, East, SeaZ, -13.6f, 5.2f);
            Slabs(West, -72.4f, -13.6f, Wall, 7.6f);
            Slabs(74f, East, -13.6f, Wall, 6f);
            Slabs(-72.4f, 74f, 42f, Wall, 6f);
            // the quay's wall down into the water, courses of cut stone
            for (int i = 0; i < 4; i++)
            {
                float y1 = 0.02f - i * 1.15f, y0 = y1 - 1.13f, o = i % 2 * 0.05f;
                floor.Box(new Vector3(0f, (y0 + y1) * 0.5f, SeaZ - 0.12f + o), new Vector3(160.4f, y1 - y0, 0.5f), i % 2 == 0 ? StonePale : StoneGrey);
                floor.Box(new Vector3(West - 0.12f + o, (y0 + y1) * 0.5f, 12f), new Vector3(0.5f, y1 - y0, 72.4f), i % 2 == 0 ? StonePale : StoneGrey);
            }
            foreach (float z in new[] { 28.4f, 2.4f }) floor.Island(Round(-63.6f, -61.4f, z - 2.2f, z + 2.2f, 0.9f), 0.16f, Paving);
            foreach (float x in BoothX) floor.Island(Round(x - 1f, x + 1f, -15.5f, -10.5f, 0.9f), 0.15f, Paving);

            Bays(hall.Bays, paint, floor, marks, i => Mathf.Abs(hall.Bays[i].into.x) > 0.9f || hall.Bays[i].position.z < -10f);
            ParkKit.Wear(hall, Assets);
            Lines(paint);
            Tracks(marks, aboard);
            Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));

            Show(hall.transform, "Tyre marks aboard", Keep(aboard.Loose("TyreMarksAboard"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat")).transform.localPosition = Vector3.up * (Deck + 0.004f);

            // the surface changes where it is seen to
            void Floor(float x0, float x1, float z0, float z1, string surface) =>
                Solid(solid, "Floor " + surface, new Vector3((x0 + x1) * 0.5f, -2f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 4f, z1 - z0), Surface(surface));
            Floor(-72.4f, 74f, -13.6f, 42f, "Asphalt");
            Floor(West - 1f, East + 1f, SeaZ, -13.6f, "Concrete");
            Floor(West - 1f, -72.4f, -13.6f, Wall + 1f, "Concrete");
            Floor(74f, East + 1f, -13.6f, Wall + 1f, "Concrete");
            Floor(-72.4f, 74f, 42f, Wall + 1f, "Concrete");
            foreach (float z in new[] { 28.4f, 2.4f }) Solid(solid, "Island", new Vector3(-62.5f, -0.42f, z), new Vector3(2.2f, 1.16f, 4.4f), Surface("Stone"));
            foreach (float x in BoothX) Solid(solid, "Booth island", new Vector3(x, -0.425f, -13f), new Vector3(2f, 1.15f, 5f), Surface("Stone"));
        }

        static readonly float[] BoothX = { -18f, -30f, -42f };

        static void Lines(Cells paint)
        {
            const float y = PaintHeight;
            // the tractors' lane, from the pier house to the ramp: kept clear, hatched
            foreach (int s in new[] { -1, 1 }) paint.Line(new Vector2(s * 2.3f, 47f), new Vector2(s * 2.3f, SeaZ), 0.2f, y, Yellow);
            for (float z = 45f; z > SeaZ + 1f; z -= 3.2f) paint.Line(new Vector2(-2f, z - 1.1f), new Vector2(2f, z + 1.1f), 0.16f, y, Yellow);
            foreach (float z in new[] { 21f, 9f, -5f }) { Arrow(paint, new Vector2(4.4f, z), Vector2.down); Arrow(paint, new Vector2(-4.4f, z), Vector2.up); }
            // aisles
            foreach (float x in new[] { 26f, -30f, 50f, -55f })
            {
                Arrow(paint, new Vector2(x, 19.6f), Vector2.left);
                Arrow(paint, new Vector2(x, 11f), Vector2.right);
                Arrow(paint, new Vector2(x, 39f), Vector2.right);
            }
            for (float x = 9f; x < 70f; x += 6f) paint.Line(new Vector2(x, 15.4f), new Vector2(x + 2.6f, 15.4f), 0.13f, y, White);
            for (float x = -66f; x < -8f; x += 6f) paint.Line(new Vector2(x, 15.4f), new Vector2(x + 2.6f, 15.4f), 0.13f, y, White);
            foreach (float z in new[] { -6f, 22f }) { Arrow(paint, new Vector2(-67.6f, z), Vector2.up); Arrow(paint, new Vector2(54f, z), Vector2.down); }
            // the booths' lanes
            foreach (float x in new[] { -12f, -24f, -36f, -48f })
            {
                paint.Line(new Vector2(x - 4f, -8.6f), new Vector2(x + 4f, -8.6f), 0.36f, y, White);
                Arrow(paint, new Vector2(x, -5.4f), Vector2.down);
            }
            // the edge of the sea
            paint.Line(new Vector2(West + 1.4f, SeaZ + 3.2f), new Vector2(-5.4f, SeaZ + 3.2f), 0.2f, y, Yellow);
            paint.Line(new Vector2(5.4f, SeaZ + 3.2f), new Vector2(8f, SeaZ + 3.2f), 0.2f, y, Yellow);
            paint.Line(new Vector2(50f, SeaZ + 3.2f), new Vector2(East - 1f, SeaZ + 3.2f), 0.2f, y, Yellow);
            // the deck's lane and its hatches by the two houses
            foreach (int s in new[] { -1, 1 })
            {
                paint.Line(new Vector2(s * 3.1f, Stern), new Vector2(s * 3.1f, Hold), 0.18f, Deck + y, Yellow);
                for (float z = -44f; z > -100f; z -= 9f) paint.Line(new Vector2(s * 8.6f, z), new Vector2(s * 8.6f, z - 3.6f), 0.13f, Deck + y, White);
            }
            for (float z = -42f; z > Hold; z -= 6.4f) paint.Line(new Vector2(-2.8f, z - 1.2f), new Vector2(2.8f, z + 1.2f), 0.16f, Deck + y, Yellow);
        }

        static void Tracks(Cells marks, Cells aboard)
        {
            void Path(float width, float strength, params Vector2[] p) => Track(marks, width, strength, p);
            foreach (float w in new[] { -0.9f, 0.9f })
            {
                Path(0.42f, 0.42f, new Vector2(w, 47f), new Vector2(w * 1.02f, 25f), new Vector2(w, 2f), new Vector2(w, -23.6f));
                Path(0.34f, 0.24f, new Vector2(w * 1.2f, 47f), new Vector2(w * 1.25f, 20f), new Vector2(w * 1.16f, -23.6f));
                foreach (int s in new[] { -1, 1 })
                {
                    Path(0.24f, 0.4f, new Vector2(s * 5.6f + w, -22f), new Vector2(s * 6f + w, -8f), new Vector2(s * 9f, 11.5f + w), new Vector2(s * 26f, 12f + w), new Vector2(s * 48f, 12f + w));
                    Path(0.24f, 0.34f, new Vector2(s * 50f, 18.6f + w), new Vector2(s * 28f, 18.8f + w), new Vector2(s * 9f, 18f + w), new Vector2(w * 0.8f, 6f), new Vector2(w * 0.9f, -10f));
                    Path(0.24f, 0.36f, new Vector2(s * 54f + w, 0f), new Vector2(s * 54f + w, 24f), new Vector2(s * 50f, 37.5f + w), new Vector2(s * 30f, 38.6f + w), new Vector2(s * 8f, 38f + w));
                }
                // on the deck: in by the lane, out to either side
                foreach (int s in new[] { -1, 1 })
                {
                    Track(aboard, 0.24f, 0.4f, new Vector2(w * 0.95f, Stern - 0.4f), new Vector2(s * 2.4f + w, -52f), new Vector2(s * 6f + w, -64f), new Vector2(s * 6.4f + w, -84f), new Vector2(s * 5.8f + w, -103f));
                    Track(aboard, 0.24f, 0.34f, new Vector2(s * 6.6f + w, -98f), new Vector2(s * 6.8f + w, -72f), new Vector2(s * 5.6f + w, -56f), new Vector2(s * 2f + w, -46f), new Vector2(w * 1.1f, Stern - 0.4f));
                }
                Track(aboard, 0.42f, 0.42f, new Vector2(w, Stern - 0.4f), new Vector2(w * 1.03f, -70f), new Vector2(w, Hold + 0.2f));
                Path(0.24f, 0.38f, new Vector2(-24f + w, -2f), new Vector2(-24f + w, -12f), new Vector2(-20f, -19f + w), new Vector2(-8f, -19.4f + w), new Vector2(-1f + w, -23f));
            }
        }

        // ---------- the water's edge ----------

        static readonly Vector2[] MastSpots = { new(16.6f, 28.4f), new(35.8f, 28.4f), new(16.6f, 2.4f), new(35.8f, 2.4f), new(-62.5f, 28.4f), new(-62.5f, 2.4f) };

        static void Edges(Transform root, Transform solid)
        {
            Cells cells = new();
            Shape s = new();
            Surfaces.DriveSurface stone = Surface("Stone"), metal = Surface("Metal");
            void Coping(float x0, float x1, float z0, float z1)
            {
                bool along = x1 - x0 > z1 - z0;
                float length = along ? x1 - x0 : z1 - z0;
                int n = Mathf.RoundToInt(length / 2.6f);
                for (int i = 0; i < n; i++)
                {
                    float a = i * length / n + 0.02f, b = (i + 1) * length / n - 0.02f;
                    var middle = along ? new Vector3(x0 + (a + b) * 0.5f, 0.2f, (z0 + z1) * 0.5f) : new Vector3((x0 + x1) * 0.5f, 0.2f, z0 + (a + b) * 0.5f);
                    cells.Box(middle, along ? new Vector3(b - a, 0.5f, z1 - z0 + 0.1f) : new Vector3(x1 - x0 + 0.1f, 0.5f, b - a), i % 5 == 0 ? Yellow : Kerb);
                }
                Solid(solid, "Sea kerb", new Vector3((x0 + x1) * 0.5f, 0.225f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.45f, z1 - z0), stone);
            }
            Coping(4.95f, East, SeaZ, -23.4f);
            Coping(West, -4.95f, SeaZ, -23.4f);
            Coping(West, -79.4f, -23.4f, Wall);

            foreach (var p in MastSpots)
            {
                Mast(s, new Vector3(p.x, p.x < 0f ? 0.16f : 0f, p.y), 9f, 90f, -90f);
                Solid(solid, "Mast", new Vector3(p.x, 4.5f, p.y), new Vector3(0.52f, 9f, 0.6f), metal);
            }
            // old iron lanterns by the water
            void Lantern(Vector3 foot, Vector3 toward)
            {
                Color32 iron = new(26, 62, 58, 255);
                s.Turned(foot, Quaternion.identity, 8, 0.35f, (0.2f, 0f, iron), (0.2f, 0.16f, iron), (0.13f, 0.5f, iron), (0.1f, 0.8f, iron), (0.07f, 3.9f, iron), (0.12f, 4f, iron), (0f, 4.02f, iron));
                var head = foot + Vector3.up * 4.05f + toward * 0.7f;
                s.Bar(foot + Vector3.up * 3.7f, head + Vector3.up * 0.5f, 0.05f, 0.05f, iron, 6);
                s.Bar(head + Vector3.up * 0.02f, head + Vector3.up * 0.42f, 0.1f, 0.2f, Warm, 6, 0.4f, 2.4f);
                s.Bar(head + Vector3.up * 0.42f, head + Vector3.up * 0.66f, 0.27f, 0.04f, iron, 6);
                Solid(solid, "Lantern", foot + Vector3.up * 2.4f, new Vector3(0.28f, 4.8f, 0.28f), metal);
            }
            foreach (float x in new[] { 70f, 54f, 38f, 22f, 8f }) foreach (int k in new[] { -1, 1 }) Lantern(new Vector3(k * x, 0f, -22.6f), Vector3.forward);
            foreach (float z in new[] { 44.8f, 28.8f, 12.8f, -6.4f }) Lantern(new Vector3(-78.9f, 0f, z), Vector3.right);
            // bollards with the ferry's and the boats' ropes, tyres hung over the wall
            void Bollard(Vector3 at)
            {
                s.Turned(at, Quaternion.identity, 10, 0.35f, (0.39f, 0f, Coal), (0.39f, 0.1f, Coal), (0.24f, 0.14f, Coal), (0.2f, 0.5f, Coal), (0.33f, 0.62f, Coal), (0.31f, 0.76f, Coal), (0f, 0.78f, Coal));
                Solid(solid, "Bollard", at + Vector3.up * 0.39f, new Vector3(0.7f, 0.78f, 0.7f), metal);
            }
            foreach (float x in new[] { 60f, 44f, 28f, 12f }) foreach (int k in new[] { -1, 1 }) Bollard(new Vector3(k * x, 0f, -22.9f));
            foreach (float z in new[] { 36.8f, 20.8f, -14f }) Bollard(new Vector3(-78.9f, 0f, z));
            Color32 rope = new(206, 184, 138, 255);
            foreach (int k in new[] { -1, 1 })
                foreach (var (x, ship) in new[] { (12f, 15.6f), (28f, 17.2f) })
                {
                    Vector3 a = new(k * x, 0.45f, -22.9f), b = new(k * ship, 2.2f, Stern + 0.3f);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 On(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.9f);
                        s.Bar(On(i / 6f), On((i + 1) / 6f), 0.07f, 0.07f, rope, 5, 0.1f);
                    }
                    s.Turned(a + Vector3.down * 0.18f, Quaternion.identity, 10, 0.1f, (0.24f, 0f, rope), (0.34f, 0.1f, rope), (0.24f, 0.22f, rope));
                }
            for (float x = -76f; x < 78f; x += 8f)
                if (Mathf.Abs(x) > 6f) s.Bar(new Vector3(x, -0.9f, SeaZ - 0.36f), new Vector3(x, -0.9f, SeaZ - 0.7f), 0.55f, 0.55f, Coal, 12, 0.15f);
            for (float z = -18f; z < 48f; z += 8f) s.Bar(new Vector3(West - 0.36f, -0.9f, z), new Vector3(West - 0.7f, -0.9f, z), 0.55f, 0.55f, Coal, 12, 0.15f);

            // the walled sides
            ParkThings.Parapet(cells, solid, new Vector2(22.4f, Wall + 0.35f), new Vector2(East + 0.35f, Wall + 0.35f), Render, Rail);
            ParkThings.Parapet(cells, solid, new Vector2(West, Wall + 0.35f), new Vector2(-22.4f, Wall + 0.35f), Render, Rail);
            ParkThings.Parapet(cells, solid, new Vector2(East + 0.35f, SeaZ + 0.3f), new Vector2(East + 0.35f, Wall), Render, Rail);
            Show(root, "Edges", Keep(cells.Loose("Edges"), Assets), true, ParkKit.Ground);
            Show(root, "Quay things", Keep(s.Loose("QuayThings"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- the booths ----------

        static void Booths(Transform root, Transform solid)
        {
            var s = new Shape();
            var metal = Surface("Metal");
            foreach (float x in BoothX)
            {
                s.Box(new Vector3(x, 0.72f, -13f), new Vector3(1.4f, 1.14f, 2.8f), Navy, null, 0.4f);
                s.Box(new Vector3(x, 1.7f, -13f), new Vector3(1.32f, 0.84f, 2.7f), Glass, null, 0.88f);
                foreach (float a in new[] { -0.65f, 0.65f }) foreach (float z in new[] { -1.35f, 0f, 1.35f }) s.Box(new Vector3(x + a, 1.7f, -13f + z), new Vector3(0.1f, 0.86f, 0.1f), Snow, null, 0.4f);
                s.Box(new Vector3(x, 2.25f, -13f), new Vector3(1.64f, 0.3f, 3.04f), Snow, null, 0.4f);
                Solid(solid, "Booth", new Vector3(x, 1.275f, -13f), new Vector3(1.64f, 2.25f, 3.04f), metal);
                foreach (float z in new[] { -10.9f, -15.1f })
                {
                    s.Box(new Vector3(x, 2.3f, z), new Vector3(0.24f, 4.3f, 0.28f), Snow, null, 0.4f);
                    s.Box(new Vector3(x, 0.52f, z), new Vector3(0.34f, 0.75f, 0.4f), Amber, null, 0.3f);
                    Solid(solid, "Canopy post", new Vector3(x, 2.27f, z), new Vector3(0.34f, 4.25f, 0.4f), metal);
                }
            }
            s.Box(new Vector3(-30f, 4.86f, -13f), new Vector3(34f, 0.8f, 6f), Navy, null, 0.4f);
            s.Box(new Vector3(-30f, 5.32f, -13f), new Vector3(34.5f, 0.14f, 6.5f), Snow, null, 0.4f);
            foreach (int k in new[] { -1, 1 })
            {
                float z = -13f + k * 3.02f;
                // an arrow down to each lane between the booths
                foreach (float x in new[] { -36f, -24f })
                {
                    s.Box(new Vector3(x, 4.86f, z), new Vector3(1.5f, 0.74f, 0.05f), Coal);
                    Sign(Symbol.Arrow, new Vector3(x, 4.86f, z + k * 0.035f), Vector3.right * k, Vector3.down, 0.6f, f => s.Face(new Color32(70, 230, 120, 255), 0.4f, 2.6f, f));
                }
            }
            foreach (float x in new[] { -24f, -36f, -44.5f, -15.5f }) s.Box(new Vector3(x, 4.44f, -13f), new Vector3(1.6f, 0.05f, 0.6f), Warm, null, 0.4f, 2f);
            Show(root, "Booths", Keep(s.Loose("Booths"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- stalls, coaches, a fisherman's corner ----------

        static void Things(Transform root, Transform solid)
        {
            var s = new Shape();
            Color32 blue = new(28, 88, 150, 255), red = new(190, 48, 40, 255), green = new(40, 118, 78, 255), sun = new(226, 142, 34, 255);
            // where the old map has containers along its walls
            ParkThings.Stalls(s, solid, new Vector3(78f, 0f, 38f), -90f, 12.2f, red, 3);
            ParkThings.Stalls(s, solid, new Vector3(78f, 0f, 24f), -90f, 12.2f, blue, 3);
            ParkThings.Stalls(s, solid, new Vector3(78f, 0f, 8f), -90f, 12.2f, green, 3);
            ParkThings.Stalls(s, solid, new Vector3(78f, 0f, -8f), -90f, 6.06f, sun, 2);
            ParkThings.Stalls(s, solid, new Vector3(66f, 0f, 45.6f), 180f, 12.2f, sun, 3);
            ParkThings.Stalls(s, solid, new Vector3(50f, 0f, 45.6f), 180f, 6.06f, green, 2);
            ParkThings.Stalls(s, solid, new Vector3(30f, 0f, 45.6f), 180f, 12.2f, blue, 3);
            ParkThings.Stalls(s, solid, new Vector3(-28f, 0f, 45.6f), 180f, 12.2f, red, 3);
            ParkThings.Stalls(s, solid, new Vector3(-46f, 0f, 45.6f), 180f, 6.06f, blue, 2);
            ParkThings.Stalls(s, solid, new Vector3(-64f, 0f, 45.6f), 180f, 12.2f, green, 3);

            void Coach(string name, float x, float z, float length, Color32 body, Color32 band)
            {
                ParkThings.Bus(root, Assets, name, length, body, band).transform.SetLocalPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, 180f, 0f));
                Solid(solid, "Coach", new Vector3(x, 1.6f, z), new Vector3(2.44f, 3.2f, length), Surface("Metal"));
            }
            Coach("CoachRed", 62f, 31f, 12.2f, Snow, red);
            Coach("CoachBlue", 59.2f, 31f, 12.2f, blue, Snow);
            Coach("CoachGreen", 62f, 6f, 12.2f, Snow, green);
            Coach("Minibus", 59.2f, 3f, 6.1f, new Color32(236, 190, 60, 255), Snow);

            // nets, crates and barrels where the old map has its cable reels
            Color32 net = new(40, 122, 118, 255), wood = new(150, 98, 54, 255);
            foreach (var (x, z, kind) in new[] { (-66f, -14.5f, 0), (-68.6f, -15.6f, 1), (-66.4f, -17.2f, 2) })
            {
                if (kind == 0)
                    for (int i = 0; i < 7; i++) s.Turned(new Vector3(x + Mathf.Sin(i * 2.4f) * 0.22f, i * 0.155f, z + Mathf.Cos(i * 2.4f) * 0.2f), Quaternion.identity, 9, 0.05f, (0.66f - i * 0.05f, 0f, net), (0.74f - i * 0.06f, 0.1f, i % 3 == 1 ? sun : net), (0.5f - i * 0.05f, 0.2f, net));
                else if (kind == 1)
                    for (int i = 0; i < 6; i++) s.Box(new Vector3(x + (i % 2 - 0.5f) * 0.84f, 0.2f + i / 2 * 0.39f, z), new Vector3(0.78f, 0.36f, 1.2f), i % 3 == 0 ? blue : i % 3 == 1 ? Snow : wood, Quaternion.Euler(0f, i * 3f - 6f, 0f), 0.3f);
                else
                    foreach (var (a, b) in new[] { (-0.42f, -0.4f), (0.44f, -0.3f), (0f, 0.46f) })
                        s.Turned(new Vector3(x + a, 0f, z + b), Quaternion.identity, 12, 0.35f, (0.37f, 0f, blue), (0.4f, 0.03f, blue), (0.38f, 0.38f, blue), (0.4f, 0.42f, blue), (0.38f, 0.76f, blue), (0.4f, 0.8f, blue), (0.38f, 1.14f, blue), (0f, 1.15f, Pale));
                Solid(solid, "Harbour things", new Vector3(x, 0.6f, z), new Vector3(1.8f, 1.2f, 1.9f), Surface("Wood"));
            }
            Show(root, "Market", Keep(s.Loose("Market"), Assets), true, CoatBaker.Coat(true));
        }

        // ---------- what keeps everyone in, as in Map_Park_Ferry ----------

        static void Cage(Transform root, Transform solid)
        {
            const float T = 2f, Low = -1f, High = 39f, R = Lane, seaX = -79.4f, seaZ = -23.4f;
            void Box(string name, float x0, float x1, float z0, float z1) =>
                Unseen(solid, name, new Vector3((x0 + x1) * 0.5f, (Low + High) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, High - Low, z1 - z0));
            Box("Shell west", East, East + T, SeaZ - T, Wall + T);
            Box("Shell south", West - T, East + T, Wall, Wall + T);
            Box("Shell east", seaX - T, seaX, SeaZ - T, Wall + T);
            Box("Shell north A", R, East + T, seaZ - T, seaZ);
            Box("Shell north B", West - T, -R, seaZ - T, seaZ);
            foreach (int s in new[] { -1, 1 })
            {
                void Side(string name, float a, float b, float z0, float z1) => Box(name, Mathf.Min(s * a, s * b), Mathf.Max(s * a, s * b), z0, z1);
                Side("Shell ramp", R, R + T, Stern, seaZ);
                Side("Shell stern", R, DeckHalf + T, Stern, Stern + T);
                Side("Shell deck", DeckHalf, DeckHalf + T, Hold - T, Stern);
            }
            Box("Shell hold", -DeckHalf - T, DeckHalf + T, Hold - T, Hold);
            Lid(root, West - T, East + T, Hold - T, Wall + T);
        }

        static Vector2Int C(int x, int y) => new(x, y);
    }
}
