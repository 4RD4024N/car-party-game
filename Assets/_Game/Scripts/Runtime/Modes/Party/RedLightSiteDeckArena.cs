using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The route of the red light's building site, in metres from the mode's centre: a zigzag of five legs, 360 m from the
    /// start line to the finish, with the start pen before it and the run-off after it on the same polyline. s is the
    /// distance along it (0 the start line, <see cref="Length"/> the finish), lateral the metres to the right of it.
    /// The Blender script (RedLightSiteDeck.py) paints the same road: keep the numbers in step.
    /// </summary>
    public static class RedLightSiteDeckRoute
    {
        public const float Length = 360f, HalfRoad = 12f, DeckHeight = 3f, RoadTop = 0.03f;
        public const float RampUpStart = 100f, DeckStart = 120f, DeckEnd = 240f, RampDownEnd = 260f;
        /// <summary>Further than this from the polyline a car is over or past the walls.</summary>
        public const float OffRouteDistance = 15.5f;

        const float Cos30 = 0.8660254f;
        static readonly float HalfZ = (320f * Cos30 + 40f) * 0.5f;

        // x, z of the nodes, and s at each.
        static readonly Vector2[] Nodes =
        {
            new(-50f - 16f, -HalfZ - 32f * Cos30),
            new(-30f, -HalfZ + 40f * Cos30),
            new(-50f, -HalfZ + 80f * Cos30),
            new(50f, -HalfZ + 280f * Cos30),
            new(30f, -HalfZ + 320f * Cos30),
            new(30f, HalfZ + 42f),
        };
        static readonly float[] Stations = { -32f, 40f, 80f, 280f, 320f, 402f };

        public static int NodeCount => Nodes.Length;
        public static float FinishZ => HalfZ;
        public static float FinishX => Nodes[4].x;

        static int LegAt(float s)
        {
            for (int i = 0; i < Nodes.Length - 2; i++)
                if (s <= Stations[i + 1]) return i;
            return Nodes.Length - 2;
        }

        static Vector2 Direction(int leg) => (Nodes[leg + 1] - Nodes[leg]).normalized;
        static Vector2 Right(Vector2 direction) => new(direction.y, -direction.x);

        /// <summary>The unit way forward at s, level.</summary>
        public static Vector3 Forward(float s)
        {
            Vector2 d = Direction(LegAt(s));
            return new Vector3(d.x, 0f, d.y);
        }

        /// <summary>The unit way to the right at s, level.</summary>
        public static Vector3 Rightward(float s)
        {
            Vector2 r = Right(Direction(LegAt(s)));
            return new Vector3(r.x, 0f, r.y);
        }

        /// <summary>Compass yaw of the way forward at s (degrees, 0 is +z).</summary>
        public static float Yaw(float s)
        {
            Vector2 d = Direction(LegAt(s));
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        }

        /// <summary>The top of what is driven on at s: the road, the ramps, the deck.</summary>
        public static float Height(float s)
        {
            if (s <= RampUpStart || s >= RampDownEnd) return RoadTop;
            if (s < DeckStart) return Mathf.Max(RoadTop, DeckHeight * (s - RampUpStart) / (DeckStart - RampUpStart));
            if (s <= DeckEnd) return DeckHeight;
            return Mathf.Max(RoadTop, DeckHeight * (RampDownEnd - s) / (RampDownEnd - DeckEnd));
        }

        /// <summary>The point at s, lateral to the right, on the surface. Straight frame of s's leg (no mitre).</summary>
        public static Vector3 Point(float s, float lateral)
        {
            int leg = LegAt(s);
            Vector2 d = Direction(leg);
            Vector2 p = Nodes[leg] + d * (s - Stations[leg]) + Right(d) * lateral;
            return new Vector3(p.x, Height(s), p.y);
        }

        /// <summary>The level point on the mitre line through node i, lateral off both legs that meet there.</summary>
        public static Vector3 Mitre(int node, float lateral)
        {
            Vector2 m;
            if (node == 0) m = Right(Direction(0));
            else if (node == Nodes.Length - 1) m = Right(Direction(node - 1));
            else
            {
                Vector2 a = Right(Direction(node - 1)), b = Right(Direction(node));
                m = (a + b) / (1f + Vector2.Dot(a, b));
            }
            Vector2 p = Nodes[node] + m * lateral;
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>
        /// Where a local point is along the route: s (below 0 in the pen, past <see cref="Length"/> over the finish),
        /// the metres to the right, and the distance from the polyline.
        /// </summary>
        public static float Project(Vector3 local, out float lateral, out float distance)
        {
            Vector2 at = new(local.x, local.z);
            float bestS = 0f;
            lateral = 0f;
            distance = float.MaxValue;
            for (int i = 0; i < Nodes.Length - 1; i++)
            {
                Vector2 d = Direction(i);
                Vector2 rel = at - Nodes[i];
                float along = Mathf.Clamp(Vector2.Dot(rel, d), 0f, Stations[i + 1] - Stations[i]);
                float gap = (rel - d * along).magnitude;
                if (gap >= distance) continue;
                distance = gap;
                bestS = Stations[i] + along;
                lateral = Vector2.Dot(rel, Right(d));
            }
            return bestS;
        }

        /// <summary>Metres from s to the next bend (a large number past the last).</summary>
        public static float ToBend(float s)
        {
            for (int i = 1; i < Nodes.Length - 1; i++)
                if (Stations[i] > s) return Stations[i] - s;
            return 1000f;
        }

        /// <summary>A car's place across the road in a row of eight (spawns, checkpoints).</summary>
        public static float RowLateral(int slot) => -9.45f + 2.7f * (Mathf.Abs(slot) % 8);

        public enum Piece { Pipe, Pallet, Stack }

        /// <summary>
        /// What stands on the road: never on a ramp, by a checkpoint's row (s of the checkpoint -12..+4) or in a load's
        /// sweep, and always with a gap of 8 m or more beside it.
        /// </summary>
        public static readonly (float s, float lateral, Piece piece, float yaw)[] Obstacles =
        {
            (24f, -6f, Piece.Pipe, 20f), (30f, 7f, Piece.Pallet, 35f),
            (58f, 6f, Piece.Pallet, 10f), (66f, -7f, Piece.Pipe, -15f),
            (130f, -8.5f, Piece.Stack, 0f), (150f, 8.5f, Piece.Stack, 0f), (162f, -3f, Piece.Pallet, 25f),
            (192f, 7f, Piece.Pallet, 50f), (226f, -7f, Piece.Stack, 0f),
            (276f, 6f, Piece.Pallet, 15f), (288f, -7f, Piece.Pipe, 30f), (314f, 6f, Piece.Pallet, 60f),
            (332f, -6f, Piece.Pipe, -20f), (345f, 6f, Piece.Pallet, 40f),
        };

        public static float HalfWidthOf(Piece piece) => piece == Piece.Stack ? 2.5f : 1.7f;
    }

    /// <summary>
    /// Builds the site on every machine: the yard with its painted haul road, walls round the road, the ramps and the
    /// scaffold deck (rails, and an invisible wall to 3.5 m above it), what stands on the road, the two tower cranes
    /// with their loads, and the half-built town round it. The cranes run on <see cref="RedLightSiteDeckRig"/>.
    /// </summary>
    public static class RedLightSiteDeckArena
    {
        static readonly Color Dirt = new(0.55f, 0.47f, 0.34f);
        static readonly Color SiteWall = new(0.85f, 0.45f, 0.1f);
        static readonly Color Steel = new(0.6f, 0.6f, 0.58f);
        static readonly Color Timber = new(0.69f, 0.48f, 0.27f);
        static readonly Color CraneYellow = new(0.96f, 0.8f, 0.1f);
        static readonly Color Dark = new(0.16f, 0.16f, 0.18f);

        const float RailLateral = RedLightSiteDeckRoute.HalfRoad + 0.2f;
        const float WallLateral = RedLightSiteDeckRoute.HalfRoad + 0.6f;
        const float MastTop = 44.02f;
        const float RampTilt = 8.5308f; // atan(3 / 20)

        public static RedLightSiteDeckRig Build(Transform root, Vector3 center, Material railMaterial)
        {
            var rig = root.gameObject.AddComponent<RedLightSiteDeckRig>();
            Ground(root, center);
            Walls(root, center);
            Deck(root, center);
            LightRails(root, center, railMaterial);
            Obstacles(root, center);
            Checkpoints(root, center);
            Paint(root, center);
            Crane(root, center, rig, 205f, 40f, -24f, 9f, 0f);
            Crane(root, center, rig, 300f, 36f, 24f, 7f, 1.7f);
            Town(root, center, rig);
            Shell(root, center);
            return rig;
        }

        // ================= Ground =================

        static void Ground(Transform root, Vector3 center)
        {
            // The yard's model carries the dirt and the painted road; its top paint is at +0.07.
            ArenaKit.Box(root, "SiteDeckYard", center + new Vector3(0f, -0.465f, 30f), new Vector3(520f, 1.07f, 660f), Dirt, collider: false, art: "RedLightSiteDeckYard");
            // What the wheels run on: level with the road's paint.
            Solid(root, "SiteDeckGround", center + new Vector3(0f, RedLightSiteDeckRoute.RoadTop - 1f, 30f), new Vector3(520f, 2f, 660f), Quaternion.identity);
            // The land below the raised yard, into the haze.
            ArenaKit.Box(root, "SiteDeckSkirt", center + new Vector3(0f, -30f, 30f), new Vector3(2600f, 1f, 2600f), new Color(0.6f, 0.52f, 0.4f), collider: false);
        }

        static void Solid(Transform parent, string name, Vector3 middle, Vector3 size, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(middle, rotation);
            go.AddComponent<BoxCollider>().size = size;
        }

        // ================= Walls =================

        static void Walls(Transform root, Vector3 center)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float l = side * WallLateral;
                WallRun(root, center + RedLightSiteDeckRoute.Mitre(0, l), center + RedLightSiteDeckRoute.Mitre(1, l), side);
                WallRun(root, center + RedLightSiteDeckRoute.Mitre(1, l), center + RedLightSiteDeckRoute.Mitre(2, l), side);
                WallRun(root, center + RedLightSiteDeckRoute.Mitre(2, l), center + Level(RedLightSiteDeckRoute.Point(RedLightSiteDeckRoute.RampUpStart, l)), side);
                WallRun(root, center + Level(RedLightSiteDeckRoute.Point(RedLightSiteDeckRoute.RampDownEnd, l)), center + RedLightSiteDeckRoute.Mitre(3, l), side);
                WallRun(root, center + RedLightSiteDeckRoute.Mitre(3, l), center + RedLightSiteDeckRoute.Mitre(4, l), side);
                WallRun(root, center + RedLightSiteDeckRoute.Mitre(4, l), center + RedLightSiteDeckRoute.Mitre(5, l), side);
            }
            // The two ends, across the road. Their inner faces look down the road.
            float across = WallLateral + 0.6f;
            Vector3 backOut = -RedLightSiteDeckRoute.Forward(-32f) * 0.6f;
            WallRun(root, center + RedLightSiteDeckRoute.Mitre(0, -across) + backOut, center + RedLightSiteDeckRoute.Mitre(0, across) + backOut, 1f);
            Vector3 endOut = RedLightSiteDeckRoute.Forward(402f) * 0.6f;
            WallRun(root, center + RedLightSiteDeckRoute.Mitre(5, across) + endOut, center + RedLightSiteDeckRoute.Mitre(5, -across) + endOut, 1f);

            // A striped drum on each corner closes the mitre's wedge between two wall runs.
            for (int node = 1; node <= 4; node++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 at = center + RedLightSiteDeckRoute.Mitre(node, side * WallLateral);
                    ArenaKit.Box(root, "SiteDeckCorner", at + Vector3.up * 1.39f, new Vector3(1.8f, 2.8f, 1.8f), SiteWall, art: "RedLightSiteDeckPost");
                }
        }

        static Vector3 Level(Vector3 v) => new(v.x, 0f, v.z);

        // Pieces of about 10 m laid end to end (no overlap), every other a hair thinner so no faces can meet.
        static void WallRun(Transform root, Vector3 from, Vector3 to, float side)
        {
            Vector3 run = to - from;
            float length = run.magnitude;
            Vector3 forward = run / length;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 10f));
            float each = length / pieces;
            for (int i = 0; i < pieces; i++)
                ArenaKit.Box(root, "Wall", from + forward * ((i + 0.5f) * each) + Vector3.up * 1.2f, new Vector3(i % 2 == 0 ? 1.2f : 1.194f, 2.4f, each),
                    SiteWall, Quaternion.Euler(0f, side > 0f ? yaw : yaw + 180f, 0f), art: "RedLightSiteWall");
        }

        // ================= The deck =================

        static void Deck(Transform root, Vector3 center)
        {
            const float s0 = RedLightSiteDeckRoute.DeckStart, s1 = RedLightSiteDeckRoute.DeckEnd;
            float yaw = RedLightSiteDeckRoute.Yaw(180f);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 Road(float s, float lateral) => center + Level(RedLightSiteDeckRoute.Point(s, lateral));

            // The boards, one collider under all the tiles, flush with their top at +3 m.
            for (float s = s0; s < s1 - 1f; s += 10f)
            {
                ArenaKit.Box(root, "DeckTile", Road(s + 5f, 0f) + Vector3.up * 1.5f, new Vector3(24f, 3f, 10f), Timber, turn, collider: false, art: "RedLightSiteDeckScaffold");
                foreach (float side in new[] { -1f, 1f })
                    ArenaKit.Box(root, "DeckRail", Road(s + 5f, side * RailLateral) + Vector3.up * 3.6f, new Vector3(0.4f, 1.2f, 10f), SiteWall, turn, collider: false, art: "RedLightSiteDeckRail");
            }
            Solid(root, "DeckSlab", Road(180f, 0f) + Vector3.up * 2.5f, new Vector3(24f, 1f, s1 - s0), turn);

            // The ramps, the wedge's model over a tilted slab whose top runs exactly from the road to the deck's edge.
            float rampLength = Mathf.Sqrt(20f * 20f + 3f * 3f);
            Quaternion up = Quaternion.Euler(-RampTilt, yaw, 0f), down = Quaternion.Euler(RampTilt, yaw, 0f);
            Solid(root, "RampUp", Road(110f, 0f) + Vector3.up * 1.5f - up * Vector3.up * 0.5f, new Vector3(24f, 1f, rampLength), up);
            Solid(root, "RampDown", Road(250f, 0f) + Vector3.up * 1.5f - down * Vector3.up * 0.5f, new Vector3(24f, 1f, rampLength), down);
            Quaternion back = Quaternion.Euler(0f, yaw + 180f, 0f);
            ArenaKit.Box(root, "RampUpArt", Road(110f, 0f) + Vector3.up * 1.5f, new Vector3(24f, 3f, 20f), Timber, turn, collider: false, art: "RedLightSiteDeckRamp");
            ArenaKit.Box(root, "RampDownArt", Road(250f, 0f) + Vector3.up * 1.5f, new Vector3(24f, 3f, 20f), Timber, back, collider: false, art: "RedLightSiteDeckRamp");
            foreach (float side in new[] { -1f, 1f })
            {
                ArenaKit.Box(root, "RampRail", Road(110f, side * RailLateral) + Vector3.up * 2.1f, new Vector3(0.4f, 4.2f, 20f), SiteWall, turn, collider: false, art: "RedLightSiteDeckRampRail");
                ArenaKit.Box(root, "RampRail", Road(250f, side * RailLateral) + Vector3.up * 2.1f, new Vector3(0.4f, 4.2f, 20f), SiteWall, back, collider: false, art: "RedLightSiteDeckRampRail");
                // The rails' real stop: from the ground to 3.5 m above the deck, all along ramps and deck, flush with the road's edge.
                Solid(root, "DeckStop", Road(180f, side * WallLateral) + Vector3.up * 3.25f, new Vector3(1.2f, 6.5f, RedLightSiteDeckRoute.RampDownEnd - RedLightSiteDeckRoute.RampUpStart), turn);
            }
        }

        // ================= The light rail =================

        // One unbroken band on top of the walls and rails, mitred at the bends, climbing with the ramps: it shows the
        // light from anywhere on the road.
        static void LightRails(Transform root, Vector3 center, Material material)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (float side in new[] { -1f, 1f })
            {
                (Vector3 a, Vector3 b) M(int node, float y) => (Up(RedLightSiteDeckRoute.Mitre(node, side * RailLateral - 0.2f), y), Up(RedLightSiteDeckRoute.Mitre(node, side * RailLateral + 0.2f), y));
                (Vector3 a, Vector3 b) S(float s, float y) => (Up(RedLightSiteDeckRoute.Point(s, side * RailLateral - 0.2f), y), Up(RedLightSiteDeckRoute.Point(s, side * RailLateral + 0.2f), y));
                var stations = new[]
                {
                    M(0, 2.4f), M(1, 2.4f), M(2, 2.4f),
                    S(RedLightSiteDeckRoute.RampUpStart, 2.4f), S(RedLightSiteDeckRoute.DeckStart, 4.2f),
                    S(RedLightSiteDeckRoute.DeckEnd, 4.2f), S(RedLightSiteDeckRoute.RampDownEnd, 2.4f),
                    M(3, 2.4f), M(4, 2.4f), M(5, 2.4f),
                };
                for (int i = 0; i < stations.Length - 1; i++)
                {
                    var (a0, b0) = stations[i];
                    var (a1, b1) = stations[i + 1];
                    Vector3 lift = Vector3.up * 0.26f;
                    Quad(vertices, triangles, a0 + lift, a1 + lift, b1 + lift, b0 + lift, Vector3.up);
                    Quad(vertices, triangles, a0, a1, a1 + lift, a0 + lift, a0 - b0);
                    Quad(vertices, triangles, b0, b1, b1 + lift, b0 + lift, b0 - a0);
                }
            }
            var mesh = new Mesh { name = "SiteDeckLightRail" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("LightRail");
            go.transform.SetParent(root, false);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Vector3 Up(Vector3 v, float y) => new(v.x, y, v.z);

        // Its own four corners, wound to face the way asked.
        static void Quad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            int first = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            // Unity's front faces wind clockwise: the cross of the first two edges is the face's outward normal.
            bool asIs = Vector3.Dot(Vector3.Cross(b - a, c - a), facing) > 0f;
            if (asIs) triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            else triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }

        // ================= On the road =================

        static void Obstacles(Transform root, Vector3 center)
        {
            foreach (var (s, lateral, piece, yaw) in RedLightSiteDeckRoute.Obstacles)
            {
                Vector3 foot = center + RedLightSiteDeckRoute.Point(s, lateral);
                Quaternion turn = Quaternion.Euler(0f, RedLightSiteDeckRoute.Yaw(s) + yaw, 0f);
                // Each sinks 1 cm, so its base never lies on the surface's plane.
                switch (piece)
                {
                    case RedLightSiteDeckRoute.Piece.Pipe:
                        ArenaKit.Box(root, "Pipe", foot + Vector3.up * 1.19f, new Vector3(2.4f, 2.4f, 4f), Steel, turn, art: "RedLightSitePipe");
                        break;
                    case RedLightSiteDeckRoute.Piece.Pallet:
                        ArenaKit.Box(root, "Pallet", foot + Vector3.up * 0.79f, new Vector3(3f, 1.6f, 3f), new Color(0.71f, 0.33f, 0.24f), turn, art: "RedLightSitePallet");
                        break;
                    default:
                        ArenaKit.Box(root, "Stack", foot + Vector3.up * 0.79f, new Vector3(5f, 1.6f, 1.6f), Timber, turn, art: "RedLightSiteDeckStack");
                        break;
                }
            }
        }

        // The quarter lines are checkpoints: a chequered flag on a post at each edge, standing at the surface's height.
        static void Checkpoints(Transform root, Vector3 center)
        {
            for (int q = 1; q < 4; q++)
            {
                float s = q * RedLightSiteDeckRoute.Length / 4f;
                float yaw = RedLightSiteDeckRoute.Yaw(s);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                float bottom = RedLightSiteDeckRoute.Height(s) > 1f ? RedLightSiteDeckRoute.DeckHeight : 0f;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 at = center + Level(RedLightSiteDeckRoute.Point(s, side * WallLateral)) + Vector3.up * bottom;
                    ArenaKit.Box(root, "CheckpointPost", at + Vector3.up * 3.2f, new Vector3(0.3f, 4f, 0.3f), new Color(0.15f, 0.15f, 0.17f), turn, collider: false);
                    for (int k = 0; k < 4; k++)
                        for (int r = 0; r < 2; r++)
                        {
                            Vector3 flag = center + Level(RedLightSiteDeckRoute.Point(s, side * (WallLateral - 0.5f - k * 0.5f))) + Vector3.up * (bottom + 4.6f + r * 0.5f);
                            ArenaKit.Box(root, "CheckpointFlag", flag, new Vector3(0.5f, 0.5f, 0.05f), (k + r) % 2 == 0 ? Color.white : new Color(0.1f, 0.1f, 0.1f), turn, collider: false);
                        }
                }
            }
        }

        // The deck's own paint (the road's is in the yard's model), 2 cm over the boards.
        static void Paint(Transform root, Vector3 center)
        {
            float yaw = RedLightSiteDeckRoute.Yaw(180f);
            var marks = new FlatMarks();
            float y = RedLightSiteDeckRoute.DeckHeight + 0.02f;
            marks.Add(new Color(0.95f, 0.8f, 0.2f), center + Up(RedLightSiteDeckRoute.Point(180f, 0f), y), 23f, 0.6f, yaw);
            for (float s = RedLightSiteDeckRoute.DeckStart + 4f; s < RedLightSiteDeckRoute.DeckEnd - 2f; s += 8f)
                if (Mathf.Abs(s + 1.5f - 180f) > 4f)
                    marks.Add(new Color(0.93f, 0.93f, 0.9f), center + Up(RedLightSiteDeckRoute.Point(s + 1.5f, 0f), y), 0.28f, 3f, yaw);
            marks.Build(root);
        }

        // ================= The cranes =================

        // A tower beside the road (along metres back up the road, lateral to the side, from where its load crosses at s),
        // its load hung at the arm's radius and swung so it runs between lateral -6.5 and +6.5: a gap of 4 m stays beside
        // the road's edge at either end of the swing (no car is pinned against a rail), and the load never meets a rail.
        static void Crane(Transform root, Vector3 center, RedLightSiteDeckRig rig, float s, float along, float lateral, float period, float phase)
        {
            Vector3 cross = Level(RedLightSiteDeckRoute.Point(s, 0f));
            Vector3 forward = RedLightSiteDeckRoute.Forward(s), rightward = RedLightSiteDeckRoute.Rightward(s);
            Vector3 towerLocal = cross - forward * along + rightward * lateral;
            float radius = Mathf.Sqrt(along * along + lateral * lateral);

            float YawTo(float at)
            {
                float offset = at - lateral;
                float ahead = Mathf.Sqrt(radius * radius - offset * offset);
                Vector3 to = forward * ahead + rightward * offset;
                return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }

            const float reach = 6.5f;
            float yawA = YawTo(-reach), yawB = YawTo(reach);
            float swing = Mathf.DeltaAngle(yawA, yawB) * 0.5f;
            float middle = yawA + swing;

            Vector3 tower = center + towerLocal;
            Prop(root, "CraneMast", tower, new Vector3(6f, 44f, 6f), CraneYellow, 0f, "RedLightSiteDeckMast");

            // The turning top: arm, trolley and cable all hang from one pivot.
            var pivot = new GameObject("CranePivot").transform;
            pivot.SetParent(root, false);
            pivot.SetPositionAndRotation(tower + Vector3.up * MastTop, Quaternion.Euler(0f, middle, 0f));
            Quaternion turn = pivot.rotation;
            ArenaKit.Box(pivot, "CraneJib", pivot.position + turn * new Vector3(0f, 3.5f, 20f), new Vector3(4f, 7f, 72f), CraneYellow, turn, collider: false, art: "RedLightSiteDeckJib");
            Vector3 trolley = pivot.position + turn * new Vector3(0f, 0f, radius);
            ArenaKit.Box(pivot, "CraneHook", trolley + Vector3.up * -0.7f, new Vector3(2f, 1.6f, 2.5f), Dark, turn, collider: false, art: "RedLightSiteDeckHook");

            float loadMiddleY = RedLightSiteDeckRoute.Height(s) + 0.5f + 1f; // its underside 50 cm over the surface: no car goes under
            float loadTop = loadMiddleY + 1f;
            float cableTop = trolley.y - 1.5f;
            float cableBottom = center.y + loadTop;
            ArenaKit.Box(pivot, "CraneCable", new Vector3(trolley.x, (cableTop + cableBottom) * 0.5f, trolley.z), new Vector3(0.14f, cableTop - cableBottom, 0.14f), Dark, turn, collider: false);

            // The load is the only part a car can touch: a kinematic body moved in the physics step.
            var load = new GameObject("CraneLoad");
            load.transform.SetParent(root, false);
            load.transform.SetPositionAndRotation(tower + Quaternion.Euler(0f, middle, 0f) * Vector3.forward * radius + Vector3.up * (loadMiddleY), turn);
            load.AddComponent<BoxCollider>().size = new Vector3(3f, 2f, 3f);
            var body = load.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var view = ArenaKit.Box(load.transform, "CraneLoadArt", load.transform.position, new Vector3(3f, 2f, 3f), new Color(0.85f, 0.7f, 0.2f), turn, collider: false, art: "RedLightSiteDeckLoad");

            rig.AddCrane(pivot, body, view.transform, tower, radius, center.y + loadMiddleY, middle, swing, period, phase);

            // A red lamp on the arm's nose and one on the counter arm, for the skyline.
            rig.AddBeacon(ArenaKit.Box(pivot, "CraneLamp", pivot.position + turn * new Vector3(0f, 1f, 56f), Vector3.one * 0.5f, Color.red, turn, collider: false));
            rig.AddBeacon(ArenaKit.Box(pivot, "CraneLamp", pivot.position + turn * new Vector3(0f, 7.3f, 0f), Vector3.one * 0.5f, Color.red, turn, collider: false));
        }

        // ================= The town round it =================

        static GameObject Prop(Transform root, string name, Vector3 at, Vector3 size, Color colour, float yaw, string art)
        {
            var go = ArenaKit.Box(root, name, at + Vector3.up * size.y * 0.5f, size, colour, Quaternion.Euler(0f, yaw, 0f), collider: false, art: art);
            if (!ArenaKit.HasModel(art)) go.SetActive(false);
            return go;
        }

        static void Town(Transform root, Vector3 center, RedLightSiteDeckRig rig)
        {
            Color concrete = new(0.65f, 0.65f, 0.62f);
            // The half-built blocks on the skyline; the first has the goods hoist on its face to the deck.
            foreach (var (x, z, k, yaw) in new[]
                     {
                         (-78f, 30f, 1f, 0f), (-110f, -40f, 0.85f, 90f), (95f, -40f, 1.1f, 0f), (120f, 60f, 0.9f, 90f), (-80f, 130f, 1f, 180f),
                         (105f, 170f, 1.15f, 90f), (95f, 245f, 0.9f, 0f), (-30f, 275f, 1.2f, 90f), (40f, 310f, 1f, 0f), (-140f, -150f, 1f, 180f),
                         (30f, -190f, 0.9f, 0f), (60f, -120f, 0.85f, 90f), (-60f, 215f, 0.9f, 0f),
                     })
                Prop(root, "Block", center + new Vector3(x, 0f, z), new Vector3(34f, 40f, 34f) * k, concrete, yaw, "RedLightSiteDeckBlock");

            Vector3 hoistAt = center + new Vector3(-78f + 17f + 1.8f, 0f, 30f);
            foreach (float s in new[] { -1.3f, 1.3f })
                ArenaKit.Box(root, "HoistRail", hoistAt + new Vector3(-1.6f, 19f, s), new Vector3(0.2f, 38f, 0.2f), Dark, collider: false);
            var hoist = Prop(root, "Hoist", hoistAt, new Vector3(3f, 3f, 3f), new Color(0.9f, 0.7f, 0.1f), 0f, "RedLightSiteDeckHoist");
            rig.AddHoist(hoist.transform, center.y + 1.5f, center.y + 34f);

            // Far cranes standing idle, for the skyline.
            foreach (var (x, z, yaw) in new[] { (-40f, 100f, 40f), (90f, -140f, 210f), (120f, 215f, 130f) })
                Prop(root, "FarCrane", center + new Vector3(x, 0f, z), new Vector3(24f, 60f, 24f), CraneYellow, yaw, "RedLightSiteCrane");

            // Close by the road, seen over the walls: cabins, a turning mixer, gravel, diggers, more scaffold.
            RoadProp(root, center, "Cabin", 60f, 24f, new Vector3(9f, 3.2f, 3f), Color.white, 90f, "RedLightSiteDeckCabin");
            RoadProp(root, center, "Cabin", 30f, -24f, new Vector3(9f, 3.2f, 3f), Color.white, 80f, "RedLightSiteDeckCabin");
            RoadProp(root, center, "Cabin", 345f, 24f, new Vector3(9f, 3.2f, 3f), Color.white, -90f, "RedLightSiteDeckCabin");
            Mixer(root, center, rig, 150f, 22f);
            Mixer(root, center, rig, 300f, -22f);
            RoadProp(root, center, "Gravel", 90f, -26f, new Vector3(12f, 6f, 12f), Dirt, 40f, "QuarryGravelPile");
            RoadProp(root, center, "Gravel", 215f, 26f, new Vector3(10f, 5f, 10f), Dirt, 200f, "QuarryGravelPile");
            RoadProp(root, center, "Gravel", 275f, -30f, new Vector3(11f, 5.5f, 11f), Dirt, 110f, "QuarryGravelPile");
            RoadProp(root, center, "Digger", 120f, 24f, new Vector3(4.5f, 5f, 9f), CraneYellow, 60f, "QuarryExcavator");
            RoadProp(root, center, "Digger", 340f, -22f, new Vector3(4.5f, 5f, 9f), CraneYellow, 250f, "QuarryExcavator");
            RoadProp(root, center, "Scaffold", 140f, 28f, new Vector3(20f, 20f, 6f), Steel, 30f, "RedLightSiteScaffold");
            RoadProp(root, center, "Scaffold", 210f, -32f, new Vector3(20f, 20f, 6f), Steel, 210f, "RedLightSiteScaffold");
        }

        static GameObject RoadProp(Transform root, Vector3 center, string name, float s, float lateral, Vector3 size, Color colour, float yaw, string art) =>
            Prop(root, name, center + Level(RedLightSiteDeckRoute.Point(s, lateral)), size, colour, RedLightSiteDeckRoute.Yaw(s) + yaw, art);

        static void Mixer(Transform root, Vector3 center, RedLightSiteDeckRig rig, float s, float lateral)
        {
            float yaw = RedLightSiteDeckRoute.Yaw(s) + 90f;
            RoadProp(root, center, "Mixer", s, lateral, new Vector3(3f, 2.6f, 3f), new Color(0.85f, 0.45f, 0.1f), 90f, "RedLightSiteDeckMixer");
            Vector3 at = center + Level(RedLightSiteDeckRoute.Point(s, lateral)) + Vector3.up * 2.05f;
            var drum = ArenaKit.Box(root, "MixerDrum", at, new Vector3(2f, 2f, 2f), new Color(0.85f, 0.45f, 0.1f), Quaternion.Euler(35f, yaw, 0f), collider: false, art: "RedLightSiteDeckDrum");
            if (!ArenaKit.HasModel("RedLightSiteDeckDrum")) drum.SetActive(false);
            rig.AddSpinner(drum.transform);
        }

        // ================= The shell =================

        // No renderer, only stops a car launched past the walls (the mode's off-route check puts it back). The far side
        // stops short of the watcher's stand, and a ceiling closes it under the cranes' arms.
        static void Shell(Transform root, Vector3 center)
        {
            const float halfX = 100f, z0 = -215f, z1 = 217f, height = 30f, thick = 2f;
            float midZ = (z0 + z1) * 0.5f, lengthZ = z1 - z0;
            Vector3 up = Vector3.up * (height * 0.5f - 2f);
            Solid(root, "Shell", center + new Vector3(-halfX, 0f, midZ) + up, new Vector3(thick, height, lengthZ + thick), Quaternion.identity);
            Solid(root, "Shell", center + new Vector3(halfX, 0f, midZ) + up, new Vector3(thick, height, lengthZ + thick), Quaternion.identity);
            Solid(root, "Shell", center + new Vector3(0f, 0f, z0) + up, new Vector3(halfX * 2f + thick, height, thick), Quaternion.identity);
            Solid(root, "Shell", center + new Vector3(0f, 0f, z1) + up, new Vector3(halfX * 2f + thick, height, thick), Quaternion.identity);
            Solid(root, "ShellCeiling", center + new Vector3(0f, height - 2f + 0.5f, midZ), new Vector3(halfX * 2f + thick, 1f, lengthZ + thick), Quaternion.identity);
        }
    }
}
