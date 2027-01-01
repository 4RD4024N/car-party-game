using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.ParkGen.EditorTools;
using CarParty.Surfaces;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static CarParty.ParkGen.EditorTools.ParkKit;
using Shape = CarParty.Cities.EditorTools.CityPropKit.Shape;

namespace CarParty.PitchGen.EditorTools
{
    /// <summary>
    /// The football pitch every map of the mode stands on, in metres from the kick-off spot, +X toward the blue goal. Measures are FootballMode's and the
    /// first pitches' (ArtSource/Arenas/_build/football_shell.py): only the look may differ from map to map. What a car drives on is what it sees, and says
    /// what ground it is (docs/SURFACES.md).
    /// </summary>
    public static class PitchKit
    {
        public const float HalfLength = 41f, HalfWidth = 28f, MouthHalf = 7f, MouthHigh = 6f, Deep = 6.5f, Post = 0.6f, Wall = 3f, Lid = 18f;
        const float Corner = 10f, Bend = 2.5f, BendAtGoal = 1f, Taper = 5f, Beside = MouthHalf + Post, Under = -0.05f, Line = 0.2f;
        const int ArcSteps = 16, BendSteps = 8;
        // a ramp picture's length along the wall, and its height: the bend's arc and the wall over it
        public const float RampTile = 8f, RampHigh = Bend * Mathf.PI * 0.5f + Wall - Bend;

        public static readonly Color32 TeamRed = new(206, 44, 40, 255), TeamBlue = new(34, 96, 206, 255);

        public static readonly Vector2[] Starts = { new(-22, -9), new(22, -9), new(-22, 9), new(22, 9), new(-33, -4), new(33, -4), new(-33, 4), new(33, 4) };

        /// <summary>What a map's pitch is made of. Floor's picture lies over x ±<see cref="FloorHalf"/>; ramps' pictures as <see cref="RampTile"/> says.</summary>
        public sealed class Look
        {
            public string assets;
            public Material floor, rampRed, rampBlue, lines, glass, net;
            /// <summary>How high the panes (or a fence in their place) stand over the wall.</summary>
            public float glassHigh = 2.4f;
            /// <summary>Grounds by name (docs/SURFACES.md): the pitch, the ramp round it.</summary>
            public string ground = "Pitch", edge = "Concrete";
            public Color32 coping = new(232, 232, 226, 255), outside = new(96, 100, 108, 255), steel = new(74, 84, 92, 255);
            public Color32 red = TeamRed, blue = TeamBlue;
        }

        public static readonly Vector2 FloorHalf = new(48f, 30f);

        // ---------- the wall's line ----------

        // the +Z half, from the blue goal's post round to the red one's, with its taper's own points
        static readonly Vector2[] Half = MakeHalf();
        static readonly Vector2[] Inward = MakeInward(Half);

        static Vector2[] MakeHalf()
        {
            var p = new List<Vector2>();
            void Add(float x, float z)
            {
                if (p.Count == 0 || (p[^1] - new Vector2(x, z)).sqrMagnitude > 1e-8f) p.Add(new Vector2(x, z));
            }
            void Arc(float cx, float cz, float from)
            {
                for (int i = 0; i <= ArcSteps; i++)
                {
                    float a = (from + 90f * i / ArcSteps) * Mathf.Deg2Rad;
                    Add(cx + Corner * Mathf.Cos(a), cz + Corner * Mathf.Sin(a));
                }
            }
            for (int k = 0; k <= 6; k++) Add(HalfLength, Beside + Taper * k / 6f);
            Arc(HalfLength - Corner, HalfWidth - Corner, 0f);
            Add(0f, HalfWidth);
            Arc(-(HalfLength - Corner), HalfWidth - Corner, 90f);
            for (int k = 6; k >= 0; k--) Add(-HalfLength, Beside + Taper * k / 6f);
            return p.ToArray();
        }

        // into the pitch, so long that a line moved by it keeps its distance
        static Vector2[] MakeInward(Vector2[] p)
        {
            var n = new Vector2[p.Length];
            Vector2 Left(int i)
            {
                var d = (p[i + 1] - p[i]).normalized;
                return new Vector2(-d.y, d.x);
            }
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 a = Left(Mathf.Max(0, i - 1)), b = Left(Mathf.Min(p.Length - 2, i));
                n[i] = (a + b) / (1f + Vector2.Dot(a, b));
            }
            return n;
        }

        static float BendAt(Vector2 p)
        {
            if (Mathf.Abs(Mathf.Abs(p.x) - HalfLength) > 1e-3f || p.y > HalfWidth - Corner + 1e-3f) return Bend;
            float t = Mathf.Clamp01((p.y - Beside) / Taper);
            return Mathf.Lerp(BendAtGoal, Bend, t * t * (3f - 2f * t));
        }

        /// <summary>The wall's line at <paramref name="outward"/> metres outside its inner face; <paramref name="side"/> 1 or -1: which half (turned half round).</summary>
        public static Vector3[] WallLine(int side, float outward, float y) => Half.Select((p, i) => Turn(side, p - Inward[i] * outward, y)).ToArray();

