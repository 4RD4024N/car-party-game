using System.Collections.Generic;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Laps of the room's circuit: whole ones count, once each, with their time.</summary>
    public class LapCircuitTests
    {
        const float Radius = 60f, LapTime = 10f, Dt = 1f / 60f;
        readonly List<GameObject> made = new();

        [TearDown]
        public void Clean()
        {
            foreach (var go in made) Object.DestroyImmediate(go);
            made.Clear();
        }

        // a circle driven clockwise, four gates
        static Vector3 At(float laps) => Quaternion.Euler(0f, laps * 360f, 0f) * Vector3.forward * Radius;

        RaceTrackSet.Track Circle()
        {
            var gates = new Transform[4];
            for (int i = 0; i < gates.Length; i++)
            {
                var go = new GameObject("Gate");
                made.Add(go);
                gates[i] = go.transform;
                gates[i].SetPositionAndRotation(At(i / 4f), Quaternion.Euler(0f, i * 90f + 90f, 0f));
            }
            return new RaceTrackSet.Track { gates = gates, gateHalfWidths = new[] { 9f, 9f, 9f, 9f } };
        }

        static List<float> Drive(RaceTrackSet.Track track, System.Func<float, Vector3> where, float until)
        {
            var laps = new List<float>();
            var run = new LapCircuit.Run(where(0f));
            for (float t = Dt; t < until; t += Dt)
                if (run.Step(track, where(t), true, t, Dt, out float lap)) laps.Add(lap);
            return laps;
        }

        [Test]
        public void EveryWholeLapCounts_WithItsTime()
        {
            // from a little before the line: three times round
            var laps = Drive(Circle(), t => At(t / LapTime - 0.05f), LapTime * 3.1f + 0.5f);
            Assert.AreEqual(3, laps.Count);
            foreach (float lap in laps) Assert.AreEqual(LapTime, lap, 0.05f);
        }

        [Test]
        public void GatesLeftOut_IsNoLap()
        {
            // to and fro over the line
            var laps = Drive(Circle(), t => At(Mathf.Sin(t) * 0.1f), 30f);
            Assert.IsEmpty(laps);
        }

        [Test]
        public void OffTheTrack_DeletesThatLapOnly()
        {
            var track = Circle();
            var laps = new List<float>();
            var run = new LapCircuit.Run(At(-0.05f));
            float deleted = 0f;
            for (float t = Dt; t < LapTime * 3.1f + 0.5f; t += Dt)
            {
                if (run.Step(track, At(t / LapTime - 0.05f), true, t, Dt, out float lap)) laps.Add(lap);
                // half way round the second lap, off the track
                if (t > LapTime * 1.5f && t < LapTime * 1.6f) run.WentOff();
                if (run.Deleted > 0f) deleted = run.Deleted;
            }
            Assert.AreEqual(2, laps.Count);
            Assert.AreEqual(LapTime, deleted, 0.05f);
        }

        [Test]
        public void PutSomewhereElse_EndsTheLap()
        {
            // half way round it is set down at the far side's next gate
            var laps = Drive(Circle(), t => At(t / LapTime - 0.05f + (t > LapTime * 0.4f ? 0.3f : 0f)), LapTime * 0.9f);
            Assert.IsEmpty(laps);
        }
    }
}
