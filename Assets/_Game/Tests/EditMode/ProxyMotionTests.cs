using CarParty.Networking;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class ProxyMotionTests
    {
        const float Tolerance = 0.02f;

        [Test]
        public void NoTurnGoesStraight()
        {
            var v = new Vector3(3f, 1f, 20f);
            Vector3 moved = ProxyMotion.Advance(v, 0f, 0f, 0f, 0f, 0.4f, 45f, out Vector3 end, out float turned, out _);
            Assert.That(Vector3.Distance(moved, v * 0.4f), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(end, v), Is.LessThan(Tolerance));
            Assert.That(turned, Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void SteadyTurnFollowsTheCircle()
        {
            // 20 m/s at 90°/s: radius 20 / (π/2); 0.4 s turns 36°, the chord is 2R sin 18°
            float radius = 20f / (Mathf.PI * 0.5f);
            Vector3 moved = ProxyMotion.Advance(new Vector3(0f, 0f, 20f), 90f, 90f, 0f, 0f, 0.4f, 45f,
                out Vector3 end, out float turned, out _);
            Assert.That(turned, Is.EqualTo(36f).Within(0.01f));
            Assert.That(moved.magnitude, Is.EqualTo(2f * radius * Mathf.Sin(18f * Mathf.Deg2Rad)).Within(Tolerance));
            // clockwise from above: a right turn bends +z travel toward +x
            Assert.That(moved.x, Is.GreaterThan(0f));
            Assert.That(Vector3.Angle(Vector3.forward, end), Is.EqualTo(36f).Within(0.1f));
            Assert.That(end.magnitude, Is.EqualTo(20f).Within(Tolerance));
        }

        [Test]
        public void TurnIsCapped()
        {
            ProxyMotion.Advance(new Vector3(0f, 0f, 10f), 300f, 300f, 0f, 0f, 0.4f, 45f, out Vector3 end, out float turned, out _);
            Assert.That(turned, Is.EqualTo(45f).Within(0.01f));
            Assert.That(Vector3.Angle(Vector3.forward, end), Is.EqualTo(45f).Within(0.1f));
        }

        [Test]
        public void YawRateEasesTowardTheTarget()
        {
            ProxyMotion.Advance(new Vector3(0f, 0f, 15f), 0f, 60f, 0.12f, 0f, 0.4f, 90f, out _, out float turned, out float rate);
            Assert.That(rate, Is.GreaterThan(50f).And.LessThan(60f));
            Assert.That(turned, Is.GreaterThan(0f).And.LessThan(60f * 0.4f));
        }

        [Test]
        public void BrakingStopsAndNeverReverses()
        {
            Vector3 moved = ProxyMotion.Advance(new Vector3(0f, 0f, 4f), 0f, 0f, 0f, 20f, 0.4f, 45f, out Vector3 end, out _, out _);
            Assert.That(end.magnitude, Is.EqualTo(0f).Within(1e-4f));
            // 4 m/s at 20 m/s² stops in 0.2 s after 0.4 m
            Assert.That(moved.z, Is.EqualTo(0.4f).Within(Tolerance));
        }

        [Test]
        public void BadNumbersGoNowhere()
        {
            Vector3 moved = ProxyMotion.Advance(new Vector3(float.NaN, 0f, 1f), 10f, 10f, 0f, 0f, 0.2f, 45f, out Vector3 end, out float turned, out _);
            Assert.That(moved, Is.EqualTo(Vector3.zero));
            Assert.That(end, Is.EqualTo(Vector3.zero));
            Assert.That(turned, Is.EqualTo(0f));
            moved = ProxyMotion.Advance(new Vector3(0f, 0f, 10f), float.NaN, float.NaN, 0f, float.NaN, 0.2f, 45f, out _, out turned, out _);
            Assert.That(Vector3.Distance(moved, new Vector3(0f, 0f, 2f)), Is.LessThan(Tolerance));
            Assert.That(turned, Is.EqualTo(0f));
        }

        [Test]
        public void PathFollowsYawWhileGrippingOnly()
        {
            Assert.That(ProxyMotion.PathFollowsYaw(new Vector3(0f, 0f, 20f), 0f), Is.EqualTo(1f).Within(1e-4f));
            // reversing: travel along the axis, backwards
            Assert.That(ProxyMotion.PathFollowsYaw(new Vector3(0f, 0f, -8f), 0f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ProxyMotion.PathFollowsYaw(new Vector3(20f, 0f, 0f), 0f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(ProxyMotion.PathFollowsYaw(new Vector3(0f, 0f, 0.5f), 0f), Is.EqualTo(0f));
        }
    }
}