        static Vector3 Turn(int side, Vector2 p, float y) => new(p.x * side, y, p.y * side);

        // ---------- a mesh with its own normals ----------

        sealed class Sheet
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<Vector2> uvs = new();
            readonly List<int>[] parts;
            public Sheet(int parts) => this.parts = Enumerable.Range(0, parts).Select(_ => new List<int>()).ToArray();

            public void Face(int part, Vector3 towards, params (Vector3 at, Vector3 normal, Vector2 uv)[] p)
            {
                int from = vertices.Count;
                foreach (var (at, normal, uv) in p)
                {
                    vertices.Add(at);
                    normals.Add(normal);
                    uvs.Add(uv);
                }
                for (int i = 1; i < p.Length - 1; i++)
                {
                    int b = i, c = i + 1;
                    var cross = Vector3.Cross(p[b].at - p[0].at, p[c].at - p[0].at);
                    if (cross.sqrMagnitude < 1e-10f) continue;
                    if (Vector3.Dot(cross, towards) < 0f) (b, c) = (c, b);
                    parts[part].AddRange(new[] { from, from + b, from + c });
                }
            }

            public void Flat(int part, Vector3 normal, params Vector3[] p) => Face(part, normal, p.Select(v => (v, normal, new Vector2(v.x + v.z, v.y))).ToArray());

