using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>A check on a plan; problems go to the issue list (errors stop the build). A new rule is a new file.</summary>
    public interface ICombatRule
    {
        void Check(CombatPlan plan, List<TrackIssue> issues);
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CombatRuleAttribute : Attribute
    {
        public readonly string id;
        public CombatRuleAttribute(string id) => this.id = id;
    }

    public static class CombatRules
    {
        public static IReadOnlyList<(string id, ICombatRule item)> All => Registry<ICombatRule, CombatRuleAttribute>.All(a => a.id);

        public static void CheckAll(CombatPlan plan, List<TrackIssue> issues)
        {
            foreach (var (_, rule) in All) rule.Check(plan, issues);
        }
    }

    [CombatRule("lap-length")]
    public class LapLengthRule : ICombatRule
    {
        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            float target = plan.definition.skeleton.targetLength;
            float off = Mathf.Abs(plan.length - target) / Mathf.Max(1f, target);
            if (off > 0.1f)
                issues.Add(new TrackIssue(TrackIssueSeverity.Error, 0, plan.samples.Length - 1,
                    $"Lap is {plan.length:0} m, {off:P0} off the {target:0} m target."));
        }
    }

    [CombatRule("min-width")]
    public class MinWidthRule : ICombatRule
    {
        const float Least = 4f;

        public void Check(CombatPlan plan, List<TrackIssue> issues)
        {
            var samples = plan.samples;
            for (int i = 0; i < samples.Length; i++)
            {
                float half = Mathf.Min(samples[i].widthLeft, samples[i].widthRight);
                if (half >= Least - 1e-3f) continue;
                int j = i;
                while (j + 1 < samples.Length && Mathf.Min(samples[j + 1].widthLeft, samples[j + 1].widthRight) < Least) j++;
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, i, j,
                    $"Road narrower than {Least:0} m a side at {samples[i].distance:0} m."));
                i = j;
            }
        }
    }
}
