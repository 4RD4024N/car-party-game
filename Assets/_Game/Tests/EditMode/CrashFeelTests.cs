using CarParty.Cars;
using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class CrashFeelTests
    {
        static readonly Vector3 Half = new(0.9f, 0.6f, 2.2f);

        // a car tipped by pitch (nose down) and roll (right side down), touching level ground with its lowest corner or edge
        static bool Lands(float pitch, float roll, float speed, out float equivalent, out ImpactZone zone)
        {
            var ground = Quaternion.Inverse(Quaternion.Euler(pitch, 0f, -roll)) * Vector3.up;
            var touch = new Vector3(Mathf.Abs(roll) < 1f ? 0f : -Mathf.Sign(ground.x) * Half.x, -Half.y, Mathf.Abs(pitch) < 1f ? 0f : -Mathf.Sign(ground.z) * Half.z);
            return LandingDamage.Of(touch, Half, ground, speed, out equivalent, out zone);
        }

        [Test]
        public void ANoseOrSideLandingDentsThatEnd()
        {
            foreach (var (pitch, roll, expected) in new[] { (40f, 0f, ImpactZone.Front), (-40f, 0f, ImpactZone.Rear), (0f, 40f, ImpactZone.Right), (0f, -40f, ImpactZone.Left), (45f, 15f, ImpactZone.Front) })
            {
                Assert.IsTrue(Lands(pitch, roll, 10f, out float equivalent, out var zone), $"{pitch}/{roll}");
                Assert.AreEqual(expected, zone, $"{pitch}/{roll}");
                Assert.That(equivalent, Is.InRange(ImpactEvent.HitFrom, 10f));
            }
        }

        [Test]
        public void ALandingOnTheWheelsDentsNothing()
        {
            foreach (float speed in new[] { 5f, 10f, 20f, 40f })
                foreach (var (pitch, roll) in new[] { (0f, 0f), (15f, 0f), (-20f, 0f), (0f, 20f) })
                    Assert.IsFalse(Lands(pitch, roll, speed, out _, out _), $"{pitch}/{roll} at {speed}");
            // a hop, however it comes down; the belly on a crest
            Assert.IsFalse(Lands(45f, 0f, 4f, out _, out _));
            Assert.IsFalse(LandingDamage.Of(new Vector3(0f, -Half.y, 0f), Half, Quaternion.Inverse(Quaternion.Euler(35f, 0f, 0f)) * Vector3.up, 12f, out _, out _));
            Assert.IsFalse(LandingDamage.Of(Vector3.zero, Half, Vector3.zero, 12f, out _, out _));
        }

        [Test]
        public void TheSteeperALandingTheHarderTheBlow()
        {
            float last = 0f;
            for (float pitch = 26f; pitch <= 60f; pitch += 2f)
            {
                Assert.IsTrue(Lands(pitch, 0f, 12f, out float equivalent, out _));
                Assert.That(equivalent, Is.GreaterThan(last));
                last = equivalent;
            }
            // where the ground becomes a wall like any other it counts in full: no jump there
            Assert.That(last, Is.EqualTo(12f).Within(0.01f));
        }

        [Test]
        public void RacingContactKeepsTheSteeringHelp([Values(0f, 2f, 4f)] float closing)
        {
            Assert.That(CrashFeel.Assist(CrashFeel.Hardness(closing), 0f), Is.EqualTo(1f));
            Assert.That(CrashFeel.MaxLift(CrashFeel.Hardness(closing)), Is.EqualTo(0.4f).Within(1e-4f));
        }

        [Test]
        public void HardCrashLetsGoThenTakesHoldAgain()
        {
            float hard = CrashFeel.Hardness(20f), last = 0f;
            Assert.That(CrashFeel.Assist(hard, 0f), Is.EqualTo(CrashFeel.LeastAssist).Within(1e-4f));
            for (float t = 0f; t <= 1f; t += 0.02f)
            {
                float now = CrashFeel.Assist(hard, t);
                Assert.That(now, Is.GreaterThanOrEqualTo(last));
                last = now;
            }
            Assert.That(last, Is.EqualTo(1f).Within(1e-4f));
            // no crash yet
            Assert.That(CrashFeel.Assist(0f, float.PositiveInfinity), Is.EqualTo(1f));
        }

        // spin a crash leaves before the yaw assist (5/s, max 6 rad/s²) stops it, wheel straight
        static float Turn(float spin, float hardness)
        {
            float turned = 0f;
            for (int i = 0; i < 250; i++)
            {
                spin -= Mathf.Clamp(spin * 5f * CrashFeel.Assist(hardness, i * 0.02f), -6f, 6f) * 0.02f;
                turned += spin * 0.02f;
            }
            return turned * Mathf.Rad2Deg;
        }

        [Test]
        public void HardCrashTurnsTheCarFurther()
        {
            float before = Turn(2f, 0f), after = Turn(2f, 1f);
            TestContext.WriteLine($"2 rad/s turns the car {before:0} deg with the help, {after:0} after a hard crash");
            Assert.That(after, Is.GreaterThan(before * 1.6f));
            Assert.That(after, Is.LessThan(90f));
        }

        [Test]
        public void CrashesPartTheCarsFasterTheHarderTheyAre()
        {
            float last = 0f;
            for (float v = 1f; v <= 40f; v += 1f)
            {
                float apart = CarController.CrashRestitution(v) * v;
                Assert.That(apart, Is.GreaterThan(last), $"at {v} m/s");
                last = apart;
            }
            Assert.That(CarController.CrashRestitution(15f) * 15f, Is.InRange(3f, 5f));
        }

        [Test]
        public void WallsGiveALittleBack()
        {
            Assert.That(CrashFeel.WallRebound(4f), Is.Zero);
            Assert.That(CrashFeel.WallRebound(15f), Is.InRange(1.5f, 3f));
            Assert.That(CrashFeel.WallRebound(60f), Is.LessThanOrEqualTo(3.5f));
        }

        static ImpactEvent Hit(float equivalent, ImpactOther other = ImpactOther.Car) =>
            new() { speed = equivalent, equivalent = equivalent, normal = Vector3.forward, other = other };

        [Test]
        public void LightHitsAreSeen()
        {
            // the shake shows its square
            float Shown(float v) => Mathf.Pow(ImpactFeel.Shake(Hit(v)), 2f);
            Assert.That(Shown(5f), Is.GreaterThan(0.12f));
            Assert.That(Shown(10f), Is.InRange(0.25f, 0.45f));
            Assert.That(Shown(25f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(ImpactFeel.Shake(Hit(2f)), Is.Zero);
            Assert.That(ImpactFeel.Nudge(Hit(1.5f)), Is.GreaterThan(0.1f));
            Assert.That(ImpactFeel.Nudge(Hit(1.5f, ImpactOther.Weapon)), Is.Zero);
        }
    }
}
