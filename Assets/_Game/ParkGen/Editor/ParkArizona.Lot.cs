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
    // the fan: four rows of bays round the screen, each a step higher, in metres from ParkingMode's middle. The screen stands at the middle and looks along +Z.
    public static partial class ParkArizona
    {
        // rows as in ArtSource/Maps/_build/ParkCinema.py: half a row's depth, its aisle, the ramp up to the next and how high that is
        const float Band = 3.4f, Aisle = 8.6f, Ramp = 4.5f, Rise = 0.6f, First = 31f, Back = 104f, BackTurn = 40f, Lean = 20f;
        static readonly Vector2 Front = new(32f, -1f);
        static string Assets => Folder + "/Arizona_Meshes.asset";
        static Vector2Int C(int x, int y) => new(x, y);
        static readonly Vector2Int Worn = C(5, 11), Adobe = C(11, 3), Clay = C(13, 3), ClayDark = C(6, 3), Turquoise = C(10, 12), Sand = C(3, 1);

        static float Row(int k) => First + k * (Band * 2f + Aisle + Ramp);

        static float Floor(float r)
        {
            float h = 0f;
            for (int k = 1; k < 4; k++) h += Rise * Mathf.Clamp01((r - (Row(k) - Band - Ramp)) / Ramp);
            return h;
        }

        // degrees from +Z toward +X
        static Vector2 On(float turn, float r) => new(Mathf.Sin(turn * Mathf.Deg2Rad) * r, Mathf.Cos(turn * Mathf.Deg2Rad) * r);
        static Vector3 Up(Vector2 p, float above = 0f) => new(p.x, Floor(p.magnitude) + above, p.y);

        // how far out the lot goes that way: the back wall's arc, then the straight side walls
        static float Reach(float turn)
        {
            turn = Mathf.Abs(turn);
            if (turn <= BackTurn) return Back;
            Vector2 d = On(turn, 1f), e = On(BackTurn, Back) - Front;
            return (Front.x * e.y - Front.y * e.x) / (d.x * e.y - d.y * e.x);
        }

        static float FrontTurn => 90f + Mathf.Atan2(-Front.y, Front.x) * Mathf.Rad2Deg;

        static Vector2[] Outline()
        {
            var ring = new List<Vector2> { new(-Front.x, -7f), new(Front.x, -7f), Front };
            for (int i = 0; i <= 8; i++) ring.Add(On(Mathf.Lerp(BackTurn, -BackTurn, i / 8f), Back * 1.004f));
            ring.Add(new Vector2(-Front.x, Front.y));
            return ring.ToArray();
        }

        static List<string> Lot(TrackBuildResult road)
        {
            var root = new GameObject("Drive-in");
            root.transform.position = Origin;
            var hall = root.AddComponent<ParkingHallView>();
            var solid = new GameObject("Solid").transform;
            solid.SetParent(root.transform, false);
            var land = road.terrain;
            float High(float x, float z) => land.SampleHeight(root.transform.TransformPoint(new Vector3(x, 0f, z))) + land.transform.position.y - root.transform.position.y;

            Layout(hall);
            Ground(hall, solid);
            var posts = Posts(hall);
            Walls(root.transform, solid);
            Masts(root.transform, solid);
            var rig = root.AddComponent<ParkCinemaRig>();
            Stage(root.transform, solid, hall, rig, posts);
            Roadside(root.transform, road, High);
            Cage(root.transform, solid);
            Links(hall);
            return Check(hall);
        }

        // ---------- bays and starts, as in Map_Park_Cinema ----------

        // which places of each row have a bay (every 3.42 m round it); the gaps are the lanes up and the lamps
        static readonly float[][] Places =
        {
            new[] { 0.75f, 5.75f, 6.75f }, new[] { 0.75f, 1.75f, 2.75f, 7.75f, 9.75f, 10.75f, 11.75f, 12.75f }, new[] { 0.75f, 1.75f, 2.75f, 3.75f, 4.75f, 9.75f, 10.75f, 11.75f, 12.75f, 13.75f },
            new[] { 0.75f, 1.75f, 2.75f, 3.75f, 4.75f, 5.75f, 6.75f, 11.75f, 12.75f, 13.75f, 14.75f, 17.75f },
        };

        static void Layout(ParkingHallView hall)
        {
            var bays = new List<ParkingHallView.Bay>();
            for (int k = 0; k < 4; k++)
            {
                float each = 3.42f / (Row(k) - Band) * Mathf.Rad2Deg;
                foreach (float n in Places[k].Reverse().Concat(Places[k].Select(n => -n)))
                {
                    var at = On(n * each, Row(k));
                    Vector2 to = -at.normalized;
                    float a = (k % 2 == 0 ? Lean : -Lean) * -Mathf.Sign(n) * Mathf.Deg2Rad;
                    bays.Add(new ParkingHallView.Bay
                    {
                        position = new Vector3(at.x, Rise * k, at.y), into = new Vector3(to.x * Mathf.Cos(a) - to.y * Mathf.Sin(a), 0f, to.x * Mathf.Sin(a) + to.y * Mathf.Cos(a)), indicators = Array.Empty<Renderer>(),
                    });
                }
            }
            hall.Bays = bays.ToArray();
            hall.Starts = new Vector2[] { new(9, 6), new(-9, 6), new(3, 13), new(-3, 13), new(15, 13), new(-15, 13), new(21, 6), new(-21, 6), new(3, 6), new(-3, 6), new(9, 13), new(-9, 13), new(15, 6), new(-15, 6), new(21, 13), new(-21, 13) }
                .Select(p => new ParkingHallView.StartPose { position = new Vector3(p.x, 0.65f, p.y), forward = Vector3.forward }).ToArray();
        }

        // ---------- ground ----------

        static IEnumerable<float> Turns(float step)
        {
            for (float t = -FrontTurn; t < -BackTurn; t += step) yield return t;
            for (float t = -BackTurn; t < BackTurn + 0.01f; t += 2.5f) yield return t;
            for (float t = BackTurn + step; t < FrontTurn; t += step) yield return t;
            yield return FrontTurn;
        }

        static void Ground(ParkingHallView hall, Transform solid)
        {
            Cells floor = new(), extras = new(), paint = new(), marks = new();
            var rings = new List<(float r0, float r1)> { (0f, 14f), (14f, Row(0) - Band) };
            for (int k = 0; k < 4; k++)
            {
                if (k > 0) rings.Add((Row(k) - Band - Ramp, Row(k) - Band));
                rings.Add((Row(k) - Band, Row(k) + Band));
                rings.Add((Row(k) + Band, k == 3 ? Back + 0.5f : Row(k) + Band + Aisle));
            }
            var turns = Turns(1.1f).ToArray();
            foreach (var (r0, r1) in rings)
                for (int i = 0; i < turns.Length - 1; i++)
                {
                    float a = turns[i], b = turns[i + 1], ra = Reach(a) + 0.4f, rb = Reach(b) + 0.4f;
                    if (r0 >= ra && r0 >= rb) continue;
                    Vector3 P(float turn, float r, float most) => Up(On(turn, Mathf.Min(r, most)));
                    // where the side wall cuts a ring short two corners meet: one of them is enough
                    var corners = new List<Vector3>();
                    foreach (var p in r0 <= 0f ? new[] { Vector3.zero, P(a, r1, ra), P(b, r1, rb) } : new[] { P(a, r0, ra), P(a, r1, ra), P(b, r1, rb), P(b, r0, rb) })
                        if (corners.All(q => (q - p).sqrMagnitude > 1e-4f)) corners.Add(p);
                    if (corners.Count > 2) floor.Face(Worn, corners.ToArray());
                }
            floor.Flat(Worn, 0f, Vector2.zero, Front, new Vector2(Front.x, -1.6f), new Vector2(-Front.x, -1.6f), new Vector2(-Front.x, Front.y));

            Bays(hall.Bays, paint, extras, marks, _ => true);
            ParkKit.Wear(hall, Assets);
            Stripes(paint, marks);
            var go = ParkKit.Show(hall.transform, "Ground", Keep(floor.Loose("Ground"), Assets), false, ParkKit.Ground);
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            DriveSurfaceTag.Set(go, Surface("Asphalt"));
            ParkKit.Show(hall.transform, "Wheel stops", Keep(extras.Loose("WheelStops"), Assets), false, ParkKit.Ground);
            ParkKit.Show(hall.transform, "Lines", Keep(paint.Loose("Lines"), Assets), false, Paint);
            ParkKit.Show(hall.transform, "Tyre marks", Keep(marks.Loose("TyreMarks"), Assets), false, AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/TrackGen/Materials/M_TrackGen_Marks.mat"));
            // under the mesh, for what got through it
            ParkKit.Solid(solid, "Floor slab", new Vector3(0f, -2.6f, 50f), new Vector3(150f, 4f, 120f), Surface("Asphalt")).AddComponent<Cameras.CameraPassThrough>();
        }

        static void Stripes(Cells paint, Cells marks)
        {
            // an edge line where each row steps up, broken by the lanes; the lanes' own arrows up and down the ramps
            for (int k = 1; k < 4; k++)
            {
                float r = Row(k) - Band, lane = 4.4f / r * Mathf.Rad2Deg;
                for (float t = -47f; t < 47f; t += 1.5f)
                {
                    if (Mathf.Abs(Mathf.Abs(t + 0.75f) - 20f) < lane || Mathf.Min(Reach(t), Reach(t + 1.5f)) < r + 1f) continue;
                    paint.Face(Yellow, Up(On(t, r + 0.03f), PaintHeight), Up(On(t, r + 0.21f), PaintHeight), Up(On(t + 1.5f, r + 0.21f), PaintHeight), Up(On(t + 1.5f, r + 0.03f), PaintHeight));
                }
            }
            for (int k = 0; k < 4; k++)
            {
                float r = Row(k) + Band + Aisle * 0.5f, high = Rise * k;
                foreach (var (t, way) in new[] { (-30f, 1f), (0f, -1f), (30f, 1f) })
                {
                    var out1 = On(t, 1f);
                    Arrow(paint, On(t, r + way * 1.9f), new Vector2(out1.y, -out1.x) * way, high);
                    Arrow(paint, On(t + 3f, r - way * 1.9f), new Vector2(out1.y, -out1.x) * -way, high);
                }
                foreach (float t in new[] { -20f, 20f }) Arrow(paint, On(t, Row(k)), On(t, t < 0f ? 1f : -1f), high);
                // rubber laid down round the aisle and up the lanes
                foreach (float w in new[] { -2.6f, -1.1f, 1.2f, 2.7f })
                {
                    float far = Mathf.Min(44f, 40f + k);
                    marks.Skid(Enumerable.Range(0, 31).Select(i => On(Mathf.Lerp(-far, far, i / 30f), r + w + 0.3f * Mathf.Sin(i * 0.7f + k))).ToArray(), 0.24f, 0.3f, high);
                }
                foreach (float t in new[] { -20f, 20f })
                    foreach (float w in new[] { -0.75f, 0.75f })
                        marks.Skid(Enumerable.Range(0, 9).Select(i => On(t, Row(k) - Band + i * 1.6f) + On(t + 90f, w)).ToArray(), 0.24f, 0.34f, high);
            }
            foreach (float x in new[] { -16f, -7f, 6.4f, 14.8f })
                foreach (float w in new[] { -0.75f, 0.75f })
                    marks.Skid(Enumerable.Range(0, 13).Select(i => new Vector2(x + w + Mathf.Sin(i * 0.3f) * 1.4f, 5f + i * 1.7f)).ToArray(), 0.24f, 0.32f);
        }

        // ---------- speaker posts, one at each bay's head: they carry its lamp and lean over when a car pushes them ----------

        static Transform[] Posts(ParkingHallView hall)
        {
            Shape post = new(), lamp = new();
            Color32 red = new(196, 52, 44, 255);
            post.Box(new Vector3(0f, 0.07f, 0f), new Vector3(0.44f, 0.14f, 0.44f), Grey, null, 0.15f, 0f, 0.2f);
            post.Bar(new Vector3(0f, 0.12f, 0f), new Vector3(0f, 1.78f, 0f), 0.085f, 0.075f, Pale, 10, 0.6f);
            // a speaker to each side
            foreach (int s in new[] { -1, 1 })
            {
                post.Box(new Vector3(s * 0.24f, 1.24f, 0f), new Vector3(0.3f, 0.42f, 0.24f), red, null, 0.5f, 0f, 0.08f);
                foreach (int f in new[] { -1, 1 })
                    for (int i = 0; i < 4; i++) post.Box(new Vector3(s * 0.24f, 1.11f + i * 0.08f, f * 0.122f), new Vector3(0.2f, 0.035f, 0.012f), Cream, null, 0.5f);
            }
            post.Box(new Vector3(0f, 1.96f, 0f), new Vector3(0.62f, 0.4f, 0.2f), Coal, null, 0.35f);
            lamp.Box(new Vector3(0f, 1.96f, 0f), new Vector3(0.52f, 0.3f, 0.26f), Cream);
            Mesh stands = Keep(post.Loose("SpeakerPost"), Assets), lamps = Keep(lamp.Loose("BayLamp"), Assets);
            var glow = Copy("M_Park_Arizona_BayLamp", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/ParkCinema_BayLamp.mat"));
            glow.SetColor("_BaseColor", new Color(0.2f, 0.24f, 0.28f));
            glow.SetColor("_EmissionColor", Color.black);
            var all = new GameObject("Speaker posts").transform;
            all.SetParent(hall.transform, false);
            var coat = CoatBaker.Coat(true);
            for (int i = 0; i < hall.Bays.Length; i++)
            {
                var stand = ParkKit.Show(all, "Speaker post", stands, true, coat);
                stand.transform.SetLocalPositionAndRotation(hall.Bays[i].position + hall.Bays[i].into * 3.25f, Quaternion.LookRotation(-hall.Bays[i].into));
                var light = ParkKit.Show(stand.transform, "Bay lamp", lamps, false, glow);
                foreach (var go in new[] { stand, light }) GameObjectUtility.SetStaticEditorFlags(go, 0);
                hall.Bays[i].indicators = new[] { light.GetComponent<Renderer>() };
            }
            return all.Cast<Transform>().ToArray();
        }

        // ---------- the wall round the lot ----------

        // its inner face, from the gate round the right side to the diner
        static List<Vector2> WallLine()
        {
            var line = new List<Vector2>();
            var corner = On(BackTurn, Back);
            for (int i = 0; i < 14; i++) line.Add(Vector2.Lerp(Front, corner, i / 14f));
            for (int i = 0; i <= 10; i++) line.Add(On(Mathf.Lerp(BackTurn, 7.2f, i / 10f), Back));
            return line;
        }

        static void Walls(Transform root, Transform solid)
        {
            var c = new Cells();
            var pictures = new Shape();
            var stone = Surface("Stone");
            var line = WallLine();
            Color32 warm = new(255, 206, 110, 255), pink = new(255, 74, 150, 255);
            int n = 0;
            foreach (int s in new[] { 1, -1 })
                for (int i = 0; i < line.Count - 1; i++)
                {
                    Vector2 p = new(line[i].x * s, line[i].y), q = new(line[i + 1].x * s, line[i + 1].y);
                    var d = (q - p).normalized;
                    var out1 = Vector2.Perpendicular(d) * (Vector2.Dot(Vector2.Perpendicular(d), (p + q) * 0.5f - new Vector2(0f, 45f)) > 0f ? 1f : -1f);
                    float length = Vector2.Distance(p, q), h0 = Floor(p.magnitude), h1 = Floor(q.magnitude), low = Mathf.Min(h0, h1);
                    // level lengths of wall, a step where the ground has one
                    float foot = low - 0.6f, top = Mathf.Max(h0, h1) + 2.6f;
                    var middle = (p + q) * 0.5f + out1 * 0.3f;
                    var turn = Quaternion.LookRotation(new Vector3(-out1.x, 0f, -out1.y));
                    c.Box(new Vector3(middle.x, (foot + top) * 0.5f, middle.y), new Vector3(length + 0.02f, top - foot, 0.56f), Adobe, turn);
                    c.Box(new Vector3(middle.x, low + 0.12f, middle.y), new Vector3(length + 0.02f, 1.44f, 0.64f), Clay, turn);
                    c.Box(new Vector3(middle.x, top + 0.07f, middle.y), new Vector3(length + 0.04f, 0.16f, 0.82f), ClayDark, turn, true);
                    // the pier at its start, a turquoise cap and a lamp on it
                    var pier = p + out1 * 0.28f;
                    float up = Mathf.Max(top, h0 + 2.6f) + 0.42f;
                    c.Box(new Vector3(pier.x, (h0 - 0.6f + up) * 0.5f, pier.y), new Vector3(0.86f, up - h0 + 0.6f, 0.86f), Adobe, turn);
                    c.Box(new Vector3(pier.x, h0 + 0.2f, pier.y), new Vector3(0.94f, 1.6f, 0.94f), Clay, turn);
                    c.Box(new Vector3(pier.x, up + 0.08f, pier.y), new Vector3(1.04f, 0.18f, 1.04f), Turquoise, turn, true);
                    pictures.Box(new Vector3(pier.x, up + 0.36f, pier.y), new Vector3(0.36f, 0.38f, 0.36f), n % 4 < 2 ? warm : pink, turn, 0.4f, 2.6f);
                    n++;
                    // a film's picture in a lit frame
                    if (i % 3 == 1 && Mathf.Abs(h0 - h1) < 0.01f) Picture(pictures, new Vector3(middle.x, h0 + 1.5f, middle.y) + turn * new Vector3(0f, 0f, 0.36f), turn, n);
                    ParkKit.Solid(solid, "Wall", new Vector3(p.x + q.x, 0f, p.y + q.y) * 0.5f + new Vector3(out1.x, 0f, out1.y) * 0.69f + Vector3.up * (low + 1.2f), new Vector3(length + 0.6f, 4.4f, 1.5f), stone, turn);
                    Unseen(solid, "Shell", new Vector3(p.x + q.x, 0f, p.y + q.y) * 0.5f + new Vector3(out1.x, 0f, out1.y) * 0.69f + Vector3.up * 15f, new Vector3(length + 0.6f, 24f, 1.5f), turn);
                }
            ParkKit.Show(root, "Walls", Keep(c.Loose("Walls"), Assets), true, ParkKit.Ground);
            var coat = CoatBaker.Coat(true);
            ParkKit.Show(root, "Pictures", Keep(pictures.Loose("Pictures"), Assets), false, coat);
            Sands(root, line);
        }

        // what plays: a sunset road, a saucer over a town, two hearts. Flat shapes in a frame, no words
        static void Picture(Shape s, Vector3 at, Quaternion turn, int which, float size = 1f)
        {
            // looks along the frame's +Z
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z) * size;
            void Fill(Color32 c, float z, params (float x, float y)[] p)
            {
                var q = p.Select(v => P(v.x, v.y, z)).ToArray();
                if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), turn * Vector3.forward) < 0f) Array.Reverse(q);
                s.Face(c, 0.4f, 0f, q);
            }
            void Round(Color32 c, float z, float x, float y, float r, float from = 0f, float to = 360f) => Fill(c, z, Enumerable.Range(0, 15).Select(i => Mathf.Lerp(from, to, i / 14f) * Mathf.Deg2Rad).Select(t => (x + Mathf.Cos(t) * r, y + Mathf.Sin(t) * r)).ToArray());
            void Box(Color32 c, float z, float x0, float x1, float y0, float y1) => Fill(c, z, (x0, y0), (x0, y1), (x1, y1), (x1, y0));
            s.Box(P(0f, 0f, 0f), new Vector3(1.86f, 2.3f, 0.1f) * size, Coal, turn, 0.5f);
            Color32 night = new(26, 34, 72, 255), dusk = new(236, 112, 62, 255), rose = new(240, 150, 140, 255), dark = new(60, 30, 48, 255), gold = new(255, 208, 96, 255), rock = new(150, 54, 40, 255);
            switch (which % 3)
            {
                case 0:
                    Box(dusk, 0.056f, -0.82f, 0.82f, -1.04f, 1.04f);
                    Round(gold, 0.06f, 0.1f, 0.2f, 0.5f);
                    Fill(rock, 0.064f, (-0.82f, -0.2f), (-0.6f, 0.45f), (-0.2f, 0.45f), (-0.05f, -0.2f));
                    Fill(rock, 0.064f, (0.35f, -0.2f), (0.45f, 0.2f), (0.7f, 0.2f), (0.82f, -0.2f));
                    Box(dark, 0.066f, -0.82f, 0.82f, -1.04f, -0.2f);
                    Fill(Amber, 0.07f, (-0.12f, -1.04f), (-0.02f, -0.2f), (0.02f, -0.2f), (0.12f, -1.04f));
                    break;
                case 1:
                    Box(night, 0.056f, -0.82f, 0.82f, -1.04f, 1.04f);
                    Fill(new Color32(150, 236, 190, 255), 0.06f, (-0.12f, 0.35f), (0.12f, 0.35f), (0.55f, -0.75f), (-0.55f, -0.75f));
                    Round(new Color32(110, 220, 200, 255), 0.064f, 0f, 0.42f, 0.26f, 0f, 180f);
                    Fill(Pale, 0.067f, (-0.62f, 0.4f), (-0.3f, 0.52f), (0.3f, 0.52f), (0.62f, 0.4f), (0.3f, 0.28f), (-0.3f, 0.28f));
                    foreach (var (x, w, y) in new[] { (-0.66f, 0.3f, -0.3f), (-0.35f, 0.28f, -0.6f), (0.42f, 0.3f, -0.45f), (0.7f, 0.22f, -0.2f) }) Box(new Color32(12, 14, 34, 255), 0.068f, x - w * 0.5f, x + w * 0.5f, -1.04f, y);
                    foreach (var (x, y) in new[] { (-0.5f, 0.8f), (0.1f, 0.88f), (0.6f, 0.75f) }) Round(gold, 0.062f, x, y, 0.045f);
                    break;
                default:
                    Box(rose, 0.056f, -0.82f, 0.82f, -1.04f, 1.04f);
                    foreach (var (x, y, r, c, z) in new[] { (-0.2f, 0.25f, 0.27f, Red, 0.062f), (0.3f, -0.35f, 0.2f, Cream, 0.066f) })
                    {
                        Round(c, z, x - r * 0.72f, y, r * 0.76f);
                        Round(c, z + 0.001f, x + r * 0.72f, y, r * 0.76f);
                        Fill(c, z + 0.002f, (x - r * 1.36f, y - r * 0.35f), (x, y + r * 0.35f), (x + r * 1.36f, y - r * 0.35f), (x, y - r * 1.8f));
                    }
                    break;
            }
        }

        // sand the wind left along the wall's foot
        static void Sands(Transform root, List<Vector2> line)
        {
            var c = new Cells();
            foreach (int s in new[] { 1, -1 })
            {
                Vector2 Inner(float along, out Vector2 inward)
                {
                    int i = Mathf.Min(line.Count - 2, Mathf.FloorToInt(along));
                    var p = Vector2.Lerp(line[i], line[i + 1], along - i);
                    var d = (line[i + 1] - line[i]).normalized;
                    inward = Vector2.Perpendicular(d);
                    if (Vector2.Dot(inward, new Vector2(0f, 45f) - p) < 0f) inward = -inward;
                    inward.x *= s;
                    return new Vector2(p.x * s, p.y);
                }
                float Wide(float t) => 0.2f + 1.7f * Mathf.Pow(Mathf.PerlinNoise(t * 0.9f + s * 7f, 3.1f), 2.2f) + 0.35f * Mathf.PerlinNoise(t * 5f, 9f + s);
                const float step = 0.1f;
                for (float t = 0.2f; t < line.Count - 1.2f; t += step)
                {
                    Vector2 p = Inner(t, out var i0), q = Inner(t + step, out var i1);
                    var quad = new[] { Up(p - i0 * 0.1f, 0.05f), Up(p + i0 * Wide(t), 0.02f), Up(q + i1 * Wide(t + step), 0.02f), Up(q - i1 * 0.1f, 0.05f) };
                    if (Vector3.Cross(quad[1] - quad[0], quad[2] - quad[0]).y < 0f) Array.Reverse(quad);
                    c.Face(Sand, quad);
                }
            }
            ParkKit.Show(root, "Blown sand", Keep(c.Loose("BlownSand"), Assets), false, ParkKit.Ground);
        }

        // ---------- lamps ----------

        static void Masts(Transform root, Transform solid)
        {
            var s = new Shape();
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            for (int k = 0; k < 4; k++)
            {
                float r = Row(k) - Band + 0.5f, side = 4.9f / r * Mathf.Rad2Deg;
                foreach (float t in k % 2 == 0 ? new[] { 20f + side, -20f - side } : new[] { 20f + side, -20f - side, 36f, -36f })
                {
                    var foot = Up(On(t, r));
                    foot.y = Rise * k;
                    Mast(s, foot, 7.9f, t, t + 180f);
                    ParkKit.Solid(solid, "Mast", foot + Vector3.up * 2.4f, new Vector3(0.6f, 5.2f, 0.6f), Surface("Metal"), Quaternion.Euler(0f, t, 0f));
                    var light = new GameObject("Mast lamp").AddComponent<Light>();
                    light.transform.SetParent(lights, false);
                    light.transform.SetLocalPositionAndRotation(foot + Vector3.up * 7.6f, Quaternion.Euler(90f, 0f, 0f));
                    (light.type, light.color, light.range, light.intensity, light.spotAngle, light.innerSpotAngle, light.shadows) = (LightType.Spot, new Color(1f, 0.76f, 0.48f), 22f, 170f, 135f, 60f, LightShadows.None);
                }
            }
            ParkKit.Show(root, "Masts", Keep(s.Loose("Masts"), Assets), true, CoatBaker.Coat(true));
            lights.gameObject.AddComponent<CarParty.Fx.FarLightCull>();
        }

        static void Cage(Transform root, Transform solid)
        {
            Unseen(solid, "Shell front", new Vector3(0f, 14f, -1.7f), new Vector3(66f, 30f, 1.5f));
            foreach (int s in new[] { -1, 1 }) Unseen(solid, "Shell corner", new Vector3(s * 33.2f, 14f, -1.4f), new Vector3(2.4f, 30f, 2.4f));
            Lid(root, -72f, 72f, -5f, 110f);
        }
    }
}
