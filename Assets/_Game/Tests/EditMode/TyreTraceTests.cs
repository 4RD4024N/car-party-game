using CarParty.Cars;
using CarParty.Fx;
using NUnit.Framework;

namespace CarParty.Tests
{
    /// <summary>When a tyre marks the road and smokes, on the road and in the drift setup (numbers from the car physics itself, 2026-12-31).</summary>
    public class TyreTraceTests
    {
        static CarController.Wheel Wheel(float rub, float heat, float slipSpeed, bool front = false) =>
            new() { grounded = true, steers = front, rub = rub, heat = heat, slipSpeed = slipSpeed, slide = 1f };

        static TyreTrace Drift(CarController.Wheel wheel, float sideways = 0f, bool handbraking = false, bool hard = true) =>
            TyreTrace.Of(wheel, true, true, hard, sideways, handbraking);

        [TestCase(true), TestCase(false)]
        public void WheelsSpunAtAWalk_SmokeAndMark(bool drift)
        {
            // a drift car on full lock and gas at 3 m/s: its rear tyres run 41 m/s over the road, the car goes hardly sideways
            var trace = TyreTrace.Of(Wheel(46f, 1f, 41f), true, drift, true, 0.3f, false);
            Assert.IsTrue(trace.marking && trace.rubbing);
            Assert.Greater(trace.strength, 0.9f);
            Assert.Greater(trace.intensity, 0.9f);
        }

        [Test]
        public void ADriftCarRollingOnItsGrip_LeavesNothing()
        {
            var trace = Drift(Wheel(0f, 0f, 1f), 1f);
            Assert.IsFalse(trace.marking || trace.rubbing);
        }

        [Test]
        public void ADrift_SmokesAsBefore_WhateverItsTyresDo()
        {
            var slid = Drift(Wheel(0f, 0f, 0f), 9f);
            Assert.IsTrue(slid.marking && slid.rubbing);
            Assert.AreEqual(1f, slid.intensity);
            Assert.AreEqual(0.5f, slid.strength, 1e-4f);
            var held = Drift(Wheel(0f, 0f, 0f), 0f, true);
            Assert.IsTrue(held.marking);
            Assert.AreEqual(0.5f, held.strength, 1e-4f);
        }

        [Test]
        public void ADriftCarsFrontTyres_StayClean()
        {
            var trace = Drift(Wheel(4f, 1f, 5f, front: true), 9f, true);
            Assert.IsFalse(trace.marking || trace.rubbing);
        }

        [Test]
        public void SpunOnLooseGround_ItFlies() => Assert.IsTrue(Drift(Wheel(0f, 0f, 8f), 0f, hard: false).marking);

        [Test]
        public void ATyreOffTheGround_LeavesNothing()
        {
            var wheel = Wheel(46f, 1f, 41f);
            wheel.grounded = false;
            Assert.IsFalse(Drift(wheel, 9f, true).marking);
        }
    }
}
