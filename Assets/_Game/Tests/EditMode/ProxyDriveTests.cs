using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class ProxyDriveTests
    {
        const float Low = 2.2f, High = 1.1f, Lateral = 14f;

        static float Yaw(float steer, float forwardSpeed) => SimCarPhysics.DesiredYawRate(steer, forwardSpeed, Low, High, Lateral);

        [Test]
        public void StraightWheelAsksForNoTurn()
        {
            Assert.That(Yaw(0f, 20f), Is.EqualTo(0f));
            Assert.That(Yaw(1f, 0f), Is.EqualTo(0f));
        }

        [Test]
        public void RightSteerTurnsClockwiseAndReversingFlipsIt()
        {
            Assert.That(Yaw(1f, 6f), Is.GreaterThan(0f));
            Assert.That(Yaw(-1f, 6f), Is.LessThan(0f));
            Assert.That(Yaw(1f, -6f), Is.EqualTo(-Yaw(1f, 6f)).Within(1e-5f));
        }

        [Test]
        public void SlowCarsTurnLess()
        {
            // under 4 m/s the rate fades with speed
            Assert.That(Yaw(1f, 2f), Is.EqualTo(Low * 0.5f).Within(1e-4f));
            Assert.That(Yaw(1f, 4f), Is.EqualTo(Low).Within(1e-4f));
        }

        [Test]
        public void RoadSpeedIsBoundedByLateralGrip()
        {
            // 30 m/s: the high-speed rate would need 33 m/s² sideways; the bound holds it to 14
            Assert.That(Yaw(1f, 30f), Is.EqualTo(Lateral / 30f).Within(1e-4f));
            Assert.That(Yaw(1f, 30f) * 30f, Is.LessThanOrEqualTo(Lateral + 1e-3f));
        }
    }
}
