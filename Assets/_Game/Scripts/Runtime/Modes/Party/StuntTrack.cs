using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A stunt track built in code from pieces (straights, hills, banked turns, spirals, wall rides, loops, kickers
    /// over gaps), each a road with rails swept along a path. The same on every machine. The surfaces are
    /// <see cref="StuntSurface"/>s, so a car at speed sticks to walls and loops. Gives back the checkpoints (the end of
    /// every piece that ends on flat road) and the road's centre line for the bots.
    /// </summary>
    public class StuntTrack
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
        public float LowestY = float.MaxValue;
        public Transform Root { get; }

        const float HalfWidth = 6f;
        const float StripeHalfWidth = 0.35f;
        const float RailHeight = 1f;
        const float RailWidth = 0.6f;
        const float Thickness = 0.7f;
        /// <summary>About how far apart (m) the road's centre-line points are (<see cref="Line"/>).</summary>
        public const float SampleStep = 1f;

        // The road's cross-section, closed, in (right, up) around its centre line: the road top first, then the rails.
        static readonly Vector2[] Profile =
        {
            new(-HalfWidth, 0f), new(HalfWidth, 0f), new(HalfWidth, RailHeight), new(HalfWidth + RailWidth, RailHeight),
            new(HalfWidth + RailWidth, -Thickness), new(-HalfWidth - RailWidth, -Thickness),
            new(-HalfWidth - RailWidth, RailHeight), new(-HalfWidth, RailHeight),
        };

        // Three convex quads (left rail, bottom slab, right rail) so end caps never span across the road bed.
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

        // Where the next piece starts: a point, a flat heading (pieces start and end on level road, except the kicker).
        Vector3 position;
        Vector3 heading;
        (Vector3 p, Vector3 f, Vector3 u) lastEndFrame;
        bool hasLastFrame;
        float segmentMinY;
        int pieceCount;
        // The speed hint the piece being swept gives its points (see LineSpeed).
        float pieceSpeed = float.MaxValue;
        // The road's runs: pieces joined end to end (no gap between them), their meshes made one collider each (see
        // BuildColliders).
        readonly List<List<Mesh>> runs = new();
        bool collidersBuilt;

        public StuntTrack(string name, Vector3 start, Vector3 direction)
        {
            Root = ArenaKit.Root(name);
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

        // ================= Pieces =================

        public StuntTrack Straight(float length, int sweepers = 0)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t), Vector3.up), true);
            for (int i = 0; i < sweepers; i++)
                Sweeper(p0 + f * (length * (i + 1) / (sweepers + 1)), i % 2 == 0 ? 70f : -85f);
            return this;
        }

        /// <summary>
        /// A straight with a speed pad (<see cref="StuntBoostPad"/>) on its middle third: glowing chevrons that fling a car
        /// on toward the next stunt.
        /// </summary>
        public StuntTrack BoostStraight(float length)
        {
            Vector3 p0 = position, f = heading;
            Straight(length);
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
                    // One arm of a chevron pointing down the road.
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

        /// <summary>Up (or down) <paramref name="rise"/> metres over <paramref name="length"/>, level at both ends.</summary>
        public StuntTrack Hill(float length, float rise)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t) + Vector3.up * (rise * Smooth(t)), Vector3.up), true);
            return this;
        }

        /// <summary>
        /// A turn of <paramref name="degrees"/> (positive right) on a <paramref name="radius"/>, banked toward its inside
        /// up to <paramref name="bank"/> degrees at the middle, climbing <paramref name="rise"/> (a spiral when it goes round).
        /// </summary>
        public StuntTrack Turn(float degrees, float radius, float bank = 30f, float rise = 0f)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (radius * side);
            float length = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
            // Round a banked bend about as fast as the grip and the bank hold a car on it (generous: the rails catch it).
            pieceSpeed = Mathf.Sqrt(radius * 9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)));
            Sweep(length, t =>
            {
                var turn = Quaternion.AngleAxis(degrees * t, Vector3.up);
                Vector3 p = centre + turn * (p0 - centre) + Vector3.up * (rise * Smooth(t));
                // Leaning toward the centre: the up tips to the inside of the bend.
                Vector3 inward = Flat(centre - p);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return (p, Vector3.up * Mathf.Cos(lean) + inward * Mathf.Sin(lean));
            }, true, t =>
            {
                var turn = Quaternion.AngleAxis(degrees * t, Vector3.up);
                Vector3 p = centre + turn * (p0 - centre);
                Vector3 inward = Flat(centre - p);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                // Pivot about the inside edge so the inner lane stays at road height rather than dipping into a hole.
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + inward * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A wall ride: the road rolls up onto its side (<paramref name="roll"/> degrees, toward <paramref name="side"/>: +1 right) and back.</summary>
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
                // The road turns about its far edge, so it climbs onto the wall rather than spinning in place.
                return Vector3.up * (HalfWidth * Mathf.Sin(angle)) + right * (side * HalfWidth * (1f - Mathf.Cos(angle)));
            });
            return this;
        }

        /// <summary>A loop of <paramref name="radius"/>, moving <paramref name="sideways"/> metres to the right over it so it misses itself.</summary>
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

        /// <summary>A kicker ramp curving up to <paramref name="angle"/> degrees, a gap of <paramref name="gap"/> metres and a landing
        /// <paramref name="drop"/> metres lower that eases back to level.</summary>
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
            for (int side = -1; side <= 1; side += 2)
                ArenaKit.Box(Root, "TakeoffBeacon", lip + right * (side * (HalfWidth + 1.05f)) + Vector3.up * 2.2f,
                    new Vector3(0.55f, 4.4f, 0.55f), launchColor, rot, collider: false, art: "StuntTakeoffBeacon");

            // Over the gap: nothing to drive on.
            Vector3 l0 = position + f * gap - Vector3.up * drop;
            var landColor = new Color(0.2f, 0.95f, 0.55f);
            for (int side = -1; side <= 1; side += 2)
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

        /// <summary>Rollers: <paramref name="count"/> humps <paramref name="height"/> metres tall over <paramref name="length"/>, level at both ends. Fast, the car hops from crest to crest.</summary>
        public StuntTrack Waves(float length, int count, float height)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t) + Vector3.up * (height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * count * t))), Vector3.up), true);
            return this;
        }

        /// <summary>
        /// One banked S after another: the road sways <paramref name="sway"/> metres to each side, <paramref name="waves"/>
        /// times over <paramref name="length"/>, and leans up to <paramref name="bank"/> degrees into each bend. It ends on
        /// the line it set out on.
        /// </summary>
        public StuntTrack Slalom(float length, float sway, int waves, float bank)
        {
            Vector3 p0 = position, f = heading, right = Right;
            float phase = 2f * Mathf.PI * waves;
            float k = phase / length;
            pieceSpeed = Mathf.Sqrt(9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)) / Mathf.Max(0.001f, sway * k * k));
            float Window(float t) => Smooth(Mathf.Min(t, 1f - t) * 5f);
            Vector3 Across(float t) // square to the road where it is
            {
                const float e = 1e-3f;
                float slope = sway * (Mathf.Sin(phase * (t + e)) * Window(t + e) - Mathf.Sin(phase * (t - e)) * Window(t - e)) / (2f * e * length);
                return Vector3.Cross(Vector3.up, f + right * slope).normalized;
            }
            // Squared, so the lean passes through level gently and the road's edge never kinks where the bends change hands.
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

        /// <summary>
        /// A funnel: a banked turn of <paramref name="degrees"/> (positive right) that winds in from
        /// <paramref name="outerRadius"/> to <paramref name="innerRadius"/> about a fixed centre while it climbs
        /// <paramref name="rise"/> (negative: down). Leaves on the inner radius, level.
        /// </summary>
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

        /// <summary>
        /// A corkscrew: over <paramref name="length"/> the road rolls once round an axis <paramref name="radius"/> above it,
        /// going up the <paramref name="side"/> wall (+1 right) first, over the top and back down onto its line: the inside
        /// of a giant tube. Level at both ends.
        /// </summary>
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

        /// <summary>The finish: a gate over the last checkpoint, plus start arch and visual gates on intermediate checkpoints.</summary>
        public StuntTrack Finish()
        {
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
            for (int side = -1; side <= 1; side += 2)
                ArenaKit.Box(Root, "FinishPost", p + Right * (side * (HalfWidth + 1.2f)) + Vector3.up * 3f, new Vector3(0.8f, 6f, 0.8f), colour,
                    Quaternion.LookRotation(heading), art: "StuntFinishPost");
            ArenaKit.Box(Root, "FinishBanner", p + Vector3.up * 6.2f, new Vector3(HalfWidth * 2f + 3.2f, 1.2f, 0.4f), Color.white,
                Quaternion.LookRotation(heading), collider: false, art: "StuntFinishBanner");
            // A chequered line on the road (tiles a hair narrower than their spacing, so neighbours' tops never overlap).
            for (int i = -5; i <= 5; i++)
                ArenaKit.Box(Root, "Chequer", p + Right * (i * 1.1f) + Vector3.up * 0.02f, new Vector3(1.096f, 0.04f, 1.1f),
                    i % 2 == 0 ? Color.white : colour, Quaternion.LookRotation(heading), collider: false);
            return this;
        }

        // ================= Building =================

        /// <summary>
        /// Sweeps the road along <paramref name="path"/> (t 0..1 → centre point, an up hint) over about
        /// <paramref name="length"/> metres; the piece's end becomes the next one's start, and (if
        /// <paramref name="checkpoint"/>) a checkpoint.
        /// </summary>
        void Sweep(float length, System.Func<float, (Vector3 point, Vector3 up)> path, bool checkpoint, System.Func<float, Vector3> lift = null)
        {
            int segments = Mathf.Max(2, Mathf.CeilToInt(length / SampleStep));
            var frames = new (Vector3 p, Vector3 f, Vector3 u)[segments + 1];
            const float e = 1e-3f;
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

            Color baseColor = PieceColors[pieceCount % PieceColors.Length];
            Color railColor = Color.Lerp(baseColor, new Color(0.1f, 0.12f, 0.16f), 0.42f);

            var go = new GameObject($"Piece_{pieceCount}");
            go.transform.SetParent(Root, false);
            var mesh = BuildMesh(frames, capStart: !hasLastFrame, capEnd: !checkpoint);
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
            pieceCount++;

            lastEndFrame = end;
            hasLastFrame = checkpoint;
            if (checkpoint)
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

        /// <summary>
        /// The road's colliders: one for each unbroken run of pieces, their meshes joined and the shared vertices welded.
        /// Piece against piece, a car crossing the seam caught the edge of the next one and hopped (two colliders know
        /// nothing of each other); in one mesh the physics knows the edge for an inner one, flat road, and lets it be.
        /// </summary>
        public void BuildColliders()
        {
            if (collidersBuilt) return;
            collidersBuilt = true;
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

        /// <summary>
        /// What holds the track up, for looks: steel pillars from under the flat road down into a sea of cloud below
        /// the lowest of it (none where other road is underneath, none under loops and wall rides).
        /// </summary>
        void Supports()
        {
            Physics.SyncTransforms();
            float cloud = LowestY - 55f;
            var steel = new Color(0.2f, 0.22f, 0.26f);
            var band = new Color(0.95f, 0.75f, 0.2f);
            float since = 12f;
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            for (int i = 1; i < Line.Count; i++)
            {
                Vector3 p = Line[i];
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                since += Vector3.Distance(p, Line[i - 1]);
                if (since < 26f || LineUp[i].y < 0.97f) continue;
                Vector3 under = p - Vector3.up * (Thickness + 0.05f);
                // Another stretch of road underneath (a spiral's lower turn): no pillar through it.
                if (Physics.Raycast(under, Vector3.down, under.y - cloud, ~0, QueryTriggerInteraction.Ignore)) continue;
                since = 0f;
                float height = under.y - cloud;
                // Its top inside the cap, not level with the cap's top.
                var pillar = ArenaKit.Box(Root, "Pillar", under + Vector3.down * ((height + 0.4f) * 0.5f), new Vector3(1.4f, height - 0.4f, 1.4f), steel, collider: false);
                pillar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ArenaKit.Box(Root, "PillarCap", under + Vector3.down * 0.4f, new Vector3(3.2f, 0.8f, 2.2f), steel,
                    Quaternion.LookRotation(Flat(Line[i] - Line[i - 1])), collider: false);
                ArenaKit.Box(Root, "PillarBand", under + Vector3.down * 3f, new Vector3(1.5f, 0.5f, 1.5f), band, collider: false)
                    .GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (min.x > max.x) return;
            // The cloud sea: a soft white layer, wider than the track all round.
            Vector3 middle = (min + max) * 0.5f;
            Vector3 size = max - min + new Vector3(400f, 0f, 400f);
            var sea = ArenaKit.Box(Root, "CloudSea", new Vector3(middle.x, cloud, middle.z), new Vector3(size.x, 0.2f, size.z), Color.white, collider: false);
            var r = sea.GetComponent<Renderer>();
            cloudMaterial = ArenaKit.Glow(new Color(0.93f, 0.95f, 1f, 0.92f), 1.05f);
            r.sharedMaterial = cloudMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // A clear high sky over this track (and only this one: the others are near), its haze hiding the cloud's edge.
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
            // Puffs of cloud on it here and there.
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

        Material cloudMaterial;

        /// <summary>Lets go of what the track made that is not an asset (its cloud's material).</summary>
        public void Dispose()
        {
            if (cloudMaterial) Object.Destroy(cloudMaterial);
        }

        static Mesh BuildMesh((Vector3 p, Vector3 f, Vector3 u)[] frames, bool capStart, bool capEnd)
        {
            var vertices = new List<Vector3>();
            var roadTriangles = new List<int>();
            var railTriangles = new List<int>();
            var stripeTriangles = new List<int>();
            int count = frames.Length;

            // Road top surface split into 3 coplanar strips (left lane, center dashed stripe, right lane) so there is zero Z-fighting or collider step.
            // Each lane in three: on a twisting road (a bank, a wall ride) a wide quad folds along its diagonal into a
            // ridge a wheel feels; narrow ones stay all but flat.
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
                    vertices.Add(p + r * x0);
                    vertices.Add(p + r * x1);
                }
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    var target = center && (i / 3) % 2 == 0 ? stripeTriangles : roadTriangles;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            // Remaining edges of the profile: barriers (edges 1, 2, 6, 7) use railTriangles; outer sides & bottom (3, 4, 5) use roadTriangles.
            for (int edge = 1; edge < Profile.Length; edge++)
            {
                Vector2 a = Profile[edge], b = Profile[(edge + 1) % Profile.Length];
                int baseIndex = vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    var (p, f, u) = frames[i];
                    Vector3 r = Vector3.Cross(u, f);
                    vertices.Add(p + r * a.x + u * a.y);
                    vertices.Add(p + r * b.x + u * b.y);
                }
                var target = edge is 1 or 2 or 6 or 7 ? railTriangles : roadTriangles;
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            // Caps at open ends only, decomposed into three convex quads so no triangle crosses the road surface.
            for (int endIndex = 0; endIndex < 2; endIndex++)
            {
                if (endIndex == 0 ? !capStart : !capEnd) continue;
                int end = endIndex == 0 ? 0 : count - 1;
                var (p, f, u) = frames[end];
                Vector3 r = Vector3.Cross(u, f);
                int baseIndex = vertices.Count;
                foreach (var point in Profile) vertices.Add(p + r * point.x + u * point.y);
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