            public Mesh Loose(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++) mesh.SetTriangles(parts[i], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // ---------- the pitch ----------

        /// <summary>All of it under <paramref name="root"/>: floor, ramps, walls, goals, the cage nobody sees; the starts are returned (world).</summary>
        public static void Build(Transform root, Look look)
        {
            var floor = DriveSurfaceRegistry.Instance.Find(look.ground);
            var edge = DriveSurfaceRegistry.Instance.Find(look.edge);
            if (!floor || !edge) Debug.LogError($"[PitchKit] No ground called {look.ground} or {look.edge}.");
            Floor(root, look, floor);
            Ramps(root, look, edge);
            Goals(root, look, floor, edge);
            Glass(root, look);
            Cage(root);
            // every pitch holds a car alike; what differs is its sound, its dust and its marks
            var scene = new GameObject("Grounds").AddComponent<DriveSurfaceScene>();
            scene.transform.SetParent(root, false);
            var strength = new SerializedObject(scene);
            strength.FindProperty("physicsStrength").floatValue = 0f;
            strength.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Ground(Transform root, string name, Mesh mesh, DriveSurface surface, params Material[] materials)
        {
            var go = Show(root, name, mesh, true, materials);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (surface) DriveSurfaceTag.Set(go, surface);
            return go;
        }

        static void Floor(Transform root, Look look, DriveSurface surface)
        {
            var sheet = new Sheet(1);
            (Vector3, Vector3, Vector2) P(float x, float z) => (new Vector3(x, 0f, z), Vector3.up, new Vector2(0.5f + x / FloorHalf.x * 0.5f, 0.5f + z / FloorHalf.y * 0.5f));
            var foot = Half.Select((p, i) => p + Inward[i] * BendAt(p)).ToArray();
            for (int i = 0; i < foot.Length - 1; i++)
                sheet.Face(0, Vector3.up, P(foot[i].x, -foot[i].y), P(foot[i].x, foot[i].y), P(foot[i + 1].x, foot[i + 1].y), P(foot[i + 1].x, -foot[i + 1].y));
            foreach (int s in new[] { -1, 1 })
            {
                sheet.Face(0, Vector3.up, P(s * foot[0].x, -Beside), P(s * foot[0].x, Beside), P(s * HalfLength, Beside), P(s * HalfLength, -Beside));
                sheet.Face(0, Vector3.up, P(s * HalfLength, -MouthHalf), P(s * HalfLength, MouthHalf), P(s * (HalfLength + Deep), MouthHalf), P(s * (HalfLength + Deep), -MouthHalf));
            }
            Ground(root, "Pitch", Keep(sheet.Loose("Pitch"), look.assets), surface, look.floor);
            if (look.lines) Show(root, "Pitch lines", Keep(Lines().Loose("PitchLines"), look.assets), false, look.lines);
        }

        static Cells Lines()
        {
            const float y = 0.014f;
            var paint = new Cells();
            void Bar(float x0, float x1, float z0, float z1) => paint.Rect(White, y, Mathf.Min(x0, x1), Mathf.Max(x0, x1), Mathf.Min(z0, z1), Mathf.Max(z0, z1));
            void Ring(float cx, float r, Func<float, bool> keep)
            {
                const int n = 96;
                for (int i = 0; i < n; i++)
                {
                    Vector2 D(int k) => new(Mathf.Cos(k * Mathf.PI * 2f / n), Mathf.Sin(k * Mathf.PI * 2f / n));
                    if (!keep(cx + r * D(i).x) || !keep(cx + r * D(i + 1).x)) continue;
                    Vector2 c = new(cx, 0f);
                    paint.Flat(White, y, c + D(i) * (r - Line * 0.5f), c + D(i) * (r + Line * 0.5f), c + D(i + 1) * (r + Line * 0.5f), c + D(i + 1) * (r - Line * 0.5f));
                }
            }
            void Dot(float x, float r) => paint.Flat(White, y + 0.001f, Enumerable.Range(0, 20).Select(i => new Vector2(x + r * Mathf.Cos(i * Mathf.PI * 0.1f), r * Mathf.Sin(i * Mathf.PI * 0.1f))).ToArray());
            float side = HalfWidth - Bend - 0.3f, h = Line * 0.5f;
            Bar(-h, h, -side, -6f - h);
            Bar(-h, h, -6f + h, 6f - h);
            Bar(-h, h, 6f + h, side);
            Ring(0f, 6f, _ => true);
            Dot(0f, 0.5f);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (var (deep, wide) in new[] { (13f, 13f), (5f, 9.5f) })
                {
                    float x = HalfLength - deep;
                    Bar(s * (x - h), s * (x + h), -wide - h, wide + h);
                    foreach (int k in new[] { -1, 1 }) Bar(s * (x + h), s * (HalfLength - BendAt(new Vector2(HalfLength, wide)) - 0.05f), k * wide - h, k * wide + h);
                }
                Bar(s * (HalfLength - Line), s * HalfLength, -MouthHalf, MouthHalf);
                Dot(s * (HalfLength - 9f), 0.35f);
                Ring(s * (HalfLength - 9f), 6f, x => Mathf.Abs(x) < HalfLength - 13f - h - 0.02f);
            }
            return paint;
        }

        static void Ramps(Transform root, Look look, DriveSurface surface)
        {
            Sheet bend = new(2), wall = new(4);
            foreach (int side in new[] { 1, -1 })
            {
                float along = 0f;
                for (int i = 0; i < Half.Length - 1; i++)
                {
                    float next = along + Vector2.Distance(Half[i], Half[i + 1]);
                    int team = (Half[i].x + Half[i + 1].x) * side < 0f ? 0 : 1;
                    (Vector3 at, Vector3 normal, Vector2 uv) On(int j, float a, int k)
                    {
                        float r = BendAt(Half[j]), turn = Mathf.PI * 0.5f * k / BendSteps;
                        var level = Turn(side, Inward[j].normalized, 0f);
                        return (Turn(side, Half[j] + Inward[j] * (r * (1f - Mathf.Sin(turn))), r * (1f - Mathf.Cos(turn))), (level * Mathf.Sin(turn) + Vector3.up * Mathf.Cos(turn)).normalized,
                            new Vector2(a / RampTile, 1f - (Wall - r + r * (Mathf.PI * 0.5f - turn)) / RampHigh));
                    }
                    var facing = Turn(side, (Inward[i] + Inward[i + 1]).normalized, 0f);
                    for (int k = 0; k < BendSteps; k++)
                        bend.Face(team, facing + Vector3.up, On(i, along, k), On(i + 1, next, k), On(i + 1, next, k + 1), On(i, along, k + 1));

                    (Vector3, Vector3, Vector2) Up(int j, float a) => (Turn(side, Half[j], Wall), Turn(side, Inward[j].normalized, 0f), new Vector2(a / RampTile, 1f));
                    wall.Face(team, facing, On(i, along, BendSteps), On(i + 1, next, BendSteps), Up(i + 1, next), Up(i, along));
                    Vector3 a0 = Turn(side, Half[i], Wall), b0 = Turn(side, Half[i + 1], Wall), a1 = Turn(side, Half[i] - Inward[i], Wall), b1 = Turn(side, Half[i + 1] - Inward[i + 1], Wall);
                    wall.Flat(2, Vector3.up, a0, b0, b1, a1);
                    Vector3 down = Vector3.up * (Under - Wall);
                    wall.Flat(3, -facing, a1, b1, b1 + down, a1 + down);
                    along = next;
                }
                // the bend's cut ends by the goal posts
                foreach (int i in new[] { 0, Half.Length - 1 })
                {
                    float r = BendAt(Half[i]);
                    Vector3 Rim(int k) => Turn(side, Half[i] + Inward[i] * (r * (1f - Mathf.Sin(Mathf.PI * 0.5f * k / BendSteps))), r * (1f - Mathf.Cos(Mathf.PI * 0.5f * k / BendSteps)));
                    for (int k = 0; k < BendSteps; k++) wall.Flat(Half[i].x * side < 0f ? 0 : 1, Turn(side, Vector2.down, 0f), Turn(side, Half[i], 0f), Rim(k), Rim(k + 1));
                }
            }
            Ground(root, "Ramp", Keep(bend.Loose("Ramp"), look.assets), surface, look.rampRed, look.rampBlue);
            Ground(root, "Walls", Keep(wall.Loose("Walls"), look.assets), surface, look.rampRed, look.rampBlue, Plain("Coping", look.coping), Plain("Outside", look.outside));
        }

        /// <summary>Painted concrete in one colour, the maps' own.</summary>
        public static Material Plain(string name, Color32 colour) => Painted("M_Pitch_" + name + "_" + ColorUtility.ToHtmlStringRGB(colour), colour, null, 8f, 0.7f, 0.3f);

        public static Material Painted(string name, Color colour, Texture2D picture, float ground, float amount, float drift)
        {
            string path = $"Assets/_Game/PitchGen/Kit/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("CarParty/Map Painted")), path);
            m.SetColor("_BaseColor", colour);
            m.SetTexture("_BaseMap", picture);
            m.SetFloat("_Smoothness", 0.3f);
            m.SetFloat("_DetailStrength", 0f);
            m.SetFloat("_Ground", ground);
            m.SetFloat("_GroundAmount", amount);
            m.SetFloat("_GroundDrift", drift);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Floor(string name, string shader, string set, Texture2D picture)
        {
            string path = $"Assets/_Game/PitchGen/Kit/{name}.mat", from = $"Assets/_Game/Art/Surfaces/{set}/{set}";
            var found = Shader.Find(shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(found), path);
            m.shader = found;
            m.SetTexture("_BaseMap", picture);
            m.SetTexture("_SetColour", AssetDatabase.LoadAssetAtPath<Texture2D>(from + "_BaseColor.png"));
            m.SetTexture("_SetNormal", AssetDatabase.LoadAssetAtPath<Texture2D>(from + "_Normal.png"));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A soft floor (CarParty/Pitch Ground): mown turf, or sand with the wind's ripples on it; both take ruts.</summary>
        public static Material Soft(string name, Texture2D picture, bool sand)
        {
            var m = Floor(name, "CarParty/Pitch Ground", sand ? "Sand" : "GrassPitch", picture);
            m.SetFloat("_Sand", sand ? 1f : 0f);
            m.SetFloat("_SetTile", sand ? 3f : 4f);
            m.SetFloat("_Deep", sand ? 0.05f : 0.035f);
            // the set's own average (ArtSource of it is flat in tone), so it only shades the picture
            m.SetColor("_SetMean", sand ? new Color32(210, 188, 144, 255) : new Color32(83, 141, 64, 255));
            return m;
        }

        /// <summary>Clear ice over deep water, fish going by under it (CarParty/Pitch Ice).</summary>
        public static Material ClearIce(string name, Texture2D frost)
        {
            var m = Floor(name, "CarParty/Pitch Ice", "Ice", frost);
            m.SetVector("_Middle", CarParty.EditorTools.PrototypeBuilder.PitchCentre);
            return m;
        }

        // ---------- goals ----------

        static void Goals(Transform root, Look look, DriveSurface floor, DriveSurface edge)
        {
            var solid = new GameObject("Goals").transform;
            solid.SetParent(root, false);
            var s = new Shape();
            var net = new Sheet(1);
            var metal = DriveSurfaceRegistry.Instance.Find("Metal");
            foreach (int k in new[] { -1, 1 })
            {
                Color32 team = k < 0 ? look.red : look.blue;
                Color32 dark = Color32.Lerp(team, new Color32(14, 16, 24, 255), 0.3f), lamp = team;
                float X(float x) => k * (HalfLength + x);
                void Box(float x0, float x1, float y0, float y1, float z0, float z1, Color32 c, float smooth, float lit = 0f) =>
                    s.Box(new Vector3(X((x0 + x1) * 0.5f), (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(Mathf.Abs(x1 - x0), y1 - y0, z1 - z0), c, null, smooth, lit);
                foreach (int z in new[] { -1, 1 })
                {
                    float a = Mathf.Min(z * MouthHalf, z * Beside), b = Mathf.Max(z * MouthHalf, z * Beside);
                    // post, side, and a lit strip up the post's face
                    Box(-Post, 0f, Under, MouthHigh + Post, a, b, look.coping, 0.45f);
                    Box(0f, Deep + Post, Under, MouthHigh + Post, a, b, dark, 0.3f);
                    Box(-Post - 0.03f, -Post + 0.02f, 0.5f, MouthHigh + 0.3f, z * (MouthHalf + Post * 0.5f) - 0.17f, z * (MouthHalf + Post * 0.5f) + 0.17f, lamp, 0.4f, 2f);
                    Solid(solid, "Goal side", new Vector3(X((Deep) * 0.5f), (MouthHigh + Post + Under) * 0.5f, z * (MouthHalf + Post * 0.5f)), new Vector3(Deep + Post * 2f, MouthHigh + Post - Under, Post), metal);
                }
                Box(-Post, 0f, MouthHigh, MouthHigh + Post, -MouthHalf, MouthHalf, look.coping, 0.45f);
                Box(-Post - 0.03f, -Post + 0.02f, MouthHigh + 0.13f, MouthHigh + 0.47f, -MouthHalf - Post * 0.5f - 0.17f, MouthHalf + Post * 0.5f + 0.17f, lamp, 0.4f, 2f);
                Box(0f, Deep + Post, MouthHigh, MouthHigh + Post, -MouthHalf, MouthHalf, dark, 0.3f);
                Box(Deep, Deep + Post, Under, MouthHigh, -MouthHalf, MouthHalf, dark, 0.3f);
                // a low glow at the foot of the back wall: the goal is seen lit from the far end
                Box(Deep - 0.14f, Deep, 0.02f, 0.26f, -MouthHalf, MouthHalf, lamp, 0.4f, 2.2f);
                Solid(solid, "Goal top", new Vector3(X(Deep * 0.5f), MouthHigh + Post * 0.5f, 0f), new Vector3(Deep + Post * 2f, Post, MouthHalf * 2f), metal);
                Solid(solid, "Goal back", new Vector3(X(Deep + Post * 0.5f), (MouthHigh + Under) * 0.5f, 0f), new Vector3(Post, MouthHigh - Under, MouthHalf * 2f), metal);

                // the net stands a hand inside
                const float o = 0.12f;
                void Panel(Vector3 at, Vector3 u, Vector3 v, Vector3 to) => net.Face(0, to, (at, to, Vector2.zero), (at + u, to, new Vector2(u.magnitude, 0f)), (at + u + v, to, new Vector2(u.magnitude, v.magnitude)), (at + v, to, new Vector2(0f, v.magnitude)));
                Vector3 up = Vector3.up * (MouthHigh - o), back = Vector3.right * (k * (Deep - o)), across = Vector3.forward * (2f * (MouthHalf - o));
                Panel(new Vector3(X(Deep - o), 0f, -MouthHalf + o), across, up, Vector3.left * k);
                Panel(new Vector3(X(0f), 0f, MouthHalf - o), back, up, Vector3.back);
                Panel(new Vector3(X(0f), 0f, -MouthHalf + o), back, up, Vector3.forward);
                Panel(new Vector3(X(0f), MouthHigh - o, -MouthHalf + o), back, across, Vector3.down);
            }
            Show(root, "Goal frames", Keep(s.Loose("GoalFrames"), look.assets), true, TrackGen.EditorTools.CoatBaker.Coat(true));
            if (look.net) Show(root, "Goal nets", Keep(net.Loose("GoalNets"), look.assets), false, look.net);
        }

        // a clear pane over the wall between stout posts: shows where the ball comes back
        static void Glass(Transform root, Look look)
        {
            if (!look.glass) return;
            const float behind = 0.14f, every = 4f;
            float high = look.glassHigh;
            var pane = new Sheet(1);
            var s = new Shape();
            foreach (int side in new[] { 1, -1 })
            {
                var line = WallLine(side, behind, Wall);
                float along = 0f, next = every * 0.5f;
                for (int i = 0; i < line.Length - 1; i++)
                {
                    Vector3 a = line[i], b = line[i + 1], up = Vector3.up * high;
                    float length = Vector3.Distance(a, b);
                    var turn = Quaternion.LookRotation(b - a);
                    Vector3 to = turn * Vector3.left;
                    pane.Face(0, to, (a, to, new Vector2(along, 0f)), (b, to, new Vector2(along + length, 0f)), (b + up, to, new Vector2(along + length, high)), (a + up, to, new Vector2(along, high)));
                    s.Box((a + b) * 0.5f + up + Vector3.up * 0.05f, new Vector3(0.16f, 0.12f, length + 0.03f), look.steel, turn, 0.4f);
                    s.Box((a + b) * 0.5f + Vector3.up * 0.05f, new Vector3(0.2f, 0.12f, length + 0.03f), look.steel, turn, 0.4f);
                    for (; next <= along + length; next += every)
                    {
                        var at = Vector3.Lerp(a, b, (next - along) / length) + turn * Vector3.right * 0.1f;
                        s.Box(at + up * 0.5f, new Vector3(0.18f, high, 0.18f), look.steel, turn, 0.4f);
                    }
                    along += length;
                }
            }
            Show(root, "Glass", Keep(pane.Loose("Glass"), look.assets), false, look.glass);
            Show(root, "Glass frames", Keep(s.Loose("GlassFrames"), look.assets), false, TrackGen.EditorTools.CoatBaker.Coat());
        }

        // what keeps the ball in over the walls, over the goals and overhead: not seen
        static void Cage(Transform root)
        {
            var cage = new Sheet(1);
            foreach (int side in new[] { 1, -1 })
            {
                Vector3[] inner = WallLine(side, 0f, Wall), outer = WallLine(side, 1f, Wall);
                Vector3 up = Vector3.up * (Lid - Wall);
                for (int i = 0; i < inner.Length - 1; i++)
                {
                    var facing = Turn(side, (Inward[i] + Inward[i + 1]).normalized, 0f);
                    cage.Flat(0, facing, inner[i], inner[i + 1], inner[i + 1] + up, inner[i] + up);
                    cage.Flat(0, -facing, outer[i], outer[i + 1], outer[i + 1] + up, outer[i] + up);
                }
            }
            var go = new GameObject("Cage");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = Keep(cage.Loose("Cage"), AssetDatabase.GetAssetPath(root.Find("Pitch").GetComponent<MeshFilter>().sharedMesh));
            foreach (int k in new[] { -1, 1 }) Solid(root, "Cage over goal", new Vector3(k * (HalfLength + 0.5f), (MouthHigh + Lid) * 0.5f, 0f), new Vector3(1f, Lid - MouthHigh, Beside * 2f), null);
            Solid(root, "Cage lid", new Vector3(0f, Lid + 0.5f, 0f), new Vector3(2f * (HalfLength + Deep + 1.5f), 1f, 2f * (HalfWidth + 1.5f)), null);
        }

        // ---------- pictures ----------

        /// <summary>A picture drawn pixel by pixel (0..1 across and up) and kept as a file.</summary>
        public static Texture2D Picture(string path, int wide, int high, bool repeat, Func<float, float, Color> at)
        {
            var pixels = new Color[wide * high];
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++) pixels[y * wide + x] = at((x + 0.5f) / wide, (y + 0.5f) / high);
            var t = new Texture2D(wide, high, TextureFormat.RGB24, false);
            t.SetPixels(pixels);
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            (importer.wrapMode, importer.anisoLevel, importer.maxTextureSize, importer.textureCompression) = (repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, 8, 2048, TextureImporterCompression.CompressedHQ);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Noise(float x, float y) => Mathf.PerlinNoise(x + 71.3f, y + 37.9f);
        static float Soft(float x) => Mathf.SmoothStep(0f, 1f, x);

        /// <summary>Mown grass in bands across the pitch, thin where goalkeepers and kick-offs wear it.</summary>
        public static Texture2D Turf(string path, Color light, Color dark, Color worn, float band = 5.125f) => Picture(path, 2048, 1280, false, (u, v) =>
        {
            float x = (u - 0.5f) * 2f * FloorHalf.x, z = (v - 0.5f) * 2f * FloorHalf.y;
            float at = Mathf.Repeat(x / band, 2f), edge = 0.05f; // a mower's edge is a hand wide
            float stripe = Soft(Mathf.Clamp01(at / edge)) - Soft(Mathf.Clamp01((at - 1f) / edge));
            var c = Color.Lerp(dark, light, stripe);
            c *= 0.95f + 0.1f * Noise(x * 0.11f, z * 0.11f);
            float Patch(float cx, float rx, float rz) => Mathf.Clamp01(1.25f - new Vector2((x - cx) / rx, z / rz).magnitude);
            float bare = Mathf.Max(Mathf.Max(Patch(-HalfLength + 1f, 5f, 6.5f), Patch(HalfLength - 1f, 5f, 6.5f)), Patch(0f, 3.2f, 3.2f) * 0.8f);
            bare = Mathf.Clamp01(bare * 1.3f * (0.35f + 0.9f * Noise(x * 0.7f, z * 0.7f)) - 0.12f) * 0.6f;
            return Color.Lerp(c, worn, bare);
        });

        /// <summary>A ramp's painted panels: two tones in broad chevrons, joints between panels, rubbed where tyres climb, a pale line along its top.</summary>
        public static Texture2D Ramp(string path, Color team, Color stripe) => Picture(path, 1024, 512, true, (u, v) =>
        {
            float x = u * RampTile, y = v * RampHigh;
            // wraps: two chevrons to a tile, pointing up the wall
            float peak = Mathf.Abs(Mathf.Repeat(x / 4f, 1f) - 0.5f) * 2f;
            float w = Mathf.Repeat(y + peak * 1.5f, 2.2f);
            float tone = Soft(Mathf.Clamp01(w / 0.05f)) - Soft(Mathf.Clamp01((w - 1.1f) / 0.05f));
            var c = Color.Lerp(team, team * 0.8f, tone);
            float joint = Mathf.Min(Mathf.Repeat(x, 4f), 4f - Mathf.Repeat(x, 4f));
            c *= Mathf.Lerp(0.66f, 1f, Mathf.Clamp01((joint - 0.02f) / 0.03f));
            float rub = Mathf.Clamp01(1f - y / 1.5f) * Noise(Mathf.Abs(x - 4f) * 1.1f, y * 2.6f);
            c = Color.Lerp(c, new Color(0.2f, 0.2f, 0.22f), rub * 0.34f);
            float line = Mathf.Min(y - (RampHigh - 0.62f), RampHigh - 0.24f - y);
            c = Color.Lerp(c, stripe, Mathf.Clamp01(line / 0.02f));
            c.a = 1f;
            return c;
        });

        // a number of its own for every cell
        static float Dice(float a, float b) => Mathf.Repeat(Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.547f, 1f);

        static float Box(float x, float z, float x0, float x1, float z0, float z1, float soft) => Mathf.Clamp01(Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z)) / soft);

        /// <summary>Raked beach sand, trodden and a little damp before the goals and where the kick-offs are.</summary>
        public static Texture2D Sand(string path, Color dry, Color shade, Color damp) => Picture(path, 2048, 1280, false, (u, v) =>
        {
            float x = (u - 0.5f) * 2f * FloorHalf.x, z = (v - 0.5f) * 2f * FloorHalf.y;
            var c = Color.Lerp(shade, dry, 0.35f + 0.65f * Noise(x * 0.09f, z * 0.13f));
            // the rake's furrows, wandering a little, gone where it is trodden
            float tread = Noise(x * 0.45f, z * 0.45f);
            float rake = Mathf.Sin((z + Noise(x * 0.12f, z * 0.05f) * 1.4f) * Mathf.PI * 2f / 0.55f);
            c *= 1f + 0.035f * rake * Mathf.Clamp01(1.5f - tread * 2f);
            float Patch(float cx, float rx, float rz) => Mathf.Clamp01(1.3f - new Vector2((x - cx) / rx, z / rz).magnitude);
            float foot = Mathf.Max(Mathf.Max(Patch(-HalfLength, 9f, 9f), Patch(HalfLength, 9f, 9f)), Patch(0f, 5f, 5f) * 0.7f);
            return Color.Lerp(c, damp, Mathf.Clamp01(foot * (0.3f + 0.9f * Noise(x * 0.6f, z * 0.6f))) * 0.5f);
        });

        /// <summary>Clear ice under a skin of frost: cracks that run and branch, scored by blades, whiter where it is swept to the sides.</summary>
        public static Texture2D Rink(string path, Color frost, Color deep, Color crack) => Picture(path, 2048, 1280, false, (u, v) =>
        {
            float x = (u - 0.5f) * 2f * FloorHalf.x, z = (v - 0.5f) * 2f * FloorHalf.y;
            float swept = Soft(Mathf.Clamp01((Mathf.Max(Mathf.Abs(z) - 17f, Mathf.Abs(x) - 31f) + 4f * Noise(x * 0.2f, z * 0.2f)) / 8f));
            float look = Mathf.Clamp01((Noise(x * 0.075f, z * 0.095f) - 0.38f) * 2.4f) * (1f - 0.75f * swept);
            var c = Color.Lerp(frost, deep, look);
            float bx = x + 2.2f * Noise(x * 0.31f, z * 0.31f), bz = z + 2.2f * Noise(x * 0.31f + 40f, z * 0.31f);
            float run = Mathf.Abs(Noise(bx * 0.085f, bz * 0.085f) - 0.5f), twig = Mathf.Abs(Noise(bx * 0.24f + 9f, bz * 0.24f) - 0.5f);
            c = Color.Lerp(c, crack, Mathf.Clamp01(1f - run / 0.0035f) * 0.7f);
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - twig / 0.006f) * 0.4f * (0.3f + look));
            // blades' long curves
            float score = Mathf.Abs(Mathf.Repeat(new Vector2(x + 70f, z - 55f).magnitude * 0.8f + 3f * Noise(x * 0.05f, z * 0.05f), 1f) - 0.5f);
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - score / 0.03f) * 0.35f * Mathf.Clamp01(Noise(x * 0.16f + 5f, z * 0.16f) * 2.6f - 1.1f));
            c.a = 1f;
            return c;
        });

        /// <summary>A street court: old asphalt with its boxes and middle painted, the paint rubbed off where cars turn, two trenches filled again.</summary>
        public static Texture2D Court(string path, Color ground, Color box, Color area, Color ring) => Picture(path, 2048, 1280, false, (u, v) =>
        {
            float x = (u - 0.5f) * 2f * FloorHalf.x, z = (v - 0.5f) * 2f * FloorHalf.y, far = Mathf.Abs(x);
            var c = ground * (0.92f + 0.16f * Noise(x * 0.13f, z * 0.13f));
            foreach (var (x0, z0, x1, z1) in new[] { (-19.4f, -26f, -18.2f, 9.6f), (12.2f, 3.1f, 21.6f, 4.3f) }) c = Color.Lerp(c, ground * 0.9f, Box(x, z, x0, x1, z0, z1, 0.05f));
            float worn = Mathf.Clamp01((Noise(x * 0.8f, z * 0.8f) * 0.6f + Noise(x * 3.1f, z * 3.1f) * 0.4f - 0.3f) * 5f) * 0.25f + 0.7f;
            c = Color.Lerp(c, box, Box(far, z, HalfLength - 13f, 60f, -13f, 13f, 0.04f) * worn);
            c = Color.Lerp(c, area, Box(far, z, HalfLength - 5f, 60f, -9.5f, 9.5f, 0.04f) * worn);
            c = Color.Lerp(c, ring, Mathf.Clamp01((6f - new Vector2(x, z).magnitude) / 0.04f) * worn);
            c.a = 1f;
            return c;
        });

        /// <summary>Upright boards nailed side by side: a wave in two tones of the team's colour, a pale plank along the top.</summary>
        public static Texture2D Planks(string path, Color team, Color stripe) => Picture(path, 1024, 512, true, (u, v) =>
        {
            float x = u * RampTile, y = v * RampHigh;
            const float board = 0.4f;
            int k = Mathf.FloorToInt(x / board);
            float at = Mathf.Repeat(x, board), wave = y - 1.9f - 0.5f * Mathf.Sin(x * Mathf.PI * 0.5f);
            var c = Color.Lerp(team * 0.78f, team, Soft(Mathf.Clamp01(wave / 0.04f)));
            c = Color.Lerp(c, stripe, Mathf.Clamp01(Mathf.Min(wave + 0.1f, 0.1f - wave) / 0.03f) * 0.85f);
            if (y > RampHigh - 0.62f) c = stripe;
            c *= 0.9f + 0.16f * Dice(k, 3f);
            // the grain runs up the board
            c *= 0.95f + 0.1f * Noise(at * 26f + k * 7.3f, y * 1.1f + k);
            float gap = Mathf.Min(at, board - at);
            c *= Mathf.Lerp(0.42f, 1f, Mathf.Clamp01((gap - 0.006f) / 0.014f));
            foreach (float nail in new[] { 1.5f, 3.4f }) c *= Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((new Vector2(Mathf.Abs(at - board * 0.5f) - 0.1f, y - nail).magnitude - 0.014f) / 0.01f));
            c.a = 1f;
            return c;
        });

        /// <summary>A painted street wall: rising suns and wedges in the team's tones on old concrete, chipped low down.</summary>
        public static Texture2D Mural(string path, Color team, Color pale, Color bare) => Picture(path, 1024, 512, true, (u, v) =>
        {
            float x = u * RampTile, y = v * RampHigh, half = RampTile * 0.5f;
            var tones = new[] { team, team * 0.62f, Color.Lerp(team, pale, 0.4f), team * 0.82f };
            // a sun every half tile, wedges between them
            float mid = Mathf.Abs(Mathf.Repeat(x + half * 0.5f, half) - half * 0.5f), r = new Vector2(mid, y - 0.2f).magnitude;
            float Edge(float from) => Mathf.Clamp01((from - r) / 0.02f);
            var c = Color.Lerp(tones[1], tones[0], Mathf.Clamp01((y - mid * 1.7f) / 0.02f));
            c = Color.Lerp(c, tones[3], Edge(1.95f));
            c = Color.Lerp(c, pale, Edge(1.55f));
            c = Color.Lerp(c, tones[2], Edge(1.4f));
            c = Color.Lerp(c, tones[1], Edge(0.8f));
            if (y > RampHigh - 0.5f) c = pale;
            c *= 0.94f + 0.12f * Noise(Mathf.Abs(x - half) * 0.6f, y * 0.8f);
            float chip = Noise(Mathf.Abs(x - half) * 2.7f, y * 2.7f) * 0.65f + Noise(Mathf.Abs(x - half) * 9f, y * 9f) * 0.35f + Mathf.Clamp01(1f - y / 2.4f) * 0.17f;
            c = Color.Lerp(c, bare, Mathf.Clamp01((chip - 0.72f) / 0.02f) * 0.85f);
            c.a = 1f;
            return c;
        });

        /// <summary>A rink's boards: panels two metres wide in the team's colour, white over them, a yellow strip at the foot of the bend.</summary>
        public static Texture2D RinkBoards(string path, Color team, Color white, Color strip) => Picture(path, 1024, 512, true, (u, v) =>
        {
            float x = u * RampTile, y = v * RampHigh;
            var c = Color.Lerp(team, white, Soft(Mathf.Clamp01((y - 3.05f) / 0.04f)));
            c = Color.Lerp(c, white, Mathf.Clamp01(Mathf.Min(y - 2.62f, 2.8f - y) / 0.02f));
            c = Color.Lerp(c, strip, Mathf.Clamp01((0.3f - y) / 0.03f));
            float joint = Mathf.Min(Mathf.Repeat(x, 2f), 2f - Mathf.Repeat(x, 2f));
            c *= Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((joint - 0.012f) / 0.02f));
            // scuffed low down, frost blown onto the foot
            float rub = Mathf.Clamp01(1f - Mathf.Abs(y - 1.1f) / 1.1f) * Noise(Mathf.Abs(x - 4f) * 1.4f, y * 4f);
            c = Color.Lerp(c, white * 0.8f, Mathf.Clamp01(rub * 2f - 0.75f) * 0.35f);
            c.a = 1f;
            return c;
        });

        /// <summary>The kit's clear pane and its goal net, for every map alike.</summary>
        public static Material ClearPane()
        {
            const string path = "Assets/_Game/PitchGen/Kit/M_Pitch_Glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.75f, 0.88f, 0.95f, 0.08f));
            m.SetFloat("_Smoothness", 0.8f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Chain link for a fence round the pitch, thick enough to be seen from the middle.</summary>
        public static Material ChainLink()
        {
            const string path = "Assets/_Game/PitchGen/Kit/M_Pitch_ChainLink.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Net()), path);
            m.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.7f, 1f));
            m.SetFloat("_Cell", 0.24f);
            m.SetFloat("_Wire", 0.012f);
            m.SetFloat("_Veil", 0.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Net()
        {
            const string path = "Assets/_Game/PitchGen/Kit/M_Pitch_Net.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/TrackKit/Materials/M_Kit_Fence.mat")), path);
            m.SetColor("_BaseColor", new Color(0.96f, 0.96f, 0.94f, 1f));
            m.SetFloat("_Cell", 0.4f);
            m.SetFloat("_Wire", 0.03f);
            m.SetFloat("_CableEvery", 0f);
            m.SetFloat("_Veil", 0.9f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
