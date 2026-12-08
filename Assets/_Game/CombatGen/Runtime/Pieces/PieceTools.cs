using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>What pieces use to change the plan: samples in a stretch, height and width changes, stretch statistics.</summary>
    public static class PieceTools
    {
        /// <summary>Metres from <paramref name="from"/> forwards to the sample, round the lap (0 .. length).</summary>
        public static float Offset(CombatPlan plan, float from, int sample) => Mathf.Repeat(plan.samples[sample].distance - from, plan.length);

        /// <summary>Samples from <paramref name="from"/> to <paramref name="to"/> (m; from may be negative: before the line), with their offset.</summary>
        public static IEnumerable<(int sample, float x)> Samples(CombatPlan plan, float from, float to)
        {
            float span = to - from;
            for (int i = 0; i < plan.samples.Length; i++)
            {
                float x = Offset(plan, from, i);
                if (x <= span) yield return (i, x);
            }
        }

        public static float MaxCurvature(CombatPlan plan, float from, float to)
        {
            float most = 0f;
            var curvature = plan.analysis?.smoothedCurvature;
            foreach (var (i, _) in Samples(plan, from, to))
                most = Mathf.Max(most, Mathf.Abs(curvature != null ? curvature[i] : plan.samples[i].curvature));
            return most;
        }

        public static float MeanCurvature(CombatPlan plan, float from, float to)
        {
            float sum = 0f;
            int count = 0;
            var curvature = plan.analysis?.smoothedCurvature;
            foreach (var (i, _) in Samples(plan, from, to))
            {
                sum += Mathf.Abs(curvature != null ? curvature[i] : plan.samples[i].curvature);
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        public static float MinSpeed(CombatPlan plan, float from, float to)
        {
            float least = float.MaxValue;
            var speed = plan.analysis?.speed;
            if (speed == null) return 0f;
            foreach (var (i, _) in Samples(plan, from, to)) least = Mathf.Min(least, speed[i]);
            return least == float.MaxValue ? 0f : least;
        }

        /// <summary>Height change from start to end of the stretch over its length (negative: downhill).</summary>
        public static float MeanGrade(CombatPlan plan, float from, float to)
        {
            int a = plan.SampleAt(from), b = plan.SampleAt(to);
            return (plan.samples[b].position.y - plan.samples[a].position.y) / Mathf.Max(1f, to - from);
        }

        /// <summary>Adds <paramref name="offset"/>(x) to the road's height, x in m from <paramref name="from"/>; zero outside [from, to].</summary>
        public static void AddHeight(CombatPlan plan, float from, float to, Func<float, float> offset)
        {
            foreach (var (i, x) in Samples(plan, from, to)) plan.samples[i].position.y += offset(x);
            plan.framesStale = true;
        }

        /// <summary>Road half widths set to these over the stretch, blended in and out over <paramref name="blend"/> m either side.</summary>
        public static void SetWidth(CombatPlan plan, float from, float to, float left, float right, float blend, float insideShare)
        {
            foreach (var (i, x) in Samples(plan, from - blend, to + blend))
            {
                float inside = x - blend;
                float w = inside < 0f ? Mathf.SmoothStep(0f, 1f, x / blend)
                    : inside > to - from ? Mathf.SmoothStep(0f, 1f, (to - from + 2f * blend - x) / blend)
                    : 1f;
                ref var s = ref plan.samples[i];
                s.widthLeft = Mathf.Lerp(s.widthLeft, left, w);
                s.widthRight = Mathf.Lerp(s.widthRight, right, w);
                float room = s.Radius * insideShare;
                if (s.curvature > 0f) s.widthRight = Mathf.Min(s.widthRight, room);
                else if (s.curvature < 0f) s.widthLeft = Mathf.Min(s.widthLeft, room);
                s.widthLeft = Mathf.Max(TrackDefinition.MinHalfWidth, s.widthLeft);
                s.widthRight = Mathf.Max(TrackDefinition.MinHalfWidth, s.widthRight);
            }
        }

        /// <summary>A stretch of edge a piece wants on one side; the planner fills the rest of the lap round it.</summary>
        public static void FixEdge(CombatPlan plan, string kind, float from, float to, bool right, EdgeParams p, float verge = -1f)
        {
            int index = EdgeKinds.IndexOf(kind);
            if (index < 0) return;
            plan.fixedEdges.Add(new EdgeRun
            {
                right = right, from = from, to = to, kind = index, p = p, byPiece = true,
                hasVerge = verge >= 0f, verge = Mathf.Max(0f, verge),
            });
        }

        /// <summary>Keeps a stretch tidy: asphalt, no shoulder, no earth worn onto the road (a bridge's deck).</summary>
        public static void CleanRoad(CombatPlan plan, float from, float to) => plan.cleanSpans.Add((from, to));

        /// <summary>Frames and grades again from the positions, after heights were changed (curvature stays: it is horizontal).</summary>
        public static void RefreshFrames(TrackSample[] samples)
        {
            int n = samples.Length;
            if (n < 3) return;
            for (int i = 0; i < n; i++)
            {
                var a = samples[(i - 1 + n) % n].position;
                var b = samples[(i + 1) % n].position;
                var t = b - a;
                if (t.sqrMagnitude < 1e-8f) continue;
                t.Normalize();
                var right = Vector3.Cross(Vector3.up, t);
                right = right.sqrMagnitude > 1e-6f ? right.normalized : samples[i].right;
                ref var s = ref samples[i];
                s.tangent = t;
                s.right = right;
                s.up = Vector3.Cross(t, right).normalized;
                float run = new Vector2(t.x, t.z).magnitude;
                s.grade = run > 1e-4f ? t.y / run : 0f;
            }
        }

        /// <summary>A prefab's scale so its larger horizontal size is about <paramref name="size"/> m (1 if it has no renderer).</summary>
        public static float ScaleFor(GameObject prefab, float size)
        {
            if (!prefab) return 1f;
            var bounds = new Bounds();
            bool any = false;
            foreach (var r in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!r.sharedMesh) continue;
                var b = r.sharedMesh.bounds;
                var scale = r.transform.lossyScale;
                b.size = Vector3.Scale(b.size, scale);
                if (!any) bounds = b;
                else bounds.Encapsulate(b);
                any = true;
            }
            float most = any ? Mathf.Max(bounds.size.x, bounds.size.z) : 1f;
            return most > 1e-3f ? size / most : 1f;
        }
    }
}
