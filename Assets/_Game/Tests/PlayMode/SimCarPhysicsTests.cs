#if UNITY_EDITOR
using System.Collections;
using CarParty.Audio;
using CarParty.Cars;
using System.Linq;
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
            // Long enough (z) for two rows of every model (ModelSpot).
            ground.transform.localScale = new Vector3(300f, 1f, 600f);
        }

        /// <summary>Where the every-model tests stand model i: nine to a row 30 m apart, the next row 150 m further back.</summary>
        static Vector3 ModelSpot(int i, float z) => Origin + new Vector3(-120f + i % 9 * 30f, 0.6f, z - i / 9 * 150f);

        static CarController SpawnCar(Vector3 position, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            car.GetComponent<CarInput>().enabled = false;
            car.SetDrivingVersion(DrivingVersion.V1); // Existing tests retain the original handling contract.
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
        public IEnumerator DrivingVersion_LiveSessionSwitchUpdatesExistingAndNewCars()
        {
            try
            {
                var car = SpawnCar(Origin + Vector3.up * 0.6f);
                yield return Drive(car, 1f, 0f, 1f);
                Vector3 position = car.Body.position, velocity = car.Body.linearVelocity;
                CarController.SetSessionDrivingVersion(DrivingVersion.V2);
                Assert.AreEqual(DrivingVersion.V1, car.Sim.Profile.drivingVersion, "free drive stays V1");
                Assert.AreEqual(DrivingVersion.V2, car.SelectedDriftVersion, "choice is remembered for Drift mode");
                Assert.AreEqual(position, car.Body.position, "switch does not respawn the car");
                Assert.AreEqual(velocity, car.Body.linearVelocity, "switch preserves body momentum");
                car.SetHandling(CarHandling.DriftMode);
                Assert.AreEqual(DrivingVersion.V2, car.Sim.Profile.drivingVersion, "mode changes retain the choice");
                var next = SpawnCar(Origin + new Vector3(10f, 0.6f, 0f));
                Assert.AreEqual(DrivingVersion.V1, next.Sim.Profile.drivingVersion, "new normal cars stay V1");
                next.SetHandling(CarHandling.DriftMode);
                Assert.AreEqual(DrivingVersion.V2, next.Sim.Profile.drivingVersion, "new drift cars inherit the session");
                foreach (var handling in new[] { CarHandling.Normal, CarHandling.Agile, CarHandling.Drift })
                {
                    car.SetHandling(handling);
                    Assert.AreEqual(DrivingVersion.V1, car.Sim.Profile.drivingVersion, "leaving Drift restores V1");
                    var expected = SpawnCar(Origin + new Vector3(20f, 0.6f, 0f));
                    expected.SetHandling(handling);
                    Assert.AreEqual(expected.Sim.Profile.power, car.Sim.Profile.power);
                    Assert.AreEqual(expected.Sim.Profile.frontDriveShare, car.Sim.Profile.frontDriveShare);
                    Assert.AreEqual(expected.Sim.Profile.tractionControl, car.Sim.Profile.tractionControl);
                    Object.Destroy(expected.gameObject);
                    car.SetHandling(CarHandling.DriftMode);
                    Assert.AreEqual(DrivingVersion.V2, car.Sim.Profile.drivingVersion, "returning to Drift restores selected V2");
                }
                car.gameObject.SetActive(false);
                CarController.SetSessionDrivingVersion(DrivingVersion.V1);
                Assert.AreEqual(DrivingVersion.V1, next.Sim.Profile.drivingVersion);
                car.gameObject.SetActive(true);
                Assert.AreEqual(DrivingVersion.V1, car.Sim.Profile.drivingVersion, "pooled cars inherit on enable");
                CarController.SetSessionDrivingVersion(null);
                Assert.AreEqual(DrivingVersion.V1, car.DrivingVersion, "clearing returns to the car's saved selection");
            }
            finally { CarController.SetSessionDrivingVersion(null); }
        }

        [UnityTest]
        public IEnumerator V2_DrivesAndSwitchesBackToOriginalProfile()
        {
            var car = SpawnCar(Origin + Vector3.up * 0.6f);
            car.SetHandling(CarHandling.DriftMode);
            var original = car.Sim.Profile.Clone();
            car.SetDrivingVersion(DrivingVersion.V2);
            Assert.AreEqual(DrivingVersion.V2, car.Sim.Profile.drivingVersion);
            Assert.AreEqual(0f, car.Sim.Profile.frontDriveShare);
            Assert.IsFalse(car.Sim.Profile.tractionControl);
            yield return Drive(car, 0f, 0f, 1f);
            yield return Drive(car, 1f, 0f, 3f);
            Assert.Greater(car.ForwardSpeed, 5f);
            yield return Drive(car, 0f, 1f, 0.8f, true);
            float slip = Mathf.Abs(Mathf.Atan2(Vector3.Dot(car.Body.linearVelocity, car.transform.right), car.ForwardSpeed) * Mathf.Rad2Deg);
            Debug.Log($"[DriftV2] handbrake slip {slip:F1}, speed {car.ForwardSpeed:F1}, steer {car.Sim.SteerAngle:F1}");
            Assert.Greater(slip, 8f, "V2 handbrake actually initiates a slide");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.8f, "V2 stays upright");
            yield return Drive(car, 1f, -0.25f, 1f);
            AssertFinite(car);
            Assert.Less(Mathf.Abs(car.Sim.SteerAngle), 65.01f);
            car.SetDrivingVersion(DrivingVersion.V1);
            Assert.AreEqual(original.frontDriveShare, car.Sim.Profile.frontDriveShare);
            Assert.AreEqual(original.driftYawAssist, car.Sim.Profile.driftYawAssist);
            Assert.AreEqual(original.power, car.Sim.Profile.power);
            Assert.AreEqual(original.driftMomentum, car.Sim.Profile.driftMomentum);
            Assert.AreEqual(0f, car.Sim.SteerAngle);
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
                float wanted = Mathf.Min(v * Mathf.Tan(path) / 2.45f, car.Sim.Profile.tireFriction * 9.81f / Mathf.Max(1f, v));
                float yaw = car.Body.angularVelocity.y;
                yawError = Mathf.Max(yawError, Mathf.Abs(yaw - wanted) / Mathf.Max(0.1f, Mathf.Abs(wanted)));
                float sideways = Vector3.Dot(car.Body.linearVelocity, car.transform.right);
                slipAngle = Mathf.Max(slipAngle, Mathf.Abs(Mathf.Atan2(sideways, Mathf.Abs(v)) * Mathf.Rad2Deg));
            }
            Debug.Log($"[SimCarPhysicsTests] cornering yaw error {yawError:P0}, body slip {slipAngle:F1}°, lateral assist {car.Sim.Profile.sidewaysStability:F1}");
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

        // The drift king's setup: kicked out with the handbrake, the slide holds on the throttle (and scores), where the
        // same car in its own setup grips up again; straightened out, the combo is banked.
        [UnityTest]
        public IEnumerator DriftSetup_HoldsAPowerSlide()
        {
            var normal = SpawnCar(Origin + new Vector3(-60f, 0.6f, -110f));
            var drift = SpawnCar(Origin + new Vector3(60f, 0.6f, -110f));
            drift.SetHandling(CarHandling.Drift);
            var run = new CarParty.Modes.DriftRun();
            run.Attach(drift);

            float normalSlip = 0f, driftSlip = 0f, maxSlip = 0f;
            int samples = 0, step = 0;
            var trace = new System.Text.StringBuilder();
            IEnumerator Both(float throttle, float steer, float seconds, bool handbrake, bool measure)
            {
                for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
                {
                    normal.SetInput(throttle, steer, handbrake, false);
                    drift.SetInput(throttle, steer, handbrake, false);
                    yield return new WaitForFixedUpdate();
                    run.Step(drift, Time.fixedDeltaTime, inZone: false, onCourse: true); // the test ground is all course
                    if (step++ % 5 == 0) trace.Append($"{Slip(drift):F0}/{drift.Sim.DriftBlend:F1}/{drift.ForwardSpeed:F0} ");
                    if (!measure) continue;
                    normalSlip += Slip(normal);
                    float s = Slip(drift);
                    driftSlip += s;
                    maxSlip = Mathf.Max(maxSlip, s);
                    samples++;
                }
            }

            yield return Both(1f, 0f, 2.5f, false, false);
            yield return Both(1f, 0.8f, 0.35f, true, false);
            yield return Both(0.9f, 0.35f, 0.3f, false, false);
            yield return Both(0.9f, 0.35f, 1.2f, false, true);
            normalSlip /= samples;
            driftSlip /= samples;
            Debug.Log($"[SimCarPhysicsTests] power slide: drift setup {driftSlip:F1}° (max {maxSlip:F1}°), own setup {normalSlip:F1}°, combo {run.Combo:F0} | slip/blend/speed: {trace}");
            Assert.Greater(driftSlip, 12f, "the drift setup holds the slide on the throttle");
            Assert.Greater(driftSlip, normalSlip + 5f, "more than the car's own setup does");
            Assert.Greater(drift.Sim.DriftBlend, 0.5f, "still loose at the rear");
            Assert.Greater(run.Combo, 0f, "the slide scores");
            Assert.Greater(Vector3.Dot(drift.transform.up, Vector3.up), 0.8f, "no roll-over");

            yield return Both(0.6f, 0f, 2.5f, false, false);
            Assert.Less(Slip(drift), 10f, "straightens up off the steering");
            Assert.Greater(run.Banked, 0f, "and the combo is banked");
            Assert.AreEqual(0f, run.Combo);
            run.Detach();
            AssertFinite(drift);
        }

        // The drift setup out of a slide: the wheel straightened with the throttle still in, the car gathers itself up
        // in about a second - no sliding on, and no tail swinging out the other way.
        [UnityTest]
        public IEnumerator DriftSetup_GathersUpOnTheThrottle()
        {
            var car = SpawnCar(Origin + new Vector3(60f, 0.6f, -110f));
            car.SetHandling(CarHandling.Drift);
            yield return Drive(car, 1f, 0f, 2.5f);
            yield return Drive(car, 1f, 0.8f, 0.35f, handbrake: true);
            yield return Drive(car, 0.9f, 0.35f, 1f);
            float side = Mathf.Sign(SignedSlip(car));
            Assert.Greater(Mathf.Abs(SignedSlip(car)), 10f, "sliding before the wheel straightens");

            float otherWay = 0f;
            var trace = new System.Text.StringBuilder();
            for (float t = 0f; t < 1.2f; t += Time.fixedDeltaTime)
            {
                car.SetInput(0.9f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                float slip = SignedSlip(car);
                otherWay = Mathf.Max(otherWay, -side * slip);
                trace.Append($"{slip:F0} ");
            }
            Debug.Log($"[SimCarPhysicsTests] gathering up on the throttle, slip: {trace}");
            Assert.Less(Mathf.Abs(SignedSlip(car)), 8f, "straight again within a second or so, throttle still in");
            Assert.Less(otherWay, 12f, "the tail does not swing out the other way");
            Assert.Less(Mathf.Abs(car.Body.angularVelocity.y), 1f, "not still turning");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.8f);
            AssertFinite(car);
        }

        static float SignedSlip(CarController car)
        {
            Vector3 v = car.Body.linearVelocity;
            return Mathf.Atan2(Vector3.Dot(v, car.transform.right), Mathf.Abs(car.ForwardSpeed)) * Mathf.Rad2Deg;
        }

        static float Slip(CarController car)
        {
            Vector3 v = car.Body.linearVelocity;
            v.y = 0f;
            Vector3 forward = car.transform.forward;
            forward.y = 0f;
            return v.magnitude > 1f ? Vector3.Angle(forward, v) : 0f;
        }

        [UnityTest]
        public IEnumerator ArcadeInputs_RespondQuicklyAndDriftGripRecovers()
        {
            var car = SpawnCar(Origin + new Vector3(40f, 0.6f, -100f));
            yield return Drive(car, 0f, 0f, 0.5f);
            yield return Drive(car, 1f, 0f, 0.16f);
            Assert.Greater(car.Sim.EasedThrottle, 0.95f, "full drive arrives promptly");
            yield return Drive(car, 1f, 0f, 2f);
            yield return Drive(car, 0f, 1f, 0.5f, handbrake: true);
            Assert.Greater(car.Sim.DriftBlend, 0.9f);
            Assert.IsTrue(car.Sim.Wheels.Where(w => !w.IsSteerable).Any(w => w.CombinedSlip > 1f),
                "rear tyres exceed their grip, rather than just rotating the body");
            yield return Drive(car, 0.5f, -0.3f, 0.2f);
            Assert.That(car.Sim.DriftBlend, Is.InRange(0.1f, 0.9f), "grip returns progressively");
            yield return Drive(car, 0.5f, 0f, 1f);
            Assert.AreEqual(0f, car.Sim.DriftBlend, 0.001f);
            Assert.Less(Mathf.Abs(car.Body.angularVelocity.y), 3f, "drift stays controllable");
            Assert.Greater(Vector3.Dot(car.transform.up, Vector3.up), 0.8f);
            AssertFinite(car);
        }

        [UnityTest]
        public IEnumerator Chassis_NoseRisesOnGasDivesOnBrakesAndRollsOutOfTurn()
        {
            var car = SpawnCar(Origin + new Vector3(-60f, 0.6f, -100f));
            var body = car.transform.Find("Body");
            Assert.IsNotNull(body);
            yield return Drive(car, 0f, 0f, 0.5f);
            yield return Drive(car, 1f, 0f, 0.6f);
            Assert.Less(Mathf.DeltaAngle(0f, body.localEulerAngles.x), -0.3f, "nose rises on acceleration");
            yield return Drive(car, 1f, 0f, 1.2f);
            yield return Drive(car, -1f, 0f, 0.3f);
            Assert.Greater(Mathf.DeltaAngle(0f, body.localEulerAngles.x), 0.3f, "nose dives on braking");
            yield return Drive(car, 1f, 1f, 0.8f);
            Assert.Greater(Mathf.DeltaAngle(0f, body.localEulerAngles.z), 0.3f, "right turn rolls the body left, outward");
            Assert.Less(Vector3.Angle(body.up, car.transform.up), 8f, "visual lean remains bounded");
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

        // Rammed in the side (at town and at full speed): both cars are shoved along the ground, neither hops up off it
        // nor climbs the other's flank.
        [UnityTest]
        public IEnumerator SideRam_NoHop([Values(15f, 25f)] float ramSpeed)
        {
            var victim = SpawnCar(Origin + new Vector3(40f, 0.6f, 20f), 90f);
            var rammer = SpawnCar(Origin + new Vector3(40f, 0.6f, -40f));
            yield return Drive(victim, 0f, 0f, 0.8f);
            float restVictim = victim.Body.position.y, restRammer = rammer.Body.position.y;
            float riseVictim = 0f, riseRammer = 0f, upVictim = 0f;
            bool hit = false;
            for (float t = 0f; t < 5f; t += Time.fixedDeltaTime)
            {
                bool closing = victim.Body.position.z - rammer.Body.position.z > 6f;
                rammer.SetInput(closing && rammer.ForwardSpeed < ramSpeed ? 1f : 0f, 0f, false, closing && rammer.ForwardSpeed < ramSpeed);
                victim.SetInput(0f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                hit |= victim.LastHitBy == rammer;
                if (!hit) continue;
                riseVictim = Mathf.Max(riseVictim, victim.Body.position.y - restVictim);
                riseRammer = Mathf.Max(riseRammer, rammer.Body.position.y - restRammer);
                upVictim = Mathf.Max(upVictim, victim.Body.linearVelocity.y);
            }
            Debug.Log($"[SimCarPhysicsTests] side ram at {ramSpeed} m/s: victim rose {riseVictim:F2} m (up to {upVictim:F2} m/s), rammer {riseRammer:F2} m");
            Assert.IsTrue(hit, "the crash registered");
            Assert.Less(riseVictim, 0.1f, "the car hit is not thrown up off the ground");
            Assert.Less(riseRammer, 0.1f, "nor is the one that hit it");
            AssertFinite(victim);
            AssertFinite(rammer);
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

        // ================= Car models (CarTuning) =================

        static CarController SpawnModel(int model, Vector3 position, float yaw = 0f)
        {
            var car = SpawnCar(position, yaw);
            car.GetComponent<CarVisuals>().SetModel(model);
            car.Teleport(position, Quaternion.Euler(0f, yaw, 0f));
            return car;
        }

        static int ModelIndex(string displayName)
        {
            var library = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath).GetComponent<CarVisuals>().Library;
            for (int i = 0; i < library.Count; i++)
                if (library[i].displayName == displayName) return i;
            Assert.Fail($"no car model {displayName}");
            return -1;
        }

        [UnityTest]
        public IEnumerator EveryModel_SettlesAndCornersWithoutRolling()
        {
            int count = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath).GetComponent<CarVisuals>().Library.Count;
            var cars = Enumerable.Range(0, count)
                .Select(i => SpawnModel(i, ModelSpot(i, -120f))).ToArray();
            for (float t = 0f; t < 2f; t += Time.fixedDeltaTime)
            {
                foreach (var car in cars) car.SetInput(0f, 0f, false, false);
                yield return new WaitForFixedUpdate();
            }
            foreach (var car in cars)
            {
                Assert.AreEqual(4, car.GroundedWheelCount, $"{car.Tuning.summary}: four wheels down");
                Assert.Less(Vector3.Angle(car.transform.up, Vector3.up), 0.5f, $"{car.Tuning.summary}: level at rest");
            }

            // Flat out, then full lock with throttle: the tall heavy ones must not tip over.
            float lowestUp = 1f;
            for (float t = 0f; t < 5f; t += Time.fixedDeltaTime)
            {
                foreach (var car in cars) car.SetInput(1f, t > 2.5f ? 1f : 0f, false, false);
                yield return new WaitForFixedUpdate();
                foreach (var car in cars)
                {
                    AssertFinite(car);
                    lowestUp = Mathf.Min(lowestUp, Vector3.Dot(car.transform.up, Vector3.up));
                }
            }
            Debug.Log($"[SimCarPhysicsTests] models cornering: lowest up·up {lowestUp:F2}");
            Assert.Greater(lowestUp, 0.8f, "no model rolls over in a full-lock turn");
        }

        [UnityTest]
        public IEnumerator Formula_OutacceleratesVan()
        {
            var formula = SpawnModel(ModelIndex("Formula"), Origin + new Vector3(-20f, 0.6f, -120f));
            var van = SpawnModel(ModelIndex("Van"), Origin + new Vector3(20f, 0.6f, -120f));
            Assert.Greater(van.Body.mass, formula.Body.mass * 1.8f, "the van is much heavier");
            yield return Drive(formula, 0f, 0f, 0.5f);
            for (float t = 0f; t < 2.5f; t += Time.fixedDeltaTime)
            {
                formula.SetInput(1f, 0f, false, false);
                van.SetInput(1f, 0f, false, false);
                yield return new WaitForFixedUpdate();
            }
            Debug.Log($"[SimCarPhysicsTests] after 2.5 s: Formula {formula.ForwardSpeed:F1} m/s, Van {van.ForwardSpeed:F1} m/s");
            Assert.Greater(formula.ForwardSpeed, van.ForwardSpeed + 1.5f);
        }

        [UnityTest]
        public IEnumerator HeavyRammer_ShovesHarder()
        {
            // The same ram into a parked Formula, once by a Van and once by another Formula.
            float Shove(CarController victim, Vector3 start) => victim.Body.position.x - start.x;
            int formulaIndex = ModelIndex("Formula"), vanIndex = ModelIndex("Van");
            var lightVictim = SpawnModel(formulaIndex, Origin + new Vector3(-60f, 0.6f, 60f), 0f);
            var heavyRammer = SpawnModel(vanIndex, Origin + new Vector3(-110f, 0.6f, 60f), 90f);
            var otherVictim = SpawnModel(formulaIndex, Origin + new Vector3(-60f, 0.6f, 100f), 0f);
            var lightRammer = SpawnModel(formulaIndex, Origin + new Vector3(-110f, 0.6f, 100f), 90f);
            yield return Drive(lightVictim, 0f, 0f, 0.5f);
            Vector3 startA = lightVictim.Body.position, startB = otherVictim.Body.position;

            // Both rammers brought up to the same speed (the van needs the long run), off the throttle just before contact.
            float RamThrottle(CarController rammer, CarController victim) =>
                rammer.ForwardSpeed < 12f && victim.Body.position.x - rammer.Body.position.x > 6f ? 1f : 0f;
            for (float t = 0f; t < 9f; t += Time.fixedDeltaTime)
            {
                heavyRammer.SetInput(RamThrottle(heavyRammer, lightVictim), 0f, false, false);
                lightRammer.SetInput(RamThrottle(lightRammer, otherVictim), 0f, false, false);
                yield return new WaitForFixedUpdate();
            }
            float byVan = Shove(lightVictim, startA), byFormula = Shove(otherVictim, startB);
            Debug.Log($"[SimCarPhysicsTests] shove: by Van {byVan:F2} m, by Formula {byFormula:F2} m");
            Assert.Greater(byVan, byFormula, "the van shoves the victim further");
        }

        [UnityTest]
        public IEnumerator Damage_DentsWhereHit_AndRepairs()
        {
            var car = SpawnModel(ModelIndex("Sedan"), Origin + new Vector3(0f, 0.6f, 160f));
            yield return Drive(car, 0f, 0f, 0.5f);
            var damage = car.GetComponent<CarDamage>();
            Assert.IsNotNull(damage, "every car gets a damage model");
            var filters = car.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh && f.sharedMesh.name.EndsWith("(dented)")).ToArray();
            Assert.IsNotEmpty(filters, "the body is a dentable copy");
            var bodyFilter = filters.OrderByDescending(f => f.sharedMesh.vertexCount).First();
            var stock = bodyFilter.sharedMesh.vertices;
            var wheel = car.Wheels[0].visual;
            var wheelMesh = wheel ? wheel.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;

            // A hard hit on the left flank.
            var bounds = bodyFilter.GetComponent<Renderer>().bounds;
            Vector3 point = bounds.center - car.transform.right * bounds.extents.x;
            damage.Hit(point, 20f);
            var dented = bodyFilter.sharedMesh.vertices;
            float deepest = 0f, farSide = 0f;
            for (int i = 0; i < stock.Length; i++)
            {
                float moved = Vector3.Distance(bodyFilter.transform.TransformPoint(stock[i]), bodyFilter.transform.TransformPoint(dented[i]));
                bool left = Vector3.Dot(bodyFilter.transform.TransformPoint(stock[i]) - bounds.center, car.transform.right) < 0f;
                if (left) deepest = Mathf.Max(deepest, moved);
                else farSide = Mathf.Max(farSide, moved);
            }
            Debug.Log($"[SimCarPhysicsTests] damage: left flank dented {deepest:F3} m, right flank {farSide:F3} m, amount {damage.Amount:F2}");
            Assert.Greater(deepest, 0.05f, "the hit side is dented");
            Assert.Less(farSide, 0.01f, "the far side is untouched");
            Assert.Greater(damage.Amount, 0f);
            if (wheelMesh) Assert.IsFalse(wheelMesh.name.EndsWith("(dented)"), "wheels are never dented");

            damage.Hit(point, 1f);
            Assert.AreEqual(dented, bodyFilter.sharedMesh.vertices, "a touch below the threshold leaves no mark");

            damage.Repair();
            Assert.AreEqual(stock, bodyFilter.sharedMesh.vertices, "repair restores the stock body");
            Assert.AreEqual(0f, damage.Amount);
        }

        [UnityTest]
        public IEnumerator EngineSound_FollowsTheModel()
        {
            var car = SpawnModel(ModelIndex("Fütüristik"), Origin + new Vector3(0f, 0.6f, 120f));
            yield return null;
            var engine = car.GetComponent<CarAudio>().Engine;
            Assert.AreEqual(EngineSound.Electric, engine.Sound);

            car.GetComponent<CarVisuals>().SetModel(ModelIndex("SUV"));
            yield return null;
            Assert.AreEqual(EngineSound.V8, engine.Sound);
        }

        // ================= Gearbox =================

        [UnityTest]
        public IEnumerator Gearbox_ShiftsUpAndDown_FasterInTheFormula()
        {
            var formula = SpawnModel(ModelIndex("Formula"), Origin + new Vector3(-20f, 0.6f, -130f));
            var van = SpawnModel(ModelIndex("Van"), Origin + new Vector3(20f, 0.6f, -130f));
            yield return Drive(formula, 0f, 0f, 0.5f);

            int formulaTop = 1, vanTop = 1;
            float formulaShifting = 0f, vanShifting = 0f;
            int formulaShifts = 0, vanShifts = 0;
            bool formulaWas = false, vanWas = false;
            float shiftStartRpm = 0f, biggestDrop = 0f;
            for (float t = 0f; t < 6f; t += Time.fixedDeltaTime)
            {
                formula.SetInput(1f, 0f, false, false);
                van.SetInput(1f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                formulaTop = Mathf.Max(formulaTop, formula.Gearbox.Gear);
                vanTop = Mathf.Max(vanTop, van.Gearbox.Gear);
                if (formula.Gearbox.Shifting) formulaShifting += Time.fixedDeltaTime;
                if (van.Gearbox.Shifting) vanShifting += Time.fixedDeltaTime;
                if (formula.Gearbox.Shifting && !formulaWas)
                {
                    formulaShifts++;
                    shiftStartRpm = formula.Gearbox.Rpm;
                }
                if (formula.Gearbox.Shifting && formula.Gearbox.Gear > 1)
                    biggestDrop = Mathf.Max(biggestDrop, shiftStartRpm - formula.Gearbox.Rpm);
                if (van.Gearbox.Shifting && !vanWas) vanShifts++;
                formulaWas = formula.Gearbox.Shifting;
                vanWas = van.Gearbox.Shifting;
            }
            float formulaPerShift = formulaShifting / Mathf.Max(1, formulaShifts);
            float vanPerShift = vanShifting / Mathf.Max(1, vanShifts);
            Debug.Log($"[SimCarPhysicsTests] gearbox: Formula top gear {formulaTop} ({formulaShifts} shifts, {formulaPerShift:F2} s each), " +
                      $"Van top gear {vanTop} ({vanShifts} shifts, {vanPerShift:F2} s each)");
            Assert.GreaterOrEqual(formulaTop, 4, "the Formula works up through its gears");
            Assert.GreaterOrEqual(vanTop, 3, "the van works up through its gears");
            Assert.Greater(biggestDrop, 0.15f, "the revs drop through an upshift");
            Assert.Less(formulaPerShift, vanPerShift, "the Formula shifts quicker than the van");

            // Off the throttle and braking, it comes back down.
            yield return Drive(formula, -1f, 0f, 3f);
            Assert.LessOrEqual(formula.Gearbox.Gear, 2, "shifts down as it slows");
        }

        [UnityTest]
        public IEnumerator Gearbox_ElectricHasNoShifts()
        {
            var car = SpawnModel(ModelIndex("Fütüristik"), Origin + new Vector3(60f, 0.6f, -130f));
            yield return Drive(car, 0f, 0f, 0.5f);
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                car.SetInput(1f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(car.Gearbox.Shifting, "a single-speed motor never shifts");
            }
            Assert.Greater(car.Gearbox.Rpm, 0.5f, "revs rise with speed");
        }

        [UnityTest]
        public IEnumerator BodyLean_VanLeansMoreThanFormula()
        {
            var formula = SpawnModel(ModelIndex("Formula"), Origin + new Vector3(-30f, 0.6f, 40f));
            var van = SpawnModel(ModelIndex("Van"), Origin + new Vector3(30f, 0.6f, 40f));
            yield return Drive(formula, 0f, 0f, 0.5f);

            float formulaLean = 0f, vanLean = 0f;
            for (float t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                // Up to ~11 m/s, then full lock.
                formula.SetInput(formula.ForwardSpeed < 11f ? 0.7f : 0f, t > 2f ? 1f : 0f, false, false);
                van.SetInput(van.ForwardSpeed < 11f ? 0.7f : 0f, t > 2f ? 1f : 0f, false, false);
                yield return new WaitForFixedUpdate();
                if (t < 2.5f) continue;
                formulaLean = Mathf.Max(formulaLean, Vector3.Angle(formula.transform.Find("Body").up, Vector3.up));
                vanLean = Mathf.Max(vanLean, Vector3.Angle(van.transform.Find("Body").up, Vector3.up));
            }
            Debug.Log($"[SimCarPhysicsTests] body lean in a bend: Formula {formulaLean:F1}°, Van {vanLean:F1}°");
            Assert.Greater(vanLean, 3f, "the van leans visibly");
            Assert.Greater(vanLean, formulaLean * 2f, "the van leans much more than the Formula");
            Assert.Greater(Vector3.Dot(van.transform.up, Vector3.up), 0.8f, "the van stays on its wheels");
        }

        // ================= Tyre sound (TireSoundMixer) =================

        static IEnumerator WaitForTireClips()
        {
            for (float t = 0f; t < 10f && !TireAudioSynth.TryGetClips(out _, out _, out _, out _); t += Time.unscaledDeltaTime)
                yield return null;
            Assert.IsTrue(TireAudioSynth.TryGetClips(out _, out _, out _, out _), "tyre loops synthesised");
        }

        [UnityTest]
        public IEnumerator TireLoops_AreSeamless()
        {
            yield return WaitForTireClips();
            TireAudioSynth.TryGetClips(out var scrub, out var squeal, out var skid, out _);
            foreach (var clip in new[] { scrub, squeal, skid })
            {
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                var steps = new float[data.Length - 1];
                for (int i = 1; i < data.Length; i++) steps[i - 1] = Mathf.Abs(data[i] - data[i - 1]);
                System.Array.Sort(steps);
                float p99 = steps[(int)(steps.Length * 0.99f)];
                float seam = Mathf.Abs(data[0] - data[data.Length - 1]);
                Debug.Log($"[SimCarPhysicsTests] {clip.name}: seam {seam:F4}, 99% step {p99:F4}");
                Assert.LessOrEqual(seam, p99, $"{clip.name} loops without a click");
            }
        }

        [UnityTest]
        public IEnumerator TireSound_QuietDrivingStraight_LoudDrifting()
        {
            yield return WaitForTireClips();
            var car = SpawnCar(Origin + new Vector3(-80f, 0.6f, -130f));
            var tires = car.GetComponent<CarAudio>().Tires;
            yield return Drive(car, 0f, 0f, 0.5f);
            yield return Drive(car, 0.5f, 0f, 1.5f);

            float straight = 0f;
            for (float t = 0f; t < 2f; t += Time.fixedDeltaTime)
            {
                car.SetInput(car.ForwardSpeed < 12f ? 0.4f : 0f, 0f, false, false);
                yield return new WaitForFixedUpdate();
                straight = Mathf.Max(straight, tires.ScrubLevel, tires.SquealLevel, tires.SkidLevel);
            }

            float drift = 0f;
            for (float t = 0f; t < 1.5f; t += Time.fixedDeltaTime)
            {
                car.SetInput(0f, 1f, true, false);
                yield return new WaitForFixedUpdate();
                drift = Mathf.Max(drift, tires.SquealLevel, tires.SkidLevel);
            }
            Debug.Log($"[SimCarPhysicsTests] tyre sound: straight {straight:F3}, handbrake drift {drift:F2}");
            Assert.Less(straight, 0.01f, "silent driving straight");
            Assert.Greater(drift, 0.3f, "squeal or skid in a handbrake drift");
        }

        [UnityTest]
        public IEnumerator TireSound_ChirpsOnceOnAHardLaunch()
        {
            yield return WaitForTireClips();
            var car = SpawnCar(Origin + new Vector3(-110f, 0.6f, -130f));
            var tires = car.GetComponent<CarAudio>().Tires;
            yield return Drive(car, 0f, 0f, 1f);
            int before = tires.ChirpCount;
            // Full throttle and boost from a standstill, traction control off: the wheels let go at once.
            car.Sim.Profile.tractionControl = false;
            for (float t = 0f; t < 0.5f; t += Time.fixedDeltaTime)
            {
                car.SetInput(1f, 0f, false, true);
                yield return new WaitForFixedUpdate();
            }
            Debug.Log($"[SimCarPhysicsTests] chirps on a hard launch: {tires.ChirpCount - before}");
            Assert.AreEqual(1, tires.ChirpCount - before, "one chirp, not a burst");
        }

        [UnityTest]
        public IEnumerator EveryModel_WheelsSitOnThePhysicsWheels()
        {
            int count = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath).GetComponent<CarVisuals>().Library.Count;
            var cars = Enumerable.Range(0, count)
                .Select(i => SpawnModel(i, ModelSpot(i, 100f), 30f)).ToArray();
            yield return new WaitForSeconds(2f);

            foreach (var car in cars)
            {
                string name = car.GetComponent<CarVisuals>().Library[car.GetComponent<CarVisuals>().Model].displayName;
                foreach (var wheel in car.Wheels)
                {
                    Vector3 anchor = car.transform.InverseTransformPoint(wheel.anchor.position);
                    Vector3 visual = car.transform.InverseTransformPoint(wheel.visual.position);
                    Assert.AreEqual(anchor.x, visual.x, 0.05f, $"{name} {wheel.visual.name}: across the car");
                    Assert.AreEqual(anchor.z, visual.z, 0.05f, $"{name} {wheel.visual.name}: along the car");
                    float bottom = wheel.visual.GetComponentInChildren<Renderer>().bounds.min.y;
                    Assert.AreEqual(0f, bottom, 0.06f, $"{name} {wheel.visual.name}: tyre on the ground");
                }
            }

            // Pictures to look at (Library/CarPreviews/ingame_<model>.png).
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            var target = new RenderTexture(640, 400, 24);
            camera.targetTexture = target;
            camera.fieldOfView = 30f;
            foreach (var car in cars)
            {
                Vector3 center = car.transform.position + Vector3.up * 0.7f;
                cameraObject.transform.position = center + car.transform.rotation * new Vector3(-6f, 3.5f, 7f);
                cameraObject.transform.LookAt(center);
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{folder}/ingame_{car.GetComponent<CarVisuals>().Model}.png", image.EncodeToPNG());
                Object.Destroy(image);
            }
            camera.targetTexture = null;
            Object.Destroy(target);
            Object.Destroy(cameraObject);
        }
    
        [UnityTest]
        public IEnumerator SportSedan_Pictures()
        {
            // Not a check: the sports sedan (its realistic model) painted, lights on, to Library/CarPreviews/game_*.png.
            var car = SpawnCar(Origin + new Vector3(-60f, 0.6f, 60f), 30f);
            var visuals = car.GetComponent<CarVisuals>();
            int model = Enumerable.Range(0, visuals.Library.Count).First(i => visuals.Library[i].displayName == "Spor Sedan");
            visuals.SetModel(model);
            visuals.SetColor(new Color(0.55f, 0.65f, 0.78f));
            var lights = car.GetComponent<CarLights>();
            if (lights) lights.ApplyState(new CarInputState(0f, 0f, true, false, false, true, CarTurnSignal.Hazards));
            yield return Drive(car, 0f, 0f, 1.2f, handbrake: true);

            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            void Shot(string name, Vector3 offset)
            {
                var t = car.transform;
                cameraObject.transform.position = t.position + t.rotation * offset;
                cameraObject.transform.LookAt(t.position + Vector3.up * 0.6f);
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{folder}/game_{name}.png", image.EncodeToPNG());
                Object.Destroy(image);
            }
            Shot("sedan-sports_front34", new Vector3(-3.6f, 1.6f, 4.6f));
            Shot("sedan-sports_side", new Vector3(-6.5f, 1.1f, 0f));
            Shot("sedan-sports_rear34", new Vector3(3.6f, 1.6f, -4.6f));
            camera.targetTexture = null;
            Object.Destroy(target);
            Object.Destroy(cameraObject);
            Assert.AreEqual(4, car.GroundedWheelCount, "stands on its wheels");
        }
}
}
#endif
