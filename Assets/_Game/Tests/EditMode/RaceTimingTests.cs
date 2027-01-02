using System.Collections.Generic;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Gaps in seconds between cars, the running lap and the start line's crossing.</summary>
    public class RaceTimingTests
    {
        readonly List<GameObject> made = new();

        NetworkPlayer Car()
        {
            // off, so nothing of it wakes up: only a key here
            var go = new GameObject("Car");
            go.SetActive(false);
            made.Add(go);
            return go.AddComponent<NetworkPlayer>();
        }

        [TearDown]
        public void Clean()
        {
            foreach (var go in made) Object.DestroyImmediate(go);
            made.Clear();
            Loc.ResetForTesting();
        }

        [Test]
        public void TheGap_IsTheTimeSinceTheOtherWasThere_AndStaysAtTheFinish()
        {
            var timing = new RaceTiming();
            NetworkPlayer first = Car(), second = Car();
            const float Finish = 4f;
            // the same pace, two seconds apart
            for (float t = 0f; t <= 8f; t += 0.02f)
            {
                timing.Observe(first, 1, 3, Mathf.Min(Finish, 1f + t * 0.5f), t);
                timing.Observe(second, 1, 3, Mathf.Clamp(1f + (t - 2f) * 0.5f, 1f, Finish), t);
                if (t is > 3f and < 5f)
                {
                    Assert.IsTrue(timing.Gap(first, second, Finish, out float gap));
                    Assert.AreEqual(2f, gap, 0.05f);
                }
            }
            for (float t = 8f; t <= 12f; t += 0.02f)
            {
                timing.Observe(first, 4, 3, Finish, t);
                timing.Observe(second, 4, 3, Finish, t);
            }
            Assert.IsTrue(timing.Gap(first, second, Finish, out float end));
            Assert.AreEqual(2f, end, 0.05f, "both in: the clock no longer adds to it");
        }

        [Test]
        public void StandingStill_TheGapGrows_AndNotSeenThatFarBack_ThereIsNone()
        {
            var timing = new RaceTiming();
            NetworkPlayer first = Car(), second = Car();
            for (float t = 0f; t <= 4f; t += 0.02f)
            {
                timing.Observe(first, 1, 3, 1f + t * 0.5f, t);
                timing.Observe(second, 1, 3, 1.5f, t); // the other was there at 1 s
            }
            Assert.IsTrue(timing.Gap(first, second, 9f, out float gap));
            Assert.AreEqual(3f, gap, 0.05f);

            var far = Car();
            timing.Observe(far, 0, 3, 0.2f, 4f);
            Assert.IsFalse(timing.Gap(first, far, 9f, out _), "behind where the leader was first seen");
        }

        [Test]
        public void TheCarAheadStopped_AndIsCaught_TheStopIsNoGap()
        {
            var timing = new RaceTiming();
            NetworkPlayer first = Car(), second = Car();
            // a point of the road every 0.1 s; the first stands at 3 for eight seconds, the second comes up right behind it
            for (int i = 0; i <= 110; i++)
            {
                float t = i * 0.1f;
                timing.Observe(first, 1, 99, Mathf.Min(3f, 1f + i * 0.1f), t);
                timing.Observe(second, 1, 99, Mathf.Clamp(1f + (i - 90) * 0.1f, 1f, 2.9f), t);
            }
            Assert.IsTrue(timing.Gap(first, second, 99f, out float gap));
            Assert.Less(gap, 1f, "it was there nine seconds ago, but is one point away");
        }

        [Test]
        public void PutBackAtAGate_TheRoadAheadIsDrivenAnew()
        {
            var timing = new RaceTiming();
            NetworkPlayer first = Car(), second = Car();
            void Look(float a, float b, float t)
            {
                timing.Observe(first, 1, 99, a, t);
                timing.Observe(second, 1, 99, b, t);
            }
            int i = 0;
            for (; i <= 20; i++) Look(1f + i * 0.1f, 1f, i * 0.1f); // the first gets to 3
            for (int k = 0; k <= 10; k++, i++) Look(2f + k * 0.1f, 1f + k * 0.1f, i * 0.1f); // back at 2, a second ahead
            Assert.IsTrue(timing.Gap(first, second, 99f, out float gap));
            Assert.AreEqual(1f, gap, 0.15f);
            for (int k = 0; k <= 9; k++, i++) Look(2f, 2.1f + k * 0.1f, i * 0.1f); // back at 2 again and standing: now it is the one behind
            Assert.IsTrue(timing.Gap(second, first, 99f, out gap), "its old way ahead is no longer its place");
            Assert.AreEqual(1f, gap, 0.15f);
        }

        [Test]
        public void TradingPlaces_TradesTheTimes_AndALateLookAtTheOldPlaceDoesNotCount()
        {
            var timing = new RaceTiming();
            NetworkPlayer first = Car(), second = Car();
            float At(float t) => 0.9f + t * 0.2f; // over the line (1) after half a second, gate 2 five seconds later
            int Passed(float along) => Mathf.FloorToInt(along);
            void Look(NetworkPlayer car, float along, float t) => timing.Observe(car, Passed(along), 3, along, t);
            for (float t = 2f; t < 6.8f; t += 0.02f)
            {
                Look(first, At(t), t);
                Look(second, At(t - 2f), t);
            }
            float lapOfFirst = timing.RunningLap(first), lapOfSecond = timing.RunningLap(second);
            timing.Swap(first, second);
            Assert.AreEqual(lapOfSecond, timing.RunningLap(first), 1e-4f, "the lap goes with the place");
            Assert.AreEqual(lapOfFirst, timing.RunningLap(second), 1e-4f);
            for (float t = 6.8f; t < 9f; t += 0.02f)
            {
                bool moved = t > 7.1f; // seen where they were for three tenths yet
                Look(first, At(moved ? t - 2f : t), t);
                Look(second, At(moved ? t : t - 2f), t);
            }
            Assert.IsTrue(timing.Gap(second, first, 99f, out float gap), "the second leads now");
            Assert.AreEqual(2f, gap, 0.05f, "and by what the first led");
        }

        [Test]
        public void ARunningLap_StartsAtTheLine()
        {
            var timing = new RaceTiming();
            var car = Car();
            timing.Observe(car, 0, 3, 0.9f, 0f);
            Assert.Less(timing.RunningLap(car), 0f);
            timing.Observe(car, 1, 3, 1f, 2f);
            timing.Observe(car, 2, 3, 2f, 10f);
            Assert.AreEqual(8f, timing.RunningLap(car), 1e-4f);
            timing.Observe(car, 4, 3, 4f, 30f);
            timing.Observe(car, 4, 3, 4.1f, 31f);
            Assert.AreEqual(1f, timing.RunningLap(car), 1e-4f);
        }

        [Test]
        public void TheLine_CountsOneWayOnly_AndBetweenThePillars()
        {
            var gate = new GameObject("Gate");
            made.Add(gate);
            var track = new RaceTrackSet.Track { gates = new[] { gate.transform }, gateHalfWidths = new[] { 8f } };
            Assert.IsTrue(RaceTiming.CrossedLine(track, 0, new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, 3f), out float share));
            Assert.AreEqual(0.25f, share, 1e-4f);
            Assert.IsFalse(RaceTiming.CrossedLine(track, 0, new Vector3(0f, 0f, 1f), new Vector3(0f, 0f, -1f), out _), "backwards");
            Assert.IsFalse(RaceTiming.CrossedLine(track, 0, new Vector3(20f, 0f, -1f), new Vector3(20f, 0f, 1f), out _), "round the outside");
            // seen 4 m short of it at 40 m/s: on it a tenth later
            Assert.AreEqual(10.1f, RaceTiming.LineTime(gate.transform, new Vector3(0f, 0f, -4f), Vector3.forward * 40f, 10f), 1e-3f);
        }

        [Test]
        public void ALapsTime_IsWrittenInTheLanguage()
        {
            Loc.SetLanguage("en", save: false);
            Assert.AreEqual("1:02.34", Loc.LapTime(62.341));
            Assert.AreEqual("1:00.00", Loc.LapTime(59.996));
            Loc.SetLanguage("tr", save: false);
            Assert.AreEqual("0:09,50", Loc.LapTime(9.5));
        }
    }
}
