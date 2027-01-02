using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Modes;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The hold on a race's far leader: who gets it, how much, and what it does to a real car's speed.</summary>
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
        public void OnlyAFarLeaderIsHeld_ByItsLeadOverTheSecond()
        {
            NetworkPlayer a = Car(), b = Car(), c = Car();
            Assert.AreSame(b, RaceCatchUp.Leader(new() { [a] = 120f, [b] = 0f, [c] = 900f }, out float lead));
            Assert.AreEqual(120f, lead, "the last car's distance does not matter");
            Assert.IsNull(RaceCatchUp.Leader(new() { [a] = 0f }, out lead), "alone: nobody to wait for");
            Assert.AreEqual(0f, lead);
            Assert.AreEqual(0f, RaceCatchUp.Hold(RaceCatchUp.LeadStart), "a fight for the lead is left alone");
            Assert.AreEqual(1f, RaceCatchUp.Hold(RaceCatchUp.LeadFull * 3f), 1e-4f);
            Assert.AreEqual(1f, RaceCatchUp.TopSpeedShare(0f));
            Assert.AreEqual(1f - RaceCatchUp.Most, RaceCatchUp.TopSpeedShare(1f), 1e-4f);
        }

        [Test]
        public void HeldBack_ACarTopsOutLower_ButPullsAwayTheSame()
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
                var held = Drive(RaceCatchUp.TopSpeedShare(1f));
                Debug.Log($"[RaceCatchUp] {library[0].displayName}: top {free.top * 3.6f:F0} -> {held.top * 3.6f:F0} km/h, after 3 s {free.off * 3.6f:F0} -> {held.off * 3.6f:F0}");
                Assert.AreEqual(1f - RaceCatchUp.Most, held.top / free.top, 0.04f);
                Assert.Greater(held.off / free.off, 0.97f);
            });
        }
    }
}
