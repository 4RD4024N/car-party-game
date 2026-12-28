using CarParty.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class CameraSurgeTests
    {
        // pulls away at `pull` m/s² up to `top`; the most the surge reached, when, and what is left at the end
        static (float most, float at, float end) PullAway(float pull, float top, float seconds, float dt, float from = 0f)
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.forward * from, Quaternion.identity);
            float speed = from, most = 0f, at = 0f;
            for (float t = 0f; t < seconds; t += dt)
            {
                speed = Mathf.Min(top, speed + pull * dt);
                motion.Step(Vector3.forward * speed, Quaternion.identity, 1f, false, dt);
                if (motion.Surge > most) (most, at) = (motion.Surge, t);
            }
            return (most, at, motion.Surge);
        }

        [Test]
        public void Pulling_away_hard_is_felt_at_once_and_fades_with_speed([Values(1f / 30f, 1f / 60f, 1f / 144f)] float dt)
        {
            var (most, at, end) = PullAway(8f, 45f, 6f, dt);
            Debug.Log($"[CameraSurge] {1f / dt:0} fps: {most:0.00} at {at:0.00} s, {end:0.000} left");
            Assert.That(most, Is.InRange(0.8f, 1f));
            Assert.Less(at, 1.5f);
            Assert.Less(end, 0.03f);
        }

        [Test]
        public void Rolling_off_gently_or_speeding_up_on_the_move_is_not_a_launch()
        {
            Assert.Less(PullAway(1.5f, 45f, 6f, 1f / 60f).most, 0.01f);
            Assert.Less(PullAway(5f, 45f, 4f, 1f / 60f, from: 28f).most, 0.01f);
        }

        [Test]
        public void Braking_never_surges()
        {
            var motion = new DrivingCameraMotion();
            motion.Reset(Vector3.forward * 30f, Quaternion.identity);
            for (float speed = 30f; speed > 0f; speed -= 0.15f)
            {
                motion.Step(Vector3.forward * speed, Quaternion.identity, -1f, false, 1f / 60f);
                Assert.Less(motion.Surge, 0.001f);
            }
            Assert.Less(motion.Pushback, -0.2f);
        }
    }
}
