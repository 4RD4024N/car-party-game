using CarParty.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class CameraDynamicsTests
    {
        [Test]
        public void MouseLook_HoldsUntilIdleThenReturnsAndNewMovementRestartsDelay()
        {
            var look = new CameraLook();
            look.Step(new Vector2(200f, -100f), 1f / 60f);
            Assert.AreEqual(30f, look.Yaw, 0.001f);
            Assert.AreEqual(15f, look.Pitch, 0.001f);
            look.Step(Vector2.zero, 1.4f);
            Assert.AreEqual(30f, look.Yaw, 0.001f, "hold the player's view during the idle delay");
            look.Step(Vector2.zero, 0.2f);
            Assert.Less(look.Yaw, 30f);
            look.Step(new Vector2(20f, 0f), 0.02f);
            float held = look.Yaw;
            look.Step(Vector2.zero, 1.4f);
            Assert.AreEqual(held, look.Yaw, 0.001f);
            for (int i = 0; i < 240; i++) look.Step(Vector2.zero, 1f / 60f);
            Assert.AreEqual(0f, look.Yaw, 0.01f);
            Assert.AreEqual(0f, look.Pitch, 0.01f);
        }

        [Test]
        public void MouseLook_ClampsPitchAndWrapsYaw()
        {
            var look = new CameraLook();
            look.Step(new Vector2(10000f, -10000f), 0.02f);
            Assert.That(look.Yaw, Is.InRange(-180f, 180f));
            Assert.AreEqual(55f, look.Pitch);
            look.Step(new Vector2(0f, 10000f), 0.02f);
            Assert.AreEqual(-30f, look.Pitch);
        }

        static void Run(DrivingCameraMotion motion, Vector3 velocity, float throttle, bool handbrake, int frames, float dt = 1f / 60f)
        {
            for (int i = 0; i < frames; i++) motion.Step(velocity, Quaternion.identity, throttle, handbrake, dt);
        }

        [Test]
        public void DrivingFeedback_FovWidensGraduallyAndNarrowsWhenSlowing()
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(60f, motion.Fov);
            motion.Step(Vector3.forward * 65f, Quaternion.identity, 1f, false, 1f / 60f);
            Assert.That(motion.Fov, Is.InRange(60f, 60.01f));
            Run(motion, Vector3.forward * 65f, 1f, false, 360);
            Assert.AreEqual(68f, motion.Fov, 0.01f);
            Run(motion, Vector3.zero, 0f, false, 360);
            Assert.AreEqual(60f, motion.Fov, 0.01f);
        }

        [Test]
        public void DrivingFeedback_AccelerationPushesBackBrakingPullsAndImpactsHaveDirection()
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.zero, Quaternion.identity);
            for (int i = 1; i <= 60; i++)
                motion.Step(Vector3.forward * (i * 0.2f), Quaternion.identity, 1f, false, 1f / 60f);
            Assert.That(motion.Pushback, Is.InRange(0.15f, 0.65f));
            Run(motion, Vector3.forward * 12f, -1f, false, 120);
            Assert.Less(motion.Pushback, -0.25f);
            motion.Reset(Vector3.forward * 30f, Quaternion.identity);
            motion.Step(Vector3.forward * 15f + Vector3.left * 10f, Quaternion.identity, 0f, false, 1f / 60f);
            Assert.Greater(motion.Kick.x, 0f, "leftward impact kicks the camera right");
            Assert.Greater(motion.Kick.z, 0f, "sudden deceleration kicks the camera forward");
            Assert.LessOrEqual(motion.Kick.magnitude, 0.2f);
            Run(motion, Vector3.forward * 15f + Vector3.left * 10f, 0f, false, 360);
            Assert.Less(motion.Kick.magnitude, 0.001f);
            motion.Reset(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(Vector3.zero, motion.Kick, "target changes and teleports clear the kick");
        }

        [Test]
        public void DrivingFeedback_VibrationIsSilentAtRestAndBoundedAtHighSpeed()
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(Vector3.zero, motion.Vibration(1f));
            motion.Reset(Vector3.forward * 70f, Quaternion.identity);
            bool moved = false;
            for (int i = 0; i < 60; i++)
            {
                Vector3 vibration = motion.Vibration(i / 60f);
                moved |= vibration.sqrMagnitude > 0f;
                Assert.LessOrEqual(vibration.magnitude, motion.speedVibration * Mathf.Sqrt(3f));
            }
            Assert.IsTrue(moved);
        }

        [Test]
        public void DrivingFeedback_GentlyStartsAndReverseFromForwardSpeedNarrowsFov()
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.zero, Quaternion.identity);
            motion.Step(Vector3.forward * 65f, Quaternion.identity, 1f, false, 1f / 60f);
            Assert.Less(motion.Fov - 60f, 0.01f, "the lens eases in without a sudden zoom");
            Assert.Less(motion.Pushback, 0.01f, "pushback eases in without jumping");
            Run(motion, Vector3.forward * 65f, 1f, false, 360);
            Assert.AreEqual(68f, motion.Fov, 0.01f);
            Run(motion, Vector3.back * 20f, -1f, false, 360);
            Assert.AreEqual(60f, motion.Fov, 0.01f);
            Assert.Less(motion.Pushback, -0.25f);
            Assert.AreEqual(0f, motion.SpeedRatio, 0.001f);
            motion.Reset(Vector3.zero, Quaternion.identity);
            Run(motion, Vector3.zero, -1f, false, 120);
            Assert.Less(motion.Pushback, -0.25f, "reverse input at rest also pulls forward");
        }

        [Test]
        public void DrivingFeedback_IsConsistentAcrossFrameRatesAndReversePullsForward()
        {
            var slow = new DrivingCameraMotion();
            var fast = new DrivingCameraMotion();
            slow.Reset(Vector3.zero, Quaternion.identity);
            fast.Reset(Vector3.zero, Quaternion.identity);
            Run(slow, Vector3.back * 20f, -1f, false, 60, 1f / 30f);
            Run(fast, Vector3.back * 20f, -1f, false, 240, 1f / 120f);
            Assert.Less(slow.Pushback, -0.25f, "reverse approaches like braking");
            Assert.AreEqual(60f, slow.Fov, 0.01f, "reverse does not widen FOV");
            Assert.AreEqual(slow.Fov, fast.Fov, 0.05f);
            Assert.AreEqual(slow.Pushback, fast.Pushback, 0.05f);
        }
    }
}
