#if UNITY_EDITOR
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class DriftHandlingV2Tests
    {
        [TestCase(1f)]
        [TestCase(-1f)]
        public void CounterSteer_CatchesBothSlideDirections(float direction)
        {
            var steering = new DriftHandlingV2();
            var settings = new DriftV2Settings();
            float angle = 0f;
            for (int i = 0; i < 100; i++)
                angle = steering.Step(settings, new Vector3(direction * 10f, 0f, 17.320508f), 0f, false, true, 0.02f);
            Assert.That(angle * direction, Is.EqualTo(20.8f).Within(0.05f), "30 degree slide: wheels catch toward travel");
            float counter = angle;
            for (int i = 0; i < 100; i++)
                angle = steering.Step(settings, new Vector3(direction * 10f, 0f, 17.320508f), -direction, false, true, 0.02f);
            Assert.Less(angle * direction, counter * direction, "driver can oppose the assistance");
        }

        [Test]
        public void Assistance_IsSuppressedInAirReverseAndAtLowSpeed_AndResetClearsIt()
        {
            var steering = new DriftHandlingV2();
            var settings = new DriftV2Settings();
            steering.Step(settings, new Vector3(10f, 0f, 15f), 0f, true, true, 0.02f);
            Assert.Greater(steering.AssistAngle, 0f);
            steering.Step(settings, new Vector3(10f, 20f, 15f), 0f, false, false, 0.02f);
            Assert.AreEqual(0f, steering.AssistAngle);
            steering.Step(settings, new Vector3(10f, 0f, -15f), 0f, false, true, 0.02f);
            Assert.AreEqual(0f, steering.AssistAngle);
            steering.Step(settings, new Vector3(1f, 0f, 2f), 0f, false, true, 0.02f);
            Assert.AreEqual(0f, steering.AssistAngle);
            steering.Reset();
            Assert.AreEqual(0f, steering.Handbrake);
            Assert.AreEqual(0f, steering.Step(settings, Vector3.zero, 0f, false, true, 0.02f));
        }

        [Test]
        public void Handbrake_RampsAndReleases_InsteadOfSnapping()
        {
            var steering = new DriftHandlingV2();
            var settings = new DriftV2Settings();
            steering.Step(settings, Vector3.forward * 10f, 0f, true, true, 0.02f);
            Assert.That(steering.Handbrake, Is.EqualTo(0.2f).Within(0.001f));
            for (int i = 0; i < 5; i++) steering.Step(settings, Vector3.forward * 10f, 0f, true, true, 0.02f);
            Assert.AreEqual(1f, steering.Handbrake);
            steering.Step(settings, Vector3.forward * 10f, 0f, false, true, 0.02f);
            Assert.That(steering.Handbrake, Is.EqualTo(0.8f).Within(0.001f));
            for (int i = 0; i < 5; i++) steering.Step(settings, Vector3.forward * 10f, 0f, false, true, 0.02f);
            Assert.AreEqual(0f, steering.Handbrake);
        }
    }
}
#endif
