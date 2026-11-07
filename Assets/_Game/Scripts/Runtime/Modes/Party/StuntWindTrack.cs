using System.Collections.Generic;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// AKROBASİ YARIŞI's "Rüzgâr Santrali" (docs/MapPlan.md 3.23.4): a wind farm on a cold sea, the road running out over
    /// cliff tops and piers past turning turbines, the jumps crossing from one cliff top to the next. About 2500 m in three
    /// legs (the old Uçuş Hattı was 860), built on <see cref="StuntTrack"/>'s pieces plus its own modules: sea-swell whoops,
    /// a rocking road, a spiral down round a giant turbine, blade gates, a sheer cliff drop, jumps with a crosswind or an
    /// updraft in the gap. Models: ArtSource/Maps/_build/StuntWind.py.
    /// Local x runs 0 .. 271 from the start, z 0 .. 858; the road 268 .. 304 high for a start at 300.
    /// </summary>
    public static class StuntWindTrack
    {
        // StuntTrack's road cross-section, for what sits on it.
        const float RoadHalfWidth = 6f, RailHeight = 1f, RoadThickness = 0.7f, RailCentre = 6.3f;

        // Numbers from StuntWind.py.
        const float TowerWidth = 8f, TowerLength = 12f, TowerHeight = 92.5f, HubHeight = 90f, HubForward = 7.5f;
        const float RotorWidth = 52.16f, RotorHeight = 45.17f, RotorDepth = 3.2f, RotorBoxAboveHub = 7.41f, RotorRadius = 30f;
        const float CliffModelHeight = 70.7f, CliffTopHeight = 70f;
        const float SockLength = 4.4f;
        const float RailModelHeight = 0.62f;

        // The sea lies this far under the lowest road: under the mode's kill height (30 below it), so a falling car goes
        // back to its checkpoint in the air and never reaches the water.
        const float SeaBelowRoad = 38f;
        // How near any road a turbine's rotor may turn (m past its blade tips), and the jump arcs count as road.
        const float RotorClearance = 6f;
        const float TakeoffSpeed = 42f;

        // Palette cells.
        static readonly Color RoadColour = Hex(0x3D3D45), RailColour = Hex(0xC8C7C0), StripeColour = Hex(0xF2F2ED);
        static readonly Color RockColour = Hex(0x7D746A), ConcreteColour = Hex(0xB0AFA8), SteelColour = Hex(0x5A5F66), WhiteColour = Hex(0xE6E6EA);
        static readonly Color SeaColour = Hex(0x3380BF), BladeColour = Hex(0xF2F2F7);

        // The way all the rotors face, into the wind off the sea: across the legs of the road, so they read as discs.
        static readonly Vector3 Facing = new Vector3(0.64f, 0f, -0.77f).normalized;

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // ================= Modules =================

        /// <summary>
        /// Rolling swell: <paramref name="humps"/> humps, each two hills of <paramref name="halfLength"/> up and down by
        /// <paramref name="height"/>, one checkpoint at the end (at speed a car flies over the crests and any gate on them).
        /// </summary>
        public static StuntTrack WindWhoops(this StuntTrack track, int humps, float halfLength, float height)
        {
            int from = track.Checkpoints.Count;
            for (int i = 0; i < humps; i++) track.Hill(halfLength, height).Hill(halfLength, -height);
            return Merge(track, from);
        }

        /// <summary>The road rocks over to the left and then the right, as if the wind were leaning on it. One checkpoint.</summary>
        public static StuntTrack WindRocker(this StuntTrack track, float length, float roll)
        {
            int from = track.Checkpoints.Count;
            track.WallRide(length, roll, -1f).WallRide(length, roll, 1f);
            return Merge(track, from);
        }

        /// <summary>
        /// A jump from cliff top to cliff top with the road running straight on past its landing for
        /// <paramref name="catchRun"/> metres, and its checkpoint only at the end of that: off a speed pad a car flies far
        /// past the landing, and at the landing's end it would pass high over a gate there and miss it.
        /// </summary>
        public static StuntTrack WindCliffJump(this StuntTrack track, float ramp, float angle, float gap, float drop, float landing, float catchRun)
        {
            int from = track.Checkpoints.Count;
            track.Jump(ramp, angle, gap, drop, landing).Straight(catchRun);
            return Merge(track, from);
        }

        /// <summary>
        /// The road just stops at a cliff edge and carries on far below: nearly flat off the lip, so how far a car goes
        /// depends only on its speed, and the landing is long enough for any of them.
        /// </summary>
        public static StuntTrack WindCliffDrop(this StuntTrack track, float runUp, float gap, float drop, float landing, float catchRun) =>
            track.WindCliffJump(runUp, 3f, gap, drop, landing, catchRun);

        /// <summary>A straight with spare turbine blades turning flat across it, round hubs at <paramref name="at"/> of its length.</summary>
        public static StuntTrack WindBladeGates(this StuntTrack track, float length, params float[] at)
        {
            Vector3 p0 = track.Line.Count > 0 ? track.Line[^1] : track.Root.position;
            Vector3 f = track.Checkpoints[^1].rotation * Vector3.forward;
            track.Straight(length);
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 hub = p0 + f * (length * at[i]);
                var bar = ArenaKit.Box(track.Root, "Sweeper", hub + Vector3.up * 0.9f, new Vector3(10.2f, 1.2f, 0.9f), BladeColour, art: "StuntWindSweeper");
                var body = bar.AddComponent<Rigidbody>();
                body.isKinematic = true;
                bar.AddComponent<Rotator>().DegreesPerSecond = i % 2 == 0 ? 70f : -85f;
                ArenaKit.Cylinder(track.Root, "Hub", hub + Vector3.up * 1f, 1.2f, 2f, SteelColour, art: "StuntHub");
            }
            return track;
        }

        // Makes the checkpoints since from one: the last, knowing the lowest road of them all.
        static StuntTrack Merge(StuntTrack track, int from)
        {
            var list = track.Checkpoints;
            if (list.Count - from < 2) return track;
            var last = list[^1];
            for (int i = from; i < list.Count; i++) last.minY = Mathf.Min(last.minY, list[i].minY);
            list.RemoveRange(from, list.Count - from);
            list.Add(last);
            return track;
        }

        // ================= The map =================

        /// <summary>The whole map, for <see cref="StuntRaceMode"/>'s list, heading +Z from <paramref name="start"/>.</summary>
        public static StuntTrack Build(string name, Vector3 start)
        {
            var track = new StuntTrack(name, start, Vector3.forward);
            // What stands on piers over open water; the rest of the road lies on cliffs.
            var piers = new List<(int from, int to)>();
            void OnPiers(System.Action pieces)
            {
                int from = track.Line.Count;
                pieces();
                piers.Add((from, track.Line.Count));
            }

            // Leg one, north: the start headland, two pad-fed jumps between cliffs, the swell, a banked chicane, a climbing U-turn.
            track.Straight(60f).BoostStraight(36f).WindCliffJump(16f, 18f, 20f, 3f, 32f, 34f)
                .BoostStraight(34f).WindCliffJump(18f, 22f, 28f, 6f, 36f, 44f);
            OnPiers(() => track.WindWhoops(2, 34f, 2.6f)
                .Turn(60f, 32f, 35f).Turn(-120f, 32f, 40f).Turn(60f, 32f, 35f)
                .Straight(14f).Turn(180f, 70f, 35f, 14f));
            // Leg two, south: the rocking road, the spiral down round the giant turbine, the great updraft jump, blades, a loop.
            track.Straight(24f);
            OnPiers(() => track.WindRocker(50f, 50f));
            track.Straight(24f);
            Vector3 eye = track.Line[^1] + track.Checkpoints[^1].rotation * Vector3.right * SpiralRadius;
            float spiralTop = track.Line[^1].y;
            OnPiers(() => track.Turn(360f, SpiralRadius, 32f, -24f));
            track.Straight(20f).BoostStraight(36f).WindCliffJump(20f, 24f, 40f, 8f, 44f, 40f)
                .WindBladeGates(36f, 0.5f).BoostStraight(30f).Loop(15f).Straight(26f);
            OnPiers(() => track.Turn(-180f, 62f, 38f, 18f));
            // Leg three, north: a crosswind jump, the sheer drop, an S, the climb to the last and longest jump, the finish.
            track.Straight(20f).BoostStraight(34f).WindCliffJump(18f, 22f, 30f, 6f, 36f, 40f)
                .Straight(24f).WindCliffDrop(14f, 20f, 14f, 34f, 24f);
            OnPiers(() => track.Turn(45f, 40f, 30f).Turn(-90f, 40f, 35f).Turn(45f, 40f, 30f));
            track.Hill(50f, 14f).BoostStraight(36f).WindCliffJump(22f, 26f, 44f, 10f, 46f, 30f).BoostStraight(44f).Finish();

            var map = new Dressing(track, start, piers);
            map.Run(eye, spiralTop);
            return track;
        }

        const float SpiralRadius = 36f;

        /// <summary>Everything round the road, once it is built. All of it looks only, but for the gusts.</summary>
        sealed class Dressing
        {
            readonly StuntTrack track;
            readonly Vector3 start;
            readonly List<(int from, int to)> piers;
            readonly Transform decor;
            readonly StuntWindDriver driver;
            readonly List<Vector3> flown = new(); // the arcs over the gaps
            readonly List<int> gaps = new(); // the line index of each jump's lip
            float[] toGap;
            float seaY;

            public Dressing(StuntTrack track, Vector3 start, List<(int from, int to)> piers)
            {
                this.track = track;
                this.start = start;
                this.piers = piers;
                decor = new GameObject("WindFarm").transform;
                decor.SetParent(track.Root, false);
                var go = new GameObject("WindDriver");
                go.transform.SetParent(track.Root, false);
                driver = go.AddComponent<StuntWindDriver>();
            }

            public void Run(Vector3 eye, float spiralTop)
            {
                seaY = track.LowestY - SeaBelowRoad;
                FindGaps();
                Air();
                Road();
                Rails();
                Sea();
                Supports();
                Giant(eye, spiralTop);
                Farm();
                Birds();
                Winds();
                driver.Configure(decor, Middle(), 700f);
            }

            Vector3 Local(float x, float y, float z) => start + new Vector3(x, 0f, z) + Vector3.up * (y - start.y);

            Vector3 Middle()
            {
                Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
                foreach (var p in track.Line)
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                return (min + max) * 0.5f;
            }

            // The gaps (the only places the line jumps), the way a fast car flies them, and how far each line point is from one.
            void FindGaps()
            {
                var line = track.Line;
                toGap = new float[line.Count];
                float since = float.MaxValue * 0.5f;
                for (int i = 0; i < line.Count; i++)
                {
                    if (i > 0)
                    {
                        float step = Vector3.Distance(line[i], line[i - 1]);
                        if (step > 4f)
                        {
                            since = 0f;
                            gaps.Add(i - 1);
                            Arc(i - 1);
                        }
                        else since += step;
                    }
                    toGap[i] = since;
                }
                since = float.MaxValue * 0.5f;
                for (int i = line.Count - 1; i >= 0; i--)
                {
                    if (i < line.Count - 1)
                    {
                        float step = Vector3.Distance(line[i], line[i + 1]);
                        since = step > 4f ? 0f : since + step;
                    }
                    toGap[i] = Mathf.Min(toGap[i], since);
                }
            }

            void Arc(int lip)
            {
                var line = track.Line;
                Vector3 velocity = (line[lip] - line[lip - 1]).normalized * TakeoffSpeed;
                Vector3 at = line[lip];
                float floor = line[lip + 1].y - 6f;
                for (int k = 0; k < 40 && at.y > floor; k++)
                {
                    velocity += Physics.gravity * 0.15f;
                    at += velocity * 0.15f;
                    flown.Add(at);
                }
            }

            // ----------------- Light and air -----------------

            void Air()
            {
                // The track's cloud sea and pillars are another map's look: rock and sea here.
                var root = track.Root;
                for (int i = root.childCount - 1; i >= 0; i--)
                {
                    var child = root.GetChild(i);
                    if (child.name is "CloudSea" or "CloudPuff" or "Pillar" or "PillarCap" or "PillarBand")
                    {
                        child.gameObject.SetActive(false);
                        Object.Destroy(child.gameObject);
                    }
                }
                var sky = root.Find("Sky");
                var air = sky ? sky.GetComponent<DriftAtmosphere>() : null;
                if (!air) return;
                float radius = 0f;
                foreach (var p in track.Line)
                    radius = Mathf.Max(radius, Vector3.Distance(new Vector3(p.x, sky.position.y, p.z), sky.position));
                // Low cold sun through salt haze: the air thicker than the other tracks' and the sky a grey blue. Reach:
                // the neighbouring maps' roads start 900 m away on x, and this one runs only 271 m wide of its start.
                air.Within(Mathf.Min(radius + 70f, 540f)).ClearToSky()
                    .Configure(new Vector3(27f, 152f, 0f), new Color(1f, 0.88f, 0.72f), 1.35f, new Color(0.72f, 0.81f, 0.85f), 0.0028f,
                        new Color(0.64f, 0.78f, 0.87f), new Color(0.58f, 0.74f, 0.92f), new Color(0.82f, 0.84f, 0.82f), new Color(0.4f, 0.5f, 0.55f), 1.05f);
            }

            // ----------------- Road and rails -----------------

            void Road()
            {
                var materials = new[] { ArenaKit.Lit(RoadColour), ArenaKit.Lit(RailColour), ArenaKit.Lit(StripeColour) };
                foreach (Transform child in track.Root)
                {
                    if (!child.name.StartsWith("Piece_")) continue;
                    var renderer = child.GetComponent<MeshRenderer>();
                    if (renderer) renderer.sharedMaterials = materials;
                }
            }

            // Guard beams on the road's own rails, a marker every ten metres, all along it (round the loop too).
            void Rails()
            {
                var line = track.Line;
                var up = track.LineUp;
                float since = 10f;
                var turn = Quaternion.Euler(0f, 180f, 0f);
                for (int i = 4; i < line.Count - 4; i++)
                {
                    since += Vector3.Distance(line[i], line[i - 1]);
                    if (since < 10f || toGap[i] < 4f) continue;
                    Vector3 f = line[i + 3] - line[i - 3];
                    if (f.sqrMagnitude < 1f) continue;
                    since = 0f;
                    f.Normalize();
                    Vector3 u = (up[i] - f * Vector3.Dot(up[i], f)).normalized;
                    Vector3 r = Vector3.Cross(u, f);
                    var rotation = Quaternion.LookRotation(f, u) * turn;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var rail = ArenaKit.Model(decor, "StuntWindRail");
                        if (!rail) return;
                        // A centimetre above the road's rail, so its feet lie on nothing.
                        rail.transform.SetPositionAndRotation(line[i] + r * (side * RailCentre) + u * (RailHeight + 0.01f + RailModelHeight * 0.5f), rotation);
                    }
                }
            }

            // ----------------- Sea -----------------

            void Sea()
            {
                // Under the whole farm, the far coast's foot included; a horizon on every side (the haze takes its edge).
                var sea = ArenaKit.Box(decor, "Sea", Local(110f, seaY, 400f), new Vector3(1020f, 1.2f, 1400f), SeaColour, collider: false, art: "StuntWindSea");
                foreach (var r in sea.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                driver.Bob(sea.transform, 0.22f, 0.5f);
            }

            // ----------------- What holds the road up -----------------

            void Supports()
            {
                var line = track.Line;
                var up = track.LineUp;
                bool[] onPier = new bool[line.Count];
                foreach (var (from, to) in piers)
                    for (int i = from; i < to && i < line.Count; i++) onPier[i] = true;

                // The start headland runs on behind the grid.
                Vector3 back = track.Checkpoints[0].rotation * Vector3.forward;
                Cliff(line[0] - back * 14f, Quaternion.LookRotation(back), line[0].y, 0);

                int count = 1;
                float sinceCliff = 24f, sincePier = 30f;
                for (int i = 1; i < line.Count - 1; i++)
                {
                    float step = Vector3.Distance(line[i], line[i - 1]);
                    if (step > 4f) continue;
                    sinceCliff += step;
                    sincePier += step;
                    Vector3 u = up[i];
                    if (u.y < 0.75f) continue;
                    Vector3 f = line[i + 1] - line[i];
                    f.y = 0f;
                    if (f.sqrMagnitude < 1e-4f) continue;
                    var rotation = Quaternion.LookRotation(f.normalized);
                    if (onPier[i])
                    {
                        if (sincePier < 30f || RoadBelow(line[i], line[i].y, i, 6f)) continue;
                        Pier(line[i], u, rotation);
                        sincePier = 0f;
                        continue;
                    }
                    // A stack's near edge stops at the gap, and it never stands in one. One right at each edge, others between.
                    if (toGap[i] < CliffHalfLength) continue;
                    bool atEdge = toGap[i] < CliffHalfLength + 1f && sinceCliff >= 8f;
                    if (sinceCliff < 24f && !atEdge) continue;
                    float top = RoadFloor(i);
                    if (RoadBelow(line[i], top, i, 18f)) continue;
                    Cliff(line[i], rotation, top, count++);
                    sinceCliff = 0f;
                }
            }

            const float CliffHalfLength = 17f;

            // The lowest the road's surface gets within a stack's length of here (a bank's low edge included).
            float RoadFloor(int index)
            {
                var line = track.Line;
                var up = track.LineUp;
                float lowest = float.MaxValue;
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    float run = 0f;
                    for (int i = index; i >= 1 && i < line.Count - 1; i += dir)
                    {
                        float tilt = Mathf.Sqrt(Mathf.Max(0f, 1f - up[i].y * up[i].y));
                        lowest = Mathf.Min(lowest, line[i].y - RoadHalfWidth * tilt);
                        float step = Vector3.Distance(line[i], line[i + dir]);
                        if (step > 4f) break;
                        run += step;
                        if (run > CliffHalfLength) break;
                    }
                }
                return lowest;
            }

            // Another stretch of road lower down, within this reach of here: nothing of ours can stand on this spot.
            bool RoadBelow(Vector3 at, float y, int index, float reach)
            {
                var line = track.Line;
                for (int j = 0; j < line.Count; j += 2)
                {
                    if (Mathf.Abs(j - index) < 60) continue;
                    Vector3 p = line[j];
                    if (p.y > y - 1.5f) continue;
                    float dx = p.x - at.x, dz = p.z - at.z;
                    if (dx * dx + dz * dz < reach * reach) return true;
                }
                return false;
            }

            // A sea stack with its turf a little below the road's top, the road's slab let into it. Every one differs a
            // little in size, height and turn, so no side or top of it lies in the plane of its neighbour's.
            void Cliff(Vector3 at, Quaternion rotation, float roadY, int n)
            {
                float top = roadY - (0.25f + 0.12f * (n % 4));
                float width = 30f + 2.3f * (n % 3);
                float length = 34f + 1.7f * (n % 5);
                var turned = rotation * Quaternion.Euler(0f, (n % 5 - 2) * 2.5f + (n % 2 == 0 ? 0f : 180f), 0f);
                Stack(new Vector3(at.x, top, at.z), width, length, turned, n % 2 == 0 ? "StuntWindCliff" : "StuntWindCliffB");
            }

            GameObject Stack(Vector3 topMiddle, float width, float length, Quaternion rotation, string art)
            {
                float foot = seaY - 1.4f;
                float height = (topMiddle.y - foot) * CliffModelHeight / CliffTopHeight;
                var rock = ArenaKit.Box(decor, "Cliff", new Vector3(topMiddle.x, foot + height * 0.5f, topMiddle.z), new Vector3(width, height, length),
                    RockColour, rotation, collider: false, art: art);
                return rock;
            }

            void Pier(Vector3 at, Vector3 up, Quaternion rotation)
            {
                float tilt = Mathf.Sqrt(Mathf.Max(0f, 1f - up.y * up.y));
                // Its head just inside the slab, and below a bank's low side.
                float top = at.y - RoadThickness / Mathf.Max(0.5f, up.y) + 0.05f - 4.5f * tilt;
                float foot = seaY - 1f;
                ArenaKit.Box(decor, "Pier", new Vector3(at.x, (top + foot) * 0.5f, at.z), new Vector3(9f, top - foot, 4f), ConcreteColour, rotation, collider: false, art: "StuntWindPier");
            }

            // ----------------- Turbines -----------------

            // The set piece: the turbine the road spirals round, its hub so high that the blades' lowest sweep clears the spiral's top.
            void Giant(Vector3 eye, float spiralTop)
            {
                float rockTop = seaY + 14f;
                Stack(new Vector3(eye.x, rockTop, eye.z), 46f, 52f, Quaternion.Euler(0f, 32f, 0f), "StuntWindCliffB");
                float hubY = spiralTop + 62f;
                Turbine(new Vector3(eye.x, rockTop - 0.3f, eye.z), (hubY - rockTop) / HubHeight, 0f);
            }

            void Farm()
            {
                // At sea: between the legs and off both sides.
                (float x, float z)[] offshore =
                {
                    (70f, 110f), (70f, 250f), (70f, 360f), (70f, 590f),
                    (190f, 280f), (190f, 400f), (190f, 520f), (190f, 640f), (186f, 170f),
                    (-75f, 30f), (-75f, 170f), (-75f, 310f), (-75f, 450f), (-75f, 590f), (-75f, 710f),
                    (335f, 120f), (335f, 270f), (335f, 420f), (335f, 570f), (335f, 720f), (335f, 840f),
                    (140f, 770f), (40f, 780f), (70f, -60f), (200f, -40f),
                };
                for (int i = 0; i < offshore.Length; i++)
                    Turbine(Local(offshore[i].x, seaY - 0.5f, offshore[i].z), 1f, i * 47f);

                // Islets with a smaller machine each, the sea stacks' big brothers.
                (float x, float z, float top)[] islets = { (-140f, 260f, 48f), (-140f, 560f, 56f), (400f, 480f, 50f), (190f, 770f, 44f), (405f, 180f, 42f) };
                for (int i = 0; i < islets.Length; i++)
                {
                    float top = seaY + islets[i].top;
                    Vector3 at = Local(islets[i].x, top, islets[i].z);
                    Stack(at, 48f + i * 3f, 56f - i * 2f, Quaternion.Euler(0f, 25f + i * 67f, 0f), i % 2 == 0 ? "StuntWindCliff" : "StuntWindCliffB");
                    Turbine(at - Vector3.up * 0.2f, 0.72f, 100f + i * 71f);
                }

                // The far coast on every side, turbines along its top.
                (float x, float z, float yaw)[] coast =
                {
                    (-300f, 100f, 2f), (-305f, 430f, 178f), (-300f, 760f, -3f),
                    (525f, 90f, 177f), (520f, 420f, 3f), (525f, 750f, 184f),
                    (110f, -210f, 89f), (120f, 1010f, 92f),
                };
                for (int i = 0; i < coast.Length; i++)
                {
                    float top = seaY + 66f + i % 3 * 3f;
                    float foot = seaY - 1.4f;
                    Vector3 middle = Local(coast[i].x, (top + foot) * 0.5f, coast[i].z);
                    var rotation = Quaternion.Euler(0f, coast[i].yaw, 0f);
                    ArenaKit.Box(decor, "Headland", middle, new Vector3(170f, top - foot, 320f), RockColour, rotation, collider: false, art: "StuntWindHeadland");
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 on = Local(coast[i].x, top - 0.2f, coast[i].z) + rotation * Vector3.forward * (k * 72f) + rotation * Vector3.right * (k * 14f);
                        Turbine(on, 0.82f, i * 31f + k * 90f);
                    }
                }

                // Two offshore substations.
                (float x, float z)[] platforms = { (-125f, 420f), (345f, 195f) };
                for (int i = 0; i < platforms.Length; i++)
                    ArenaKit.Box(decor, "Substation", Local(platforms[i].x, seaY - 0.8f + 14f, platforms[i].z), new Vector3(26f, 28f, 26f), SteelColour,
                        Quaternion.Euler(0f, 18f + i * 53f, 0f), collider: false, art: "StuntWindPlatform");
            }

            // A turbine at its foot: the blades never near the road or a jump's arc, nor the tower in the way; a spot that
            // fails is simply left empty. Nothing of it has a collider. Rotors keep their own phase and pace.
            void Turbine(Vector3 foot, float scale, float phase)
            {
                var facing = Quaternion.LookRotation(Facing);
                Vector3 hub = foot + Vector3.up * (HubHeight * scale) + Facing * (HubForward * scale);
                if (!ClearOfRoad(hub, foot, scale)) return;

                ArenaKit.Box(decor, "Tower", foot + Vector3.up * (TowerHeight * scale * 0.5f),
                    new Vector3(TowerWidth, TowerHeight, TowerLength) * scale, WhiteColour, facing, collider: false, art: "StuntWindTurbine");

                var pivot = new GameObject("Rotor").transform;
                pivot.SetParent(decor, false);
                pivot.SetPositionAndRotation(hub, facing);
                ArenaKit.Box(pivot, "Blades", hub + Vector3.up * (RotorBoxAboveHub * scale),
                    new Vector3(RotorWidth, RotorHeight, RotorDepth) * scale, WhiteColour, facing, collider: false, art: "StuntWindRotor");
                SurfaceLibrary.AttachToObject(pivot.gameObject);
                // The bigger, the slower, as the real ones.
                driver.Spin(pivot, Vector3.forward, -(46f - 12f * scale), phase);
            }

            bool ClearOfRoad(Vector3 hub, Vector3 foot, float scale)
            {
                float reach = RotorRadius * scale + RotorClearance;
                float reachSqr = reach * reach;
                foreach (var p in track.Line)
                {
                    if ((p - hub).sqrMagnitude < reachSqr) return false;
                    float dx = p.x - foot.x, dz = p.z - foot.z;
                    if (dx * dx + dz * dz < 12f * 12f) return false;
                }
                foreach (var p in flown)
                    if ((p - hub).sqrMagnitude < reachSqr) return false;
                return true;
            }

            // ----------------- Life -----------------

            void Birds()
            {
                var middle = Middle();
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * 2.399f;
                    Vector3 centre = new(middle.x + Mathf.Cos(angle) * (60f + i * 22f), track.LowestY + 34f + i * 2f, middle.z + Mathf.Sin(angle) * (120f + i * 26f));
                    var gull = ArenaKit.Box(decor, "Gull", centre, new Vector3(3.2f, 0.42f, 1.5f), WhiteColour, collider: false, art: "StuntWindGull");
                    gull.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    driver.Orbit(gull.transform, centre, 26f + i * 3f, (i % 2 == 0 ? 1f : -1f) * (0.24f + i * 0.01f), angle);
                }
            }

            // ----------------- The jumps' wind -----------------

            void Winds()
            {
                // Jump by jump, as StuntWindTrack.Build lays them: 1 and 3 have a crosswind, 2 the updraft.
                if (gaps.Count < 6) return;
                CrossWind(gaps[1], 0f);
                Updraft(gaps[2]);
                CrossWind(gaps[3], 4f);
            }

            void CrossWind(int lip, float phase)
            {
                var line = track.Line;
                Vector3 from = line[lip], to = line[lip + 1];
                Vector3 f = to - from;
                f.y = 0f;
                float gap = f.magnitude;
                f.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, f);
                var go = new GameObject("CrossWind");
                go.transform.SetParent(track.Root, false);
                go.transform.SetPositionAndRotation((from + to) * 0.5f + Vector3.up * 2f, Quaternion.LookRotation(f));
                var wind = go.AddComponent<StuntWindGust>();
                wind.Crosswind(new Vector3(RoadHalfWidth + 4f, 26f, gap * 0.5f), Vector3.right, phase);
                wind.Streaks(14, new Color(0.95f, 0.98f, 1f, 0.5f));

                // A windsock each side of the run-up, on the cliff: which way it will blow and when.
                int stand = Mathf.Max(0, lip - 22);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 foot = line[stand] + right * (side * (RoadHalfWidth + 2.9f)) - Vector3.up * 0.5f;
                    ArenaKit.Box(decor, "SockPole", foot + Vector3.up * 3.75f, new Vector3(0.5f, 7.5f, 0.5f), WhiteColour, collider: false, art: "StuntWindSockPole");
                    var pivot = new GameObject("Sock").transform;
                    pivot.SetParent(decor, false);
                    pivot.position = foot + Vector3.up * 7.3f;
                    ArenaKit.Box(pivot, "Cone", pivot.position + Vector3.forward * (SockLength * 0.5f), new Vector3(1.2f, 1.14f, SockLength), WhiteColour, collider: false, art: "StuntWindSock");
                    SurfaceLibrary.AttachToObject(pivot.gameObject);
                    wind.AddSock(pivot);
                }
            }

            void Updraft(int lip)
            {
                var line = track.Line;
                Vector3 from = line[lip], to = line[lip + 1];
                Vector3 f = to - from;
                f.y = 0f;
                float gap = f.magnitude;
                f.Normalize();
                Vector3 middle = (from + to) * 0.5f;
                float fanTop = from.y - 24f;
                var rotation = Quaternion.LookRotation(f);
                // A vent on a stack of its own in the gap, far under where any car flies.
                Stack(new Vector3(middle.x, fanTop, middle.z), 40f, 42f, rotation * Quaternion.Euler(0f, 20f, 0f), "StuntWindCliff");
                ArenaKit.Box(decor, "Fan", new Vector3(middle.x, fanTop + 2.02f, middle.z), new Vector3(22f, 4f, 22f), SteelColour, rotation, collider: false, art: "StuntWindFan");
                var pivot = new GameObject("FanBlades").transform;
                pivot.SetParent(decor, false);
                pivot.SetPositionAndRotation(new Vector3(middle.x, fanTop + 2.6f, middle.z), rotation);
                ArenaKit.Box(pivot, "Blades", pivot.position, new Vector3(17.43f, 0.8f, 18.4f), SteelColour, rotation, collider: false, art: "StuntWindFanBlades");
                SurfaceLibrary.AttachToObject(pivot.gameObject);
                driver.Spin(pivot, Vector3.up, 300f, 0f);

                var go = new GameObject("Updraft");
                go.transform.SetParent(track.Root, false);
                go.transform.SetPositionAndRotation(new Vector3(middle.x, from.y + 1f, middle.z), rotation);
                var wind = go.AddComponent<StuntWindGust>();
                wind.Updraft(new Vector3(RoadHalfWidth + 3f, 28f, gap * 0.5f), 7f, 9f);
                wind.Streaks(18, new Color(0.9f, 1f, 1f, 0.55f));
            }
        }
    }
}
