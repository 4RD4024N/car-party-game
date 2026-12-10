using UnityEngine;

namespace CarParty.Modes
{
    // more pieces: a climbing spiral, a lane change, a rolling bend, and straights with something in the way or over them
    public partial class StuntTrack
    {
        /// <summary>A spiral of degrees (positive right, past 360 it passes over itself) on radius, climbing rise at an even rate
        /// once under way, leaning in up to bank. Give it at least 13 m of rise a turn so the road clears the turn below.</summary>
        public StuntTrack Helix(float degrees, float radius, float rise, float bank = 35f)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (radius * side);
            float around = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
            float length = Mathf.Sqrt(around * around + rise * rise);
            // eases into and out of the climb over this share at each end (about 70 degrees), even in between
            float ease = Mathf.Clamp(70f / Mathf.Abs(degrees), 0.05f, 0.5f);
            float a = 1f / (1f - ease);
            float Climb(float t) =>
                t < ease ? a * t * t / (2f * ease)
                : t <= 1f - ease ? a * (t - ease * 0.5f)
                : 1f - a * (1f - t) * (1f - t) / (2f * ease);
            float Lean(float t) => bank * Smooth(Mathf.Min(t, 1f - t) / ease) * Mathf.Deg2Rad;
            Vector3 Flat(float t) => centre + Quaternion.AngleAxis(degrees * t, Vector3.up) * (p0 - centre);
            pieceSpeed = Mathf.Sqrt(radius * 9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)));
            Sweep(length, t =>
            {
                Vector3 p = Flat(t) + Vector3.up * (rise * Climb(t));
                Vector3 inward = StuntTrack.Flat(centre - p);
                float lean = Lean(t);
                return (p, Vector3.up * Mathf.Cos(lean) + inward * Mathf.Sin(lean));
            }, true, t =>
            {
                Vector3 inward = StuntTrack.Flat(centre - Flat(t));
                float lean = Lean(t);
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + inward * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A lane change: over length the road moves offset metres to the right (negative: left) and carries on parallel.</summary>
        public StuntTrack Chicane(float length, float offset)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Sweep(length, t => (p0 + f * (length * t) + right * (offset * Smooth(t)), Vector3.up), true);
            return this;
        }

        /// <summary>A bend of degrees on radius that rolls over humps humps height metres tall on the way round, leaning in up to bank.</summary>
        public StuntTrack WaveTurn(float degrees, float radius, int humps, float height, float bank = 22f)
        {
            float side = Mathf.Sign(degrees);
            Vector3 p0 = position;
            Vector3 centre = p0 + Right * (radius * side);
            float length = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius;
            pieceSpeed = Mathf.Sqrt(radius * 9.81f * (1.5f + Mathf.Tan(Mathf.Clamp(bank, 0f, 70f) * Mathf.Deg2Rad)));
            Vector3 Flat(float t) => centre + Quaternion.AngleAxis(degrees * t, Vector3.up) * (p0 - centre);
            Sweep(length, t =>
            {
                Vector3 p = Flat(t) + Vector3.up * (height * 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * humps * t)));
                Vector3 inward = StuntTrack.Flat(centre - p);
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return (p, Vector3.up * Mathf.Cos(lean) + inward * Mathf.Sin(lean));
            }, true, t =>
            {
                Vector3 inward = StuntTrack.Flat(centre - Flat(t));
                float lean = bank * SmoothArch(t) * Mathf.Deg2Rad;
                return Vector3.up * (HalfWidth * Mathf.Sin(lean)) + inward * (HalfWidth * (1f - Mathf.Cos(lean)));
            });
            pieceSpeed = float.MaxValue;
            return this;
        }

        /// <summary>A straight with count blocks sliding from rail to rail across it, each out of step with the last (<see cref="StuntShuttle"/>).</summary>
        public StuntTrack Shuttles(float length, int count, float period = 3.2f)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Straight(length);
            if (plan) return this;
            var rotation = Quaternion.LookRotation(f);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = p0 + f * (length * (i + 1) / (count + 1)) + Vector3.up * 0.85f;
                var block = ArenaKit.Box(Root, "Shuttle", at, new Vector3(4.2f, 1.7f, 2.4f), i % 2 == 0 ? new Color(1f, 0.82f, 0.15f) : new Color(0.95f, 0.25f, 0.3f), rotation);
                var stripe = ArenaKit.Box(block.transform, "ShuttleBand", at + Vector3.up * 0.2f, new Vector3(4.25f, 0.35f, 2.45f), new Color(0.12f, 0.12f, 0.14f), rotation, collider: false);
                stripe.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                block.AddComponent<Rigidbody>().isKinematic = true;
                block.AddComponent<StuntShuttle>().Configure(right, HalfWidth - 2.4f, period, i * 0.41f);
            }
            return this;
        }

        /// <summary>A straight with count pendulum hammers swinging across it from gantries.</summary>
        public StuntTrack Hammers(float length, int count)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Straight(length);
            if (plan) return this;
            var rotation = Quaternion.LookRotation(f);
            var steel = new Color(0.22f, 0.24f, 0.28f);
            var head = new Color(0.95f, 0.3f, 0.2f);
            const float Pivot = 10.5f, Arm = 8f;
            for (int i = 0; i < count; i++)
            {
                Vector3 road = p0 + f * (length * (i + 1) / (count + 1));
                for (int side = -1; side <= 1; side += 2)
                    ArenaKit.Box(Root, "HammerPost", road + right * (side * (HalfWidth + 1.4f)) + Vector3.up * (Pivot * 0.5f + 0.4f),
                        new Vector3(0.7f, Pivot + 0.8f, 0.7f), steel, rotation, collider: false);
                ArenaKit.Box(Root, "HammerBeam", road + Vector3.up * (Pivot + 0.6f), new Vector3(HalfWidth * 2f + 3.5f, 0.7f, 0.9f), steel, rotation, collider: false);

                var pivot = new GameObject("HammerPivot");
                pivot.transform.SetParent(Root, false);
                pivot.transform.SetPositionAndRotation(road + Vector3.up * Pivot, rotation);
                ArenaKit.Box(pivot.transform, "HammerArm", pivot.transform.position + Vector3.up * (-Arm * 0.5f), new Vector3(0.35f, Arm, 0.35f), steel, rotation, collider: false);
                ArenaKit.Box(pivot.transform, "HammerHead", pivot.transform.position + Vector3.up * (-Arm - 0.4f), new Vector3(3.4f, 2.2f, 2.2f), head, rotation, collider: false);
                var hit = pivot.AddComponent<BoxCollider>();
                hit.center = new Vector3(0f, -Arm - 0.4f, 0f);
                hit.size = new Vector3(3.4f, 2.2f, 2.2f);
                pivot.AddComponent<Rigidbody>().isKinematic = true;
                // about the road's own line, so the head sweeps from rail to rail a car-height off the road at the bottom
                pivot.AddComponent<StuntClockSwing>().Configure(f, 50f, 3.4f, i * 137f);
            }
            return this;
        }

        /// <summary>A straight with rows of posts in staggered pairs, a gap through every row on alternating sides.</summary>
        public StuntTrack Bollards(float length, int rows)
        {
            Vector3 p0 = position, f = heading, right = Right;
            Straight(length);
            if (plan) return this;
            var orange = new Color(1f, 0.5f, 0.1f);
            for (int k = 0; k < rows; k++)
            {
                Vector3 row = p0 + f * (length * (k + 1) / (rows + 1));
                float[] lanes = k % 2 == 0 ? new[] { -HalfWidth + 1.6f, -1.2f, 1.6f } : new[] { -1.6f, 1.2f, HalfWidth - 1.6f };
                foreach (float x in lanes)
                {
                    ArenaKit.Cylinder(Root, "Bollard", row + right * x + Vector3.up * 0.7f, 0.8f, 1.4f, orange, collider: true);
                    var cap = ArenaKit.Cylinder(Root, "BollardCap", row + right * x + Vector3.up * 1.45f, 0.85f, 0.12f, Color.white);
                    cap.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            return this;
        }

        /// <summary>A fork: the road widens into two lanes side by side that meet again further on. This track's line (and the bots)
        /// take the safe lane, which bends out wide metres round rows of bollards; the other, toward side (+1 right), is a boost and
        /// a jump over a gap of gap metres: quicker, if it is made. No checkpoint in between, so either lane counts.</summary>
        public StuntTrack Split(float side, float gap, float wide)
        {
            const float Deck = 30f, Bend = 40f;
            const float HillLength = 36f, RunUp = 30f, Ramp = 16f, Angle = 20f, Drop = 4f, Landing = 32f, Tail = 16f;
            // half the distance between the two lanes' centres: their rails meet in the middle
            const float Lane = HalfWidth + RailWidth;
            Vector3 p0 = position, f = heading, right = Right;
            float length = HillLength + RunUp + Ramp + gap + Landing + Tail;
            // what the ramp gains and the drop and landing lose, made up by a rise before the run-up so the lane meets the other level
            float rise = Drop + Mathf.Tan(Angle * 0.6f * Mathf.Deg2Rad) * Landing * 0.5f - Mathf.Tan(Angle * Mathf.Deg2Rad) * Ramp * 0.5f;
            Vector2 Widen(float s) => side > 0f ? new Vector2(0f, 2f * Lane * s) : new Vector2(2f * Lane * s, 0f);

            quiet = true;
            Sweep(Deck, t => (p0 + f * (Deck * t) - right * (side * Lane * Smooth(t)), Vector3.up), true, widen: t => Widen(Smooth(t)));
            Vector3 fork = p0 + f * Deck;

            Chicane(Bend, -side * wide);
            Bollards(length - 2f * Bend, Mathf.Clamp(Mathf.FloorToInt((length - 2f * Bend) / 18f), 3, 5));
            Chicane(Bend, side * wide);
            Vector3 q0 = position, g = heading, across = Right, merge = q0 + across * (side * Lane);

            // the jump lane, its last stretch run onto where the safe lane really came out (rounding far from the origin moves it a little)
            var other = new StuntTrack(fork + right * (side * Lane), f, plan, Root) { quiet = true, pieceCount = pieceCount + 2 };
            other.Hill(HillLength, Mathf.Max(0f, rise)).BoostStraight(RunUp).Jump(Ramp, Angle, gap, Drop, Landing);
            Vector3 meet = q0 + across * (side * 2f * Lane);
            if (Vector3.Distance(other.End + other.Heading * Tail, meet) > 3f)
                Debug.LogWarning($"[CarParty] Stunt fork lanes miss by {Vector3.Distance(other.End + other.Heading * Tail, meet):F2} m");
            other.RunOnto(meet, g);
            branches.Add(other);
            SideLine.AddRange(other.Line);
            LowestY = Mathf.Min(LowestY, other.LowestY);
            segmentMinY = Mathf.Min(segmentMinY, other.LowestY);

            quiet = false;
            Sweep(Deck, t => (q0 + g * (Deck * t) + across * (side * Lane * Smooth(t)), Vector3.up), true, widen: t => Widen(1f - Smooth(t)));

            if (!plan)
            {
                // a nose where the lanes part and where they meet, over the rails' ends
                var orange = new Color(1f, 0.5f, 0.1f);
                foreach (var (at, along, name) in new[] { (fork, f, "SplitNose"), (merge, g, "MergeNose") })
                {
                    var rotation = Quaternion.LookRotation(along);
                    ArenaKit.Box(Root, name, at + Vector3.up * 0.7f, new Vector3(1.5f, 1.4f, 1.5f), orange, rotation * Quaternion.Euler(0f, 45f, 0f));
                    var sign = ArenaKit.Box(Root, name + "Sign", at + Vector3.up * 3.2f, new Vector3(0.5f, 3.6f, 0.5f), Color.white, rotation, collider: false);
                    var r = sign.GetComponent<Renderer>();
                    r.sharedMaterial = ArenaKit.Glow(orange, 2.5f);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            return this;
        }

        // a short run from here onto end, arriving level heading along (a smooth curve between the two headings)
        void RunOnto(Vector3 end, Vector3 along)
        {
            Vector3 p0 = position, t0 = heading;
            float length = Mathf.Max(2f, Vector3.Distance(p0, end));
            Sweep(length, t =>
            {
                float t2 = t * t, t3 = t2 * t;
                return (p0 * (2f * t3 - 3f * t2 + 1f) + t0 * (length * (t3 - 2f * t2 + t)) + end * (3f * t2 - 2f * t3) + along * (length * (t3 - t2)), Vector3.up);
            }, true);
        }

        /// <summary>A boost straight under count glowing arches, rail to rail.</summary>
        public StuntTrack Arches(float length, int count)
        {
            Vector3 p0 = position, f = heading, right = Right;
            BoostStraight(length);
            if (plan) return this;
            const int Bricks = 14;
            float radius = HalfWidth + 1.3f;
            for (int i = 0; i < count; i++)
            {
                Vector3 centre = p0 + f * (length * (i + 0.5f) / count);
                var glow = ArenaKit.Glow(Color.HSVToRGB((0.52f + i * 0.09f) % 1f, 0.75f, 1f), 2.4f);
                for (int b = 0; b < Bricks; b++)
                {
                    float angle = Mathf.PI * (b + 0.5f) / Bricks;
                    Vector3 along = right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
                    Vector3 tangent = Vector3.Cross(f, along);
                    var brick = ArenaKit.Box(Root, "Arch", centre + along * radius, new Vector3(0.6f, Mathf.PI * radius / Bricks + 0.05f, 0.6f),
                        Color.white, Quaternion.LookRotation(f, tangent), collider: false);
                    var r = brick.GetComponent<Renderer>();
                    r.sharedMaterial = glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            return this;
        }
    }
}
