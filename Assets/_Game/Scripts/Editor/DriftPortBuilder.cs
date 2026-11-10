using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Builds Map_Drift_Port around the drift course (<see cref="DriftPortTrack"/>): the course a raised road round a
    /// harbour - tarmac, kerbs on the inside of the bends, a concrete barrier either side all the way (painted red and
    /// white through the bends), its outside a quay wall down into the sea, which runs out to the horizon. Inside is the
    /// harbour, land right to the course: the start's grandstands and arch, the short lanes between the right angles
    /// walled with containers and their junctions barred off (the old port's), gantry cranes over the lanes, container
    /// yards, loading bays where a forklift loads a truck over and over (<see cref="CarParty.Fx.PortBay"/>), stands in
    /// the hairpin; out at sea a cargo ship and a lighthouse. Everything comes from the same line the mode scores on,
    /// so the two always agree.
    /// <para>
    /// Kept up by the project's upkeep (PrototypeBuilder.Auto): the scene's root is named after the course and this
    /// builder (<see cref="Stamp"/>); when either changes, the map is built again by itself.
    /// </para>
    /// </summary>
    public static class DriftPortBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Maps/Map_Drift_Port.unity";
        const string Art = "Assets/_Game/Art/Drift";
        const string Folder = Art + "/PortGenerated";
        const string MeshesPath = Folder + "/DriftPortMeshes.asset";
        const string RootPrefix = "Drift Port #";
        /// <summary>Raise when the builder makes the map differently: the map is built again.</summary>
        const int Version = 7;
        static readonly Vector3 DefaultCenter = new(-1400f, 300f, -2600f);

        // The causeway across, metres out from the middle line.
        const float BarrierIn = 9f, BarrierHeight = 1.1f, ApronOut = 11.2f, Edge = 11.6f, CopingTop = 0.14f;
        const float Half = DriftPortTrack.Width * 0.5f;
        const float WaterLevel = -1.4f, WallBottom = -4.5f;
        // The barrier's section (out from its foot on the course side, up): a jersey wall.
        static readonly Vector2[] BarrierProfile =
            { new(0f, 0f), new(0.06f, 0.08f), new(0.2f, 0.32f), new(0.26f, BarrierHeight), new(0.54f, BarrierHeight), new(0.6f, 0.32f), new(0.74f, 0.08f), new(0.8f, 0f) };

        // The land is the inside of the course - and any bay of sea the course wraps round, closed off by a quay wall
        // across its mouth (the hairpin's notch, the basin the right angles step round) - a little below the causeway,
        // whose inner quay wall is a kerb there. The sea is everything outside. A lighthouse out on its own rock.
        const float LandTop = -0.15f;
        static readonly Vector2 Lighthouse = new(250f, 40f);
        const float LighthouseIsle = 9f;

        // The sea's waving part (the rest, out to the horizon, is flat).
        static readonly Rect SeaNear = Rect.MinMaxRect(-340f, -280f, 360f, 300f);
        const float SeaCell = 5f, SeaFar = 2400f;

        public static string Stamp => Hash128.Compute(DriftPortTrack.Signature + "|v" + Version).ToString().Substring(0, 10);

        /// <summary>The scene was built for another course or by another builder.</summary>
        public static bool OutOfDate()
        {
            if (!File.Exists(ScenePath)) return false;
            return !File.ReadAllText(ScenePath).Contains("m_Name: " + RootPrefix + Stamp);
        }

        /// <summary>The upkeep: built again if out of date, the scenes open before put back after.</summary>
        public static void BuildIfOutOfDate()
        {
            if (!OutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Build();
                Debug.Log("[CarParty] Map_Drift_Port built again around the drift course.");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Drift/Rebuild Port Map", priority = 40)]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Vector3 center = DefaultCenter;
            Transform sun = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "MapLinks") continue;
                if (go.name.StartsWith("Drift Port")) center = go.transform.position;
                // The sun stays as it was set up.
                var light = go.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.type == LightType.Directional);
                if (light && !sun)
                {
                    sun = light.transform;
                    sun.SetParent(null, true);
                }
                Object.DestroyImmediate(go);
            }

            var root = new GameObject(RootPrefix + Stamp).transform;
            root.position = center;
            if (!sun)
            {
                sun = new GameObject("Sun").transform;
                var light = sun.gameObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = new Color(1f, 0.95f, 0.86f);
                light.intensity = 1.6f;
                light.shadows = LightShadows.Soft;
                sun.rotation = Quaternion.Euler(42f, -38f, 0f);
            }
            sun.name = "Sun";
            sun.SetParent(root, true);

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Art, "PortGenerated");
            AssetDatabase.DeleteAsset(MeshesPath);
            var kit = new Kit();
            var track = new Track(DriftPortTrack.Line(3f));

            var ground = new Ground(track);

            Causeway(root, track, kit);
            Barriers(root, track, kit);
            Markings(root, track, kit);
            Land(root, ground, kit);
            Sea(root, track, ground, kit);
            var plan = PlanInfield(track, ground);
            InfieldGround(root, plan, kit);
            Yards(root, kit, plan);
            Bays(root, plan, kit);
            Dress(root, track, ground, plan);
            Life(root, plan, ground, kit);
            NightLights(root, track, kit);
            Sound(root, track, ground);
            kit.Save();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ================= The course =================

        /// <summary>The middle line in the map's own metres, with which way is right and how far along each sample is.</summary>
        internal sealed class Track
        {
            public readonly Vector3[] p, right;
            public readonly float[] along, turn; // turn: degrees over the samples either side, + to the right
            public readonly float length;
            public int Count => p.Length;

            public Track(List<Vector2> line) : this(line.Select(v => new Vector3(v.x, 0f, v.y)).ToList()) { }

            /// <summary>A line that may climb and fall (y its height): right stays level, turns are read on the flat.</summary>
            public Track(List<Vector3> line)
            {
                int n = line.Count;
                p = line.ToArray();
                right = new Vector3[n];
                along = new float[n];
                turn = new float[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 d = p[(i + 1) % n] - p[(i - 1 + n) % n];
                    d.y = 0f;
                    d.Normalize();
                    right[i] = new Vector3(d.z, 0f, -d.x);
                    if (i > 0) along[i] = along[i - 1] + Vector3.Distance(p[i - 1], p[i]);
                }
                length = along[n - 1] + Vector3.Distance(p[n - 1], p[0]);
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Dir(i - 4), b = Dir(i + 4);
                    a.y = 0f;
                    b.y = 0f;
                    turn[i] = Vector3.SignedAngle(a, b, Vector3.up);
                }
            }

            public Vector3 Dir(int i)
            {
                int n = p.Length;
                i = (i % n + n) % n;
                return (p[(i + 1) % n] - p[i]).normalized;
            }

            /// <summary>A point <paramref name="s"/> metres to the right of sample i (left when negative), y up.</summary>
            public Vector3 At(int i, float s, float y = 0f)
            {
                i = (i % p.Length + p.Length) % p.Length;
                return p[i] + right[i] * s + Vector3.up * y;
            }

            public float AlongEnd(int i) => i + 1 >= p.Length ? length : along[i + 1];

            /// <summary>The sample nearest <paramref name="distance"/> metres along.</summary>
            public int SampleAt(float distance)
            {
                distance = Mathf.Repeat(distance, length);
                int best = 0;
                for (int i = 0; i < p.Length; i++)
                    if (Mathf.Abs(along[i] - distance) < Mathf.Abs(along[best] - distance)) best = i;
                return best;
            }

            /// <summary>How far a point (flat) is from the middle line.</summary>
            public float Distance(Vector2 point)
            {
                float best = float.MaxValue;
                int n = p.Length;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = new(p[i].x, p[i].z), b = new(p[(i + 1) % n].x, p[(i + 1) % n].z);
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    best = Mathf.Min(best, (a + ab * t - point).sqrMagnitude);
                }
                return Mathf.Sqrt(best);
            }

            public bool Bend(int i) => Mathf.Abs(turn[i]) > 12f;
        }

        // The tarmac (also what the cars drive on), the aprons behind the barriers, the coping and the quay wall.
        static void Causeway(Transform root, Track t, Kit kit)
        {
            var road = new MeshBuilder();
            Strip(road, t, -BarrierIn, BarrierIn, 0f, 0f, 8f, _ => Vector3.up);
            var apron = new MeshBuilder();
            var coping = new MeshBuilder();
            var wall = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                Strip(apron, t, side * BarrierIn, side * ApronOut, 0f, 0f, 6f, _ => Vector3.up);
                Strip(coping, t, side * ApronOut, side * ApronOut, 0f, CopingTop, 1f, i => -t.right[i] * side);
                Strip(coping, t, side * ApronOut, side * Edge, CopingTop, CopingTop, 1f, _ => Vector3.up);
                Strip(wall, t, side * Edge, side * Edge, CopingTop, WallBottom, 4f, i => t.right[i] * side);
            }
            var roadMesh = kit.Mesh(road, "Road");
            var go = Renderer(root, "Course tarmac", roadMesh, kit.Asphalt, ShadowCastingMode.Off);
            go.AddComponent<MeshCollider>().sharedMesh = roadMesh;
            var apronMesh = kit.Mesh(apron, "Apron");
            Renderer(root, "Aprons", apronMesh, kit.Yard, ShadowCastingMode.Off).AddComponent<MeshCollider>().sharedMesh = apronMesh;
            Renderer(root, "Coping", kit.Mesh(coping, "Coping"), kit.Coping, ShadowCastingMode.Off);
            Renderer(root, "Quay wall", kit.Mesh(wall, "QuayWall"), kit.Wall, ShadowCastingMode.Off);
        }

        // Quads between two lines parallel to the course, s metres out (right +) at height y; uv in metres / tile.
        internal static void Strip(MeshBuilder mb, Track t, float s0, float s1, float y0, float y1, float tile, Func<int, Vector3> facing,
            Func<int, bool> keep = null)
        {
            for (int i = 0; i < t.Count; i++)
            {
                if (keep != null && !keep(i)) continue;
                int j = (i + 1) % t.Count;
                float v0 = t.along[i] / tile, v1 = t.AlongEnd(i) / tile;
                float u0 = (s0 + y0) / tile, u1 = (s1 + y1) / tile;
                mb.Quad(t.At(i, s0, y0), t.At(j, s0, y0), t.At(j, s1, y1), t.At(i, s1, y1),
                    new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), facing(i));
            }
        }

        // A jersey wall either side, red and white on its course side through the bends; one simple collider for both.
        static void Barriers(Transform root, Track t, Kit kit)
        {
            var concrete = new MeshBuilder();
            var red = new MeshBuilder();
            var white = new MeshBuilder();
            var collider = new MeshBuilder();
            int faces = BarrierProfile.Length - 1;
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < t.Count; i++)
                {
                    int j = (i + 1) % t.Count;
                    float v0 = t.along[i] / 2f, v1 = t.AlongEnd(i) / 2f;
                    bool painted = t.Bend(i) || t.Bend(j);
                    for (int k = 0; k < faces; k++)
                    {
                        Vector2 a = BarrierProfile[k], b = BarrierProfile[k + 1];
                        bool courseSide = k < 3;
                        var mb = painted && courseSide ? (i / 2 % 2 == 0 ? red : white) : concrete;
                        Vector3 facing = k < 3 ? -t.right[i] * side + Vector3.up * 0.2f : k == 3 ? Vector3.up : t.right[i] * side;
                        float sa = side * (BarrierIn + a.x), sb = side * (BarrierIn + b.x);
                        mb.Quad(t.At(i, sa, a.y), t.At(j, sa, a.y), t.At(j, sb, b.y), t.At(i, sb, b.y),
                            new Vector2(k * 0.15f, v0), new Vector2(k * 0.15f, v1), new Vector2((k + 1) * 0.15f, v1), new Vector2((k + 1) * 0.15f, v0), facing);
                    }
                }
                float inner = side * BarrierIn, outer = side * (BarrierIn + 0.8f);
                Strip(collider, t, inner, inner, 0f, BarrierHeight + 0.4f, 1f, i => -t.right[i] * side);
                Strip(collider, t, inner, outer, BarrierHeight + 0.4f, BarrierHeight + 0.4f, 1f, _ => Vector3.up);
                Strip(collider, t, outer, outer, BarrierHeight + 0.4f, 0f, 1f, i => t.right[i] * side);
            }
            var parent = Group(root, "Barriers");
            Renderer(parent, "Barrier concrete", kit.Mesh(concrete, "Barrier"), kit.Barrier, ShadowCastingMode.On);
            Renderer(parent, "Barrier red", kit.Mesh(red, "BarrierRed"), kit.Red, ShadowCastingMode.On);
            Renderer(parent, "Barrier white", kit.Mesh(white, "BarrierWhite"), kit.White, ShadowCastingMode.On);
            var walls = new GameObject("Barrier collider");
            walls.transform.SetParent(parent, false);
            walls.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(collider, "BarrierCollider");
        }

        // The edge lines, kerbs on the inside of every bend, the chequered start line and the grid's slots.
        static void Markings(Transform root, Track t, Kit kit)
        {
            var white = new MeshBuilder();
            var red = new MeshBuilder();
            var black = new MeshBuilder();
            foreach (float side in new[] { -1f, 1f })
            {
                Strip(white, t, side * (Half - 0.55f), side * (Half - 0.3f), 0.012f, 0.012f, 1f, _ => Vector3.up);
                for (int i = 0; i < t.Count; i++)
                {
                    // The inside of a right-hand bend is on the right.
                    if (!t.Bend(i) || Mathf.Sign(t.turn[i]) != side) continue;
                    int i0 = i;
                    Strip(i % 2 == 0 ? red : white, t, side * (Half - 0.3f), side * (BarrierIn - 0.05f), 0.02f, 0.02f, 1f, _ => Vector3.up, k => k == i0);
                }
            }

            int start = t.SampleAt(DriftPortTrack.StartDistance);
            Vector3 forward = t.Dir(start), across = t.right[start];
            const int columns = 12;
            float cell = DriftPortTrack.Width / columns;
            for (int c = 0; c < columns; c++)
                for (int row = 0; row < 2; row++)
                {
                    Vector3 corner = t.p[start] + across * (c * cell - Half) + forward * (row * 1.2f) + Vector3.up * 0.022f;
                    Flat((c + row) % 2 == 0 ? white : black, corner, across * cell, forward * 1.2f);
                }
            // The grid (DriftMode.GetSpawnPose): a line before each car's nose.
            for (int slot = 0; slot < 8; slot++)
            {
                int s = t.SampleAt(DriftPortTrack.StartDistance - (6f + slot / 2 * 9f) * 1.44f + 2.8f);
                Vector3 middle = t.p[s] + t.right[s] * ((slot % 2 == 0 ? -1f : 1f) * DriftPortTrack.Width * 0.22f) + Vector3.up * 0.022f;
                Flat(white, middle - t.right[s] * 1.3f, t.right[s] * 2.6f, t.Dir(s) * 0.3f);
            }

            var parent = Group(root, "Markings");
            Renderer(parent, "Lines", kit.Mesh(white, "MarksWhite"), kit.White, ShadowCastingMode.Off);
            Renderer(parent, "Kerbs", kit.Mesh(red, "MarksRed"), kit.Red, ShadowCastingMode.Off);
            Renderer(parent, "Start", kit.Mesh(black, "MarksBlack"), kit.Black, ShadowCastingMode.Off);
        }

        internal static void Flat(MeshBuilder mb, Vector3 corner, Vector3 a, Vector3 b) =>
            mb.Quad(corner, corner + b, corner + a + b, corner + a, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector3.up);

        // ================= Land and sea =================

        /// <summary>
        /// The land: the inside of the course, and each bay of sea it wraps round (found as the deepest stretches of
        /// course whose outsides come back within reach of each other) closed off across its mouth by a quay wall.
        /// </summary>
        sealed class Ground
        {
            public readonly List<Vector2> outline = new(); // counter-clockwise from above
            public readonly List<(Vector2 a, Vector2 b)> mouths = new();
            readonly Track track;
            /// <summary>Which way the outside of the course is: +1 to its right, -1 to its left.</summary>
            public readonly float outside;

            public Ground(Track t)
            {
                track = t;
                int n = t.Count;
                float area = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = t.p[i], b = t.p[(i + 1) % n];
                    area += a.x * b.z - b.x * a.z;
                }
                outside = area > 0f ? 1f : -1f;

                // Bays: the outsides of two stretches of course far apart along it but near each other across the sea,
                // with no course between (the line across them stays clear of the course).
                var candidates = new List<(int i, int j, float gap)>();
                for (int i = 0; i < n; i += 2)
                    for (int j = i + 2; j < n; j += 2)
                    {
                        float gap = t.along[j] - t.along[i];
                        if (gap < 100f || gap > t.length - 100f) continue;
                        Vector2 a = Flat(t.At(i, outside * Edge)), b = Flat(t.At(j, outside * Edge));
                        if (Vector2.Distance(a, b) > 120f || Inside(t, (a + b) * 0.5f)) continue;
                        bool clear = true;
                        for (int k = 0; k < n && clear; k++)
                        {
                            float fromI = Mathf.Abs(t.along[k] - t.along[i]), fromJ = Mathf.Abs(t.along[k] - t.along[j]);
                            if (Mathf.Min(fromI, t.length - fromI) < 25f || Mathf.Min(fromJ, t.length - fromJ) < 25f) continue;
                            if (SegmentDistance(Flat(t.p[k]), a, b) < Edge + 1f) clear = false;
                        }
                        if (clear) candidates.Add((i, j, gap));
                    }
                var bays = new List<(int i, int j)>();
                foreach (var (i, j, _) in candidates.OrderByDescending(c => c.gap))
                    if (bays.Count < 4 && bays.All(b => j < b.i || i > b.j)) bays.Add((i, j));
                bays.Sort((x, y) => x.i.CompareTo(y.i));

                // The outline: the course's middle line (under its tarmac), across each bay's mouth instead of round it.
                for (int i = 0; i < n; i++)
                {
                    var bay = bays.FirstOrDefault(b => b.i == i);
                    if (bay != default)
                    {
                        Vector2 a = Flat(t.At(bay.i, outside * Edge)), b = Flat(t.At(bay.j, outside * Edge));
                        outline.Add(a);
                        outline.Add(b);
                        mouths.Add((a, b));
                        i = bay.j;
                        continue;
                    }
                    outline.Add(Flat(t.p[i]));
                }
                if (outside < 0f) outline.Reverse();
            }

            static bool Inside(Track t, Vector2 q) => PointInPolygon(t.p.Select(Flat).ToList(), q);

            public bool Contains(Vector2 q) => PointInPolygon(outline, q);

            /// <summary>On the land, at least <paramref name="fromCourse"/> metres clear of the causeway and 2 off the bays' walls.</summary>
            public bool Holds(Vector2 q, float fromCourse) =>
                Contains(q) && track.Distance(q) > Edge + fromCourse && mouths.All(m => SegmentDistance(q, m.a, m.b) > 2f);

            public Rect Bounds => Rect.MinMaxRect(outline.Min(p => p.x), outline.Min(p => p.y), outline.Max(p => p.x), outline.Max(p => p.y));
        }

        static bool PointInPolygon(List<Vector2> polygon, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i], b = polygon[j];
                if ((a.y > q.y) != (b.y > q.y) && q.x < (b.x - a.x) * (q.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        static float SegmentDistance(Vector2 q, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return Vector2.Distance(q, a + ab * t);
        }

        // A counter-clockwise polygon in triangles (ear clipping), its straight runs merged first.
        static List<int> Triangulate(List<Vector2> polygon)
        {
            static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            var left = Enumerable.Range(0, polygon.Count)
                .Where(i => Mathf.Abs(Cross(polygon[(i - 1 + polygon.Count) % polygon.Count], polygon[i], polygon[(i + 1) % polygon.Count])) > 0.05f)
                .ToList();
            var triangles = new List<int>();
            int guard = 0;
            while (left.Count > 3 && guard++ < 20000)
            {
                bool cut = false;
                for (int k = 0; k < left.Count && !cut; k++)
                {
                    int a = left[(k - 1 + left.Count) % left.Count], b = left[k], c = left[(k + 1) % left.Count];
                    if (Cross(polygon[a], polygon[b], polygon[c]) <= 0f) continue; // a reflex corner
                    bool empty = true;
                    foreach (int m in left)
                    {
                        if (m == a || m == b || m == c) continue;
                        Vector2 q = polygon[m];
                        if (Cross(polygon[a], polygon[b], q) >= 0f && Cross(polygon[b], polygon[c], q) >= 0f && Cross(polygon[c], polygon[a], q) >= 0f)
                        {
                            empty = false;
                            break;
                        }
                    }
                    if (!empty) continue;
                    triangles.AddRange(new[] { a, b, c });
                    left.RemoveAt(k);
                    cut = true;
                }
                if (!cut) break;
            }
            if (left.Count == 3) triangles.AddRange(left);
            return triangles;
        }

        static void Land(Transform root, Ground ground, Kit kit)
        {
            var top = new MeshBuilder();
            var wall = new MeshBuilder();
            var outline = ground.outline;
            var triangles = Triangulate(outline);
            for (int k = 0; k < triangles.Count; k += 3)
            {
                Vector3 V(int i) => new(outline[i].x, LandTop, outline[i].y);
                top.Triangle(V(triangles[k]), V(triangles[k + 1]), V(triangles[k + 2]), Vector3.up, 1f / 6f);
            }
            // The bays' mouths: quay walls down into the sea, a coping along their top.
            foreach (var (a, b) in ground.mouths)
            {
                Vector2 mid = (a + b) * 0.5f, side = Vector2.Perpendicular(b - a).normalized;
                if (ground.Contains(mid + side)) side = -side;
                Vector3 p = new(a.x, LandTop, a.y), q = new(b.x, LandTop, b.y), outward = new(side.x, 0f, side.y);
                float length = Vector2.Distance(a, b) / 4f;
                Vector3 down = Vector3.up * (WallBottom - LandTop);
                wall.Quad(p, q, q + down, p + down, new Vector2(0, 1), new Vector2(length, 1), new Vector2(length, 0), Vector2.zero, outward);
            }

            // The lighthouse's rock: an octagon of quay out in the sea.
            var centre = new Vector3(Lighthouse.x, 0.8f, Lighthouse.y);
            for (int k = 0; k < 8; k++)
            {
                float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f;
                Vector3 p0 = centre + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * LighthouseIsle;
                Vector3 p1 = centre + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * LighthouseIsle;
                top.Triangle(centre, p1, p0, Vector3.up, 1f / 6f);
                Vector3 bottom = Vector3.up * (WallBottom - centre.y);
                wall.Quad(p0, p1, p1 + bottom, p0 + bottom, new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), Vector2.zero, (p0 + p1) * 0.5f - centre);
            }
            var parent = Group(root, "Land");
            var deck = kit.Mesh(top, "Land");
            Renderer(parent, "Yard ground", deck, kit.Yard, ShadowCastingMode.Off).AddComponent<MeshCollider>().sharedMesh = deck;
            Renderer(parent, "Quay walls", kit.Mesh(wall, "QuayWalls"), kit.Wall, ShadowCastingMode.Off);
        }

        // How far a point of the sea is from land (negative on it).
        static float LandDistance(Track t, Ground ground, Vector2 point)
        {
            if (ground.Contains(point)) return -1f;
            float d = t.Distance(point) - Edge;
            foreach (var (a, b) in ground.mouths) d = Mathf.Min(d, SegmentDistance(point, a, b));
            return Mathf.Min(d, Vector2.Distance(point, Lighthouse) - LighthouseIsle);
        }
        // The sea: a grid round the course whose vertices wave (its colours tell the shader how near a wall each is and
        // how much it waves - less by the walls, none at its rim), and big flat quads from there to the horizon.
        static void Sea(Transform root, Track t, Ground ground, Kit kit)
        {
            int nx = Mathf.RoundToInt(SeaNear.width / SeaCell), nz = Mathf.RoundToInt(SeaNear.height / SeaCell);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int z = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++)
                {
                    var point = new Vector2(SeaNear.xMin + x * SeaCell, SeaNear.yMin + z * SeaCell);
                    float land = LandDistance(t, ground, point);
                    float rim = Mathf.Min(Mathf.Min(x, nx - x), Mathf.Min(z, nz - z)) * SeaCell;
                    float shore = Mathf.Clamp01(1f - land / 6f);
                    float waves = Mathf.Clamp01(rim / 40f) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(land / 14f));
                    vertices.Add(new Vector3(point.x, WaterLevel, point.y));
                    colors.Add(new Color(shore, 0f, waves, 1f));
                    normals.Add(Vector3.up);
                }
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    int i = z * (nx + 1) + x;
                    triangles.AddRange(new[] { i, i + nx + 1, i + nx + 2, i, i + nx + 2, i + 1 });
                }
            var near = new Mesh { name = "SeaNear", indexFormat = IndexFormat.UInt32 };
            near.SetVertices(vertices);
            near.SetColors(colors);
            near.SetNormals(normals);
            near.SetTriangles(triangles, 0);
            near.bounds = new Bounds(near.bounds.center, near.bounds.size + new Vector3(4f, 4f, 4f)); // the waves go a little past it
            kit.Add(near);

            // Out to the horizon: eight flat quads round the grid.
            var far = new MeshBuilder();
            float[] xs = { -SeaFar, SeaNear.xMin, SeaNear.xMax, SeaFar }, zs = { -SeaFar, SeaNear.yMin, SeaNear.yMax, SeaFar };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (i == 1 && j == 1) continue;
                    Vector3 a = new(xs[i], WaterLevel, zs[j]), b = new(xs[i + 1], WaterLevel, zs[j]);
                    Vector3 c = new(xs[i + 1], WaterLevel, zs[j + 1]), d = new(xs[i], WaterLevel, zs[j + 1]);
                    far.Quad(a, b, c, d, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector3.up);
                }
            var farMesh = kit.Mesh(far, "SeaFar", Color.black);

            var parent = Group(root, "Sea");
            Renderer(parent, "Sea", near, kit.Water, ShadowCastingMode.Off);
            Renderer(parent, "Open sea", farMesh, kit.Water, ShadowCastingMode.Off);

            // Buoys off the quay walls, red and green, rocking on the swell.
            var buoy = new MeshBuilder();
            Buoy(buoy, Vector3.zero);
            var buoyMesh = kit.Mesh(buoy, "Buoy");
            var random = new Random(11);
            int placed = 0;
            for (int tries = 0; tries < 400 && placed < 26; tries++)
            {
                var point = new Vector2(Mathf.Lerp(-230f, 260f, (float)random.NextDouble()), Mathf.Lerp(-200f, 210f, (float)random.NextDouble()));
                float land = LandDistance(t, ground, point);
                if (land < 7f || land > 16f) continue;
                var one = Renderer(parent, "Buoy", buoyMesh, placed % 2 == 0 ? kit.Red : kit.Green, ShadowCastingMode.On);
                one.transform.localPosition = new Vector3(point.x, WaterLevel, point.y);
                one.AddComponent<PortSway>().Configure(0.18f, 7f, 4f, 3.2f + (float)random.NextDouble(), (float)random.NextDouble() * 5f);
                placed++;
            }
        }

        static void Buoy(MeshBuilder mb, Vector3 at)
        {
            Cylinder(mb, at + Vector3.down * 0.4f, 0.75f, 0.75f, 1.2f, 8);
            Cylinder(mb, at + Vector3.up * 0.8f, 0.5f, 0.12f, 1.4f, 6);
        }

        internal static void Cylinder(MeshBuilder mb, Vector3 bottom, float r0, float r1, float height, int sides)
        {
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 up = Vector3.up * height;
                mb.Quad(bottom + d0 * r0, bottom + d1 * r0, bottom + up + d1 * r1, bottom + up + d0 * r1,
                    new Vector2(k / (float)sides, 0), new Vector2((k + 1f) / sides, 0), new Vector2((k + 1f) / sides, 1), new Vector2(k / (float)sides, 1), d0 + d1);
                mb.Triangle(bottom + up, bottom + up + d0 * r1, bottom + up + d1 * r1, Vector3.up);
            }
        }

        // ================= The harbour (the inside of the course) =================

        const float ContainerLength = 12.19f, ContainerWidth = 2.44f, ContainerHeight = 2.59f;

        /// <summary>
        /// Where things go on the land, worked out once for the containers and the models alike, each kept off the
        /// course and off the others: the bends, the start's stands, the closed-off roads running on from the right
        /// angles (the old port's barred junctions), the loading bays, gantry cranes over the lanes, walls of containers
        /// along the short lanes between the right angles, and yards in what is left.
        /// </summary>
        sealed class Plan
        {
            public readonly List<int> corners = new();                                   // apex samples of the bends
            public readonly List<(Vector3 from, Vector3 ahead, Vector3 across)> closed = new(); // stub roads
            public readonly List<(Vector3 at, Vector3 forward)> cranes = new();
            public readonly List<(Vector3 at, Vector3 forward)> walls = new();         // a container slot beside a lane
            public readonly List<(Vector3 at, float yaw)> bays = new();
            public readonly List<Rect> loops = new();                                  // container trucks' rounds, a yard in each
            public readonly List<(Vector3 at, Vector3 along)> runs = new();            // forklift runs, RunLength along
            public readonly List<Rect> yards = new();                                  // blocks of containers
            public int start;
            public Vector3 inward;                                                     // from the course to the land at the start
            readonly List<Rect> taken = new();

            public bool Free(Rect r) => !taken.Any(t => t.Overlaps(r));
            public void Take(Rect r) => taken.Add(r);
        }

        const float StubLength = 20f, StubHalfWidth = 6f, CraneHalfSpan = 17.5f, LaneWallsUnder = 95f;
        // A loading bay's ground, in its own metres (PortBay): the shed, the truck's round, the forklift between.
        static readonly Rect BayArea = Rect.MinMaxRect(-8f, -30f, 19f, 30f);
        const int MostBays = 3;
        // The container trucks' rounds (their road just inside the edge) and the forklifts' runs.
        const float LoopHalfX = 26f, LoopHalfZ = 13f, LoopInset = 2.6f, LoopRadius = 6.5f, RunLength = 24f;
        const int MostLoops = 2, MostRuns = 5;

        static Plan PlanInfield(Track t, Ground ground)
        {
            var plan = new Plan();
            int n = t.Count;
            for (int i = 0; i < n; i++)
            {
                float turn = Mathf.Abs(t.turn[i]);
                if (turn < 40f) continue;
                bool apex = true;
                for (int k = -6; k <= 6 && apex; k++)
                    if (k != 0 && Mathf.Abs(t.turn[(i + k + n) % n]) > turn) apex = false;
                if (apex && !plan.corners.Any(c => Mathf.Abs(c - i) < 6)) plan.corners.Add(i);
            }
            plan.corners.Sort();

            // The start: its stands, tents and screen on the land beside it.
            plan.start = t.SampleAt(DriftPortTrack.StartDistance);
            plan.inward = -t.right[plan.start] * ground.outside;
            plan.Take(Bounds(t.p[plan.start] + plan.inward * (Edge + 12f), t.Dir(plan.start), 42f, 12f));

            // A road on from each right angle, barred off past the corner, where there is land for it.
            foreach (int i in plan.corners)
            {
                if (Mathf.Abs(t.turn[i]) < 70f) continue;
                Vector3 ahead = t.Dir(i - 9), across = new(ahead.z, 0f, -ahead.x);
                Vector3 from = SharpCorner(t, i) + ahead * Edge;
                bool fits = true;
                for (float d = 4f; d <= StubLength + 2f && fits; d += 4f)
                    foreach (float s in new[] { -StubHalfWidth - 1f, 0f, StubHalfWidth + 1f })
                        if (!ground.Holds(Flat(from + ahead * d + across * s), 0.5f)) fits = false;
                var area = Bounds(from + ahead * (StubLength * 0.5f), ahead, StubLength * 0.5f + 1f, StubHalfWidth + 2f);
                if (!fits || !plan.Free(area)) continue;
                plan.closed.Add((from, ahead, across));
                plan.Take(area);
            }

            // The loading bays, spread over the land.
            var bounds = ground.Bounds;
            for (float z = bounds.yMin + 30f; z < bounds.yMax - 30f && plan.bays.Count < MostBays; z += 8f)
                for (float x = bounds.xMin + 30f; x < bounds.xMax - 30f && plan.bays.Count < MostBays; x += 8f)
                {
                    var at = new Vector3(x, 0f, z);
                    if (!ground.Holds(Flat(at), 30f) || plan.bays.Any(b => Vector3.Distance(b.at, at) < 90f)) continue;
                    foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                    {
                        var turn = Quaternion.Euler(0f, yaw, 0f);
                        var corners = new[] { new Vector2(BayArea.xMin, BayArea.yMin), new Vector2(BayArea.xMax, BayArea.yMin), new Vector2(BayArea.xMax, BayArea.yMax), new Vector2(BayArea.xMin, BayArea.yMax) }
                            .Select(c => Flat(at + turn * new Vector3(c.x, 0f, c.y))).ToArray();
                        var area = Rect.MinMaxRect(corners.Min(c => c.x) - 3f, corners.Min(c => c.y) - 3f, corners.Max(c => c.x) + 3f, corners.Max(c => c.y) + 3f);
                        if (!plan.Free(area)) continue;
                        bool fits = true;
                        for (int k = 0; k < 4 && fits; k++)
                            for (float f = 0f; f < 1f && fits; f += 0.1f)
                                if (!ground.Holds(Vector2.Lerp(corners[k], corners[(k + 1) % 4], f), 3f)) fits = false;
                        if (!fits) continue;
                        plan.bays.Add((at, yaw));
                        plan.Take(area);
                        break;
                    }
                }

            // Gantry cranes straddling the two longest straights with land either side.
            var straights = new List<(int mid, float length)>();
            for (int k = 0; k < plan.corners.Count; k++)
            {
                int a = plan.corners[k], b = plan.corners[(k + 1) % plan.corners.Count];
                float length = Mathf.Repeat(t.along[b] - t.along[a], t.length);
                int mid = t.SampleAt(t.along[a] + length * 0.5f);
                if (Mathf.Abs(t.turn[mid]) < 3f) straights.Add((mid, length));
            }
            foreach (var (mid, _) in straights.OrderByDescending(s => s.length))
            {
                if (plan.cranes.Count >= 2) break;
                Vector3 at = t.p[mid], forward = t.Dir(mid), across = t.right[mid];
                var legs = new[] { -1f, 1f }.Select(side => Bounds(at + across * side * CraneHalfSpan, forward, 7f, 2.5f)).ToArray();
                if (!legs.All(plan.Free) || !new[] { -1f, 1f }.All(side => ground.Holds(Flat(at + across * side * CraneHalfSpan), 2f))) continue;
                plan.cranes.Add((at, forward));
                foreach (var leg in legs) plan.Take(leg);
                // Where its container is set down, either side of the course.
                foreach (float side in new[] { -1f, 1f }) plan.Take(Bounds(at + across * side * PortCraneHoist.Side, forward, 7f, 1.8f));
            }

            // Walls of containers along the short lanes between the right angles (the old port's canyons); the long
            // straights stay open to the harbour.
            var lane = new bool[n];
            for (int k = 0; k < plan.corners.Count; k++)
            {
                int a = plan.corners[k], b = plan.corners[(k + 1) % plan.corners.Count];
                if (Mathf.Repeat(t.along[b] - t.along[a], t.length) >= LaneWallsUnder) continue;
                for (int i = a; i != b; i = (i + 1) % n) lane[i] = true;
            }
            float next = 0f;
            for (int i = 0; i < n; i++)
            {
                if (!lane[i] || t.along[i] < next) continue;
                bool straight = true;
                for (int k = -2; k <= 2; k++) straight &= Vector3.Angle(t.Dir(i + k - 1), t.Dir(i + k)) < 1f;
                if (!straight) continue;
                next = t.along[i] + ContainerLength + 1.2f;
                Vector3 forward = t.Dir(i);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 at = t.At(i, side * (Edge + 1.6f + ContainerWidth * 0.5f));
                    var box = Bounds(at, forward, ContainerLength * 0.5f, ContainerWidth * 0.5f);
                    if (!plan.Free(box) || !Corners(at, forward, ContainerLength * 0.5f, ContainerWidth * 0.5f).All(q => ground.Holds(q, 0.4f))) continue;
                    plan.walls.Add((at, forward));
                    plan.Take(box);
                }
            }

            // Rounds for the container trucks (a yard in the middle of each), then the forklifts' runs.
            const float yardLength = 2f * ContainerLength + 0.7f, yardDepth = 3f * ContainerWidth + 0.7f;
            bool Fits(Rect r, float step, float clearance)
            {
                for (float u = 0f; u <= 1.001f; u += step / Mathf.Max(r.width, r.height))
                    foreach (var q in new[] { new Vector2(r.xMin + u * r.width, r.yMin), new Vector2(r.xMin + u * r.width, r.yMax),
                                 new Vector2(r.xMin, r.yMin + u * r.height), new Vector2(r.xMax, r.yMin + u * r.height) })
                        if (!ground.Holds(q, clearance)) return false;
                return true;
            }
            for (float z = bounds.yMin + LoopHalfZ; z < bounds.yMax - LoopHalfZ && plan.loops.Count < MostLoops; z += 8f)
                for (float x = bounds.xMin + LoopHalfX; x < bounds.xMax - LoopHalfX && plan.loops.Count < MostLoops; x += 8f)
                {
                    var loop = Rect.MinMaxRect(x - LoopHalfX, z - LoopHalfZ, x + LoopHalfX, z + LoopHalfZ);
                    if (!ground.Holds(new Vector2(x, z), LoopHalfX) || !plan.Free(new Rect(loop.x - 2f, loop.y - 2f, loop.width + 4f, loop.height + 4f))
                        || plan.loops.Any(l => Vector2.Distance(l.center, loop.center) < 80f) || !Fits(loop, 4f, 2.5f)) continue;
                    plan.loops.Add(loop);
                    plan.Take(new Rect(loop.x - 2f, loop.y - 2f, loop.width + 4f, loop.height + 4f));
                    plan.yards.Add(new Rect(x - yardLength * 0.5f, z - yardDepth * 0.5f, yardLength, yardDepth));
                }
            for (float z = bounds.yMin + 4f; z < bounds.yMax - 4f && plan.runs.Count < MostRuns; z += 6f)
                for (float x = bounds.xMin + 4f; x < bounds.xMax - 4f && plan.runs.Count < MostRuns; x += 6f)
                    foreach (bool alongX in new[] { true, false })
                    {
                        Vector3 at = new(x, 0f, z), along = alongX ? Vector3.right : Vector3.forward;
                        var run = Bounds(at + along * (RunLength * 0.5f), along, RunLength * 0.5f + 2f, 3f);
                        if (plan.runs.Any(r => Vector3.Distance(r.at, at) < 50f) || !plan.Free(new Rect(run.x - 1.5f, run.y - 1.5f, run.width + 3f, run.height + 3f))
                            || !Fits(run, 3f, 2f)) continue;
                        plan.runs.Add((at, along));
                        plan.Take(new Rect(run.x - 1.5f, run.y - 1.5f, run.width + 3f, run.height + 3f));
                        break;
                    }

            // Yards in what is left, aisles between them.
            for (float z = bounds.yMin + 2f; z + yardDepth < bounds.yMax - 2f; z += yardDepth + 6f)
                for (float x = bounds.xMin + 2f; x + yardLength < bounds.xMax - 2f; x += 4f)
                {
                    var yard = new Rect(x, z, yardLength, yardDepth);
                    var margin = new Rect(x - 2f, z - 2f, yardLength + 4f, yardDepth + 4f);
                    if (!plan.Free(margin)) continue;
                    bool clear = true;
                    for (float u = 0f; u <= 1.001f && clear; u += 0.125f)
                        foreach (var q in new[] { new Vector2(x + u * yardLength, z), new Vector2(x + u * yardLength, z + yardDepth),
                                     new Vector2(x, z + u * yardDepth), new Vector2(x + yardLength, z + u * yardDepth) })
                            if (!ground.Holds(q, 2.5f)) clear = false;
                    if (!clear) continue;
                    plan.yards.Add(yard);
                    plan.Take(margin);
                    x += yardLength + 4f;
                }
            Debug.Log($"[CarParty] Drift port harbour: {plan.corners.Count} bends, {ground.mouths.Count} bays of sea closed off, {plan.closed.Count} closed roads, " +
                      $"{plan.bays.Count} loading bays, {plan.cranes.Count} cranes, {plan.loops.Count} truck rounds, {plan.runs.Count} forklift runs, " +
                      $"{plan.walls.Count} lane containers, {plan.yards.Count} yards");
            return plan;
        }

        // The corner a bend rounds off: where its straights either side would meet.
        static Vector3 SharpCorner(Track t, int i)
        {
            int n = t.Count;
            Vector3 a = t.p[(i - 9 + n) % n], da = t.Dir(i - 9), b = t.p[(i + 9) % n], db = t.Dir(i + 9);
            float det = da.z * db.x - da.x * db.z;
            if (Mathf.Abs(det) < 1e-4f) return t.p[i];
            float s = ((b.z - a.z) * db.x - (b.x - a.x) * db.z) / det;
            return a + da * s;
        }

        static Vector2 Flat(Vector3 v) => new(v.x, v.z);

        static IEnumerable<Vector2> Corners(Vector3 at, Vector3 forward, float halfLength, float halfWidth)
        {
            Vector3 side = new(forward.z, 0f, -forward.x);
            foreach (float a in new[] { -1f, 1f })
                foreach (float b in new[] { -1f, 1f })
                    yield return Flat(at + forward * a * halfLength + side * b * halfWidth);
        }

        static Rect Bounds(Vector3 at, Vector3 forward, float halfLength, float halfWidth)
        {
            var points = Corners(at, forward, halfLength, halfWidth).ToArray();
            return Rect.MinMaxRect(points.Min(p => p.x), points.Min(p => p.y), points.Max(p => p.x), points.Max(p => p.y));
        }

        internal static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // The closed roads' tarmac and lines, and yellow bays round the yards.
        static void InfieldGround(Transform root, Plan plan, Kit kit)
        {
            var tarmac = new MeshBuilder();
            var white = new MeshBuilder();
            var yellow = new MeshBuilder();
            const float y = LandTop + 0.05f;
            foreach (var (from, ahead, across) in plan.closed)
            {
                Vector3 corner = from - across * StubHalfWidth + Vector3.up * y;
                tarmac.Quad(corner, corner + ahead * StubLength, corner + ahead * StubLength + across * StubHalfWidth * 2f, corner + across * StubHalfWidth * 2f,
                    Vector2.zero, new Vector2(0, StubLength / 8f), new Vector2(StubHalfWidth / 4f, StubLength / 8f), new Vector2(StubHalfWidth / 4f, 0), Vector3.up);
                foreach (float s in new[] { 0.5f, StubHalfWidth * 2f - 0.7f })
                    Flat(white, corner + across * s + Vector3.up * 0.01f, across * 0.2f, ahead * (StubLength - 2f));
            }
            foreach (var yard in plan.yards) Outline(yellow, new Rect(yard.x - 1f, yard.y - 1f, yard.width + 2f, yard.height + 2f), y);
            var parent = Group(root, "Harbour ground");
            Renderer(parent, "Closed roads", kit.Mesh(tarmac, "ClosedRoads"), kit.Asphalt, ShadowCastingMode.Off);
            Renderer(parent, "Closed road lines", kit.Mesh(white, "ClosedRoadLines"), kit.White, ShadowCastingMode.Off);
            Renderer(parent, "Yard bays", kit.Mesh(yellow, "YardBays"), kit.Yellow, ShadowCastingMode.Off);
        }

        // A painted rectangle's outline, 0.2 m wide, flat at height y.
        static void Outline(MeshBuilder mb, Rect r, float y)
        {
            Vector3 a = new(r.xMin, y, r.yMin);
            Flat(mb, a, Vector3.right * r.width, Vector3.forward * 0.2f);
            Flat(mb, a + Vector3.forward * (r.height - 0.2f), Vector3.right * r.width, Vector3.forward * 0.2f);
            Flat(mb, a, Vector3.right * 0.2f, Vector3.forward * r.height);
            Flat(mb, a + Vector3.right * (r.width - 0.2f), Vector3.right * 0.2f, Vector3.forward * r.height);
        }

        // Container stacks, one mesh per paint (and one for the frames in it, the rods, the markings) over all the yards.
        static void Yards(Transform root, Kit kit, Plan plan)
        {
            var random = new Random(5);
            var containers = new Containers(kit.ContainerPaints.Length, random);

            // The short lanes walled with containers one to three high (a gap here and there), yards between.
            foreach (var (at, forward) in plan.walls)
            {
                if (random.NextDouble() < 0.12) continue;
                int stack = random.Next(1, 4);
                for (int s = 0; s < stack; s++)
                    containers.Add(at + Vector3.up * (LandTop + s * ContainerHeight + ContainerHeight * 0.5f), forward);
            }
            foreach (var yard in plan.yards)
                Yard(containers, random, yard.position, 2, 3, alongX: true, 1, 4, LandTop);
            containers.Render(Group(root, "Containers"), kit);
        }

        // A block of rows of 40-foot containers stacked lo..hi high, from its corner.
        static void Yard(Containers containers, Random random, Vector2 corner, int lengthwise, int rows, bool alongX, int lo, int hi, float ground)
        {
            const float gap = 0.35f;
            Vector3 forward = alongX ? Vector3.right : Vector3.forward;
            for (int a = 0; a < lengthwise; a++)
                for (int r = 0; r < rows; r++)
                {
                    int stack = random.Next(lo, hi + 1);
                    float along = a * (ContainerLength + gap * 2f) + ContainerLength * 0.5f, across = r * (ContainerWidth + gap) + ContainerWidth * 0.5f;
                    Vector3 centre = alongX ? new Vector3(corner.x + along, ground, corner.y + across) : new Vector3(corner.x + across, ground, corner.y + along);
                    for (int s = 0; s < stack; s++) containers.Add(centre + Vector3.up * (s * ContainerHeight + ContainerHeight * 0.5f), forward);
                }
        }

        /// <summary>
        /// Containers, each one 40-foot container (<see cref="ContainerPieces"/>) set down a little off square as stacked
        /// by hand: all of them one shared mesh (its sheets, frame, rods and markings its four parts), each its own
        /// renderer with its paint. Copying the container into one big mesh instead would make the map's mesh asset
        /// tens of megabytes of text.
        /// </summary>
        sealed class Containers
        {
            static (MeshBuilder sheets, MeshBuilder frame, MeshBuilder steel, MeshBuilder marks) template;
            readonly List<(Vector3 at, Quaternion turn, int paint)> placed = new();
            readonly int paints;
            readonly Random random;

            public Containers(int paints, Random random)
            {
                this.paints = paints;
                this.random = random;
            }

            public static (MeshBuilder sheets, MeshBuilder frame, MeshBuilder steel, MeshBuilder marks) Template
            {
                get
                {
                    if (template.sheets != null) return template;
                    template = (new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder());
                    ContainerPieces(template.sheets, template.frame, template.steel, template.marks);
                    return template;
                }
            }

            /// <summary>A container, its middle at <paramref name="centre"/>, lengthwise along <paramref name="forward"/>.</summary>
            public void Add(Vector3 centre, Vector3 forward)
            {
                int paint = random.Next(paints);
                var turn = Quaternion.LookRotation(forward) * Quaternion.Euler(0f, (float)(random.NextDouble() - 0.5) * 1.2f, 0f);
                centre += turn * Vector3.right * ((float)(random.NextDouble() - 0.5) * 0.25f);
                // Turned end for end now and then: the doors not all one way.
                if (random.NextDouble() < 0.5) turn *= Quaternion.Euler(0f, 180f, 0f);
                placed.Add((centre, turn, paint));
            }

            public void Render(Transform parent, Kit kit)
            {
                var mesh = kit.Container;
                foreach (var (at, turn, paint) in placed)
                {
                    var go = new GameObject("Container");
                    go.transform.SetParent(parent, false);
                    go.transform.SetLocalPositionAndRotation(at, turn);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = kit.ContainerLook(paint);
                }
            }
        }
        /// <summary>
        /// One 40-foot container (about 620 triangles), its middle at the origin, lengthwise along z, the doors at +z:
        /// sides and front pressed into trapezoid corrugations, the frame (corner posts, top and bottom rails, the end
        /// beams) standing a little proud of them, the doors flat with their locking rods, a code painted on.
        /// </summary>
        static void ContainerPieces(MeshBuilder sheets, MeshBuilder frame, MeshBuilder steel, MeshBuilder marks)
        {
            const float l = ContainerLength * 0.5f, w = ContainerWidth * 0.5f, h = ContainerHeight * 0.5f;
            const float post = 0.16f, topRail = 0.13f, bottomRail = 0.17f, depth = 0.05f;

            // Corrugated sheet between two corners of a wall: along runs over the wall, the folds pressed in (toward -out).
            void Corrugated(Vector3 from, Vector3 along, float length, Vector3 outward, float y0, float y1, float pitch)
            {
                int folds = Mathf.Max(1, Mathf.RoundToInt(length / pitch));
                float p = length / folds;
                float[] at = { 0f, 0.3f, 0.5f, 0.8f, 1f };      // outer flat, slope, inner flat, slope
                float[] inset = { 0f, 0f, depth, depth, 0f };
                for (int f = 0; f < folds; f++)
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 a = from + along * (f * p + at[k] * p) - outward * inset[k];
                        Vector3 b = from + along * (f * p + at[k + 1] * p) - outward * inset[k + 1];
                        Vector3 facing = Vector3.Cross(Vector3.up, b - a).sqrMagnitude > 0f ? Vector3.Cross(b - a, Vector3.up) : outward;
                        if (Vector3.Dot(facing, outward) < 0f) facing = -facing;
                        float u0 = (f * p + at[k] * p) / 2f, u1 = (f * p + at[k + 1] * p) / 2f;
                        sheets.Quad(a + Vector3.up * y0, b + Vector3.up * y0, b + Vector3.up * y1, a + Vector3.up * y1,
                            new Vector2(u0, y0), new Vector2(u1, y0), new Vector2(u1, y1), new Vector2(u0, y1), facing);
                    }
            }

            float y0 = -h + bottomRail, y1 = h - topRail;
            foreach (float side in new[] { -1f, 1f })
                Corrugated(new Vector3(side * (w - 0.02f), 0f, -l + post), Vector3.forward, 2f * (l - post), Vector3.right * side, y0, y1, 0.6f);
            Corrugated(new Vector3(-w + post, 0f, -l + 0.03f), Vector3.right, 2f * (w - post), Vector3.back, y0, y1, 0.36f);
            // The doors: two leaves, a seam between.
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side < 0f ? -w + post : 0.01f, x1 = side < 0f ? -0.01f : w - post;
                sheets.Quad(new Vector3(x0, y0, l - 0.03f), new Vector3(x1, y0, l - 0.03f), new Vector3(x1, y1, l - 0.03f), new Vector3(x0, y1, l - 0.03f),
                    new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), Vector3.forward);
                // Two locking rods to each leaf, a handle on each.
                foreach (float x in new[] { side * 0.32f, side * 0.88f })
                {
                    Cube(steel, new Vector3(x - 0.025f, y0 + 0.05f, l - 0.03f), new Vector3(x + 0.025f, y1 - 0.05f, l + 0.03f));
                    Cube(steel, new Vector3(x - 0.02f, -0.15f, l - 0.03f), new Vector3(x + 0.02f + side * 0.18f, -0.1f, l + 0.06f));
                }
            }
            // Roof and floor, inside the frame.
            sheets.Quad(new Vector3(-w + 0.06f, h - 0.03f, -l + post), new Vector3(-w + 0.06f, h - 0.03f, l - post), new Vector3(w - 0.06f, h - 0.03f, l - post), new Vector3(w - 0.06f, h - 0.03f, -l + post),
                Vector2.zero, new Vector2(0, l), new Vector2(w, l), new Vector2(w, 0), Vector3.up);
            sheets.Quad(new Vector3(-w, -h, -l), new Vector3(w, -h, -l), new Vector3(w, -h, l), new Vector3(-w, -h, l), Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.down);

            // The frame: corner posts, side rails top and bottom, the beams across the ends.
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Cube(frame, new Vector3(Mathf.Min(sx * w, sx * (w - post)), -h, Mathf.Min(sz * l, sz * (l - post))),
                        new Vector3(Mathf.Max(sx * w, sx * (w - post)), h, Mathf.Max(sz * l, sz * (l - post))));
            foreach (float sx in new[] { -1f, 1f })
            {
                Cube(frame, new Vector3(Mathf.Min(sx * w, sx * (w - 0.1f)), h - topRail, -l + post), new Vector3(Mathf.Max(sx * w, sx * (w - 0.1f)), h, l - post));
                Cube(frame, new Vector3(Mathf.Min(sx * w, sx * (w - 0.12f)), -h, -l + post), new Vector3(Mathf.Max(sx * w, sx * (w - 0.12f)), -h + bottomRail, l - post));
            }
            foreach (float sz in new[] { -1f, 1f })
            {
                Cube(frame, new Vector3(-w + post, h - topRail - 0.06f, Mathf.Min(sz * l, sz * (l - 0.1f))), new Vector3(w - post, h, Mathf.Max(sz * l, sz * (l - 0.1f))));
                Cube(frame, new Vector3(-w + post, -h, Mathf.Min(sz * l, sz * (l - 0.12f))), new Vector3(w - post, -h + bottomRail, Mathf.Max(sz * l, sz * (l - 0.12f))));
            }

            // Markings: the code on both sides near the doors, a plate on the right-hand door.
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (w - 0.015f);
                Vector3 c = new(x, 0.55f, l - 2.2f);
                Vector3 a = c + new Vector3(0f, -0.22f, -0.7f), b = c + new Vector3(0f, -0.22f, 0.7f), d = c + new Vector3(0f, 0.22f, 0.7f), e = c + new Vector3(0f, 0.22f, -0.7f);
                marks.Quad(a, b, d, e, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.right * side);
            }
            marks.Quad(new Vector3(0.35f, 0.65f, l - 0.02f), new Vector3(0.95f, 0.65f, l - 0.02f), new Vector3(0.95f, 1.0f, l - 0.02f), new Vector3(0.35f, 1.0f, l - 0.02f),
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector3.forward);
        }
        // An axis-aligned box from min to max (in a piece's own space), flat-shaded.
        internal static void Cube(MeshBuilder mb, Vector3 min, Vector3 max)
        {
            Vector3 c = (min + max) * 0.5f, h = (max - min) * 0.5f;
            void Face(Vector3 n, Vector3 u, Vector3 v, float hu, float hv)
            {
                Vector3 o = c + Vector3.Scale(n, h), a = u * hu, b = v * hv;
                mb.Quad(o - a - b, o - a + b, o + a + b, o + a - b, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, n);
            }
            Face(Vector3.right, Vector3.forward, Vector3.up, h.z, h.y);
            Face(Vector3.left, Vector3.forward, Vector3.up, h.z, h.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, h.x, h.z);
            Face(Vector3.down, Vector3.right, Vector3.forward, h.x, h.z);
            Face(Vector3.forward, Vector3.right, Vector3.up, h.x, h.y);
            Face(Vector3.back, Vector3.right, Vector3.up, h.x, h.y);
        }

        // A wheel turning about x: its tread and both faces.
        static void Wheel(MeshBuilder mb, Vector3 centre, float radius, float width, int sides = 12)
        {
            Vector3 half = Vector3.right * width * 0.5f;
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new(0f, Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new(0f, Mathf.Cos(a1), Mathf.Sin(a1));
                Vector3 p0 = centre + d0 * radius, p1 = centre + d1 * radius;
                mb.Quad(p0 - half, p1 - half, p1 + half, p0 + half, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, d0 + d1);
                mb.Triangle(centre + half, p0 + half, p1 + half, Vector3.right);
                mb.Triangle(centre - half, p0 - half, p1 - half, Vector3.left);
            }
        }

        // ================= Loading bays (PortBay plays them) =================

        const float ShedHalfX = 7f, ShedHalfZ = 12f, ShedEaves = 7.5f, ShedRidge = 9.3f;
        const float DoorHalf = 2.7f, DoorHeight = 4.8f, SideDoorZ = 1.1f, SideDoorHalf = 3.9f, SideDoorHeight = 4.4f;

        static void Bays(Transform root, Plan plan, Kit kit)
        {
            if (plan.bays.Count == 0) return;
            // Shared by every bay: they are laid out alike in their own space.
            var shell = new MeshBuilder();
            var inside = new MeshBuilder();
            var roof = new MeshBuilder();
            Shed(shell, inside, roof);
            var lane = new MeshBuilder();
            var marks = new MeshBuilder();
            const float laneHalf = 2.4f;
            for (float s = 0f; s < PortBay.RoundLength; s += 2f)
            {
                PortBay.Along(s, out Vector3 a, out Vector3 da);
                PortBay.Along(Mathf.Min(s + 2f, PortBay.RoundLength), out Vector3 b, out Vector3 db);
                Vector3 ra = new Vector3(da.z, 0f, -da.x) * laneHalf, rb = new Vector3(db.z, 0f, -db.x) * laneHalf;
                lane.Quad(a - ra + Vector3.up * 0.03f, b - rb + Vector3.up * 0.03f, b + rb + Vector3.up * 0.03f, a + ra + Vector3.up * 0.03f,
                    new Vector2(0, s / 8f), new Vector2(0, (s + 2f) / 8f), new Vector2(0.6f, (s + 2f) / 8f), new Vector2(0.6f, s / 8f), Vector3.up);
            }
            // The forklift's working box between the side door and the truck, in yellow.
            Outline(marks, Rect.MinMaxRect(ShedHalfX + 0.3f, SideDoorZ - SideDoorHalf, PortBay.Lane - 1.5f, SideDoorZ + SideDoorHalf), 0.05f);

            var truckParts = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder() }; // paint, dark, glass, deck
            TruckPieces(truckParts[0], truckParts[1], truckParts[2], truckParts[3]);
            var forkParts = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder() }; // body, dark, mast
            var carriage = new MeshBuilder();
            ForkliftPieces(forkParts[0], forkParts[1], forkParts[2], carriage);
            var pallet = new MeshBuilder();
            var goods = new MeshBuilder();
            Cube(pallet, new Vector3(-0.6f, 0f, -0.5f), new Vector3(0.6f, 0.14f, 0.5f));
            Cube(goods, new Vector3(-0.55f, 0.14f, -0.45f), new Vector3(0.55f, 1.05f, 0.45f));

            var meshes = new
            {
                shell = kit.Mesh(shell, "ShedShell"), inside = kit.Mesh(inside, "ShedInside"), roof = kit.Mesh(roof, "ShedRoof"),
                lane = kit.Mesh(lane, "BayLane"), marks = kit.Mesh(marks, "BayMarks"),
                truck = truckParts.Select((p, k) => kit.Mesh(p, "Truck" + k)).ToArray(),
                fork = forkParts.Select((p, k) => kit.Mesh(p, "Forklift" + k)).ToArray(),
                carriage = kit.Mesh(carriage, "ForkCarriage"), pallet = kit.Mesh(pallet, "Pallet"), goods = kit.Mesh(goods, "Goods"),
            };
            Color[] cabs = { new(0.75f, 0.12f, 0.1f), new(0.12f, 0.3f, 0.62f), new(0.9f, 0.9f, 0.88f) };
            var parent = Group(root, "Loading bays");
            for (int k = 0; k < plan.bays.Count; k++)
            {
                var (at, yaw) = plan.bays[k];
                var bay = new GameObject($"Loading bay {k + 1}").transform;
                bay.SetParent(parent, false);
                bay.SetLocalPositionAndRotation(at + Vector3.up * LandTop, Quaternion.Euler(0f, yaw, 0f));
                Renderer(bay, "Lane", meshes.lane, kit.Asphalt, ShadowCastingMode.Off);
                Renderer(bay, "Marks", meshes.marks, kit.Yellow, ShadowCastingMode.Off);
                Renderer(bay, "Shed", meshes.shell, kit.ShedWall, ShadowCastingMode.On);
                Renderer(bay, "Shed inside", meshes.inside, kit.Black, ShadowCastingMode.Off);
                Renderer(bay, "Shed roof", meshes.roof, kit.Roof, ShadowCastingMode.On);

                var truck = Group(bay, "Truck");
                truck.gameObject.AddComponent<PortVehicleSound>().Configure(PortVehicleSound.Kind.Diesel, false, 6f, 0.45f);
                Renderer(truck, "Cab", meshes.truck[0], Kit.Paint("Truck_Cab" + k, cabs[k % cabs.Length], 0.45f), ShadowCastingMode.On);
                Renderer(truck, "Chassis", meshes.truck[1], kit.Black, ShadowCastingMode.On);
                Renderer(truck, "Glass", meshes.truck[2], kit.Glass, ShadowCastingMode.Off);
                Renderer(truck, "Deck", meshes.truck[3], kit.Iron, ShadowCastingMode.On);
                var forklift = Group(bay, "Forklift");
                forklift.gameObject.AddComponent<PortVehicleSound>().Configure(PortVehicleSound.Kind.Diesel, true, 3f, 0.25f);
                Renderer(forklift, "Body", meshes.fork[0], kit.Yellow, ShadowCastingMode.On);
                Renderer(forklift, "Tyres and seat", meshes.fork[1], kit.Black, ShadowCastingMode.On);
                Renderer(forklift, "Mast", meshes.fork[2], kit.Iron, ShadowCastingMode.On);
                var forks = Group(forklift, "Carriage");
                forks.localPosition = new Vector3(0f, 0f, 0.85f);
                Renderer(forks, "Forks", meshes.carriage, kit.Iron, ShadowCastingMode.On);
                var loads = new Transform[PortBay.Slots.Length];
                for (int l = 0; l < loads.Length; l++)
                {
                    loads[l] = Group(bay, $"Load {l + 1}");
                    Renderer(loads[l], "Pallet", meshes.pallet, kit.Wood, ShadowCastingMode.On);
                    Renderer(loads[l], "Goods", meshes.goods, (k + l) % 2 == 0 ? kit.Carton : kit.Tarp, ShadowCastingMode.On);
                }

                var play = bay.gameObject.AddComponent<PortBay>();
                var so = new SerializedObject(play);
                so.FindProperty("truck").objectReferenceValue = truck;
                so.FindProperty("forklift").objectReferenceValue = forklift;
                so.FindProperty("carriage").objectReferenceValue = forks;
                var list = so.FindProperty("loads");
                list.arraySize = loads.Length;
                for (int l = 0; l < loads.Length; l++) list.GetArrayElementAtIndex(l).objectReferenceValue = loads[l];
                float offset = k * PortBay.Cycle / MostBays;
                so.FindProperty("offset").floatValue = offset;
                so.ApplyModifiedPropertiesWithoutUndo();
                play.Show(offset); // as it starts
            }
        }

        // The shed: corrugated walls with a door at each end for the truck and one at the side for the forklift, dark
        // inside (what happens in there is not seen), a pitched roof.
        static void Shed(MeshBuilder shell, MeshBuilder inside, MeshBuilder roof)
        {
            float x0 = -ShedHalfX, x1 = ShedHalfX, z0 = -ShedHalfZ, z1 = ShedHalfZ, h = ShedEaves;
            // A wall from p to q (left to right seen from outside), up to h, with an opening from u0 to u1 along it up to oh.
            void Wall(Vector3 p, Vector3 q, Vector3 outward, float u0, float u1, float oh)
            {
                Vector3 along = (q - p).normalized;
                float length = Vector3.Distance(p, q);
                void Panel(float a, float b, float y0, float y1)
                {
                    if (b - a < 0.01f || y1 - y0 < 0.01f) return;
                    Vector3 pa = p + along * a, pb = p + along * b;
                    var uv = new[] { new Vector2(a / 2.2f, y0 / h), new Vector2(b / 2.2f, y0 / h), new Vector2(b / 2.2f, y1 / h), new Vector2(a / 2.2f, y1 / h) };
                    shell.Quad(pa + Vector3.up * y0, pb + Vector3.up * y0, pb + Vector3.up * y1, pa + Vector3.up * y1, uv[0], uv[1], uv[2], uv[3], outward);
                    inside.Quad(pa + Vector3.up * y0 - outward * 0.1f, pb + Vector3.up * y0 - outward * 0.1f, pb + Vector3.up * y1 - outward * 0.1f, pa + Vector3.up * y1 - outward * 0.1f,
                        uv[0], uv[1], uv[2], uv[3], -outward);
                }
                if (u1 <= u0) Panel(0f, length, 0f, h);
                else
                {
                    Panel(0f, u0, 0f, h);
                    Panel(u1, length, 0f, h);
                    Panel(u0, u1, oh, h);
                }
            }
            Wall(new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), Vector3.forward, ShedHalfX - DoorHalf, ShedHalfX + DoorHalf, DoorHeight);  // north, the way out
            Wall(new Vector3(x1, 0f, z0), new Vector3(x0, 0f, z0), Vector3.back, ShedHalfX - DoorHalf, ShedHalfX + DoorHalf, DoorHeight);   // south, the way in
            Wall(new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.right, z1 - (SideDoorZ + SideDoorHalf), z1 - (SideDoorZ - SideDoorHalf), SideDoorHeight); // the forklift's
            Wall(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), Vector3.left, 0f, 0f, 0f);
            // Gables and the roof's two slopes.
            foreach (float z in new[] { z0, z1 })
            {
                Vector3 facing = z > 0f ? Vector3.forward : Vector3.back;
                shell.Triangle(new Vector3(x0, h, z), new Vector3(x1, h, z), new Vector3(0f, ShedRidge, z), facing);
                inside.Triangle(new Vector3(x0, h, z - facing.z * 0.1f), new Vector3(x1, h, z - facing.z * 0.1f), new Vector3(0f, ShedRidge, z - facing.z * 0.1f), -facing);
            }
            const float over = 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 eave = new(side * (ShedHalfX + over), h - over * (ShedRidge - h) / ShedHalfX, 0f), ridge = new(0f, ShedRidge, 0f);
                Vector3 up = new Vector3(side * (ShedRidge - h), ShedHalfX, 0f).normalized;
                roof.Quad(eave + Vector3.back * (ShedHalfZ + over), ridge + Vector3.back * (ShedHalfZ + over), ridge + Vector3.forward * (ShedHalfZ + over), eave + Vector3.forward * (ShedHalfZ + over),
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right, up);
                inside.Quad(eave + Vector3.back * ShedHalfZ + Vector3.down * 0.1f, ridge + Vector3.back * ShedHalfZ + Vector3.down * 0.1f, ridge + Vector3.forward * ShedHalfZ + Vector3.down * 0.1f, eave + Vector3.forward * ShedHalfZ + Vector3.down * 0.1f,
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right, -up);
            }
            // A dark floor in there.
            Flat(inside, new Vector3(x0, 0.04f, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0));
        }

        // A flatbed truck, its middle at the origin, facing +z: the cab ahead, the bed (top at PortBay.BedTop) behind.
        static void TruckPieces(MeshBuilder paint, MeshBuilder dark, MeshBuilder glass, MeshBuilder deck)
        {
            Cube(dark, new Vector3(-0.55f, 0.55f, -4.6f), new Vector3(0.55f, 1.05f, 4.5f));                     // chassis
            Cube(deck, new Vector3(-1.25f, 1.05f, -4.5f), new Vector3(1.25f, PortBay.BedTop, 2.3f));            // the bed
            Cube(dark, new Vector3(-1.25f, PortBay.BedTop, 2.3f), new Vector3(1.25f, 2.7f, 2.45f));            // headboard
            Cube(paint, new Vector3(-1.2f, 1.0f, 2.6f), new Vector3(1.2f, 2.95f, 4.7f));                       // cab
            Cube(paint, new Vector3(-1.15f, 2.95f, 2.8f), new Vector3(1.15f, 3.25f, 4.2f));                    // roof spoiler
            Cube(dark, new Vector3(-1.25f, 0.45f, 4.7f), new Vector3(1.25f, 0.9f, 4.9f));                      // bumper
            Cube(glass, new Vector3(-1.05f, 2.05f, 4.7f), new Vector3(1.05f, 2.8f, 4.73f));                    // windscreen
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(glass, new Vector3(side * 1.2f - 0.015f, 2.05f, 3.7f), new Vector3(side * 1.2f + 0.015f, 2.8f, 4.55f)); // side window
                foreach (float z in new[] { 3.65f, -2.55f, -3.7f }) Wheel(dark, new Vector3(side * 1.05f, 0.5f, z), 0.5f, 0.4f);
            }
        }

        // A forklift, its middle at the origin, facing +z; the carriage and forks apart (moved up and down at z 0.85),
        // their top at the carriage's height.
        static void ForkliftPieces(MeshBuilder body, MeshBuilder dark, MeshBuilder mast, MeshBuilder carriage)
        {
            Cube(body, new Vector3(-0.6f, 0.3f, -1.25f), new Vector3(0.6f, 1.15f, 0.62f));
            Cube(dark, new Vector3(-0.62f, 0.3f, -1.6f), new Vector3(0.62f, 1.3f, -1.05f));                   // counterweight
            Cube(dark, new Vector3(-0.3f, 1.15f, -0.7f), new Vector3(0.3f, 1.45f, -0.2f));                    // seat
            Cube(dark, new Vector3(-0.3f, 1.45f, -0.75f), new Vector3(0.3f, 1.9f, -0.65f));
            foreach (float x in new[] { -0.55f, 0.55f })
                foreach (float z in new[] { -0.9f, 0.45f })
                    Cube(dark, new Vector3(x - 0.04f, 1.15f, z - 0.04f), new Vector3(x + 0.04f, 2.2f, z + 0.04f)); // the guard's posts
            Cube(dark, new Vector3(-0.6f, 2.2f, -0.95f), new Vector3(0.6f, 2.27f, 0.5f));                     // its roof
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(mast, new Vector3(side * 0.42f - 0.05f, 0.15f, 0.65f), new Vector3(side * 0.42f + 0.05f, 2.5f, 0.78f));
                Wheel(dark, new Vector3(side * 0.6f, 0.33f, 0.3f), 0.33f, 0.26f);
                Wheel(dark, new Vector3(side * 0.6f, 0.28f, -1.15f), 0.28f, 0.22f);
            }
            Cube(mast, new Vector3(-0.47f, 2.4f, 0.65f), new Vector3(0.47f, 2.5f, 0.78f));
            Cube(carriage, new Vector3(-0.45f, -0.05f, 0f), new Vector3(0.45f, 0.75f, 0.06f));
            foreach (float x in new[] { -0.28f, 0.28f }) Cube(carriage, new Vector3(x - 0.05f, -0.05f, 0.06f), new Vector3(x + 0.05f, 0f, 1.25f));
        }

        // ================= Harbour life (the moving parts) =================

        // The cranes at work, container trucks on their rounds, forklifts on their runs, gulls overhead.
        static void Life(Transform root, Plan plan, Ground ground, Kit kit)
        {
            var parent = Group(root, "Harbour life");
            var random = new Random(17);
            // A container on its own (to be lifted, carried): the yards' container, a paint at random.
            Transform Container(Transform holder)
            {
                var box = new GameObject("Container");
                box.transform.SetParent(holder, false);
                box.AddComponent<MeshFilter>().sharedMesh = kit.Container;
                box.AddComponent<MeshRenderer>().sharedMaterials = kit.ContainerLook(random.Next(kit.ContainerPaints.Length));
                return box.transform;
            }

            // Each crane's trolley, cables, spreader and the container it moves over the course and back.
            var trolley = new MeshBuilder();
            Cube(trolley, new Vector3(-1.6f, -0.7f, -2f), new Vector3(1.6f, 0.7f, 2f));
            var spreader = new MeshBuilder();
            Cube(spreader, new Vector3(-1.25f, 0f, -6.2f), new Vector3(1.25f, 0.35f, 6.2f));
            var head = new MeshBuilder();
            Cube(head, new Vector3(-0.8f, 0.35f, -1.6f), new Vector3(0.8f, 0.9f, 1.6f));
            var cable = new MeshBuilder();
            Cube(cable, new Vector3(-0.04f, -1f, -0.04f), new Vector3(0.04f, 0f, 0.04f));
            var meshes = (trolley: kit.Mesh(trolley, "CraneTrolley"), spreader: kit.Mesh(spreader, "CraneSpreader"), head: kit.Mesh(head, "CraneHead"), cable: kit.Mesh(cable, "CraneCable"));
            for (int k = 0; k < plan.cranes.Count; k++)
            {
                var (at, forward) = plan.cranes[k];
                var hoist = Group(parent, "Crane at work");
                hoist.SetLocalPositionAndRotation(at + Vector3.up * LandTop, Quaternion.LookRotation(forward));
                var t = Renderer(hoist, "Trolley", meshes.trolley, kit.Yellow, ShadowCastingMode.On).transform;
                var cables = new List<Transform>();
                foreach (float x in new[] { -0.9f, 0.9f })
                    foreach (float z in new[] { -1.5f, 1.5f })
                    {
                        var c = Renderer(t, "Cable", meshes.cable, kit.Black, ShadowCastingMode.Off).transform;
                        c.localPosition = new Vector3(x, 0f, z);
                        cables.Add(c);
                    }
                var s = Renderer(hoist, "Spreader", meshes.spreader, kit.Yellow, ShadowCastingMode.On).transform;
                s.gameObject.AddComponent<PortVehicleSound>().Configure(PortVehicleSound.Kind.Motor, false, 2.5f, 0.5f);
                Renderer(s, "Head", meshes.head, kit.Black, ShadowCastingMode.On);
                var box = Container(hoist);
                var work = hoist.gameObject.AddComponent<PortCraneHoist>();
                float offset = k * PortCraneHoist.Half * 0.7f;
                work.Configure(t, s, box, cables.ToArray(), offset);
                work.Show(offset);
            }

            // Container trucks going round the yards' roads, two to a round.
            var truck = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder(), new MeshBuilder() }; // paint, dark, glass, trailer
            ContainerTruckPieces(truck[0], truck[1], truck[2], truck[3]);
            var truckMeshes = truck.Select((m, k) => kit.Mesh(m, "Hauler" + k)).ToArray();
            float halfX = LoopHalfX - LoopInset, halfZ = LoopHalfZ - LoopInset;
            var road = new MeshBuilder();
            float length = PortHaul.Length(halfX, halfZ, LoopRadius);
            for (float s = 0f; s < length; s += 2f)
            {
                PortHaul.Along(halfX, halfZ, LoopRadius, s, out Vector3 a, out Vector3 da);
                PortHaul.Along(halfX, halfZ, LoopRadius, Mathf.Min(s + 2f, length), out Vector3 b, out Vector3 db);
                Vector3 ra = new Vector3(da.z, 0f, -da.x) * 2.4f, rb = new Vector3(db.z, 0f, -db.x) * 2.4f, up = Vector3.up * 0.03f;
                road.Quad(a - ra + up, b - rb + up, b + rb + up, a + ra + up, new Vector2(0, s / 8f), new Vector2(0, (s + 2f) / 8f), new Vector2(0.6f, (s + 2f) / 8f), new Vector2(0.6f, s / 8f), Vector3.up);
            }
            var roadMesh = kit.Mesh(road, "HaulRoad");
            Color[] cabs = { new(0.1f, 0.4f, 0.75f), new(0.9f, 0.5f, 0.1f), new(0.2f, 0.55f, 0.3f), new(0.85f, 0.85f, 0.82f) };
            for (int k = 0; k < plan.loops.Count; k++)
            {
                var loop = Group(parent, "Truck round");
                loop.localPosition = new Vector3(plan.loops[k].center.x, LandTop, plan.loops[k].center.y);
                Renderer(loop, "Road", roadMesh, kit.Asphalt, ShadowCastingMode.Off);
                for (int n = 0; n < 2; n++)
                {
                    var hauler = Group(loop, "Container truck");
                    hauler.gameObject.AddComponent<PortVehicleSound>().Configure(PortVehicleSound.Kind.Diesel, false, 5f, 0.45f);
                    Renderer(hauler, "Cab", truckMeshes[0], Kit.Paint("Hauler_Cab" + (k * 2 + n), cabs[(k * 2 + n) % cabs.Length], 0.45f), ShadowCastingMode.On);
                    Renderer(hauler, "Chassis", truckMeshes[1], kit.Black, ShadowCastingMode.On);
                    Renderer(hauler, "Glass", truckMeshes[2], kit.Glass, ShadowCastingMode.Off);
                    Renderer(hauler, "Trailer", truckMeshes[3], kit.Iron, ShadowCastingMode.On);
                    var load = Container(hauler);
                    load.localPosition = new Vector3(0f, PortBay.BedTop + 0.05f + ContainerHeight * 0.5f, -1.2f);
                    var drive = hauler.gameObject.AddComponent<PortHaul>();
                    float offset = n * 0.5f * (length / 5f * 1.25f + 3f) + k * 7f;
                    drive.Configure(halfX, halfZ, LoopRadius, 5f, offset);
                    drive.Show(offset);
                }
            }

            // Forklifts on their runs, a pallet stack at either end.
            var fork = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
            var carriage = new MeshBuilder();
            ForkliftPieces(fork[0], fork[1], fork[2], carriage);
            var forkMeshes = fork.Select((m, k) => kit.Mesh(m, "RunForklift" + k)).ToArray();
            var carriageMesh = kit.Mesh(carriage, "RunCarriage");
            var pallet = new MeshBuilder();
            var goods = new MeshBuilder();
            Cube(pallet, new Vector3(-0.6f, 0f, -0.5f), new Vector3(0.6f, 0.14f, 0.5f));
            Cube(goods, new Vector3(-0.55f, 0.14f, -0.45f), new Vector3(0.55f, 1.05f, 0.45f));
            var stack = new MeshBuilder();
            for (int level = 0; level < 3; level++)
                Cube(stack, new Vector3(-0.6f, level * 0.14f, -0.5f), new Vector3(0.6f, (level + 1) * 0.14f - 0.01f, 0.5f));
            var palletMesh = kit.Mesh(pallet, "RunPallet");
            var goodsMesh = kit.Mesh(goods, "RunGoods");
            var stackMesh = kit.Mesh(stack, "PalletStack");
            for (int k = 0; k < plan.runs.Count; k++)
            {
                var (at, along) = plan.runs[k];
                var run = Group(parent, "Forklift run");
                run.SetLocalPositionAndRotation(at + Vector3.up * LandTop, Quaternion.LookRotation(along));
                Renderer(run, "Lane", kit.Mesh(Strip2(RunLength), "RunLane" + k), kit.Asphalt, ShadowCastingMode.Off);
                var forklift = Group(run, "Forklift");
                forklift.gameObject.AddComponent<PortVehicleSound>().Configure(PortVehicleSound.Kind.Diesel, true, 3f, 0.25f);
                Renderer(forklift, "Body", forkMeshes[0], kit.Yellow, ShadowCastingMode.On);
                Renderer(forklift, "Tyres and seat", forkMeshes[1], kit.Black, ShadowCastingMode.On);
                Renderer(forklift, "Mast", forkMeshes[2], kit.Iron, ShadowCastingMode.On);
                var forks = Group(forklift, "Carriage");
                forks.localPosition = new Vector3(0f, 0f, 0.85f);
                Renderer(forks, "Forks", carriageMesh, kit.Iron, ShadowCastingMode.On);
                var load = Group(run, "Load");
                Renderer(load, "Pallet", palletMesh, kit.Wood, ShadowCastingMode.On);
                Renderer(load, "Goods", goodsMesh, k % 2 == 0 ? kit.Carton : kit.Tarp, ShadowCastingMode.On);
                foreach (float z in new[] { -1.8f, RunLength + 1.8f })
                    Renderer(run, "Pallets", stackMesh, kit.Wood, ShadowCastingMode.On).transform.localPosition = new Vector3(2.2f, 0f, z);
                var work = run.gameObject.AddComponent<PortShuttle>();
                float offset = k * 5.3f;
                work.Configure(forklift, forks, load, RunLength, offset);
                work.Show(offset);
            }

            // Gulls wheeling over the harbour: a flock over its middle and two more about it.
            var body = new MeshBuilder();
            Cube(body, new Vector3(-0.1f, -0.08f, -0.3f), new Vector3(0.1f, 0.08f, 0.32f));
            Cube(body, new Vector3(-0.06f, 0f, 0.3f), new Vector3(0.06f, 0.1f, 0.45f));
            var left = new MeshBuilder();
            Cube(left, new Vector3(-0.85f, -0.015f, -0.14f), new Vector3(0f, 0.015f, 0.14f));
            var right = new MeshBuilder();
            Cube(right, new Vector3(0f, -0.015f, -0.14f), new Vector3(0.85f, 0.015f, 0.14f));
            var gullMeshes = (body: kit.Mesh(body, "GullBody"), left: kit.Mesh(left, "GullWingLeft"), right: kit.Mesh(right, "GullWingRight"));
            var land = ground.Bounds;
            var flocks = new[] { (land.center, 45f, 26f), (new Vector2(land.xMin + land.width * 0.25f, land.center.y), 30f, 20f), (new Vector2(land.xMax - land.width * 0.2f, land.yMin + land.height * 0.3f), 25f, 30f) };
            foreach (var (centre, radius, height) in flocks)
            {
                var flock = Group(parent, "Gulls");
                flock.localPosition = new Vector3(centre.x, height, centre.y);
                for (int g = 0; g < 7; g++)
                {
                    var gull = Group(flock, "Gull");
                    var l = Renderer(gull, "Wing", gullMeshes.left, kit.Grey, ShadowCastingMode.Off).transform;
                    var r = Renderer(gull, "Wing", gullMeshes.right, kit.Grey, ShadowCastingMode.Off).transform;
                    l.localPosition = new Vector3(-0.09f, 0.02f, 0f);
                    r.localPosition = new Vector3(0.09f, 0.02f, 0f);
                    Renderer(gull, "Body", gullMeshes.body, kit.White, ShadowCastingMode.Off);
                }
                flock.gameObject.AddComponent<PortGulls>().Configure(radius, 9f + (float)random.NextDouble() * 3f);
            }
        }

        // A lane's tarmac along z from -2 to length + 2, 5 m wide.
        static MeshBuilder Strip2(float length)
        {
            var mb = new MeshBuilder();
            mb.Quad(new Vector3(-2.5f, 0.03f, -3f), new Vector3(-2.5f, 0.03f, length + 3f), new Vector3(2.5f, 0.03f, length + 3f), new Vector3(2.5f, 0.03f, -3f),
                Vector2.zero, new Vector2(0, (length + 6f) / 8f), new Vector2(0.6f, (length + 6f) / 8f), new Vector2(0.6f, 0), Vector3.up);
            return mb;
        }

        // A tractor unit and its container trailer, the middle at the origin facing +z; the container (laid on by the
        // caller) rides from z -7.3 to 4.9 on the trailer's deck, its top at PortBay.BedTop.
        static void ContainerTruckPieces(MeshBuilder paint, MeshBuilder dark, MeshBuilder glass, MeshBuilder trailer)
        {
            Cube(dark, new Vector3(-0.55f, 0.55f, -7.5f), new Vector3(0.55f, 1.05f, 7.1f));                 // chassis
            Cube(trailer, new Vector3(-1.25f, 1.05f, -7.4f), new Vector3(1.25f, PortBay.BedTop, 5f));         // trailer deck
            Cube(paint, new Vector3(-1.2f, 1.0f, 5.2f), new Vector3(1.2f, 3.0f, 7.3f));                      // cab
            Cube(paint, new Vector3(-1.15f, 3.0f, 5.4f), new Vector3(1.15f, 3.35f, 6.8f));
            Cube(dark, new Vector3(-1.25f, 0.45f, 7.3f), new Vector3(1.25f, 0.9f, 7.5f));                     // bumper
            Cube(glass, new Vector3(-1.05f, 2.1f, 7.3f), new Vector3(1.05f, 2.85f, 7.33f));                  // windscreen
            foreach (float side in new[] { -1f, 1f })
            {
                Cube(glass, new Vector3(side * 1.2f - 0.015f, 2.1f, 6.2f), new Vector3(side * 1.2f + 0.015f, 2.85f, 7.15f));
                foreach (float z in new[] { 6.4f, 4.2f, -5.4f, -6.6f }) Wheel(dark, new Vector3(side * 1.05f, 0.5f, z), 0.5f, 0.4f);
            }
        }

        // ================= Night (PortDaylight brings it round) =================

        const float LighthouseLamp = 0.8f + 15f + 1.3f; // its lamp room's middle, over the rock

        // The lights that come on as night falls: a lamp on every floodlight, lamp posts along the course (turns about,
        // reaching over the barrier), the lighthouse's beam; and the daylight that dims the rest.
        static void NightLights(Transform root, Track t, Kit kit)
        {
            var parent = Group(root, "Night lights");
            var lamps = new List<Light>();
            var glow = new MeshBuilder();
            var posts = new MeshBuilder();
            Light Lamp(Vector3 at, Quaternion facing, float range, float angle, float intensity)
            {
                var light = new GameObject("Lamp").AddComponent<Light>();
                light.transform.SetParent(parent, false);
                light.transform.SetLocalPositionAndRotation(at, facing);
                light.type = LightType.Spot;
                light.range = range;
                light.spotAngle = angle;
                light.intensity = intensity;
                light.color = new Color(1f, 0.88f, 0.7f);
                light.shadows = LightShadows.None;
                light.enabled = false; // PortDaylight turns them on at night
                lamps.Add(light);
                return light;
            }
            var bar = new MeshBuilder();
            Cube(bar, new Vector3(-2f, -0.18f, -0.3f), new Vector3(2f, 0.18f, 0.3f));
            var head = new MeshBuilder();
            Cube(head, new Vector3(-0.32f, -0.09f, -0.55f), new Vector3(0.32f, 0.09f, 0.55f));
            var arm = new MeshBuilder();
            Cube(arm, new Vector3(-0.06f, -0.06f, 0f), new Vector3(0.06f, 0.06f, 2.5f));

            // The floodlights: their heads lit, a broad lamp down over what they stand by.
            foreach (var flood in root.GetComponentsInChildren<Transform>(true).Where(x => x.name == "Floodlight"))
            {
                float s = flood.localScale.y;
                Vector3 top = flood.position - root.position + Vector3.up * (6.8f * s);
                glow.Append(bar, top, flood.rotation);
                Lamp(top - Vector3.up * 0.4f, flood.rotation * Quaternion.Euler(70f, 0f, 0f), 40f, 110f, 140f); // falling off with the square of the distance: bright up there
            }

            // Lamp posts along the course, turn about either side, on the apron behind the barrier.
            int k = 0;
            for (float along = 20f; along < t.length; along += 48f, k++)
            {
                int i = t.SampleAt(along);
                float side = k % 2 == 0 ? 1f : -1f;
                Vector3 foot = t.At(i, side * (BarrierIn + 0.8f + 0.35f)), over = -t.right[i] * side;
                var facing = Quaternion.LookRotation(over);
                Cylinder(posts, foot, 0.14f, 0.1f, 8.5f, 6);
                posts.Append(arm, foot + Vector3.up * 8.3f, facing);
                Vector3 lamp = foot + Vector3.up * 8.2f + over * 2.3f;
                glow.Append(head, lamp, facing);
                Lamp(lamp - Vector3.up * 0.15f, Quaternion.LookRotation(Vector3.down, over), 26f, 120f, 70f);
            }

            var glowRenderer = Renderer(parent, "Lamp glows", kit.Mesh(glow, "LampGlows"), kit.Glow, ShadowCastingMode.Off).GetComponent<MeshRenderer>();
            Renderer(parent, "Lamp posts", kit.Mesh(posts, "LampPosts"), kit.Iron, ShadowCastingMode.On);

            // The lighthouse's beam: two cones, opposite ways, turning with a narrow lamp along one.
            var beam = Group(parent, "Lighthouse beam");
            beam.localPosition = new Vector3(Lighthouse.x, LighthouseLamp, Lighthouse.y);
            var cone = new MeshBuilder();
            const int sides = 14;
            const float from = 1.2f, to = 75f, r0 = 0.9f, r1 = 8f;
            for (int n = 0; n < sides; n++)
            {
                float a0 = n * Mathf.PI * 2f / sides, a1 = (n + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new(0f, Mathf.Cos(a0), Mathf.Sin(a0)), d1 = new(0f, Mathf.Cos(a1), Mathf.Sin(a1));
                cone.Quad(new Vector3(from, 0f, 0f) + d0 * r0, new Vector3(to, 0f, 0f) + d0 * r1, new Vector3(to, 0f, 0f) + d1 * r1, new Vector3(from, 0f, 0f) + d1 * r0,
                    new Vector2(n / (float)sides, 0f), new Vector2(n / (float)sides, 1f), new Vector2((n + 1f) / sides, 1f), new Vector2((n + 1f) / sides, 0f), d0 + d1);
            }
            var coneMesh = kit.Mesh(cone, "BeamCone");
            var beams = new List<Renderer>();
            foreach (float yaw in new[] { 0f, 180f })
            {
                var one = Renderer(beam, "Beam", coneMesh, kit.Beam, ShadowCastingMode.Off);
                one.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                beams.Add(one.GetComponent<MeshRenderer>());
            }
            var sweep = new GameObject("Beam lamp").AddComponent<Light>();
            sweep.transform.SetParent(beam, false);
            sweep.transform.localRotation = Quaternion.LookRotation(Vector3.right);
            sweep.type = LightType.Spot;
            sweep.range = 160f;
            sweep.spotAngle = 9f;
            sweep.intensity = 900f;
            sweep.color = new Color(1f, 0.95f, 0.8f);
            sweep.shadows = LightShadows.None;
            beam.gameObject.SetActive(false);

            var glows = new List<Renderer> { glowRenderer };
            var lighthouseLamp = root.Find("Harbour/Lighthouse lamp");
            if (lighthouseLamp) glows.Add(lighthouseLamp.GetComponent<MeshRenderer>());
            var sea = new[] { root.Find("Sea/Sea"), root.Find("Sea/Open sea") }.Where(x => x).Select(x => (Renderer)x.GetComponent<MeshRenderer>()).ToArray();
            var day = Group(root, "Daylight").gameObject.AddComponent<PortDaylight>();
            day.Configure(lamps.ToArray(), glows.ToArray(), beam, beams.ToArray(), sea);
        }

        // The sound: the swell against the quay walls on the sea side of the course, gulls, bells, the ship's horn.
        static void Sound(Transform root, Track t, Ground ground)
        {
            var group = Group(root, "Harbour sound");
            var spots = new List<Transform>();
            for (float along = 30f; along < t.length; along += 90f)
            {
                Vector3 at = t.At(t.SampleAt(along), ground.outside * (Edge + 4f));
                if (ground.Contains(Flat(at))) continue; // a bay closed off: land there
                var spot = Group(group, "Surf");
                spot.localPosition = new Vector3(at.x, WaterLevel + 0.5f, at.z);
                spots.Add(spot);
            }
            var sways = root.GetComponentsInChildren<PortSway>(true);
            group.gameObject.AddComponent<PortAudio>().Configure(spots.ToArray(),
                root.GetComponentsInChildren<PortGulls>(true).Select(g => g.transform).ToArray(),
                sways.Where(s => s.name == "Buoy").Select(s => s.transform).ToArray(),
                sways.Where(s => s.name.StartsWith("CargoShip")).Select(s => s.transform).FirstOrDefault());
        }

        // ================= The models =================

        // The models from Art/Drift: stands, the arch, cranes, the ship, lights, the crowd, the lighthouse.
        static void Dress(Transform root, Track t, Ground ground, Plan plan)
        {
            var parent = Group(root, "Harbour");
            int start = plan.start;
            Vector3 startAt = t.p[start], forward = t.Dir(start), inward = plan.inward;
            float faceCourse = Yaw(-inward);
            Vector3 Inside(float along, float from) => startAt + forward * along + inward * (Edge + from);

            // By the start: grandstands facing the course, tents, the screen, lights and flags along the straight.
            for (int k = -3; k <= 3; k++) Model(parent, "Grandstand", Inside(k * 6.6f, 0.6f + 1.85f) + Vector3.up * LandTop, faceCourse);
            for (int k = 0; k < 5; k++)
            {
                Model(parent, "ServiceTent", Inside(-18f + k * 9f, 11f) + Vector3.up * LandTop, faceCourse);
                Model(parent, k % 2 == 0 ? "TireRack" : "ToolChest", Inside(-15f + k * 9f, 7.5f) + Vector3.up * LandTop, faceCourse);
            }
            Model(parent, "EventDisplay", Inside(34f, 5f) + Vector3.up * LandTop, faceCourse, 1.4f);
            foreach (float along in new[] { -30f, 28f }) Model(parent, "Floodlight", Inside(along, 1.2f) + Vector3.up * LandTop, faceCourse, 1.6f);
            for (float along = -100f; along <= 100f; along += 20f)
            {
                if (Mathf.Abs(along) < 26f) continue;
                Vector3 at = Inside(along, 0.9f);
                if (ground.Holds(Flat(at), 0.5f)) Model(parent, "FlagBanner", at + Vector3.up * LandTop, faceCourse);
            }
            var crowd = new Random(3);
            var startCrowd = Group(parent, "Crowd at the start");
            for (int k = 0; k < 12; k++)
            {
                float along = (k % 2 == 0 ? -1f : 1f) * Mathf.Lerp(24f, 40f, (float)crowd.NextDouble());
                Model(startCrowd, k % 3 == 0 ? "SpectatorCheering" : "SpectatorStanding", Inside(along, 0.8f + (float)crowd.NextDouble()) + Vector3.up * LandTop,
                    faceCourse + (float)(crowd.NextDouble() - 0.5) * 40f);
            }
            startCrowd.gameObject.AddComponent<PortCheer>();
            // And a few at the sharpest bends with land behind their barrier, watching the slides.
            int crowds = 0;
            foreach (int i in plan.corners.OrderByDescending(i => Mathf.Abs(t.turn[i])))
            {
                if (crowds >= 5) break;
                float bank = Mathf.Sign(t.turn[i]); // the inside of the bend first
                if (!ground.Holds(Flat(t.At(i, bank * (Edge + 2f))), 0.5f)) bank = -bank;
                if (!ground.Holds(Flat(t.At(i, bank * (Edge + 2f))), 0.5f)) continue;
                var group = Group(parent, "Crowd at a bend");
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 at = t.At(i + k * 2, bank * (Edge + 1.4f + (float)crowd.NextDouble() * 1.5f));
                    if (!ground.Holds(Flat(at), 0.3f)) continue;
                    Model(group, k % 2 == 0 ? "SpectatorCheering" : "SpectatorStanding", at + Vector3.up * LandTop, Yaw(-t.right[i] * bank) + (float)(crowd.NextDouble() - 0.5) * 30f);
                }
                group.gameObject.AddComponent<PortCheer>();
                crowds++;
            }

            // The start arch over the course (its banner to the oncoming cars).
            Model(parent, "FestivalArch", startAt + forward * 6f, Yaw(forward) + 180f, 1.65f);

            // The hairpin's notch: stands back to back, each facing one leg of the hairpin.
            int hairpin = plan.corners.OrderByDescending(i => Mathf.Abs(t.turn[i])).FirstOrDefault();
            Vector3 into = (t.Dir(hairpin + 9) - t.Dir(hairpin - 9)).normalized, side = new(into.z, 0f, -into.x);
            for (float d = 72f; d < 106f; d += 6.6f)
            {
                Vector3 at = t.p[hairpin] + into * d;
                if (!ground.Holds(Flat(at), 5f)) continue;
                Model(parent, "Grandstand", at - side * 2f + Vector3.up * LandTop, Yaw(-side));
                Model(parent, "Grandstand", at + side * 2f + Vector3.up * LandTop, Yaw(side));
            }

            // A cargo ship lying off the main straight, out at sea.
            Vector3 seaward = -inward;
            var ship = Model(parent, "CargoShip", startAt + forward * 60f + seaward * (Edge + 1.5f + 7f) + Vector3.up * (WaterLevel - 4.2f), Yaw(forward) - 90f); // its length (and bow) along its x

            // Bollards along the bays' quay walls (one mesh: the model is nine pieces each).
            var bollards = new MeshBuilder();
            foreach (var (a, b) in ground.mouths)
            {
                Vector2 mid = (a + b) * 0.5f, toLand = Vector2.Perpendicular(b - a).normalized;
                if (!ground.Contains(mid + toLand)) toLand = -toLand;
                float length = Vector2.Distance(a, b);
                for (float d = 5f; d < length - 4f; d += 10f)
                {
                    Vector2 q = Vector2.Lerp(a, b, d / length) + toLand * 0.8f;
                    Vector3 foot = new(q.x, LandTop, q.y);
                    Cylinder(bollards, foot, 0.24f, 0.2f, 0.55f, 8);
                    Cylinder(bollards, foot + Vector3.up * 0.55f, 0.32f, 0.3f, 0.12f, 8);
                }
            }
            Renderer(parent, "Bollards", Kit.Current.Mesh(bollards, "Bollards"), Kit.Current.Iron, ShadowCastingMode.On);

            LighthouseTower(parent);
            HarbourModels(Group(root, "Terminal"), plan);
            CornerBoards(Group(root, "Corner boards"), t, plan);
        }

        // The closed roads barred with concrete blocks, cones and a sign; gantry cranes over the lanes; floodlights over
        // the yards.
        static void HarbourModels(Transform parent, Plan plan)
        {
            foreach (var (from, ahead, across) in plan.closed)
            {
                float yaw = Yaw(ahead);
                Vector3 bar = from + ahead * (StubLength - 3f) + Vector3.up * LandTop;
                for (int k = 0; k < 4; k++) Model(parent, "ConcreteBarrier", bar + across * ((k - 1.5f) * 3f), yaw);
                for (int k = -1; k <= 1; k++) Model(parent, "TrafficCone", bar - ahead * 3f + across * (k * 3.5f), 0f);
                Model(parent, "DirectionSign", bar - ahead * 2f + across * (StubHalfWidth + 1.5f), yaw + 180f);
            }
            foreach (var (at, forward) in plan.cranes) Model(parent, "PortCrane", at + Vector3.up * LandTop, Yaw(forward));
            for (int k = 0; k < plan.yards.Count; k += 2)
            {
                var yard = plan.yards[k];
                Model(parent, "Floodlight", new Vector3(yard.xMin - 0.5f, LandTop, yard.center.y), 270f, 1.6f);
            }
        }

        // Chevrons on the apron outside every bend, facing the cars coming at it and pointing the way it turns (as the
        // old port's turn boards did).
        static void CornerBoards(Transform parent, Track t, Plan plan)
        {
            foreach (int i in plan.corners)
            {
                float turn = t.turn[i];
                if (Mathf.Abs(turn) < 55f) continue;
                float yaw = Yaw(-t.Dir(i - 9));
                float outside = -Mathf.Sign(turn) * (BarrierIn + 0.8f + 0.7f);
                foreach (int k in new[] { -3, 0, 3 })
                    Model(parent, "RaceChevron", t.At(i + k, outside), yaw, 1.6f, mirror: turn < 0f);
            }
        }

        // A white tower with red bands, its lamp room glowing.
        static void LighthouseTower(Transform parent)
        {
            var kit = Kit.Current;
            var white = new MeshBuilder();
            var red = new MeshBuilder();
            var lamp = new MeshBuilder();
            Vector3 foot = new(Lighthouse.x, 0.8f, Lighthouse.y);
            const float tower = 15f;
            int bands = 5;
            for (int b = 0; b < bands; b++)
            {
                float y0 = b * tower / bands, y1 = (b + 1) * tower / bands;
                float r0 = Mathf.Lerp(2.6f, 1.7f, y0 / tower), r1 = Mathf.Lerp(2.6f, 1.7f, y1 / tower);
                Cylinder(b % 2 == 0 ? white : red, foot + Vector3.up * y0, r0, r1, y1 - y0, 12);
            }
            Cylinder(red, foot + Vector3.up * tower, 2.3f, 2.3f, 0.4f, 12);
            Cylinder(lamp, foot + Vector3.up * (tower + 0.4f), 1.2f, 1.2f, 1.8f, 10);
            Cylinder(red, foot + Vector3.up * (tower + 2.2f), 1.5f, 0.2f, 1.6f, 10);
            Renderer(parent, "Lighthouse white", kit.Mesh(white, "LighthouseWhite"), kit.White, ShadowCastingMode.On);
            Renderer(parent, "Lighthouse red", kit.Mesh(red, "LighthouseRed"), kit.Red, ShadowCastingMode.On);
            Renderer(parent, "Lighthouse lamp", kit.Mesh(lamp, "LighthouseLamp"), kit.Lamp, ShadowCastingMode.Off);
        }

        internal static GameObject Model(Transform parent, string name, Vector3 position, float yaw, float scale = 1f, bool mirror = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/Prefabs/Individual/{name}.prefab");
            if (!asset)
            {
                Debug.LogWarning($"[CarParty] Drift port: no {name} prefab");
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(mirror ? -scale : scale, scale, scale);
            // Scenery behind the barriers: nothing to hit, and nothing to the bots' sweeps.
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return go;
        }

        // ================= Pieces =================

        internal static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            return go;
        }

        internal static GameObject Renderer(Transform parent, string name, Mesh mesh, Material material, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows;
            return go;
        }

        /// <summary>Quads and triangles with flat normals, for one mesh.</summary>
        internal sealed class MeshBuilder
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Vector3> normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> triangles = new();

            /// <summary>a, b, c, d round the face; it faces the way <paramref name="facing"/> leans.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 facing)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
                if (Vector3.Dot(n, facing) < 0f)
                {
                    (b, d) = (d, b);
                    (ub, ud) = (ud, ub);
                    n = -n;
                }
                n.Normalize();
                int first = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                normals.AddRange(new[] { n, n, n, n });
                uvs.AddRange(new[] { ua, ub, uc, ud });
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            /// <summary>A copy of another builder's faces, turned and moved.</summary>
            public void Append(MeshBuilder other, Vector3 offset, Quaternion turn)
            {
                int first = vertices.Count;
                foreach (var v in other.vertices) vertices.Add(offset + turn * v);
                foreach (var n in other.normals) normals.Add(turn * n);
                uvs.AddRange(other.uvs);
                foreach (int i in other.triangles) triangles.Add(first + i);
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 facing, float uvScale = 1f)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, facing) < 0f)
                {
                    (b, c) = (c, b);
                    n = -n;
                }
                n.Normalize();
                int first = vertices.Count;
                vertices.AddRange(new[] { a, b, c });
                normals.AddRange(new[] { n, n, n });
                uvs.AddRange(new[] { new Vector2(a.x, a.z) * uvScale, new Vector2(b.x, b.z) * uvScale, new Vector2(c.x, c.z) * uvScale });
                triangles.AddRange(new[] { first, first + 1, first + 2 });
            }
        }

        /// <summary>The materials and textures (made once into PortGenerated, the Art/Drift ones used as they are) and the meshes made this build.</summary>
        internal sealed class Kit
        {
            public static Kit Current;
            readonly List<Mesh> meshes = new();
            public readonly Material Asphalt, Yard, Coping, Wall, Barrier, Iron, Red, White, Black, Green, Yellow, Lamp, Water, Roof, Glass, Wood, Carton, Tarp, Grey, Glow, Beam;
            public readonly Material[] ContainerPaints, ContainerFrames;
            public readonly Material ContainerSteel, ContainerMarks, ShedWall;

            public Kit()
            {
                Current = this;
                Asphalt = Paint("Asphalt", new Color(0.92f, 0.92f, 0.95f), 0.28f);
                Asphalt.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/Drift_Asphalt_BaseColor_2K.png"));
                Asphalt.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/Drift_Asphalt_Normal_2K.png"));
                Asphalt.EnableKeyword("_NORMALMAP");
                // The art's own concretes, toned down: as they are they glare white in the sun.
                Yard = Tinted("Materials/PortSurfaceRevision/Port_Yard_Concrete.mat", "Concrete_Yard", new Color(0.6f, 0.59f, 0.56f));
                Coping = Existing("Materials/Quay___concrete_coping_33538863.mat");
                Wall = Tinted("Materials/Quay___weathered_concrete_7143af4b.mat", "Concrete_QuayWall", new Color(0.62f, 0.6f, 0.56f));
                Barrier = Existing("Materials/Barrier___weathered_concrete_de7a440e.mat");
                Iron = Existing("Materials/Quay___cast_iron_d1e85032.mat");
                Red = Paint("Paint_Red", new Color(0.78f, 0.1f, 0.08f), 0.35f);
                White = Paint("Paint_White", new Color(0.9f, 0.9f, 0.87f), 0.3f);
                Black = Paint("Paint_Black", new Color(0.05f, 0.05f, 0.06f), 0.25f);
                Green = Paint("Paint_Green", new Color(0.08f, 0.55f, 0.22f), 0.35f);
                Yellow = Paint("Paint_Yellow", new Color(0.92f, 0.7f, 0.08f), 0.3f);
                Roof = Paint("Paint_Roof", new Color(0.22f, 0.27f, 0.32f), 0.3f);
                Glass = Paint("Glass_Dark", new Color(0.05f, 0.08f, 0.1f), 0.9f);
                Wood = Existing("Materials/Pallet___weathered_wood_bfc51e54.mat");
                Carton = Paint("Cargo_Carton", new Color(0.72f, 0.56f, 0.36f), 0.2f);
                Tarp = Paint("Cargo_Tarp", new Color(0.15f, 0.35f, 0.6f), 0.3f);
                Grey = Paint("Paint_Grey", new Color(0.55f, 0.57f, 0.6f), 0.3f);
                // The lamps' faces (their glow set by PortDaylight as night comes) and the lighthouse's beam: an
                // additive cone fading along its length.
                Glow = Paint("Lamp_Glow", new Color(1f, 0.96f, 0.88f), 0.5f);
                Glow.EnableKeyword("_EMISSION");
                Glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                Beam = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Beam_Additive.mat");
                if (!Beam)
                {
                    Beam = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    AssetDatabase.CreateAsset(Beam, Folder + "/Beam_Additive.mat");
                }
                Beam.SetFloat("_Surface", 1f);
                Beam.SetFloat("_Blend", 2f);
                Beam.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                Beam.SetFloat("_DstBlend", (float)BlendMode.One);
                Beam.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                Beam.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                Beam.SetFloat("_ZWrite", 0f);
                Beam.SetFloat("_Cull", 0f);
                Beam.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                Beam.SetOverrideTag("RenderType", "Transparent");
                Beam.renderQueue = (int)RenderQueue.Transparent;
                Beam.SetTexture("_BaseMap", Texture("Beam_Fade", 64, (u, v) => Mathf.Pow(1f - v, 1.4f) * Mathf.Clamp01(v * 12f), normalMap: false));
                Beam.SetColor("_BaseColor", new Color(1f, 0.92f, 0.7f) * 0.35f);
                EditorUtility.SetDirty(Beam);
                Lamp = Paint("Lighthouse_Lamp", new Color(1f, 0.85f, 0.45f), 0.8f);
                Lamp.EnableKeyword("_EMISSION");
                Lamp.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.4f) * 4f);
                Lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

                // The sheds' corrugated walls: ribs drawn by a normal map.
                var ribs = Texture("Container_Ribs_Normal", 256, RibsNormal, normalMap: true);
                ShedWall = Paint("Shed_Wall", new Color(0.86f, 0.86f, 0.84f), 0.32f);
                ShedWall.SetTexture("_BumpMap", ribs);
                ShedWall.SetFloat("_BumpScale", 1.2f);
                ShedWall.SetFloat("_Metallic", 0.25f);
                ShedWall.EnableKeyword("_NORMALMAP");

                // The containers (their corrugation real): the art's container paints - a faded colour on the sheets,
                // the same darker on the frame - its worn painted-metal normal map, galvanised rods, ivory markings.
                var worn = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/Container_PaintedMetal_Normal_1K.png");
                (string name, Color color)[] paints =
                {
                    ("Teal", new Color(0.3f, 0.54f, 0.54f)), ("Rust", new Color(0.62f, 0.24f, 0.14f)),
                    ("Sand", new Color(0.78f, 0.68f, 0.5f)), ("Navy", new Color(0.16f, 0.22f, 0.4f)),
                    ("White", new Color(0.86f, 0.86f, 0.84f)), ("Orange", new Color(0.88f, 0.46f, 0.12f)),
                    ("Green", new Color(0.24f, 0.45f, 0.29f)),
                };
                Material Sheet(string name, Color color, float smoothness)
                {
                    var m = Paint(name, color, smoothness);
                    m.SetTexture("_BumpMap", worn);
                    m.SetFloat("_BumpScale", 0.6f);
                    m.SetFloat("_Metallic", 0.2f);
                    m.EnableKeyword("_NORMALMAP");
                    return m;
                }
                ContainerPaints = paints.Select(p => Sheet("Container_" + p.name, p.color, 0.35f)).ToArray();
                ContainerFrames = paints.Select(p => Sheet("Container_" + p.name + "_Frame", p.color * 0.72f, 0.4f)).ToArray();
                ContainerSteel = Existing("Materials/Galvanised___steel_bf181437.mat");
                ContainerMarks = Existing("Materials/Markings___ivory_e1270971.mat");

                var water = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/DriftWater.mat");
                if (!water)
                {
                    water = new Material(Shader.Find("CarParty/Drift Water"));
                    AssetDatabase.CreateAsset(water, Folder + "/DriftWater.mat");
                }
                water.SetTexture("_RippleNormal", Texture("Water_Ripples_Normal", 256, RipplesNormal, normalMap: true));
                water.SetTexture("_FoamNoise", Texture("Water_Foam_Noise", 256, FoamNoise, normalMap: false));
                Water = water;
            }

            internal static Material Existing(string path)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{Art}/{path}");
                if (!m) Debug.LogWarning($"[CarParty] Drift port: material {path} missing");
                return m;
            }

            // A copy of one of the art's materials (its textures) in another colour.
            internal static Material Tinted(string path, string name, Color color)
            {
                var source = Existing(path);
                string copyPath = $"{Folder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(copyPath);
                if (!m)
                {
                    m = source ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, copyPath);
                }
                m.SetColor("_BaseColor", color);
                EditorUtility.SetDirty(m);
                return m;
            }

            public static Material Paint(string name, Color color, float smoothness)
            {
                string path = $"{Folder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(m);
                return m;
            }

            // A tiling texture drawn by fill(u, v) once into PortGenerated (as a normal map: fill gives the height).
            static Texture2D Texture(string name, int size, Func<float, float, float> fill, bool normalMap)
            {
                string path = $"{Folder}/{name}.png";
                if (!File.Exists(path))
                {
                    var heights = new float[size, size];
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++) heights[x, y] = fill(x / (float)size, y / (float)size);
                    var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            if (normalMap)
                            {
                                float dx = heights[(x + 1) % size, y] - heights[(x - 1 + size) % size, y];
                                float dy = heights[x, (y + 1) % size] - heights[x, (y - 1 + size) % size];
                                var n = new Vector3(-dx * size * 0.5f, -dy * size * 0.5f, 1f).normalized;
                                tex.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));
                            }
                            else tex.SetPixel(x, y, Color.white * heights[x, y]);
                        }
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(path);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            // Eight ribs across, pressed in with rounded flanks (heights in metres-ish over the tile).
            static float RibsNormal(float u, float v)
            {
                float x = Mathf.Repeat(u * 8f, 1f);
                return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(x - 0.5f) - 0.12f) * 5f)) * 0.012f;
            }

            // Ripples: sines whose whole numbers of waves fit the tile, in every direction.
            static float RipplesNormal(float u, float v) => Waves(u, v, 23, 2, 9, 0.004f);

            static float FoamNoise(float u, float v)
            {
                float h = Waves(u, v, 41, 3, 14, 1f);
                return Mathf.Clamp01(h * 0.18f + 0.5f);
            }

            static float Waves(float u, float v, int seed, int fromFrequency, int toFrequency, float amplitude)
            {
                var random = new Random(seed);
                float h = 0f;
                for (int k = 0; k < 28; k++)
                {
                    int fx = random.Next(-toFrequency, toFrequency + 1), fy = random.Next(-toFrequency, toFrequency + 1);
                    float f = Mathf.Sqrt(fx * fx + fy * fy);
                    if (f < fromFrequency) continue;
                    float phase = (float)random.NextDouble() * Mathf.PI * 2f;
                    h += Mathf.Sin((fx * u + fy * v) * Mathf.PI * 2f + phase) * amplitude / f * fromFrequency;
                }
                return h;
            }

            public Mesh Mesh(MeshBuilder mb, string name, Color? color = null)
            {
                var mesh = new Mesh { name = name, indexFormat = mb.vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(mb.vertices);
                mesh.SetNormals(mb.normals);
                mesh.SetUVs(0, mb.uvs);
                if (color.HasValue) mesh.SetColors(Enumerable.Repeat(color.Value, mb.vertices.Count).ToList());
                mesh.SetTriangles(mb.triangles, 0);
                mesh.RecalculateBounds();
                if (mb.vertices.Count > 0) mesh.RecalculateTangents();
                meshes.Add(mesh);
                return mesh;
            }

            public void Add(Mesh mesh) => meshes.Add(mesh);

            Mesh container;

            /// <summary>The container (<see cref="ContainerPieces"/>): sheets, frame, rods, markings its four parts.</summary>
            public Mesh Container
            {
                get
                {
                    if (container) return container;
                    var t = Containers.Template;
                    var parts = new[] { t.sheets, t.frame, t.steel, t.marks };
                    var all = new MeshBuilder();
                    var starts = new List<int>();
                    foreach (var part in parts)
                    {
                        starts.Add(all.triangles.Count);
                        all.Append(part, Vector3.zero, Quaternion.identity);
                    }
                    container = new Mesh { name = "Container" };
                    container.SetVertices(all.vertices);
                    container.SetNormals(all.normals);
                    container.SetUVs(0, all.uvs);
                    container.subMeshCount = parts.Length;
                    for (int k = 0; k < parts.Length; k++)
                    {
                        int end = k + 1 < parts.Length ? starts[k + 1] : all.triangles.Count;
                        container.SetTriangles(all.triangles.GetRange(starts[k], end - starts[k]), k);
                    }
                    container.RecalculateBounds();
                    container.RecalculateTangents();
                    meshes.Add(container);
                    return container;
                }
            }

            /// <summary>The container's materials in one of its paints, part by part.</summary>
            public Material[] ContainerLook(int paint) => new[] { ContainerPaints[paint], ContainerFrames[paint], ContainerSteel, ContainerMarks };

            /// <summary>The meshes into one asset beside the materials (the scene refers to them there).</summary>
            public void Save(string path = MeshesPath)
            {
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(meshes[0], path);
                foreach (var mesh in meshes.Skip(1)) AssetDatabase.AddObjectToAsset(mesh, path);
                AssetDatabase.SaveAssets();
                Current = null;
            }
        }

        // ================= Pictures (to look at a build) =================

        /// <summary>Views of the map into <paramref name="folder"/>: from above, along the main straight, at the hairpin, the water.</summary>
        public static void Capture(string folder)
        {
            Directory.CreateDirectory(folder);
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(x => x.name.StartsWith(RootPrefix)).transform;
            var track = new Track(DriftPortTrack.Line(3f));
            Vector3 o = root.position;
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.farClipPlane = 1500f;
            camera.fieldOfView = 60f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            int start = track.SampleAt(DriftPortTrack.StartDistance);
            int hairpin = Enumerable.Range(0, track.Count).OrderByDescending(i => Mathf.Abs(track.turn[i])).First();

            void Shot(string name, Vector3 from, Vector3 at)
            {
                camera.transform.position = o + from;
                camera.transform.LookAt(o + at);
                const int w = 1280, h = 720;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }

            Shot("00_warmup", new Vector3(-150f, 230f, -390f), new Vector3(10f, 0f, 0f)); // materials made this frame draw wrong once
            Shot("01_overview", new Vector3(-150f, 230f, -390f), new Vector3(10f, 0f, 0f));
            Vector3 s = track.p[start], f = track.Dir(start);
            Shot("02_start_chase", s - f * 30f + Vector3.up * 3.2f, s + f * 20f + Vector3.up * 1f);
            Vector3 hp = track.p[hairpin];
            Shot("03_hairpin", hp + new Vector3(-30f, 25f, -40f), hp + new Vector3(0f, 0f, 25f));
            var ground = new Ground(track);
            var plan = PlanInfield(track, ground);
            Vector3 seaward = -plan.inward;
            Shot("04_water", track.At(start, 0f, 3f) + seaward * (Edge + 3f) + f * 20f, track.At(start, 0f, -2f) + seaward * (Edge + 30f) + f * 60f);
            Shot("06_ship", s + seaward * 20f - f * 30f + Vector3.up * 8f, s + seaward * 20f + f * 60f);
            Shot("07_lighthouse", new Vector3(200f, 12f, -40f), new Vector3(250f, 6f, 40f));
            // The loading bays mid-trip: the forklift lifting a load over the truck's bed.
            foreach (var bay in Object.FindObjectsByType<PortBay>()) bay.Show(16f + 13f + 6f);
            var bays = root.Find("Loading bays");
            if (bays && bays.childCount > 0)
            {
                var b = bays.GetChild(0);
                Shot("05_bay", b.TransformPoint(new Vector3(9f, 6f, -17f)) - o, b.TransformPoint(new Vector3(13f, 1.2f, 2f)) - o);
                Shot("05b_bay_round", b.TransformPoint(new Vector3(-30f, 25f, -40f)) - o, b.TransformPoint(new Vector3(6f, 0f, 0f)) - o);
            }
            // The cranes with their containers over the course, a truck round, a forklift run.
            foreach (var hoist in Object.FindObjectsByType<PortCraneHoist>()) hoist.Show(13f);
            if (plan.cranes.Count > 0)
            {
                var (at, fw) = plan.cranes[0];
                Shot("11_crane", at - fw * 40f + Vector3.up * 4f, at + Vector3.up * 14f);
            }
            if (plan.loops.Count > 0)
            {
                Vector2 l = plan.loops[0].center;
                Shot("12_truck_round", new Vector3(l.x - 30f, 16f, l.y - 32f), new Vector3(l.x, 1f, l.y));
            }
            if (plan.runs.Count > 0)
            {
                var (at, along) = plan.runs[0];
                foreach (var shuttle in Object.FindObjectsByType<PortShuttle>()) shuttle.Show(5.5f);
                Shot("13_forklift_run", at + new Vector3(along.z, 0f, -along.x) * 10f + along * 4f + Vector3.up * 5f, at + along * 8f + Vector3.up * 0.8f);
            }
            int lane = plan.corners.FirstOrDefault(i => plan.closed.Any(c => Vector3.Distance(c.from, track.p[i]) < 40f));
            Vector3 come = track.Dir(lane - 9);
            Shot("09_lane_chase", track.p[(lane - 14 + track.Count) % track.Count] - come * 8f + Vector3.up * 3f, track.p[lane] + Vector3.up * 1.5f);
            Shot("10_harbour_air", new Vector3(-20f, 120f, -190f), new Vector3(-20f, 0f, 10f));
            // At night: the daylight shown to this camera, then given back.
            var daylight = Object.FindFirstObjectByType<PortDaylight>();
            if (daylight)
            {
                daylight.Show(true, camera);
                Shot("14_night_overview", new Vector3(-150f, 230f, -390f), new Vector3(10f, 0f, 0f));
                Shot("15_night_start", s - f * 30f + Vector3.up * 3.2f, s + f * 20f + Vector3.up * 1f);
                Shot("16_night_lighthouse", new Vector3(200f, 12f, -40f), new Vector3(250f, 10f, 40f));
                Shot("17_night_harbour", new Vector3(-20f, 120f, -190f), new Vector3(-20f, 0f, 10f));
                daylight.Show(false, null);
            }
            camera.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            camera.orthographic = true;
            camera.orthographicSize = 230f;
            Shot("08_plan", new Vector3(10f, 400f, 10f), new Vector3(10f, 0f, 10.01f));
            Object.DestroyImmediate(camera.gameObject);
        }
    }
}
