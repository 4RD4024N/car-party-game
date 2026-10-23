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
        const float SampleStep = 1.5f;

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

        /// <summary>The finish: a gate over the last checkpoint, plus start arch and visual gates on intermediate checkpoints.</summary>
        public StuntTrack Finish()
        {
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
            // A chequered line on the road.
            for (int i = -5; i <= 5; i++)
                ArenaKit.Box(Root, "Chequer", p + Right * (i * 1.1f) + Vector3.up * 0.02f, new Vector3(1.1f, 0.04f, 1.1f),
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
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                ArenaKit.Lit(baseColor),
                ArenaKit.Lit(railColor),
                ArenaKit.Lit(StripeColor),
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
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

        static Mesh BuildMesh((Vector3 p, Vector3 f, Vector3 u)[] frames, bool capStart, bool capEnd)
        {
            var vertices = new List<Vector3>();
            var roadTriangles = new List<int>();
            var railTriangles = new List<int>();
            var stripeTriangles = new List<int>();
            int count = frames.Length;

            // Road top surface split into 3 coplanar strips (left lane, center dashed stripe, right lane) so there is zero Z-fighting or collider step.
            (float x0, float x1, bool center)[] roadStrips =
            {
                (-HalfWidth, -StripeHalfWidth, false),
                (-StripeHalfWidth, StripeHalfWidth, true),
                (StripeHalfWidth, HalfWidth, false),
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
                    var target = center && (i / 2) % 2 == 0 ? stripeTriangles : roadTriangles;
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
