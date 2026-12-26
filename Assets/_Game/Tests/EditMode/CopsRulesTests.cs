using CarParty.Core;
using CarParty.Modes;
using CarParty.UI.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Hırsız Polis' rules: the sides, the arrest gauge, the getaway and who wins.</summary>
    public class CopsRulesTests
    {
        [TestCase(0, 0, 0)]
        [TestCase(1, 0, 1)]
        [TestCase(2, 1, 1)]
        [TestCase(3, 2, 1)]
        [TestCase(4, 3, 1)]
        [TestCase(5, 4, 1)]
        [TestCase(6, 4, 2)]
        [TestCase(7, 5, 2)]
        [TestCase(8, 6, 2)]
        [TestCase(9, 6, 3)]
        public void Sides_ByTheTable(int players, int cops, int robbers)
        {
            Assert.AreEqual(cops, new MatchRules().CopCount(players));
            Assert.AreEqual(robbers, players - CopsRules.Cops(players));
        }

        [Test]
        public void Sides_CopsAreMore_WhateverTheHostSets()
        {
            for (int players = 3; players <= 16; players++)
                for (int setting = 0; setting <= 20; setting++)
                {
                    int cops = new MatchRules { Cops = (byte)setting }.CopCount(players);
                    Assert.Greater(cops, players - cops, $"{players} players, set to {setting}");
                    Assert.Less(cops, players, "somebody to chase");
                }
            Assert.AreEqual(1, new MatchRules { Cops = 5 }.CopCount(2));
        }

        static float SecondsToBust(int cops, float speed = 0f)
        {
            float gauge = 0f, time = 0f;
            while (gauge < 1f && time < 60f)
            {
                gauge = CopsRules.Bust(gauge, speed, cops, 0.02f);
                time += 0.02f;
            }
            return time;
        }

        [Test]
        public void Gauge_FillsWhileHeld_FasterWithMoreCops()
        {
            Assert.AreEqual(CopsRules.BustSeconds, SecondsToBust(1), 0.05f);
            Assert.AreEqual(CopsRules.BustSeconds / 1.5f, SecondsToBust(2), 0.05f);
            Assert.AreEqual(CopsRules.BustSeconds / 2f, SecondsToBust(3), 0.05f);
            Assert.AreEqual(SecondsToBust(3), SecondsToBust(6), 0.001f, "never faster than twice");
        }

        [Test]
        public void Gauge_NeedsACopAndAStoppedCar()
        {
            Assert.AreEqual(0f, CopsRules.Bust(0f, 0f, 0, 1f), "stopped, but alone");
            Assert.AreEqual(0f, CopsRules.Bust(0f, CopsRules.BustSpeed, 4, 1f), "cops all round, but moving");
        }

        [Test]
        public void Gauge_RunsOutOnceFree()
        {
            Assert.AreEqual(0.6f, CopsRules.Bust(1f, 20f, 3, CopsRules.BustDrainSeconds * 0.4f), 0.001f, "driving off");
            Assert.AreEqual(0.6f, CopsRules.Bust(1f, 0f, 0, CopsRules.BustDrainSeconds * 0.4f), 0.001f, "the cops gone");
            Assert.AreEqual(0f, CopsRules.Bust(0.1f, 20f, 1, 5f));
        }

        [Test]
        public void Bag_LoadsOnlyStandingInItsRing()
        {
            float load = 0f, time = 0f;
            while (load < 1f && time < 60f)
            {
                load = CopsRules.Load(load, true, 0f, 0.02f);
                time += 0.02f;
            }
            Assert.AreEqual(CopsRules.LoadSeconds, time, 0.05f);
            Assert.AreEqual(0f, CopsRules.Load(0f, true, CopsRules.LoadSpeed, 1f), "driving through");
            Assert.AreEqual(0f, CopsRules.Load(0f, false, 0f, 1f), "standing elsewhere");
            Assert.Less(CopsRules.Load(0.8f, true, 6f, 0.1f), 0.8f, "pushed along by a cop");
            Assert.Less(CopsRules.Load(0.8f, false, 0f, 0.1f), 0.8f, "out of the ring");
        }

        [Test]
        public void Bag_IsAGambleWithCopsNear()
        {
            Assert.Greater(SecondsToBust(1), CopsRules.LoadSeconds, "one cop: just enough time");
            Assert.Less(SecondsToBust(2), CopsRules.LoadSeconds, "two: not any more");
        }

        [TestCase(1, 24, 12)]
        [TestCase(2, 24, 18)]
        [TestCase(3, 24, 24)]
        [TestCase(5, 24, 24)]
        [TestCase(1, 8, 8)]
        public void Bags_ByTheRobbers(int robbers, int places, int bags) => Assert.AreEqual(bags, CopsRules.BagsOut(robbers, places));

        [Test]
        public void Bags_AreSpreadAndDifferEachRound()
        {
            var places = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < 24; i++) places.Add(new Vector3(i % 6 * 60f, 0f, i / 6 * 60f));
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int seed = 0; seed < 20; seed++)
            {
                var picked = CopsRules.SpreadBags(places, 12, new System.Random(seed));
                CollectionAssert.AllItemsAreUnique(picked);
                Assert.AreEqual(12, picked.Count);
                Assert.IsTrue(picked.Exists(p => places[p].x < 150f) && picked.Exists(p => places[p].x > 150f), "both ends of the city");
                picked.Sort();
                seen.Add(string.Join(",", picked));
            }
            Assert.Greater(seen.Count, 10);
            Assert.AreEqual(24, CopsRules.SpreadBags(places, 40, new System.Random(1)).Count, "no more than there are places");
        }

        [Test]
        public void Getaway_OpensWithTheLastBagOffTheStreets()
        {
            Assert.IsFalse(CopsRules.GetawayOpens(24, 1));
            Assert.IsFalse(CopsRules.GetawayOpens(1, 2), "one still lies there");
            Assert.IsTrue(CopsRules.GetawayOpens(0, 1));
            Assert.IsFalse(CopsRules.GetawayOpens(0, 0), "nobody to open it for");
        }

        [Test]
        public void Round_EndsWithTheLastRobberOrTheClock()
        {
            Assert.IsFalse(CopsRules.Over(1, 30f));
            Assert.IsTrue(CopsRules.Over(0, 30f));
            Assert.IsTrue(CopsRules.Over(2, 0f));
        }

        [Test]
        public void Cops_WinOnlyWhenNobodyGotAway()
        {
            Assert.IsTrue(CopsRules.CopsWin(3, 0));
            Assert.IsFalse(CopsRules.CopsWin(4, 1));
            Assert.IsFalse(CopsRules.CopsWin(0, 0), "alone against the clock nobody wins");
        }

        [Test]
        public void RobbersValue_HoldsBagsAndFate()
        {
            foreach (CopsRules.Fate fate in System.Enum.GetValues(typeof(CopsRules.Fate)))
                foreach (int bags in new[] { 0, 1, 7, 99 })
                {
                    int value = CopsRules.Pack(bags, fate);
                    Assert.AreEqual(bags, CopsRules.BagsOf(value));
                    Assert.AreEqual(fate, CopsRules.FateOf(value));
                }
        }

        [Test]
        public void Map_CutsStreetsAtItsRim()
        {
            Vector2 a = new(-50f, 0f), b = new(50f, 0f);
            Assert.IsTrue(MiniMap.Clip(ref a, ref b, 10f));
            Assert.AreEqual(-10f, a.x, 0.001f);
            Assert.AreEqual(10f, b.x, 0.001f);
            Vector2 c = new(-5f, 2f), d = new(5f, 2f);
            Assert.IsTrue(MiniMap.Clip(ref c, ref d, 10f));
            Assert.AreEqual(new Vector2(-5f, 2f), c, "inside: left as it is");
            Vector2 e = new(-50f, 11f), f = new(50f, 11f);
            Assert.IsFalse(MiniMap.Clip(ref e, ref f, 10f), "passes outside");
            Vector2 g = new(20f, 0f), h = new(50f, 0f);
            Assert.IsFalse(MiniMap.Clip(ref g, ref h, 10f), "ends short of it");
        }

        [Test]
        public void Sight_StopsAtWallsButNotAtCars()
        {
            Vector3 from = new(5000f, 0f, 5000f), to = from + Vector3.forward * 40f;
            Assert.IsTrue(RivalSight.InView(from, to));
            Assert.IsFalse(RivalSight.InView(from, from + Vector3.forward * (RivalSight.Range + 1f)), "too far");
            var thing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                thing.transform.position = from + Vector3.forward * 20f;
                thing.transform.localScale = new Vector3(8f, 8f, 1f);
                Physics.SyncTransforms();
                Assert.IsFalse(RivalSight.InView(from, to), "a wall between");
                thing.AddComponent<Rigidbody>().isKinematic = true;
                Physics.SyncTransforms();
                Assert.IsTrue(RivalSight.InView(from, to), "a car hides nobody");
            }
            finally
            {
                Object.DestroyImmediate(thing);
            }
        }
    }
}
