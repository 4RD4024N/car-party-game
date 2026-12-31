using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using CarParty.Cars;
using CarParty.Modes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Real cars round a loop by their physics alone, no play mode: at speed it presses a car down with ten times its weight, and yet the car has to
    /// stand on its springs, off the road, and come out about as fast as it went in, on the line, along the rail and with the wheel let go.
    /// </summary>
    public class StuntLoopTests
    {
        const float Dt = 0.02f;
        static readonly Vector3 Start = new(6900f, 300f, -500f);
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        sealed class Rig : IDisposable
        {
            readonly GameObject car;
            readonly SimCarPhysics sim;
            readonly Gearbox gearbox = new();
            readonly float top, grip, minSpeed;
            Mesh hull;
            public readonly Rigidbody body;
            bool onStunt;
            /// <summary>The body or a bump stop was on the road in the last step.</summary>
            public bool OnRoad { get; private set; }
            public float Speed => Vector3.Dot(body.linearVelocity, car.transform.forward);
            public Transform At => car.transform;

            public Rig(CarModelLibrary.Entry entry, Vector3 place, Quaternion facing, float speed)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
                var controller = prefab.GetComponent<CarController>();
                T Field<T>(string name) => (T)typeof(CarController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
                car = new GameObject("StuntLoopCar") { hideFlags = HideFlags.DontSave };
                car.transform.SetPositionAndRotation(place + facing * Vector3.up * 0.1f, facing);
                car.transform.localScale = prefab.transform.localScale;
                body = car.AddComponent<Rigidbody>();
                var box = car.AddComponent<BoxCollider>();
                var source = prefab.GetComponent<BoxCollider>();
                box.center = entry.ownChassis ? entry.hullCenter : source.center;
                box.size = entry.ownChassis ? entry.hullSize : source.size;
                box.sharedMaterial = source.sharedMaterial;
                var wheels = new List<CarController.Wheel>();
                int i = 0;
                foreach (var w in Field<CarController.Wheel[]>("wheels"))
                {
                    var anchor = new GameObject("Anchor" + i).transform;
                    anchor.SetParent(car.transform, false);
                    anchor.localPosition = entry.ownChassis && entry.wheelAnchors.Length > i ? entry.wheelAnchors[i] : w.anchor.localPosition;
                    wheels.Add(new CarController.Wheel { anchor = anchor, steers = w.steers, driven = w.driven });
                    i++;
                }
                var tuning = entry.tuning;
                var profile = tuning.Apply(Field<SimCarProfile>("simProfile"));
                // as CarController.ConfigureSim has it on the road
                if (profile.frontDriveShare < .35f) profile.frontDriveShare = 0f;
                else if (profile.frontDriveShare > .65f) profile.frontDriveShare = 1f;
                if (profile.frontDriveShare <= 0f) profile.sidewaysStability += profile.rearDriveStability;
                float radius = entry.ownChassis && entry.wheelRadius > 0f ? entry.wheelRadius : Field<float>("wheelRadius");
                sim = new SimCarPhysics(car.transform, body, wheels, radius, ~0, profile) { MaxSteerAngle = Field<float>("maxSteerAngle") };
                if (entry.hullOutline != null && entry.hullOutline.Length >= 4)
                {
                    float bottom = box.center.y - box.size.y * 0.5f;
                    var pts = new Vector3[entry.hullOutline.Length];
                    for (int p = 0; p < pts.Length; p++) pts[p] = new Vector3(entry.hullOutline[p].x, Mathf.Max(entry.hullOutline[p].y, bottom), entry.hullOutline[p].z);
                    hull = new Mesh { vertices = pts };
                    var tr = new int[(pts.Length - 2) * 3];
                    for (int p = 0; p < pts.Length - 2; p++) { tr[p * 3 + 1] = p + 1; tr[p * 3 + 2] = p + 2; }
                    hull.triangles = tr;
                    var shape = new GameObject("HullShape");
                    shape.transform.SetParent(car.transform, false);
                    var outline = shape.AddComponent<MeshCollider>();
                    outline.convex = true;
                    outline.sharedMesh = hull;
                }
                sim.Setup();
                foreach (var c in car.GetComponentsInChildren<Collider>()) c.providesContacts = true;
                Physics.ContactEvent += OnContacts;
                top = Field<float>("topSpeed") * tuning.topSpeedScale;
                grip = Field<float>("stuntGrip");
                minSpeed = Field<float>("stuntMinSpeed");
                gearbox.Configure(tuning.gearCount, tuning.shiftTime, top, tuning.engineSound);
                Physics.SyncTransforms();
                for (int k = 0; k < 40; k++) Step(0f, 0f);
                body.linearVelocity = car.transform.forward * speed;
                sim.Reset();
                sim.StartRolling();
            }

            public void Step(float throttle, float steer)
            {
                var pull = StuntPull();
                gearbox.Step(Speed, throttle, Dt, sim.DrivenTread(Speed), sim.SlideAngle > 14f);
                sim.EnginePull = gearbox.Pull;
                sim.EngineRevs = gearbox.Rpm;
                OnRoad = false;
                sim.Step(throttle, steer, false, top, 10f, Dt, gearbox.DriveFactor, 0f, pull, onStunt, gearTopSpeed: gearbox.CurrentGearTopSpeed);
                Physics.Simulate(Dt);
            }

            // CarController.StuntSurfaceStep
            Vector3 StuntPull()
            {
                onStunt = false;
                int count = Physics.RaycastNonAlloc(body.worldCenterOfMass, -car.transform.up, Hits, 2.2f, ~0, QueryTriggerInteraction.Ignore);
                RaycastHit best = default;
                float nearest = float.MaxValue;
                for (int i = 0; i < count; i++)
                    if (Hits[i].collider.attachedRigidbody != body && Hits[i].distance < nearest) (best, nearest) = (Hits[i], Hits[i].distance);
                if (nearest == float.MaxValue || !best.collider.GetComponentInParent<StuntSurface>()) return Vector3.zero;
                onStunt = true;
                if (best.normal.y > 0.85f) return Vector3.zero;
                float hold = Mathf.Clamp01(Mathf.InverseLerp(minSpeed * 0.6f, minSpeed, body.linearVelocity.magnitude));
                var pull = (-Physics.gravity - best.normal * grip) * hold;
                body.AddForce(pull, ForceMode.Acceleration);
                return pull;
            }

            public void Dispose()
            {
                Physics.ContactEvent -= OnContacts;
                Object.DestroyImmediate(car);
                if (hull) Object.DestroyImmediate(hull);
            }

            void OnContacts(PhysicsScene scene, Unity.Collections.NativeArray<ContactPairHeader>.ReadOnly headers)
            {
                for (int h = 0; h < headers.Length; h++)
                    for (int p = 0; p < headers[h].pairCount; p++)
                    {
                        ref readonly var pair = ref headers[h].GetContactPair(p);
                        for (int i = 0; i < pair.contactCount; i++)
                            if (Mathf.Abs(Vector3.Dot(pair.GetContactPoint(i).normal, car.transform.up)) > 0.7f) OnRoad = true;
                    }
            }
        }

        static void InWorld(Action<CarModelLibrary> run)
        {
            var library = AssetDatabase.LoadAssetAtPath<CarModelLibrary>("Assets/_Game/Art/CarKit/CarModelLibrary.asset");
            var mode = Physics.simulationMode;
            var held = new List<Rigidbody>();
            try
            {
                foreach (var other in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude))
                    if (!other.isKinematic) { other.isKinematic = true; held.Add(other); }
                Physics.simulationMode = SimulationMode.Script;
                run(library);
            }
            finally
            {
                Physics.simulationMode = mode;
                foreach (var other in held) other.isKinematic = false;
            }
        }


        [TestCase("Hatchback"), TestCase("992"), TestCase("Van"), TestCase("Formula")]
        public void ALoop_IsDrivenOnTheSprings_AndKeepsTheSpeed(string name)
        {
            var problems = new List<string>();
            InWorld(library =>
            {
                CarModelLibrary.Entry entry = null;
                for (int i = 0; i < library.Count; i++) if (library[i].displayName == name) entry = library[i];
                Assert.IsNotNull(entry, name);
                var course = new StuntCourse(1);
                course.Add(StuntPieceKit.Loop(44f, 22.5f, 19.5f));
                var track = StuntCourseRoad.Build("StuntLoopTest", Start, course);
                try
                {
                    Physics.SyncTransforms();
                    foreach (float speed in new[] { 38f, 54f })
                        foreach (var (way, aside, steered) in new[] { ("line", 0f, true), ("rail", 7f, true), ("hands off", 0f, false) })
                        {
                            var (through, slowest, hardest, touches) = Round(track, entry, speed, aside, steered);
                            string line = string.Format(CultureInfo.InvariantCulture, "{0}, {1}, {2:0} m/s: slowest {3:0.0}, lost at most {4:0.0} in a step, body on the road {5} steps",
                                name, way, speed, slowest, hardest, touches);
                            TestContext.WriteLine(line);
                            if (!through) problems.Add(line + ", never got through");
                            else if (slowest < speed * 0.65f || hardest > 5f || touches > 15) problems.Add(line);
                        }
                }
                finally
                {
                    Object.DestroyImmediate(track.Root.gameObject);
                }
            });
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        static (bool through, float slowest, float hardest, int touches) Round(StuntTrack track, CarModelLibrary.Entry entry, float start, float aside, bool steered)
        {
            var line = track.Line;
            var from = track.Checkpoints[0];
            using var rig = new Rig(entry, from.position - Vector3.up * 0.55f + from.rotation * Vector3.forward * 6f, from.rotation, start);
            int nearest = 0, touches = 0;
            float slowest = float.MaxValue, hardest = 0f;
            for (float time = 0f; time < 10f; time += Dt)
            {
                Vector3 at = rig.body.worldCenterOfMass;
                for (int i = nearest; i < Mathf.Min(line.Count - 1, nearest + 25); i++)
                    if ((line[i + 1] - at).sqrMagnitude <= (line[nearest] - at).sqrMagnitude) nearest = i + 1;
                if (nearest >= line.Count - 6) return (true, slowest, hardest, touches);
                int ahead = Mathf.Min(line.Count - 2, nearest + Mathf.CeilToInt(Mathf.Clamp(rig.Speed * 0.55f, 8f, 24f)));
                Vector3 right = Vector3.Cross(track.LineUp[ahead], (line[ahead + 1] - line[ahead]).normalized);
                Vector3 local = rig.At.InverseTransformDirection(line[ahead] + right * aside - at);
                float before = rig.body.linearVelocity.magnitude;
                rig.Step(1f, steered ? Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(1f, local.z)) * 4.5f, -1f, 1f) : 0f);
                hardest = Mathf.Max(hardest, before - rig.body.linearVelocity.magnitude);
                if (rig.OnRoad) touches++;
                if (time > 0.5f) slowest = Mathf.Min(slowest, rig.Speed);
                if (rig.body.position.y < Start.y - 12f) break;
            }
            return (false, slowest, hardest, touches);
        }
    }
}
