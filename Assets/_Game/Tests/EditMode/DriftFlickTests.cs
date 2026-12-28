using CarParty.Modes;
using CarParty.UI.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The drift multiplier's hold-then-swing rule, and the glide of the bars that show it.</summary>
    public class DriftFlickTests
    {
        const float Dt = 0.02f;

        static bool Hold(ref DriftFlick flick, int side, float seconds)
        {
            bool counted = false;
            for (float t = 0f; t < seconds; t += Dt) counted |= flick.Slide(side, Dt);
            return counted;
        }

        [Test]
        public void SwingCounts_OnlyAfterTheHold([Values(1, -1)] int side)
        {
            var flick = new DriftFlick();
            Assert.IsFalse(Hold(ref flick, side, 1.3f), "one side alone never counts");
            Assert.Less(flick.Ready, 1f);
            Assert.IsFalse(flick.Slide(-side, Dt), "too short a hold");
            Assert.Less(flick.Ready, 0.1f, "the other side starts from nothing");
            Assert.IsFalse(Hold(ref flick, -side, 1.6f));
            Assert.AreEqual(1f, flick.Ready);
            Assert.IsTrue(flick.Slide(side, Dt), "held long enough: the swing counts");
            Assert.IsFalse(flick.Slide(side, Dt), "once");
            Assert.IsFalse(flick.Slide(-side, Dt), "and the new side has to be held too");
        }

        [Test]
        public void Glide_TurnsSteadyStepsIntoEvenMovement()
        {
            var glide = new SmoothBar.Glide();
            float last = 0f, biggest = 0f;
            for (int frame = 0; frame <= 120; frame++)
            {
                float now = frame / 60f;
                if (frame % 6 == 0) glide.Aim(now * 0.5f, now);
                glide.Step(now);
                Assert.GreaterOrEqual(glide.Shown, last - 1e-5f, "never backwards");
                if (frame > 12) biggest = Mathf.Max(biggest, glide.Shown - last);
                last = glide.Shown;
            }
            // the value steps by 0.05 every sixth frame, 0.0083 a frame when even
            Assert.Less(biggest, 0.0125f);
            Assert.AreEqual(1f, last, 0.07f, "no more than a step and a frame behind");
        }
    }
}
