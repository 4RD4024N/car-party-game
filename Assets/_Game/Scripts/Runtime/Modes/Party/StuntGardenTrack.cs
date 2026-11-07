using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Mini Bahçe" (the retheme of Yılan Yolu, longer than it): a tiny car in a garden. Rides on a giant hose, climbs
    /// round a flower pot, a corkscrew in the hose, a narrow leaf bridge, a slalom through the stalks, snails crossing
    /// the road. Builds a <see cref="StuntTrack"/> the mode runs like any other: it fills in the track's public lists
    /// (checkpoints, centre line, up, speed hints, lowest point) and puts its own road, with the same cross-section and
    /// collider treatment, under the track's root. New pieces over StuntTrack's: <see cref="Bumps"/>,
    /// <see cref="Slalom"/>, <see cref="Corkscrew"/>, <see cref="LeafBridge"/>, the sprinkler and snail straights.
    /// </summary>
    public sealed partial class StuntGardenTrack
    {
        /// <summary>The map, starting at <paramref name="start"/> heading +Z. It runs off to +X (the side with no other map), the road 57 m at most to -X.</summary>
        public static StuntTrack Build(Vector3 start) => new StuntGardenTrack(start).Compose();

        const float HalfWidth = 6f;
        const float StripeHalfWidth = 0.35f;
        const float RailHeight = 1f;
        const float RailWidth = 0.6f;
        const float Thickness = 0.7f;

        struct Frame
        {
            public Vector3 p, f, u;
            public float w;
        }

        struct Look
        {
            public Color road, rail, band, stripe;
        }

        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // Palette cells, so each carries its surface: plank boards, hose plastic, flower-pot clay, a leaf's green.
        static readonly Look Plank = new() { road = Hex(0xC48D55), rail = Hex(0x3E8A48), band = Hex(0xFAD940), stripe = Hex(0xF2F2ED) };
        static readonly Look Hose = new() { road = Hex(0x3E8A48), rail = Hex(0xFAD940), band = Hex(0xF28C26), stripe = Hex(0xF2F2ED) };
        static readonly Look Clay = new() { road = Hex(0xC66A3D), rail = Hex(0x9C4F32), band = Hex(0xF0E6D0), stripe = Hex(0xF0E6D0) };
        static readonly Look LeafGreen = new() { road = Hex(0x6FA84A), rail = Hex(0x4A8442), band = Hex(0x5C9E4D), stripe = Hex(0xC8D88A) };

        readonly StuntTrack track;
        readonly Transform root;
        readonly List<Vector3> line;
        readonly List<Vector3> lineUp;
        readonly List<float> lineSpeed;
        readonly List<List<Mesh>> runs = new();
        readonly StuntGardenCleanup cleanup;

        Vector3 position;
        Vector3 heading;
        Frame lastEndFrame;
        bool hasLastFrame;
        float segmentMinY;
        int pieceCount;
        float pieceSpeed = float.MaxValue;
        Func<float, float> pieceWidth;
        Look look = Plank;
        Frame[] lastFrames;

        StuntGardenTrack(Vector3 start)
        {
            track = new StuntTrack("StuntMap_Snake", start, Vector3.forward);
            root = track.Root;
            line = track.Line;
            lineUp = track.LineUp;
            lineSpeed = track.LineSpeed;
            cleanup = root.gameObject.AddComponent<StuntGardenCleanup>();
            position = start;
            heading = Vector3.forward;
            segmentMinY = start.y;
        }

        StuntTrack Compose()
        {
            // The snake's opening: from one hose wall to the other.
            Use(Plank).Straight(60f).Turn(45f, 30f, 35f);
            Use(Hose).WallRide(60f, 80f, -1f);
            var rideA = lastFrames;
            Use(Plank).Turn(-90f, 30f, 45f);
            Use(Hose).WallRide(60f, 80f, 1f);
            var rideB = lastFrames;
            Use(Plank).Turn(45f, 30f, 35f).Sprinkler(30f).Bumps(112f, 1.2f, 4).Straight(24f);

            // Up round the flower pot (its middle is the turn's centre), out heading +X.
            potCentre = position - Right * 28f;
            Use(Clay).Turn(-270f, 28f, 35f, 20f);

            // Speed pads into the double loop, then the corkscrew in the hose.
            Use(Plank).Straight(24f).BoostStraight(36f).Loop(14f, 18f).Straight(16f).BoostStraight(30f).Loop(15f, -18f).Straight(26f).Straight(40f);
            Use(Hose).Corkscrew(150f, 9f, 1f);
            var coil = lastFrames;
            Use(Plank).Straight(34f);

            // The leaf bridge; its checkpoint at the end of the wide road after it (a car is never put back on the narrow part).
            int leafFrom = line.Count;
            Use(LeafGreen).LeafBridge(90f, 3.8f).Straight(36f);

            // Back along the other side, through the stalks, down a hill, over the first jump.
            Use(Plank).Turn(-180f, 36f, 30f);
            int slalomFrom = line.Count;
            Slalom(280f, 10f, 2, 22f);
            Hill(50f, -18f).Straight(32f).Jump(18f, 20f, 24f, 5f, 34f).Straight(50f).Turn(90f, 34f, 45f);

            // Two snails crossing, the banked bend on the hose, the last jump down to the finish.
            int snailsFrom = line.Count;
            SnailStraight(90f);
            Use(Hose).Turn(90f, 36f, 68f);
            var bend = lastFrames;
            Use(Plank).Straight(24f).Straight(36f).Jump(20f, 24f, 34f, 8f, 40f).Straight(90f);

            BuildColliders();
            Dress(rideA, rideB, coil, bend, leafFrom, slalomFrom, snailsFrom);
            return track;
        }

        Vector3 Right => Vector3.Cross(Vector3.up, heading);

        StuntGardenTrack Use(Look next)
        {
            look = next;
            return this;
        }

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

        // ================= The pieces StuntTrack has too (the same shapes and numbers) =================

        StuntGardenTrack Straight(float length)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t), Vector3.up), true);
            return this;
        }

        StuntGardenTrack BoostStraight(float length)
        {
            Vector3 p0 = position, f = heading;
            Straight(length);
            float padLength = Mathf.Min(14f, length * 0.45f);
            var rotation = Quaternion.LookRotation(f);
            var pad = new GameObject("BoostPad");
            pad.transform.SetParent(root, false);
            pad.transform.SetPositionAndRotation(p0 + f * (length * 0.5f) + Vector3.up * 0.05f, rotation);
            var material = ArenaKit.Glow(new Color(0.15f, 0.95f, 1f), 3f);
            cleanup.Add(material);
            var chevrons = new List<Renderer>();
            int rows = Mathf.Max(2, Mathf.FloorToInt(padLength / 3.5f));
            for (int k = 0; k < rows; k++)
            {
                float z = -padLength * 0.5f + (k + 0.5f) * padLength / rows;
                for (int side = -1; side <= 1; side += 2)
                {
                    // The two arms of a chevron touch at the middle: one a little above the other.
                    var arm = ArenaKit.Box(pad.transform, "Chevron", pad.transform.TransformPoint(new Vector3(side * 1.6f, side > 0 ? 0.006f : 0f, z)),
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

        StuntGardenTrack Hill(float length, float rise)
        {
            Vector3 p0 = position, f = heading;
            Sweep(length, t => (p0 + f * (length * t) + Vector3.up * (rise * Smooth(t)), Vector3.up), true);
            return this;
        }

        StuntGardenTrack Turn(float degrees, float radius, float bank = 30f, float rise = 0f)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (radius * side);
            float length = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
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
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + inward * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        StuntGardenTrack WallRide(float length, float roll, float side)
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
                return Vector3.up * (HalfWidth * Mathf.Sin(angle)) + right * (side * HalfWidth * (1f - Mathf.Cos(angle)));
            });
            return this;
        }

        StuntGardenTrack Loop(float radius, float sideways)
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

        /// <summary>
        /// A kicker, a gap, a landing. Unlike StuntTrack's the landing makes no checkpoint: a car flying fast passes high
        /// over its end. The straight after it makes it, long enough that everything comes down before.
        /// </summary>
        StuntGardenTrack Jump(float rampLength, float angle, float gap, float drop, float landingLength)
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
                ArenaKit.Box(root, "TakeoffBeacon", lip + right * (side * (HalfWidth + 1.05f)) + Vector3.up * 2.2f,
                    new Vector3(0.55f, 4.4f, 0.55f), launchColor, rot, collider: false, art: "StuntTakeoffBeacon");

            Vector3 l0 = position + f * gap - Vector3.up * drop;
            var landColor = new Color(0.2f, 0.95f, 0.55f);
            for (int side = -1; side <= 1; side += 2)
                ArenaKit.Box(root, "LandingBeacon", l0 + right * (side * (HalfWidth + 1.05f)) + Vector3.up * 2.6f,
                    new Vector3(0.55f, 5.2f, 0.55f), landColor, rot, collider: false, art: "StuntLandingBeacon");

            float landingSlope = Mathf.Tan(angle * 0.6f * Mathf.Deg2Rad);
            Sweep(landingLength, t =>
            {
                float x = landingLength * t;
                return (l0 + f * x - Vector3.up * (landingSlope * (x - x * x / (2f * landingLength))), Vector3.up);
            }, false, joinNext: true);
            return this;
        }

        // ================= New pieces =================

        /// <summary>A rolling road, <paramref name="count"/> bumps <paramref name="height"/> tall (a car lifts a little off each at speed).</summary>
        StuntGardenTrack Bumps(float length, float height, int count)
        {
            Vector3 p0 = position, f = heading;
            pieceSpeed = 30f;
            Sweep(length, t =>
            {
                float s = Mathf.Sin(Mathf.PI * count * t);
                return (p0 + f * (length * t) + Vector3.up * (height * s * s), Vector3.up);
            }, true);
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>
        /// Swinging left and right of a straight line, <paramref name="waves"/> times, out to <paramref name="swing"/>
        /// metres, banked into each bend: leaves on the line it came in on, on the same heading.
        /// </summary>
        StuntGardenTrack Slalom(float length, float swing, int waves, float bank)
        {
            Vector3 p0 = position, f = heading, right = Right;
            float Off(float t) => swing * Mathf.Sin(2f * Mathf.PI * waves * t) * Smooth(Mathf.Min(t, 1f - t) * 5f);
            float step = 1f / length;
            // Its tightest bend comes out about this (see the plan's numbers): the lean is full there.
            const float TightestRadius = 25f;
            float Curve(float t) => (Off(t + step) - 2f * Off(t) + Off(t - step)) * TightestRadius;
            (float lean, float sign) Lean(float t)
            {
                float c = Curve(t);
                return (bank * Mathf.Clamp01(Mathf.Abs(c)) * Mathf.Deg2Rad, Mathf.Sign(c));
            }
            pieceSpeed = Mathf.Sqrt(TightestRadius * 9.81f * (1.5f + Mathf.Tan(bank * Mathf.Deg2Rad)));
            Sweep(length, t =>
            {
                var (lean, sign) = Lean(t);
                return (p0 + f * (length * t) + right * Off(t), Vector3.up * Mathf.Cos(lean) + right * (sign * Mathf.Sin(lean)));
            }, true, t =>
            {
                var (lean, sign) = Lean(t);
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + right * (sign * HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>
        /// One roll all the way round the inside of a tube of <paramref name="radius"/> over <paramref name="length"/>
        /// metres (first toward <paramref name="side"/>: +1 right): up the wall, across the ceiling, down the other wall.
        /// </summary>
        StuntGardenTrack Corkscrew(float length, float radius, float side)
        {
            Vector3 p0 = position, f = heading, right = Right;
            pieceSpeed = 28f;
            Sweep(length * 1.12f, t =>
            {
                float a = 2f * Mathf.PI * Smooth(t);
                Vector3 axis = p0 + f * (length * t) + Vector3.up * radius;
                Vector3 p = p0 + f * (length * t) + right * (side * radius * Mathf.Sin(a)) + Vector3.up * (radius * (1f - Mathf.Cos(a)));
                return (p, axis - p);
            }, true);
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>
        /// The road narrows from its full half width to <paramref name="narrowest"/> and back. Makes no checkpoint and runs
        /// straight into the next piece: put a straight of 30 m or more after it, whose end is the checkpoint.
        /// </summary>
        StuntGardenTrack LeafBridge(float length, float narrowest)
        {
            Vector3 p0 = position, f = heading;
            pieceSpeed = 26f;
            pieceWidth = t => Mathf.Lerp(HalfWidth, narrowest, SmoothArch(t));
            Sweep(length, t => (p0 + f * (length * t), Vector3.up), false, joinNext: true);
            pieceWidth = null;
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A straight with a garden sprinkler's arm sweeping round at its middle (StuntTrack's sweeper, dressed).</summary>
        StuntGardenTrack Sprinkler(float length)
        {
            Vector3 at = position + heading * (length * 0.5f);
            Straight(length);
            var bar = ArenaKit.Box(root, "Sprinkler", at + Vector3.up * 0.9f, new Vector3(HalfWidth * 1.7f, 1.2f, 0.9f), Hex(0x2A5FA8), art: "StuntGardenSprinkler");
            var body = bar.AddComponent<Rigidbody>();
            body.isKinematic = true;
            const float Speed = 70f;
            bar.AddComponent<Rotator>().DegreesPerSecond = Speed;
            ArenaKit.Cylinder(root, "SprinklerHub", at + Vector3.up * 1f, 1.2f, 2f, Hex(0xFAD940), art: "StuntGardenSprinklerHub");

            // Two jets of water off the arm's ends, turning with it (nothing to hit).
            var jets = new GameObject("Jets").transform;
            jets.SetParent(root, false);
            jets.position = at + Vector3.up * 1.5f;
            var water = ArenaKit.Fade(new Color(0.65f, 0.88f, 1f, 0.55f));
            cleanup.Add(water);
            for (int side = -1; side <= 1; side += 2)
            {
                var rotation = Quaternion.Euler(0f, 0f, side * -66f); // the top leaning outward
                var jet = ArenaKit.Box(jets, "Jet", jets.position + new Vector3(side * 6.2f, 2.8f, 0f), new Vector3(0.28f, 6.6f, 0.28f), Color.white, rotation, collider: false);
                var renderer = jet.GetComponent<Renderer>();
                renderer.sharedMaterial = water;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            jets.gameObject.AddComponent<StuntGardenSway>().Spin(Speed);
            return this;
        }

        /// <summary>A straight with two snails crawling from rail to rail across it, each on its own silver trail.</summary>
        StuntGardenTrack SnailStraight(float length)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Straight(length);
            var slime = ArenaKit.Fade(new Color(0.92f, 0.96f, 1f, 0.4f));
            cleanup.Add(slime);
            for (int k = 1; k <= 2; k++)
            {
                // Not within a car put back at the checkpoint's runway (the last 26 m).
                Vector3 at = p0 + f * (length * (k == 1 ? 0.3f : 0.6f));
                var trail = ArenaKit.Box(root, "SnailTrail", at + Vector3.up * (0.03f + k * 0.004f), new Vector3(HalfWidth * 2f - 0.8f, 0.02f, 1.6f), Color.white,
                    Quaternion.LookRotation(f), collider: false);
                var renderer = trail.GetComponent<Renderer>();
                renderer.sharedMaterial = slime;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SnailOn(at - right * 3.4f, at + right * 3.4f, 0.8f, 1f, k == 1 ? 0f : 0.5f, true);
            }
            return this;
        }

        // ================= Building =================

        void Sweep(float length, Func<float, (Vector3 point, Vector3 up)> path, bool checkpoint, Func<float, Vector3> lift = null, bool joinNext = false)
        {
            int segments = Mathf.Max(2, Mathf.CeilToInt(length / StuntTrack.SampleStep));
            var frames = new Frame[segments + 1];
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
                frames[i] = new Frame { p = p, f = f, u = u, w = pieceWidth?.Invoke(t) ?? HalfWidth };
                line.Add(p);
                lineUp.Add(u);
                lineSpeed.Add(pieceSpeed);
                track.LowestY = Mathf.Min(track.LowestY, p.y);
                segmentMinY = Mathf.Min(segmentMinY, p.y);
            }

            if (hasLastFrame) frames[0] = lastEndFrame;

            var end = frames[segments];
            position = end.p;
            heading = Flat(end.f);
            bool joins = checkpoint || joinNext;
            if (joins)
            {
                end.f = heading;
                end.u = Vector3.up;
                frames[segments] = end;
            }

            var go = new GameObject($"Piece_{pieceCount}");
            go.transform.SetParent(root, false);
            var mesh = BuildMesh(frames, capStart: !hasLastFrame, capEnd: !joins);
            cleanup.Add(mesh);
            if (!hasLastFrame || runs.Count == 0) runs.Add(new List<Mesh>());
            runs[^1].Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                ArenaKit.Lit(look.road),
                ArenaKit.Lit(look.rail),
                ArenaKit.Lit(look.stripe),
                ArenaKit.Lit(look.band),
            };
            go.AddComponent<StuntSurface>();
            pieceCount++;

            lastEndFrame = end;
            hasLastFrame = joins;
            lastFrames = frames;
            if (checkpoint)
            {
                track.Checkpoints.Add(new StuntTrack.Checkpoint
                {
                    position = end.p + Vector3.up * 0.6f,
                    rotation = Quaternion.LookRotation(heading),
                    lineIndex = line.Count - 1,
                    minY = segmentMinY,
                });
                segmentMinY = end.p.y;
            }
        }

        /// <summary>The road's colliders, as StuntTrack's: one welded mesh for each unbroken run of pieces.</summary>
        void BuildColliders()
        {
            for (int r = 0; r < runs.Count; r++)
            {
                var parts = new List<CombineInstance>();
                foreach (var mesh in runs[r])
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = Matrix4x4.identity });
                var joined = new Mesh { name = $"StuntRoad_{r}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                joined.CombineMeshes(parts.ToArray(), true, false);
                cleanup.Add(joined);
                var go = new GameObject($"RoadCollider_{r}");
                go.transform.SetParent(root, false);
                var collider = go.AddComponent<MeshCollider>();
                collider.cookingOptions = MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.EnableMeshCleaning
                                          | MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.UseFastMidphase;
                collider.sharedMesh = joined;
                go.AddComponent<StuntSurface>();
            }
        }

        // The cross-section at half width w, closed, in (right, up): the road's edges first, then the rails, the slab under.
        static Vector2 ProfilePoint(int index, float w) => index switch
        {
            0 => new Vector2(-w, 0f),
            1 => new Vector2(w, 0f),
            2 => new Vector2(w, RailHeight),
            3 => new Vector2(w + RailWidth, RailHeight),
            4 => new Vector2(w + RailWidth, -Thickness),
            5 => new Vector2(-w - RailWidth, -Thickness),
            6 => new Vector2(-w - RailWidth, RailHeight),
            _ => new Vector2(-w, RailHeight),
        };

        const int ProfileCount = 8;

        static readonly int[] CapTriangles =
        {
            7, 0, 5, 7, 5, 6,
            0, 1, 4, 0, 4, 5,
            1, 2, 3, 1, 3, 4,
        };

        static Mesh BuildMesh(Frame[] frames, bool capStart, bool capEnd)
        {
            var vertices = new List<Vector3>();
            var roadTriangles = new List<int>();
            var railTriangles = new List<int>();
            var stripeTriangles = new List<int>();
            var bandTriangles = new List<int>();
            int count = frames.Length;

            // The road top in seven narrow strips, as StuntTrack's: all but flat on a twist; scaled with the width.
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
                    var fr = frames[i];
                    Vector3 r = Vector3.Cross(fr.u, fr.f);
                    float scale = fr.w / HalfWidth;
                    vertices.Add(fr.p + r * (x0 * scale));
                    vertices.Add(fr.p + r * (x1 * scale));
                }
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    var target = center && (i / 3) % 2 == 0 ? stripeTriangles : roadTriangles;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            // The rest of the section: the rails striped like a hose, the sides and bottom in the road's colour.
            for (int edge = 1; edge < ProfileCount; edge++)
            {
                int baseIndex = vertices.Count;
                for (int i = 0; i < count; i++)
                {
                    var fr = frames[i];
                    Vector3 r = Vector3.Cross(fr.u, fr.f);
                    Vector2 a = ProfilePoint(edge, fr.w), b = ProfilePoint((edge + 1) % ProfileCount, fr.w);
                    vertices.Add(fr.p + r * a.x + fr.u * a.y);
                    vertices.Add(fr.p + r * b.x + fr.u * b.y);
                }
                bool isRail = edge is 1 or 2 or 6 or 7;
                for (int i = 0; i < count - 1; i++)
                {
                    int v = baseIndex + i * 2;
                    var target = !isRail ? roadTriangles : (i / 4) % 2 == 0 ? railTriangles : bandTriangles;
                    target.Add(v); target.Add(v + 2); target.Add(v + 1);
                    target.Add(v + 1); target.Add(v + 2); target.Add(v + 3);
                }
            }

            for (int endIndex = 0; endIndex < 2; endIndex++)
            {
                if (endIndex == 0 ? !capStart : !capEnd) continue;
                int end = endIndex == 0 ? 0 : count - 1;
                var fr = frames[end];
                Vector3 r = Vector3.Cross(fr.u, fr.f);
                int baseIndex = vertices.Count;
                for (int k = 0; k < ProfileCount; k++)
                {
                    Vector2 point = ProfilePoint(k, fr.w);
                    vertices.Add(fr.p + r * point.x + fr.u * point.y);
                }
                for (int i = 0; i < CapTriangles.Length; i += 3)
                {
                    int a = baseIndex + CapTriangles[i];
                    int b = baseIndex + CapTriangles[i + 1];
                    int c = baseIndex + CapTriangles[i + 2];
                    if (end == 0) { roadTriangles.Add(a); roadTriangles.Add(b); roadTriangles.Add(c); }
                    else { roadTriangles.Add(a); roadTriangles.Add(c); roadTriangles.Add(b); }
                }
            }

            var mesh = new Mesh { name = "StuntGardenPiece", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 4 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(roadTriangles, 0);
            mesh.SetTriangles(railTriangles, 1);
            mesh.SetTriangles(stripeTriangles, 2);
            mesh.SetTriangles(bandTriangles, 3);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
