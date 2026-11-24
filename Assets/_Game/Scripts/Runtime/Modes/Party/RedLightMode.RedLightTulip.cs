using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The red light's <b>Lale Bahçeleri</b>, built in code on every machine alike: Dutch tulip fields on a spring morning.
    /// The road (<see cref="RedLightTulipRoute"/>) is an S of klinker brick over a straight canal, 360 m to the finish like
    /// every strip, and each crossing closes to one single-lane white bridge (the first a drawbridge). The fences are low so
    /// the fields and the mill stay in view: a picket fence and the canal's rail at 1.2 m, each with an unseen collider to
    /// 2.4 m, a shell round the lot, and <see cref="TulipOut"/> brings back anything that leaves the road all the same.
    /// The mill past the finish is the watcher: its sails race on green and stand still on red (<see cref="RedLightTulipRig"/>).
    /// <para>All placement is arithmetic on the route, nothing random, so every machine builds the same.</para>
    /// </summary>
    public partial class RedLightMode
    {
        /// <summary>This map's number in the mode's list (it takes the place of the old city avenue).</summary>
        const int TulipArena = 1;
        /// <summary>The screen name, for the mode's name list.</summary>
        const string TulipArenaName = "Lale Bahçeleri";

        const float TulipLaneWidth = 5f;
        const int TulipLanes = 4;

        static Color TulipHex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static readonly Color TulipGrass = TulipHex(0x579940), TulipFarGrass = TulipHex(0x4C7A38), TulipRoadColor = TulipHex(0x8A8A85), // grey cobbles on the Stone cell: a red brick road fought the red light (map revision)
           
            TulipWater = TulipHex(0x79C3E8), TulipFenceWhite = TulipHex(0xF2F2F7), TulipDark = TulipHex(0x26262E);

        // Rock on the road: where (along, to the right), and which. None within reach of a checkpoint or a bridge funnel.
        const int TulipBike = 0, TulipCart = 1, TulipCrates = 2;
        static readonly (float s, float lateral, int kind)[] TulipObstacles =
        {
            (26f, -6f, TulipCart), (38f, 5f, TulipBike), (52f, -2f, TulipCrates), (70f, 6f, TulipBike),
            (143f, -6f, TulipCrates), (150f, 5f, TulipBike), (160f, -1f, TulipCart),
            (188f, -6f, TulipBike), (198f, 5f, TulipCrates), (208f, -1f, TulipBike), (220f, 6f, TulipCart),
            (282f, -6f, TulipBike), (292f, 4f, TulipCrates), (303f, -2f, TulipCart), (316f, 6f, TulipBike),
            (330f, -6f, TulipCrates), (342f, 2f, TulipBike),
        };

        static float TulipObstacleHalf(int kind) => kind == TulipBike ? 2f : kind == TulipCart ? 1.5f : 1.1f;

        // Farms and far mills: nothing of the fields grows on them (x, z, yaw).
        static readonly (float x, float z, float yaw)[] TulipFarms = { (-24f, 6f, 90f), (17f, 6f, -90f), (25f, -87.5f, 0f), (-17f, 92f, 90f), (75f, 60f, -90f), (-85f, -40f, 90f) };
        static readonly (float x, float z, float yaw)[] TulipFarMills = { (68f, -37f, -60f), (95f, 118f, -130f), (-110f, 40f, 75f) };

        // The pockets of the S and the strips beside the road, where the big grid has no room: middle x, z, size x, z.
        static readonly (float x, float z, float sizeX, float sizeZ)[] TulipPockets =
        {
            // Between the west road and the canal: long and narrow.
            (-16.5f, -172f, 15f, 40f), (-16.5f, -130f, 15f, 40f), (-16.5f, -88f, 15f, 40f), (-16.5f, 123f, 15f, 40f),
            // Between the canal and the east: south of the first crossing, north of the second (a farm's yard at z -87.5).
            (25f, -162.5f, 32f, 24f), (25f, -137.5f, 32f, 24f), (25f, -112.5f, 32f, 24f), (25f, -62.5f, 32f, 24f),
            (25f, 67.5f, 32f, 15f), (25f, 87.5f, 32f, 24f), (25f, 112.5f, 32f, 24f), (25f, 137.5f, 32f, 24f), (25f, 162.5f, 32f, 24f),
            // Inside the big bend on the west.
            (-44.5f, -7f, 21f, 24f), (-44.5f, 18f, 21f, 24f),
        };

        // Beside the outer road, x either way, at each of the big grid's z, where that left a gap.
        const float TulipBandX = 70f, TulipBandWidth = 28f;

        RedLightTulipRig tulipRig;

        static Vector2 TulipLocal2(Vector3 local) => new(local.x, local.z);
        Vector3 TulipWorld(Vector2 local, float y = 0f) => center + new Vector3(local.x, y, local.y);
        Vector3 TulipWorld(float s, float lateral, float y = 0f) => TulipWorld(RedLightTulipRoute.Point(s, lateral), y);
        static float TulipLane(int lane) => (lane + 0.5f) * TulipLaneWidth - TulipLaneWidth * TulipLanes * 0.5f;

        // ================= What the mode asks of the route =================

        /// <summary>A car's place along the road in the strip's terms: -HalfLength at the start line, +HalfLength at the finish.</summary>
        float TulipAlong(Vector3 world)
        {
            Vector3 local = world - center;
            RedLightTulipRoute.Locate(TulipLocal2(local), out float s, out _);
            return s / RedLightTulipRoute.Finish * length - HalfLength;
        }

        /// <summary>Off the road altogether (over a fence, in the canal): back to its last checkpoint.</summary>
        bool TulipOut(Vector3 world)
        {
            Vector3 local = world - center;
            if (local.y < -1.2f) return true;
            RedLightTulipRoute.Locate(TulipLocal2(local), out float s, out float lateral);
            return Mathf.Abs(lateral) > RedLightTulipRoute.HalfWidth(s) + 3f || s < -RedLightTulipRoute.RunUp - 3f || s > RedLightTulipRoute.Finish + RedLightTulipRoute.RunOut + 3f;
        }

        Pose TulipSpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            float s = Mathf.Max(-6f - (i / TulipLanes) * 7f, -RedLightTulipRoute.RunUp + 3f);
            return new Pose(TulipWorld(s, TulipLane(i % TulipLanes), 0.6f), Quaternion.Euler(0f, RedLightTulipRoute.YawDegrees(s), 0f));
        }

        /// <summary>Just short of quarter line <paramref name="quarter"/> (1..3), in the car's lane, facing on along the road.</summary>
        Pose TulipCheckpointPose(int quarter, int lane)
        {
            float s = quarter * RedLightTulipRoute.Finish * 0.25f - 4f;
            float lateral = TulipLane(Mathf.Abs(lane) % TulipLanes);
            return new Pose(TulipWorld(s, lateral, 0.6f), Quaternion.Euler(0f, RedLightTulipRoute.YawDegrees(s), 0f));
        }

        /// <summary>A point just past the finish line, in the middle of the road.</summary>
        Vector3 TulipFinishPoint => TulipWorld(RedLightTulipRoute.Finish + 8f, 0f);

        // ================= Bots (host) =================

        /// <summary>
        /// A bot on green or racing an amber: on along the road, in the lane it is in where that is free, into the single
        /// lane at a bridge, round what stands on the road, slowed for the bends and bridges in good time.
        /// </summary>
        BotGoal TulipBotDrive(Vector3 position, float boldness, float reaction)
        {
            RedLightTulipRoute.Locate(TulipLocal2(position - center), out float s, out float lateral);
            float toSlow = RedLightTulipRoute.ToSlowZone(s);
            bool bend = toSlow < 14f;
            float look = bend ? 10f : 20f;

            // The narrowest the road gets from here to a little past the point it aims at.
            float narrowest = RedLightTulipRoute.HalfWidth(s);
            for (float d = 4f; d <= look + 8f; d += 4f)
                narrowest = Mathf.Min(narrowest, RedLightTulipRoute.HalfWidth(s + d));
            float keep = Mathf.Max(0.4f, narrowest - 1.9f);
            if (bend) keep = Mathf.Min(keep, 6f);
            float wanted = Mathf.Clamp(lateral, -keep, keep);
            float aim = s + look;

            // The nearest thing standing in that line: past it on the side it can (the nearer side if both).
            float nearest = float.MaxValue;
            foreach (var (obS, obLateral, kind) in TulipObstacles)
            {
                float ahead = obS - s;
                if (ahead < -1f || ahead > 32f || ahead >= nearest) continue;
                float half = TulipObstacleHalf(kind);
                if (Mathf.Abs(wanted - obLateral) >= half + 2.4f) continue;
                nearest = ahead;
                float room = RedLightTulipRoute.HalfWidth(obS) - 2f;
                float left = obLateral - half - 3f, right = obLateral + half + 3f;
                bool leftFits = left >= -room, rightFits = right <= room;
                wanted = leftFits && rightFits ? (Mathf.Abs(left - lateral) < Mathf.Abs(right - lateral) ? left : right) : leftFits ? left : right;
                if (ahead > 4f && ahead < look) aim = obS;
            }

            bool early = phase == Green && Time.time - botReactionAt < greenSeconds.x - 0.6f;
            float stoppable = 8f * Mathf.Max(0.5f, amberSeconds + grace - reaction) * Mathf.Lerp(1.1f, 1.6f, boldness);
            float pace = Mathf.Lerp(15f, 27f, boldness);
            float speed = early ? pace + 3f : Mathf.Min(pace, stoppable);
            // A speed it can still brake from to 12 m/s, the pace of a bend and of a bridge.
            speed = Mathf.Min(speed, Mathf.Sqrt(144f + 14f * toSlow));
            return BotGoal.DriveTo(TulipWorld(aim, wanted), speed, boost: early && boldness > 0.4f && toSlow > 40f).AvoidingCars();
        }

        // ================= The garden (every machine) =================

        void BuildTulip()
        {
            root = ArenaKit.Root("RedLightTulipGardens");
            tulipRig = root.gameObject.AddComponent<RedLightTulipRig>();
            tulipRig.Init(this);
            railMaterial = ArenaKit.Fade(GreenLamp);

            TulipGround();
            TulipRoad();
            TulipFences();
            TulipCanal();
            TulipBridges();
            TulipRoadObstacles();
            TulipCheckpoints();
            TulipLight();
            TulipMills();
            TulipFields();
            TulipShell();

            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = center;
            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1), the sun kept low in the south-east over the fields.
            at.AddComponent<DriftAtmosphere>().Within(Mathf.Max(450f, length)).ClearToSky().UsePreset(MapLookPreset.Day, new MapLookTweak
            {
                OverrideSunYaw = true, SunYaw = -52f, Tint = new Color(0.75f, 0.86f, 0.62f), TintAmount = 0.06f,
            });
        }

        GameObject TulipSolid(string name, Vector3 middle, Vector3 size, float yaw, bool cameraSees = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(middle, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            if (!cameraSees) go.AddComponent<CameraPassThrough>();
            return go;
        }

        // Standing on the ground at foot (sunk a centimetre: its base never lies on the floor's top).
        GameObject TulipProp(string art, Vector3 foot, Vector3 size, float yaw, Color plain, bool collider = false)
        {
            var go = ArenaKit.Box(root, art, foot + Vector3.up * (size.y * 0.5f - 0.01f), size, plain, Quaternion.Euler(0f, yaw, 0f), collider, art);
            return go;
        }

        void TulipGround()
        {
            float half = RedLightTulipRoute.CanalHalf;
            // Two banks, the canal between them. The floor's top is the mode's y = 0.
            foreach (float side in new[] { -1f, 1f })
                ArenaKit.Box(root, "Bank", center + new Vector3(side * (half + 300f), -5f, 0f), new Vector3(600f, 10f, 1600f), TulipGrass);
            // The polder beyond, well under everything, out to the haze.
            ArenaKit.Box(root, "Polder", center + new Vector3(0f, -31f, 0f), new Vector3(7000f, 2f, 7000f), TulipFarGrass, collider: false);
            // The water 85 cm under the bank's lip, its edges inside the banks; a floor under it the car never rests on (TulipOut).
            ArenaKit.Box(root, "Water", center + new Vector3(0f, -0.875f, 0f), new Vector3(half * 2f + 0.2f, 0.05f, 1600f), TulipWater, collider: false);
            TulipSolid("CanalBed", center + new Vector3(0f, -3.5f, 0f), new Vector3(half * 2f + 0.2f, 1f, 1600f), 0f);
        }

        void TulipRoad()
        {
            // The klinker road, one mesh, a shoulder under each fence; none on the bridges' decks.
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const float Step = 2f, Y = 0.03f;
            float from = -RedLightTulipRoute.RunUp, to = RedLightTulipRoute.Finish + RedLightTulipRoute.RunOut;
            float[] stops =
            {
                from, RedLightTulipRoute.BridgeS[0] - RedLightTulipRoute.BridgeReach, RedLightTulipRoute.BridgeS[0] + RedLightTulipRoute.BridgeReach,
                RedLightTulipRoute.BridgeS[1] - RedLightTulipRoute.BridgeReach, RedLightTulipRoute.BridgeS[1] + RedLightTulipRoute.BridgeReach, to,
            };
            for (int run = 0; run + 1 < stops.Length; run += 2)
            {
                int steps = Mathf.CeilToInt((stops[run + 1] - stops[run]) / Step);
                for (int k = 0; k <= steps; k++)
                {
                    float s = Mathf.Lerp(stops[run], stops[run + 1], (float)k / steps);
                    float half = RedLightTulipRoute.HalfWidth(s) + 0.4f;
                    vertices.Add(TulipWorld(s, -half, Y));
                    vertices.Add(TulipWorld(s, half, Y));
                    if (k == steps) continue;
                    int a = vertices.Count - 2;
                    triangles.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 });
                }
            }
            var mesh = new Mesh { name = "TulipRoad", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            tulipRig.Own(mesh);
            var road = new GameObject("Road");
            road.transform.SetParent(root, false);
            road.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = road.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ArenaKit.Lit(TulipRoadColor);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Paint, each kind on its own height: lane dashes, the quarter lines and the start, the finish's chequers.
            var marks = new FlatMarks();
            for (float s = 2f; s < RedLightTulipRoute.Finish; s += 10f)
            {
                float room = RedLightTulipRoute.HalfWidth(s) - 1f;
                if (RedLightTulipRoute.OnBridge(s) || RedLightTulipRoute.OnBridge(s + 3f)) continue;
                for (int lane = 1; lane < TulipLanes; lane++)
                {
                    float lateral = lane * TulipLaneWidth - TulipLaneWidth * TulipLanes * 0.5f;
                    if (Mathf.Abs(lateral) < room)
                        marks.Add(Paint, TulipWorld(s, lateral, 0.05f), 0.18f, 4.5f, RedLightTulipRoute.YawDegrees(s));
                }
            }
            for (int q = 1; q < 4; q++)
            {
                float s = q * RedLightTulipRoute.Finish * 0.25f;
                marks.Add(new Color(0.95f, 0.8f, 0.2f), TulipWorld(s, 0f, 0.065f), RedLightTulipRoute.HalfWidth(s) * 2f, 0.5f, RedLightTulipRoute.YawDegrees(s));
            }
            marks.Add(Paint, TulipWorld(0f, 0f, 0.065f), RedLightTulipRoute.RoadHalf * 2f, 0.8f);
            int across = 9;
            float cell = RedLightTulipRoute.RoadHalf * 2f / across;
            for (int k = 0; k < across; k++)
                for (int row = 0; row < 2; row++)
                    marks.Add((k + row) % 2 == 0 ? Color.white : Color.black,
                        TulipWorld(RedLightTulipRoute.Finish + (row + 0.5f) * 1.25f, (k + 0.5f) * cell - RedLightTulipRoute.RoadHalf, 0.08f), cell, 1.25f);
            marks.Build(root);
        }

        void TulipFences()
        {
            const float Offset = 0.25f;
            var rail = new TulipBoxBatch();
            void Piece(Vector2 a, Vector2 b)
            {
                Vector2 line = b - a;
                float len = line.magnitude;
                if (len < 0.05f) return;
                float yaw = Mathf.Atan2(line.x, line.y) * Mathf.Rad2Deg;
                Vector2 mid = (a + b) * 0.5f;
                TulipProp("RedLightTulipFence", TulipWorld(mid), new Vector3(0.5f, 1.2f, len), yaw, TulipFenceWhite);
                TulipSolid("FenceWall", TulipWorld(mid, 1.2f), new Vector3(0.5f, 2.4f, len), yaw);
                // The light's own colour along the top of the fence, a line that reads from anywhere on the road.
                rail.Add(TulipWorld(mid, 1.27f), new Vector3(0.12f, 0.1f, len), yaw);
            }

            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < RedLightTulipRoute.PieceCount; i++)
                {
                    RedLightTulipRoute.PieceSpan(i, out float from, out float to, out float turn);
                    float[] stops;
                    if (turn != 0f)
                    {
                        // A bend: short pieces on its outside, longer on its inside (a tight curve needs few).
                        int count = turn * side > 0f ? 3 : 6;
                        stops = new float[count + 1];
                        for (int k = 0; k <= count; k++) stops[k] = Mathf.Lerp(from, to, (float)k / count);
                    }
                    else
                    {
                        // A crossing is the two funnels and the bridge between: only the funnels have fence.
                        var bridge = -1;
                        for (int b = 0; b < RedLightTulipRoute.BridgeS.Length; b++)
                            if (RedLightTulipRoute.BridgeS[b] > from && RedLightTulipRoute.BridgeS[b] < to) bridge = b;
                        if (bridge >= 0)
                        {
                            float b0 = RedLightTulipRoute.BridgeS[bridge];
                            Piece(RedLightTulipRoute.Point(from, side * (RedLightTulipRoute.HalfWidth(from) + Offset)),
                                RedLightTulipRoute.Point(b0 - RedLightTulipRoute.BridgeReach, side * (RedLightTulipRoute.BridgeHalf + Offset)));
                            Piece(RedLightTulipRoute.Point(b0 + RedLightTulipRoute.BridgeReach, side * (RedLightTulipRoute.BridgeHalf + Offset)),
                                RedLightTulipRoute.Point(to, side * (RedLightTulipRoute.HalfWidth(to) + Offset)));
                            continue;
                        }
                        int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / 10f));
                        stops = new float[count + 1];
                        for (int k = 0; k <= count; k++) stops[k] = Mathf.Lerp(from, to, (float)k / count);
                    }
                    for (int k = 0; k + 1 < stops.Length; k++)
                        Piece(RedLightTulipRoute.Point(stops[k], side * (RedLightTulipRoute.RoadHalf + Offset)),
                            RedLightTulipRoute.Point(stops[k + 1], side * (RedLightTulipRoute.RoadHalf + Offset)));
                }

            // Across both ends of the road.
            float wide = RedLightTulipRoute.RoadHalf + Offset * 2f;
            foreach (float s in new[] { -RedLightTulipRoute.RunUp, RedLightTulipRoute.Finish + RedLightTulipRoute.RunOut })
            {
                Piece(RedLightTulipRoute.Point(s, -wide), RedLightTulipRoute.Point(s, 0f));
                Piece(RedLightTulipRoute.Point(s, 0f), RedLightTulipRoute.Point(s, wide));
            }
            rail.Build(root, railMaterial, "LightRail", tulipRig, shadows: false);
        }

        void TulipCanal()
        {
            // Quay and rail: the model's water side (-x) to the canal; its z 1.2 is the bank's level. Broken only by the bridges.
            float gap = 3.1f;
            float[] edges = { -170f, RedLightTulipRoute.BridgeZ[0] - gap, RedLightTulipRoute.BridgeZ[0] + gap, RedLightTulipRoute.BridgeZ[1] - gap, RedLightTulipRoute.BridgeZ[1] + gap, 170f };
            foreach (float side in new[] { -1f, 1f })
                for (int run = 0; run + 1 < edges.Length; run += 2)
                {
                    float span = edges[run + 1] - edges[run];
                    int count = Mathf.Max(1, Mathf.RoundToInt(span / 20f));
                    float each = span / count;
                    for (int k = 0; k < count; k++)
                    {
                        float z = edges[run] + (k + 0.5f) * each;
                        // The quay's face 3 cm off the bank's side, so no two faces share a plane.
                        Vector3 at = center + new Vector3(side * (RedLightTulipRoute.CanalHalf + 0.3f), 0f, z);
                        ArenaKit.Box(root, "CanalWall", at, new Vector3(0.74f, 2.4f, each), TulipHex(0x8F4230), Quaternion.Euler(0f, side > 0f ? 0f : 180f, 0f),
                            collider: false, art: "RedLightTulipCanalWall");
                        TulipSolid("CanalRail", at + new Vector3(side * 0.02f, 1.2f, 0f), new Vector3(0.7f, 2.4f, each), 0f);
                    }
                }
        }

        void TulipBridges()
        {
            for (int i = 0; i < RedLightTulipRoute.BridgeZ.Length; i++)
            {
                float z = RedLightTulipRoute.BridgeZ[i];
                // The deck's top 5 cm over the road's bricks (model z 0.3); what cars feel is the flat box at y = 0.
                ArenaKit.Box(root, "Bridge", center + new Vector3(0f, -0.25f + 0.75f, z), new Vector3(6f, 1.5f, 14f), TulipFenceWhite, Quaternion.Euler(0f, 90f, 0f),
                    collider: false, art: "RedLightTulipBridge");
                TulipSolid("BridgeDeck", center + new Vector3(0f, -0.5f, z), new Vector3(RedLightTulipRoute.BridgeReach * 2f + 1f, 1f, 6f), 0f, cameraSees: true);
                foreach (float s in new[] { -1f, 1f })
                {
                    TulipSolid("BridgeRail", center + new Vector3(0f, 1.2f, z + s * (RedLightTulipRoute.BridgeHalf + 0.15f)), new Vector3(RedLightTulipRoute.BridgeReach * 2f, 2.4f, 0.3f), 0f);
                    ArenaKit.Box(root, "Pier", center + new Vector3(s * 2.5f, -0.96f, z), new Vector3(5.4f, 1.4f, 1.2f), TulipHex(0x8F4230), Quaternion.Euler(0f, 90f, 0f),
                        collider: false, art: "RedLightTulipPier");
                }
            }
            // The first is the drawbridge: its portals and balance arms stand on the banks, outside the rails.
            TulipProp("RedLightTulipGantry", center + new Vector3(0f, 0f, RedLightTulipRoute.BridgeZ[0]), new Vector3(8.44f, 9f, 14f), 90f, TulipFenceWhite);
        }

        void TulipRoadObstacles()
        {
            foreach (var (s, lateral, kind) in TulipObstacles)
            {
                float yaw = RedLightTulipRoute.YawDegrees(s);
                Vector3 foot = TulipWorld(s, lateral);
                switch (kind)
                {
                    case TulipBike:
                        TulipProp("RedLightTulipBike", foot, new Vector3(4f, 1.3f, 1.6f), yaw, TulipHex(0x24579A), collider: true);
                        break;
                    case TulipCart:
                        TulipProp("RedLightTulipCart", foot, new Vector3(3f, 1.9f, 1.8f), yaw + 12f, TulipHex(0xB07A45), collider: true);
                        break;
                    default:
                        TulipProp("RedLightTulipCrates", foot, new Vector3(2.2f, 1.2f, 2.2f), yaw - 20f, TulipHex(0xB07A45), collider: true);
                        break;
                }
            }
        }

        void TulipCheckpoints()
        {
            var posts = new TulipBoxBatch();
            var white = new TulipBoxBatch();
            var dark = new TulipBoxBatch();
            for (int q = 1; q < 4; q++)
            {
                float s = q * RedLightTulipRoute.Finish * 0.25f;
                float yaw = RedLightTulipRoute.YawDegrees(s);
                foreach (float side in new[] { -1f, 1f })
                {
                    float edge = RedLightTulipRoute.HalfWidth(s) + 0.25f;
                    posts.Add(TulipWorld(s, side * edge, 3.1f), new Vector3(0.2f, 3.8f, 0.2f), yaw);
                    for (int k = 0; k < 4; k++)
                        for (int r = 0; r < 2; r++)
                            ((k + r) % 2 == 0 ? white : dark).Add(TulipWorld(s, side * (edge - 0.4f - k * 0.5f), 4.2f + r * 0.5f), new Vector3(0.5f, 0.5f, 0.05f), yaw);
                }
            }
            posts.Build(root, ArenaKit.Lit(TulipDark), "CheckpointPosts", tulipRig);
            white.Build(root, ArenaKit.Lit(Color.white), "CheckpointWhite", tulipRig);
            dark.Build(root, ArenaKit.Lit(new Color(0.1f, 0.1f, 0.1f)), "CheckpointDark", tulipRig);
        }

        void TulipLight()
        {
            // The same light as on every strip: over the finish, facing the cars.
            float s = RedLightTulipRoute.Finish + 2f;
            Vector3 middle = TulipWorld(s, 0f);
            float half = RedLightTulipRoute.RoadHalf;
            foreach (float side in new[] { -1f, 1f })
                ArenaKit.Box(root, "GantryPost", TulipWorld(s, side * (half + 1.5f), 6f), new Vector3(1.2f, 12f, 1.2f), Housing, art: "RedLightGantryPost");
            ArenaKit.LongBox(root, "Gantry", middle + Vector3.up * 12.5f, new Vector3(half * 2f + 5f, 1.2f, 1.2f), Housing, "RedLightGantry");
            ArenaKit.Box(root, "LightHousing", middle + Vector3.up * 19f, new Vector3(5f, 13f, 2f), Housing, Quaternion.Euler(0f, 180f, 0f), collider: false, art: "RedLightHousing");
            lamps = new Material[3];
            Color[] colours = { RedLamp, AmberLamp, GreenLamp };
            for (int k = 0; k < 3; k++)
            {
                lamps[k] = ArenaKit.Fade(colours[k]);
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "Lamp";
                lamp.transform.SetParent(root, false);
                lamp.transform.position = middle + new Vector3(0f, 23f - k * 4f, -1.1f);
                lamp.transform.localScale = new Vector3(3.2f, 3.2f, 1.2f);
                var renderer = lamp.GetComponent<Renderer>();
                renderer.sharedMaterial = lamps[k];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // A mill at foot, its front to yaw (0: to +z), scaled. Its hub is 19.2 m up and 4.62 m out, as modelled.
        void TulipMill(Vector3 foot, float yaw, float scale)
        {
            TulipProp("RedLightTulipWindmill", foot, new Vector3(12f, 24f, 12f) * scale, yaw, TulipHex(0x2F4A2B));
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 hub = foot + Vector3.up * (19.2f * scale) + turn * Vector3.forward * (4.62f * scale);
            var sails = ArenaKit.Box(root, "RedLightTulipSails", hub, new Vector3(22f, 22f, 1.4f) * scale, TulipHex(0xF0E6D0), turn, collider: false, art: "RedLightTulipSails");
            tulipRig.AddSails(sails.transform, scale < 1f ? 0.8f : 1f);
        }

        void TulipMills()
        {
            // The watcher: past the finish, off the road's axis so the light does not hide its sails, its front to the cars.
            Vector2 finish = RedLightTulipRoute.Position(RedLightTulipRoute.Finish);
            Vector3 foot = center + new Vector3(finish.x + 16f, 0f, finish.y + RedLightTulipRoute.RunOut + 19f);
            TulipMill(foot, 180f, 1f);
            // Its eyes: the two front windows, red once it looks (the mode's Update lights them).
            eyeMaterial = ArenaKit.Fade(RedLamp);
            foreach (float s in new[] { -1f, 1f })
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(eye.GetComponent<Collider>());
                eye.name = "MillEye";
                eye.transform.SetParent(root, false);
                eye.transform.position = foot + new Vector3(s * 0.72f, 13f, -3.46f);
                eye.transform.localScale = new Vector3(1f, 1.4f, 0.3f);
                var renderer = eye.GetComponent<Renderer>();
                renderer.sharedMaterial = eyeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var (x, z, yaw) in TulipFarMills)
                TulipMill(center + new Vector3(x, 0f, z), yaw, 0.7f);
        }

        // Clear of the road by this much, of the canal and of the farms and mills.
        bool TulipFree(Vector2 at, float fromRoad, float fromCanal)
        {
            if (Mathf.Abs(at.x) < RedLightTulipRoute.CanalHalf + fromCanal) return false;
            RedLightTulipRoute.Locate(at, out float s, out float lateral);
            bool besideRoad = s >= -RedLightTulipRoute.RunUp - fromRoad && s <= RedLightTulipRoute.Finish + RedLightTulipRoute.RunOut + fromRoad;
            if (besideRoad && Mathf.Abs(lateral) < RedLightTulipRoute.HalfWidth(s) + fromRoad) return false;
            foreach (var (x, z, _) in TulipFarms)
                if ((at - new Vector2(x, z)).sqrMagnitude < 81f) return false;
            foreach (var (x, z, _) in TulipFarMills)
                if ((at - new Vector2(x, z)).sqrMagnitude < 100f) return false;
            Vector2 mill = RedLightTulipRoute.Position(RedLightTulipRoute.Finish) + new Vector2(16f, RedLightTulipRoute.RunOut + 19f);
            return (at - mill).sqrMagnitude >= 196f;
        }

        void TulipFields()
        {
            string[] rows = { "RedLightTulipRow", "RedLightTulipRowYellow", "RedLightTulipRowPink", "RedLightTulipRowWhite", "RedLightTulipRowPurple" };
            string[] fields = { "RedLightTulipField", "RedLightTulipFieldYellow", "RedLightTulipFieldPink", "RedLightTulipFieldWhite", "RedLightTulipFieldPurple" };
            Color[] colours = { TulipHex(0xD62828), TulipHex(0xFAD940), TulipHex(0xF0B8C0), TulipHex(0xF2F2ED), TulipHex(0x7A4FC9) };

            // A whole field, its ridges along its long side. Two never overlap (their soil is at one height), none comes
            // nearer the road than the rows along the fences reach, and being flat none of them casts a shadow.
            var fieldsDown = new List<Rect>();
            void Field(float x, float z, float sizeX, float sizeZ, int colour)
            {
                var rect = new Rect(x - sizeX * 0.5f, z - sizeZ * 0.5f, sizeX, sizeZ);
                foreach (var other in fieldsDown)
                    if (rect.Overlaps(other)) return;
                for (float dx = 0f; dx <= sizeX + 3.9f; dx += 4f)
                    for (float dz = 0f; dz <= sizeZ + 3.9f; dz += 4f)
                        if (!TulipFree(new Vector2(rect.xMin + Mathf.Min(dx, sizeX), rect.yMin + Mathf.Min(dz, sizeZ)), 4.8f, 3f)) return;
                fieldsDown.Add(rect);
                bool turned = sizeZ > sizeX;
                var field = TulipProp(fields[colour], TulipWorld(new Vector2(x, z)), turned ? new Vector3(sizeZ, 0.6f, sizeX) : new Vector3(sizeX, 0.6f, sizeZ),
                    turned ? 90f : 0f, colours[colour]);
                foreach (var shown in field.GetComponentsInChildren<Renderer>(true))
                    shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Full flowers along the fences: three rows of a colour, then the next. Long side along the road.
            int placed = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float s = -RedLightTulipRoute.RunUp + 6f; s < RedLightTulipRoute.Finish + RedLightTulipRoute.RunOut - 4f; s += 11f)
                {
                    if (RedLightTulipRoute.ToSlowZone(s) == 0f && RedLightTulipRoute.HalfWidth(s) < RedLightTulipRoute.RoadHalf) continue;
                    float off = RedLightTulipRoute.RoadHalf + 3f;
                    float yaw = RedLightTulipRoute.YawDegrees(s) + 90f;
                    Vector2 middle = RedLightTulipRoute.Point(s, side * off);
                    Vector2 along = RedLightTulipRoute.Forward(s) * 5.2f;
                    Vector2 outward = RedLightTulipRoute.Right(s) * (side * 1.6f);
                    if (!TulipFree(middle, 2.2f, 2f) || !TulipFree(middle + along + outward, 1.2f, 2f) || !TulipFree(middle - along + outward, 1.2f, 2f)
                        || !TulipFree(middle + along - outward, 1.2f, 2f) || !TulipFree(middle - along - outward, 1.2f, 2f)) continue;
                    int colour = (placed++ / 3) % rows.Length;
                    TulipProp(rows[colour], TulipWorld(middle), new Vector3(10f, 0.6f, 3f), yaw, colours[colour]);
                }

            // Whole fields behind them: in the pockets of the S, then a grid out past the shell, then what that left beside the road.
            for (int i = 0; i < TulipPockets.Length; i++)
                Field(TulipPockets[i].x, TulipPockets[i].z, TulipPockets[i].sizeX, TulipPockets[i].sizeZ, (i * 2 + 1) % fields.Length);
            const float FieldX = 41f, FieldZ = 25f;
            int number = 0;
            for (float x = -FieldX * 2.5f; x <= FieldX * 2.6f; x += FieldX)
                for (float z = -FieldZ * 7.5f; z <= FieldZ * 7.6f; z += FieldZ)
                {
                    number++;
                    Field(x, z, 40f, 24f, (number * 7 + (x > 0f ? 2 : 0)) % fields.Length);
                }
            number = 0;
            foreach (float side in new[] { -1f, 1f })
                for (float z = -FieldZ * 7.5f; z <= FieldZ * 7.6f; z += FieldZ)
                    Field(side * TulipBandX, z, TulipBandWidth, 24f, number++ * 3 % fields.Length);

            // The far polder: painted stripes of every colour to the haze, one mesh a colour, 2 cm over the grass.
            var marks = new FlatMarks();
            const float CellX = 40f, CellZ = 64f;
            int cell = 0;
            for (float x = -520f; x <= 520f; x += CellX)
                for (float z = -640f; z <= 640f; z += CellZ)
                {
                    cell++;
                    if (Mathf.Abs(x) < CellX || (Mathf.Abs(x) < 150f && Mathf.Abs(z) < 215f)) continue;
                    if (Mathf.Abs(x) > 505f) continue;
                    Color colour = colours[(cell * 3 + Mathf.RoundToInt(Mathf.Abs(x) / CellX)) % colours.Length];
                    for (int k = 0; k < 8; k++)
                        marks.Add(colour, TulipWorld(new Vector2(x - CellX * 0.5f + (k + 0.5f) * CellX / 8f, z), 0.02f), 3f, CellZ - 2f);
                }
            marks.Build(root);

            // Poplars along the canal and the farms round the bends. The trees stand clear of road and rail.
            foreach (float side in new[] { -1f, 1f })
                for (float z = -165f; z <= 165f; z += 22f)
                {
                    var at = new Vector2(side * (RedLightTulipRoute.CanalHalf + 3.4f), z + (side > 0f ? 0f : 11f));
                    if (TulipFree(at, 3f, 1f)) TulipProp("RedLightTulipTree", TulipWorld(at), new Vector3(3f, 11f, 3f), z * 3f, TulipHex(0x3A7A3A));
                }
            foreach (var (x, z, yaw) in TulipFarms)
                TulipProp("RedLightTulipFarm", center + new Vector3(x, 0f, z), new Vector3(10f, 9f, 12.11f), yaw, TulipHex(0xB5553C));

            // Barges: one goes to and fro between the bridges, two lie moored outside them. Their hulls a quarter of a metre in the water.
            var boat = TulipProp("RedLightTulipBarge", center + new Vector3(1.6f, -1.1f, 5.5f), new Vector3(3.6f, 2.2f, 12.07f), 0f, TulipHex(0x24579A));
            tulipRig.AddBoat(boat.transform, 15f);
            foreach (var (x, z, yaw) in new[] { (-2.5f, -72f, 180f), (2.5f, 96f, 0f) })
            {
                boat = TulipProp("RedLightTulipBarge", center + new Vector3(x, -1.1f, z), new Vector3(3.6f, 2.2f, 12.07f), yaw, TulipHex(0x24579A));
                tulipRig.AddBoat(boat.transform, 0f);
            }
        }

        void TulipShell()
        {
            // Nothing is meant to reach these: 12 m of wall round the play area, a lid at 25 m. Road: x +-51, z -154..151.
            const float X = 80f, ZLow = -178f, ZHigh = 186f;
            float zMiddle = (ZLow + ZHigh) * 0.5f, zSpan = ZHigh - ZLow;
            foreach (float s in new[] { -1f, 1f })
                TulipSolid("Shell", center + new Vector3(s * X, 6f, zMiddle), new Vector3(1f, 12f, zSpan), 0f);
            TulipSolid("Shell", center + new Vector3(0f, 6f, ZLow), new Vector3(X * 2f, 12f, 1f), 0f);
            TulipSolid("Shell", center + new Vector3(0f, 6f, ZHigh), new Vector3(X * 2f, 12f, 1f), 0f);
            TulipSolid("ShellLid", center + new Vector3(0f, 25.5f, zMiddle), new Vector3(X * 2f, 1f, zSpan), 0f);
        }

        /// <summary>Plain boxes gathered into one mesh, so a long fence rail or a set of flags is one draw.</summary>
        sealed class TulipBoxBatch
        {
            readonly List<Vector3> vertices = new(), normals = new();
            readonly List<int> triangles = new();

            public void Add(Vector3 middle, Vector3 size, float yaw)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 x = turn * Vector3.right * (size.x * 0.5f), y = Vector3.up * (size.y * 0.5f), z = turn * Vector3.forward * (size.z * 0.5f);
                Face(middle, y, x, z);
                Face(middle, -y, -x, z);
                Face(middle, x, -y, z);
                Face(middle, -x, y, z);
                Face(middle, z, y, x);
                Face(middle, -z, -y, x);
            }

            // One side: outward along n, spanned by a and b, the winding that faces out as a mesh of Unity's wants it (a x b = -n).
            void Face(Vector3 middle, Vector3 n, Vector3 a, Vector3 b)
            {
                int first = vertices.Count;
                Vector3 c = middle + n;
                vertices.Add(c - a - b);
                vertices.Add(c - a + b);
                vertices.Add(c + a + b);
                vertices.Add(c + a - b);
                Vector3 normal = n.normalized;
                for (int i = 0; i < 4; i++) normals.Add(normal);
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public void Build(Transform parent, Material material, string name, RedLightTulipRig rig, bool shadows = true)
            {
                if (vertices.Count == 0) return;
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                rig.Own(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (!shadows) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
