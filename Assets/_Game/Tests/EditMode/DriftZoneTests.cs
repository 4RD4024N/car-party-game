using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The drift mode's double-points zones follow their bends and score where they are painted.</summary>
    public class DriftZoneTests
    {
        static readonly string[] Scenes = DriftCourses.All.Select(c => c.Scene).ToArray();

        [TestCaseSource(nameof(Scenes))]
        public void Zones_AreBandsOnTheOutsideOfBends(string scene)
        {
            var drift = DriftCourses.ForScene(scene);
            var line = drift.Line3(3f);
            var zones = DriftZone.Find(line, drift.Width, drift.ZoneRadius);
            Assert.GreaterOrEqual(zones.Count, 3, "a zone on several bends");
            float lap = 0f;
            for (int i = 0; i < line.Count; i++) lap += Vector3.Distance(line[i], line[(i + 1) % line.Count]);
            Assert.Less(zones.Sum(z => z.Length), lap / 3f, "short stretches of the road");

            foreach (var zone in zones)
            {
                float last = 0f;
                for (float at = 0.5f; at < zone.Length; at += 0.5f)
                {
                    Vector3 p = zone.At(at, out var forward), outward = Vector3.Cross(Vector3.up, forward) * zone.Side;
                    Assert.IsFalse(zone.Contains(p, out _), "never the middle of the road");
                    // just inside the painted edges, where the ribbon's curve and the scoring's chords may differ
                    foreach (float across in new[] { 0.25f, zone.Depth * 0.5f, zone.Depth - 0.1f })
                        Assert.IsTrue(zone.Contains(p + outward * (zone.Inner + across), out _), $"painted but no points: {at:0.0} m in, {across:0.0} m across");
                    Assert.IsFalse(zone.Contains(p + outward * (zone.Inner - 0.4f), out _), "points inside the painted edge");
                    Assert.IsTrue(zone.Contains(p + outward * (zone.Inner + zone.Depth * 0.5f), out float along));
                    Assert.Greater(along, last - 3f, "runs on along the zone");
                    last = along;
                }
                // towards the middle of the bend is never outside
                Vector3 chord = (zone.Line[0] + zone.Line[^1]) * 0.5f - zone.Line[zone.Line.Length / 2];
                zone.At(zone.Length * 0.5f, out var ahead);
                Assert.Less(Vector3.Dot(chord, Vector3.Cross(Vector3.up, ahead) * zone.Side), 0f);
            }
            TestContext.WriteLine($"{scene}: " + string.Join(", ", zones.Select(z => $"{z.Length:0} m")));
        }
    }
}
