#if UNITY_EDITOR
using System.Collections;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>
    /// Checks for the simulation physics (SimCarPhysics) that caught problems in Muavin Sim: settling, holding on a
    /// slope, body bob under throttle, cornering, head-on crashes and ramp jumps. Runs on its own test ground
    /// beside the Sumo arena (top surface at y = 0).
    /// </summary>
    public class SimCarPhysicsTests
    {
        const string CarPrefabPath = "Assets/_Game/Prefabs/Cars/Car.prefab";
        static readonly Vector3 Origin = new(400f, 0f, 0f);

        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            yield return SceneManager.LoadSceneAsync("SumoArena");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "TestGround";
            ground.transform.position = Origin + Vector3.down * 0.5f;
            ground.transform.localScale = new Vector3(300f, 1f, 300f);
        }

        static CarController SpawnCar(Vector3 position, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            car.GetComponent<CarInput>().enabled = false;
            car.Teleport(position, Quaternion.Euler(0f, yaw, 0f));
            Assert.IsNotNull(car.Sim, "the car prefab drives on the simulation physics");
            return car;
        }

        static IEnumerator Drive(CarController car, float throttle, float steer, float seconds, bool handbrake = false)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
            {
                car.SetInput(throttle, steer, handbrake, false);
                yield return new WaitForFixedUpdate();
            }
        }

        static void AssertFinite(CarController car)
        {
            Vector3 p = car.Body.position, v = car.Body.linearVelocity;
            Assert.IsFalse(float.IsNaN(p.x + p.y + p.z + v.x + v.y + v.z), $"{car.name} has NaN state");
        }

        [UnityTest]
        public IEnumerator Settles_StillAndLevel()
        {
            var car = SpawnCar(Origin + Vector3.up * 0.6f);
            yield return Drive(car, 0f, 0f, 2f);

            Assert.AreEqual(4, car.GroundedWheelCount);
            Assert.Less(Mathf.Abs(car.Body.linearVelocity.y), 0.01f, "vertical speed after 2 s");
            Assert.Less(Vector3.Angle(car.transform.up, Vector3.up), 0.5f, "tilt after 2 s (°)");
        }

        [UnityTest]
        public IEnumerator Slope_BrakedCarHolds()
        {
            // A 20% grade, the car pointing up it with no pedal (the hold brake).
            float angle = Mathf.Atan(0.2f) * Mathf.Rad2Deg;
            var slope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slope.transform.SetPositionAndRotation(Origin + new Vector3(60f, 3f, 0f), Quaternion.Euler(-angle, 0f, 0f));
            slope.transform.localScale = new Vector3(12f, 1f, 40f);
            Vector3 surfaceUp = slope.transform.up;
            Vector3 spawn = slope.transform.position + surfaceUp * 1.1f;

            var car = SpawnCar(spawn);
            car.Teleport(spawn, Quaternion.LookRotation(slope.transform.forward, surfaceUp));
            yield return Drive(car, 0f, 0f, 1.5f);
            Vector3 start = car.Body.position;
            yield return Drive(car, 0f, 0f, 3f);

            Assert.AreEqual(4, car.GroundedWheelCount);
            Assert.Less((car.Body.position - start).magnitude, 0.05f, "creep down a 20% slope in 3 s (m)");
        }

        [UnityTest]
        public IEnumerator Throttle_DoesNotBobTheBody()
        {
            var car = SpawnCar(Origin + new Vector3(-60f, 0.6f, -100f));
            yield return Drive(car, 0f, 0f, 1f);

            float peak = 0f;
            for (int cycle = 0; cycle < 3; cycle++)
            {
                for (int phase = 0; phase < 2; phase++)
                {
                    float throttle = phase == 0 ? 1f : 0f;
                    float seconds = phase == 0 ? 1.2f : 0.8f;
                    for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
                    {
                        car.SetInput(throttle, 0f, false, false);
                        yield return new WaitForFixedUpdate();
                        // The driver's head: centre of mass + 0.4 m forward + 0.7 m up.
                        Vector3 head = car.Body.worldCenterOfMass + car.transform.forward * 0.4f + car.transform.up * 0.7f;
                        peak = Mathf.Max(peak, Mathf.Abs(car.Body.GetPointVelocity(head).y));
                    }
                }
            }
            Debug.Log($"[SimCarPhysicsTests] head bob peak {peak:F3} m/s");
            Assert.Less(peak, 0.05f, "driver's head vertical speed peak (m/s)");
        }

        [UnityTest]
        public IEnumerator Cornering_FollowsTheSteering()
        {
            var car = SpawnCar(Origin + new Vector3(0f, 0.6f, -60f));
            yield return Drive(car, 1f, 0f, 1.5f);

            float yawError = 0f, slipAngle = 0f;
            for (float t = 0f; t < 2f; t += Time.fixedDeltaTime)
            {
                // Hold about 12 m/s with full lock.
                car.SetInput(car.ForwardSpeed < 12f ? 0.6f : 0f, 1f, false, false);
                yield return new WaitForFixedUpdate();
                if (t < 1f) continue;
                float v = car.ForwardSpeed;
                // The path the wheels point along (less the tyres' slip angle at their peak), no tighter than
                // the tyres can hold.
                float path = Mathf.Max(0f, car.Sim.SteerAngle - 7f) * Mathf.Deg2Rad;
                float wanted = Mathf.Min(v * Mathf.Tan(path) / 2.45f, 1.4f * 9.81f / Mathf.Max(1f, v));
                float yaw = car.Body.angularVelocity.y;
                yawError = Mathf.Max(yawError, Mathf.Abs(yaw - wanted) / Mathf.Max(0.1f, Mathf.Abs(wanted)));
                float sideways = Vector3.Dot(car.Body.linearVelocity, car.transform.right);
                slipAngle = Mathf.Max(slipAngle, Mathf.Abs(Mathf.Atan2(sideways, Mathf.Abs(v)) * Mathf.Rad2Deg));
            }
            Debug.Log($"[SimCarPhysicsTests] cornering yaw error {yawError:P0}, body slip {slipAngle:F1}°");
            Assert.Greater(car.Body.angularVelocity.y, 0.3f, "turning right");
            Assert.Less(yawError, 0.3f, "yaw rate near what the steering asks");
            Assert.Less(slipAngle, 10f, "body slip angle (°)");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.9f, "no roll-over");
        }

        [UnityTest]
        public IEnumerator Handbrake_SwingsTheTailOut()
        {
            var car = SpawnCar(Origin + new Vector3(40f, 0.6f, -100f));
            yield return Drive(car, 1f, 0f, 2.5f);
            yield return Drive(car, 0f, 1f, 0.8f, handbrake: true);

            float sideways = Vector3.Dot(car.Body.linearVelocity, car.transform.right);
            float slip = Mathf.Abs(Mathf.Atan2(sideways, Mathf.Abs(car.ForwardSpeed)) * Mathf.Rad2Deg);
            Debug.Log($"[SimCarPhysicsTests] handbrake slip {slip:F1}°");
            Assert.Greater(slip, 8f, "the rear lets go under the handbrake");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.8f, "no roll-over");
        }

        [UnityTest]
        public IEnumerator HeadOnCrash_StaysOnTheGround()
        {
            var a = SpawnCar(Origin + new Vector3(-40f, 0.6f, -20f));
            var b = SpawnCar(Origin + new Vector3(-40f, 0.6f, 20f), 180f);
            yield return Drive(a, 0f, 0f, 0.5f);

            float highest = 0f;
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                bool closing = Mathf.Abs(a.Body.position.z - b.Body.position.z) > 8f;
                // Both at ~15 m/s when they meet.
                a.SetInput(closing && a.ForwardSpeed < 15f ? 1f : 0f, 0f, false, false);
                b.SetInput(closing && b.ForwardSpeed < 15f ? 1f : 0f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                AssertFinite(a);
                AssertFinite(b);
                highest = Mathf.Max(highest, a.Body.position.y, b.Body.position.y);
            }
            Debug.Log($"[SimCarPhysicsTests] head-on highest {highest:F2} m");
            Assert.Less(highest, 2f, "neither car thrown higher than 2 m");
            Assert.That(a.LastHitBy == b || b.LastHitBy == a, "the crash registered as a bump");
        }

        [UnityTest]
        public IEnumerator Ramp_LaunchesTheCar()
        {
            // The Playground's small ramp: 12° and 10 m long.
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.transform.SetPositionAndRotation(Origin + new Vector3(80f, 0.85f, 0f), Quaternion.Euler(-12f, 0f, 0f));
            ramp.transform.localScale = new Vector3(8f, 0.4f, 10f);

            var car = SpawnCar(Origin + new Vector3(80f, 0.6f, -60f));
            float highest = 0f;
            for (float t = 0f; t < 6f; t += Time.fixedDeltaTime)
            {
                car.SetInput(1f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                AssertFinite(car);
                if (car.Body.position.z > Origin.z + 6f) highest = Mathf.Max(highest, car.Body.position.y);
            }
            Debug.Log($"[SimCarPhysicsTests] ramp jump height {highest:F2} m");
            Assert.Greater(highest, 1.5f, "the ramp throws the car into the air");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.5f, "lands on its wheels");
        }
    }
}
#endif
