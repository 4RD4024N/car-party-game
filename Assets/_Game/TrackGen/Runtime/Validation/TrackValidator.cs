using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum TrackIssueSeverity { Warning, Error }

    public readonly struct TrackIssue
    {
        public readonly TrackIssueSeverity severity;
        /// <summary>First and last sample of the stretch it covers.</summary>
        public readonly int fromSample, toSample;
        public readonly string message;

        public TrackIssue(TrackIssueSeverity severity, int fromSample, int toSample, string message)
        {
            this.severity = severity;
            this.fromSample = fromSample;
            this.toSample = toSample;
            this.message = message;
        }

        public override string ToString() => $"{severity}: {message} (samples {fromSample}-{toSample})";
    }

    [System.Serializable]
    public class TrackValidationLimits
    {
        [Tooltip("Steeper than this is flagged (rise over run, 0.12 = 12%).")]
        public float maxGrade = 0.12f;

        [Tooltip("More bank than this is flagged (degrees).")]
        public float maxBank = 12f;

        [Tooltip("The inside edge must stay this many times inside the bend's radius, or it folds over itself.")]
        public float foldMargin = 1.2f;
    }

    /// <summary>
    /// Checks a sampled track for what would break it, as stretches of samples: a run of bad samples is one issue, not one
    /// per sample.
    /// </summary>
    public static class TrackValidator
    {
        public static List<TrackIssue> Validate(TrackSample[] samples, TrackValidationLimits limits)
        {
            var issues = new List<TrackIssue>();
            if (samples == null || samples.Length < 2)
            {
                issues.Add(new TrackIssue(TrackIssueSeverity.Error, 0, 0, "Too few samples to build a road."));
                return issues;
            }

            // Inside edge folds: offset beyond the radius of the bend turns the edge back on itself.
            Stretches(samples, s => s.InsideWidth * limits.foldMargin > s.Radius, (from, to) =>
            {
                float radius = float.PositiveInfinity, width = 0f;
                for (int i = from; i <= to; i++)
                {
                    radius = Mathf.Min(radius, samples[i].Radius);
                    width = Mathf.Max(width, samples[i].InsideWidth);
                }
                issues.Add(new TrackIssue(TrackIssueSeverity.Error, from, to,
                    $"Bend too tight for the road: radius {radius:0.0} m, inside half-width {width:0.0} m. The inside edge folds over itself; open the bend or narrow the road."));
            });

            Stretches(samples, s => Mathf.Abs(s.grade) > limits.maxGrade, (from, to) =>
            {
                float worst = 0f;
                for (int i = from; i <= to; i++) worst = Mathf.Max(worst, Mathf.Abs(samples[i].grade));
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, from, to,
                    $"Steep: {worst * 100f:0}% (limit {limits.maxGrade * 100f:0}%)."));
            });

            Stretches(samples, s => Mathf.Abs(s.bank) > limits.maxBank, (from, to) =>
            {
                float worst = 0f;
                for (int i = from; i <= to; i++) worst = Mathf.Max(worst, Mathf.Abs(samples[i].bank));
                issues.Add(new TrackIssue(TrackIssueSeverity.Warning, from, to,
                    $"Heavy bank: {worst:0.0}° (limit {limits.maxBank:0}°)."));
            });

            return issues;
        }

        static void Stretches(TrackSample[] samples, System.Func<TrackSample, bool> bad, System.Action<int, int> report)
        {
            int start = -1;
            for (int i = 0; i <= samples.Length; i++)
            {
                bool isBad = i < samples.Length && bad(samples[i]);
                if (isBad && start < 0) start = i;
                else if (!isBad && start >= 0)
                {
                    report(start, i - 1);
                    start = -1;
                }
            }
        }
    }
}
