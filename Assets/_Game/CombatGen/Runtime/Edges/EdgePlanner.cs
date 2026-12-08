using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    [Serializable]
    public class EdgeSettings
    {
        [Header("Verge")]
        [Tooltip("Drivable but slow ground past the shoulder on a straight (m).")]
        [Range(1f, 15f)] public float verge = 6f;
        [Tooltip("On the outside of a tight bend: room for a car that slides out (m).")]
        [Range(1f, 20f)] public float vergeOutside = 11f;
        [Tooltip("On the inside of a tight bend: little, so cutting the corner does not pay (m).")]
        [Range(0.5f, 10f)] public float vergeInside = 2.5f;
        [Tooltip("Bends of this radius or less count as tight (m); straighter ones blend towards the straight verge.")]
        [Range(20f, 200f)] public float tightRadius = 60f;
        [Range(100f, 1500f)] public float straightRadius = 450f;
        [Tooltip("The verge's width wanders by up to this much (m).")]
        [Range(0f, 4f)] public float vergeWander = 1.5f;
        [Tooltip("Bumps on the verge (m, up and down).")]
        [Range(0f, 0.6f)] public float vergeBumps = 0.25f;

        [Header("Stretches")]
        [Tooltip("One kind of edge runs for this long before another takes over (m). Never longer than the most.")]
        [Range(20f, 300f)] public float minRun = 60f;
        [Range(40f, 400f)] public float maxRun = 150f;
        [Tooltip("Where one stretch meets the next the two shapes are mixed over this much road (m).")]
        [Range(0f, 80f)] public float handover = 30f;
        [Tooltip("Weight kept by a kind the other side already has here: the two sides of the road should differ.")]
        [Range(0f, 1f)] public float sameAsOtherSide = 0.25f;

        [Header("Land")]
        [Tooltip("Past an edge's shape the land blends back to the hills over this much ground (m).")]
        [Range(5f, 60f)] public float blendOut = 25f;
    }

    /// <summary>
    /// Plans both edges of the road as stretches of edge kinds (each no longer than the most allowed, never the same kind
    /// twice in a row, preferably not what the other side has), then gives every sample its blended profile.
    /// </summary>
    public static class EdgePlanner
    {
        public static List<EdgeRun> Runs(TrackLine line, float[] curvature, EdgeSettings settings, int seed) =>
            Runs(line, curvature, settings, seed, null);

        /// <summary>Both sides' stretches; <paramref name="fixedRuns"/> (from pieces) are kept and the planner fills round them.</summary>
        public static List<EdgeRun> Runs(TrackLine line, float[] curvature, EdgeSettings settings, int seed, List<EdgeRun> fixedRuns)
        {
            var runs = new List<EdgeRun>();
            if (EdgeKinds.All.Count == 0 || line.Count == 0) return runs;
            var leftRuns = PlanSide(line, curvature, settings, CombatSeed.Random(seed, "edges.left"), false, null, Fixed(fixedRuns, false, line.length));
            var rightRuns = PlanSide(line, curvature, settings, CombatSeed.Random(seed, "edges.right"), true, leftRuns, Fixed(fixedRuns, true, line.length));
            runs.AddRange(leftRuns);
            runs.AddRange(rightRuns);
            return runs;
        }

        // one side's fixed stretches inside the lap: split where they cross the line, trimmed where they overlap (first wins)
        static List<EdgeRun> Fixed(List<EdgeRun> all, bool right, float length)
        {
            var result = new List<EdgeRun>();
            if (all == null) return result;
            foreach (var run in all)
            {
                if (run.right != right || run.to <= run.from) continue;
                float from = Mathf.Repeat(run.from, length), to = from + Mathf.Min(run.to - run.from, length);
                if (to <= length) Add(result, run, from, to);
                else
                {
                    Add(result, run, from, length);
                    Add(result, run, 0f, to - length);
                }
            }
            result.Sort((a, b) => a.from.CompareTo(b.from));
            var kept = new List<EdgeRun>();
            foreach (var run in result)
            {
                var r = run;
                if (kept.Count > 0 && r.from < kept[kept.Count - 1].to) r.from = kept[kept.Count - 1].to;
                if (r.to - r.from > 1f) kept.Add(r);
            }
            return kept;
        }

        static void Add(List<EdgeRun> into, EdgeRun run, float from, float to)
        {
            run.from = from;
            run.to = to;
            into.Add(run);
        }

        static List<EdgeRun> PlanSide(TrackLine line, float[] curvature, EdgeSettings settings, System.Random random, bool right,
            List<EdgeRun> other, List<EdgeRun> fixedRuns)
        {
            var runs = new List<EdgeRun>();
            var kinds = EdgeKinds.All;
            float min = Mathf.Min(settings.minRun, settings.maxRun), max = Mathf.Max(settings.minRun, settings.maxRun);
            var weights = new float[kinds.Count];
            float from = 0f;
            int previous = -1;
            int f = 0;
            while (from < line.length - 1e-3f)
            {
                // a fixed stretch starts here: take it as it is
                if (f < fixedRuns.Count && fixedRuns[f].from <= from + 1e-3f)
                {
                    var fixedRun = fixedRuns[f++];
                    fixedRun.from = from;
                    if (fixedRun.to <= from) continue;
                    runs.Add(fixedRun);
                    previous = fixedRun.kind;
                    from = fixedRun.to;
                    continue;
                }
                float stop = f < fixedRuns.Count ? fixedRuns[f].from : line.length;
                int nextKind = f < fixedRuns.Count ? fixedRuns[f].kind : runs.Count > 0 ? runs[0].kind : -1;

                float to = from + random.Range(min, max);
                // the last stretch before a stop reaches it; one too short to stand alone is folded into it
                if (stop - to < min) to = stop;
                if (to - from > max && stop - from > max) to = from + max;
                bool last = to >= stop - 1e-3f;
                float middle = 0.5f * (from + to);
                var context = Context(line, curvature, settings, middle, right);

                float total = 0f;
                for (int k = 0; k < kinds.Count; k++)
                {
                    float w = Mathf.Max(0f, kinds[k].item.Weight(context));
                    if (k == previous || (last && k == nextKind)) w = 0f;
                    if (other != null && KindAt(other, middle) == k) w *= settings.sameAsOtherSide;
                    weights[k] = w;
                    total += w;
                }
                int pick = previous >= 0 ? previous : 0;
                if (total > 0f)
                {
                    float roll = random.Range(0f, total);
                    pick = kinds.Count - 1;
                    for (int k = 0; k < kinds.Count; k++)
                    {
                        roll -= weights[k];
                        if (roll > 0f) continue;
                        pick = k;
                        break;
                    }
                    while (weights[pick] <= 0f && pick > 0) pick--;
                }
                else if (kinds.Count > 1) pick = FirstOther(weights, previous, nextKind, kinds.Count);

                runs.Add(new EdgeRun { right = right, from = from, to = to, kind = pick, p = kinds[pick].item.Roll(random, context) });
                previous = pick;
                from = to;
            }
            return runs;
        }

        static int FirstOther(float[] weights, int not, int nor, int count)
        {
            int best = -1;
            for (int k = 0; k < count; k++)
            {
                if (k == not || k == nor) continue;
                if (best < 0 || weights[k] > weights[best]) best = k;
            }
            if (best >= 0) return best;
            for (int k = 0; k < count; k++)
                if (k != not) return k;
            return not;
        }

        static int KindAt(List<EdgeRun> runs, float along)
        {
            foreach (var run in runs)
                if (along >= run.from && along < run.to) return run.kind;
            return runs.Count > 0 ? runs[runs.Count - 1].kind : -1;
        }

        static EdgeContext Context(TrackLine line, float[] curvature, EdgeSettings settings, float along, bool right)
        {
            int i = SampleAt(line, along);
            float k = curvature[i];
            // positive curvature turns right: the left side is the outside
            bool outside = right ? k < 0f : k > 0f;
            return new EdgeContext(along, outside, Bendness(Mathf.Abs(k), settings), line.samples[i].grade);
        }

        public static float Bendness(float absCurvature, EdgeSettings settings) =>
            Mathf.Clamp01((absCurvature - 1f / settings.straightRadius) / (1f / settings.tightRadius - 1f / settings.straightRadius));

        static int SampleAt(TrackLine line, float along)
        {
            var samples = line.samples;
            int lo = 0, hi = samples.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (samples[mid].distance <= along) lo = mid;
                else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>Each sample's profile on one side: shoulder from the sections, verge from the bend, kinds from the runs.</summary>
        public static EdgeProfile[] Profiles(TrackLine line, CrossSection[] sections, float[] curvature, List<EdgeRun> runs,
            EdgeSettings settings, bool right, int seed)
        {
            int n = line.Count;
            var profiles = new EdgeProfile[n];
            var side = runs.FindAll(r => r.right == right);
            side.Sort((a, b) => a.from.CompareTo(b.from));
            var random = CombatSeed.Random(seed, right ? "verge.right" : "verge.left");
            int waves = Mathf.Max(3, Mathf.RoundToInt(line.length / 160f));
            float phase = random.Range(0f, Mathf.PI * 2f);

            var verge = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = curvature[i];
                bool outside = right ? k < 0f : k > 0f;
                float bend = Bendness(Mathf.Abs(k), settings);
                float target = Mathf.Lerp(settings.verge, outside ? settings.vergeOutside : settings.vergeInside, bend);
                float t = line.samples[i].distance / line.length * Mathf.PI * 2f;
                verge[i] = Mathf.Max(0.5f, target + settings.vergeWander * Mathf.Sin(waves * t + phase));
            }
            // pieces that set the verge get it (blended by the smoothing below)
            int r0 = 0;
            for (int i = 0; i < n; i++)
            {
                float s = line.samples[i].distance;
                while (r0 < side.Count - 1 && s >= side[r0].to) r0++;
                if (side.Count > 0 && side[r0].hasVerge && s >= side[r0].from && s < side[r0].to) verge[i] = side[r0].verge;
            }
            verge = line.Smooth(verge, 40f);

            float half = settings.handover * 0.5f;
            int r = 0;
            for (int i = 0; i < n; i++)
            {
                float s = line.samples[i].distance;
                if (side.Count == 0)
                {
                    profiles[i] = new EdgeProfile { kindA = -1, kindB = -1 };
                }
                else
                {
                    while (r < side.Count - 1 && s >= side[r].to) r++;
                    var run = side[r];
                    var next = side[(r + 1) % side.Count];
                    var prev = side[(r - 1 + side.Count) % side.Count];
                    var p = new EdgeProfile { kindA = run.kind, a = run.p, kindB = -1 };
                    float toEnd = run.to - s, fromStart = s - run.from;
                    if (half > 0f && toEnd < half && toEnd <= fromStart)
                    {
                        p.kindB = next.kind;
                        p.b = next.p;
                        p.blend = 0.5f * (1f - toEnd / half);
                    }
                    else if (half > 0f && fromStart < half)
                    {
                        p.kindB = prev.kind;
                        p.b = prev.p;
                        p.blend = 0.5f * (1f - fromStart / half);
                    }
                    profiles[i] = p;
                }
                var bands = sections[i].Side(right);
                profiles[i].shoulder = bands.Beyond + bands.barrierGap;
                profiles[i].verge = verge[i];
                profiles[i].roughness = settings.vergeBumps;
            }
            return profiles;
        }
    }
}
