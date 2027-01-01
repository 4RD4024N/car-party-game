using System;
using System.Collections.Generic;
using System.Reflection;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>A library car by its physics alone on a flat plain, no play mode.</summary>
    static class CarBench
    {
        public const float Dt = 0.02f;
        public static readonly Vector3 Origin = new(0f, 4000f, 9000f); // clear of whatever scene is open

        public sealed class Rig : IDisposable
        {
            public readonly GameObject car;
            public readonly SimCarPhysics sim;
            readonly Gearbox gearbox = new();
            readonly float top;
            public readonly Rigidbody body;
            public float time, tilt;
            /// <summary>Forces of the test's own, with the car's in every step.</summary>
            public Action before;

            public Rig(CarModelLibrary.Entry entry, bool planted, Action<SimCarProfile> tweak = null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
                var controller = prefab.GetComponent<CarController>();
                T Field<T>(string name) => (T)typeof(CarController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);

                car = new GameObject("CarBench") { hideFlags = HideFlags.DontSave };
                car.transform.position = Origin + Vector3.up * 0.1f;
                car.transform.localScale = prefab.transform.localScale;
                body = car.AddComponent<Rigidbody>();
                var box = car.AddComponent<BoxCollider>();
                var source = prefab.GetComponent<BoxCollider>();
                box.center = entry.ownChassis ? entry.hullCenter : source.center;
                box.size = entry.ownChassis ? entry.hullSize : source.size;
                var wheels = new List<CarController.Wheel>();
                foreach (var w in Field<CarController.Wheel[]>("wheels"))
                {
                    int i = wheels.Count;
                    var anchor = new GameObject("Anchor" + i).transform;
                    anchor.SetParent(car.transform, false);
                    anchor.localPosition = entry.ownChassis && entry.wheelAnchors.Length > i ? entry.wheelAnchors[i] : w.anchor.localPosition;
                    wheels.Add(new CarController.Wheel { anchor = anchor, steers = w.steers, driven = w.driven });
                }
                var tuning = entry.tuning;
                var profile = tuning.Apply(Field<SimCarProfile>("simProfile"));
                profile.SettleForRoad(planted);
                tweak?.Invoke(profile);
                float radius = entry.ownChassis && entry.wheelRadius > 0f ? entry.wheelRadius : Field<float>("wheelRadius");
                sim = new SimCarPhysics(car.transform, body, wheels, radius, ~0, profile) { MaxSteerAngle = Field<float>("maxSteerAngle") };
                sim.Setup();
                top = Field<float>("topSpeed") * tuning.topSpeedScale;
                gearbox.Configure(tuning.gearCount, tuning.shiftTime, top, tuning.engineSound);
                Physics.SyncTransforms();
                for (int k = 0; k < 60; k++) Step(0f, 0f);
                time = tilt = 0f;
            }

            public float Speed => Vector3.Dot(body.linearVelocity, car.transform.forward);
            public float FlatSpeed => new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
            public float Yaw => Vector3.Dot(body.angularVelocity, Vector3.up);
            public float Heading => car.transform.eulerAngles.y;

            /// <summary>Degrees between where it points and where it goes, + for the nose right of the way.</summary>
            public float SignedSlide
            {
                get
                {
                    Vector3 v = body.linearVelocity, f = car.transform.forward;
                    v.y = f.y = 0f;
                    return v.magnitude < 2f ? 0f : Vector3.SignedAngle(v, f, Vector3.up);
                }
            }

            public float Slide => Mathf.Abs(SignedSlide);

            /// <summary>One step; the sideways pull on the car's way in g.</summary>
            public float Step(float throttle, float steer, bool handbrake = false)
            {
                gearbox.Step(Speed, throttle, Dt, sim.DrivenTread(Speed), sim.SlideAngle > 14f);
                sim.EnginePull = gearbox.Pull;
                sim.EngineRevs = gearbox.Rpm;
                var was = body.linearVelocity;
                sim.Step(throttle, steer, handbrake, top, 10f, Dt, gearbox.DriveFactor, gearTopSpeed: gearbox.CurrentGearTopSpeed);
                before?.Invoke();
                Physics.Simulate(Dt);
                time += Dt;
                tilt = Mathf.Max(tilt, Vector3.Angle(car.transform.up, Vector3.up));
                was.y = 0f;
                var gained = (body.linearVelocity - was) / Dt;
                var side = Vector3.Cross(Vector3.up, was.normalized);
                return Vector3.Dot(gained, side) / 9.81f;
            }

            public void Launch(float speed, float slide = 0f)
            {
                body.linearVelocity = Quaternion.Euler(0f, -slide, 0f) * car.transform.forward * speed;
                sim.Reset();
                sim.StartRolling();
            }

            public void Dispose() => Object.DestroyImmediate(car);
        }

        public static void OnPlain(Action<CarModelLibrary> run)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var mode = Physics.simulationMode;
            var held = new List<Rigidbody>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.hideFlags = HideFlags.DontSave;
            floor.transform.position = Origin + Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(4000f, 1f, 4000f);
            try
            {
                // whatever else is open must not fall while the bench runs
                foreach (var other in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude))
                    if (!other.isKinematic) { other.isKinematic = true; held.Add(other); }
                Physics.simulationMode = SimulationMode.Script;
                run(library);
            }
            finally
            {
                Physics.simulationMode = mode;
                foreach (var other in held) other.isKinematic = false;
                Object.DestroyImmediate(floor);
            }
        }
    }
}
