using System;
using System.Collections.Generic;
using System.Reflection;
using CarParty.Cars;
using CarParty.Fx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>Gas and brake held together in the drift setup: the car stands and burns its rear tyres, and pulls away once the brake is let go.</summary>
    public class DriftBurnoutTests
    {
        const float Dt = 0.02f;

        sealed class Rig : IDisposable
        {
            readonly GameObject car;
            readonly SimCarPhysics sim;
            readonly Gearbox gearbox = new();
            readonly float top;
            readonly float[] heat = new float[4];
            public readonly Rigidbody body;
            public float Speed => Vector3.Dot(body.linearVelocity, car.transform.forward);
            public Transform At => car.transform;
            public bool Preparing => sim.PreparingLaunch;
            /// <summary>The hardest working rear tyre: m/s it rubs, and what it leaves on the road.</summary>
            public float Rub { get; private set; }
            public TyreTrace Trace { get; private set; }
            /// <summary>What rocks the body and the camera over the burnout.</summary>
            public LaunchFeedback Launch { get; private set; }

            public Rig(CarModelLibrary.Entry entry, Vector3 place, DrivingVersion version)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
                var controller = prefab.GetComponent<CarController>();
                T Field<T>(string name) => (T)typeof(CarController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
                car = new GameObject("DriftBurnoutCar") { hideFlags = HideFlags.DontSave };
                car.transform.position = place + Vector3.up * 0.1f;
                car.transform.localScale = prefab.transform.localScale;
                body = car.AddComponent<Rigidbody>();
                var box = car.AddComponent<BoxCollider>();
                var source = prefab.GetComponent<BoxCollider>();
                box.center = entry.ownChassis ? entry.hullCenter : source.center;
                box.size = entry.ownChassis ? entry.hullSize : source.size;
                box.sharedMaterial = source.sharedMaterial;
                var wheels = new List<CarController.Wheel>();
                foreach (var w in Field<CarController.Wheel[]>("wheels"))
                {
                    int i = wheels.Count;
                    var anchor = new GameObject("Anchor" + i).transform;
                    anchor.SetParent(car.transform, false);
                    anchor.localPosition = entry.ownChassis && entry.wheelAnchors.Length > i ? entry.wheelAnchors[i] : w.anchor.localPosition;
                    wheels.Add(new CarController.Wheel { anchor = anchor, steers = w.steers, driven = w.driven });
                }
                // what CarController.ConfigureSim changes for drifting, as far as it matters to a standing car
                var profile = entry.tuning.Apply(Field<SimCarProfile>("simProfile"), character: false);
                profile.rearDriveTraction = 1f;
                profile.burnoutGear = SimCarProfile.DriftBurnoutGear;
                profile.tractionControl = profile.stabilityControl = false;
                profile.drivingVersion = version;
                profile.driftV2 = Field<DriftV2Settings>("driftV2");
                if (version == DrivingVersion.V2) profile.frontDriveShare = 0f;
                else
                {
                    profile.frontDriveShare = Mathf.Min(profile.frontDriveShare, 0.15f);
                    profile.lsdLock = Mathf.Max(profile.lsdLock, 0.85f);
                    profile.power *= 1.3f;
                    profile.maxDrivePerKg *= 1.15f;
                    profile.steeredWheelGrip *= 1.15f;
                    profile.highSpeedRearGrip *= 0.4f;
                    profile.throttleOversteer = Mathf.Max(profile.throttleOversteer, 0.35f);
                    profile.driftYawAssist = Mathf.Max(profile.driftYawAssist, 6f);
                    profile.driftMomentum = 7f;
                    profile.driftCarve = 4f;
                }
                float radius = entry.ownChassis && entry.wheelRadius > 0f ? entry.wheelRadius : Field<float>("wheelRadius");
                sim = new SimCarPhysics(car.transform, body, wheels, radius, ~0, profile) { MaxSteerAngle = Field<float>("maxSteerAngle") * 1.4f };
                sim.Setup();
                top = Field<float>("topSpeed") * entry.tuning.topSpeedScale;
                gearbox.Configure(entry.tuning.gearCount, entry.tuning.shiftTime, top, entry.tuning.engineSound);
                Physics.SyncTransforms();
                for (int k = 0; k < 40; k++) Step(0f, 0f, false);
            }

            public void Step(float throttle, float steer, bool brake)
            {
                gearbox.Step(Speed, throttle, Dt, sim.DrivenTread(Speed), sim.SlideAngle > 14f);
                sim.EnginePull = gearbox.Pull;
                sim.EngineRevs = gearbox.Rpm;
                sim.Step(throttle, steer, false, top, 10f, Dt, gearbox.DriveFactor, serviceBrake: brake, gearTopSpeed: gearbox.CurrentGearTopSpeed);
                Launch = LaunchFeedback.Step(Launch, sim, Dt);
                Physics.Simulate(Dt);
                Rub = -1f;
                float sideways = Mathf.Abs(Vector3.Dot(car.transform.right, body.linearVelocity));
                for (int i = 0; i < sim.Wheels.Count; i++)
                {
                    var from = sim.Wheels[i];
                    var wheel = from.Source;
                    wheel.grounded = from.IsGrounded;
                    wheel.slide = from.Slide;
                    wheel.slipSpeed = from.SlipSpeed;
                    wheel.rub = from.IsGrounded ? TyreHeat.Rub(from.CombinedSlip, from.SlipSpeed, from.LoadShare) : 0f;
                    wheel.heat = heat[i] = TyreHeat.Step(heat[i], wheel.rub, Dt);
                    if (wheel.steers || wheel.rub <= Rub) continue;
                    Rub = wheel.rub;
                    Trace = TyreTrace.Of(wheel, true, true, true, sideways, false);
                }
            }

            public void Dispose() => Object.DestroyImmediate(car);
        }

        static void OnAsphalt(Action<CarModelLibrary, Vector3> run)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var mode = Physics.simulationMode;
            var held = new List<Rigidbody>();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.hideFlags = HideFlags.DontSave;
            ground.transform.position = new Vector3(7000f, 299f, 0f);
            ground.transform.localScale = new Vector3(900f, 2f, 900f);
            try
            {
                foreach (var other in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude))
                    if (!other.isKinematic) { other.isKinematic = true; held.Add(other); }
                Physics.simulationMode = SimulationMode.Script;
                Physics.SyncTransforms();
                run(library, new Vector3(7000f, 300f, 0f));
            }
            finally
            {
                Physics.simulationMode = mode;
                foreach (var other in held) other.isKinematic = false;
                Object.DestroyImmediate(ground);
            }
        }

        [Test]
        public void GasAndBrakeTogether_BurnTheTyresOnTheSpot([Values("Mk5", "992", "S13", "L300", "Poyraz")] string name,
            [Values(DrivingVersion.V1, DrivingVersion.V2)] DrivingVersion version) => OnAsphalt((library, place) =>
        {
            CarModelLibrary.Entry entry = null;
            for (int i = 0; i < library.Count && entry == null; i++)
                if (library[i].displayName == name) entry = library[i];
            Assert.IsNotNull(entry, name);
            using var rig = new Rig(entry, place, version);
            var from = rig.At.position;
            for (int s = 0; s < 100; s++) rig.Step(1f, 0f, true);
            Assert.IsTrue(rig.Trace.marking && rig.Trace.intensity > 0.5f, $"rubs {rig.Rub:0.0} m/s, smokes {rig.Trace.intensity:0.00}");
            Assert.Less(Vector3.Distance(from, rig.At.position), 1.5f, "stands on its brakes");
            Assert.Greater(rig.Launch.preload, 0.5f, "shakes as on the road");
            for (int s = 0; s < 75; s++) rig.Step(1f, 0f, false);
            Assert.Greater(rig.Speed, 5f, "pulls away with the brake let go");
        });
    }
}
