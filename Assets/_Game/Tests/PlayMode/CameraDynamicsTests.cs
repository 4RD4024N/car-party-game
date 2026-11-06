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

        [Test]
        public void DrivingFeedback_TopSpeedSwayStartsNearCarTopSpeedAndClearsInReverse()
        {
            var motion = new DrivingCameraMotion();
            const float carTopSpeed = 24f;
            motion.Reset(Vector3.zero, Quaternion.identity, carTopSpeed);
            Assert.AreEqual(Vector3.zero, motion.SwayOffset(1f));
            Assert.AreEqual(Vector3.zero, motion.SwayAngles(1f));

            // Below 68% of top speed (~16.3 m/s), top-speed sway remains silent.
            for (int i = 0; i < 60; i++)
                motion.Step(Vector3.forward * 14f, Quaternion.identity, 1f, false, 1f / 60f, carTopSpeed);
            Assert.AreEqual(0f, motion.TopSpeedRatio, 0.001f);
            Assert.AreEqual(Vector3.zero, motion.SwayOffset(1.5f));

            // Near top speed (~23.5 m/s), subtle sway engages smoothly and stays bounded.
            for (int i = 0; i < 90; i++)
                motion.Step(Vector3.forward * 23.5f, Quaternion.identity, 1f, false, 1f / 60f, carTopSpeed);
            Assert.Greater(motion.TopSpeedRatio, 0.8f);
            bool swayed = false, rolled = false;
            for (int i = 0; i < 60; i++)
            {
                Vector3 sway = motion.SwayOffset(i / 30f);
                Vector3 angles = motion.SwayAngles(i / 30f);
                swayed |= sway.sqrMagnitude > 0.00001f;
                rolled |= angles.sqrMagnitude > 0.0001f;
                Assert.LessOrEqual(Mathf.Abs(sway.x), motion.highSpeedSway * 1.05f);
                Assert.LessOrEqual(Mathf.Abs(angles.z), motion.highSpeedSwayRoll * 1.05f);
            }
            Assert.IsTrue(swayed);
            Assert.IsTrue(rolled);
        }

        [Test]
        public void LaunchFeedback_PreloadAndWheelspinProduceCameraSway()
        {
            var cue = new CarParty.Cars.LaunchFeedback { preload = 0.85f, kick = 0f, tail = 0f };
            bool movedPreload = false;
            for (int i = 0; i < 30; i++)
            {
                float t = i * 0.03f;
                Vector3 pos = cue.CameraSwayOffset(t);
                Vector3 rot = cue.CameraSwayAngles(t);
                Assert.AreEqual(0f, pos.z, 0.0001f, "longitudinal recoil stays governed by CameraTravel");
                movedPreload |= pos.sqrMagnitude > 0.000001f && rot.sqrMagnitude > 0.0001f;
            }
            Assert.IsTrue(movedPreload, "W+S burnout preload vibrates and rocks the camera");

            var launchCue = new CarParty.Cars.LaunchFeedback { preload = 0f, kick = 0.7f, tail = 0.5f };
            Assert.Greater(launchCue.CameraSwayOffset(0.27f).sqrMagnitude, 0.000001f);
            Assert.Greater(launchCue.CameraSwayAngles(0.27f).sqrMagnitude, 0.0001f);

            // Sustained wheelspin keeps minimal sway alive even after initial clutch kick decays.
            var postKickCue = new CarParty.Cars.LaunchFeedback { preload = 0f, kick = 0f, tail = 0f };
            Assert.Greater(postKickCue.CameraSwayOffset(0.55f, 0.6f).sqrMagnitude, 0.000001f);
            Assert.Less(postKickCue.CameraSwayOffset(0.55f, 0.6f).magnitude, 0.025f, "launch sway remains minimal");
        }

