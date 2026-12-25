using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A stunt track built in code from road pieces swept along a path, the same on every machine; yields checkpoints (ends of pieces on flat road) and the centre line for bots</summary>
    public partial class StuntTrack
    {
        public struct Checkpoint
        {
            public Vector3 position;
            public Quaternion rotation;
            public int lineIndex;
            public float minY;
        }

        public readonly List<Checkpoint> Checkpoints = new();
        public readonly List<Vector3> Line = new();
        /// <summary>For each <see cref="Line"/> point, the road's up there (tipped in a bank, on its side on a wall ride).</summary>
        public readonly List<Vector3> LineUp = new();
        /// <summary>For each <see cref="Line"/> point, about the fastest a bot takes it (m/s): a banked turn's, or no limit.</summary>
        public readonly List<float> LineSpeed = new();
        /// <summary>For each <see cref="Line"/> point of a generated course, whether cars can stand side by side there: level, not rolled up, out of
        /// every obstacle's reach. Empty on the others.</summary>
        public readonly List<bool> LineRoom = new();
        /// <summary>Stretches with moving obstacles that can be worked out ahead (StuntCourseRoad), and the bodies that show them.</summary>
        public readonly List<StuntHazardRun> Runs = new();
        public readonly List<StuntHazardMover> Movers = new();
        const float RowLong = 5.5f, LaneWide = 2.4f;

        /// <summary>Places to put a car back at a checkpoint, rows of four from the back: up to runway metres behind it along flat unbroken road,
        /// never over a jump gap, up a wall ride, in a tube's wall or among obstacles.</summary>
        public List<Pose> PutBack(int checkpoint, float runway)
        {
            var at = Checkpoints[checkpoint];
            bool known = LineRoom.Count == Line.Count;
            int index = at.lineIndex, floor = checkpoint > 0 ? Mathf.Max(0, Checkpoints[checkpoint - 1].lineIndex + 1) : 0;
            float back = 0f;
            while (index - 1 >= floor && index - 1 < LineUp.Count && back < runway)
            {
                float step = Vector3.Distance(Line[index], Line[index - 1]);
                if (step > 4f || LineUp[index - 1].y < 0.98f || Mathf.Abs(Line[index - 1].y - at.position.y) > 4f || known && !LineRoom[index - 1]) break;
                back += step;
                index--;
            }
            // hardly any behind it (a tube's end): the rows go on past it
            float room = back;
            if (known)
                for (int i = at.lineIndex; i + 1 < Line.Count && LineRoom[i + 1] && room < RowLong * 2f; i++) room += Vector3.Distance(Line[i], Line[i + 1]);
            Vector3 along = index + 1 < Line.Count ? Line[index + 1] - Line[index] : at.rotation * Vector3.forward;
            along.y = 0f;
            var rotation = along.sqrMagnitude > 0.01f ? Quaternion.LookRotation(along.normalized) : at.rotation;
            var spots = new List<Pose>();
            int rows = Mathf.Clamp(Mathf.FloorToInt(room / RowLong) + 1, 1, 3), point = index;
            for (int row = 0; row < rows; row++)
            {
                Vector3 middle = Line[index] + rotation * Vector3.forward * (row * RowLong);
                if (known)
                {
                    while (point + 1 < Line.Count && (Line[point + 1] - middle).sqrMagnitude < (Line[point] - middle).sqrMagnitude) point++;
                    middle.y = Line[point].y;
                }
                for (int lane = 0; lane < 4; lane++) spots.Add(new Pose(middle + Vector3.up * 0.6f + rotation * Vector3.right * ((lane - 1.5f) * LaneWide), rotation));
            }
            return spots;
        }

        public float LowestY = float.MaxValue;
        public Transform Root { get; }

        const float HalfWidth = 6f;
        const float StripeHalfWidth = 0.35f;
        const float RailHeight = 1f;
        const float RailWidth = 0.6f;
        const float Thickness = 0.7f;
        /// <summary>About how far apart (m) the road's centre-line points are (<see cref="Line"/>).</summary>
        public const float SampleStep = 1f;

        // closed cross-section in (right, up) round the centre line: road top first, then the rails
        static readonly Vector2[] Profile =
        {
            new(-HalfWidth, 0f), new(HalfWidth, 0f), new(HalfWidth, RailHeight), new(HalfWidth + RailWidth, RailHeight),
            new(HalfWidth + RailWidth, -Thickness), new(-HalfWidth - RailWidth, -Thickness),
            new(-HalfWidth - RailWidth, RailHeight), new(-HalfWidth, RailHeight),
        };

        // three convex quads so end caps never span the road bed
        static readonly int[] CapTriangles =
        {
            7, 0, 5, 7, 5, 6,
            0, 1, 4, 0, 4, 5,
            1, 2, 3, 1, 3, 4,
        };

        static readonly Color[] PieceColors =
        {
            new(0.95f, 0.35f, 0.55f), new(0.25f, 0.75f, 0.95f), new(1f, 0.8f, 0.2f), new(0.5f, 0.9f, 0.4f), new(0.75f, 0.45f, 1f),
        };

        static readonly Color StripeColor = new(0.98f, 0.98f, 0.95f);

        // next piece start: a point and a flat heading (pieces start and end level, except the kicker)
        Vector3 position;
        Vector3 heading;
        (Vector3 p, Vector3 f, Vector3 u) lastEndFrame;
        bool hasLastFrame;
        float segmentMinY;
        int pieceCount;
        float pieceSpeed = float.MaxValue;
        // runs of pieces joined end to end, one collider each (see BuildColliders)
        readonly List<List<Mesh>> runs = new();
        bool collidersBuilt;

        // a plan only works out where the road goes (Line, ends of pieces): no meshes, colliders or props (StuntTrackConstructor tries pieces on one)
        readonly bool plan;
        // inside a fork: ends of pieces are no checkpoints, as not every car passes them
        bool quiet;
        // the other lanes of forks, built beside this road (see Split)
        readonly List<StuntTrack> branches = new();

        /// <summary>The centre lines of the other lanes of forks, which <see cref="Line"/> does not take.</summary>
        public readonly List<Vector3> SideLine = new();

        /// <summary>A track that is only worked out, never built: what its pieces' road would be, to try them before building them for real.</summary>
        public static StuntTrack Plan(Vector3 start, Vector3 direction) => new(start, direction, true);

        public bool IsPlan => plan;
        /// <summary>Where the next piece starts, and its flat heading.</summary>
        public Vector3 End => position;
        public Vector3 Heading => heading;

        public StuntTrack(string name, Vector3 start, Vector3 direction) : this(start, direction, false) => Root = ArenaKit.Root(name);

        // a fork's other lane, its pieces under the main road's root
        StuntTrack(Vector3 start, Vector3 direction, bool plan, Transform root) : this(start, direction, plan) => Root = root;

        StuntTrack(Vector3 start, Vector3 direction, bool plan)
        {
            this.plan = plan;
            position = start;
            heading = Flat(direction);
            segmentMinY = start.y;
            Checkpoints.Add(new Checkpoint
            {
                position = start + Vector3.up * 0.6f,
                rotation = Quaternion.LookRotation(heading),
                lineIndex = 0,
                minY = start.y,
            });
        }

        Vector3 Right => Vector3.Cross(Vector3.up, heading);

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        static float SmoothArch(float t)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            return s * s;
        }

        public StuntTrack Straight(float length, int sweepers = 0)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t), Vector3.up), true);
            for (int i = 0; i < sweepers && !plan; i++)
                Sweeper(p0 + f * (length * (i + 1) / (sweepers + 1)), i % 2 == 0 ? 70f : -85f);
            return this;
        }

        /// <summary>A straight with a speed pad (<see cref="StuntBoostPad"/>) on its middle third.</summary>
        public StuntTrack BoostStraight(float length)
        {
            Vector3 p0 = position, f = heading;
            Straight(length);
            if (plan) return this;
            float padLength = Mathf.Min(14f, length * 0.45f);
            var rotation = Quaternion.LookRotation(f);
            var pad = new GameObject("BoostPad");
            pad.transform.SetParent(Root, false);
            pad.transform.SetPositionAndRotation(p0 + f * (length * 0.5f) + Vector3.up * 0.04f, rotation);
            var material = ArenaKit.Glow(new Color(0.15f, 0.95f, 1f), 3f);
            var chevrons = new List<Renderer>();
            int rows = Mathf.Max(2, Mathf.FloorToInt(padLength / 3.5f));
            for (int k = 0; k < rows; k++)
            {
                float z = -padLength * 0.5f + (k + 0.5f) * padLength / rows;
                for (int side = -1; side <= 1; side += 2)
                {
                    var arm = ArenaKit.Box(pad.transform, "Chevron", pad.transform.TransformPoint(new Vector3(side * 1.6f, 0f, z)),
                        new Vector3(3.8f, 0.04f, 0.7f), Color.white, rotation * Quaternion.Euler(0f, side * -32f, 0f), collider: false);
                    var r = arm.GetComponent<Renderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    chevrons.Add(r);
                }
            }
            pad.AddComponent<StuntBoostPad>().Configure(HalfWidth * 2f, padLength, chevrons.ToArray(), material);
            return this;
        }

        /// <summary>Up (or down) rise metres over length, level at both ends</summary>
        public StuntTrack Hill(float length, float rise)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t) + Vector3.up * (rise * Smooth(t)), Vector3.up), true);
            return this;
        }

        /// <summary>A turn of degrees (positive right) on radius, banked inward up to bank at the middle, climbing rise</summary>
        public StuntTrack Turn(float degrees, float radius, float bank = 30f, float rise = 0f)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (radius * side);
            float length = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
            // about as fast as grip and bank hold a car (generous: the rails catch it)
            pieceSpeed = Mathf.Sqrt(radius * 9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)));
            Sweep(length, t =>
            {
                var turn = Quaternion.AngleAxis(degrees * t, Vector3.up);
                Vector3 p = centre + turn * (p0 - centre) + Vector3.up * (rise * Smooth(t));
                Vector3 inward = Flat(centre - p);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return (p, Vector3.up * Mathf.Cos(lean) + inward * Mathf.Sin(lean));
            }, true, t =>
            {
                var turn = Quaternion.AngleAxis(degrees * t, Vector3.up);
                Vector3 p = centre + turn * (p0 - centre);
                Vector3 inward = Flat(centre - p);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                // pivot about the inside edge so the inner lane stays at road height
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + inward * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A wall ride: the road rolls up onto its side (roll degrees, toward side: +1 right) and back</summary>
        public StuntTrack WallRide(float length, float roll, float side)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Sweep(length, t =>
            {
                float angle = roll * SmoothArch(t) * Mathf.Deg2Rad;
                Vector3 up = Vector3.up * Mathf.Cos(angle) - right * (side * Mathf.Sin(angle));
                return (p0 + f * (length * t), up);
            }, true, t =>
            {
                float angle = roll * SmoothArch(t) * Mathf.Deg2Rad;
                // turns about the far edge so it climbs onto the wall rather than spinning in place
                return Vector3.up * (HalfWidth * Mathf.Sin(angle)) + right * (side * HalfWidth * (1f - Mathf.Cos(angle)));
            });
            return this;
        }

        /// <summary>A loop of radius, moving sideways metres to the right over it so it misses itself</summary>
        public StuntTrack Loop(float radius, float sideways = 16f)
        {
            Vector3 p0 = position, f = heading, right = Right;
            float length = 2f * Mathf.PI * radius;
            Sweep(length, t =>
            {
                float a = 2f * Mathf.PI * t;
                Vector3 shift = right * (sideways * Smooth(t));
                Vector3 p = p0 + f * (radius * Mathf.Sin(a)) + Vector3.up * (radius * (1f - Mathf.Cos(a))) + shift;
                Vector3 centre = p0 + Vector3.up * radius + shift;
                return (p, centre - p);
            }, true);
            return this;
        }

        /// <summary>A kicker ramp curving up to angle degrees, a gap of gap metres and a landing
        /// drop metres lower that eases back to level.</summary>
        public StuntTrack Jump(float rampLength, float angle, float gap, float drop, float landingLength)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Quaternion rot = Quaternion.LookRotation(f);
            float slope = Mathf.Tan(angle * Mathf.Deg2Rad);
            Sweep(rampLength, t =>
            {
                float x = rampLength * t;
                float y = t > 0f ? slope * x * x / (2f * rampLength) : 0f;
                return (p0 + f * x + Vector3.up * y, Vector3.up);
            }, false);

            Vector3 lip = position;
            var launchColor = new Color(1f, 0.5f, 0.1f);
            for (int side = -1; side <= 1 && !plan; side += 2)
                ArenaKit.Box(Root, "TakeoffBeacon", lip + right * (side * (HalfWidth + 1.05f)) + Vector3.up * 2.2f,
                    new Vector3(0.55f, 4.4f, 0.55f), launchColor, rot, collider: false, art: "StuntTakeoffBeacon");

            Vector3 l0 = position + f * gap - Vector3.up * drop;
            var landColor = new Color(0.2f, 0.95f, 0.55f);
            for (int side = -1; side <= 1 && !plan; side += 2)
                ArenaKit.Box(Root, "LandingBeacon", l0 + right * (side * (HalfWidth + 1.05f)) + Vector3.up * 2.6f,
                    new Vector3(0.55f, 5.2f, 0.55f), landColor, rot, collider: false, art: "StuntLandingBeacon");

            float landingSlope = Mathf.Tan(angle * 0.6f * Mathf.Deg2Rad);
            Sweep(landingLength, t =>
            {
                float x = landingLength * t;
                return (l0 + f * x - Vector3.up * (landingSlope * (x - x * x / (2f * landingLength))), Vector3.up);
            }, true);
            return this;
        }

        /// <summary>Rollers: count humps height metres tall over length, level at both ends. Fast, the car hops from crest to crest.</summary>
        public StuntTrack Waves(float length, int count, float height)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t) + Vector3.up * (height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * count * t))), Vector3.up), true);
            return this;
        }

        /// <summary>Banked S bends: sways sway m each side, waves times over length, leaning up to bank; ends on its line</summary>
        public StuntTrack Slalom(float length, float sway, int waves, float bank)
        {
            Vector3 p0 = position, f = heading, right = Right;
            float phase = 2f * Mathf.PI * waves;
            float k = phase / length;
            pieceSpeed = Mathf.Sqrt(9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)) / Mathf.Max(0.001f, sway * k * k));
            float Window(float t) => Smooth(Mathf.Min(t, 1f - t) * 5f);
            Vector3 Across(float t)
            {
                const float e = 1e-3f;
                float slope = sway * (Mathf.Sin(phase * (t + e)) * Window(t + e) - Mathf.Sin(phase * (t - e)) * Window(t - e)) / (2f * e * length);
                return Vector3.Cross(Vector3.up, f + right * slope).normalized;
            }
            // squared so the lean passes through level gently and the edge never kinks
            float Lean(float t)
            {
                float s = -Mathf.Sin(phase * t) * Window(t);
                return bank * s * Mathf.Abs(s) * Mathf.Deg2Rad;
            }
            Sweep(length * 1.1f, t =>
            {
                float lean = Lean(t);
                return (p0 + f * (length * t) + right * (sway * Mathf.Sin(phase * t) * Window(t)), Vector3.up * Mathf.Cos(lean) + Across(t) * Mathf.Sin(lean));
            }, true, t =>
            {
                float lean = Lean(t);
                return Vector3.up * (HalfWidth * Mathf.Abs(Mathf.Sin(lean))) + Across(t) * (Mathf.Sign(lean) * HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A funnel: a banked turn of degrees winding from outerRadius to innerRadius while climbing rise; leaves level</summary>
        public StuntTrack Funnel(float degrees, float outerRadius, float innerRadius, float bank, float rise)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (outerRadius * side);
            Vector3 from = Flat(p0 - centre);
            float length = Mathf.Abs(degrees) * Mathf.Deg2Rad * (outerRadius + innerRadius) * 0.5f;
            pieceSpeed = Mathf.Sqrt(innerRadius * 9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)));
            Vector3 At(float t) => centre + Quaternion.AngleAxis(degrees * t, Vector3.up) * from * Mathf.Lerp(outerRadius, innerRadius, Smooth(t)) + Vector3.up * (rise * Smooth(t));
            Sweep(length, t =>
            {
                Vector3 p = At(t);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return (p, Vector3.up * Mathf.Cos(lean) + Flat(centre - p) * Mathf.Sin(lean));
            }, true, t =>
            {
                Vector3 p = At(t);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + Flat(centre - p) * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A corkscrew: over length the road rolls once round an axis radius above it, up the side wall first, level at both ends</summary>
        public StuntTrack Corkscrew(float length, float radius, float side)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Sweep(length * 1.4f, t =>
            {
                float a = 2f * Mathf.PI * Smooth(t);
                Vector3 axis = p0 + f * (length * t) + Vector3.up * radius;
                Vector3 toRoad = right * (side * radius * Mathf.Sin(a)) - Vector3.up * (radius * Mathf.Cos(a));
                return (axis + toRoad, -toRoad);
            }, true);
            return this;
        }

        /// <summary>The finish: a gate over the last checkpoint, plus start arch and visual gates on intermediate checkpoints</summary>
        public StuntTrack Finish()
        {
            if (plan) return this;
            BuildColliders();
            Supports();
            var gateColor = new Color(0.15f, 0.92f, 1f);
            var accentColor = new Color(1f, 0.85f, 0.2f);
            if (Checkpoints.Count > 0)
            {
                var start = Checkpoints[0];
                Vector3 sPos = start.position - Vector3.up * 0.6f + (start.rotation * Vector3.forward) * 28f;
                Vector3 sRight = start.rotation * Vector3.right;
                for (int side = -1; side <= 1; side += 2)
                    ArenaKit.Box(Root, "StartPost", sPos + sRight * (side * (HalfWidth + 1.2f)) + Vector3.up * 3f,
                        new Vector3(0.7f, 6f, 0.7f), gateColor, start.rotation, collider: false, art: "StuntStartPost");
                ArenaKit.Box(Root, "StartBanner", sPos + Vector3.up * 6.2f, new Vector3(HalfWidth * 2f + 3.1f, 1.0f, 0.4f),
                    accentColor, start.rotation, collider: false, art: "StuntStartBanner");
                ArenaKit.Box(Root, "StartLine", sPos + Vector3.up * 0.02f, new Vector3(HalfWidth * 2f - 0.2f, 0.04f, 0.7f),
                     Color.white, start.rotation, collider: false);
            }

            for (int c = 1; c < Checkpoints.Count - 1; c++)
            {
                var cp = Checkpoints[c];
                Vector3 cpPos = cp.position - Vector3.up * 0.6f;
                Vector3 cpRight = cp.rotation * Vector3.right;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 postPos = cpPos + cpRight * (side * (HalfWidth + 1.05f));
                    ArenaKit.Box(Root, $"CheckpointPost_{c}", postPos + Vector3.up * 2.4f, new Vector3(0.45f, 4.8f, 0.45f), gateColor,
                        cp.rotation, collider: false, art: "StuntCheckpointPost");
                    if (!ArenaKit.HasModel("StuntCheckpointPost"))
                        ArenaKit.Box(Root, $"CheckpointCap_{c}", postPos + Vector3.up * 5.0f, new Vector3(0.75f, 0.45f, 0.75f), accentColor,
                        cp.rotation, collider: false);
                }
                ArenaKit.Box(Root, $"CheckpointLine_{c}", cpPos + Vector3.up * 0.02f, new Vector3(HalfWidth * 2f - 0.4f, 0.04f, 0.55f),
                    gateColor, cp.rotation, collider: false);
            }

            var colour = new Color(0.1f, 0.1f, 0.12f);
            Vector3 p = position;
            // the race tracks' chequered arch; the posts' colliders stay where they were
            bool kit = PartyGate.Chequered(Root, "FinishGate", p, Quaternion.LookRotation(heading), HalfWidth + 1.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                var post = ArenaKit.Box(Root, "FinishPost", p + Right * (side * (HalfWidth + 1.2f)) + Vector3.up * 3f, new Vector3(0.8f, 6f, 0.8f), colour,
                    Quaternion.LookRotation(heading), art: kit ? null : "StuntFinishPost");
                if (kit) post.GetComponent<Renderer>().enabled = false;
            }
            if (!kit)
                ArenaKit.Box(Root, "FinishBanner", p + Vector3.up * 6.2f, new Vector3(HalfWidth * 2f + 3.2f, 1.2f, 0.4f), Color.white,
                    Quaternion.LookRotation(heading), collider: false, art: "StuntFinishBanner");
            // chequered tiles a hair narrower than their spacing so tops never overlap
            for (int i = -5; i <= 5; i++)
                ArenaKit.Box(Root, "Chequer", p + Right * (i * 1.1f) + Vector3.up * 0.02f, new Vector3(1.096f, 0.04f, 1.1f),
                    i % 2 == 0 ? Color.white : colour, Quaternion.LookRotation(heading), collider: false);
            return this;
        }

        /// <summary>Sweeps the road along path (t 0..1 to centre point and up hint) over about length m; the end starts the next piece, and is a checkpoint if checkpoint</summary>
        void Sweep(float length, System.Func<float, (Vector3 point, Vector3 up)> path, bool checkpoint, System.Func<float, Vector3> lift = null,
            System.Func<float, Vector2> widen = null)
        {
            int segments = Mathf.Max(2, Mathf.CeilToInt(length / SampleStep));
            var frames = new (Vector3 p, Vector3 f, Vector3 u)[segments + 1];
            // road wider than usual by this much on the left (x) and right (y), a fork's deck
            Vector2[] extras = null;
            if (widen != null && !plan)
            {
                extras = new Vector2[segments + 1];
                for (int i = 0; i <= segments; i++) extras[i] = widen(i / (float)segments);
            }
            // a quarter metre either side at least: the difference of two points far out (maps sit thousands of metres off) loses
            // float precision, and a heading off by a degree took every later piece metres off line
            float e = Mathf.Max(1e-3f, 0.25f / Mathf.Max(length, 0.01f));
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                var (baseP, upHint) = path(t);
                Vector3 p = lift != null ? baseP + lift(t) : baseP;
                Vector3 ahead = path(t + e).point - path(t - e).point;
                Vector3 f = ahead.sqrMagnitude > 1e-10f ? ahead.normalized : heading;
                Vector3 u = (upHint - f * Vector3.Dot(upHint, f)).normalized;
                if (u.sqrMagnitude < 0.5f) u = Vector3.up;
                frames[i] = (p, f, u);
                Line.Add(p);
                LineUp.Add(u);
                LineSpeed.Add(pieceSpeed);
                LowestY = Mathf.Min(LowestY, p.y);
                segmentMinY = Mathf.Min(segmentMinY, p.y);
            }

            if (hasLastFrame)
                frames[0] = lastEndFrame;

            var end = frames[segments];
            position = end.p;
            heading = Flat(end.f);
            if (checkpoint)
            {
                end.f = heading;
                end.u = Vector3.up;
                frames[segments] = end;
            }

            if (!plan)
            {
                Color baseColor = PieceColors[pieceCount % PieceColors.Length];
                Color railColor = Color.Lerp(baseColor, new Color(0.1f, 0.12f, 0.16f), 0.42f);

                var go = new GameObject($"Piece_{pieceCount}");
                go.transform.SetParent(Root, false);
                var mesh = BuildMesh(frames, extras, capStart: !hasLastFrame, capEnd: !checkpoint);
                if (!hasLastFrame || runs.Count == 0) runs.Add(new List<Mesh>());
                runs[^1].Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = new[]
                {
                    ArenaKit.Lit(baseColor),
                    ArenaKit.Lit(railColor),
                    ArenaKit.Lit(StripeColor),
                };
                go.AddComponent<StuntSurface>();
            }
            pieceCount++;

            lastEndFrame = end;
            hasLastFrame = checkpoint;
            if (checkpoint && !quiet)
            {
                Checkpoints.Add(new Checkpoint
                {
                    position = end.p + Vector3.up * 0.6f,
                    rotation = Quaternion.LookRotation(heading),
                    lineIndex = Line.Count - 1,
                    minY = segmentMinY,
                });
                segmentMinY = end.p.y;
            }
        }

        /// <summary>One collider per unbroken run of pieces, meshes joined and vertices welded; separate colliders made cars hop at the seam</summary>
        public void BuildColliders()
        {
            if (collidersBuilt) return;
            collidersBuilt = true;
            foreach (var branch in branches) branch.BuildColliders();
            for (int r = 0; r < runs.Count; r++)
            {
                var parts = new List<CombineInstance>();
                foreach (var mesh in runs[r])
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = Matrix4x4.identity });
                var joined = new Mesh { name = $"StuntRoad_{r}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                joined.CombineMeshes(parts.ToArray(), true, false);
                var go = new GameObject($"RoadCollider_{r}");
                go.transform.SetParent(Root, false);
                var collider = go.AddComponent<MeshCollider>();
                collider.cookingOptions = MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.EnableMeshCleaning
                                          | MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.UseFastMidphase;
                collider.sharedMesh = joined;
                go.AddComponent<StuntSurface>();
            }
        }

        /// <summary>Steel pillars from under the flat road into the cloud sea, none where other road is below or under loops and wall rides</summary>
        void Supports()
        {
            Physics.SyncTransforms();
            float cloud = LowestY - 55f;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (var p in Line)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Pillars(Line, LineUp, cloud);
            foreach (var branch in branches) Pillars(branch.Line, branch.LineUp, cloud);
            if (min.x > max.x) return;
            Vector3 middle = (min + max) * 0.5f;
            Vector3 size = max - min + new Vector3(400f, 0f, 400f);
            var sea = ArenaKit.Box(Root, "CloudSea", new Vector3(middle.x, cloud, middle.z), new Vector3(size.x, 0.2f, size.z), Color.white, collider: false);
            var r = sea.GetComponent<Renderer>();
            cloudMaterial = ArenaKit.Glow(new Color(0.93f, 0.95f, 1f, 0.92f), 1.05f);
            r.sharedMaterial = cloudMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // clear high sky over this track only, haze hiding the cloud's edge
            float radius = 0f;
            foreach (var q in Line) radius = Mathf.Max(radius, Vector3.Distance(new Vector3(q.x, middle.y, q.z), middle));
            var air = new GameObject("Sky");
            air.transform.SetParent(Root, false);
            air.transform.position = middle;
            air.AddComponent<CarParty.Fx.DriftAtmosphere>()
                .Within(Mathf.Min(radius + 80f, 440f))
                .ClearToSky()
                .Configure(new Vector3(42f, -30f, 0f), new Color(1f, 0.96f, 0.88f), 1.5f, new Color(0.78f, 0.87f, 0.98f), 0.0022f,
                    new Color(0.5f, 0.72f, 0.96f), new Color(0.55f, 0.72f, 1f), new Color(0.9f, 0.9f, 0.95f), new Color(0.8f, 0.84f, 0.9f), 1.1f);
            var random = new System.Random(Line.Count);
            for (int k = 0; k < 40; k++)
            {
                Vector3 at = new(min.x - 150f + (float)random.NextDouble() * (size.x - 100f), cloud + 2f,
                    min.z - 150f + (float)random.NextDouble() * (size.z - 100f));
                float w = 20f + (float)random.NextDouble() * 40f;
                var puff = ArenaKit.Cylinder(Root, "CloudPuff", at, w, 6f + (float)random.NextDouble() * 8f, Color.white);
                var pr = puff.GetComponent<Renderer>();
                pr.sharedMaterial = cloudMaterial;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void Pillars(List<Vector3> line, List<Vector3> lineUp, float cloud)
        {
            var steel = new Color(0.2f, 0.22f, 0.26f);
            var band = new Color(0.95f, 0.75f, 0.2f);
            float since = 12f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector3 p = line[i];
                since += Vector3.Distance(p, line[i - 1]);
                if (since < 26f || lineUp[i].y < 0.97f) continue;
                Vector3 under = p - Vector3.up * (Thickness + 0.05f);
                // other road underneath (a spiral's lower turn): no pillar through it
                if (Physics.Raycast(under, Vector3.down, under.y - cloud, ~0, QueryTriggerInteraction.Ignore)) continue;
                since = 0f;
                float height = under.y - cloud;
                // top inside the cap, not level with it
                var pillar = ArenaKit.Box(Root, "Pillar", under + Vector3.down * ((height + 0.4f) * 0.5f), new Vector3(1.4f, height - 0.4f, 1.4f), steel, collider: false);
                pillar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ArenaKit.Box(Root, "PillarCap", under + Vector3.down * 0.4f, new Vector3(3.2f, 0.8f, 2.2f), steel,
                    Quaternion.LookRotation(Flat(line[i] - line[i - 1])), collider: false);
                ArenaKit.Box(Root, "PillarBand", under + Vector3.down * 3f, new Vector3(1.5f, 0.5f, 1.5f), band, collider: false)
                    .GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        Material cloudMaterial;

        /// <summary>Lets go of what the track made that is not an asset (its cloud's material)</summary>
        public void Dispose()
        {
            if (cloudMaterial) Object.Destroy(cloudMaterial);
        }

        // a point of the cross-section out from the centre, on a road wider by extra (left, right): the lanes stretch, the stripe stays
        static float Wide(float x, Vector2 extra)
        {
            float a = Mathf.Abs(x);
            if (a <= StripeHalfWidth) return x;
            float e = x > 0f ? extra.y : extra.x;
            return Mathf.Sign(x) * (a + e * Mathf.Min(1f, (a - StripeHalfWidth) / (HalfWidth - StripeHalfWidth)));
        }

        static Mesh BuildMesh((Vector3 p, Vector3 f, Vector3 u)[] frames, Vector2[] extras, bool capStart, bool capEnd)
        {
            Vector2 Extra(int i) => extras != null ? extras[i] : Vector2.zero;
            var vertices = new List<Vector3>();
            var roadTriangles = new List<int>();
            var railTriangles = new List<int>();
            var stripeTriangles = new List<int>();
            int count = frames.Length;

            // road top in three coplanar strips (no z-fighting or collider step), each lane in three so a twisting road does not fold a wide quad into a ridge
            float lane = (HalfWidth - StripeHalfWidth) / 3f;
            (float x0, float x1, bool center)[] roadStrips =
            {
                (-HalfWidth, -HalfWidth + lane, false), (-HalfWidth + lane, -HalfWidth + 2f * lane, false), (-HalfWidth + 2f * lane, -StripeHalfWidth, false),
                (-StripeHalfWidth, StripeHalfWidth, true),
                (StripeHalfWidth, StripeHalfWidth + lane, false), (StripeHalfWidth + lane, StripeHalfWidth + 2f * lane, false), (StripeHalfWidth + 2f * lane, HalfWidth, false),
            };
            foreach (var (x0, x1, center) in roadStrips)
            {
                int baseIndex = vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    var (p, f, u) = frames[i];
                    Vector3 r = Vector3.Cross(u, f);
                    vertices.Add(p + r * Wide(x0, Extra(i)));
                    vertices.Add(p + r * Wide(x1, Extra(i)));
                }
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    var target = center && (i / 3) % 2 == 0 ? stripeTriangles : roadTriangles;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            // barriers (edges 1, 2, 6, 7) use railTriangles; sides and bottom (3, 4, 5) use roadTriangles
            for (int edge = 1; edge < Profile.Length; edge++)
            {
                Vector2 a = Profile[edge], b = Profile[(edge + 1) % Profile.Length];
                int baseIndex = vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    var (p, f, u) = frames[i];
                    Vector3 r = Vector3.Cross(u, f);
                    vertices.Add(p + r * Wide(a.x, Extra(i)) + u * a.y);
                    vertices.Add(p + r * Wide(b.x, Extra(i)) + u * b.y);
                }
                var target = edge is 1 or 2 or 6 or 7 ? railTriangles : roadTriangles;
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            // caps at open ends only, three convex quads so no triangle crosses the road surface
            for (int endIndex = 0; endIndex < 2; endIndex++)
            {
                if (endIndex == 0 ? !capStart : !capEnd) continue;
                int end = endIndex == 0 ? 0 : count - 1;
                var (p, f, u) = frames[end];
                Vector3 r = Vector3.Cross(u, f);
                int baseIndex = vertices.Count;
                foreach (var point in Profile) vertices.Add(p + r * Wide(point.x, Extra(end)) + u * point.y);
                for (int i = 0; i < CapTriangles.Length; i += 3)
                {
                    int a = baseIndex + CapTriangles[i];
                    int b = baseIndex + CapTriangles[i + 1];
                    int c = baseIndex + CapTriangles[i + 2];
                    if (end == 0) { roadTriangles.Add(a); roadTriangles.Add(b); roadTriangles.Add(c); }
                    else { roadTriangles.Add(a); roadTriangles.Add(c); roadTriangles.Add(b); }
                }
            }

            var mesh = new Mesh { name = "StuntPiece", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 3 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(roadTriangles, 0);
            mesh.SetTriangles(railTriangles, 1);
            mesh.SetTriangles(stripeTriangles, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void Sweeper(Vector3 at, float speed)
        {
            var bar = ArenaKit.Box(Root, "Sweeper", at + Vector3.up * 0.9f, new Vector3(HalfWidth * 1.7f, 1.2f, 0.9f), new Color(0.95f, 0.2f, 0.2f),
                art: "StuntSweeper");
            var body = bar.AddComponent<Rigidbody>();
            body.isKinematic = true;
            bar.AddComponent<Rotator>().DegreesPerSecond = speed;
            ArenaKit.Cylinder(Root, "Hub", at + Vector3.up * 1f, 1.2f, 2f, new Color(0.2f, 0.2f, 0.22f), art: "StuntHub");
        }
    }
}
