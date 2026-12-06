using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum BarrierType : byte
    {
        TyreWall = 0,
        Armco = 1,
        Concrete = 2,
    }

    /// <summary>An opening in the barrier on one side between <c>startDistance</c> and <c>endDistance</c> along the lap (m). Wraps when start &gt; end.</summary>
    [Serializable]
    public struct BarrierGap
    {
        public bool right;
        public float startDistance;
        public float endDistance;

        public bool Contains(float distance, float lapLength, bool closed)
        {
            if (Mathf.Approximately(startDistance, endDistance)) return false;
            if (!closed || startDistance < endDistance)
                return distance >= startDistance && distance <= endDistance;
            float d = ((distance % lapLength) + lapLength) % lapLength;
            float s = ((startDistance % lapLength) + lapLength) % lapLength;
            float e = ((endDistance % lapLength) + lapLength) % lapLength;
            return s < e ? (d >= s && d <= e) : (d >= s || d <= e);
        }
    }

    [Serializable]
    public class TrackBarrierSettings
    {
        public bool enabled = true;

        [Tooltip("Openings where no barrier is built (e.g. pit lane entry/exit or paddock frontage).")]
        public List<BarrierGap> gaps = new();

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

        /// <summary>A copy with these openings as well as its own (the definition's list is left alone).</summary>
        public TrackBarrierSettings WithGaps(IEnumerable<BarrierGap> more)
        {
            var copy = (TrackBarrierSettings)MemberwiseClone();
            copy.gaps = new List<BarrierGap>(gaps ?? new List<BarrierGap>());
            copy.gaps.AddRange(more);
            return copy;
        }
    }

    /// <summary>One stretch of one barrier type on one side, samples <c>from</c> to <c>to</c> in driving order (may wrap).</summary>
    public struct BarrierRun
    {
        public bool right;
        public BarrierType type;
        public int from, to;
    }

    /// <summary>Plans barrier runs per side: tyre walls behind deep run-off, concrete at the start straight, armco elsewhere.</summary>
    public static class BarrierPlanner
    {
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
                var skipped = new bool[n];
                bool hasGaps = settings.gaps != null && settings.gaps.Count > 0;
                for (int i = 0; i < n; i++)
                {
                    var bands = sections[i].Side(right);
                    float dist = line.samples[i].distance;
                    float fromStart = Mathf.Min(dist, line.closed ? line.length - dist : float.MaxValue);
                    types[i] = fromStart <= settings.concreteAroundStart ? BarrierType.Concrete
                        : bands.outer >= settings.tyreWallMinRunoff ? BarrierType.TyreWall
                        : BarrierType.Armco;
                    if (hasGaps)
                    {
                        for (int g = 0; g < settings.gaps.Count; g++)
                        {
                            var gap = settings.gaps[g];
                            if (gap.right == right && gap.Contains(dist, line.length, line.closed))
                            {
                                skipped[i] = true;
                                break;
                            }
                        }
                    }
                }
                AbsorbShortRuns(line, types, skipped, settings.minRunLength);
                runs.AddRange(Runs(line, types, skipped, right));
            }
            return runs;
        }

        static void AbsorbShortRuns(TrackLine line, BarrierType[] types, bool[] skipped, float minLength)
        {
            int n = types.Length;
            for (int pass = 0; pass < 3; pass++)
            {
                bool changed = false;
                int start = FirstChange(types, skipped, line.closed);
                if (start < 0) return;
                int i = start;
                for (int guard = 0; guard < n; guard++)
                {
                    int runStart = i;
                    int j = i;
                    int count = 0;
                    while (count < n && skipped[line.Wrap(j)] == skipped[runStart] && types[line.Wrap(j)] == types[runStart])
                    {
                        j = j + 1;
                        count++;
                        if (!line.closed && j >= n) break;
                    }
                    int runEnd = line.Wrap(j - 1);
                    float length = line.Forward(runStart, runEnd) + line.Gap(runEnd);
                    if (!skipped[runStart] && length < minLength && count < n)
                    {
                        int prevIdx = line.Wrap(runStart - 1);
                        int nextIdx = line.Wrap(j);
                        bool prevOk = (line.closed || runStart > 0) && !skipped[prevIdx];
                        bool nextOk = (line.closed || j < n) && !skipped[nextIdx];
                        if (prevOk || nextOk)
                        {
                            var replacement = prevOk ? types[prevIdx] : types[nextIdx];
                            for (int k = 0; k < count; k++) types[line.Wrap(runStart + k)] = replacement;
                            changed = true;
                        }
                    }
                    if (!line.closed && j >= n) break;
                    i = line.Wrap(j);
                    if (line.closed && i == start) break;
                }
                if (!changed) return;
            }
        }

        static int FirstChange(BarrierType[] types, bool[] skipped, bool closed)
        {
            int n = types.Length;
            if (!closed) return 0;
            for (int i = 0; i < n; i++)
            {
                int prev = (i - 1 + n) % n;
                if (skipped[i] != skipped[prev] || types[i] != types[prev]) return i;
            }
            return -1;
        }

        static IEnumerable<BarrierRun> Runs(TrackLine line, BarrierType[] types, bool[] skipped, bool right)
        {
            int n = types.Length;
            int start = FirstChange(types, skipped, line.closed);
            if (start < 0)
            {
                if (!skipped[0]) yield return new BarrierRun { right = right, type = types[0], from = 0, to = 0 };
                yield break;
            }
            int i = start;
            for (int guard = 0; guard < n; guard++)
            {
                int runStart = i;
                int j = i, count = 0;
                while (count < n && skipped[line.Wrap(j)] == skipped[runStart] && types[line.Wrap(j)] == types[runStart])
                {
                    j++;
                    count++;
                    if (!line.closed && j >= n) break;
                }
                if (!skipped[runStart] && count >= 2)
                {
                    int next = line.closed ? line.Wrap(j) : Mathf.Min(j, n - 1);
                    // if the next sample is a gap, stop at the last non-gap sample; otherwise meet the next barrier seamlessly
                    int end = skipped[next] ? line.Wrap(j - 1) : next;
                    if (end != runStart)
                        yield return new BarrierRun { right = right, type = types[runStart], from = runStart, to = end };
                }
                if (!line.closed && j >= n) yield break;
                i = line.Wrap(j);
                if (line.closed && i == start) yield break;
            }
        }
    }
}
