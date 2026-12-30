using System.Collections.Generic;
using System.Linq;
using CarParty.EditorTools;
using CarParty.Fx;
using CarParty.ParkGen.EditorTools;
using CarParty.PitchGen.EditorTools;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEngine;
using static CarParty.ParkGen.EditorTools.ParkKit;
using static CarParty.PitchGen.EditorTools.PitchPlace;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.FlagGen.EditorTools
{
    // what stands in the camps, over the river and in the woods
    public static partial class FlagForest
    {
        static readonly Color32 Bark = new(122, 78, 54, 255), BarkDark = new(92, 62, 46, 255), BarkPale = new(150, 112, 78, 255), Plank = new(170, 124, 80, 255), PlankDark = new(140, 98, 62, 255), PlankGrey = new(156, 136, 110, 255), Cut = new(206, 168, 118, 255),
            Canvas = new(232, 220, 192, 255), CanvasShade = new(208, 192, 158, 255), Iron = new(52, 54, 58, 255), Dark = new(34, 32, 32, 255), Glow = new(255, 206, 128, 255), Rope = new(200, 180, 138, 255), Redwood = new(150, 84, 56, 255), RedwoodDark = new(112, 62, 44, 255);

        static readonly Vector2[] RedPines = { new(-30.5f, 32.7f), new(-20.7f, 28.5f), new(-53.9f, 11.4f), new(-34.3f, -29.7f), new(-57.8f, -29.2f), new(-58.6f, 29f), new(-27.1f, -34f), new(-24.6f, -26f), new(-52.4f, -19.1f), new(-59.3f, 17.3f), new(-50.6f, 29.2f),
            new(-39.5f, -23f), new(-38.2f, 30.5f), new(-18.9f, 11.8f), new(-43.1f, 3.1f) };
        static readonly Vector2[] FieldPines = RedPines.Concat(RedPines.Select(p => -p)).ToArray();

        static string Pine(int kind) => $"Assets/_Game/Art/Drift/PassGenerated/Vegetation/Pine{kind}.prefab";
        const string Shelf_ = "Assets/_Game/Art/Trackside/Prefabs/";

        static Color32 Mix(Color32 a, Color32 b, int i, int j = 0) => Color32.Lerp(a, b, FlagStone.Hash(i, j));

        // ---------- bridges ----------

        static readonly (float z, float half, bool wide)[] Crossings = { (0f, 5.5f, true), (26f, 2.9f, false), (-26f, 2.9f, false) };
        const float DeckHalf = 7.4f, DeckAt = 0.14f;

        static void Bridges(Transform root)
        {
            var solid = new GameObject("Bridge solids").transform;
            solid.SetParent(root, false);
            var wood = Surface("Wood");
            var s = new Shape();
            var stone = new FlagRock();
            foreach (var (z0, half, wide) in Crossings)
            {
                var (o, turn) = Over(z0);
                Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                int k = 0;
                for (float x = -DeckHalf + 0.21f; x < DeckHalf; x += 0.42f, k++)
                {
                    float h = FlagStone.Hash(k, (int)z0 + 40), uneven = (FlagStone.Hash(k, 7) - 0.5f) * 0.22f;
                    s.Box(P(x, DeckAt - 0.08f, uneven), new Vector3(0.39f, 0.16f, half * 2f + 0.1f), h < 0.2f ? PlankGrey : Color32.Lerp(Plank, PlankDark, h), turn, 0.12f);
                }
                // logs a metre thick carry it from bank to bank
                foreach (float z in wide ? new[] { -4.4f, -1.5f, 1.5f, 4.4f } : new[] { -1.9f, 1.9f }) FlagKit.Log(s, P(-DeckHalf + 0.2f, -0.46f, z), P(DeckHalf - 0.2f, -0.46f, z), 0.4f, Mix(Redwood, RedwoodDark, (int)(z * 3f)), 9);
                foreach (int e in new[] { -1, 1 })
                {
                    float x = e * 3.75f;
                    foreach (float z in wide ? new[] { -4.4f, 0f, 4.4f } : new[] { -2f, 2f }) s.Bar(P(x, Shelf - 0.4f, z), P(x, -0.6f, z), 0.34f, 0.28f, BarkDark, 8, 0.1f);
                    s.Box(P(x, -1f, 0f), new Vector3(0.4f, 0.4f, half * 2f - 0.6f), RedwoodDark, turn, 0.1f);
                    foreach (int q in new[] { -1, 1 }) s.Bar(P(x + 0.18f * q, Shelf + 0.2f, -q * (half - 1f)), P(x + 0.18f * q, -1.2f, q * (half - 1f)), 0.12f, 0.12f, Bark, 6, 0.1f);
                    Solid(solid, "Trestle", P(x, (Shelf - 0.7f) * 0.5f, 0f), new Vector3(0.7f, -Shelf + 0.3f, half * 2f - 1f), wood, turn);
                    // earth packed up to the deck's end
                    Solid(solid, "Ramp", P(e * (DeckHalf + 0.62f), -0.16f, 0f), new Vector3(1.36f, 0.34f, half * 2f), wood, turn * Quaternion.Euler(0f, 0f, -e * 11.3f));
                    s.Box(P(e * (DeckHalf + 0.62f), -0.16f, 0f), new Vector3(1.4f, 0.34f, half * 2f + 0.5f), new Color32(150, 128, 94, 255), turn * Quaternion.Euler(0f, 0f, -e * 11.3f), 0.05f);
                }
                Solid(solid, "Deck", P(0f, DeckAt - 0.24f, 0f), new Vector3(DeckHalf * 2f, 0.48f, half * 2f), wood, turn);
                foreach (int q in new[] { -1, 1 })
                {
                    float z = q * (half - 0.2f);
                    for (int i = 0; i < 7; i++) s.Bar(P(-6.3f + 2.1f * i, -0.2f, z), P(-6.3f + 2.1f * i, 1.36f, z), 0.13f, 0.12f, Mix(Bark, BarkDark, i, q + 3), 7, 0.1f);
                    FlagKit.Log(s, P(-6.6f, 1.24f, z), P(6.6f, 1.24f, z), 0.13f, BarkPale, 7);
                    FlagKit.Log(s, P(-6.6f, 0.72f, z), P(6.6f, 0.72f, z), 0.1f, Bark, 6);
                    // a kerb log keeps wheels off the posts
                    FlagKit.Log(s, P(-6.9f, DeckAt + 0.1f, z - q * 0.22f), P(6.9f, DeckAt + 0.1f, z - q * 0.22f), 0.13f, Bark, 7);
                    Solid(solid, "Rail", P(0f, 0.6f, q * (half - 0.24f)), new Vector3(13.8f, 1.6f, 0.48f), wood, turn);
                }
                // the ends: each in the colour of the camp on its side
                foreach (int e in new[] { -1, 1 })
                {
                    Color32 team = FlagKit.Team(e);
                    float x = e * 6.75f, tall = wide ? 4.7f : 2.7f, thick = wide ? 0.27f : 0.19f;
                    foreach (int q in new[] { -1, 1 })
                    {
                        float z = q * (half - 0.1f);
                        s.Bar(P(x, -0.6f, z), P(x, tall, z), thick, thick * 0.86f, BarkDark, 9, 0.1f);
                        s.Turned(P(x, tall, z), Quaternion.identity, 9, 0.1f, (thick * 0.86f, 0f, Cut), (0f, 0.02f, Cut));
                        float at = wide ? 2.05f : 1.72f;
                        s.Turned(P(x, at, z), Quaternion.identity, 9, 0.2f, (thick + 0.05f, 0f, team), (thick + 0.05f, 0.5f, team), (thick * 0.8f, 0.52f, team));
                        if (!wide)
                        {
                            s.Bar(P(x, 2.45f, z), P(x - e * 0.62f, 2.45f, z), 0.05f, 0.05f, Iron, 5);
                            Lantern(s, P(x - e * 0.55f, 2.42f, z), 1f);
                        }
                    }
                    if (!wide) continue;
                    FlagKit.Log(s, P(x, tall - 0.4f, -half - 0.6f), P(x, tall - 0.4f, half + 0.6f), 0.21f, Bark, 9);
                    foreach (float z in new[] { -2.4f, 2.4f }) { s.Bar(P(x, tall - 0.5f, z), P(x, tall - 0.95f, z), 0.03f, 0.03f, Iron, 4); Lantern(s, P(x, tall - 0.95f, z), 1.2f); }
                    // a cloth hung in the middle: the fir tree of the camp on it
                    foreach (int f in new[] { -1, 1 })
                    {
                        Vector3 C(float z, float y) => P(x + f * 0.03f, tall - 0.62f + y, z);
                        Vector3 T(float z, float y) => P(x + f * 0.045f, tall - 0.62f + y, z);
                        Facing(s, team, 0.1f, 0f, turn * Vector3.right * f, C(-0.95f, 0f), C(0.95f, 0f), C(0.95f, -1.05f), C(0f, -1.4f), C(-0.95f, -1.05f));
                        foreach (var (w, y) in new[] { (0.3f, -0.12f), (0.4f, -0.36f), (0.5f, -0.62f) }) Facing(s, Canvas, 0.1f, 0f, turn * Vector3.right * f, T(-w, y - 0.3f), T(0f, y), T(w, y - 0.3f));
                    }
                }
                // stones where it rests on the banks
                foreach (int e in new[] { -1, 1 })
                    foreach (int q in new[] { -1, 1 })
                        for (int i = 0; i < 3; i++)
                        {
                            float r = 0.5f + 0.35f * FlagStone.Hash(i, e * 3 + q + 9);
                            stone.Add(P(e * (DeckHalf - 0.5f - i * 0.75f), -0.5f - i * 0.75f, q * (half + 0.55f + 0.2f * i)), new Vector3(r, r * 0.9f, r), i * 50f, i + e * 3 + q * 7 + 60, 0.4f, 0.1f, 9, 5);
                        }
            }
            Show(root, "Bridges", Keep(s.Loose("Bridges"), Assets), true, CoatBaker.Coat());
            Show(root, "Bridge stones", Keep(stone.Loose("BridgeStones"), Assets), true, Granite);
        }

        internal static void Lantern(Shape s, Vector3 top, float size)
        {
            s.Turned(top - Vector3.up * 0.4f * size, Quaternion.identity, 8, 0.3f, (0.15f * size, 0f, Iron), (0.15f * size, 0.04f * size, Iron));
            s.Turned(top - Vector3.up * 0.36f * size, Quaternion.identity, 8, 0.4f, 2.2f, (0.11f * size, 0f, Glow), (0.11f * size, 0.24f * size, Glow));
            s.Turned(top - Vector3.up * 0.12f * size, Quaternion.identity, 8, 0.3f, (0.17f * size, 0f, Iron), (0.05f * size, 0.12f * size, Iron), (0f, 0.13f * size, Iron));
        }

        // ---------- the edge ----------

        static bool AtMassif(float x, float z, float room = 0f)
        {
            int e = z > 0f ? 1 : -1;
            return Mathf.Abs(z) > Face - room && Mathf.Abs(x * e - Bend(Face)) < 16.5f + room;
        }

        static void Fence(Transform root)
        {
            const int n = 720;
            var ring = Ring(0.45f, n);
            var s = new Shape();
            float gone = 3.4f;
            Vector2 from = ring[0];
            int k = 0;
            for (int i = 1; i <= n; i++)
            {
                var p = ring[i % n];
                if (Vector2.Distance(from, p) < gone && i < n) continue;
                Vector2 a = from, b = p;
                from = p;
                k++;
                if (AtMassif(a.x, a.y, -1f) && AtMassif(b.x, b.y, -1f)) continue;
                Vector3 A = new(a.x, LandAt(a.x, a.y), a.y), B = new(b.x, LandAt(b.x, b.y), b.y), d = (B - A).normalized;
                // split logs laid between pairs of posts
                for (int q = 0; q < 3; q++)
                {
                    float y = 0.24f + q * 0.47f, r = 0.24f - 0.015f * q;
                    Color32 c = Mix(Bark, BarkPale, k, q);
                    s.Bar(A - d * 0.22f + Vector3.up * y, B + d * 0.22f + Vector3.up * y, r, r * 0.92f, c, 6, 0.1f);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    var off = Vector3.Cross(Vector3.up, d) * side * 0.25f;
                    s.Bar(A + off - Vector3.up * 0.4f, A + off + Vector3.up * 1.72f, 0.12f, 0.11f, BarkDark, 6, 0.1f);
                }
            }
            Show(root, "Log wall", Keep(s.Loose("LogWall"), Assets), true, CoatBaker.Coat());
            FlagKit.Cage(root, Assets, Ring(0f, 120));
        }

        // ---------- cover ----------

        static void Cover(Transform root)
        {
            var solid = new GameObject("Cover").transform;
            solid.SetParent(root, false);
            var wood = Surface("Wood");
            var s = new Shape();
            var rocks = new FlagRock();
            var ferns = new List<(string, Vector3, float, float)>();
            var air = new GameObject("Fires").transform;
            air.SetParent(root, false);
            foreach (int k in new[] { 1, -1 })
            {
                Color32 team = k > 0 ? FlagKit.TeamRed : FlagKit.TeamBlue, deep = Color32.Lerp(team, Dark, 0.25f);
                // red's half as it lies in the plan; blue's turned half round
                Vector3 At(float x, float z) { x *= -k; z *= -k; return new(x, FieldAt(x, z), z); }
                Quaternion Turn(float degrees) => Quaternion.Euler(0f, -degrees + (k > 0 ? 180f : 0f), 0f);
                void Rock(float x, float z, Vector3 half, int seed, float block = 0.55f)
                {
                    var foot = At(x, z);
                    var line = rocks.Add(foot, half, k > 0 ? 0f : 180f, seed, block, 0.05f, 20, 10);
                    FlagKit.Prism(solid, Assets, "Rock", line, foot.y - 0.8f, foot.y + half.y * 0.96f, "Stone");
                }
                void Stones(float x, float z, float near, float far, int count, int seed)
                {
                    for (int i = 0; i < count; i++)
                    {
                        float a = FlagStone.Hash(i, seed) * 360f, r = Mathf.Lerp(near, far, FlagStone.Hash(i, seed + 1)), size = Mathf.Lerp(0.3f, 0.75f, FlagStone.Hash(i, seed + 2));
                        var p = Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                        rocks.Add(At(x + p.x * 0.8f, z + p.z), new Vector3(size, size * 0.8f, size * 0.85f), a, seed + i, 0.35f, 0.1f, 9, 5, 0.2f);
                        var q = Quaternion.Euler(0f, a + 40f, 0f) * Vector3.forward * (r + 0.3f);
                        ferns.Add(("Assets/_Game/Art/Flora/Plants/JungleFern.prefab", At(x + q.x * 0.8f, z + q.z), a * 3f, 0.45f + 0.25f * size));
                    }
                }
                // the outcrop by the middle: four blocks of the same bed
                Rock(25f, -3.5f, new Vector3(3.6f, 4.8f, 4.4f), 3);
                Rock(23f, 1.1f, new Vector3(2.6f, 3.3f, 2.6f), 4);
                Rock(26.6f, -8.4f, new Vector3(2.8f, 3.8f, 2.7f), 5);
                Rock(28.2f, -0.9f, new Vector3(1.8f, 2.2f, 1.8f), 6);
                Stones(25f, -3.5f, 5.6f, 7.2f, 7, 70);
                Rock(27f, -24f, new Vector3(2.9f, 3f, 2.9f), 7, 0.35f);
                Rock(30.5f, -22.3f, new Vector3(1.9f, 2f, 1.9f), 8, 0.35f);
                Rock(24.3f, -26.3f, new Vector3(1.75f, 1.6f, 1.75f), 9, 0.35f);
                Stones(27f, -24f, 4.4f, 5.4f, 4, 90);

                {
                    // a redwood come down long ago, hollow, moss along its back
                    Vector3 o = At(26.5f, 13.4f);
                    var turn = Turn(150f);
                    Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                    const int sides = 14;
                    float[] xs = { -4.7f, -3.4f, -1.6f, 0.4f, 2.6f, 4.7f };
                    float R(int i, int j) => Mathf.Lerp(1.2f, 0.98f, i / 5f) * (1f + 0.07f * (j % 2 == 0 ? 1f : -1f));
                    Vector3 Q(int i, int j) => P(xs[i], 0.94f + R(i, j % sides) * Mathf.Sin(j * Mathf.PI * 2f / sides), R(i, j % sides) * Mathf.Cos(j * Mathf.PI * 2f / sides));
                    for (int i = 0; i < 5; i++)
                        for (int j = 0; j < sides; j++)
                        {
                            float a = (j + 0.5f) * Mathf.PI * 2f / sides;
                            bool moss = Mathf.Sin(a) > 0.72f && FlagStone.Hash(i, j) < 0.8f;
                            Facing(s, moss ? Mix(new Color32(104, 124, 58, 255), new Color32(82, 104, 50, 255), i, j) : Mix(Redwood, RedwoodDark, i * 3, j), 0.05f, 0f, turn * new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)), Q(i, j), Q(i, j + 1), Q(i + 1, j + 1), Q(i + 1, j));
                        }
                    foreach (int e in new[] { -1, 1 })
                    {
                        int i = e < 0 ? 0 : 5;
                        for (int j = 0; j < sides; j++)
                        {
                            Vector3 mid = P(xs[i], 0.94f, 0f), a = Q(i, j), b = Q(i, j + 1), a1 = Vector3.Lerp(mid, a, 0.7f), b1 = Vector3.Lerp(mid, b, 0.7f), into = turn * Vector3.left * e * 1.1f;
                            Facing(s, j % 3 == 0 ? new Color32(186, 132, 88, 255) : new Color32(198, 146, 98, 255), 0.05f, 0f, turn * Vector3.right * e, a, b, b1, a1);
                            Facing(s, new Color32(70, 48, 38, 255), 0.05f, 0f, mid - (a + b) * 0.5f, a1, b1, b1 + into, a1 + into);
                            Facing(s, Dark, 0.05f, 0f, turn * Vector3.right * e, a1 + into, b1 + into, mid + into);
                        }
                    }
                    foreach (var (x, a, l) in new[] { (-2.6f, 50f, 1.5f), (1.4f, 125f, 1.2f), (3.2f, 74f, 0.9f) })
                    {
                        var d = turn * new Vector3(0.12f, Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));
                        FlagKit.Log(s, P(x, 0.94f, 0f) + d * 0.8f, P(x, 0.94f, 0f) + d * (1.1f + l), 0.19f, RedwoodDark, 7);
                    }
                    Solid(solid, "Trunk", P(0f, 0.8f, 0f), new Vector3(9.4f, 2.4f, 2.1f), wood, turn);
                    foreach (var (x, z) in new[] { (-3.4f, 1.5f), (-0.4f, -1.5f), (2.4f, 1.45f), (4.2f, -1.4f), (-4.4f, -1.3f) }) ferns.Add(("Assets/_Game/Art/Flora/Plants/JungleFern.prefab", P(x, 0f, z), x * 70f, 0.6f));
                }
                {
                    Vector3 o = At(40f, -16f);
                    var turn = Turn(80f);
                    Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                    float[][] rows = { new[] { -1.14f, -0.38f, 0.38f, 1.14f }, new[] { -0.76f, 0f, 0.76f }, new[] { -0.38f, 0.38f } };
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < rows[row].Length; i++)
                        {
                            float off = 0.24f * (FlagStone.Hash(i, row) - 0.5f);
                            FlagKit.Log(s, P(-2.6f + off, 0.38f + row * 0.66f, rows[row][i]), P(2.6f + off, 0.38f + row * 0.66f, rows[row][i]), 0.38f, Mix(Bark, BarkDark, i, row + 5), 9);
                        }
                    foreach (float x in new[] { -1.7f, 1.7f }) foreach (int e in new[] { -1, 1 }) s.Bar(P(x, -0.4f, e * 1.62f), P(x, 1.8f, e * 1.62f), 0.12f, 0.11f, BarkDark, 6, 0.1f);
                    Solid(solid, "Log pile", P(0f, 0.8f, 0f), new Vector3(5.5f, 2.3f, 3.3f), wood, turn);
                }
                foreach (var (x, z, r) in new[] { (59.5f, -22f, 110f), (66f, -18.5f, 150f) }) Tent(s, solid, At(x, z), Turn(r), team);
                {
                    // the big bell tent: a low wall, a cone, a stripe in the team's colour
                    Vector3 o = At(64f, 18.5f);
                    var turn = Turn(205f);
                    s.Turned(o, turn, 18, 0.06f, (2.6f, -0.1f, Canvas), (2.55f, 0.75f, team), (2.52f, 1.12f, Canvas), (2.5f, 1.3f, Canvas));
                    s.Turned(o, turn, 18, 0.06f, (2.72f, 1.24f, team), (2.7f, 1.34f, Canvas), (1.7f, 2.25f, CanvasShade), (1.6f, 2.35f, Canvas), (0.16f, 4.1f, deep), (0.12f, 4.3f, deep), (0f, 4.35f, deep));
                    s.Bar(o + Vector3.up * 4.2f, o + Vector3.up * 5.2f, 0.06f, 0.05f, BarkDark, 6);
                    foreach (int f in new[] { -1, 1 }) Facing(s, team, 0.1f, 0f, turn * Vector3.forward * f, o + Vector3.up * 5.15f, o + Vector3.up * 4.6f, o + Vector3.up * 4.88f + turn * Vector3.right * 1f);
                    // its door, tied back
                    Vector3 D(float a, float y, float off) => o + turn * (Quaternion.Euler(0f, a, 0f) * Vector3.right * off) + Vector3.up * y;
                    Facing(s, Dark, 0.05f, 0f, turn * Vector3.right, D(-13f, 0f, 2.64f), D(-10f, 1.24f, 2.6f), D(10f, 1.24f, 2.6f), D(13f, 0f, 2.64f));
                    foreach (int e in new[] { -1, 1 }) s.Bar(D(e * 14f, 0f, 2.72f), D(e * 9f, 1.25f, 2.68f), 0.12f, 0.05f, CanvasShade, 6, 0.05f);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = 40f + i * 35f;
                        s.Bar(D(a, 1.28f, 2.7f), D(a, 0f, 3.7f), 0.02f, 0.02f, Rope, 4);
                    }
                    FlagKit.Round(solid, "Bell tent", o, 2.5f, 2.6f, "Wood");
                }
                Tower(s, solid, At(66.2f, -7.5f), Turn(0f), team, deep);
                {
                    // the fire
                    Vector3 o = At(65.2f, 9.2f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 36f, r = 0.26f + 0.1f * FlagStone.Hash(i, 5);
                        rocks.Add(o + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.95f, new Vector3(r, r, r * 0.9f), a, 120 + i, 0.3f, 0.16f, 9, 5, 0.15f);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        var d = Quaternion.Euler(0f, i * 45f + 17f, 0f) * Vector3.forward * 0.62f;
                        FlagKit.Log(s, o - d + Vector3.up * 0.1f, o + d * 0.4f + Vector3.up * 0.45f, 0.1f, new Color32(58, 44, 38, 255), 6);
                    }
                    s.Turned(o, Quaternion.identity, 8, 0.05f, 1.2f, (0.62f, 0.03f, new Color32(255, 120, 40, 255)), (0f, 0.16f, new Color32(255, 170, 60, 255)));
                    Vector3 w = root.position + o;
                    PrototypeBuilder.FlagFlames(air, "Flames", w + Vector3.up * 0.15f, 1.25f, 1.75f);
                    PrototypeBuilder.FlagPuffs(air, "Sparks", w + Vector3.up * 0.5f, "FlagForestSpark", new Color(1f, 0.62f, 0.2f, 0.9f), true, 40, 14f, new(0.9f, 1.8f), new(1.2f, 2.6f), new(0.07f, 0.16f), 16f, 0.3f, 0f, 0.1f, 0.6f);
                    PrototypeBuilder.FlagPuffs(air, "Smoke", w + Vector3.up * 1.4f, "FlagForestSmoke", new Color(0.9f, 0.9f, 0.88f, 0.22f), false, 40, 2.4f, new(6f, 9f), new(0.9f, 1.4f), new(0.5f, 0.9f), 4f, 0.15f, 3.4f, 0.12f, 0.5f);
                    FlagKit.Round(solid, "Fire", o - Vector3.up * 0.2f, 1.05f, 0.8f, "Stone");
                }
                {
                    // firewood under a lean-to, against the log wall
                    Vector3 o = At(50f, 32.2f);
                    var turn = Turn(180f);
                    Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                    foreach (int e in new[] { -1, 1 }) { s.Bar(P(e * 1.95f, -0.4f, -1f), P(e * 1.95f, 2.1f, -1f), 0.12f, 0.12f, BarkDark, 7, 0.1f); s.Bar(P(e * 1.95f, -0.4f, 1f), P(e * 1.95f, 2.9f, 1f), 0.12f, 0.12f, BarkDark, 7, 0.1f); }
                    var lean = turn * Quaternion.Euler(-Mathf.Atan2(1.1f, 2.75f) * Mathf.Rad2Deg, 0f, 0f);
                    for (int i = 0; i < 9; i++) s.Box(P(-2.2f + 0.55f * i, 2.5f, -0.05f), new Vector3(0.53f, 0.1f, 3.1f), Mix(PlankDark, PlankGrey, i, 31), lean, 0.1f);
                    for (int row = 0; row < 5; row++)
                        for (int i = 0; i < 9 - row % 2; i++) FlagKit.Log(s, P(-1.55f + 0.38f * i + (row % 2) * 0.19f, 0.2f + 0.33f * row, -0.8f), P(-1.55f + 0.38f * i + (row % 2) * 0.19f, 0.2f + 0.33f * row, 0.75f), 0.18f, Mix(Bark, BarkPale, i, row + 50), 6);
                    Solid(solid, "Woodshed", P(0f, 1.05f, 0f), new Vector3(4.2f, 2.7f, 2.3f), wood, turn);
                }
                {
                    // canoes keel up on a rack
                    Vector3 o = At(18.5f, 34f);
                    var turn = Turn(172f);
                    foreach (int e in new[] { -1, 1 })
                    {
                        Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
                        foreach (int f in new[] { -1, 1 }) s.Bar(P(e * 1.5f, -0.3f, f * 1.25f), P(e * 1.5f, 0.8f, f * 1.25f), 0.11f, 0.1f, BarkDark, 6, 0.1f);
                        FlagKit.Log(s, P(e * 1.5f, 0.82f, -1.5f), P(e * 1.5f, 0.82f, 1.5f), 0.1f, Bark, 6);
                    }
                    Canoe(s, o + turn * new Vector3(0f, 0.9f, -0.68f), turn, 4.9f, team);
                    Canoe(s, o + turn * new Vector3(0.1f, 0.9f, 0.68f), turn, 4.7f, new Color32(214, 206, 182, 255));
                    Solid(solid, "Canoes", o + Vector3.up * 0.65f, new Vector3(5f, 1.7f, 2.9f), wood, turn);
                }
            }
            Show(root, "Camp", Keep(s.Loose("Camp"), Assets), true, CoatBaker.Coat());
            Show(root, "Rocks", Keep(rocks.Loose("Rocks"), Assets), true, Granite);
            Merged(root, "Ferns", Assets, false, ferns);
        }

        static void Tent(Shape s, Transform solid, Vector3 o, Quaternion turn, Color32 team)
        {
            const float l = 1.95f, w = 1.6f, h = 2.25f;
            Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            foreach (int k in new[] { -1, 1 })
            {
                var to = turn * new Vector3(0f, w, k * h).normalized;
                // the inner tent and over it the fly, short of the ground, drawn in between its guys
                Facing(s, Canvas, 0.06f, 0f, to, P(-l, 0f, k * w), P(l, 0f, k * w), P(l, h, 0f), P(-l, h, 0f));
                Vector3 F(float x, float t, float up) => P(x, Mathf.Lerp(h + 0.1f, 0.5f, t), k * (Mathf.Lerp(0f, w * 0.86f, t) + up));
                for (int i = 0; i < 4; i++)
                {
                    float x0 = Mathf.Lerp(-l - 0.35f, l + 0.35f, i / 4f), x1 = Mathf.Lerp(-l - 0.35f, l + 0.35f, (i + 1) / 4f);
                    Facing(s, i % 2 == 0 ? team : Color32.Lerp(team, Canvas, 0.12f), 0.08f, 0f, to, F(x0, 0f, 0.02f), F(x1, 0f, 0.02f), F(x1, 1f, 0.12f), F(x0, 1f, 0.12f));
                    Facing(s, CanvasShade, 0.05f, 0f, -to, F(x0, 0f, 0f), F(x1, 0f, 0f), F(x1, 1f, 0.1f), F(x0, 1f, 0.1f));
                }
                foreach (int e in new[] { -1, 1 })
                {
                    s.Bar(F(e * (l + 0.3f), 1f, 0.12f), P(e * (l + 0.8f), 0f, k * (w + 0.8f)), 0.02f, 0.02f, Rope, 4);
                    s.Bar(P(e * (l + 0.8f), -0.05f, k * (w + 0.8f)), P(e * (l + 0.85f), 0.2f, k * (w + 0.85f)), 0.03f, 0.03f, BarkDark, 4);
                }
            }
            foreach (int e in new[] { -1, 1 })
            {
                Facing(s, CanvasShade, 0.05f, 0f, turn * Vector3.right * e, P(e * l, 0f, -w), P(e * l, h, 0f), P(e * l, 0f, w));
                s.Bar(P(e * (l + 0.3f), 0f, 0f), P(e * (l + 0.3f), h + 0.35f, 0f), 0.06f, 0.05f, BarkDark, 6);
            }
            Facing(s, Dark, 0.05f, 0f, turn * Vector3.right, P(l + 0.02f, 0f, -0.55f), P(l + 0.02f, 1.55f, 0f), P(l + 0.02f, 0f, 0.55f));
            Solid(solid, "Tent", P(0f, 0.75f, 0f), new Vector3(l * 2f, 1.9f, w * 2f - 0.5f), Surface("Wood"), turn);
        }

        /// <summary>A canoe keel up, its gunwales at <paramref name="at"/>.</summary>
        static void Canoe(Shape s, Vector3 at, Quaternion turn, float length, Color32 paint)
        {
            const int n = 10, m = 6;
            Vector3 P(int i, int j)
            {
                float t = i / (float)n * 2f - 1f, a = Mathf.PI * j / m, w = 0.44f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 2.4f)), 0.7f) + 0.015f, sheer = -0.18f * t * t * t * t;
                return at + turn * new Vector3(t * length * 0.5f, sheer + (0.4f + sheer * 0.2f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.7f), Mathf.Cos(a) * w);
            }
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                    Facing(s, j == 0 || j == m - 1 ? Plank : paint, 0.45f, 0f, (P(i, j) + P(i + 1, j + 1)) * 0.5f - (at + turn * new Vector3((i + 0.5f) / n * length - length * 0.5f, 0f, 0f)), P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
            for (int i = 0; i < n; i++) Facing(s, Dark, 0.05f, 0f, Vector3.down, P(i, 0), P(i + 1, 0), P(i + 1, m), P(i, m));
        }

        /// <summary>The camp's lookout: a timber fire tower, its deck hung with the team's cloth.</summary>
        internal static void Tower(Shape s, Transform solid, Vector3 o, Quaternion turn, Color32 team, Color32 deep, Color32? thatch = null)
        {
            Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            foreach (int a in new[] { -1, 1 })
                foreach (int b in new[] { -1, 1 })
                {
                    s.Bar(P(a * 1.6f, -0.5f, b * 1.6f), P(a * 1.25f, 5.8f, b * 1.25f), 0.21f, 0.17f, Bark, 8, 0.1f);
                    s.Bar(P(a * 1.5f, 5.9f, b * 1.5f), P(a * 1.5f, 8f, b * 1.5f), 0.1f, 0.1f, BarkDark, 6, 0.1f);
                }
            foreach (int k in new[] { -1, 1 })
                foreach (int q in new[] { -1, 1 })
                {
                    s.Bar(P(-1.55f * q, 0.5f, k * 1.6f), P(1.3f * q, 4.9f, k * 1.32f), 0.09f, 0.09f, BarkPale, 6, 0.1f);
                    s.Bar(P(k * 1.6f, 0.5f, -1.55f * q), P(k * 1.32f, 4.9f, 1.3f * q), 0.09f, 0.09f, BarkPale, 6, 0.1f);
                }
            for (int i = 0; i < 10; i++) s.Box(P(-1.8f + 0.4f * i, 5.86f, 0f), new Vector3(0.37f, 0.12f, 4.1f), Mix(Plank, PlankDark, i, 71), turn, 0.1f);
            foreach (int k in new[] { -1, 1 })
            {
                foreach (var side in new[] { Quaternion.identity, Quaternion.Euler(0f, 90f, 0f) })
                {
                    var t = turn * side;
                    FlagKit.Log(s, o + t * new Vector3(-2.05f, 6.98f, k * 1.95f), o + t * new Vector3(2.05f, 6.98f, k * 1.95f), 0.09f, Bark, 6);
                    s.Box(o + t * new Vector3(0f, 6.42f, k * 1.95f), new Vector3(3.8f, 0.86f, 0.05f), team, t, 0.08f);
                    s.Box(o + t * new Vector3(0f, 6.42f, k * 1.95f), new Vector3(3.82f, 0.2f, 0.07f), Canvas, t, 0.08f);
                }
            }
            // shingles in four steps, or thatch
            Color32 low = thatch ?? deep, high = thatch.HasValue ? Color32.Lerp(thatch.Value, new Color32(238, 214, 150, 255), 0.35f) : team;
            for (int i = 0; i < 4; i++) s.Turned(P(0f, 7.95f + i * 0.5f, 0f), turn * Quaternion.Euler(0f, 45f, 0f), 4, 0.08f, (3.5f - i * 0.86f, 0f, low), (3.46f - i * 0.86f, 0.1f, i % 2 == 0 ? high : Color32.Lerp(high, low, 0.5f)), (2.5f - i * 0.8f, 0.62f, high), (0f, 0.63f, high));
            s.Bar(P(0f, 9.9f, 0f), P(0f, 12f, 0f), 0.07f, 0.06f, BarkDark, 6);
            foreach (int f in new[] { -1, 1 }) Facing(s, team, 0.1f, 0f, turn * Vector3.forward * f, P(0.05f, 11.95f, 0f), P(0.05f, 11.05f, 0f), P(1.45f, 11.5f, 0f));
            foreach (float z in new[] { -0.32f, 0.32f }) s.Bar(P(2.35f, -0.2f, z), P(2.02f, 6f, z), 0.06f, 0.05f, BarkDark, 5);
            for (int i = 0; i < 12; i++) s.Bar(P(2.33f - 0.32f * i / 12f, 0.3f + i * 0.47f, -0.32f), P(2.33f - 0.32f * i / 12f, 0.3f + i * 0.47f, 0.32f), 0.04f, 0.04f, BarkPale, 5);
            Lantern(s, P(0f, 7.9f, 0f), 1.5f);
            Solid(solid, "Tower", P(0f, 4.2f, 0f), new Vector3(3.6f, 9.4f, 3.6f), Surface("Wood"), turn);
        }

        // ---------- woods ----------

        static void Pines(Transform root)
        {
            var solid = new GameObject("Trunks").transform;
            solid.SetParent(root, false);
            var s = new Shape();
            var crowns = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < FieldPines.Length; i++)
            {
                var p = FieldPines[i];
                Vector3 o = new(p.x, FieldAt(p.x, p.y), p.y);
                float tall = 13.5f + 4.5f * FlagStone.Hash(i % 15, 3), yaw = 360f * FlagStone.Hash(i % 15, 8);
                // a redwood's foot, spread and fluted; its crown over the cars' roofs
                const int sides = 14;
                (float y, float r)[] line = { (-0.3f, 0.98f), (0.25f, 0.72f), (0.9f, 0.56f), (2.4f, 0.5f), (6.4f, 0.4f) };
                Vector3 Q(int a, int b) => o + new Vector3(Mathf.Cos((b + yaw) * Mathf.PI * 2f / sides), 0f, Mathf.Sin((b + yaw) * Mathf.PI * 2f / sides)) * (line[a].r * (b % 2 == 0 ? 1f : 0.84f)) + Vector3.up * line[a].y;
                for (int a = 0; a < line.Length - 1; a++)
                    for (int b = 0; b < sides; b++)
                        Facing(s, b % 2 == 0 ? Mix(Redwood, RedwoodDark, i, b) : RedwoodDark, 0.05f, 0f, (Q(a, b) + Q(a, b + 1)) * 0.5f - o - Vector3.up * line[a].y, Q(a, b), Q(a, b + 1), Q(a + 1, b + 1), Q(a + 1, b));
                crowns.Add((Pine(i % 3), o + Vector3.up * 3.3f, yaw, tall - 3.3f));
                FlagKit.Round(solid, "Trunk", o - Vector3.up * 0.4f, 0.56f, 6.4f, "Wood");
            }
            Show(root, "Field trunks", Keep(s.Loose("FieldTrunks"), Assets), true, CoatBaker.Coat());
            Merged(root, "Field pines", Assets, true, crowns.Take(15));
            Merged(root, "Field pines blue", Assets, true, crowns.Skip(15));
        }

        static void Around(Transform root)
        {
            var random = new System.Random(21);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            // two lodges back among the trees, a campsite each
            var kept = new List<Vector2>();
            foreach (int k in new[] { 1, -1 })
            {
                foreach (var (name, x, z, yaw) in new[] { ("TK_Chalet", -92f, 14f, 100f), ("TK_Tents", -84f, -26f, 62f), ("TK_Campsite", -34f, 56f, 178f) })
                {
                    float y = new[] { -5f, 0f, 5f }.Min(d => Mathf.Min(LandAt(x * k + d, z * k), LandAt(x * k, z * k + d)));
                    Prop(root, Shelf_ + name + ".prefab", new Vector3(x * k, y, z * k), yaw + (k < 0 ? 180f : 0f));
                    kept.Add(new Vector2(x * k, z * k));
                }
            }
            var near = Enumerable.Range(0, 6).Select(_ => new List<(string, Vector3, float, float)>()).ToArray();
            var far = Enumerable.Range(0, 6).Select(_ => new List<(string, Vector3, float, float)>()).ToArray();
            var stood = new List<Vector2>();
            void Grow(int count, float from, float to, float gap, Vector2 size, List<(string, Vector3, float, float)>[] into, System.Func<float, float, float, bool> may)
            {
                for (int i = 0, n = 0; i < count * 14 && n < count; i++)
                {
                    float t = Next(0f, Mathf.PI * 2f), off = Mathf.Lerp(from, to, Mathf.Sqrt(Next(0f, 1f))), r = Edge(t) + off, x = Mathf.Cos(t) * r, z = Mathf.Sin(t) * r;
                    float y = LandAt(x, z), steep = new Vector2(LandAt(x + 1.5f, z) - LandAt(x - 1.5f, z), LandAt(x, z + 1.5f) - LandAt(x, z - 1.5f)).magnitude / 3f;
                    var p = new Vector2(x, z);
                    if (steep > 0.75f || AtMassif(x, z, 1f) || !may(x, y, z) || kept.Any(q => (q - p).sqrMagnitude < 190f) || stood.Any(q => (q - p).sqrMagnitude < gap * gap)) continue;
                    stood.Add(p);
                    n++;
                    into[(int)Mathf.Repeat(t / (Mathf.PI * 2f) * 6f, 6f)].Add((Pine(random.Next(3)), new Vector3(x, y - 0.3f, z), Next(0f, 360f), Next(size.x, size.y)));
                }
            }
            Grow(64, 4f, 16f, 5f, new(10f, 17f), near, (x, y, z) => y < 14f);
            Grow(250, 16f, 120f, 6f, new(11f, 21f), far, (x, y, z) => y < 30f && Mathf.PerlinNoise(x / 40f + 3f, z / 40f + 9f) > 0.32f);
            Grow(130, 60f, 230f, 9f, new(14f, 24f), far, (x, y, z) => y > 70f);
            for (int i = 0; i < 6; i++)
            {
                Merged(root, "Near woods " + i, Assets, true, near[i]);
                Merged(root, "Far woods " + i, Assets, false, far[i], 1);
            }
            // blocks that came down off the wall
            var rocks = new FlagRock();
            for (int i = 0, n = 0; i < 400 && n < 40; i++)
            {
                float t = Next(0f, Mathf.PI * 2f), r = Edge(t) + Next(3f, 46f), x = Mathf.Cos(t) * r, z = Mathf.Sin(t) * r, size = Next(0.7f, 2.8f);
                if (AtMassif(x, z, 3f) || kept.Any(q => (q - new Vector2(x, z)).sqrMagnitude < 150f) || Mathf.Abs(z) < 30f && Next(0f, 1f) < 0.6f) continue;
                n++;
                rocks.Add(new Vector3(x, LandAt(x, z), z), new Vector3(size, size * Next(0.6f, 1.1f), size * Next(0.7f, 1.1f)), Next(0f, 360f), 200 + i, Next(0.2f, 0.7f), 0.06f, 10, 6);
            }
            Show(root, "Fallen blocks", Keep(rocks.Loose("FallenBlocks"), Assets), true, Granite);
            // brush along the wall's foot
            var brush = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < 900 && brush.Count < 130; i++)
            {
                float t = Next(0f, Mathf.PI * 2f), r = Edge(t) + Next(1.4f, 14f), x = Mathf.Cos(t) * r, z = Mathf.Sin(t) * r;
                if (AtMassif(x, z, 1f)) continue;
                brush.Add((i % 3 == 0 ? "Assets/_Game/ParkGen/Kit/Plants/Park_Bush_Wide.prefab" : "Assets/_Game/ParkGen/Kit/Plants/Park_Bush_Round.prefab", new Vector3(x, LandAt(x, z) - 0.15f, z), Next(0f, 360f), Next(0.5f, 1f)));
            }
            Merged(root, "Brush", Assets, false, brush, 1);
            ParkThings.Gulls(root, Assets, new Vector3(0f, 34f, 10f), 4, 46f);
            foreach (int k in new[] { 1, -1 })
                foreach (var (x, z) in new[] { (-69.4f, 0f), (-66f, 24f), (-66.4f, -23f) })
                {
                    float y = LandAt(x * k * 1.045f, z * k * 1.045f);
                    FlagKit.Banner(root, Assets, new Vector3(x * k * 1.045f, y, z * k * 1.045f), k > 0 ? 90f : 270f, FlagKit.Team(-k), Cream);
                }
        }

        // ---------- things a car knocks about ----------

        static void Knocked(Transform root)
        {
            var crate = new Shape();
            crate.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.88f, 0.88f, 0.88f), Plank, null, 0.1f);
            foreach (float y in new[] { 0.09f, 0.81f }) crate.Box(new Vector3(0f, y, 0f), new Vector3(0.95f, 0.13f, 0.95f), PlankDark, null, 0.1f);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) crate.Box(new Vector3(a * 0.41f, 0.45f, b * 0.41f), new Vector3(0.13f, 0.88f, 0.13f), PlankDark, null, 0.1f);
            Shape Barrel(Color32 band)
            {
                var s = new Shape();
                s.Turned(Vector3.zero, Quaternion.identity, 14, 0.15f, (0.3f, 0f, Plank), (0.355f, 0.2f, Iron), (0.36f, 0.26f, PlankDark), (0.38f, 0.42f, band), (0.38f, 0.55f, PlankDark), (0.36f, 0.7f, Iron), (0.355f, 0.76f, Plank), (0.31f, 0.95f, Plank), (0.27f, 0.95f, PlankDark), (0.27f, 0.9f, PlankDark), (0f, 0.9f, PlankDark));
                return s;
            }
            var seat = new Shape();
            FlagKit.Log(seat, Vector3.zero, Vector3.up * 0.46f, 0.36f, Bark, 11);
            Shape Chair(Color32 cloth)
            {
                var s = new Shape();
                foreach (float x in new[] { -0.28f, 0.28f })
                {
                    s.Bar(new Vector3(x, 0f, -0.28f), new Vector3(x, 0.46f, 0.24f), 0.025f, 0.025f, Pale, 5);
                    s.Bar(new Vector3(x, 0f, 0.26f), new Vector3(x, 0.94f, -0.32f), 0.025f, 0.025f, Pale, 5);
                }
                s.Box(new Vector3(0f, 0.45f, 0f), new Vector3(0.56f, 0.03f, 0.48f), cloth, null, 0.1f);
                s.Box(new Vector3(0f, 0.76f, -0.25f), new Vector3(0.56f, 0.32f, 0.03f), cloth, Quaternion.Euler(-28f, 0f, 0f), 0.1f);
                return s;
            }
            var hurdle = new Shape();
            foreach (float x in new[] { -1.1f, 0f, 1.1f }) hurdle.Bar(new Vector3(x, 0f, 0f), new Vector3(x, 1.15f, 0f), 0.06f, 0.055f, BarkDark, 6, 0.1f);
            foreach (float x in new[] { -1.1f, 1.1f }) hurdle.Box(new Vector3(x, 0.035f, 0f), new Vector3(0.12f, 0.07f, 0.72f), PlankDark, null, 0.1f);
            for (int i = 0; i < 4; i++) hurdle.Bar(new Vector3(-1.2f, 0.26f + 0.25f * i, i % 2 == 0 ? 0.07f : -0.07f), new Vector3(1.2f, 0.26f + 0.25f * i, i % 2 == 0 ? -0.07f : 0.07f), 0.05f, 0.045f, i % 2 == 0 ? BarkPale : Bark, 6, 0.1f);
            var lamp = new Shape();
            lamp.Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.32f, 0.06f, 0.32f), Iron);
            lamp.Bar(new Vector3(0f, 0.06f, 0f), new Vector3(0f, 1.16f, 0f), 0.05f, 0.045f, BarkDark, 6, 0.1f);
            Lantern(lamp, new Vector3(0f, 1.62f, 0f), 1.15f);

            foreach (int k in new[] { 1, -1 })
            {
                string side = k > 0 ? "" : "Blue";
                Color32 team = k > 0 ? FlagKit.TeamRed : FlagKit.TeamBlue;
                float back = k > 0 ? 180f : 0f;
                (float, float, float)[] Put(params (float x, float z, float turn)[] at) => at.Select(p => (-k * p.x, -k * p.z, -p.turn + back)).ToArray();
                FlagKit.Loose(root, Assets, "crate", crate, Put((11.5f, 5.2f, 12f), (12.9f, 6.5f, 40f), (22f, -9f, 75f)));
                FlagKit.Loose(root, Assets, "barrel", Barrel(team), side, Put((10.6f, -5.2f, 0f), (11.9f, -6.4f, 0f), (60.5f, -13.5f, 0f)));
                FlagKit.Loose(root, Assets, "log", seat, Put(new[] { (150f, 2.3f), (215f, 2.4f), (285f, 2.3f) }.Select(p => At(p.Item1, p.Item2, 65.2f, 9.2f)).Select(p => (p.x, p.y, 0f)).ToArray()));
                FlagKit.Loose(root, Assets, "chair", Chair(team), side, Put((60.8f, 14.6f, 250f), (59.2f, 16.8f, 290f)));
                FlagKit.Loose(root, Assets, "fence", hurdle, Put((34f, 19.5f, 140f), (19.5f, -16.2f, 25f), (45f, -24.5f, 10f)));
                FlagKit.Loose(root, Assets, "lantern", lamp, Put((13.6f, 22.2f, 0f), (5.6f, -22.2f, 0f)));
            }
        }
    }
}
