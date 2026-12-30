using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.PitchGen.EditorTools
{
    /// <summary>What stands round a pitch: the race tracks' grandstands along any line, roofs over them, lit boards without words.</summary>
    public static class PitchStands
    {
        const string Kit = "Assets/_Game/Art/TrackKit/Materials/";
        static Material Kept(string name) => AssetDatabase.LoadAssetAtPath<Material>(Kit + name + ".mat");

        /// <summary>A line of stations; <paramref name="at"/> gives the front's point (x, z), 0..1 along it. The stand climbs away to the left of its run.</summary>
        public static CurvedStand Along(Func<float, Vector2> at, float length, float y = 0f)
        {
            var stand = new CurvedStand();
            int n = Mathf.Max(2, Mathf.RoundToInt(length / 1.5f));
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = at(i / (float)n), d = (at(Mathf.Min(1f, i / (float)n + 0.01f)) - at(Mathf.Max(0f, i / (float)n - 0.01f))).normalized;
                stand.front.Add(new Vector3(p.x, y, p.y));
                stand.outward.Add(new Vector3(-d.y, 0f, d.x));
            }
            return stand;
        }

        /// <summary>The same line moved back by <paramref name="by"/> metres.</summary>
        public static CurvedStand Back(CurvedStand stand, float by)
        {
            var moved = new CurvedStand();
            moved.front.AddRange(stand.front.Select((p, i) => p + stand.outward[i] * by));
            moved.outward.AddRange(stand.outward);
            return moved;
        }

        public static VenueStands Tier(int rows, float rise, float deep, float front, float crowd, Material seat) => new()
        {
            style = StandStyle.Stadium, rows = rows, rowRise = rise, rowDepth = deep, frontHeight = front, aisleSpacing = 11f, crowd = crowd, roof = false,
            structure = Kept("M_Kit_StandConcrete"), walls = Kept("M_Kit_StepEdge"), steel = Kept("M_Kit_Steel"), fascia = Kept("M_Kit_StandConcrete"), seat = seat,
        };

        public static Material Seats(string name, Color colour, Color second)
        {
            string path = $"Assets/_Game/PitchGen/Kit/M_Pitch_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Kept("M_Kit_SeatBlue")), path);
            m.SetColor("_BaseColor", colour);
            m.SetColor("_Second", second);
            m.SetFloat("_Mix", 0.12f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Fans mostly in their team's shirts.</summary>
        public static Material Fans(string name, float cheer, params Color[] shirts)
        {
            string path = $"Assets/_Game/PitchGen/Kit/M_Pitch_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Kept("M_Kit_Crowd")), path);
            for (int i = 0; i < 5; i++) m.SetColor("_Color" + "ABCDE"[i], shirts[i]);
            m.SetFloat("_Cheer", cheer);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tiers as one object: a submesh a material, the fans' cards with them.</summary>
        public static void Show(Transform root, string name, string assets, Material fans, int seed, params (CurvedStand line, VenueStands tier, bool detail)[] tiers)
        {
            var pieces = new Dictionary<Material, List<CombineInstance>>();
            var loose = new List<Mesh>();
            void Add(Mesh mesh, params Material[] materials)
            {
                if (!mesh) return;
                loose.Add(mesh);
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    if (mesh.GetIndexCount(i) == 0) continue;
                    if (!pieces.TryGetValue(materials[i], out var list)) pieces[materials[i]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = Matrix4x4.identity });
                }
            }
            foreach (var (line, tier, detail) in tiers)
            {
                Add(CurvedStandBuilder.Build(line, tier, "stand", true, true, detail), tier.structure, tier.seat, tier.walls, tier.structure, tier.steel, tier.fascia);
                Add(CurvedStandBuilder.Fans(line, tier, 5, seed++, "fans"), fans);
            }
            // fans apart: their second uv is theirs alone, and they cast no shadow
            foreach (bool people in new[] { false, true })
            {
                var part = pieces.Where(p => p.Key == fans == people).ToArray();
                if (part.Length == 0) continue;
                var merged = part.Select(p =>
                {
                    var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                    m.CombineMeshes(p.Value.ToArray(), true, true);
                    return new CombineInstance { mesh = m };
                }).ToArray();
                var whole = new Mesh { name = name.Replace(" ", "") + (people ? "Fans" : ""), indexFormat = IndexFormat.UInt32 };
                whole.CombineMeshes(merged, false, false);
                foreach (var m in merged) UnityEngine.Object.DestroyImmediate(m.mesh);
                ParkGen.EditorTools.ParkKit.Show(root, people ? name + " fans" : name, Keep(whole, assets), !people, part.Select(p => p.Key).ToArray());
            }
            foreach (var m in loose) UnityEngine.Object.DestroyImmediate(m);
        }

        /// <summary>A roof hung out over a stand from columns behind it: from (<paramref name="back"/>, its height) forward and up to (<paramref name="front"/>, its height), lamps along its edge.</summary>
        public static void Roof(Shape s, CurvedStand line, Vector2 back, Vector2 front, Color32 skin, Color32 under, Color32 steel, Color32 edge, float lamp = 3.4f)
        {
            Vector3 P(int i, float d, float y) => line.front[i] + line.outward[i] * d + Vector3.up * y;
            int n = line.front.Count - 1;
            const float thick = 0.45f;
            // three sheets deep, its front third let light through
            float lip = Mathf.Lerp(front.x, back.x, 0.3f), lipHigh = Mathf.Lerp(front.y, back.y, 0.3f);
            for (int i = 0; i < n; i++)
            {
                s.Face(skin, 0.35f, 0f, P(i, back.x, back.y), P(i, lip, lipHigh), P(i + 1, lip, lipHigh), P(i + 1, back.x, back.y));
                s.Face(under, 0.5f, 0f, P(i, lip, lipHigh), P(i, front.x, front.y), P(i + 1, front.x, front.y), P(i + 1, lip, lipHigh));
                s.Face(under, 0.2f, 0f, P(i, back.x, back.y - thick), P(i + 1, back.x, back.y - thick), P(i + 1, front.x, front.y - thick), P(i, front.x, front.y - thick));
                // the edge: a band in the end's colour, a lamp under it all along
                s.Face(edge, 0.4f, 0f, P(i, front.x, front.y + 0.1f), P(i, front.x, front.y - 1f), P(i + 1, front.x, front.y - 1f), P(i + 1, front.x, front.y + 0.1f));
                s.Face(new Color32(255, 244, 222, 255), 0.4f, lamp, P(i, front.x + 0.05f, front.y - 0.98f), P(i, front.x + 0.6f, front.y - 0.8f), P(i + 1, front.x + 0.6f, front.y - 0.8f), P(i + 1, front.x + 0.05f, front.y - 0.98f));
                s.Face(edge, 0.4f, 0f, P(i, back.x, back.y), P(i + 1, back.x, back.y), P(i + 1, back.x, back.y - 1.2f), P(i, back.x, back.y - 1.2f));
            }
            // girders over the sheet, their columns outside
            int bays = Mathf.Max(1, Mathf.RoundToInt(line.Length / 10.5f));
            for (int b = 0; b <= bays; b++)
            {
                int i = Mathf.RoundToInt(b * n / (float)bays);
                Vector3 foot = P(i, back.x + 0.5f, 0f), head = P(i, back.x + 0.5f, back.y + 3.6f), tip = P(i, front.x + 0.8f, front.y + 0.25f), knee = P(i, back.x + 0.5f, back.y - 0.2f);
                var turn = Quaternion.LookRotation(line.outward[i]);
                s.Box((foot + head) * 0.5f, new Vector3(0.9f, head.y - foot.y, 0.9f), steel, turn, 0.35f, 0f, 0.25f);
                s.Bar(knee, tip, 0.34f, 0.2f, steel, 6);
                s.Bar(head, tip, 0.17f, 0.17f, steel, 6);
                s.Bar(head, Vector3.Lerp(knee, tip, 0.5f), 0.14f, 0.14f, steel, 6);
            }
        }

        /// <summary>Lit panels along a line at <paramref name="off"/> metres behind it, <paramref name="low"/> to <paramref name="high"/>: signs by turns, never words.</summary>
        public static void Boards(Shape s, CurvedStand line, float off, float low, float high, (Color32 back, Color32 mark)[] colours, float glow, int seed)
        {
            int per = 4, k = seed; // stations a panel
            for (int i = 0; i + per <= line.front.Count - 1; i += per, k++)
            {
                Vector3 a = line.front[i] + line.outward[i] * off, b = line.front[i + per] + line.outward[i + per] * off;
                Vector3 facing = -(line.outward[i] + line.outward[i + per]).normalized, right = (a - b).normalized, up = Vector3.up;
                if (Vector3.Dot(Vector3.Cross(right, up), facing) > 0f) right = -right;
                // seen from the front: right to the reader's right hand
                Vector3 mid = (a + b) * 0.5f + up * (low + high) * 0.5f;
                float wide = Vector3.Distance(a, b) * 0.5f, tall = (high - low) * 0.5f;
                var (back, mark) = colours[k % colours.Length];
                void Put(float lift, Color32 c, float lit, params Vector2[] p)
                {
                    var q = p.Select(v => mid + right * v.x + up * v.y + facing * lift).ToArray();
                    if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), facing) < 0f) Array.Reverse(q);
                    s.Face(c, 0.5f, lit, q);
                }
                Put(0f, new Color32(18, 20, 26, 255), 0f, new(-wide, -tall), new(-wide, tall), new(wide, tall), new(wide, -tall));
                float w = wide - 0.06f, t = tall - 0.06f;
                Put(0.02f, back, glow, new(-w, -t), new(-w, t), new(w, t), new(w, -t));
                Mark(k % 5, w, t, (p) => Put(0.04f, mark, glow * 1.25f, p));
            }
        }

        static void Mark(int kind, float w, float t, Action<Vector2[]> put)
        {
            float r = t * 0.72f;
            switch (kind)
            {
                case 0: // arrows running along
                    for (int i = -3; i <= 3; i++)
                    {
                        float x = i * w / 3.6f;
                        put(new Vector2[] { new(x - r * 0.7f, r), new(x - r * 0.1f, r), new(x + r * 0.5f, 0f), new(x - r * 0.1f, 0f) });
                        put(new Vector2[] { new(x - r * 0.7f, -r), new(x - r * 0.1f, 0f), new(x + r * 0.5f, 0f), new(x - r * 0.1f, -r) });
                    }
                    break;
                case 1: // stars
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 c = new(i * w * 0.62f, 0f);
                        Vector2 D(float turn, float far) => c + new Vector2(Mathf.Sin(turn * Mathf.Deg2Rad), Mathf.Cos(turn * Mathf.Deg2Rad)) * far;
                        for (int k = 0; k < 5; k++) put(new[] { c, D(k * 72f - 36f, r * 0.45f), D(k * 72f, r * 1.05f), D(k * 72f + 36f, r * 0.45f) });
                    }
                    break;
                case 2: // slanted bars
                    for (float x = -w + r * 1.4f; x < w - r * 1.2f; x += r * 1.5f) put(new Vector2[] { new(x - r * 0.75f, -t), new(x - r * 0.05f, -t), new(x + r * 0.75f, t), new(x + r * 0.05f, t) });
                    break;
                case 3: // rings
                    for (int i = -2; i <= 2; i++)
                        for (int k = 0; k < 14; k++)
                        {
                            Vector2 c = new(i * w * 0.4f, 0f);
                            Vector2 D(int q, float far) => c + new Vector2(Mathf.Cos(q * Mathf.PI / 7f), Mathf.Sin(q * Mathf.PI / 7f)) * far;
                            put(new[] { D(k, r * 0.6f), D(k, r), D(k + 1, r), D(k + 1, r * 0.6f) });
                        }
                    break;
                default: // a chequered band
                    float side = t * 2f / 3f;
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; (i + 1) * side < w * 2f; i++)
                            if ((i + row) % 2 == 0) put(new Vector2[] { new(-w + i * side, -t + row * side), new(-w + i * side, -t + (row + 1) * side), new(-w + (i + 1) * side, -t + (row + 1) * side), new(-w + (i + 1) * side, -t + row * side) });
                    break;
            }
        }
    }
}