#if UNITY_EDITOR
        [Test]
        public void ChaseAndSharedCameras_CloseModeHoodAnchorsAndOverviewSnapWorkAcrossVehicles()
        {
            CollectionAssert.AreEqual(
                new[] { CarCameraMode.Hood, CarCameraMode.Close, CarCameraMode.Follow, CarCameraMode.Far, CarCameraMode.Overview },
                (CarCameraMode[])System.Enum.GetValues(typeof(CarCameraMode)),
                "camera modes are ordered from closest to farthest without Fixed");

            var library = UnityEditor.AssetDatabase.LoadAssetAtPath<CarParty.Cars.CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            Assert.IsNotNull(library);

            int sedanIndex = -1, truckIndex = -1;
            for (int i = 0; i < library.Count; i++)
            {
                Assert.Greater(library[i].hoodCamera.y, 0.4f, library[i].displayName + " has valid hoodCamera height");
                Assert.Greater(library[i].hoodCamera.z, 0.5f, library[i].displayName + " has valid hoodCamera forward offset");
                if (library[i].displayName == "Sedan") sedanIndex = i;
                if (library[i].displayName == "Tır") truckIndex = i;
            }
            Assert.GreaterOrEqual(sedanIndex, 0);
            Assert.GreaterOrEqual(truckIndex, 0);
            Assert.Greater(library[truckIndex].hoodCamera.y, library[sedanIndex].hoodCamera.y + 0.8f, "semi-truck hood camera sits at cab height");
            Assert.Greater(library[truckIndex].hoodCamera.z, library[sedanIndex].hoodCamera.z + 1.2f, "semi-truck hood camera sits in front of cab windshield");

            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var carObj = Object.Instantiate(prefab, new Vector3(120f, 2f, -85f), Quaternion.Euler(0f, 35f, 0f));
            var camObj = new GameObject("CameraModeTest");
            var chase = camObj.AddComponent<ChaseCamera>();
            var shared = camObj.AddComponent<SharedCamera>();
            try
            {
                var car = carObj.GetComponent<CarParty.Cars.CarController>();
                var visuals = carObj.GetComponent<CarParty.Cars.CarVisuals>();
                chase.InputBlocked = true;
                chase.Target = car.transform;

                chase.SetMode(CarCameraMode.Follow);
                chase.CompleteTransition();
                Vector3 followPos = camObj.transform.position;
                float followDist = Vector3.Distance(followPos, chase.LastFocus);

                // Switching modes starts a smooth transition instead of snapping in a single frame.
                chase.SetMode(CarCameraMode.Close);
                Assert.IsTrue(chase.IsTransitioning, "switching camera modes begins a smooth transition");
                Assert.AreEqual(followDist, Vector3.Distance(camObj.transform.position, chase.LastFocus), 0.25f, "starts from previous camera pose");
                chase.StepTransition(0.21f);
                float midDist = Vector3.Distance(camObj.transform.position, chase.LastFocus);
                chase.CompleteTransition();
                float closeDist = Vector3.Distance(camObj.transform.position, chase.LastFocus);
                Assert.That(midDist, Is.InRange(closeDist + 0.05f, followDist - 0.05f), "transition smoothly interpolates between modes");

                chase.SetMode(CarCameraMode.Far);
                chase.CompleteTransition();
                float farDist = Vector3.Distance(camObj.transform.position, chase.LastFocus);
                Assert.Less(closeDist, followDist * 0.75f, "Close mode sits tighter than Follow");
                Assert.Greater(farDist, followDist * 1.5f, "Far mode sits further than Follow");

                visuals.SetModel(truckIndex);
                Assert.IsNotNull(car.HoodCameraAnchor, "HoodCamera anchor bound on vehicle body");
                chase.SetMode(CarCameraMode.Hood);
                chase.CompleteTransition();
                Assert.Less(Vector3.Distance(camObj.transform.position, car.HoodCameraAnchor.position), 0.15f, "Hood mode snaps to vehicle's HoodCamera anchor");

                // Switching to Overview should target the followed car and transition smoothly into it.
                chase.SetMode(CarCameraMode.Overview);
                chase.CompleteTransition();
                shared.StepView();
                Vector3 toCar = car.transform.position - camObj.transform.position;
                Assert.Less(toCar.magnitude, 60f, "Overview camera snaps onto the active car instead of (0,0,0)");
                Assert.Greater(Vector3.Dot(camObj.transform.forward, toCar.normalized), 0.9f, "Overview camera looks directly at the active car");
            }
            finally
            {
                Object.DestroyImmediate(camObj);
                Object.DestroyImmediate(carObj);
            }
        }
#endif
    }
}
