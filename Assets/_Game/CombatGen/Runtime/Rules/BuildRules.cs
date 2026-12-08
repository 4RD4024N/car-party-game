using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A check that needs the built map (the land, what was placed). A new one is a new file.</summary>
    public interface ICombatBuildRule
    {
        void Check(CombatBuild build, List<TrackIssue> issues);
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CombatBuildRuleAttribute : Attribute
    {
        public readonly string id;
        public CombatBuildRuleAttribute(string id) => this.id = id;
    }

    public static class CombatBuildRules
    {
        public static IReadOnlyList<(string id, ICombatBuildRule item)> All =>
            Registry<ICombatBuildRule, CombatBuildRuleAttribute>.All(a => a.id);

        public static void CheckAll(CombatBuild build, List<TrackIssue> issues)
        {
            foreach (var (_, rule) in All) rule.Check(build, issues);
        }
    }

    /// <summary>
    /// Can a driver see the road 80 m ahead? From eye height over each stretch of road to eye height 80 m on, against the
    /// land (crests, cuttings, canyon walls) and the rocks placed on and by the road. Forward shots live on this: never
    /// seeing ahead makes them useless, always seeing ahead makes them certain.
    /// </summary>
    public static class SightLine
    {
        public const float Ahead = 80f, Eye = 1.4f;
        const int Steps = 20;
        const float PropRadius = 1.8f;

        /// <summary>Per sample (every <paramref name="stride"/>th; the rest copy their neighbour), whether 80 m ahead is in view.</summary>
        public static bool[] Measure(CombatBuild build, int stride = 2)
        {
            var plan = build.plan;
            int n = plan.samples.Length;
            var open = new bool[n];
            if (build.land == null) return open;
            var blockers = new List<(Vector2 at, float top)>();
            foreach (var (thing, role) in build.props)
            {
                if (!thing || (role != CombatRoles.Cover && role != CombatRoles.ChokeGate)) continue;
                var renderer = thing.GetComponentInChildren<Renderer>();
                var local = build.root.InverseTransformPoint(thing.transform.position);
                float top = renderer ? build.root.InverseTransformPoint(renderer.bounds.max).y : local.y + 2f;
                blockers.Add((new Vector2(local.x, local.z), top));
            }
            for (int i = 0; i < n; i += stride)
            {
                var s = plan.samples[i];
                var from = s.position + s.up * Eye;
                var to = SeamBlend.Interpolate(plan, s.distance + Ahead, out _).position + Vector3.up * Eye;
                bool clear = true;
                for (int k = 1; k < Steps && clear; k++)
                {
                    var p = Vector3.Lerp(from, to, k / (float)Steps);
                    if (build.land.GroundAt(p.x, p.z) > p.y) clear = false;
                    // trees and rocks (the biome's and the belts'): what the scatter took room for stands in the way
                    else if (!build.occupancy.Free(new Vector2(p.x, p.z), 0.4f)) clear = false;
                    foreach (var (at, top) in blockers)
                        if (top > p.y && (new Vector2(p.x, p.z) - at).sqrMagnitude < PropRadius * PropRadius) clear = false;
                }
                for (int j = i; j < Mathf.Min(n, i + stride); j++) open[j] = clear;
            }
            return open;
        }
    }

    [CombatBuildRule("sight-line")]
    public class SightLineRule : ICombatBuildRule
    {
        // loose on purpose: weapons lock by range and angle, not by sight (2026-12-08), so this only flags the extremes
        const float LeastOpen = 0.3f, MostOpen = 0.98f, LongestOpen = 75f, ClosedRun = 25f;
        const int LeastClosed = 2;

        public void Check(CombatBuild build, List<TrackIssue> issues)
        {
            var plan = build.plan;
            var open = build.sightOpen = SightLine.Measure(build);
            int n = open.Length;
            if (n == 0 || build.land == null) return;
            float openLength = 0f;
            for (int i = 0; i < n; i++) if (open[i]) openLength += plan.line.Gap(i);
            float share = openLength / plan.length;
            build.sightShare = share;
            if (share < LeastOpen || share > MostOpen)
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, n - 1,
                    $"80 m ahead in view on {share:P0} of the lap (aim {LeastOpen:P0}–{MostOpen:P0})."));

            // runs, starting where the view changes so the lap's seam does not split one
            int startAt = 0;
            for (int i = 0; i < n; i++)
                if (open[i] != open[(i - 1 + n) % n]) { startAt = i; break; }
            float runTime = 0f, runLength = 0f;
            int runFrom = startAt, closedRuns = 0;
            float longest = 0f;
            int longestFrom = 0;
            var speed = plan.analysis.speed;
            for (int k = 0; k <= n; k++)
            {
                int i = (startAt + k) % n;
                bool end = k == n || open[i] != open[runFrom];
                if (end)
                {
                    if (open[runFrom] && runTime > longest)
                    {
                        longest = runTime;
                        longestFrom = runFrom;
                    }
                    if (!open[runFrom] && runLength >= ClosedRun) closedRuns++;
                    runTime = runLength = 0f;
                    runFrom = i;
                    if (k == n) break;
                }
                float gap = plan.line.Gap(i);
                runLength += gap;
                runTime += gap / Mathf.Max(5f, speed[i]);
            }
            build.sightLongestOpen = longest;
            if (longest > LongestOpen)
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, longestFrom, longestFrom,
                    $"In view ahead for {longest:0.0} s from {plan.samples[longestFrom].distance:0} m (at most {LongestOpen:0} s)."));
            if (closedRuns < LeastClosed)
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, 0, n - 1,
                    $"The view ahead is broken only {closedRuns} times (at least {LeastClosed})."));
        }
    }

    /// <summary>Cover stands off the racing line: on it, it is a wall to drive into, not a place to hide behind.</summary>
    [CombatBuildRule("cover-off-line")]
    public class CoverOffLineRule : ICombatBuildRule
    {
        const float Clearance = 2.5f;

        public void Check(CombatBuild build, List<TrackIssue> issues)
        {
            var plan = build.plan;
            var line = plan.analysis?.racingLinePoints;
            if (line == null) return;
            foreach (var (thing, role) in build.props)
            {
                if (!thing || role != CombatRoles.Cover || !thing.name.StartsWith("Cover_")) continue;
                var p = build.root.InverseTransformPoint(thing.transform.position);
                int i = plan.SampleAt(RaceExtrasPlanner.Along(plan, p));
                var d = line[i] - p;
                if (d.x * d.x + d.z * d.z >= Clearance * Clearance) continue;
                issues.Add(new TrackIssue(TrackIssueSeverity.Error, i, i, $"Cover on the racing line at {plan.samples[i].distance:0} m."));
            }
        }
    }
}
