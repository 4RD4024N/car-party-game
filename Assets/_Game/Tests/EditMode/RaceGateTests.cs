using System.Collections.Generic;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Race gates on a round track of eight: what counts as through, and when a car is told it missed one.</summary>
    public class RaceGateTests
    {
        const int Points = 240, Gates = 8;
        const float Radius = 160f; // about a kilometre round, a point every 4 m
        readonly List<GameObject> made = new();

        static Vector3 On(float point, float outward = 0f)
        {
            float a = point / Points * Mathf.PI * 2f;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Radius + outward);
        }

        RaceTrackSet.Track Track()
        {
            var track = new RaceTrackSet.Track
            {
                path = new Vector3[Points], gates = new Transform[Gates], gateHalfWidths = new float[Gates], gatePathIndex = new int[Gates],
            };
            for (int i = 0; i < Points; i++) track.path[i] = On(i);
            for (int g = 0; g < Gates; g++)
            {
                int at = g * Points / Gates;
                var gate = new GameObject("Gate " + g);
                made.Add(gate);
                gate.transform.SetPositionAndRotation(On(at), Quaternion.LookRotation(On(at + 1) - On(at - 1)));
                track.gates[g] = gate.transform;
                track.gateHalfWidths[g] = 12f;
                track.gatePathIndex[g] = at;
            }
            return track;
        }

        [TearDown]
        public void Clean()
        {
            foreach (var go in made) Object.DestroyImmediate(go);
            made.Clear();
        }

        // drives from one path point to another in frames of 1/30 s at 40 m/s; whether the watch ever spoke up
        static bool Drive(RaceGateWatch watch, RaceTrackSet.Track track, int passed, float from, float to, float outward)
        {
            bool missed = false;
            float step = 40f / 30f / track.PathStep * Mathf.Sign(to - from);
            for (float p = from; (to - p) * step > 0f; p += step) missed = watch.Update(track, passed, On(p, outward), 1f / 30f);
            return missed;
        }

        [Test]
        public void SteppingOverAGateInOneSlowFrame_StillCounts_ButNotOutsideIt()
        {
            var track = Track();
            int at = track.gatePathIndex[2];
            Assert.IsFalse(track.IsThroughGate(2, On(at - 2.5f)) || track.IsThroughGate(2, On(at + 2.5f)), "both looks fall outside the gate's depth");
            Assert.IsTrue(track.WentThroughGate(2, On(at - 2.5f), On(at + 2.5f)));
            Assert.IsFalse(track.WentThroughGate(2, On(at - 2.5f, 25f), On(at + 2.5f, 25f)), "round the outside");
            Assert.IsFalse(track.WentThroughGate(2, On(at - 6f), On(at - 3f)), "not there yet");
        }

        [Test]
        public void DrivingPastTheDueGate_IsMissed_AndGoingBackBeforeItClearsIt()
        {
            var track = Track();
            var watch = new RaceGateWatch();
            int due = track.gatePathIndex[3];
            Assert.IsFalse(Drive(watch, track, 3, due - 25, due - 1, 18f), "on the way to it");
            Assert.IsTrue(Drive(watch, track, 3, due - 1, due + 20, 18f), "past it, round the outside");
            Assert.IsTrue(Drive(watch, track, 3, due + 20, due + 2, 18f), "turned back, not there yet");
            Assert.IsFalse(Drive(watch, track, 3, due + 2, due - 4, 0f), "back before it");
        }

        [Test]
        public void PassingGatesInTurn_IsNeverMissed_OverTheStartLineToo()
        {
            var track = Track();
            var watch = new RaceGateWatch();
            // the host's word comes a quarter of a second late
            for (int passed = 0; passed < Gates * 2; passed++)
            {
                float gate = passed * Points / (float)Gates;
                Assert.IsFalse(Drive(watch, track, passed, gate - 27f, gate + 2.5f, 0f), "gate " + passed);
            }
        }

        [Test]
        public void ANewGateDue_ForgetsTheMiss()
        {
            var track = Track();
            var watch = new RaceGateWatch();
            int due = track.gatePathIndex[5];
            Assert.IsTrue(Drive(watch, track, 5, due - 5, due + 15, 18f));
            Assert.IsFalse(watch.Update(track, 6, On(due + 15), 1f / 30f), "counted after all");
        }

        [Test]
        public void WaitingBehindTheStartLine_IsNotMissed()
        {
            var track = Track();
            var watch = new RaceGateWatch();
            for (int i = 0; i < 90; i++) Assert.IsFalse(watch.Update(track, 0, On(Points - 10), 1f / 30f));
        }
    }
}
