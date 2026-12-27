using CarParty.Fx;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class SmokeFlowTests
    {
        const float Dt = 1f / 60f;

        static SmokeFlow.Body Car(Vector3 centre, Vector3 velocity, float turn = 0f)
        {
            var rotation = Quaternion.Euler(0f, turn, 0f);
            return new SmokeFlow.Body
            {
                centre = centre, rotation = rotation, velocity = velocity, half = new Vector3(0.95f, 0.6f, 2.2f), drop = 0.4f,
                toLocal = Matrix4x4.TRS(centre, rotation, Vector3.one).inverse,
            };
        }

        [Test]
        public void A_car_driving_through_a_hanging_puff_parts_it([Values(8f, 16f, 28f)] float speed, [Values(-0.6f, 0f, 0.3f, 0.8f)] float x, [Values(0f, 70f)] float turn)
        {
            Vector3 ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward, right = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
            Vector3 puff = right * x + Vector3.up * 0.6f, velocity = Vector3.zero, centre = -ahead * 6f + Vector3.up * 0.7f;
            float deepest = 0f, step = 0f, inside = 0f;
            for (float t = 0f; t < 12f / speed; t += Dt)
            {
                centre += ahead * (speed * Dt);
                var body = Car(centre, ahead * speed, turn);
                Vector3 before = puff;
                velocity *= Mathf.Exp(-2.6f * Dt);
                puff += velocity * Dt;
                SmokeFlow.Deflect(ref puff, ref velocity, 1.6f, 1f, body, Dt);
                step = Mathf.Max(step, (puff - before).magnitude / Dt);
                float d = SmokeFlow.Distance(body.toLocal.MultiplyPoint3x4(puff), body);
                deepest = Mathf.Min(deepest, d);
                if (d < 0f) inside += Dt;
            }
            float along = Vector3.Dot(puff, ahead);
            Debug.Log($"[SmokeFlow] {speed} m/s x {x} turn {turn}: deepest {deepest:0.00} m, inside {inside:0.00} s, fastest {step:0.0} m/s, carried {along:0.0} m, ends {puff - centre}");
            Assert.Greater(deepest, -0.35f, "went through the car");
            Assert.Less(step, speed * 1.5f + 5f, "jumped");
            Assert.Less(along, 4f, "ploughed along by the nose");
        }

        [Test]
        public void Smoke_rising_under_a_standing_car_comes_out_round_it()
        {
            var body = Car(Vector3.up * 0.7f, Vector3.zero);
            Vector3 puff = new(0.7f, 0.25f, -1.3f), velocity = Vector3.up;
            for (float t = 0f; t < 1f; t += Dt)
            {
                puff += velocity * Dt;
                SmokeFlow.Deflect(ref puff, ref velocity, 1.6f, 1f, body, Dt);
            }
            Assert.Greater(SmokeFlow.Distance(body.toLocal.MultiplyPoint3x4(puff), body), 0.2f);
        }

        [Test]
        public void Smoke_out_of_reach_is_left_alone()
        {
            var body = Car(Vector3.up * 0.7f, Vector3.forward * 20f);
            Vector3 puff = new(4f, 0.6f, 0f), velocity = Vector3.up, was = puff;
            Assert.IsFalse(SmokeFlow.Deflect(ref puff, ref velocity, 1.6f, 1f, body, Dt));
            Assert.AreEqual(was, puff);
        }
    }
}
