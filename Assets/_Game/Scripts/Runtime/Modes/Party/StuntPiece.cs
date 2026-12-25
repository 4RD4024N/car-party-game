using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The road of a stunt course at one place: its middle, the way along, its own up, and its cross-section.</summary>
    public readonly struct StuntSpot
    {
        /// <summary>Inside a tube, floor to axis (m).</summary>
        public const float TubeRadius = 6f;

        public readonly Vector3 middle, forward, up;
        /// <summary>Middle to edge on the flat (m).</summary>
        public readonly float half;
        /// <summary>0 flat road .. 1 a closed tube: the road rolls up at its edges, the middle never moves.</summary>
        public readonly float curl;

        public StuntSpot(Vector3 middle, Vector3 forward, Vector3 up, float half, float curl)
        {
            this.middle = middle;
            this.forward = forward;
            this.up = up;
            this.half = half;
            this.curl = curl;
        }

        public Vector3 Right => Vector3.Cross(up, forward);

        /// <summary>From the middle to the edge along the surface (m): the half width, half way round once a tube.</summary>
        public float Reach => Mathf.Lerp(half, Mathf.PI * TubeRadius, StuntCurve.Smooth(curl * 2f - 1f));

        /// <summary>The surface this far from the middle along it (positive right), and the way it faces there.</summary>
        public Vector3 On(float across, out Vector3 normal)
        {
            float bend = StuntCurve.Smooth(curl * 2f) / TubeRadius;
            Vector3 right = Right;
            if (bend < 1e-4f)
            {
                normal = up;
                return middle + right * across;
            }
            float a = across * bend, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            normal = up * cos - right * sin;
            return middle + right * (sin / bend) + up * ((1f - cos) / bend);
        }

        public StuntSpot From(in StuntJoint joint)
        {
            var turn = joint.Turn;
            return new StuntSpot(joint.position + turn * middle, turn * forward, turn * up, half, curl);
        }
    }

    /// <summary>An end of a piece. Two pieces go together where everything but the place and the heading is the same.</summary>
    public readonly struct StuntJoint
    {
        public readonly Vector3 position;
        /// <summary>Degrees: heading clockwise from +Z, nose up, leaning right.</summary>
        public readonly float yaw, pitch, bank;
        public readonly float half;

        public StuntJoint(Vector3 position, float yaw, float pitch = 0f, float bank = 0f, float half = StuntPieceKit.Half)
        {
            this.position = position;
            this.yaw = yaw;
            this.pitch = pitch;
            this.bank = bank;
            this.half = half;
        }

        public Quaternion Turn => Quaternion.Euler(0f, yaw, 0f);

        public bool Meets(in StuntJoint other) =>
            Mathf.Abs(pitch - other.pitch) < 0.05f && Mathf.Abs(bank - other.bank) < 0.05f && Mathf.Abs(half - other.half) < 0.01f;

        /// <summary>Where a joint given in the space of a piece that starts here is.</summary>
        public StuntJoint Then(in StuntJoint next) => new(position + Turn * next.position, Mathf.Repeat(yaw + next.yaw, 360f), next.pitch, next.bank, next.half);
    }

    /// <summary>One section of a stunt course, in its own space: starts at the origin going +Z. Plain maths, no objects.</summary>
    public sealed class StuntPiece
    {
        public enum Sort { Calm, Stunt }

        public readonly struct Pad
        {
            /// <summary>The middle of the pad and its length along the road, and the speed it brings slower cars to.</summary>
            public readonly float at, length, speed;

            public Pad(float at, float length, float speed)
            {
                this.at = at;
                this.length = length;
                this.speed = speed;
            }
        }

        public string Name;
        public Sort Kind;
        /// <summary>Metres along the piece, the air over a gap not counted.</summary>
        public float Length;
        public Func<float, StuntSpot> At;
        public StuntJoint Entry = new(Vector3.zero, 0f), Exit;
        /// <summary>No road from the lip (u just under it) to where it goes on (u from it): a jump. Not a number: none.</summary>
        public float Gap = float.NaN;
        /// <summary>Speeds (m/s) it is made for, as a car comes to its hard part (a jump's lip, a loop's foot).</summary>
        public float Slowest, Fastest = StuntPieceKit.FastCar;
        /// <summary>The most a bot takes it at (m/s), by metres along.</summary>
        public Func<float, float> Limit = _ => float.MaxValue;
        public readonly List<Pad> Pads = new();
        /// <summary>Metres between two cross-sections of its mesh: short where it bends.</summary>
        public float Step = 1f;

        /// <summary>One side of a jump on its own: its road just stops at that end.</summary>
        public bool OpenStart, OpenEnd;

        /// <summary>Its road rolls up into a tube on the way.</summary>
        public bool Rolls;

        /// <summary>Its moving obstacles, in order along it: only on flat straight pieces.</summary>
        public readonly List<StuntHazard> Hazards = new();
        /// <summary>Room it needs past the usual (m): beside its rails, under its road; and how high it stands over the road.</summary>
        public float Beside, Below, Above;

        public bool HasGap => !float.IsNaN(Gap);

        /// <summary>The unbroken stretches of road (from, to).</summary>
        public IEnumerable<(float from, float to)> Stretches()
        {
            if (!HasGap)
            {
                yield return (0f, Length);
                yield break;
            }
            yield return (0f, Gap - StuntPieceKit.LipEnd);
            yield return (Gap, Length);
        }
    }

    /// <summary>A line worked out once from its heading and climb by metres along it, read anywhere on it after.</summary>
    public sealed class StuntCurve
    {
        const float Grain = 0.25f;
        readonly Vector3[] points;
        readonly float length, slide;
        readonly Func<float, float> yaw, pitch;

        /// <summary>yaw and pitch (radians) by share 0..1 of the way; <paramref name="slide"/>: metres it moves over to its right on the way, heading the same.</summary>
        public StuntCurve(Vector3 start, float length, Func<float, float> yaw, Func<float, float> pitch, float slide = 0f)
        {
            this.length = length;
            this.yaw = yaw;
            this.pitch = pitch;
            this.slide = slide;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / Grain));
            points = new Vector3[steps + 1];
            double x = start.x, y = start.y, z = start.z, ds = length / (double)steps;
            points[0] = start;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                double heading = yaw(t), climb = pitch(t), flat = Math.Cos(climb);
                x += Math.Sin(heading) * flat * ds;
                y += Math.Sin(climb) * ds;
                z += Math.Cos(heading) * flat * ds;
                points[i + 1] = new Vector3((float)x, (float)y, (float)z);
            }
        }

        public Vector3 End => points[^1] + Across(1f) * slide;

        Vector3 Across(float t)
        {
            float heading = yaw(t);
            return new Vector3(Mathf.Cos(heading), 0f, -Mathf.Sin(heading));
        }

        /// <summary>The road this many metres along, leaning <paramref name="bank"/> degrees to the right.</summary>
        public StuntSpot At(float u, float half, float bank = 0f, float curl = 0f)
        {
            float t = Mathf.Clamp01(u / length), at = t * (points.Length - 1);
            int i = Mathf.Min(points.Length - 2, (int)at);
            Vector3 middle = Vector3.LerpUnclamped(points[i], points[i + 1], at - i), right = Across(t);
            float heading = yaw(t), climb = pitch(t);
            var forward = new Vector3(Mathf.Sin(heading) * Mathf.Cos(climb), Mathf.Sin(climb), Mathf.Cos(heading) * Mathf.Cos(climb));
            var up = Vector3.Cross(forward, right);
            if (slide != 0f)
            {
                middle += right * (slide * Round(t, SlideEase));
                forward = (forward + right * (slide * RoundRate(t, SlideEase) / length)).normalized;
                right = Vector3.Cross(up, forward);
            }
            float lean = bank * Mathf.Deg2Rad;
            return new StuntSpot(middle, forward, up * Mathf.Cos(lean) + right * Mathf.Sin(lean), half, curl);
        }

        public static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        // it turns aside and back only near its ends, and holds one heading between: at a loop's top a car has no grip to spare for steering
        const float SlideEase = 0.3f;

        static float RoundRate(float t, float ease) => Mathf.Clamp01(Mathf.Min(t, 1f - t) / ease) / (1f - ease);

        /// <summary>How far round a bend is (0..1) when its curve comes on evenly over the first <paramref name="ease"/> of it and goes the same way.</summary>
        public static float Round(float t, float ease)
        {
            float most = 1f / (1f - ease);
            return t < ease ? most * t * t / (2f * ease)
                : t <= 1f - ease ? most * (t - ease * 0.5f)
                : 1f - most * (1f - t) * (1f - t) / (2f * ease);
        }

        /// <summary>How much of its sharpest curve it has there (0..1), eased.</summary>
        public static float Sharp(float t, float ease) => Smooth(Mathf.Min(t, 1f - t) / ease);
    }
}
