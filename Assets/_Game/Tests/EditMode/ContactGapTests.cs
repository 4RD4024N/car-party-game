using System.Collections.Generic;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class ContactGapTests
    {
        const float Tolerance = 0.01f;

        // an 1.8 x 0.7 x 4.4 m body
        static List<Vector3> Body(Vector3 at, float yaw)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < 8; i++)
                points.Add(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3((i & 1) == 0 ? -0.9f : 0.9f,
                    (i & 2) == 0 ? 0.3f : 1f, (i & 4) == 0 ? -2.2f : 2.2f));
            return points;
        }

        static float Gap(Vector3 at, float yaw, float turn = 0f)
        {
            // the pair turned together: the gap must not depend on the world's axes
            Quaternion all = Quaternion.Euler(0f, turn, 0f);
            return ContactGap.Between(Body(Vector3.zero, turn), Body(all * at, yaw + turn),
                all * Vector3.forward, Quaternion.Euler(0f, yaw + turn, 0f) * Vector3.forward);
        }

        [Test]
        public void AlongsideIsTheSideGap([Values(0f, 7f, 33f, 141f)] float turn, [Values(0f, 1.5f, 4f)] float ahead)
        {
            Assert.That(Gap(new Vector3(2.1f, 0f, ahead), 0f, turn), Is.EqualTo(0.3f).Within(Tolerance));
            Assert.That(Gap(new Vector3(1.82f, 0f, ahead), 0f, turn), Is.EqualTo(0.02f).Within(Tolerance));
        }

        [Test]
        public void SlightlyTurnedIsTheNearestCorner([Values(0f, 50f)] float turn)
        {
            // the corner nearest the first car's side: x = at.x - 0.9 cos - 2.2 sin
            float r = 5f * Mathf.Deg2Rad;
            float expected = 2.4f - 0.9f * Mathf.Cos(r) - 2.2f * Mathf.Sin(r) - 0.9f;
            Assert.That(Gap(new Vector3(2.4f, 0f, 0f), 5f, turn), Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void CornerToCornerIsTheStraightLine([Values(0f, 20f)] float turn) =>
            Assert.That(Gap(new Vector3(2.1f, 0f, 4.8f), 0f, turn), Is.EqualTo(0.5f).Within(Tolerance));

        [Test]
        public void OverlappingIsZero() => Assert.That(Gap(new Vector3(1f, 0f, 1f), 20f), Is.Zero);

        [Test]
        public void OneAboveTheOtherIsTheHeight() =>
            Assert.That(Gap(new Vector3(0f, 1f, 0f), 0f), Is.EqualTo(0.3f).Within(Tolerance));

        [Test]
        public void SoftReportsNeedATouchHardOnesFade()
        {
            Assert.That(ContactGap.PushCounts(0.05f), Is.True);
            Assert.That(ContactGap.PushCounts(0.3f), Is.False);
            Assert.That(ContactGap.CrashShare(0.05f, 3f), Is.EqualTo(1f));
            Assert.That(ContactGap.CrashShare(0.2f, 3f), Is.Zero);
            Assert.That(ContactGap.CrashShare(0.3f, 20f), Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(ContactGap.CrashShare(0.6f, 20f), Is.Zero);
            Assert.That(ContactGap.CrashShare(float.PositiveInfinity, 20f), Is.Zero);
        }

        [Test]
        public void TrailKeepsTheLeastRecentGap()
        {
            var trail = new ContactGap.Trail();
            Assert.That(trail.Least(0f), Is.EqualTo(float.PositiveInfinity));
            trail.Add(1f, 0.05f);
            for (int i = 1; i <= 20; i++) trail.Add(1f + i * 0.02f, 0.4f);
            Assert.That(trail.Least(0.9f), Is.EqualTo(0.05f));
            Assert.That(trail.Least(1.1f), Is.EqualTo(0.4f));
            for (int i = 0; i < 40; i++) trail.Add(2f, 1f);
            Assert.That(trail.Least(0f), Is.EqualTo(1f));
        }
    }
}
