using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The pieces a stunt course is put together from (docs/StuntCourse.md). Sizes go by what the cars do: 150-173 km/h flat out, more on boost.</summary>
    public static class StuntPieceKit
    {
        public const float Half = 6f;
        /// <summary>The fastest car a piece reckons with (m/s): flat out with boost.</summary>
        public const float FastCar = 55f;
        /// <summary>A put-back car off a jump's or loop's own pad has at least this at the lip (m/s).</summary>
        public const float SlowCar = 31f;
        /// <summary>A lip ends this much (in u) before the gap, so the two sides of it are two places.</summary>
        public const float LipEnd = 0.01f;
        const float JumpPad = 37f, LoopPad = 34f, PadLong = 14f;
        // a slow car comes down at least this far past where the road goes on (m), a fast one this far before its slope ends
        const float ClearBy = 7f, SpareSlope = 10f;

        public static StuntPiece Straight(float length, bool pad = false)
        {
            var curve = new StuntCurve(Vector3.zero, length, _ => 0f, _ => 0f);
            var piece = new StuntPiece
            {
                Name = pad ? "boost" : "straight", Kind = StuntPiece.Sort.Calm, Length = length, Step = 5f,
                At = u => curve.At(u, Half), Exit = new StuntJoint(curve.End, 0f),
            };
            if (pad) piece.Pads.Add(new StuntPiece.Pad(length * 0.5f, PadLong, 40f));
            return piece;
        }

        /// <summary>Up (negative: down) by about <paramref name="rise"/> metres, level at both ends.</summary>
        public static StuntPiece Hill(float length, float rise)
        {
            // a sine-squared climb: its mean is half its steepest
            float steepest = Mathf.Asin(Mathf.Clamp(2f * rise / length, -0.5f, 0.5f));
            var curve = new StuntCurve(Vector3.zero, length, _ => 0f, t => steepest * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2f));
            return new StuntPiece
            {
                Name = "hill", Kind = StuntPiece.Sort.Calm, Length = length, Step = 2f,
                At = u => curve.At(u, Half), Exit = new StuntJoint(curve.End, 0f),
            };
        }

        /// <summary>A bend of degrees (positive right), its curve coming on over <see cref="EaseLong"/> metres, leaning in up to bank.</summary>
        public static StuntPiece Bend(float degrees, float radius, float bank) => Winding("bend", StuntPiece.Sort.Calm, degrees, radius, bank, 0f);

        /// <summary>Once round and more over its own start, climbing (or dropping) rise metres: the flat 360.</summary>
        public static StuntPiece Helix(float degrees, float radius, float bank, float rise) =>
            Winding("helix", StuntPiece.Sort.Stunt, degrees, radius, bank, rise);

        const float EaseLong = 40f;

        static StuntPiece Winding(string name, StuntPiece.Sort kind, float degrees, float radius, float bank, float rise)
        {
            float round = Mathf.Abs(degrees) * Mathf.Deg2Rad * radius, side = Mathf.Sign(degrees);
            float length = round + EaseLong, ease = EaseLong / length;
            const float ClimbEase = 0.16f;
            float steepest = Mathf.Asin(rise / (length * (1f - ClimbEase)));
            var curve = new StuntCurve(Vector3.zero, length, t => degrees * Mathf.Deg2Rad * StuntCurve.Round(t, ease),
                t => rise == 0f ? 0f : steepest * StuntCurve.Sharp(t, ClimbEase * 2f));
            float limit = BendSpeed(radius, bank);
            return new StuntPiece
            {
                Name = name, Kind = kind, Length = length, Step = 1f,
                At = u => curve.At(u, Half, side * bank * StuntCurve.Sharp(u / length, ease)),
                Exit = new StuntJoint(curve.End, degrees), Limit = _ => limit,
            };
        }

        /// <summary>About as fast as a car holds a bend (m/s): what the steering asks of the tyres at most, and what the lean gives.</summary>
        public static float BendSpeed(float radius, float bank) => Mathf.Sqrt(radius * (17f + 9.81f * Mathf.Tan(bank * Mathf.Deg2Rad)));

        /// <summary>The upright 360: a drop shape, sharpest (radius) at the top, moving sideways metres over to miss its own foot.</summary>
        public static StuntPiece Loop(float runUp, float radius, float sideways)
        {
            const float ease = 0.34f, after = 22f;
            float around = 2f * Mathf.PI * radius / (1f - ease), length = runUp + around + after;
            var before = new StuntCurve(Vector3.zero, runUp, _ => 0f, _ => 0f);
            var loop = new StuntCurve(before.End, around, _ => 0f, t => 2f * Mathf.PI * StuntCurve.Round(t, ease), sideways);
            var beyond = new StuntCurve(loop.End, after, _ => 0f, _ => 0f);
            var piece = new StuntPiece
            {
                Name = "loop", Kind = StuntPiece.Sort.Stunt, Length = length, Slowest = SlowCar, Step = 0.6f,
                At = u => u <= runUp ? before.At(u, Half) : u <= runUp + around ? loop.At(u - runUp, Half) : beyond.At(u - runUp - around, Half),
                Exit = new StuntJoint(beyond.End, 0f),
            };
            piece.Pads.Add(new StuntPiece.Pad(runUp - PadLong * 0.5f - 2f, PadLong, LoopPad));
            return piece;
        }

        /// <summary>The road rolls up into a tube and out flat again; degrees and rise bend the tube on the way.</summary>
        public static StuntPiece Tube(float length, float degrees, float rise)
        {
            const float Mouth = 36f;
            float steepest = Mathf.Asin(Mathf.Clamp(2f * rise / length, -0.5f, 0.5f));
            var curve = new StuntCurve(Vector3.zero, length, t => degrees * Mathf.Deg2Rad * StuntCurve.Round(t, 0.3f),
                t => steepest * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 2f));
            return new StuntPiece
            {
                Name = "tube", Kind = StuntPiece.Sort.Stunt, Length = length, Rolls = true,
                At = u => curve.At(u, Half, 0f, Mathf.Clamp01(Mathf.Min(u, length - u) / Mouth)),
                Exit = new StuntJoint(curve.End, degrees), Limit = _ => 36f,
            };
        }

        // clear road before the first obstacle and after the last (a put-back car gets going there), and what a bot drives between (m, m/s)
        const float HazardRunUp = 44f, HazardAfter = 32f, HazardPace = 28f;

        static float Range(System.Random dice, float min, float max) => min + (float)dice.NextDouble() * (max - min);
        static float Side(System.Random dice) => dice.NextDouble() < 0.5 ? -1f : 1f;

        /// <summary>Pieces with moving obstacles on them, by name; <see cref="Obstacles(string, System.Random)"/> makes one.</summary>
        public static readonly string[] ObstacleNames = { "arms", "rams", "balls", "doors", "mallets", "presses", "rotors", "jets", "discs", "gates", "mixed" };

        const float DoorHalf = 5.5f;
        // where a sweeper turns: past its tips there is always just room for a car
        const float PlazaHalf = 11.5f, PlazaFlat = 8f, PlazaEase = 26f;

        /// <summary>An obstacle of a sort with its own pace, and the metres of road it wants before the next (nothing in step, no two alike).</summary>
        static (StuntHazard hazard, float after) One(StuntHazard.Sort kind, System.Random dice, float u, float side)
        {
            var hazard = new StuntHazard { Kind = kind, U = u, Side = side, Phase = Range(dice, 0f, 1f), Look = dice.Next(2) };
            float after;
            switch (kind)
            {
                case StuntHazard.Sort.Arm:
                    (hazard.Arms, hazard.Period, after) = (dice.Next(2, 4), Range(dice, 7f, 9f), Range(dice, 72f, 80f));
                    if (hazard.Arms == 3) hazard.Period += 1.5f;
                    break;
                case StuntHazard.Sort.Ram: (hazard.Period, after, hazard.Both) = (Range(dice, 2.3f, 3.4f), Range(dice, 14f, 20f), dice.NextDouble() < 0.8); break;
                case StuntHazard.Sort.Ball: (hazard.Period, hazard.Size, after) = (Range(dice, 7f, 7.8f), Range(dice, 1.25f, 1.6f), Range(dice, 19f, 26f)); break;
                case StuntHazard.Sort.Swing: (hazard.Period, after) = (Range(dice, 3f, 4.4f), Range(dice, 17f, 24f)); break;
                case StuntHazard.Sort.Press: (hazard.Period, after) = (Range(dice, 3.6f, 5f), Range(dice, 21f, 28f)); break;
                case StuntHazard.Sort.Rotor: (hazard.Period, after) = (Range(dice, 5f, 7.5f), Range(dice, 17f, 24f)); break;
                case StuntHazard.Sort.Jet: (hazard.Period, after, hazard.Both) = (Range(dice, 2.6f, 3.8f), Range(dice, 12f, 18f), dice.NextDouble() < 0.6); break;
                case StuntHazard.Sort.Disc: (hazard.Period, after) = (Range(dice, 2.8f, 4.2f), Range(dice, 11f, 16f)); break;
                case StuntHazard.Sort.Gate: (hazard.Period, hazard.Seed, after) = (Range(dice, 2.4f, 3.6f), dice.Next(1, 1 << 20), Range(dice, 26f, 34f)); break;
                default: (hazard.Period, hazard.Size, after) = (Range(dice, 5f, 6.5f), DoorHalf, Range(dice, 24f, 32f)); break;
            }
            return (hazard, after);
        }

        /// <summary>Half the road's width among these obstacles: it opens out into a round where a sweeper turns.</summary>
        public static float HalfAt(IReadOnlyList<StuntHazard> hazards, float u)
        {
            float wide = 0f;
            for (int i = 0; i < hazards.Count; i++)
                if (hazards[i].Kind == StuntHazard.Sort.Arm) wide = Mathf.Max(wide, 1f - StuntCurve.Smooth((Mathf.Abs(u - hazards[i].U) - PlazaFlat) / PlazaEase));
            return Mathf.Lerp(Half, PlazaHalf, wide);
        }

        // what may stand together on a mixed piece
        static readonly StuntHazard.Sort[] Mix = { StuntHazard.Sort.Swing, StuntHazard.Sort.Ram, StuntHazard.Sort.Press, StuntHazard.Sort.Rotor, StuntHazard.Sort.Jet, StuntHazard.Sort.Gate };

        /// <summary>A straight flat piece with obstacles one after another: sides, paces and distances by the dice, always a way through (StuntCourseTests).</summary>
        public static StuntPiece Obstacles(string name, System.Random dice)
        {
            var hazards = new List<StuntHazard>();
            float u = HazardRunUp, side = Side(dice);
            void Row(StuntHazard.Sort kind, int count, double swap)
            {
                for (; count > 0; count--)
                {
                    var (hazard, after) = One(kind, dice, u, side);
                    hazards.Add(hazard);
                    u += after;
                    if (dice.NextDouble() < swap) side = -side;
                }
            }
            switch (name)
            {
                case "arms":
                    Row(StuntHazard.Sort.Arm, 2, 0.7);
                    // one great one at most
                    if (hazards[0].Arms == 3 && hazards[1].Arms == 3) (hazards[1].Arms, hazards[1].Period) = (2, hazards[1].Period - 1.5f);
                    break;
                case "rams": Row(StuntHazard.Sort.Ram, dice.Next(6, 9), 0.6); break;
                case "balls": Row(StuntHazard.Sort.Ball, dice.Next(3, 5), 0.6); break;
                case "mallets": Row(StuntHazard.Sort.Swing, dice.Next(5, 7), 0.5); break;
                case "presses": Row(StuntHazard.Sort.Press, dice.Next(4, 6), 0.5); break;
                case "rotors": Row(StuntHazard.Sort.Rotor, dice.Next(5, 7), 0.8); break;
                case "jets": Row(StuntHazard.Sort.Jet, dice.Next(7, 10), 0.6); break;
                case "discs": Row(StuntHazard.Sort.Disc, dice.Next(6, 9), 0.8); break;
                case "gates": Row(StuntHazard.Sort.Gate, dice.Next(4, 7), 0.5); break;
                case "doors": Row(StuntHazard.Sort.Door, dice.Next(3, 5), 0.5); break;
                default:
                    int last = -1;
                    for (int count = dice.Next(6, 9); count > 0; count--)
                    {
                        int next = dice.Next(Mix.Length);
                        if (next == last) next = (next + 1) % Mix.Length;
                        last = next;
                        Row(Mix[next], 1, 0.6);
                        u += 6f;
                    }
                    break;
            }
            bool Has(StuntHazard.Sort kind) => hazards.Exists(h => h.Kind == kind);
            bool sweepers = Has(StuntHazard.Sort.Arm);
            float length = hazards[^1].U + HazardAfter + (sweepers ? 8f : 0f);
            var piece = Straight(length);
            piece.Name = name;
            piece.Kind = StuntPiece.Sort.Stunt;
            piece.Limit = _ => HazardPace;
            piece.Hazards.AddRange(hazards);
            piece.Beside = Has(StuntHazard.Sort.Ball) ? 9.2f : Has(StuntHazard.Sort.Gate) ? 6f : Has(StuntHazard.Sort.Ram) ? 4f : Has(StuntHazard.Sort.Rotor) ? 2.2f : Has(StuntHazard.Sort.Swing) || Has(StuntHazard.Sort.Press) ? 1.3f : 0f;
            piece.Below = Has(StuntHazard.Sort.Door) ? 6f : Has(StuntHazard.Sort.Ball) ? 2f : 0f;
            piece.Above = Has(StuntHazard.Sort.Ball) ? 13f : Has(StuntHazard.Sort.Press) || Has(StuntHazard.Sort.Swing) ? 12f : Has(StuntHazard.Sort.Rotor) ? 10.2f : Has(StuntHazard.Sort.Gate) ? 8.5f : Has(StuntHazard.Sort.Jet) ? 8.5f : 0f;
            if (!sweepers) return piece;
            var line = new StuntCurve(Vector3.zero, length, _ => 0f, _ => 0f);
            piece.Step = 1.5f;
            piece.At = at => line.At(at, HalfAt(hazards, at));
            return piece;
        }

        /// <summary>How far ahead of the lip a car of speed comes down on a slope falling away at <paramref name="down"/> radians
        /// from a place gap metres ahead and drop metres under the lip (no air drag: the car lands a little sooner).</summary>
        public static float Lands(float speed, float up, float down, float gap, float drop)
        {
            float ahead = speed * Mathf.Cos(up), g = 9.81f / (2f * ahead * ahead);
            float b = Mathf.Tan(up) + Mathf.Tan(down), c = drop - Mathf.Tan(down) * gap;
            return (b + Mathf.Sqrt(Mathf.Max(0f, b * b + 4f * g * c))) / (2f * g);
        }

        /// <summary>A pad, a ramp to up degrees, a gap, and a long slope falling away at down degrees. The slowest car clears the gap; the slope runs on past where the fastest lands.</summary>
        public static StuntPiece Jump(float runUp, float up, float down, float drop)
        {
            const float Ramp = 26f, Lip = 7f, Level = 34f, Runout = 14f;
            float rise = up * Mathf.Deg2Rad, fall = down * Mathf.Deg2Rad;
            float gap = 12f;
            while (gap < 60f && Lands(SlowCar, rise, fall, gap + 0.5f, drop) >= gap + 0.5f + ClearBy) gap += 0.5f;
            float slope = (Lands(FastCar, rise, fall, gap, drop) - gap + SpareSlope) / Mathf.Cos(fall);

            float first = runUp + Ramp + Lip, second = slope + Level + Runout;
            var off = new StuntCurve(Vector3.zero, first, _ => 0f, t => rise * StuntCurve.Smooth((t * first - runUp) / Ramp));
            var on = new StuntCurve(off.End + new Vector3(0f, -drop, gap), second, _ => 0f, t => -fall * (1f - StuntCurve.Smooth((t * second - slope) / Level)));
            var piece = new StuntPiece
            {
                Name = "jump", Kind = StuntPiece.Sort.Stunt, Length = first + second, Gap = first, Slowest = SlowCar, Step = 2f,
                At = u => u < first ? off.At(u, Half) : on.At(u - first, Half),
                Exit = new StuntJoint(on.End, 0f),
            };
            piece.Pads.Add(new StuntPiece.Pad(runUp - PadLong * 0.5f, PadLong, JumpPad));
            return piece;
        }
    }
}
