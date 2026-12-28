using CarParty.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class ChaseTrailTests
    {
        const float FollowTime = 0.075f, Back = 9f; // the Follow view's (ChaseCamera)

        // the camera's own chain: a smoothed focus, moved up by the trail. Returns how far the view is behind the car
        static float Drive(System.Func<float, float> speedAt, float seconds, float back, float dt, out float untreated, out float mostAhead)
        {
            float car = 0f, focus = 0f, velocity = 0f, behind = 0f;
            var trail = new ChaseTrail();
            mostAhead = untreated = 0f;
            for (float t = 0f; t < seconds; t += dt)
            {
                car += speedAt(t) * dt;
                focus = Mathf.SmoothDamp(focus, car, ref velocity, FollowTime, Mathf.Infinity, dt);
                untreated = car - focus;
                behind = untreated - trail.Step(untreated, back, dt);
                mostAhead = Mathf.Max(mostAhead, -behind);
            }
            return behind;
        }

        [Test]
        public void The_camera_falls_behind_only_a_little_however_fast([Values(5.6f, 9f, 16.2f)] float back, [Values(1f / 144f, 1f / 60f, 1f / 30f)] float dt)
        {
            float last = 0f;
            foreach (float speed in new[] { 5f, 16.7f, 27.8f, 45.8f, 60f })
            {
                float behind = Drive(_ => speed, 3f, back, dt, out float untreated, out _);
                Debug.Log($"[ChaseTrail] back {back} m, {speed * 3.6f:0} km/h, {1f / dt:0} fps: {untreated:0.00} m -> {behind:0.00} m");
                Assert.Greater(behind, last, "still slides back with speed");
                Assert.Less(behind, back * 0.07f, "a small share of its distance");
                last = behind;
            }
        }

        [Test]
        public void At_a_dead_stop_it_carries_on_past_the_car_by_less_than_a_metre()
        {
            float end = Drive(t => t < 2f ? 45f : 0f, 3f, Back, 1f / 60f, out _, out float ahead);
            Assert.AreEqual(0f, end, 0.01f);
            Assert.Less(ahead, 1f);
        }

        [Test]
        public void Reversing_brings_it_nearer_by_as_little()
        {
            float behind = Drive(_ => -12f, 3f, Back, 1f / 60f, out _, out _);
            Assert.That(behind, Is.InRange(-0.63f, -0.1f));
        }
    }
}
