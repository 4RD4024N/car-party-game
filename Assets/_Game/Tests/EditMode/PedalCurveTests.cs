using CarParty.Controls;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class PedalCurveTests
    {
        const float Dt = 1f / 120f;

        static float Hold(PedalCurve pedal, float seconds, float steer = 0f, float dt = Dt)
        {
            float travel = 0f;
            for (float t = 0f; t < seconds - 1e-4f; t += dt) travel = pedal.Step(1f, true, steer, dt);
            return travel;
        }

        [Test]
        public void AHeldKeyComesQuicklyThenEases()
        {
            Assert.That(Hold(new PedalCurve(false), 0.1f), Is.InRange(0.55f, 0.75f));
            Assert.That(Hold(new PedalCurve(false), 0.25f), Is.LessThan(1f));
            Assert.That(Hold(new PedalCurve(false), 0.45f), Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void ATapIsPartGas() => Assert.That(Hold(new PedalCurve(false), 0.05f), Is.InRange(0.15f, 0.6f));

        [Test]
        public void TheLastOfItWaitsInABend() =>
            Assert.That(Hold(new PedalCurve(false), 0.25f, steer: 1f), Is.LessThan(Hold(new PedalCurve(false), 0.25f) - 0.05f));

        [Test]
        public void TheSameAtAnyFrameRate() =>
            Assert.That(Hold(new PedalCurve(false), 0.2f, dt: 0.02f), Is.EqualTo(Hold(new PedalCurve(false), 0.2f, dt: 0.005f)).Within(0.07f));

        [Test]
        public void LettingGoIsAtOnce()
        {
            var pedal = new PedalCurve(false);
            Hold(pedal, 1f);
            for (float t = 0f; t < 0.06f; t += Dt) pedal.Step(0f, true, 0f, Dt);
            Assert.That(pedal.Step(0f, true, 0f, Dt), Is.Zero);
        }

        [Test]
        public void ATriggerGivesItsOwnTravel()
        {
            var pedal = new PedalCurve(false);
            Assert.That(pedal.Step(0.02f, false, 0f, Dt), Is.Zero, "a resting finger");
            Assert.That(pedal.Step(1f, false, 0f, Dt), Is.EqualTo(1f));
            Assert.That(pedal.Step(0.5f, false, 0f, Dt), Is.InRange(0.3f, 0.5f), "finer at the start");
        }

        [Test]
        public void TheStickHasADeadMiddleAndAFullEnd()
        {
            Assert.That(PedalCurve.Stick(0.1f, 0.12f, 1.4f), Is.Zero);
            Assert.That(PedalCurve.Stick(-1f, 0.12f, 1.4f), Is.EqualTo(-1f));
            Assert.That(PedalCurve.Stick(0.5f, 0.12f, 1.4f), Is.InRange(0.2f, 0.45f));
        }
    }
}
