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
        public IEnumerator Boost_ShortTaps_WaitBeforeFillingToo()
        {
            var car = SpawnCar(new Vector3(0f, 1f, 0f));
            yield return Drive(car, 0f, 0f, 0.5f);

            // Tapped a few times, never run dry: every tap starts the wait over and the tank does not fill in between.
            float lowest = 1f;
            for (int tap = 0; tap < 4; tap++)
            {
                for (float t = 0f; t < 0.25f; t += Time.fixedDeltaTime)
                {
                    car.SetInput(0f, 0f, true, true);
                    yield return new WaitForFixedUpdate();
                }
                yield return Drive(car, 0f, 0f, 0.5f);
                Assert.LessOrEqual(car.BoostNormalized, lowest + 0.001f, "no refill between taps");
                lowest = car.BoostNormalized;
            }
            Assert.Less(car.BoostNormalized, 0.6f, "the taps used it up");
            Assert.Greater(car.BoostNormalized, 0f, "some left");
            Assert.Greater(car.BoostEmptyFor, 8f, "the wait counts from the last tap");

            // What is left still boosts while waiting; a reset does not fill it.
            car.SetInput(0f, 0f, true, true);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(car.IsBoosting, "the rest of the tank is usable");
            car.Teleport(new Vector3(0f, 1f, 0f), Quaternion.identity);
            Assert.Less(car.BoostNormalized, 0.6f, "a reset does not fill it");
        }

        [UnityTest]
        public IEnumerator Boost_TheRoomsSettings_NoWaitAndFastRefill()
        {
            var car = SpawnCar(new Vector3(0f, 1f, 0f));
            // The host's settings: no wait once empty, the tank filling twice as fast.
            car.SetBoostRules(1f, 2f, 0f);
            yield return Drive(car, 0f, 0f, 0.5f);
            for (float t = 0f; t < 3f && car.BoostNormalized > 0f; t += Time.fixedDeltaTime)
            {
                car.SetInput(0f, 0f, true, true);
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(0f, car.BoostNormalized, 0.001f, "run dry");
            Assert.AreEqual(0f, car.BoostEmptyFor, "no wait");
            // Still held: it fills, but boosts only once let go.
            car.SetInput(0f, 0f, true, true);
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(car.IsBoosting, "let go first");
            yield return Drive(car, 0f, 0f, 1f);
            // 0.35 of a 2 s tank a second, twice that: about a third back in a second.
            Assert.Greater(car.BoostNormalized, 0.25f, "filling straight away, and fast");

            var rules = new CarParty.Core.MatchRules();
            Assert.AreEqual(10, rules.BoostDelaySeconds, "a room nobody set waits ten seconds");
            Assert.AreEqual(1f, rules.BoostPowerScale);
            rules.SetBoostDelay(0);
            rules.SetBoostPower(175);
            rules.BoostRefill = (byte)CarParty.Core.MatchRules.BoostRefillSpeed.Slow;
            Assert.AreEqual(0, rules.BoostDelaySeconds, "no wait can be set");
            Assert.AreEqual(1.75f, rules.BoostPowerScale, 0.001f);
            Assert.AreEqual(0.5f, rules.BoostRefillScale, 0.001f);
            rules.SetBoostDelay(99);
            Assert.AreEqual(20, rules.BoostDelaySeconds, "twenty seconds at most");
        }

        [UnityTest]
        public IEnumerator Muffle_HoldsTo40_ThenBangsAndOpens()
        {
            var car = SpawnCar(new Vector3(0f, 1f, 0f));
            int bangs = 0;
            car.Backfired += () => bangs++;
            // Two seconds of shut exhaust, and full throttle the whole time.
            car.SetMuffleRules(true, 2f, 20f);
            yield return Drive(car, 0f, 0f, 0.5f);
            float fastest = 0f;
            for (float t = 0f; t < 1.8f; t += Time.fixedDeltaTime)
            {
                car.SetMuffleInput(true);
                car.SetInput(1f, 0f, false, true);
                yield return new WaitForFixedUpdate();
                fastest = Mathf.Max(fastest, Mathf.Abs(car.ForwardSpeed));
                if (t > 0.1f) Assert.IsTrue(car.IsMuffled, "shut while held");
            }
            Assert.LessOrEqual(fastest, CarController.MuffledTopSpeed + 0.6f, "held to 40 km/h");
            Assert.IsFalse(car.IsBoosting, "no boost with the exhaust shut");
            for (float t = 0f; t < 0.6f; t += Time.fixedDeltaTime)
            {
                car.SetMuffleInput(true);
                car.SetInput(0f, 0f, true, false);
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(1, bangs, "held past empty: PATTT, once");
            Assert.IsFalse(car.IsMuffled, "open again, even held");
            car.SetMuffleInput(false);
            yield return new WaitForFixedUpdate();
            Assert.Greater(car.MuffleNormalized, 0f, "let go: filling");
            car.SetMuffleRules(false, 2f, 20f);
            Assert.AreEqual(1f, car.MuffleNormalized, 0.001f, "out of the mode: full and never shut");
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
