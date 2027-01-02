using System;
using CarParty.Audio;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class HearingShockTests
    {
        // the largest change from one frame to the next, of the ring and of the cutoff (octaves)
        static (float ring, double octaves) Steps(HearingShock shock, Action<int> hits, int frames = 600, Func<int, float> dt = null)
        {
            float ring = 0f;
            double octaves = 0;
            for (int i = 0; i < frames; i++)
            {
                hits(i);
                float was = shock.Ring, cutoff = shock.Cutoff;
                shock.Step(dt?.Invoke(i) ?? 1f / 60f);
                ring = Math.Max(ring, Math.Abs(shock.Ring - was));
                octaves = Math.Max(octaves, Math.Abs(Math.Log(shock.Cutoff / cutoff, 2)));
            }
            return (ring, octaves);
        }

        [Test]
        public void HitsOneAfterAnotherNeverMakeAStep()
        {
            var random = new System.Random(3);
            var shock = new HearingShock();
            var (ring, octaves) = Steps(shock, i => { if (random.Next(12) == 0) shock.Hit((float)random.NextDouble()); }, 6000,
                i => i % 97 == 0 ? 0.3f : 1f / 60f);
            Assert.Less(ring, 0.09f);
            Assert.Less(octaves, 2.5);
        }

        [Test]
        public void ASoftHitDoesNotCutTheRing()
        {
            var shock = new HearingShock();
            shock.Hit(1f);
            for (int i = 0; i < 156; i++) shock.Step(1f / 60f);
            float before = shock.Ring;
            Assert.Greater(before, 0.005f);
            shock.Hit(0.1f);
            shock.Step(1f / 60f);
            Assert.Greater(shock.Ring, before * 0.9f);
        }

        [Test]
        public void AHarderHitTakesTheRingUpFromWhereItIs()
        {
            var shock = new HearingShock();
            shock.Hit(0.8f);
            for (int i = 0; i < 20; i++) shock.Step(1f / 60f);
            float before = shock.Ring;
            shock.Hit(1f);
            shock.Step(1f / 60f);
            Assert.GreaterOrEqual(shock.Ring, before);
        }

        [Test]
        public void HearingComesBackWhole()
        {
            var shock = new HearingShock();
            shock.Hit(1f);
            for (int i = 0; i < 12; i++) shock.Step(1f / 60f);
            Assert.Less(shock.Cutoff, 450f);
            for (int i = 0; i < 300; i++) shock.Step(1f / 60f);
            Assert.AreEqual(HearingShock.Open, shock.Cutoff);
            Assert.IsFalse(shock.Dull);
            Assert.IsFalse(shock.Ringing);
        }
    }
}
