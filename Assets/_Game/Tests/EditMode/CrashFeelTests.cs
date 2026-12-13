using CarParty.Cars;
using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class CrashFeelTests
    {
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

        // what a crash's spin turns the car by before the yaw assist (5 a second, at most 6 rad/s²) has stopped it, wheel straight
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
