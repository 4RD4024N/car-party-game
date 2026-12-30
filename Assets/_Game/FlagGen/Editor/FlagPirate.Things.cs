using System;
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
    // the ships, the ways up to them, and what lies about on the sand
    public static partial class FlagPirate
    {
        static readonly Color32 Tar = new(66, 46, 36, 255), Oak = new(122, 82, 52, 255), OakDark = new(92, 60, 40, 255), OakPale = new(158, 112, 70, 255), Board = new(188, 138, 88, 255), BoardDark = new(158, 110, 68, 255), Rail = new(204, 156, 98, 255),
            Sail = new(240, 230, 206, 255), SailShade = new(214, 200, 170, 255), Rope = new(206, 184, 138, 255), Iron = new(50, 52, 56, 255), Black = new(26, 24, 24, 255), Lit = new(255, 204, 112, 255), Gold = new(236, 184, 60, 255), Thatch = new(178, 140, 82, 255);

        static Color32 Mix(Color32 a, Color32 b, int i, int j = 0) => Color32.Lerp(a, b, FlagStone.Hash(i, j));

        static void Chest(Shape s, Vector3 at, Quaternion turn, bool open)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            s.Box(P(0f, 0.25f, 0f), new Vector3(1.08f, 0.5f, 0.7f), Oak, turn, 0.15f);
            foreach (float x in new[] { -0.4f, 0f, 0.4f }) s.Box(P(x, 0.26f, 0f), new Vector3(0.09f, 0.53f, 0.74f), Gold, turn, 0.6f);
            s.Box(P(0f, 0.38f, 0.36f), new Vector3(0.18f, 0.2f, 0.06f), Gold, turn, 0.6f);
            var lid = turn * Quaternion.Euler(open ? -62f : 0f, 0f, 0f);
            Vector3 hinge = P(0f, 0.5f, -0.35f);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / 4f;
                s.Box(hinge + lid * new Vector3(0f, 0.3f * Mathf.Sin(a) * 0.8f, 0.35f - 0.32f * Mathf.Cos(a)), new Vector3(1.08f, 0.09f, 0.3f), i % 2 == 0 ? Oak : OakPale, lid * Quaternion.Euler(-(90f - a * Mathf.Rad2Deg) * 0.8f, 0f, 0f), 0.15f);
            }
            if (open) s.Turned(P(0f, 0.42f, 0f), turn, 9, 0.6f, (0.44f, 0f, Gold), (0.3f, 0.16f, new Color32(255, 214, 92, 255)), (0f, 0.24f, Gold));
        }

        // ---------- the ships ----------

        /// <summary>A galleon. <paramref name="L"/>: across (the field's side under 0), up from the sand, along (the bow at 24.5) to a place.</summary>
        static void Galleon(Shape s, Func<float, float, float, Vector3> L, Color32 team, bool near)
        {
            Vector3 right = (L(1f, 0f, 0f) - L(0f, 0f, 0f)).normalized, fore = (L(0f, 0f, 1f) - L(0f, 0f, 0f)).normalized, up = (L(0f, 1f, 0f) - L(0f, 0f, 0f)).normalized;
            var turn = Quaternion.LookRotation(fore, up);
            Color32 deep = Color32.Lerp(team, Black, 0.3f), light = Color32.Lerp(team, Sail, 0.16f);
            void Box(float x, float y, float z, float w, float h, float d, Color32 c, float smooth = 0.12f, float lamp = 0f) => s.Box(L(x, y, z), new Vector3(w, h, d), c, turn, smooth, lamp);
            var line = new List<Vector2>();
            for (int i = 0; i < Side.Length - 1; i++)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt((Side[i + 1].x - Side[i].x) / (near ? 2.2f : 5f)));
                for (int q = 0; q < n; q++) line.Add(Vector2.Lerp(Side[i], Side[i + 1], q / (float)n));
            }
            line.Add(Side[^1]);
            float Floor(float z) => z < -CastleAt ? AftDeck : z > CastleAt ? ForeDeck : Deck;
            bool Gap(float z) => Mathf.Abs(z) > WayAt - WayHalf && Mathf.Abs(z) < WayAt + WayHalf;
            // the hull: strakes from the sand up, a dark wale proud of them, the last strakes painted
            (float y, float share, Color32 c)[] rows = { (-1f, 0.8f, Tar), (-0.1f, 0.86f, Tar), (0.7f, 0.91f, Tar), (1.4f, 0.945f, OakDark), (2.05f, 0.97f, Oak), (2.6f, 0.985f, OakPale), (3.1f, 0.995f, Oak), (3.6f, 1f, OakPale), (4.05f, 1f, Oak), (Deck, 1f, Oak) };
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                float mid = (a.x + b.x) * 0.5f, floor = Floor(mid), top = floor + (floor == Deck ? 1.1f : 0.95f);
                foreach (int e in new[] { 1, -1 })
                {
                    Vector3 P(Vector2 at, float y, float share) => L(e * at.y * share, y, at.x);
                    for (int q = 0; q < rows.Length - 1; q++) Facing(s, Mix(rows[q].c, OakDark, i / 2 + q * 7, e + q) is var plank && q > 2 ? Color32.Lerp(rows[q].c, plank, 0.45f) : rows[q].c, 0.12f, 0f, right * e, P(a, rows[q].y, rows[q].share), P(b, rows[q].y, rows[q].share), P(b, rows[q + 1].y, rows[q + 1].share), P(a, rows[q + 1].y, rows[q + 1].share));
                    for (float y = Deck; y < floor - 0.05f; y += 0.65f) Facing(s, Mix(Oak, OakPale, i / 2, (int)(y * 10f)), 0.12f, 0f, right * e, P(a, y, 1f), P(b, y, 1f), P(b, Mathf.Min(floor, y + 0.65f), 1f), P(a, Mathf.Min(floor, y + 0.65f), 1f));
                    // two wales, square timbers along the side
                    foreach (var (y, share, h) in near ? new[] { (2.45f, 0.99f, 0.3f), (4.3f, 1.008f, 0.26f) } : new[] { (4.3f, 1.008f, 0.3f) })
                    {
                        Vector3 pa = P(a, y, share), pb = P(b, y, share), off = right * e * 0.09f, tall = up * h * 0.5f;
                        Facing(s, Tar, 0.12f, 0f, right * e, pa + off - tall, pb + off - tall, pb + off + tall, pa + off + tall);
                        Facing(s, OakDark, 0.12f, 0f, up, pa + off + tall, pb + off + tall, pb + tall - off, pa + tall - off);
                        Facing(s, Black, 0.05f, 0f, -up, pa + off - tall, pb + off - tall, pb - tall - off, pa - tall - off);
                    }
                    if (e < 0 && floor == Deck && Gap(mid)) continue;
                    // the bulwark in the crew's colour, a rail along its top
                    Vector3 In(Vector2 at, float y) => L(e * Mathf.Max(at.y - 0.3f, 0.02f), y, at.x);
                    Facing(s, team, 0.2f, 0f, right * e, P(a, floor, 1.004f), P(b, floor, 1.004f), P(b, top, 1.018f), P(a, top, 1.018f));
                    Facing(s, OakDark, 0.12f, 0f, -right * e, In(a, floor), In(b, floor), In(b, top), In(a, top));
                    Facing(s, Rail, 0.2f, 0f, up, In(a, top) - right * e * 0.08f, In(b, top) - right * e * 0.08f, P(b, top, 1.018f) + right * e * 0.1f, P(a, top, 1.018f) + right * e * 0.1f);
                    Facing(s, Rail, 0.2f, 0f, right * e, P(a, top - 0.12f, 1.018f) + right * e * 0.1f, P(b, top - 0.12f, 1.018f) + right * e * 0.1f, P(b, top, 1.018f) + right * e * 0.1f, P(a, top, 1.018f) + right * e * 0.1f);
                    // the castles' decks, plank by plank over their width
                    if (floor == Deck || e < 0) continue;
                    const int planks = 12;
                    for (int q = 0; q < planks; q++)
                    {
                        float u = Mathf.Lerp(-1f, 1f, q / (float)planks), v = Mathf.Lerp(-1f, 1f, (q + 1) / (float)planks) - 0.008f;
                        Facing(s, Mix(Board, BoardDark, q, 60), 0.12f, 0f, up, L(u * a.y, floor, a.x), L(v * a.y, floor, a.x), L(v * b.y, floor, b.x), L(u * b.y, floor, b.x));
                    }
                }
            }
            // the main deck
            Box(0f, Deck - 0.06f, 0f, 13.7f, 0.06f, CastleAt * 2f, OakDark);
            int boards = near ? 32 : 8;
            for (int q = 0; q < boards; q++)
                for (int part = 0; part < (near ? 3 : 1); part++)
                {
                    float w = 13.4f / boards, x = -6.7f + w * (q + 0.5f), len = CastleAt * 2f / (near ? 3 : 1), shift = near ? (q % 3 - 1) * 1.6f : 0f;
                    float from = part == 0 ? -CastleAt : -CastleAt + len * part + shift, to = part == (near ? 2 : 0) ? CastleAt : -CastleAt + len * (part + 1) + shift;
                    Facing(s, Mix(Board, BoardDark, q, part + 11), 0.12f, 0f, up, L(x - w * 0.47f, Deck, from + 0.02f), L(x + w * 0.47f, Deck, from + 0.02f), L(x + w * 0.47f, Deck, to - 0.02f), L(x - w * 0.47f, Deck, to - 0.02f));
                }
            // the castles' faces to the deck: boards, a door, lit windows, a stair up
            foreach (int e in new[] { 1, -1 })
            {
                float z = e * CastleAt, floor = e > 0 ? ForeDeck : AftDeck, w = HullAt(z), high = floor + 0.95f - Deck;
                for (int q = 0; q < 14; q++) Box(-w + w * 2f * (q + 0.5f) / 14f, Deck + high * 0.5f, z + e * 0.1f, w * 2f / 14f - 0.03f, high, 0.2f, Mix(Oak, OakPale, q, e + 3));
                Box(0f, floor + 1f, z + e * 0.05f, w * 2f, 0.14f, 0.4f, Rail);
                Box(0f, floor - 0.08f, z - e * 0.06f, w * 2f, 0.22f, 0.14f, team);
                Box(0f, Deck + 0.85f, z - e * 0.02f, 1.45f, 1.75f, 0.12f, Tar);
                Box(0f, Deck + 0.82f, z - e * 0.07f, 1.2f, 1.6f, 0.1f, OakDark);
                foreach (float x in new[] { -3.6f, 3.6f })
                {
                    Box(x, Deck + 1.15f, z - e * 0.03f, 1.6f, 1.05f, 0.14f, Tar);
                    Box(x, Deck + 1.15f, z - e * 0.08f, 1.32f, 0.8f, 0.1f, Lit, 0.4f, 1.1f);
                    foreach (float bar in new[] { -0.33f, 0f, 0.33f }) Box(x + bar, Deck + 1.15f, z - e * 0.14f, 0.05f, 0.8f, 0.04f, Tar);
                    Box(x, Deck + 1.15f, z - e * 0.14f, 1.32f, 0.05f, 0.04f, Tar);
                }
                if (!near) continue;
                foreach (float x in new[] { -1.7f, 1.7f }) { s.Bar(L(x, Deck + 1.95f, z), L(x, Deck + 1.95f, z - e * 0.4f), 0.03f, 0.03f, Iron, 4); FlagForest.Lantern(s, L(x, Deck + 1.92f, z - e * 0.38f), 0.85f); }
                for (int q = 0; q < 6; q++) Box(5.6f, Deck + (floor - Deck) * (q + 0.5f) / 6f, z - e * (0.2f + 0.3f * (5 - q)), 1.4f, 0.1f, 0.34f, Board);
                foreach (float x in new[] { 4.85f, 6.35f }) s.Bar(L(x, Deck + 0.1f, z - e * 1.95f), L(x, floor, z - e * 0.1f), 0.09f, 0.09f, OakDark, 4);
            }
            // the stern: a gallery of windows under a carved top
            {
                float z = Side[0].x, w = Side[0].y;
                for (int q = 0; q < rows.Length - 1; q++) Facing(s, rows[q].c, 0.12f, 0f, -fore, L(-w * rows[q].share, rows[q].y, z), L(w * rows[q].share, rows[q].y, z), L(w * rows[q + 1].share, rows[q + 1].y, z), L(-w * rows[q + 1].share, rows[q + 1].y, z));
                Facing(s, Oak, 0.12f, 0f, -fore, L(-w, Deck, z), L(w, Deck, z), L(w, AftDeck, z), L(-w, AftDeck, z));
                Facing(s, team, 0.2f, 0f, -fore, L(-w, AftDeck, z - 0.01f), L(w, AftDeck, z - 0.01f), L(w * 0.96f, AftDeck + 1.3f, z - 0.01f), L(0f, AftDeck + 1.75f, z - 0.01f), L(-w * 0.96f, AftDeck + 1.3f, z - 0.01f));
                Facing(s, OakDark, 0.12f, 0f, fore, L(-w, AftDeck, z + 0.25f), L(w, AftDeck, z + 0.25f), L(w * 0.96f, AftDeck + 1.3f, z + 0.25f), L(0f, AftDeck + 1.75f, z + 0.25f), L(-w * 0.96f, AftDeck + 1.3f, z + 0.25f));
                s.Turned(L(0f, AftDeck + 0.75f, z - 0.02f), Quaternion.FromToRotation(Vector3.up, -fore), 14, 0.6f, (0.52f, 0f, Gold), (0.44f, 0.1f, Gold), (0f, 0.12f, Gold));
                Box(0f, Deck + 0.62f, z - 0.25f, w * 2f + 0.3f, 0.22f, 0.6f, Rail);
                Box(0f, Deck + 2.2f, z - 0.2f, w * 2f + 0.3f, 0.2f, 0.5f, Rail);
                for (int q = -2; q <= 2; q++)
                {
                    Box(q * 1.65f, Deck + 1.42f, z - 0.05f, 1.35f, 1.3f, 0.2f, Tar);
                    Box(q * 1.65f, Deck + 1.42f, z - 0.12f, 1.12f, 1.08f, 0.12f, Lit, 0.4f, 1.1f);
                    Box(q * 1.65f, Deck + 1.42f, z - 0.2f, 0.06f, 1.08f, 0.04f, Tar);
                    Box(q * 1.65f, Deck + 1.42f, z - 0.2f, 1.12f, 0.06f, 0.04f, Tar);
                }
                foreach (int e in new[] { 1, -1 }) { s.Bar(L(e * 3.6f, AftDeck + 1.3f, z), L(e * 3.6f, AftDeck + 2.1f, z - 0.2f), 0.06f, 0.05f, Iron, 5); FlagForest.Lantern(s, L(e * 3.6f, AftDeck + 2.95f, z - 0.2f), 1.9f); }
                Box(0f, 1.7f, z - 0.45f, 0.34f, 5.2f, 0.9f, Tar);
            }
            // the bow
            {
                float z = Side[^1].x;
                Box(0f, 3.4f, z + 0.05f, 0.62f, 8.6f, 0.8f, Tar);
                s.Bar(L(0f, ForeDeck + 0.9f, z - 3f), L(0f, ForeDeck + 4.3f, z + 8f), 0.32f, 0.14f, OakPale, 9, 0.15f);
                s.Bar(L(0f, 4.4f, z + 0.3f), L(0f, 6.6f, z + 2.1f), 0.3f, 0.2f, Gold, 8, 0.6f);
                s.Turned(L(0f, 6.5f, z + 2.1f), turn, 9, 0.6f, (0.18f, 0f, Gold), (0.36f, 0.3f, Gold), (0.3f, 0.65f, Gold), (0f, 0.85f, Gold));
                foreach (int e in new[] { 1, -1 }) s.Bar(L(e * 1.1f, 4.4f, z - 1.4f), L(0f, 5.6f, z + 1.8f), 0.12f, 0.08f, Rail, 6, 0.2f);
                // its anchor, hung at the cathead
                if (near)
                {
                    Vector3 A(float x, float y) => L(-3.4f, 3f + y, 20.2f + x);
                    s.Bar(A(0f, -1f), A(0f, 1.1f), 0.1f, 0.09f, Iron, 7, 0.4f);
                    s.Bar(A(-0.7f, 0.8f), A(0.7f, 0.8f), 0.08f, 0.08f, OakDark, 6);
                    foreach (int e in new[] { 1, -1 }) { s.Bar(A(0f, -1.05f), A(e * 0.75f, -0.55f), 0.1f, 0.07f, Iron, 6, 0.4f); s.Bar(A(e * 0.75f, -0.62f), A(e * 0.62f, -0.2f), 0.13f, 0.02f, Iron, 5, 0.4f); }
                    s.Bar(A(0f, 1.1f), L(-2.9f, ForeDeck + 0.6f, 20f), 0.06f, 0.06f, Black, 5);
                }
            }
            // guns run out, their lids up
            foreach (var (e, z) in new[] { (1, -9f), (1, -4.5f), (1, 0f), (1, 4.5f), (1, 9f), (-1, -1.9f), (-1, 1.9f) })
            {
                float x = e * 6.95f;
                Box(x, 3.2f, z, 0.14f, 0.95f, 1.1f, Black);
                s.Box(L(x + e * 0.35f, 3.95f, z), new Vector3(0.8f, 0.1f, 1.12f), team, turn * Quaternion.Euler(0f, 0f, e * 24f), 0.2f);
                s.Turned(L(x - e * 0.2f, 3.15f, z), Quaternion.FromToRotation(Vector3.up, right * e), near ? 10 : 6, 0.45f, (0.24f, 0f, Iron), (0.19f, 0.95f, Iron), (0.25f, 1f, Iron), (0.25f, 1.15f, Iron), (0.13f, 1.16f, Black), (0f, 1.1f, Black));
            }
            // masts, yards, sails filled from astern
            foreach (var (z, floor, tall, yard, course) in new[] { (15.6f, ForeDeck, 17f, 13f, 4.6f), (-15.6f, AftDeck, 15f, 11.4f, 4f) })
            {
                s.Bar(L(0f, floor - 0.2f, z), L(0f, floor + tall, z), 0.36f, 0.17f, OakPale, 10, 0.15f);
                foreach (float y in new[] { 1.4f, 3f, 5.4f }) s.Turned(L(0f, floor + y, z), Quaternion.FromToRotation(Vector3.up, up), 10, 0.1f, (0.4f, 0f, Rope), (0.4f, 0.22f, Rope));
                // the top
                s.Turned(L(0f, floor + tall * 0.6f, z), Quaternion.FromToRotation(Vector3.up, up), 12, 0.12f, (0.5f, 0f, OakDark), (1.05f, 0.35f, OakDark), (1.12f, 1.05f, Oak), (1.18f, 1.08f, Rail), (1.18f, 1.18f, Rail), (1f, 1.18f, Rail), (0.95f, 0.5f, OakDark), (0f, 0.5f, OakDark));
                foreach (var (y, wide, drop, striped) in new[] { (tall * 0.56f, yard, course, true), (tall * 0.92f, yard * 0.72f, tall * 0.27f, false) })
                {
                    s.Bar(L(-wide * 0.5f, floor + y, z + 0.45f), L(0f, floor + y, z + 0.45f), 0.09f, 0.16f, OakDark, 7, 0.15f);
                    s.Bar(L(0f, floor + y, z + 0.45f), L(wide * 0.5f, floor + y, z + 0.45f), 0.16f, 0.09f, OakDark, 7, 0.15f);
                    int n = near ? 10 : 6, m = near ? 5 : 3;
                    Vector3 Cloth(int i, int j)
                    {
                        float u = i / (float)n * 2f - 1f, v = j / (float)m, belly = 1.7f * (1f - u * u * 0.75f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, v * 0.62f + 0.12f));
                        return L(u * wide * 0.47f * Mathf.Lerp(1f, 1.07f, v), floor + y - 0.12f - drop * v * (1f - 0.12f * (1f - u * u) * v), z + 0.5f + belly - 0.2f);
                    }
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < m; j++)
                        {
                            Color32 c = striped && i % 2 == 0 ? light : Sail;
                            Facing(s, c, 0.06f, 0f, fore, Cloth(i, j), Cloth(i + 1, j), Cloth(i + 1, j + 1), Cloth(i, j + 1));
                            Vector3 back = -fore * 0.03f;
                            Facing(s, Color32.Lerp(c, SailShade, 0.5f), 0.06f, 0f, -fore, Cloth(i, j) + back, Cloth(i + 1, j) + back, Cloth(i + 1, j + 1) + back, Cloth(i, j + 1) + back);
                        }
                    if (near) foreach (int e in new[] { 1, -1 }) s.Bar(Cloth(e > 0 ? n : 0, m), L(e * (HullAt(z) - 0.2f), floor + 0.95f, z + (z > 0f ? -2.4f : 2.4f)), 0.03f, 0.03f, Rope, 4);
                }
                foreach (int e in new[] { 1, -1 })
                    foreach (float d in near ? new[] { -1.9f, -0.6f, 0.7f, 2f } : new[] { -1f, 1f })
                        s.Bar(L(e * 0.8f, floor + tall * 0.6f + 0.3f, z), L(e * (HullAt(z + d) - 0.05f), floor + 0.95f, z + d), 0.035f, 0.035f, Tar, 4);
                if (near)
                    foreach (int e in new[] { 1, -1 })
                        for (int q = 1; q < 9; q++)
                        {
                            float t = q / 9f;
                            Vector3 S(float d) => Vector3.Lerp(L(e * (HullAt(z + d) - 0.05f), floor + 0.95f, z + d), L(e * 0.8f, floor + tall * 0.6f + 0.3f, z), t);
                            s.Bar(S(-1.9f), S(2f), 0.022f, 0.022f, Tar, 3);
                        }
            }
            s.Bar(L(0f, ForeDeck + 16.6f, 15.6f), L(0f, AftDeck + 14.6f, -15.6f), 0.035f, 0.035f, Tar, 4);
            s.Bar(L(0f, ForeDeck + 4.2f, 32.2f), L(0f, ForeDeck + 15f, 15.8f), 0.035f, 0.035f, Tar, 4);
            // the jib
            foreach (int e in new[] { 1, -1 }) Facing(s, e > 0 ? Sail : SailShade, 0.06f, 0f, right * e, L(e * 0.02f, ForeDeck + 4.6f, 31.4f), L(e * 0.02f + 0.25f, ForeDeck + 8.4f, 24.4f), L(e * 0.02f, ForeDeck + 13.4f, 17.6f), L(e * 0.02f + 0.45f, ForeDeck + 3.4f, 18.4f));
        }

        static void Ship(Transform root, int k)
        {
            Color32 team = FlagKit.Team(-k);
            var ship = new GameObject(k > 0 ? "Red galleon" : "Blue galleon").transform;
            ship.SetParent(root, false);
            Vector3 L(float x, float y, float z) => On(k, ShipX + x, -z, y);
            var s = new Shape();
            Galleon(s, L, team, true);
            // the ring the flag stands in, a grating in its middle
            const int parts = 30;
            for (int i = 0; i < parts; i++)
            {
                Vector3 R(float r, int q) => L(r * Mathf.Cos(q * Mathf.PI * 2f / parts), Deck + 0.025f, r * Mathf.Sin(q * Mathf.PI * 2f / parts));
                Facing(s, team, 0.15f, 0f, Vector3.up, R(3.1f, i), R(3.1f, i + 1), R(3.95f, i + 1), R(3.95f, i));
                Facing(s, Sail, 0.15f, 0f, Vector3.up, R(2.9f, i), R(2.9f, i + 1), R(3.1f, i + 1), R(3.1f, i));
            }
            // two guns on the deck
            foreach (float z in new[] { -8f, 8f })
            {
                s.Box(L(5.35f, Deck + 0.42f, z), new Vector3(1.9f, 0.34f, 0.8f), OakDark, null, 0.12f);
                foreach (float x in new[] { -0.6f, 0.65f }) foreach (int e in new[] { 1, -1 }) s.Turned(L(5.35f + x, Deck + 0.24f, z + e * 0.42f), Quaternion.Euler(90f, 0f, 0f), 10, 0.1f, (0.24f, -0.07f, Tar), (0.24f, 0.07f, Tar));
                foreach (int e in new[] { 1, -1 }) s.Turned(L(5.35f + 0f, Deck + 0.24f, z + e * 0.5f), Quaternion.FromToRotation(Vector3.up, Vector3.forward * e), 10, 0.1f, (0f, 0.02f, Tar));
                s.Turned(L(4.2f, Deck + 0.82f, z), Quaternion.FromToRotation(Vector3.up, L(1f, 0f, 0f) - L(0f, 0f, 0f)), 12, 0.45f, (0f, -0.12f, Iron), (0.12f, -0.05f, Iron), (0.32f, 0f, Iron), (0.3f, 0.8f, Iron), (0.24f, 0.85f, Iron), (0.19f, 2f, Iron), (0.26f, 2.05f, Iron), (0.26f, 2.2f, Iron), (0.13f, 2.21f, Black), (0f, 2.1f, Black));
            }
            // the gangways' posts in the rail
            foreach (float z in new[] { -WayAt - WayHalf, -WayAt + WayHalf, WayAt - WayHalf, WayAt + WayHalf }) s.Box(L(-6.9f, Deck + 0.8f, z), new Vector3(0.5f, 1.65f, 0.42f), OakDark, null, 0.12f);
            Show(ship, "Galleon", Keep(s.Loose(k > 0 ? "GalleonRed" : "GalleonBlue"), Assets), true, CoatBaker.Coat());

            // sand blown up against her, so nothing gets in under the turn of the hull
            var at = new List<Vector3>();
            var tris = new List<int>();
            const int along = 24, rows = 5;
            foreach (int e in new[] { 1, -1 })
            {
                int from = at.Count;
                for (int i = 0; i <= along; i++)
                {
                    float z = Mathf.Lerp(Side[0].x - 1.4f, Side[^1].x + 0.6f, i / (float)along), w = HullAt(z);
                    float bank = Smooth01(Side[0].x - 1f, Side[0].x + 4f, z) * Smooth01(Side[^1].x, Side[^1].x - 7f, z) * (0.7f + 0.6f * Mathf.PerlinNoise(z / 3.1f, e * 2f + 9f));
                    foreach (var (f, lift) in new[] { (1.08f, -0.12f), (0.99f, 0.05f), (0.93f, 0.05f + 0.35f * bank), (0.84f, 0.05f + 0.85f * bank), (0.6f, 0.05f + 1f * bank) })
                    {
                        var p = L(e * (w * f + (f > 1f ? 0.5f : 0f)), 0f, z);
                        at.Add(new Vector3(p.x, LandAt(p.x, p.z) + lift, p.z));
                    }
                }
                for (int i = 0; i < along; i++)
                    for (int q = 0; q < rows - 1; q++)
                    {
                        int a = from + i * rows + q, b = a + 1, c = a + rows, d = c + 1;
                        foreach (var (x, y, z) in new[] { (a, b, d), (a, d, c) }) tris.AddRange(Vector3.Cross(at[y] - at[x], at[z] - at[x]).y > 0f ? new[] { x, y, z } : new[] { x, z, y });
                    }
            }
            var mesh = new Mesh { name = k > 0 ? "BankRed" : "BankBlue", vertices = at.ToArray(), uv = at.Select(p => new Vector2(p.x, p.z)).ToArray(), triangles = tris.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Show(ship, "Bank", Keep(mesh, Assets), false, Dry);

            // solid: the hull up to its deck, the castles, the bulwarks, the stairs and the guns
            var solid = new GameObject("Ship solids").transform;
            solid.SetParent(ship, false);
            var wood = Surface("Wood");
            Vector2[] Outline(float from, float to)
            {
                var side = new[] { new Vector2(from, HullAt(from)) }.Concat(Side.Where(p => p.x > from && p.x < to)).Append(new Vector2(to, HullAt(to))).ToArray();
                return side.Concat(side.Reverse().Select(p => new Vector2(p.x, -p.y))).Select(p => L(p.y, 0f, p.x)).Select(p => new Vector2(p.x, p.z)).ToArray();
            }
            FlagKit.Prism(solid, Assets, "Hull", Outline(Side[0].x, Side[^1].x), -1.2f, Deck, "Wood");
            FlagKit.Prism(solid, Assets, "Fore castle", Outline(CastleAt, Side[^1].x), Deck - 0.1f, Deck + 8f, "Wood");
            FlagKit.Prism(solid, Assets, "Aft castle", Outline(Side[0].x, -CastleAt), Deck - 0.1f, Deck + 8f, "Wood");
            Solid(solid, "Bulwark", L(6.95f, Deck + 2.5f, 0f), new Vector3(0.36f, 5f, CastleAt * 2f), wood);
            foreach (var (from, to) in new[] { (-CastleAt, -WayAt - WayHalf), (-WayAt + WayHalf, WayAt - WayHalf), (WayAt + WayHalf, CastleAt) }) Solid(solid, "Bulwark", L(-6.95f, Deck + 2.5f, (from + to) * 0.5f), new Vector3(0.36f, 5f, to - from), wood);
            foreach (int e in new[] { 1, -1 })
            {
                Solid(solid, "Stair", L(5.6f, Deck + 1.2f, e * (CastleAt - 1f)), new Vector3(1.6f, 2.4f, 2f), wood);
                Solid(solid, "Gun", L(5.45f, Deck + 0.65f, e * 8f), new Vector3(2.6f, 1.3f, 1.3f), wood);
            }
            // pennants
            foreach (var (z, y) in new[] { (15.6f, ForeDeck + 16.9f), (-15.6f, AftDeck + 14.9f) })
            {
                var cloth = new Shape();
                foreach (int e in new[] { 1, -1 })
                {
                    Facing(cloth, team, 0.08f, 0f, Vector3.right * e, new Vector3(e * 0.01f, 0f, 0f), new Vector3(e * 0.01f, -1.1f, 0f), new Vector3(e * 0.01f, -0.55f, -3.2f));
                    Facing(cloth, Sail, 0.08f, 0f, Vector3.right * e, new Vector3(e * 0.02f, -0.42f, -0.02f), new Vector3(e * 0.02f, -0.68f, -0.02f), new Vector3(e * 0.02f, -0.55f, -1.7f));
                }
                var go = Show(ship, "Pennant", Keep(cloth.Loose($"Pennant{k}{(z > 0f ? "Fore" : "Aft")}"), Assets), false, CoatBaker.Coat());
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                go.transform.localPosition = L(0f, y, z);
                go.AddComponent<DriftWave>().Configure(Vector3.up, 15f, 2.3f + 0.3f * k, z);
            }
        }

        static float Smooth01(float a, float b, float v) => FlagGround.Smooth(a, b, v);

        // ---------- gangways and bridges ----------

        static void Ways(Transform root)
        {
            var solid = new GameObject("Way solids").transform;
            solid.SetParent(root, false);
            var s = new Shape();
            float WayTop(float x) => Mathf.Min(Deck, Mathf.Lerp(WayLow, Deck, (x - WayFrom) / (WayTo - WayFrom)));
            float BridgeTopAt(float x)
            {
                for (int i = 1; i < BridgeTop.Length; i++) if (x <= BridgeTop[i].x) return Mathf.Lerp(BridgeTop[i - 1].y, BridgeTop[i].y, (x - BridgeTop[i - 1].x) / (BridgeTop[i].x - BridgeTop[i - 1].x));
                return BridgeTop[^1].y;
            }
            foreach (int k in new[] { 1, -1 })
                foreach (int e in new[] { 1, -1 })
                {
                    void Run(string name, float from, float to, float z, float half, Func<float, float> top, float[] stops, float low, float board, float[] posts, float rail)
                    {
                        Vector3 P(float x, float y, float side) => On(k, x, z + side, y);
                        int n = Mathf.RoundToInt((to - from) / board);
                        for (int i = 0; i < n; i++)
                        {
                            float a = Mathf.Lerp(from, to, i / (float)n), b = Mathf.Lerp(from, to, (i + 1) / (float)n), ya = top(a), yb = top(b);
                            float over = 0.12f * (FlagStone.Hash(i, (int)z + e) - 0.5f);
                            s.Box(P((a + b) * 0.5f, (ya + yb) * 0.5f - 0.07f, over), new Vector3((b - a) * 0.95f, 0.15f, half * 2f + 0.16f), Mix(Board, BoardDark, i, (int)z + 20 + k), Quaternion.Euler(0f, 0f, -k * Mathf.Atan2(yb - ya, b - a) * Mathf.Rad2Deg), 0.1f);
                        }
                        for (int i = 0; i < stops.Length - 1; i++)
                        {
                            float a = stops[i], b = stops[i + 1], ya = top(a), yb = top(b);
                            FlagKit.Hull(solid, Assets, name, "Wood", P(a, low, -half), P(a, low, half), P(b, low, -half), P(b, low, half), P(a, ya, -half), P(a, ya, half), P(b, yb, -half), P(b, yb, half));
                            foreach (int side in new[] { 1, -1 })
                            {
                                float r = side * (half + 0.06f);
                                if (rail > 0f && b - from > 1.4f)
                                {
                                    float c = Mathf.Max(a, from + 1.2f), yc = top(c);
                                    FlagKit.Hull(solid, Assets, name + " rail", "Wood", P(c, yc - 0.3f, r - 0.16f), P(c, yc - 0.3f, r + 0.16f), P(b, yb - 0.3f, r - 0.16f), P(b, yb - 0.3f, r + 0.16f), P(c, yc + rail, r - 0.16f), P(c, yc + rail, r + 0.16f), P(b, yb + rail, r - 0.16f), P(b, yb + rail, r + 0.16f));
                                }
                                // boarded in below: a beam at the deck's edge, planks down to the sand
                                for (int q = 0; q < 12; q++)
                                {
                                    float u = Mathf.Lerp(a, b, q / 12f), v = Mathf.Lerp(a, b, (q + 1) / 12f), yu = top(u) - 0.14f, yv = top(v) - 0.14f, w = r - side * 0.08f;
                                    if (Mathf.Max(yu, yv) > low) Facing(s, Mix(OakDark, Tar, q + i * 12, side + 5), 0.1f, 0f, Vector3.forward * side, P(u, low, w), P(v, low, w), P(v, yv, w), P(u, yu, w));
                                }
                                s.Bar(P(a, ya - 0.16f, r), P(b, yb - 0.16f, r), 0.13f, 0.13f, OakDark, 4, 0.1f);
                            }
                        }
                        foreach (int side in new[] { 1, -1 })
                        {
                            float r = side * (half + 0.1f);
                            for (int i = 0; i < posts.Length; i++)
                            {
                                float x = posts[i], y = top(x);
                                s.Bar(P(x, low - 0.2f, r), P(x, y + 1.12f, r), 0.17f, 0.15f, Oak, 7, 0.1f);
                                s.Turned(P(x, y + 1.12f, r), Quaternion.identity, 7, 0.1f, (0.15f, 0f, Rail), (0.17f, 0.04f, Rail), (0f, 0.12f, Rail));
                                s.Turned(P(x, y + 0.86f, r), Quaternion.identity, 7, 0.1f, (0.175f, 0f, Rope), (0.175f, 0.16f, Rope));
                                if (i == 0) continue;
                                float x0 = posts[i - 1], y0 = top(x0) + 0.94f, y1 = y + 0.94f;
                                Vector3 Sag(float t) => P(Mathf.Lerp(x0, x, t), Mathf.Lerp(y0, y1, t) - 0.9f * t * (1f - t), r);
                                for (int q = 0; q < 3; q++) s.Bar(Sag(q / 3f), Sag((q + 1) / 3f), 0.055f, 0.055f, Rope, 4, 0.1f);
                            }
                        }
                    }
                    Run("Gangway", WayFrom, WayTo + 0.35f, e * WayAt, WayHalf, WayTop, new[] { WayFrom, WayTo }, -0.7f, 0.5f, Enumerable.Range(0, 6).Select(i => Mathf.Lerp(WayFrom + 1.4f, WayTo - 0.5f, i / 5f)).ToArray(), 1.4f);
                    Run("Bridge", BridgeTop[0].x, BridgeTop[^1].x, e * BridgeAt, BridgeHalf, BridgeTopAt, BridgeTop.Select(p => p.x).ToArray(), Under - 0.6f, 0.48f, new[] { 13f, 17f, 20.75f, 24.5f, 28.25f, 32f, 36f }, 1.15f);
                }
            Show(root, "Ways", Keep(s.Loose("Ways"), Assets), true, CoatBaker.Coat());
        }

        // ---------- the shore ----------

        static readonly (float x, float z, float high)[] Palms = { (16.3f, -7.9f, 8.4f), (16f, 8.3f, 7.6f), (8.3f, -11.9f, 7.2f), (6f, -31.6f, 8.6f), (9.5f, -32.3f, 7f), (6.2f, 31.8f, 7.8f), (10f, 32f, 8.4f), (43.5f, -33f, 9f), (50.5f, -31f, 7.8f), (38.5f, -33.2f, 7f),
            (58f, -29.5f, 7.4f), (44f, 33f, 8.4f), (51f, 30.5f, 9f), (37.5f, 32.4f, 7.4f) };

        static void Shore(Transform root)
        {
            var solid = new GameObject("Shore solids").transform;
            solid.SetParent(root, false);
            var wood = Surface("Wood");
            var s = new Shape();
            var rocks = new FlagRock();
            var air = new GameObject("Fires").transform;
            air.SetParent(root, false);
            var palms = new List<(string, Vector3, float, float)>();
            var green = new List<(string, Vector3, float, float)>();
            void Fire(Vector3 at, float w, float h, bool smoke)
            {
                PrototypeBuilder.FlagFlames(air, "Flames", root.position + at, w, h);
                if (smoke) PrototypeBuilder.FlagPuffs(air, "Smoke", root.position + at + Vector3.up * 1.2f, "FlagPirateSmoke", new Color(0.95f, 0.88f, 0.8f, 0.2f), false, 36, 2.2f, new(6f, 9f), new(0.8f, 1.3f), new(0.5f, 0.9f), 4f, 0.15f, 3.2f, 0.12f, 0.5f);
            }
            foreach (int k in new[] { 1, -1 })
            {
                Color32 team = FlagKit.Team(-k), deep = Color32.Lerp(team, Black, 0.3f);
                foreach (var (x, z, w, h, seed) in new[] { (26f, -13.2f, 2.75f, 3.4f, 3), (27.2f, 12.4f, 2.4f, 2.8f, 4) })
                {
                    var foot = On(k, x, z, Under);
                    FlagKit.Prism(solid, Assets, "Lagoon rock", rocks.Add(foot, new Vector3(w, h + 0.5f, w * 0.95f), k * 30f, seed, 0.5f, 0.06f, 18, 10), Under - 0.5f, h, "Stone");
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 95f + seed * 20f, r = 0.5f + 0.35f * FlagStone.Hash(i, seed);
                        var p = foot + Quaternion.Euler(0f, a * k, 0f) * Vector3.forward * (w + 0.7f);
                        rocks.Add(p, new Vector3(r, r * 1.1f, r), a, 50 + i + seed, 0.3f, 0.09f, 9, 5, 0.3f);
                    }
                    green.Add(("Assets/_Game/Art/Flora/Plants/ShoreShrub.prefab", foot + new Vector3(0.2f, h + 0.25f, 0f), 60f * k, 0.8f));
                }
                foreach (var (x, z, a, paint) in new[] { (34.6f, -16.4f, 62f, team), (35.6f, 16.2f, 118f, new Color32(74, 148, 138, 255)) })
                {
                    var to = On(k, -Mathf.Sin(a * Mathf.Deg2Rad), -Mathf.Cos(a * Mathf.Deg2Rad));
                    var turn = Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, 8f);
                    var at = On(k, x, z, LandAt(x, z) - 0.05f);
                    Rowboat(s, at, turn, paint);
                    Solid(solid, "Rowboat", at + Vector3.up * 0.1f, new Vector3(1.55f, 1.5f, 4.5f), wood, Quaternion.LookRotation(to));
                }
                FlagForest.Tower(s, solid, On(k, 57f, 27.6f, LandAt(57f, 27.6f)), k > 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f), team, deep, Thatch);
                // torches at the way through the island
                foreach (int e in new[] { 1, -1 })
                {
                    var foot = On(k, 13.3f, e * 5.7f, LandAt(13.3f, 5.7f));
                    s.Bar(foot - Vector3.up * 0.3f, foot + Vector3.up * 2.35f, 0.15f, 0.12f, OakDark, 7, 0.1f);
                    s.Turned(foot + Vector3.up * 2.3f, Quaternion.identity, 9, 0.35f, (0.12f, 0f, Iron), (0.32f, 0.3f, Iron), (0.34f, 0.36f, Iron), (0.26f, 0.34f, Black), (0f, 0.3f, new Color32(255, 140, 50, 255)));
                    Fire(foot + Vector3.up * 2.6f, 0.6f, 1f, false);
                    FlagKit.Round(solid, "Torch", foot - Vector3.up * 0.3f, 0.34f, 2.9f, "Wood");
                }
                foreach (var (x, z, high) in Palms)
                {
                    var foot = On(k, x, z, LandAt(x, z) - 0.05f);
                    palms.Add(("Assets/_Game/Art/Flora/Plants/ShorePalm.prefab", foot, 360f * FlagStone.Hash((int)x, (int)z), high / 9f));
                    FlagKit.Round(solid, "Palm", foot - Vector3.up * 0.3f, 0.42f, 4.3f, "Wood");
                    foreach (float a in new[] { 40f, 190f }) green.Add(("Assets/_Game/Art/Flora/Plants/JungleFern.prefab", foot + Quaternion.Euler(0f, a + x * 30f, 0f) * Vector3.forward * 0.7f, a, 0.45f));
                }
                // growth at the walls' foot, on the island's head
                foreach (var (x, z) in new[] { (30f, -34.6f), (34.5f, -35f), (54f, -33f), (62.5f, -26.5f), (64f, 25f), (47.5f, 34.2f), (40.6f, 34.4f), (12.6f, -34.8f), (3.4f, 34.6f) })
                {
                    green.Add(("Assets/_Game/Art/Flora/Plants/ShoreShrub.prefab", On(k, x, z, Mathf.Max(LandAt(x, z), Under)), x * 40f, 0.9f));
                    green.Add(("Assets/_Game/Art/Flora/Plants/JungleFern.prefab", On(k, x + 1.3f, z, Mathf.Max(LandAt(x + 1.3f, z), Under)), x * 70f, 0.7f));
                }
                foreach (var (x, z, y) in new[] { (2.6f, 2.6f, 12.4f), (6.2f, -3.2f, 11.6f), (4.8f, 5f, 10.8f), (1f, -5.6f, 11.2f), (8.8f, 1f, 11f) }) green.Add(("Assets/_Game/Art/Flora/Plants/ShoreShrub.prefab", On(k, x, z * k, y), x * 60f, 1.2f));
                palms.Add(("Assets/_Game/Art/Flora/Plants/ShorePalm.prefab", On(k, 3.6f, -1.2f * k, 12.3f), 80f * k, 0.6f));
            }
            {
                // a fire on the seaward bar, fish drying on the other
                var at = new Vector3(0f, LandAt(0f, 31.2f), 31.2f);
                for (int i = 0; i < 9; i++) rocks.Add(at + Quaternion.Euler(0f, i * 40f, 0f) * Vector3.forward * 0.9f, new Vector3(0.28f, 0.28f, 0.25f), i * 40f, 80 + i, 0.3f, 0.12f, 9, 5, 0.12f);
                for (int i = 0; i < 4; i++)
                {
                    var d = Quaternion.Euler(0f, i * 45f + 10f, 0f) * Vector3.forward * 0.6f;
                    FlagKit.Log(s, at - d + Vector3.up * 0.1f, at + d * 0.4f + Vector3.up * 0.42f, 0.1f, Tar, 6);
                }
                Fire(at + Vector3.up * 0.15f, 1.2f, 1.7f, true);
                FlagKit.Round(solid, "Fire", at - Vector3.up * 0.2f, 1f, 0.8f, "Stone");
                var rack = new Vector3(0f, LandAt(0f, -33.4f), -33.4f);
                foreach (float x in new[] { -1.4f, 1.4f }) foreach (int e in new[] { 1, -1 }) s.Bar(rack + new Vector3(x, -0.3f, e * 0.4f), rack + new Vector3(x, 2.25f, -e * 0.08f), 0.08f, 0.07f, OakDark, 6, 0.1f);
                foreach (float y in new[] { 2.1f, 1.4f }) s.Bar(rack + new Vector3(-1.6f, y, 0f), rack + new Vector3(1.6f, y, 0f), 0.05f, 0.05f, OakPale, 6, 0.1f);
                for (int i = 0; i < 12; i++)
                {
                    var p = rack + new Vector3(-1.15f + 0.46f * (i % 6), i < 6 ? 2.05f : 1.35f, 0.02f);
                    Color32 fish = Mix(new Color32(150, 170, 184, 255), new Color32(206, 200, 184, 255), i, 90);
                    s.Turned(p - Vector3.up * 0.58f, Quaternion.identity, 6, 0.4f, (0f, 0f, fish), (0.1f, 0.2f, fish), (0.09f, 0.4f, fish), (0.02f, 0.5f, fish), (0.09f, 0.6f, fish), (0f, 0.6f, fish));
                }
                Solid(solid, "Fish rack", rack + Vector3.up * 0.8f, new Vector3(3.2f, 2.8f, 0.9f), wood);
            }
            Show(root, "Shore", Keep(s.Loose("Shore"), Assets), true, CoatBaker.Coat());
            Show(root, "Shore rocks", Keep(rocks.Loose("ShoreRocks"), Assets), true, Limestone);
            Merged(root, "Palms", Assets, true, palms);
            Merged(root, "Shore green", Assets, false, green);
        }

        static void Rowboat(Shape s, Vector3 at, Quaternion turn, Color32 paint)
        {
            const int n = 9;
            // each strake a ring from keel to gunwale, stem forward, a flat stern
            Vector3 P(int i, float up)
            {
                float t = i / (float)n, w = 0.78f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.3f, 0.995f, t)), 0.7f), sheer = 0.62f + 0.22f * Mathf.Pow(t, 2.5f);
                return new Vector3(w * Mathf.Lerp(0.32f, 1f, Mathf.Pow(up, 0.6f)), sheer * up, Mathf.Lerp(-2.2f, 2.3f, t));
            }
            foreach (int e in new[] { 1, -1 })
            {
                Vector3 Q(int i, float up, float inward = 0f) { var p = P(i, up); return at + turn * new Vector3(e * Mathf.Max(0f, p.x - inward), p.y + inward * 0.6f, p.z); }
                for (int i = 0; i < n; i++)
                {
                    for (int q = 0; q < 3; q++)
                    {
                        float a = q / 3f, b = (q + 1) / 3f;
                        Facing(s, q == 2 ? Sail : paint, 0.2f, 0f, turn * new Vector3(e, -0.3f, 0f), Q(i, a), Q(i + 1, a), Q(i + 1, b), Q(i, b));
                        Facing(s, Mix(OakPale, Oak, i, q), 0.12f, 0f, turn * new Vector3(-e, 0.4f, 0f), Q(i, a, 0.06f), Q(i + 1, a, 0.06f), Q(i + 1, b, 0.06f), Q(i, b, 0.06f));
                    }
                    s.Bar(Q(i, 1f, 0.03f), Q(i + 1, 1f, 0.03f), 0.05f, 0.05f, Rail, 5, 0.15f);
                    Facing(s, OakDark, 0.1f, 0f, turn * Vector3.up, Q(i, 0f, 0.05f), Q(i + 1, 0f, 0.05f), at + turn * new Vector3(0f, 0.04f, P(i + 1, 0f).z), at + turn * new Vector3(0f, 0.04f, P(i, 0f).z));
                }
            }
            Vector3 L(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            foreach (int f in new[] { 1, -1 }) Facing(s, f > 0 ? OakPale : paint, 0.2f, 0f, turn * Vector3.forward * f, L(-0.68f, 0.62f, -2.2f + 0.02f * f), L(0.68f, 0.62f, -2.2f + 0.02f * f), L(0.24f, 0f, -2.2f + 0.02f * f), L(-0.24f, 0f, -2.2f + 0.02f * f));
            foreach (float z in new[] { -1.5f, -0.2f, 1f }) s.Box(L(0f, 0.4f, z), new Vector3(1.3f, 0.06f, 0.3f), Board, turn, 0.1f);
            foreach (int e in new[] { 1, -1 })
            {
                s.Bar(L(e * 0.3f, 0.5f, -1.8f), L(e * 0.5f, 0.66f, 1f), 0.035f, 0.035f, OakPale, 5);
                s.Box(L(e * 0.53f, 0.69f, 1.4f), new Vector3(0.18f, 0.04f, 0.8f), OakPale, turn * Quaternion.Euler(-3f, e * 4f, 0f), 0.1f);
            }
        }

        // ---------- beyond the cove ----------

        static void Around(Transform root)
        {
            var random = new System.Random(8);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            float Steep(float x, float z) => new Vector2(LandAt(x + 1.2f, z) - LandAt(x - 1.2f, z), LandAt(x, z + 1.2f) - LandAt(x, z - 1.2f)).magnitude / 2.4f;
            var near = new List<(string, Vector3, float, float)>();
            var brush = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < 3000 && (near.Count < 50 || brush.Count < 150); i++)
            {
                float t = Next(0f, Mathf.PI * 2f), r = Edge(t) + Next(3f, 30f), x = Mathf.Cos(t) * r, z = Mathf.Sin(t) * r;
                if (Walled(x, z) < 0.9f || Steep(x, z) > 0.8f || new Vector2(x - Fort.x, z - Fort.y).magnitude < 18f || Mathf.Abs(x) < 4f && z < 0f) continue;
                var at = new Vector3(x, LandAt(x, z) - 0.1f, z);
                if (near.Count < 50 && near.All(p => (p.Item2 - at).sqrMagnitude > 9f)) near.Add((random.Next(4) == 0 ? "Assets/_Game/Art/Flora/Plants/JunglePalmTall.prefab" : "Assets/_Game/Art/Flora/Plants/ShorePalm.prefab", at, Next(0f, 360f), Next(0.75f, 1.15f)));
                else if (brush.Count < 150) brush.Add((i % 2 == 0 ? "Assets/_Game/ParkGen/Kit/Plants/Park_Bush_Wide.prefab" : "Assets/_Game/ParkGen/Kit/Plants/Park_Bush_Round.prefab", at, Next(0f, 360f), Next(0.9f, 1.8f)));
            }
            Merged(root, "Cliff palms", Assets, true, near);
            Merged(root, "Cliff brush", Assets, false, brush, 1);
            // the first trees of the jungle behind them
            var trees = new List<(string, Vector3, float, float)>();
            for (int i = 0; i < 3000 && trees.Count < 150; i++)
            {
                float t = Next(0f, Mathf.PI * 2f), r = Edge(t) + Next(20f, 100f), x = Mathf.Cos(t) * r, z = Mathf.Sin(t) * r;
                if (Walled(x, z) < 0.95f || LandAt(x, z) < 7f || Steep(x, z) > 0.8f || new Vector2(x - Fort.x, z - Fort.y).magnitude < 24f || Mathf.Abs(x) < 7f && z < 0f) continue;
                var at = new Vector3(x, LandAt(x, z) - 0.3f, z);
                if (trees.Any(p => (p.Item2 - at).sqrMagnitude < 26f)) continue;
                trees.Add((i % 5 == 0 ? "Assets/_Game/Art/Flora/StreetTree_Umbrella.prefab" : "Assets/_Game/Art/Flora/StreetTree_Round.prefab", at, Next(0f, 360f), Next(1f, 1.7f)));
            }
            Merged(root, "Jungle edge", Assets, false, trees, 1);
            Woods(root, "Jungle", Lands, LandAt, (x, z, up) => LandAt(x, z) < 6f || up < 0.72f || Off(x, z) < 95f || new Vector2(x - Fort.x, z - Fort.y).magnitude < 34f ? 0f : 0.85f, 150f, 460f, 620, new Vector2(8f, 14f), new Color32(62, 112, 56, 255), new Color32(84, 132, 60, 255), new Color32(48, 96, 58, 255));

            var s = new Shape();
            Fortress(s, new Vector3(Fort.x, 12f, Fort.y), 60f);
            // a third ship lies off the reef at anchor, dark against the sun
            {
                var o = new Vector3(66f, -2.2f, 150f);
                var turn = Quaternion.Euler(0f, 62f, 3f);
                Galleon(s, (x, y, z) => o + turn * new Vector3(x, y, z), new Color32(70, 60, 64, 255), false);
            }
            Show(root, "Fort and ship", Keep(s.Loose("FortAndShip"), Assets), false, CoatBaker.Coat());
            ParkThings.Gulls(root, Assets, new Vector3(6f, 24f, 14f), 6, 34f);
            var c = root.position;
            PrototypeBuilder.FlagPuffs(root, "Falls mist", c + new Vector3(0f, 0.3f, -Edge(-Mathf.PI / 2f) + 1.4f), "FlagPirateMist", new Color(1f, 0.97f, 0.92f, 0.26f), false, 50, 10f, new(2.4f, 3.8f), new(0.5f, 1.1f), new(1.5f, 2.8f), 34f, 1.8f, 1.7f);
        }

        /// <summary>A small coast battery: sloped stone bastion, embrasures, a round keep with a lamp in its head.</summary>
        static void Fortress(Shape s, Vector3 at, float yaw)
        {
            Color32 a = new(206, 184, 148, 255), b = new(182, 158, 122, 255), dark = new(140, 118, 90, 255);
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x, y, z);
            // courses of its walls
            for (int i = 0; i < 6; i++) s.Turned(P(0f, -1f + i * 1.25f, 0f), q, 8, 0.08f, (13.6f - 0.32f * i, 0f, i % 2 == 0 ? a : b), (13.32f - 0.32f * i, 1.25f, i % 2 == 0 ? a : b));
            s.Turned(P(0f, 6.5f, 0f), q, 8, 0.08f, (12.3f, 0f, dark), (12.3f, 0.35f, dark), (11.6f, 0.35f, a), (10.6f, 0.35f, a), (10.6f, -0.6f, b), (0f, -0.6f, b));
            for (int i = 0; i < 8; i++)
            {
                var f = q * Quaternion.Euler(0f, i * 45f, 0f);
                Vector3 F(float x, float y, float z) => at + f * new Vector3(x, y, z);
                foreach (float x in new[] { -3.4f, 0f, 3.4f }) s.Box(F(x, 7.45f, 10.6f), new Vector3(2.1f, 1.3f, 1.3f), Mix(a, b, i, (int)x), f, 0.08f);
                foreach (float x in new[] { -1.7f, 1.7f }) s.Bar(F(x, 7.05f, 9.6f), F(x, 7.2f, 12.2f), 0.3f, 0.2f, Iron, 7, 0.4f);
                // sentry boxes on every other corner
                if (i % 2 != 0) continue;
                var g = q * Quaternion.Euler(0f, i * 45f + 22.5f, 0f);
                s.Turned(at + g * new Vector3(0f, 5.4f, 12f), g, 9, 0.08f, (0.5f, 0f, b), (1.25f, 1.1f, a), (1.25f, 3.2f, a), (1.45f, 3.3f, dark), (0f, 4.6f, dark));
            }
            for (int i = 0; i < 8; i++) s.Turned(P(-3f, 5.8f + i * 1.3f, -2f), q, 14, 0.08f, (4.2f - 0.07f * i, 0f, i % 2 == 0 ? b : a), (4.14f - 0.07f * i, 1.3f, i % 2 == 0 ? b : a));
            s.Turned(P(-3f, 16.2f, -2f), q, 14, 0.08f, (3.7f, 0f, dark), (4.4f, 0.5f, a), (4.4f, 1.3f, a), (3.8f, 1.3f, a), (3.8f, 0.6f, b), (0f, 0.6f, b));
            for (int i = 0; i < 7; i++) s.Box(P(-3f, 17.9f, -2f) + q * Quaternion.Euler(0f, i * 360f / 7f, 0f) * new Vector3(0f, 0f, 4.1f), new Vector3(1.6f, 0.9f, 0.6f), Mix(a, b, i, 44), q * Quaternion.Euler(0f, i * 360f / 7f, 0f), 0.08f);
            s.Turned(P(-3f, 16.8f, -2f), q, 10, 0.4f, (1.2f, 0f, Iron), (1.2f, 1.4f, Iron), (0f, 1.4f, Iron));
            s.Turned(P(-3f, 18.2f, -2f), q, 10, 0.5f, 2.4f, (1f, 0f, Lit), (1f, 1.5f, Lit), (0f, 1.5f, Lit));
            s.Turned(P(-3f, 19.7f, -2f), q, 10, 0.12f, (1.6f, 0f, dark), (0f, 1.5f, dark));
            for (int i = 0; i < 4; i++) for (int e = 0; e < 3; e++) s.Box(P(-3f, 8.4f + e * 2.9f, -2f) + q * Quaternion.Euler(0f, i * 90f + e * 30f, 0f) * new Vector3(0f, 0f, 3.98f - e * 0.15f), new Vector3(0.5f, 1.2f, 0.4f), e == 1 ? Lit : Black, q * Quaternion.Euler(0f, i * 90f + e * 30f, 0f), 0.2f, e == 1 ? 1f : 0f);
        }

        // ---------- things a car knocks about ----------

        static void Knocked(Transform root)
        {
            Shape Cask(float r, float h, Color32 band)
            {
                var s = new Shape();
                s.Turned(Vector3.zero, Quaternion.identity, 14, 0.15f, (r * 0.8f, 0f, Oak), (r * 0.93f, h * 0.2f, Iron), (r * 0.95f, h * 0.27f, OakPale), (r, h * 0.42f, band), (r, h * 0.58f, OakPale), (r * 0.95f, h * 0.73f, Iron), (r * 0.93f, h * 0.8f, Oak), (r * 0.81f, h, Oak), (r * 0.7f, h, OakDark), (r * 0.7f, h - 0.05f, OakDark), (0f, h - 0.05f, OakDark));
                return s;
            }
            var crate = new Shape();
            crate.Box(new Vector3(0f, 0.46f, 0f), new Vector3(0.9f, 0.9f, 0.9f), OakPale, null, 0.1f);
            foreach (float y in new[] { 0.08f, 0.84f }) crate.Box(new Vector3(0f, y, 0f), new Vector3(0.98f, 0.14f, 0.98f), OakDark, null, 0.1f);
            foreach (int a in new[] { 1, -1 }) foreach (int b in new[] { 1, -1 }) crate.Box(new Vector3(a * 0.43f, 0.46f, b * 0.43f), new Vector3(0.13f, 0.9f, 0.13f), OakDark, null, 0.1f);
            var chest = new Shape();
            Chest(chest, Vector3.zero, Quaternion.identity, false);
            var ball = new Shape();
            ball.Turned(Vector3.zero, Quaternion.identity, 12, 0.45f, Enumerable.Range(0, 8).Select(i => (0.3f * Mathf.Sin(Mathf.PI * i / 7f), 0.3f - 0.3f * Mathf.Cos(Mathf.PI * i / 7f), Iron)).ToArray());
            Color32 orange = new(238, 120, 34, 255);
            var buoy = new Shape();
            buoy.Turned(Vector3.zero, Quaternion.identity, 14, 0.35f, (0.12f, 0f, Iron), (0.36f, 0.16f, orange), (0.46f, 0.4f, orange), (0.45f, 0.46f, Sail), (0.42f, 0.62f, Sail), (0.38f, 0.66f, orange), (0.2f, 0.9f, orange), (0.08f, 0.94f, Iron), (0.07f, 1.25f, Iron), (0f, 1.25f, Iron));
            buoy.Turned(Vector3.up * 1.22f, Quaternion.identity, 8, 0.4f, 2f, (0.11f, 0f, Lit), (0.11f, 0.18f, Lit), (0f, 0.24f, Lit));
            var basket = new Shape();
            for (int i = 0; i < 5; i++) basket.Turned(new Vector3(0f, i * 0.1f, 0f), Quaternion.identity, 12, 0.08f, (0.32f + 0.02f * i, 0f, i % 2 == 0 ? Thatch : Rope), (0.35f + 0.02f * i, 0.05f, i % 2 == 0 ? Thatch : Rope), (0.33f + 0.02f * i, 0.1f, i % 2 == 0 ? Thatch : Rope));
            for (int i = 0; i < 7; i++) basket.Turned(Quaternion.Euler(0f, i * 52f, 0f) * new Vector3(0f, 0.36f, i == 0 ? 0f : 0.22f), Quaternion.Euler(20f * i, 50f * i, 0f), 7, 0.35f, (0f, 0f, orange), (0.11f, 0.08f, new Color32(250, 190, 60, 255)), (0.09f, 0.18f, orange), (0f, 0.22f, orange));

            foreach (int k in new[] { 1, -1 })
            {
                string side = k > 0 ? "" : "Blue";
                Color32 team = FlagKit.Team(-k);
                (float, float, float)[] Put(params (float x, float z, float turn)[] at) => at.Select(p => (-k * p.x, p.z, k * p.turn)).ToArray();
                FlagKit.Loose(root, Assets, "barrel", Cask(0.4f, 1f, team), side, Put((52.5f, 1.7f, 10f), (52.6f, -1f, 40f), (42.4f, -32f, 0f), (14.5f, 7.5f, 0f)));
                FlagKit.Loose(root, Assets, "keg", Cask(0.27f, 0.62f, team), side, Put((51.2f, 0.3f, 0f), (42.8f, 32f, 30f), (15.2f, -9.4f, 0f), (3f, 31.6f, 0f)));
                FlagKit.Loose(root, Assets, "crate", crate, Put((51f, -2.4f, 15f), (41f, -31f, 20f), (15.5f, 5.8f, 35f), (3.2f, -31.2f, 12f)));
                FlagKit.Loose(root, Assets, "ball", ball, Put((50f, 2.4f, 0f), (2f, 30.2f, 0f)));
                FlagKit.Loose(root, Assets, "buoy", buoy, Put((41.5f, 31.2f, 0f), (24.5f, -3.5f, 0f), (28.5f, 5.5f, 0f)));
                FlagKit.Loose(root, Assets, "chest", chest, Put((14.6f, -7.6f, 25f)));
                FlagKit.Loose(root, Assets, "basket", basket, Put((1.9f, -32.2f, 0f)));
            }
        }
    }
}
