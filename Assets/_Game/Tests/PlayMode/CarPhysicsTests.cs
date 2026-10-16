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
    /// <summary>Smoke tests for the arcade car on the Sumo arena platform (top surface at y = 0).</summary>
    public class CarPhysicsTests
    {
        const string CarPrefabPath = "Assets/_Game/Prefabs/Cars/Car.prefab";

        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            yield return SceneManager.LoadSceneAsync("SumoArena");
        }

        static CarController SpawnCar(Vector3 position, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            // The tests drive the car directly, so stop the player input bridge from overwriting it.
            car.GetComponent<CarInput>().enabled = false;
            car.Teleport(position, Quaternion.Euler(0f, yaw, 0f));
            return car;
        }

        static IEnumerator Drive(CarController car, float throttle, float steer, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
            {
                car.SetInput(throttle, steer, false, false);
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator Car_SettlesOnFourWheels()
        {
            var car = SpawnCar(new Vector3(0f, 1f, 0f));
            yield return Drive(car, 0f, 0f, 2f);

            Assert.AreEqual(4, car.GroundedWheelCount, "all wheels should touch the ground");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.99f, "car should be level");
            Assert.Less(car.Body.linearVelocity.magnitude, 0.2f, "car should come to rest");
            Assert.That(car.transform.position.y, Is.InRange(-0.3f, 0.3f), "body height above platform");
        }

        [UnityTest]
        public IEnumerator Car_AcceleratesForward()
        {
            var car = SpawnCar(new Vector3(0f, 0.6f, -12f));
            yield return Drive(car, 0f, 0f, 0.5f);
            yield return Drive(car, 1f, 0f, 1.5f);

            // About 0.7 g off the line through the tyres, less the first gear change.
            Assert.Greater(car.ForwardSpeed, 7f);
            Assert.AreEqual(4, car.GroundedWheelCount);
        }

        [UnityTest]
        public IEnumerator Car_TurnsWhenSteering()
        {
            var car = SpawnCar(new Vector3(0f, 0.6f, -8f));
            yield return Drive(car, 0f, 0f, 0.5f);
            yield return Drive(car, 1f, 1f, 1.5f);

            float yaw = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y);
            Assert.Greater(yaw, 30f, "steering right should yaw the car clockwise");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.8f, "car should not roll over");
        }

        [UnityTest]
        public IEnumerator Boost_RunDry_WaitsBeforeFillingAgain()
        {
            var car = SpawnCar(new Vector3(0f, 1f, 0f));
            yield return Drive(car, 0f, 0f, 0.5f);
            Assert.AreEqual(1f, car.BoostNormalized, 0.01f, "a full tank");

            // Held down past empty: no endless trickle, and the tank waits ten seconds.
            for (float t = 0f; t < 3.5f; t += Time.fixedDeltaTime)
            {
                car.SetInput(0f, 0f, true, true);
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(0f, car.BoostNormalized, 0.001f, "run dry and still empty while held");
            Assert.IsFalse(car.IsBoosting);
            Assert.Greater(car.BoostEmptyFor, 8f, "waits about ten seconds");

            // Let go: still waiting; a reset is no way round it; a new round is.
            yield return Drive(car, 0f, 0f, 1f);
            Assert.AreEqual(0f, car.BoostNormalized, 0.001f, "still empty after letting go");
            car.Teleport(new Vector3(0f, 1f, 0f), Quaternion.identity);
            Assert.AreEqual(0f, car.BoostNormalized, 0.001f, "a reset does not fill it");
            car.Teleport(new Vector3(0f, 1f, 0f), Quaternion.identity, freshStart: true);
            Assert.AreEqual(1f, car.BoostNormalized, 0.01f, "a new round does");
            Assert.AreEqual(0f, car.BoostEmptyFor);
        }

        [UnityTest]
        public IEnumerator Ramming_PushesTheVictim()
        {
            var victim = SpawnCar(new Vector3(0f, 0.6f, 0f), 90f);
            var rammer = SpawnCar(new Vector3(0f, 0.6f, -14f));
            yield return Drive(victim, 0f, 0f, 0.5f);

            Vector3 start = victim.transform.position;
            for (float t = 0f; t < 2.5f; t += Time.fixedDeltaTime)
            {
                rammer.SetInput(1f, 0f, false, true);
                yield return new WaitForFixedUpdate();
            }

            Assert.AreSame(rammer, victim.LastHitBy, "victim should register the hit");
            Assert.Greater(victim.transform.position.z - start.z, 3f, "victim should be shoved forward");
        }
    }
}
#endif
