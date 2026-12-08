using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    [Serializable]
    public class SkeletonSettings
    {
        [Tooltip("Lap length the loop is scaled to (m). The Dino map's lap is about 4800 m.")]
        [Range(1000f, 9000f)] public float targetLength = 4800f;

        [Tooltip("Control points round the loop; more gives more bends.")]
        [Range(8, 40)] public int minPoints = 16;
        [Range(8, 40)] public int maxPoints = 24;

        [Tooltip("Width over depth of the loop's overall shape.")]
        [Range(1f, 2f)] public float minAspect = 1.05f;
        [Range(1f, 2f)] public float maxAspect = 1.5f;

        [Tooltip("Long sweeping in and out of the loop (share of its radius).")]
        [Range(0f, 0.5f)] public float broadWobble = 0.24f;
        [Tooltip("Short in and out: S bends.")]
        [Range(0f, 0.3f)] public float tightWobble = 0.09f;
        [Tooltip("Points slide round the loop by up to this share of their spacing.")]
        [Range(0f, 0.45f)] public float jitter = 0.3f;

        [Header("Height")]
        [Tooltip("Big rises and falls along the lap (m).")]
        [Range(0f, 40f)] public float hillHeight = 12f;
        [Range(200f, 3000f)] public float hillLength = 1100f;
        [Tooltip("Small dips and crests on top (m).")]
        [Range(0f, 10f)] public float bumpHeight = 3f;
        [Range(60f, 800f)] public float bumpLength = 280f;
        [Tooltip("Steepest the road may climb or fall (rise over run).")]
        [Range(0.02f, 0.15f)] public float maxGrade = 0.09f;

        [Header("Checks")]
        [Tooltip("Tightest bend allowed anywhere on the loop (m).")]
        [Range(8f, 60f)] public float minRadius = 18f;
        [Tooltip("Two stretches of road that are far apart along the lap stay at least this far apart on the ground (m), so " +
                 "their verges and edges never run into each other.")]
        [Range(20f, 200f)] public float minGap = 75f;
        [Range(1, 200)] public int attempts = 60;
        [Tooltip("Half width of the road at the control points (m); the width planner varies it afterwards.")]
        [Range(3f, 15f)] public float halfWidth = 7f;
    }

    /// <summary>The seed's loop: control points of a closed, self-avoiding lap of about the target length.</summary>
    public class Skeleton
    {
        public List<TrackControlPoint> points;
        public float length;
        public int attempt;
        public string rejection; // last attempt's reason when none was found
    }

    /// <summary>
    /// A star-shaped loop round a centre: a radius per angle made of a few whole-lap sine waves (so it closes on itself),
    /// stretched, turned, jittered and scaled to the lap length; heights the same way along the lap. Attempts that bend
    /// too tight or run too close to themselves are thrown away and the next one tried.
    /// </summary>
    public static class SkeletonGenerator
    {
        const float CheckSpacing = 6f;

        public static Skeleton Generate(SkeletonSettings settings, int seed)
        {
            string reason = "no attempts";
            for (int attempt = 0; attempt < Mathf.Max(1, settings.attempts); attempt++)
            {
                var random = CombatSeed.Random(seed + attempt * 7919, "skeleton");
                var points = Loop(settings, random);
                float length = Scale(points, settings.targetLength);
                Heights(points, settings, random);
                reason = Check(points, settings);
                if (reason == null) return new Skeleton { points = points, length = length, attempt = attempt };
            }
            return new Skeleton { rejection = reason, attempt = settings.attempts };
        }

        static List<TrackControlPoint> Loop(SkeletonSettings settings, System.Random random)
        {
            int n = random.Next(Mathf.Min(settings.minPoints, settings.maxPoints), Mathf.Max(settings.minPoints, settings.maxPoints) + 1);
            float aspect = random.Range(settings.minAspect, settings.maxAspect);
            float turn = random.Range(0f, Mathf.PI * 2f);

            // whole numbers of waves round the lap: the radius comes back to where it started
            var waves = new List<(int k, float amplitude, float phase)>();
            int broad = 2 + random.Next(2);
            for (int i = 0; i < broad; i++)
                waves.Add((2 + i, settings.broadWobble * random.Range(0.4f, 1f) / broad * 1.6f, random.Range(0f, Mathf.PI * 2f)));
            int tight = 2 + random.Next(3);
            for (int i = 0; i < tight; i++)
                waves.Add((5 + random.Next(5), settings.tightWobble * random.Range(0.4f, 1f), random.Range(0f, Mathf.PI * 2f)));

            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            var points = new List<TrackControlPoint>(n);
            for (int i = 0; i < n; i++)
            {
                float angle = (i + random.Range(-settings.jitter, settings.jitter)) * Mathf.PI * 2f / n;
                float radius = 1f;
                foreach (var (k, amplitude, phase) in waves) radius += amplitude * Mathf.Sin(k * angle + phase);
                radius = Mathf.Max(0.35f, radius);
                float x = Mathf.Cos(angle) * radius * aspect, z = Mathf.Sin(angle) * radius;
                var p = new Vector3(x * cos - z * sin, 0f, x * sin + z * cos);
                points.Add(new TrackControlPoint(p, settings.halfWidth));
            }
            return points;
        }

        // the spline through scaled points is the scaled spline, so one measurement fixes the length
        static float Scale(List<TrackControlPoint> points, float target)
        {
            float length = new ArcLengthTable(new TrackSpline(points, true)).TotalLength;
            float scale = target / Mathf.Max(1e-3f, length);
            foreach (var p in points) p.position *= scale;
            return length * scale;
        }

        static void Heights(List<TrackControlPoint> points, SkeletonSettings settings, System.Random random)
        {
            int n = points.Count;
            var along = new float[n];
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                along[i] = total;
                total += Flat(points[(i + 1) % n].position - points[i].position).magnitude;
            }
            // whole waves round the lap again, so the last point leads smoothly back to the first
            int hills = Mathf.Max(1, Mathf.RoundToInt(total / settings.hillLength));
            int bumps = Mathf.Max(hills + 1, Mathf.RoundToInt(total / settings.bumpLength));
            float hillPhase = random.Range(0f, Mathf.PI * 2f), bumpPhase = random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < n; i++)
            {
                float t = along[i] / total * Mathf.PI * 2f;
                var p = points[i].position;
                p.y = settings.hillHeight * Mathf.Sin(hills * t + hillPhase) + settings.bumpHeight * Mathf.Sin(bumps * t + bumpPhase);
                points[i].position = p;
            }
            LimitGrade(points, settings.maxGrade * 0.85f);
        }

        // pulls each point towards its neighbours until no chord between control points climbs too steeply
        static void LimitGrade(List<TrackControlPoint> points, float grade)
        {
            int n = points.Count;
            for (int pass = 0; pass < 200; pass++)
            {
                bool changed = false;
                for (int i = 0; i < n; i++)
                {
                    var a = points[i].position;
                    var b = points[(i + 1) % n].position;
                    float run = Flat(b - a).magnitude;
                    float most = grade * run;
                    float rise = b.y - a.y;
                    if (Mathf.Abs(rise) <= most + 1e-3f) continue;
                    float excess = (Mathf.Abs(rise) - most) * 0.5f * Mathf.Sign(rise);
                    a.y += excess;
                    b.y -= excess;
                    points[i].position = a;
                    points[(i + 1) % n].position = b;
                    changed = true;
                }
                if (!changed) break;
            }
        }

        /// <summary>Null if the loop is usable, else why not.</summary>
        public static string Check(List<TrackControlPoint> points, SkeletonSettings settings)
        {
            var spline = new TrackSpline(points, true);
            var table = new ArcLengthTable(spline);
            var samples = TrackSampler.Sample(spline, table, new TrackSamplingSettings { spacing = CheckSpacing });
            var line = new TrackLine(samples, true, table.TotalLength);
            int n = samples.Length;

            float tightest = float.PositiveInfinity, steepest = 0f;
            foreach (var s in samples)
            {
                tightest = Mathf.Min(tightest, s.Radius);
                steepest = Mathf.Max(steepest, Mathf.Abs(s.grade));
            }
            if (tightest < settings.minRadius) return $"bend of radius {tightest:0} m (< {settings.minRadius:0})";
            if (steepest > settings.maxGrade + 0.02f) return $"grade {steepest:P0} (> {settings.maxGrade:P0})";

            // parts of the lap far apart along it must stay apart on the ground
            float gap2 = settings.minGap * settings.minGap;
            float farAlong = settings.minGap * 2.5f;
            for (int i = 0; i < n; i++)
            {
                var a = Flat(samples[i].position);
                for (int j = i + 1; j < n; j++)
                {
                    if (line.Separation(i, j) < farAlong) continue;
                    if ((Flat(samples[j].position) - a).sqrMagnitude < gap2)
                        return $"road comes back within {settings.minGap:0} m of itself ({samples[i].distance:0} m / {samples[j].distance:0} m)";
                }
            }
            return null;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
