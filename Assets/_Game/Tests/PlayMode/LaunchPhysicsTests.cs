#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Cars;
using CarParty.Cameras;
using CarParty.Core;
using NUnit.Framework;
using UnityEditor;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class LaunchPhysicsTests
    {
        static readonly Vector3 Origin = new(500f, 0f, 0f);
        [UnitySetUp]
        public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("SumoArena");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "LaunchTestRoad";
            floor.transform.position = Origin + Vector3.down * .5f;
            floor.transform.localScale = new Vector3(400f, 1f, 500f);
            floor.AddComponent<TireSurface>();
        }
        static CarController Spawn(float x, CarTuning tuning = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            car.GetComponent<CarInput>().enabled = false;
            var driver = car.GetComponent<LocalCarDriver>();
            if (driver) driver.enabled = false;
            car.SetDrivingVersion(DrivingVersion.V1);
            if (tuning != null) car.ApplyTuning(tuning);
            car.Teleport(Origin + new Vector3(x, .6f, -70f), Quaternion.identity);
            return car;
        }
        static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
        }
        static void Input(CarController car, float gas, bool brake = false) => car.SetInput(gas, 0f, false, false, brake);
        static CarTuning Model(string name)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            for (int i = 0; i < library.Count; i++) if (library[i].displayName == name) return library[i].tuning;
            Assert.Fail("Missing model " + name);
            return null;
        }

        static CarDrivetrainState RoundTrip(CarDrivetrainState state)
        {
            using var writer = new FastBufferWriter(128, Allocator.Temp);
            writer.WriteValueSafe(state);
            Assert.LessOrEqual(writer.Length, 48, "bounded feedback payload");
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadValueSafe(out CarDrivetrainState copy);
            Assert.IsTrue(state.Equals(copy), "all wheel and engine fields survive NGO serialization");
            return copy;
        }

        [UnityTest]
        public IEnumerator DriftPresets_KeepArcadeMotorAfterPedalOverlap()
        {
            foreach (var version in new[] { DrivingVersion.V1, DrivingVersion.V2 })
            {
                var car = Spawn(version == DrivingVersion.V1 ? -50f : 50f);
                car.SetDrivingVersion(version);
                car.SetHandling(CarHandling.DriftMode);
                yield return Wait(.8f);
                Input(car, 1f, true);
                yield return Wait(1f);
                Assert.IsFalse(car.Sim.PreparingLaunch);
                Assert.AreEqual(Vector3.zero, car.LaunchMotion.CameraTravel);
                Assert.AreEqual(0f, car.Sim.LaunchBlend);
                Input(car, 1f);
                yield return Wait(.6f);
                Assert.Greater(car.ForwardSpeed, 1f);
                Assert.AreEqual(0f, car.Sim.LaunchBlend);
                Assert.AreEqual(car.Gearbox.Rpm, car.EngineRpm);
            }
        }

        [UnityTest]
        public IEnumerator LaunchMotion_RecoilsOnceAndShowsTheDirectionOfRearSlip()
        {
            var right = Spawn(-30f, Model("Charger"));
            var left = Spawn(30f, Model("Charger"));
            var ordinary = Spawn(60f);
            yield return Wait(.8f);
            Input(left, 1f, true);
            Input(right, 1f, true);
            yield return Wait(1.4f);
            Assert.Greater(right.LaunchMotion.preload, .5f);
            Assert.AreEqual(0f, right.LaunchMotion.kick);
            Assert.AreEqual(0f, right.LaunchMotion.tail, "straight wheelspin is not a sideways slide");

            // Opposite rear velocities at brake release, with identical throttle and steering.
            right.Body.angularVelocity = Vector3.down * 2f;
            left.Body.angularVelocity = Vector3.up * 2f;
            Input(left, 1f); Input(right, 1f); Input(ordinary, 1f);
            float peakRight = 0f, peakLeft = 0f, lastKick = 1f;
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                var cue = right.LaunchMotion;
                if (i == 0)
                {
                    Assert.Greater(cue.kick, .25f);
                    Assert.Less(cue.CameraTravel.z, -.035f, "camera trails clutch take-up");
                    Assert.Less(cue.BodyLean.x, -1f, "body squats visibly");
                    Assert.AreEqual(cue.kick, RoundTrip(CarDrivetrainState.Capture(right)).Launch.kick, .005f);
                }
                Assert.LessOrEqual(cue.kick, lastKick + .001f, "release cannot retrigger on held gas");
                lastKick = cue.kick;
                peakRight = Mathf.Max(peakRight, cue.tail);
                peakLeft = Mathf.Max(peakLeft, -left.LaunchMotion.tail);
                Assert.AreEqual(Vector3.zero, ordinary.LaunchMotion.CameraTravel);
            }
            Assert.Greater(peakRight, .04f, "rear sliding right");
            Assert.Greater(peakLeft, .04f, "rear sliding left");
            yield return Wait(1.9f);
            Assert.AreEqual(Vector3.zero, right.LaunchMotion.CameraTravel);
        }

        [UnityTest]
        public IEnumerator LoadedBodyAndFollowCamera_RespondAtReleaseAndRespectShakeSetting()
        {
            var car = Spawn(0f, Model("Delta Integrale"));
            yield return Wait(.8f);
            var bodyMesh = car.transform.Find("Body");
            Quaternion rest = bodyMesh.localRotation;
            Input(car, 1f, true);
            yield return Wait(1.5f);
            yield return null;
            Assert.Greater(Quaternion.Angle(rest, bodyMesh.localRotation), .4f, "visible mesh loads against brakes");

            var chase = new GameObject("Launch test camera").AddComponent<ChaseCamera>();
            chase.InputBlocked = true;
            chase.Target = car.transform;
            Input(car, 1f);
            yield return new WaitForFixedUpdate();
            Assert.Greater(car.LaunchMotion.kick, .4f);
            string key = GraphicsOptions.Shake.Key;
            bool hadKey = PlayerPrefs.HasKey(key);
            int old = GraphicsOptions.Shake.Index;
            try
            {
                // Same target, mode, tick and CG pose. Only the screen-shake setting differs.
                Vector3 Pose(int shake)
                {
                    PlayerPrefs.SetInt(key, shake);
                    chase.SetMode(CarCameraMode.Follow);
                    chase.SendMessage("LateUpdate");
                    return chase.transform.position;
                }
                Vector3 off = Pose(0);
                Vector3 low = Pose(1) - off;
                Vector3 full = Pose(2) - off;
                float retreat = Vector3.Dot(full, -car.transform.forward);
                Assert.Greater(retreat, .0001f);
                Assert.Less(retreat, .16f * (1f - Mathf.Exp(-Time.deltaTime / .10f)) + .001f,
                    "onset eases in rather than applying full recoil in one frame");
                Assert.That(low.magnitude / full.magnitude, Is.EqualTo(.5f).Within(.05f));
            }
            finally
            {
                if (hadKey) PlayerPrefs.SetInt(key, old); else PlayerPrefs.DeleteKey(key);
                Object.Destroy(chase.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LongHold_LeavesDriveAxleFreeAndReleaseLetsRearSlipSettle()
        {
            string[] names = { "Hatchback", "Charger", "Delta Integrale", "L300" };
            var cars = names.Select((name, i) => Spawn(-90f + 60f * i, Model(name))).ToArray();
            yield return Wait(.8f);
            foreach (var car in cars) Input(car, 1f, true);
            yield return Wait(6f);
            float[] spin = cars.Select(c => c.Wheels.Max(w => w.rollingSpeed) - c.ForwardSpeed).ToArray();
            for (int i = 0; i < cars.Length; i++)
            {
                Debug.Log($"[LongHold] {names[i]} tread excess={spin[i]:F2} m/s, body={cars[i].ForwardSpeed:F2} m/s, rpm={cars[i].EngineRpm:F2}");
                Assert.Less(Mathf.Abs(cars[i].ForwardSpeed), .3f);
                cars[i].SetInput(1f, .65f, false, false);
            }
            float rearRub = 0f;
            for (float t = 0; t < 1.5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (t >= .3f && t < 1f) rearRub += cars[1].Sim.Wheels.Where(w => !w.IsSteerable)
                    .Average(w => Mathf.Abs(w.LateralSlipSpeed)) * Time.fixedDeltaTime;
            }
            Debug.Log($"[LongHold] Charger rear lateral travel (0.3–1s)={rearRub:F3} m");
            Assert.Greater(spin[0], 1f, "high-rev FWD must not accumulate brake pressure until it locks");
            Assert.Greater(spin[1], 1f, "powerful RWD breaks traction");
            Assert.Greater(rearRub, .13f, "spinning rear tyres keep some sideslip through the first turn");
            Assert.Greater(cars[1].Sim.RearLaunchSlip, .1f, "rear grip still recovering at 1.5s on held gas");
            Input(cars[1], 0f);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(0f, cars[1].Sim.RearLaunchSlip, "lifting the throttle restores regular handling");
        }

        [UnityTest]
        public IEnumerator ModerateRevs_CanBeatFullWheelspin()
        {
            var full = Spawn(-30f, Model("Charger"));
            var timed = Spawn(30f, Model("Charger"));
            yield return Wait(.8f);
            Input(full, 1f, true);
            yield return Wait(1.1f);
            Input(timed, 1f, true);
            yield return Wait(.55f);
            float fullSpin = full.BurnoutIntensity, timedSpin = timed.BurnoutIntensity;
            Debug.Log($"[Launch] timing: full rpm={full.EngineRpm:F2} spin={fullSpin:F2}, timed rpm={timed.EngineRpm:F2} spin={timedSpin:F2}");
            Input(full, 1f); Input(timed, 1f);
            yield return Wait(.6f);
            Debug.Log($"[Launch] timing speed: full={full.ForwardSpeed:F3} timed={timed.ForwardSpeed:F3}");
            Assert.Greater(fullSpin, timedSpin + .2f);
            Assert.Greater(timed.ForwardSpeed, full.ForwardSpeed + .1f, "controlled revs beat waiting in smoke");
        }

        [UnityTest]
        public IEnumerator EarlyRelease_AnalogThrottle_AndAirborneTransitions()
        {
            var shortHold = Spawn(-70f);
            var longHold = Spawn(-20f);
            var halfGas = Spawn(30f);
            var air = Spawn(80f);
            yield return Wait(.8f);
            Input(longHold, 1f, true); Input(halfGas, .45f, true);
            air.Teleport(air.Body.position + Vector3.up * 30f, Quaternion.identity);
            Input(air, 1f, true);
            yield return Wait(1f);
            Assert.Less(halfGas.EngineRpm, longHold.EngineRpm - .15f, "analog gas controls prepared RPM");
            Assert.IsFalse(air.Sim.PreparingLaunch, "airborne car cannot brake-load its engine");
            Assert.AreEqual(0f, air.BurnoutIntensity, "no smoke without contact");
            Input(shortHold, 1f, true);
            yield return Wait(.08f);
            Input(shortHold, 1f); Input(longHold, 1f);
            yield return Wait(.35f);
            Assert.Greater(longHold.ForwardSpeed, shortHold.ForwardSpeed + .3f, "early brake release builds less engine momentum");
        }

        [UnityTest]
        public IEnumerator PreparedLaunch_ComparedAcrossModels()
        {
            string[] names = { "Hatchback", "Charger", "Delta Integrale", "L300" };
            var normal = names.Select((name, i) => Spawn(-150 + i * 70, Model(name))).ToArray();
            var prepared = names.Select((name, i) => Spawn(-130 + i * 70, Model(name))).ToArray();
            yield return Wait(.8f);
            var starts = prepared.Select(c => c.Body.position).ToArray();
            foreach (var car in prepared) Input(car, 1f, true);
            yield return Wait(.15f);
            var early = prepared.Select(c => c.EngineRpm).ToArray();
            yield return Wait(1.6f);
            for (int i = 0; i < names.Length; i++)
            {
                Debug.Log($"[Launch] prepare {names[i]}: rpm={prepared[i].EngineRpm:F3}, speed={prepared[i].ForwardSpeed:F3}, creep={(prepared[i].Body.position-starts[i]).magnitude:F3}, spin={prepared[i].BurnoutIntensity:F2}");
                Assert.Greater(prepared[i].EngineRpm, early[i] + .15f, names[i] + " revs build gradually");
                Assert.Less(Mathf.Abs(prepared[i].ForwardSpeed), .3f, names[i] + " brake holds");
                Assert.Less((prepared[i].Body.position - starts[i]).magnitude, .3f, names[i] + " no creeping start");
                Input(normal[i], 1f); Input(prepared[i], 1f);
            }
            yield return Wait(.6f);
            for (int i = 0; i < names.Length; i++)
            {
                Debug.Log($"[Launch] {names[i]} at 0.6s: normal={normal[i].ForwardSpeed:F3}, prepared={prepared[i].ForwardSpeed:F3}");
                Assert.Greater(normal[i].ForwardSpeed, 1f);
                Assert.Greater(prepared[i].ForwardSpeed, 1f);
                if (names[i] == "Delta Integrale")
                    Assert.Greater(prepared[i].ForwardSpeed, normal[i].ForwardSpeed + .25f, "AWD uses the prepared revs on dry road");
            }
        }

        [UnityTest]
        public IEnumerator SurfaceGrip_LimitsAccelerationAndRaisesSlip()
        {
            var dry = Spawn(-60f, new CarTuning { frontDriveShare = 0f, powerScale = 1.8f, launchScale = 1.8f });
            var wet = Spawn(60f, new CarTuning { frontDriveShare = 0f, powerScale = 1.8f, launchScale = 1.8f });
            var ice = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ice.transform.position = Origin + new Vector3(60f, -.45f, 0f);
            ice.transform.localScale = new Vector3(30f, 1f, 400f);
            ice.AddComponent<TireSurface>().grip = .3f;
            yield return Wait(.8f);
            Input(dry, 1f, true); Input(wet, 1f, true);
            yield return Wait(1.5f);
            Input(dry, 1f); Input(wet, 1f);
            float dryRub = 0f, wetRub = 0f;
            for (float t = 0; t < .8f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                dryRub += dry.Wheels.Sum(w => w.slipSpeed);
                wetRub += wet.Wheels.Sum(w => w.slipSpeed);
            }
            Debug.Log($"[Launch] dry={dry.ForwardSpeed:F3} wet={wet.ForwardSpeed:F3} rub dry={dryRub:F1} wet={wetRub:F1}");
            Assert.Greater(dry.ForwardSpeed, wet.ForwardSpeed * 1.3f);
            Assert.Greater(wetRub, dryRub, "more spin is not more acceleration");
        }

        [UnityTest]
        public IEnumerator LiftOffAndReset_DoNotKeepAStoredLaunch()
        {
            var car = Spawn(0f);
            yield return Wait(.8f);
            Input(car, 1f, true);
            yield return Wait(1.5f);
            float revs = car.EngineRpm;
            Vector3 held = car.Body.position;
            Input(car, -1f); // gas released first, brake remains (S)
            yield return Wait(.8f);
            Assert.Less(Mathf.Abs(car.ForwardSpeed), .15f, "brake remains a brake after releasing gas");
            Assert.Less((car.Body.position - held).magnitude, .15f, "no forward or reverse launch");
            Input(car, 0f);
            yield return Wait(2f);
            Assert.Less(car.EngineRpm, revs - .25f, "revs decay without gas");
            Assert.Less(car.ForwardSpeed, .2f);
            car.Teleport(held, Quaternion.identity);
            Assert.AreEqual(SimEngine.Idle, car.EngineRpm, .001f);
            Assert.AreEqual(0f, car.BurnoutIntensity);
            Input(car, 1f, true);
            yield return Wait(.5f);
            car.InputEnabled = false;
            yield return Wait(.1f);
            Assert.AreEqual(SimEngine.Idle, car.EngineRpm, .01f, "input lock clears prepared revs");
            car.InputEnabled = true;
            Input(car, 1f, true);
            yield return Wait(1f);
            car.Simulate = false;
            Assert.AreEqual(SimEngine.Idle, car.Sim.Engine.Rpm, .001f, "ownership clears engine state");
        }

        [UnityTest]
        public IEnumerator DrivenAxlesAndMass_AffectLaunch()
        {
            var fwd = Spawn(-90f, new CarTuning { frontDriveShare = 1f });
            var rwd = Spawn(-30f, new CarTuning { frontDriveShare = 0f });
            var awd = Spawn(30f, new CarTuning { frontDriveShare = .5f });
            var heavy = Spawn(90f, new CarTuning { frontDriveShare = .5f, massScale = 1.8f });
            yield return Wait(.8f);
            foreach (var c in new[] { fwd, rwd, awd, heavy }) Input(c, 1f, true);
            yield return Wait(1.5f);
            Assert.IsTrue(fwd.Wheels.All(w => fwd.IsBurnoutWheel(w) == w.steers));
            Assert.IsTrue(rwd.Wheels.All(w => rwd.IsBurnoutWheel(w) == !w.steers));
            Assert.IsTrue(awd.Wheels.All(awd.IsBurnoutWheel));
            Assert.Less(fwd.Wheels.Where(w => !w.steers).Max(w => Mathf.Abs(w.rollingSpeed)), .2f);
            Assert.Less(rwd.Wheels.Where(w => w.steers).Max(w => Mathf.Abs(w.rollingSpeed)), .2f);
            foreach (var c in new[] { fwd, rwd, awd, heavy }) Input(c, 1f);
            yield return Wait(.7f);
            Assert.Greater(awd.ForwardSpeed, heavy.ForwardSpeed * 1.2f, "same engine moves less mass faster");
        }

        [UnityTest]
        public IEnumerator ProxyFeedback_FollowsOwnerThroughReleaseAndReset()
        {
            var owner = Spawn(-30f, new CarTuning { frontDriveShare = 0f, powerScale = 2f, launchScale = 2f });
            var proxy = Spawn(30f, new CarTuning { frontDriveShare = 0f });
            proxy.Simulate = false;
            yield return Wait(.8f);
            Input(owner, 1f, true);
            for (float t = 0; t < 1.5f; t += Time.fixedDeltaTime)
            {
                proxy.SetProxyDrivetrain(RoundTrip(CarDrivetrainState.Capture(owner)));
                yield return new WaitForFixedUpdate();
            }
            // A delivered snapshot converges even when the owner is bouncing on its limiter.
            var delivered = RoundTrip(CarDrivetrainState.Capture(owner));
            proxy.SetProxyDrivetrain(delivered);
            yield return Wait(.35f);
            Assert.AreEqual(delivered.Rpm, proxy.EngineRpm, .01f);
            Assert.AreEqual(delivered.Launch.preload, proxy.LaunchMotion.preload, .02f);
            for (int i = 0; i < 4; i++)
            {
                var expected = new CarController.Wheel();
                delivered.Wheel(i).Apply(expected, 1f);
                Assert.AreEqual(expected.rollingSpeed, proxy.Wheels[i].rollingSpeed, .15f);
                Assert.AreEqual(expected.slide, proxy.Wheels[i].slide, .02f);
                Assert.AreEqual(expected.grounded, proxy.Wheels[i].grounded);
            }
            Input(owner, 1f);
            for (float t = 0; t < .5f; t += Time.fixedDeltaTime)
            {
                proxy.SetProxyDrivetrain(RoundTrip(CarDrivetrainState.Capture(owner)));
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(owner.EngineRpm, proxy.EngineRpm, .15f);
            Assert.IsTrue(proxy.Body.isKinematic, "feedback cannot drive a proxy");
            owner.Teleport(owner.Body.position, Quaternion.identity);
            Input(owner, 0f);
            proxy.SetProxyDrivetrain(CarDrivetrainState.Capture(owner));
            yield return Wait(.5f);
            Assert.AreEqual(SimEngine.Idle, proxy.EngineRpm, .01f);
            Assert.Less(proxy.BurnoutIntensity, .01f);
        }
    }
}
#endif
