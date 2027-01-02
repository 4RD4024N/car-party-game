using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Modes;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The races' catch-up help: who gets it, how much, and what it does to a real car's speed.</summary>
    public class RaceCatchUpTests
    {
        readonly List<GameObject> made = new();

        NetworkPlayer Car()
        {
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
        }

        [Test]
        public void TheLeaderByTheSecond_TheOthersByTheCarRightBeforeThem()
        {
            NetworkPlayer a = Car(), b = Car(), c = Car(), d = Car();
            var help = new Dictionary<NetworkPlayer, float>();
            RaceCatchUp.Of(new() { [c] = 75f, [a] = 0f, [d] = 400f, [b] = 60f }, help);
            Assert.AreEqual(-RaceCatchUp.Help(60f), help[a], "the leader: held by the second's distance");
            Assert.AreEqual(RaceCatchUp.Help(60f), help[b]);
            Assert.AreEqual(0f, help[c], "close behind the second: none");
            Assert.AreEqual(1f, help[d], 1e-4f);
            RaceCatchUp.Of(new() { [a] = 0f, [b] = RaceCatchUp.Start }, help);
            Assert.AreEqual(0f, help[a], "a fight for the lead is left alone");
            Assert.AreEqual(0f, help[b]);
            Assert.IsFalse(help.ContainsKey(d), "nothing left over from before");
            RaceCatchUp.Of(new() { [a] = 0f }, help);
            Assert.AreEqual(0f, help[a], "alone: nobody to wait for");
        }

        [Test]
        public void FullAtAHundredMetres()
        {
            Assert.AreEqual(1f, RaceCatchUp.Help(100f), 1e-4f);
            Assert.Less(RaceCatchUp.Help(90f), 1f);
            Assert.AreEqual(1f, RaceCatchUp.TopSpeedShare(0f));
            Assert.AreEqual(1f - RaceCatchUp.LeaderLoses, RaceCatchUp.TopSpeedShare(-1f), 1e-4f);
            Assert.AreEqual(1f + RaceCatchUp.BehindGains, RaceCatchUp.TopSpeedShare(1f), 1e-4f);
        }

        [Test]
        public void ARealCarTopsOutLowerOrHigher_ButPullsAwayTheSame()
        {
            CarBench.OnPlain(library =>
            {
                (float top, float off) Drive(float share)
                {
                    using var rig = new CarBench.Rig(library[0], true);
                    rig.sim.TopSpeedShare = share;
                    for (float t = 0f; t < 3f; t += CarBench.Dt) rig.Step(1f, 0f);
                    float off = rig.Speed;
                    rig.Launch(50f);
                    for (float t = 0f; t < 20f; t += CarBench.Dt) rig.Step(1f, 0f);
                    return (rig.Speed, off);
                }
                var free = Drive(1f);
                foreach (float help in new[] { -1f, 1f })
                {
                    float share = RaceCatchUp.TopSpeedShare(help);
                    var helped = Drive(share);
                    Debug.Log($"[RaceCatchUp] {library[0].displayName} {help:+0;-0}: top {free.top * 3.6f:F0} -> {helped.top * 3.6f:F0} km/h, after 3 s {free.off * 3.6f:F0} -> {helped.off * 3.6f:F0}");
                    Assert.AreEqual(share, helped.top / free.top, 0.04f);
                    Assert.AreEqual(1f, helped.off / free.off, 0.03f);
                }
            });
        }
    }
}
