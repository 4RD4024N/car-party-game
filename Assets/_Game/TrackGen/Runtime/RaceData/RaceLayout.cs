using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    [Serializable]
    public class RaceLayoutSettings
    {
        [Tooltip("Gates never further apart than this (m): a car put back at its last gate never loses more than this.")]
        [Range(60f, 500f)] public float maxGateSpacing = 220f;

        [Tooltip("Nor closer than this (m).")]
        [Range(20f, 200f)] public float minGateSpacing = 60f;

        [Tooltip("Gates stay this far from where the road crosses itself (m), so a lookup or reset never changes level.")]
        [Range(0f, 200f)] public float crossingClearance = 100f;

        [Header("Starting grid")]
        [Range(2, 16)] public int gridSlots = 8;

        [Tooltip("The first slot is this far behind the start line (m).")]
        [Range(2f, 30f)] public float gridFirstSlot = 8f;

        [Tooltip("Between slots in one column (m); the two columns are staggered by half of it.")]
        [Range(4f, 20f)] public float gridSpacing = 8f;

        [Tooltip("The columns stand this far either side of the centre line (m).")]
        [Range(1f, 6f)] public float gridColumnOffset = 3f;

        [Header("Bots")]
        [Tooltip("Spacing of the path the bots follow (m).")]
        [Range(1f, 10f)] public float pathSpacing = 4f;

        [Tooltip("A car below the track's lowest point by this much has fallen off (m).")]
        [Range(2f, 50f)] public float fallBelow = 10f;
    }

    /// <summary>What the game's race needs from a track: gates, grid, fall height and the bots' path.</summary>
    public class RaceLayout
    {
        public Pose[] gates = Array.Empty<Pose>();
        public float[] gateHalfWidths = Array.Empty<float>(); // out to the barriers, the wider side
        public float[] gateLegLeft = Array.Empty<float>(), gateLegRight = Array.Empty<float>(); // the arch's legs: just off the road, clear of the kerb
        public float startLeft, startRight; // the road's edges at the start line
        public int[] gateSamples = Array.Empty<int>();
        public Pose[] spawns = Array.Empty<Pose>();
        public float fallY;
        public Vector3[] path = Array.Empty<Vector3>(); // racing line, with estimated speed per point (m/s)
        public float[] pathSpeed = Array.Empty<float>();
        public int[] gatePathIndex = Array.Empty<int>();
    }

    /// <summary>Lays out gates (start line, corner exits, long straights, clear of crossings), a two-column grid, the fall height and the bots' path.</summary>
    public static class RaceLayoutPlanner
    {
        public static RaceLayout Plan(TrackLine line, TrackAnalysis analysis, CrossSection[] sections, RaceLayoutSettings settings,
            List<TrackIssue> issues)
        {
            var layout = new RaceLayout();
            int n = line.Count;
            if (n < 3 || analysis == null) return layout;
            var samples = line.samples;

            var wanted = new List<float> { 0f };
            foreach (var corner in analysis.corners)
                wanted.Add(Mathf.Repeat(samples[corner.exit].distance + 10f, line.length));
            wanted.Sort();
            var distances = new List<float>();
            foreach (float d in wanted)
                if (distances.Count == 0 || d - distances[^1] >= settings.minGateSpacing) distances.Add(d);
            if (line.closed && distances.Count > 1 && line.length - distances[^1] < settings.minGateSpacing) distances.RemoveAt(distances.Count - 1);

            var filled = new List<float>();
            for (int g = 0; g < distances.Count; g++)
            {
                float a = distances[g];
                float b = g + 1 < distances.Count ? distances[g + 1] : (line.closed ? line.length : a);
                filled.Add(a);
                int extra = Mathf.CeilToInt((b - a) / settings.maxGateSpacing) - 1;
                for (int k = 1; k <= extra; k++) filled.Add(a + (b - a) * k / (extra + 1));
            }

            // slide gates along the road away from crossings (never the start)
            var crossingPoints = new List<int>();
            foreach (var c in analysis.crossings)
            {
                crossingPoints.Add(c.upper);
                crossingPoints.Add(c.lower);
            }
            if (NearCrossing(line, 0, crossingPoints, settings.crossingClearance))
                issues?.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0,
                    "The start line is near where the road crosses itself: move the first control point along the road."));
            var gateSamples = new List<int>();
            for (int g = 0; g < filled.Count; g++)
            {
                int index = IndexAt(line, filled[g]);
                if (g > 0)
                    for (int tries = 0; tries < 40 && NearCrossing(line, index, crossingPoints, settings.crossingClearance); tries++)
                        index = IndexAt(line, samples[index].distance + 10f);
                if (g > 0 && NearCrossing(line, index, crossingPoints, settings.crossingClearance))
                    issues?.Add(new TrackIssue(TrackIssueSeverity.Warning, index, index,
                        $"Gate {g} could not be kept {settings.crossingClearance:0} m from the crossing."));
                if (gateSamples.Count == 0 || gateSamples[^1] != index) gateSamples.Add(index);
            }

            layout.gateSamples = gateSamples.ToArray();
            layout.gates = new Pose[gateSamples.Count];
            layout.gateHalfWidths = new float[gateSamples.Count];
            layout.gateLegLeft = new float[gateSamples.Count];
            layout.gateLegRight = new float[gateSamples.Count];
            var first = samples[gateSamples[0]];
            layout.startLeft = first.widthLeft;
            layout.startRight = first.widthRight;
            for (int g = 0; g < gateSamples.Count; g++)
            {
                var s = samples[gateSamples[g]];
                layout.gates[g] = new Pose(s.position, Facing(s));
                // anything between the barriers counts: a car in the gravel still went through
                var sec = sections != null ? sections[gateSamples[g]] : default;
                float left = s.widthLeft + sec.left.Beyond + sec.left.barrierGap;
                float right = s.widthRight + sec.right.Beyond + sec.right.barrierGap;
                layout.gateHalfWidths[g] = Mathf.Max(left, right);
                layout.gateLegLeft[g] = LegAt(s.widthLeft, left);
                layout.gateLegRight[g] = LegAt(s.widthRight, right);
            }
            if (layout.gates.Length < 3)
                issues?.Add(new TrackIssue(TrackIssueSeverity.Error, 0, 0, "The race needs at least 3 gates: make the track longer."));

            float back = line.closed ? line.length : 0f;
            layout.spawns = new Pose[settings.gridSlots];
            int bentSlots = 0;
            for (int slot = 0; slot < settings.gridSlots; slot++)
            {
                int column = slot % 2;
                int rowIndex = slot / 2;
                float behind = settings.gridFirstSlot + rowIndex * settings.gridSpacing + column * settings.gridSpacing * 0.5f;
                float d = line.closed ? back - behind : Mathf.Max(0f, behind); // an open line's grid starts ahead of sample 0
                var s = SampleAt(line, d);
                float lateral = column == 0 ? -settings.gridColumnOffset : settings.gridColumnOffset;
                layout.spawns[slot] = new Pose(s.PointAt(lateral), Facing(s));
                if (Mathf.Abs(s.curvature) > 1f / 150f) bentSlots++;
            }
            if (bentSlots > 0)
                issues?.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, 0,
                    $"{bentSlots} grid slot(s) are in a bend: give the start line a straight behind it."));

            float lowest = float.MaxValue;
            foreach (var s in samples) lowest = Mathf.Min(lowest, s.position.y);
            layout.fallY = lowest - settings.fallBelow;

            var points = analysis.racingLinePoints ?? Array.ConvertAll(samples, s => s.position);
            int count = Mathf.Max(3, Mathf.RoundToInt(line.length / settings.pathSpacing));
            layout.path = new Vector3[count];
            layout.pathSpeed = new float[count];
            int cursor = 0;
            for (int k = 0; k < count; k++)
            {
                float d = line.closed ? line.length * k / count : line.length * k / (count - 1);
                Interpolate(line, points, analysis.speed, d, ref cursor, out layout.path[k], out layout.pathSpeed[k]);
            }
            layout.gatePathIndex = new int[layout.gates.Length];
            for (int g = 0; g < layout.gates.Length; g++)
            {
                int best = 0;
                for (int k = 1; k < count; k++)
                    if ((layout.path[k] - layout.gates[g].position).sqrMagnitude < (layout.path[best] - layout.gates[g].position).sqrMagnitude) best = k;
                layout.gatePathIndex[g] = best;
            }
            return layout;
        }

        // past the kerb, but this side of the barrier where that stands close
        static float LegAt(float road, float barrier) => Mathf.Max(road + 0.7f, Mathf.Min(road + 2.2f, barrier - 0.7f));

        static Quaternion Facing(TrackSample s)
        {
            var forward = Vector3.ProjectOnPlane(s.tangent, Vector3.up);
            return forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : Quaternion.identity;
        }

        static bool NearCrossing(TrackLine line, int index, List<int> crossings, float clearance)
        {
            foreach (int c in crossings)
                if (line.Separation(index, c) < clearance) return true;
            return false;
        }

        static int IndexAt(TrackLine line, float distance)
        {
            var samples = line.samples;
            distance = line.closed ? Mathf.Repeat(distance, line.length) : Mathf.Clamp(distance, 0f, line.length);
            int lo = 0, hi = samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (samples[mid].distance <= distance) lo = mid;
                else hi = mid - 1;
            }
            int next = lo + 1 < samples.Length ? lo + 1 : (line.closed ? 0 : lo);
            float dNext = next == 0 && line.closed ? line.length : samples[next].distance;
            return dNext - distance < distance - samples[lo].distance ? next : lo;
        }

        static TrackSample SampleAt(TrackLine line, float distance)
        {
            int cursor = 0;
            return RacingLine.SampleAt(line, distance, ref cursor);
        }

        static void Interpolate(TrackLine line, Vector3[] points, float[] speed, float d, ref int cursor, out Vector3 point, out float v)
        {
            var samples = line.samples;
            int n = samples.Length;
            while (cursor + 1 < n && samples[cursor + 1].distance <= d) cursor++;
            int next = cursor + 1 < n ? cursor + 1 : (line.closed ? 0 : cursor);
            float d0 = samples[cursor].distance;
            float d1 = next == 0 && line.closed ? line.length : samples[next].distance;
            float f = d1 > d0 ? Mathf.Clamp01((d - d0) / (d1 - d0)) : 0f;
            point = Vector3.Lerp(points[cursor], points[next], f);
            v = speed != null ? Mathf.Lerp(speed[cursor], speed[next], f) : 0f;
        }
    }
}
