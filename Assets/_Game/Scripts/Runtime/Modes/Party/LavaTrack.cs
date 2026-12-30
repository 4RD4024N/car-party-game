using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Makes an endless road out of a <see cref="LavaRecipe"/> and the round's seed: straights and corners to both sides, what is on the straights,
    /// and whether rock or a drop is beside it. Plain maths, the same on every machine; the meshes are <see cref="LavaTrackShape"/>'s.</summary>
    public sealed class LavaTrack : LavaRoute
    {
        /// <summary>One piece of road as it is put up and taken down.</summary>
        public const float LegLong = 120f;
        /// <summary>Road below the start, and in all (nobody outruns the lava this far).</summary>
        public const float Below = 240f, Far = 12000f;
        public const float SlimHalf = 1.9f, ForkHalf = 10.5f, BridgeHalf = 2.6f;
        /// <summary>The way left beside a gap.</summary>
        public const float Beside = 4.6f;
        public const float GapLong = 6f, KickLong = 9f, KickHigh = 0.8f;
        /// <summary>From the edge of the road to where the rock or the drop starts.</summary>
        public const float Ditch = 0.6f;
        const float Step = 2f, Ease = 18f, SlimsIn = 16f, ForksIn = 24f, MostReach = 120f;

        public readonly struct Stretch
        {
            public readonly LavaEvent kind;
            public readonly float from, to;
            /// <summary>+1 the outward side, -1 the other: the way with the gap.</summary>
            public readonly int side;

            public Stretch(LavaEvent kind, float from, float to, int side)
            {
                this.kind = kind;
                this.from = from;
                this.to = to;
                this.side = side;
            }
        }

        /// <summary>Road that isn't there, between two places along it and two across. A planked one has planks for the lava to take.</summary>
        public readonly struct Hole
        {
            public readonly float from, to, a, b;
            public readonly bool planks;

            public Hole(float from, float to, float a, float b, bool planks)
            {
                this.from = from;
                this.to = to;
                this.a = a;
                this.b = b;
                this.planks = planks;
            }
        }

        public readonly LavaRecipe recipe;
        public readonly int seed;
        public readonly List<Stretch> stretches = new();
        public readonly List<Hole> holes = new();

        readonly float[] x, z, heading, curve, half, slim;
        // by side (0 the outward one): how far the ground may reach before it is nearer another piece of the road, and how much of it is a drop
        readonly float[][] reach, open;

        static LavaTrack last;

        public static LavaTrack For(LavaRecipe recipe, int seed) => last != null && last.seed == seed && last.recipe == recipe ? last : last = new LavaTrack(recipe, seed);

        struct Dice
        {
            uint state;

            public Dice(int seed) => state = (uint)seed * 2654435761u ^ 0x9e3779b9u | 1u;

            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state >> 8) / (float)(1 << 24);
            }

            public float Between(float a, float b) => Mathf.Lerp(a, b, Next());
        }

        public LavaTrack(LavaRecipe recipe, int seed)
        {
            this.recipe = recipe;
            this.seed = seed;
            int count = (int)((Below + Far) / Step) + 1;
            x = new float[count];
            z = new float[count];
            heading = new float[count];
            curve = new float[count];
            half = new float[count];
            slim = new float[count];
            reach = new[] { new float[count], new float[count] };
            open = new[] { new float[count], new float[count] };
            var dice = new Dice(seed);
            var straights = Run(ref dice);
            Reaches();
            Put(straights, ref dice);
            Sides(ref dice);
        }

        static float Of(int i) => i * Step - Below;

        static int Near(float s) => Mathf.RoundToInt((s + Below) / Step);

        float Hard(float s) => Mathf.Clamp01(s / recipe.hardAt);

        // ---- the line: a straight, a corner, a straight; a corner that would turn too far off the map's way turns back instead
        List<(float from, float to)> Run(ref Dice dice)
        {
            var straights = new List<(float, float)>();
            float at = -Below, way = 0f, to = 95f;
            int side = dice.Next() < 0.5f ? -1 : 1;
            while (at < Far)
            {
                straights.Add((at, to));
                float hard = Hard(to), turn = dice.Between(recipe.turn.x, Mathf.Lerp(Mathf.Lerp(recipe.turn.x, recipe.turn.y, 0.6f), recipe.turn.y, hard));
                // mostly the other way than the last one
                if (dice.Next() < 0.8f) side = -side;
                if (Mathf.Abs(way + side * turn) > recipe.swing) side = -side;
                turn = Mathf.Min(turn, recipe.swing - side * way);
                // the sharper it turns, the tighter
                float radius = Mathf.Lerp(recipe.radius.y, recipe.radius.x, Mathf.InverseLerp(recipe.turn.x, recipe.turn.y, turn) * Mathf.Lerp(0.6f, 1f, hard)) * dice.Between(0.9f, 1.15f);
                float angle = turn * Mathf.Deg2Rad, ease = Ease, k = 1f / radius, length = angle / k + ease;
                if (length < ease * 2f)
                {
                    length = ease * 2f;
                    k = angle / ease;
                }
                for (int i = Mathf.Max(0, Near(to)); i < curve.Length && Of(i) < to + length; i++)
                    curve[i] = side * k * Mathf.Clamp01(Mathf.Min(Of(i) - to, to + length - Of(i)) / ease);
                way += side * turn;
                at = to + length;
                to = at + Mathf.Lerp(dice.Between(recipe.straight.x, recipe.straight.y), dice.Between(recipe.straightHard.x, recipe.straightHard.y), hard);
            }
            // the map runs back over the middle of the world, not off to where numbers get coarse
            float h = 270f * Mathf.Deg2Rad;
            int start = Near(0f);
            heading[0] = h;
            for (int i = 1; i < x.Length; i++)
            {
                heading[i] = heading[i - 1] + (curve[i - 1] + curve[i]) * 0.5f * Step;
                float middle = (heading[i - 1] + heading[i]) * 0.5f, flat = Step / Mathf.Sqrt(1f + Grade * Grade);
                x[i] = x[i - 1] + Mathf.Sin(middle) * flat;
                z[i] = z[i - 1] + Mathf.Cos(middle) * flat;
            }
            float x0 = x[start], z0 = z[start];
            for (int i = 0; i < x.Length; i++)
            {
                x[i] -= x0;
                z[i] -= z0;
            }
            return straights;
        }

        // each side's ground ends where another piece of the road is as near: half way, whichever way the road bends
        void Reaches()
        {
            const int each = 4, window = 160;
            for (int side = 0; side < 2; side++)
            {
                var into = reach[side];
                float sign = side == 0 ? 1f : -1f;
                for (int i = 0; i < x.Length; i += each)
                {
                    float nx = -Mathf.Cos(heading[i]) * sign, nz = Mathf.Sin(heading[i]) * sign, most = MostReach;
                    for (int j = Mathf.Max(0, i - window); j < Mathf.Min(x.Length, i + window); j += each)
                    {
                        float vx = x[j] - x[i], vz = z[j] - z[i], over = vx * nx + vz * nz;
                        if (over > 0.05f) most = Mathf.Min(most, (vx * vx + vz * vz) / (2f * over));
                    }
                    into[i] = most;
                }
                // the least of a place and its neighbours, straight lines between
                var least = new float[x.Length / each + 1];
                for (int n = 0; n < least.Length; n++)
                {
                    least[n] = MostReach;
                    for (int m = Mathf.Max(0, n - 1); m <= Mathf.Min(least.Length - 1, n + 1); m++)
                        if (m * each < into.Length) least[n] = Mathf.Min(least[n], into[m * each]);
                }
                for (int i = 0; i < into.Length; i++) into[i] = Mathf.Lerp(least[i / each], least[Mathf.Min(least.Length - 1, i / each + 1)], i % each / (float)each);
            }
        }

        // ---- what is on the straights
        void Put(List<(float from, float to)> straights, ref Dice dice)
        {
            LavaEvent? before = null;
            foreach (var (from, to) in straights)
            {
                float long_ = to - from, middle = (from + to) * 0.5f, roll = dice.Next(), draw = dice.Next(), size = dice.Next();
                int side = dice.Next() < 0.5f ? -1 : 1;
                if (from < recipe.firstEvent || to > Far - 300f || roll > Mathf.Lerp(recipe.busy.x, recipe.busy.y, Hard(from)))
                {
                    before = null;
                    continue;
                }
                float all = 0f;
                for (int k = 0; k < recipe.events.Length; k++)
                    if (Fits((LavaEvent)k, long_, before)) all += recipe.events[k];
                draw *= all;
                LavaEvent? found = null;
                for (int k = 0; k < recipe.events.Length && found == null; k++)
                {
                    if (!Fits((LavaEvent)k, long_, before)) continue;
                    draw -= recipe.events[k];
                    if (draw <= 0f) found = (LavaEvent)k;
                }
                before = found;
                if (found is not { } kind) continue;
                float share = kind switch
                {
                    LavaEvent.Slim => long_ + 10f, LavaEvent.Fork => Mathf.Min(long_ + 16f, 130f), LavaEvent.Bridge => Mathf.Min(long_ - 14f, Mathf.Lerp(34f, 52f, size)),
                    LavaEvent.Tunnel => Mathf.Min(long_, Mathf.Lerp(50f, 80f, size)), _ => GapLong,
                };
                // a gap comes late on its straight: there is speed to jump with
                if (kind == LavaEvent.Fissure) middle = Mathf.Lerp(from, to, 0.62f);
                var it = new Stretch(kind, middle - share * 0.5f, middle + share * 0.5f, side);
                stretches.Add(it);
                if (kind == LavaEvent.Bridge)
                {
                    holes.Add(new Hole(it.from, it.to, BridgeHalf, 20f, true));
                    holes.Add(new Hole(it.from, it.to, -20f, -BridgeHalf, true));
                }
            }
            for (int i = 0; i < half.Length; i++) half[i] = Mathf.Lerp(recipe.half.x, recipe.half.y, Hard(Of(i)));
            foreach (var it in stretches)
                for (int i = Mathf.Max(0, Near(it.from)); i <= Mathf.Min(half.Length - 1, Near(it.to)); i++)
                {
                    float inside = Mathf.Min(Of(i) - it.from, it.to - Of(i));
                    if (it.kind == LavaEvent.Slim)
                    {
                        slim[i] = Mathf.SmoothStep(0f, 1f, inside / SlimsIn);
                        half[i] = Mathf.Lerp(half[i], SlimHalf, slim[i]);
                    }
                    if (it.kind == LavaEvent.Fork) half[i] = Mathf.Lerp(half[i], ForkHalf, Mathf.SmoothStep(0f, 1f, inside / ForksIn));
                }
            foreach (var it in stretches)
            {
                float middle = (it.from + it.to) * 0.5f, w = HalfWidth(middle);
                if (it.kind == LavaEvent.Fissure)
                    holes.Add(it.side > 0 ? new Hole(it.from, it.to, Beside - w, 20f, false) : new Hole(it.from, it.to, -20f, w - Beside, false));
                // one of the two ways, once the cars are used to it
                if (it.kind == LavaEvent.Fork && it.from > 700f && it.to - it.from > 84f)
                {
                    float in_ = Island(middle) - 0.4f;
                    holes.Add(new Hole(middle - GapLong * 0.5f, middle + GapLong * 0.5f, it.side > 0 ? in_ : -20f, it.side > 0 ? 20f : -in_, false));
                }
            }
        }

        static bool Fits(LavaEvent kind, float straight, LavaEvent? before) => kind != before && straight > kind switch
        {
            LavaEvent.Fork => 76f, LavaEvent.Fissure => 58f, LavaEvent.Bridge => 56f, LavaEvent.Tunnel => 54f, _ => 54f,
        };

        // ---- rock or a drop beside it
        void Sides(ref Dice dice)
        {
            for (int side = 0; side < 2; side++)
            {
                var into = open[side];
                float until = 60f, is_ = 0f;
                // the start: a wall on one side, the river on the other
                if (side == 1) is_ = 1f;
                for (int i = 0; i < into.Length; i++)
                {
                    if (Of(i) > until)
                    {
                        is_ = dice.Next() < recipe.open ? 1f : 0f;
                        until = Of(i) + dice.Between(80f, 220f);
                    }
                    into[i] = is_;
                }
                foreach (var it in stretches)
                {
                    if (it.kind != LavaEvent.Bridge && it.kind != LavaEvent.Tunnel) continue;
                    for (int i = Mathf.Max(0, Near(it.from - 26f)); i <= Mathf.Min(into.Length - 1, Near(it.to + 26f)); i++) into[i] = it.kind == LavaEvent.Bridge ? 1f : 0f;
                }
                // no room for a river: rock
                for (int i = 0; i < into.Length; i++)
                    if (reach[side][i] < half[i] + 22f && !OnBridge(Of(i), 10f)) into[i] = 0f;
                for (int pass = 0; pass < 2; pass++) Smooth(into, 5);
            }
        }

        bool OnBridge(float s, float round)
        {
            foreach (var it in stretches)
                if (it.kind == LavaEvent.Bridge && s > it.from - round && s < it.to + round) return true;
            return false;
        }

        static void Smooth(float[] of, int by)
        {
            var was = (float[])of.Clone();
            var sum = new float[was.Length + 1];
            for (int i = 0; i < was.Length; i++) sum[i + 1] = sum[i] + was[i];
            for (int i = 0; i < of.Length; i++)
            {
                int a = Mathf.Max(0, i - by), b = Mathf.Min(was.Length, i + by + 1);
                of[i] = Mathf.Clamp01((sum[b] - sum[a]) / (b - a));
            }
        }

        // ---- read

        float Read(float[] of, float s)
        {
            float at = Mathf.Clamp((s + Below) / Step, 0f, of.Length - 1.001f);
            int i = (int)at;
            return Mathf.Lerp(of[i], of[i + 1], at - i);
        }

        public override LavaClimbPath.Spot At(float s)
        {
            float h = Read(heading, s), lean = Lean(s) * Mathf.Deg2Rad;
            // past either end it carries on straight
            float off = s < -Below ? s + Below : s > Far ? s - Far : 0f;
            var flat = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h));
            var outward = new Vector3(-flat.z, 0f, flat.x);
            var middle = new Vector3(Read(x, s), s * Grade, Read(z, s)) + flat * off;
            var forward = (flat + Vector3.up * Grade).normalized;
            var level = Vector3.Cross(outward, forward).normalized;
            return new LavaClimbPath.Spot(middle, forward, level * Mathf.Cos(lean) - outward * Mathf.Sin(lean), outward * Mathf.Cos(lean) + level * Mathf.Sin(lean));
        }

        float Lean(float s) => recipe.lean * Mathf.Clamp(Read(curve, s) * 42f, -1f, 1f);

        /// <summary>1 over its radius, more than nothing where it turns away from the outward side.</summary>
        public float Curve(float s) => Read(curve, s);

        public override float HalfWidth(float s) => Read(half, s);

        public override float Slim(float s) => Read(slim, s);

        /// <summary>How much of a drop is on this side (+1 the outward one): 0 rock, 1 the river.</summary>
        public float Open(float s, int side) => Read(open[side > 0 ? 0 : 1], s);

        public float Reach(float s, int side) => Read(reach[side > 0 ? 0 : 1], s);

        /// <summary>Half the width of the ridge that parts the road here; 0: none.</summary>
        public float Island(float s)
        {
            foreach (var it in stretches)
            {
                if (it.kind != LavaEvent.Fork || s <= it.from || s >= it.to) continue;
                float inside = Mathf.Min(s - it.from, it.to - s) - ForksIn;
                return inside <= 0f ? 0f : 2.7f * Mathf.Sqrt(Mathf.Clamp01(inside / 12f));
            }
            return 0f;
        }

        /// <summary>The way across this side's stretches of drop is bare: no railing, an orange line.</summary>
        public bool Bare(float s, int side)
        {
            uint h = (uint)seed * 3266489917u ^ (uint)(Mathf.FloorToInt(s / 88f) * 2 + (side > 0 ? 1 : 0)) * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return s > 300f && h % 1000u < recipe.bare * 1000f;
        }

        public override float ToCorner(float s, out float radius)
        {
            radius = 1000f;
            float to = -1f;
            for (float at = s; at < s + 140f; at += 4f)
            {
                float k = Mathf.Abs(Read(curve, at));
                if (k < 0.008f)
                {
                    if (to >= 0f) break;
                    continue;
                }
                if (to < 0f) to = at - s;
                radius = Mathf.Min(radius, 1f / k);
            }
            return to < 0f ? 140f : to;
        }

        public override float Along(Vector3 place, out float outBy)
        {
            // a car is on the road or under it: look from a little lower down to well above its height
            float about = place.y / Grade, best = float.MaxValue, found = 0f;
            for (float s = Mathf.Max(-Below, about - 80f); s <= Mathf.Min(Far, about + 260f); s += 4f)
            {
                float dx = place.x - Read(x, s), dz = place.z - Read(z, s), dy = (place.y - s * Grade) * 1.5f, d = dx * dx + dz * dz + dy * dy;
                if (d >= best) continue;
                best = d;
                found = s;
            }
            outBy = 0f;
            for (int pass = 0; pass < 3; pass++)
            {
                float h = Read(heading, found), fx = Mathf.Sin(h), fz = Mathf.Cos(h), dx = place.x - Read(x, found), dz = place.z - Read(z, found);
                outBy = -dx * fz + dz * fx;
                // a step along the middle is a longer or shorter one out here
                found += (dx * fx + dz * fz) / Mathf.Max(0.3f, 1f + outBy * Read(curve, found));
            }
            return found;
        }

        public override bool MayLand(float s)
        {
            foreach (var it in stretches)
                if (it.kind != LavaEvent.Slim && s > it.from - (it.kind == LavaEvent.Fissure ? KickLong + 14f : 8f) && s < it.to + 10f) return false;
            return true;
        }

        public Stretch? On(float s, LavaEvent kind)
        {
            foreach (var it in stretches)
                if (it.kind == kind && s >= it.from && s <= it.to) return it;
            return null;
        }

        public override float Lane(float s, float outBy)
        {
            foreach (var it in stretches)
            {
                if (s < it.from - 24f || s > it.to) continue;
                if (it.kind == LavaEvent.Bridge) return Mathf.Clamp(outBy, -0.8f, 0.8f);
                // the way without a gap
                if (it.kind == LavaEvent.Fork) return -it.side * Mathf.Min(Mathf.Lerp(2f, 6.4f, Mathf.InverseLerp(it.from, it.from + ForksIn, s)), HalfWidth(s) - 1.2f);
                if (it.kind == LavaEvent.Fissure) return -it.side * (HalfWidth(s) - Beside * 0.5f);
            }
            return outBy;
        }

        public override bool Lost(float s, float outBy, float over)
        {
            if (over < -9f) return true;
            if (over > -1.6f) return false;
            foreach (var hole in holes)
                if (!hole.planks && s > hole.from - 1f && s < hole.to + 1f && outBy > hole.a - 1f && outBy < hole.b + 1f) return true;
            return false;
        }

        // ---- legs

        public static float LegStart(int leg) => leg * LegLong;

        public static int LegAt(float s) => Mathf.FloorToInt(s / LegLong);
    }
}
