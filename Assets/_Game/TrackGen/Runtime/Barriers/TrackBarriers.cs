using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum BarrierType : byte
    {
        TyreWall = 0, // stacked tyres: soft, where cars arrive fast (outside of corners, behind the run-off)
        Armco = 1,    // steel guardrail on posts: along the straights and inside the corners
        Concrete = 2, // concrete wall: the start / finish straight
    }

    [Serializable]
    public class TrackBarrierSettings
    {
        public bool enabled = true;

        [Tooltip("Concrete walls this far either side of the start line (m).")]
        [Range(0f, 400f)] public float concreteAroundStart = 120f;

        [Tooltip("Tyre walls where the run-off behind is at least this deep (m): where a car that goes off arrives fast.")]
        [Range(0f, 30f)] public float tyreWallMinRunoff = 6f;

        [Tooltip("Barrier pieces shorter than this are absorbed by their neighbours, so types do not flicker (m).")]
        [Range(0f, 60f)] public float minRunLength = 20f;

        [Tooltip("The colliders reach this high, above what is seen, so no car can hop the barrier (m).")]
        [Range(1f, 6f)] public float colliderHeight = 3f;

        [Header("Tyre wall")]
        [Range(0.2f, 0.5f)] public float tyreRadius = 0.32f;
        [Range(1, 5)] public int tyreStack = 3;
        [Range(1, 3)] public int tyreRows = 2;

        [Header("Armco")]
        [Range(0.5f, 1.2f)] public float armcoHeight = 0.8f;
        [Range(1f, 8f)] public float armcoPostSpacing = 4f;

        [Header("Concrete")]
        [Range(0.6f, 2f)] public float concreteHeight = 1.0f;
    }

    /// <summary>One stretch of one barrier type on one side, samples <c>from</c> to <c>to</c> in driving order (may wrap).</summary>
    public struct BarrierRun
    {
        public bool right;
        public BarrierType type;
        public int from, to;
    }

    /// <summary>
    /// Where the barriers stand and what they are: one line each side, past every band by the barrier gap, cut into runs
    /// of one type. Tyre walls behind deep run-off (where cars arrive fast), concrete along the start straight, armco
    /// everywhere else. Short runs are absorbed by their neighbours.
    /// </summary>
    public static class BarrierPlanner
    {
        /// <summary>The barrier's foot at a sample: the outer band's edge plus the gap, on the band surface.</summary>
        public static Vector3 FootAt(TrackSample s, CrossSection section, bool right, float gravelDepth)
        {
            var side = section.Side(right);
            float offset = (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap;
            float lift = side.outer > 0f && side.outerType == BandType.Gravel ? -gravelDepth : 0f;
            return s.PointAt(right ? offset : -offset) + s.up * lift;
        }

        public static List<BarrierRun> Plan(TrackLine line, CrossSection[] sections, TrackBarrierSettings settings)
        {
            var runs = new List<BarrierRun>();
            int n = line.Count;
            if (n < 2 || sections == null || sections.Length != n) return runs;

            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                var types = new BarrierType[n];
                for (int i = 0; i < n; i++)
                {
                    var bands = sections[i].Side(right);
                    float fromStart = Mathf.Min(line.samples[i].distance, line.closed ? line.length - line.samples[i].distance : float.MaxValue);
                    types[i] = fromStart <= settings.concreteAroundStart ? BarrierType.Concrete
                        : bands.outer >= settings.tyreWallMinRunoff ? BarrierType.TyreWall
                        : BarrierType.Armco;
                }
                AbsorbShortRuns(line, types, settings.minRunLength);
                runs.AddRange(Runs(line, types, right));
            }
            return runs;
        }

        // A run shorter than the minimum takes the type of the run before it.
        static void AbsorbShortRuns(TrackLine line, BarrierType[] types, float minLength)
        {
            int n = types.Length;
            for (int pass = 0; pass < 3; pass++)
            {
                bool changed = false;
                int start = FirstChange(types, line.closed);
                if (start < 0) return;
                int i = start;
                for (int guard = 0; guard < n; guard++)
                {
                    int runStart = i;
                    int j = i;
                    int count = 0;
                    while (count < n && types[line.Wrap(j)] == types[runStart])
                    {
                        j = j + 1;
                        count++;
                        if (!line.closed && j >= n) break;
                    }
                    int runEnd = line.Wrap(j - 1);
                    float length = line.Forward(runStart, runEnd) + line.Gap(runEnd);
                    if (length < minLength && count < n)
                    {
                        var previous = types[line.Wrap(runStart - 1)];
                        if (!line.closed && runStart == 0) previous = types[line.Wrap(j)];
                        for (int k = 0; k < count; k++) types[line.Wrap(runStart + k)] = previous;
                        changed = true;
                    }
                    if (!line.closed && j >= n) break;
                    i = line.Wrap(j);
                    if (line.closed && i == start) break;
                }
                if (!changed) return;
            }
        }

        static int FirstChange(BarrierType[] types, bool closed)
        {
            int n = types.Length;
            if (!closed) return 0;
            for (int i = 0; i < n; i++)
                if (types[i] != types[(i - 1 + n) % n]) return i;
            return -1; // one type all round
        }

        static IEnumerable<BarrierRun> Runs(TrackLine line, BarrierType[] types, bool right)
        {
            int n = types.Length;
            int start = FirstChange(types, line.closed);
            if (start < 0)
            {
                // One type all the way round a closed lap: one run, from sample 0 back to sample 0.
                yield return new BarrierRun { right = right, type = types[0], from = 0, to = 0 };
                yield break;
            }
            int i = start;
            for (int guard = 0; guard < n; guard++)
            {
                int runStart = i;
                int j = i, count = 0;
                while (count < n && types[line.Wrap(j)] == types[runStart])
                {
                    j++;
                    count++;
                    if (!line.closed && j >= n) break;
                }
                // A run ends on the next run's first sample, so neighbouring pieces meet with no gap.
                int end = line.closed ? line.Wrap(j) : Mathf.Min(j, n - 1);
                yield return new BarrierRun { right = right, type = types[runStart], from = runStart, to = end };
                if (!line.closed && j >= n) yield break;
                i = line.Wrap(j);
                if (line.closed && i == start) yield break;
            }
        }
    }
}
