using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class ProxyPullTests
    {
        const float Dt = 0.02f;

        [Test]
        public void HoldLetsGoThenGrowsBack()
        {
            Assert.That(ProxyPull.Hold(10f, 10f, 10.3f), Is.Zero);
            Assert.That(ProxyPull.Hold(10.31f, 10f, 10.3f), Is.EqualTo(ProxyPull.TouchingHold).Within(1e-4f));
            Assert.That(ProxyPull.Hold(11f, 10f, 10.3f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ProxyPull.Hold(10f, 10f, float.NegativeInfinity), Is.EqualTo(ProxyPull.TouchingHold).Within(1e-4f));
            Assert.That(ProxyPull.Hold(10f, float.NegativeInfinity, float.NegativeInfinity), Is.EqualTo(1f));
        }

        [Test]
        public void ComesBackWithoutOvershooting([Values(0.5f, 1.5f, 3f)] float off)
        {
            // carried off sideways at 6 m/s by a crash, its owner drives on at 20 m/s
            Vector3 position = new(off, 0f, 0f), velocity = new(6f, 0f, 20f), goal = Vector3.zero, drive = new(0f, 0f, 20f);
            float worst = 0f;
            for (int i = 0; i < 100; i++)
            {
                velocity += ProxyPull.Push(velocity, goal - position, drive, ProxyPull.Hold(i * Dt, 0f, 0.2f), Dt);
                position += velocity * Dt;
                goal += drive * Dt;
                worst = Mathf.Min(worst, position.x - goal.x);
            }
            Assert.That(Vector3.Distance(position, goal), Is.LessThan(0.05f));
            Assert.That(worst, Is.GreaterThan(-0.1f));
        }

        [Test]
        public void HeightIsLeftToTheSuspension()
        {
            Assert.That(ProxyPull.Push(new Vector3(0f, 1f, 0f), new Vector3(0f, 0.1f, 0f), Vector3.zero, 1f, Dt).y, Is.Zero);
            Assert.That(ProxyPull.Push(Vector3.zero, new Vector3(0f, 1f, 0f), Vector3.zero, 1f, Dt).y, Is.GreaterThan(0f));
        }

        [Test]
        public void FreeMeansNoForce()
        {
            Assert.That(ProxyPull.Push(Vector3.one, Vector3.one, Vector3.zero, 0f, Dt).magnitude, Is.Zero);
            Assert.That(ProxyPull.Twist(Quaternion.Euler(0f, 90f, 0f), Vector3.up, Quaternion.identity, 0f, 0f, Dt).magnitude, Is.Zero);
        }

        [Test]
        public void TurnsBackToItsOwnersHeadingTheShortWay([Values(-120f, -20f, 45f, 150f)] float yaw)
        {
            float heading = 350f + yaw, rate = 0f;
            Quaternion goal = Quaternion.Euler(0f, 350f, 0f);
            for (int i = 0; i < 100; i++)
            {
                rate += ProxyPull.Twist(Quaternion.Euler(0f, heading, 0f), new Vector3(0f, rate, 0f), goal, 0f, 1f, Dt).y;
                heading += rate * Mathf.Rad2Deg * Dt;
            }
            Assert.That(heading, Is.EqualTo(350f).Within(1f));
        }

        [Test]
        public void RollsBackOntoItsWheels([Values(60f, 170f, 180f)] float roll)
        {
            Quaternion rotation = Quaternion.Euler(0f, 30f, roll), goal = Quaternion.Euler(0f, 30f, 0f);
            Vector3 spin = Vector3.zero;
            for (int i = 0; i < 150; i++)
            {
                spin += ProxyPull.Twist(rotation, spin, goal, 0f, 1f, Dt);
                float angle = spin.magnitude * Mathf.Rad2Deg * Dt;
                if (angle > 1e-5f) rotation = Quaternion.AngleAxis(angle, spin.normalized) * rotation;
            }
            // the last of it is the suspension's
            Assert.That(Vector3.Angle(rotation * Vector3.up, Vector3.up), Is.LessThan(16f));
        }
    }
}
