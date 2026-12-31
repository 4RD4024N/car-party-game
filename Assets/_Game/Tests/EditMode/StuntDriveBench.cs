using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using CarParty.Modes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Real cars over stunt pieces by their physics alone, no play mode: <see cref="SimCarPhysics"/> with CarController's own pull toward
    /// a stunt surface and the speed pads, steered at the line as a bot is. Says whether a piece can be driven, not how it feels.
    /// Numbers go to output/stunt_course/drive.txt.
    /// </summary>
    public class StuntDriveBench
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
            public readonly Rigidbody body;
            public bool OnStunt;
            public int Grounded => sim.GroundedCount;
            public float Speed => Vector3.Dot(body.linearVelocity, car.transform.forward);
            public Transform At => car.transform;

            public Rig(CarModelLibrary.Entry entry, Vector3 place, Quaternion facing, float speed)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
                var controller = prefab.GetComponent<CarController>();
                T Field<T>(string name) => (T)typeof(CarController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);
                car = new GameObject("StuntBenchCar") { hideFlags = HideFlags.DontSave };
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
                profile.SettleForRoad();
                float radius = entry.ownChassis && entry.wheelRadius > 0f ? entry.wheelRadius : Field<float>("wheelRadius");
                sim = new SimCarPhysics(car.transform, body, wheels, radius, ~0, profile) { MaxSteerAngle = Field<float>("maxSteerAngle") };
                sim.Setup();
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
                sim.Step(throttle, steer, false, top, 10f, Dt, gearbox.DriveFactor, 0f, pull, OnStunt, gearTopSpeed: gearbox.CurrentGearTopSpeed);
                Physics.Simulate(Dt);
            }

            // CarController.StuntSurfaceStep
            Vector3 StuntPull()
            {
                OnStunt = false;
                int count = Physics.RaycastNonAlloc(body.worldCenterOfMass, -car.transform.up, Hits, 2.2f, ~0, QueryTriggerInteraction.Ignore);
                RaycastHit best = default;
                float nearest = float.MaxValue;
                for (int i = 0; i < count; i++)
                    if (Hits[i].collider.attachedRigidbody != body && Hits[i].distance < nearest) (best, nearest) = (Hits[i], Hits[i].distance);
                if (nearest == float.MaxValue || !best.collider.GetComponentInParent<StuntSurface>()) return Vector3.zero;
                OnStunt = true;
                if (best.normal.y > 0.85f) return Vector3.zero;
                float hold = Mathf.Clamp01(Mathf.InverseLerp(minSpeed * 0.6f, minSpeed, body.linearVelocity.magnitude));
                var pull = (-Physics.gravity - best.normal * grip) * hold;
                body.AddForce(pull, ForceMode.Acceleration);
                return pull;
            }

            /// <summary>What the hull is against, and which way it is pushed out of it.</summary>
            public string Against()
            {
                var box = car.GetComponent<BoxCollider>();
                var names = new StringBuilder();
                var size = Vector3.Scale(box.size, car.transform.lossyScale) * 0.5f + Vector3.one * 0.12f;
                foreach (var other in Physics.OverlapBox(car.transform.TransformPoint(box.center), size, car.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (other != box) names.Append(other.name).Append(' ');
                return names.ToString();
            }

            public void Dispose() => Object.DestroyImmediate(car);
        }

        /// <summary>One car over the whole of a course from standing (or at a speed); falls put it back at the last join as the mode does.</summary>
        static (float seconds, int falls, string log) Drive(StuntCourse course, StuntTrack track, CarModelLibrary.Entry entry, float startSpeed, float flatOut, bool heedLimits)
        {
            var log = new StringBuilder();
            var line = track.Line;
            int piece = 0, falls = 0, tries = 0;
            float widest = 0f, widestAt = 0f, time = 0f, still = 0f, backing = -1f, airborne = 0f, longestAir = 0f, slowest = 999f, fastest = 0f;
            Rig Place(int index)
            {
                var cp = track.Checkpoints[index];
                if (index > 0)
                {
                    var put = track.PutBack(index, 26f)[1];
                    return new Rig(entry, put.position - Vector3.up * 0.55f, put.rotation, 0f);
                }
                Vector3 back = cp.rotation * Vector3.forward * 20f;
                return new Rig(entry, cp.position - Vector3.up * 0.55f + back, cp.rotation, startSpeed);
            }
            var rig = Place(0);
            var trail = new Queue<string>();
            int nearest = 0;
            try
            {
                while (piece < course.Pieces.Count && time < 400f)
                {
                    int from = track.Checkpoints[piece].lineIndex, to = track.Checkpoints[piece + 1].lineIndex;
                    nearest = Mathf.Max(nearest, Mathf.Max(0, from - 30));
                    Vector3 at = rig.body.worldCenterOfMass;
                    int last = Mathf.Min(line.Count - 1, to + 30);
                    for (int i = nearest; i < Mathf.Min(last, nearest + 25); i++)
                        if ((line[i + 1] - at).sqrMagnitude <= (line[nearest] - at).sqrMagnitude) nearest = i + 1;
                    float speed = Mathf.Max(0f, rig.Speed);
                    var goal = line[Mathf.Min(last, nearest + Mathf.CeilToInt(Mathf.Clamp(speed * 0.55f, 8f, 24f)))];
                    Vector3 local = rig.At.InverseTransformDirection(goal - at);
                    float steer = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(1f, local.z)) * 4.5f, -1f, 1f);
                    float wanted = flatOut;
                    if (heedLimits)
                    {
                        float distance = 0f;
                        for (int i = nearest; i < Mathf.Min(line.Count - 1, nearest + 90); i++)
                        {
                            distance += Vector3.Distance(line[i], line[i + 1]);
                            if (track.LineSpeed[i] < 1000f) wanted = Mathf.Min(wanted, Mathf.Sqrt(track.LineSpeed[i] * track.LineSpeed[i] + 14f * distance));
                        }
                    }
                    foreach (var run in track.Runs)
                        if (run.Steer(rig.body.position, speed, time, out var way, out float most))
                        {
                            local = rig.At.InverseTransformDirection(way - at);
                            steer = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(1f, local.z)) * 4.5f, -1f, 1f);
                            wanted = Mathf.Min(wanted, most);
                            break;
                        }
                    foreach (var mover in track.Movers) { mover.Move(time + Dt); mover.Squeeze(rig.body, time); }
                    var placed = course.Pieces[piece];
                    foreach (var pad in placed.piece.Pads)
                    {
                        var spot = placed.At(pad.at);
                        Vector3 off = at - Start - spot.middle;
                        if (Mathf.Abs(Vector3.Dot(off, spot.forward)) <= pad.length * 0.5f && Mathf.Abs(Vector3.Dot(off, spot.Right)) <= 6f && speed < pad.speed)
                            rig.body.AddForce(spot.forward * 70f, ForceMode.Acceleration);
                    }
                    Vector3 before = rig.body.linearVelocity;
                    // nose against a post or a leaf: back out of it, as anyone would
                    if (still > 1f && backing <= -1f) backing = 1.2f;
                    backing -= Dt;
                    rig.Step(backing > 0f ? -1f : speed < wanted ? 1f : speed > wanted + 2f ? -0.8f : 0f, backing > 0f ? -steer : steer);
                    time += Dt;
                    Vector3 kick = rig.body.linearVelocity - before;
                    if (kick.magnitude > 3f)
                    {
                        Vector3 heading = (line[Mathf.Min(line.Count - 1, nearest + 1)] - line[nearest]).normalized;
                        log.Append(string.Format(CultureInfo.InvariantCulture, "    KICK in {0} at {1} of {2}, {3:0} m/s: {4:0.0} along, {5:0.0} up, against {6}\n", placed.piece.Name, nearest - from, to - from, speed,
                            Vector3.Dot(kick, heading), Vector3.Dot(kick, track.LineUp[nearest]), rig.Against()));
                        if (Vector3.Dot(kick, heading) < -10f) log.Append("      ").Append(string.Join("  ", trail)).Append("\n");
                    }
                    slowest = Mathf.Min(slowest, speed);
                    fastest = Mathf.Max(fastest, speed);
                    airborne = rig.Grounded == 0 ? airborne + Dt : 0f;
                    longestAir = Mathf.Max(longestAir, airborne);
                    Vector3 offLine = rig.body.position - line[nearest];
                    var road = Vector3.Cross(track.LineUp[nearest], (line[nearest + 1 < line.Count ? nearest + 1 : nearest] - line[nearest]).normalized);
                    if (Mathf.Abs(Vector3.Dot(offLine, road)) > Mathf.Abs(widest)) (widest, widestAt) = (Vector3.Dot(offLine, road), nearest - from);
                    trail.Enqueue(string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0}m/{2:0}ms/up{3:0.00}/h{4:0.0}/s{5:0.0}/g{6}/yaw{7:0}", nearest - from, Vector3.Dot(offLine, road), speed, rig.At.up.y, Vector3.Dot(offLine, track.LineUp[nearest]), steer, rig.Grounded, Vector3.SignedAngle((line[Mathf.Min(line.Count - 1, nearest + 1)] - line[nearest]).normalized, rig.At.forward, track.LineUp[nearest])));
                    if (trail.Count > 100) trail.Dequeue();
                    still = speed < 2f ? still + Dt : 0f;

                    var next = track.Checkpoints[piece + 1];
                    Vector3 past = rig.body.position - next.position;
                    if (Vector3.Dot(past, next.rotation * Vector3.forward) > -2f && past.magnitude < 14f && nearest > to - 14)
                    {
                        log.Append(string.Format(CultureInfo.InvariantCulture, "  {0,-9} {1,4:0}..{2,-4:0} m/s  air {3:0.0} s  widest {4:0.0} m at {6:0}{5}\n", placed.piece.Name, slowest, fastest, longestAir,
                            widest, tries > 0 ? $"  after {tries} falls" : "", widestAt));
                        piece++;
                        tries = 0;
                        (slowest, fastest, longestAir, widest) = (999f, 0f, 0f, 0f);
                        continue;
                    }
                    float floor = Mathf.Min(track.Checkpoints[piece].position.y, next.minY) - 19f;
                    if (rig.body.position.y > floor && still < 12f) continue;
                    var where = Vector3.Distance(line[nearest], at);
                    log.Append(string.Format(CultureInfo.InvariantCulture, "  {0,-9} LOST at {1} of {2} m, {3:0} m/s before, up {4:0.0}, {5:0} m off, widest {6:0.0} at {7:0}\n", placed.piece.Name, nearest - from, to - from, fastest, rig.At.up.y, where, widest, widestAt));
                    int step = 0;
                    log.Append($"    turn {Vector3.SignedAngle(placed.At(0f).forward, placed.At(20f).forward, Vector3.up):0.0}: ");
                    foreach (var t in trail) if (step++ % 4 == 0) log.Append(t).Append("  ");
                    log.Append("\n");
                    trail.Clear();
                    falls++;
                    if (++tries > 3) return (time, falls + 100, log.ToString());
                    rig.Dispose();
                    rig = Place(piece);
                    nearest = Mathf.Max(0, from - 30);
                    still = 0f;
                }
            }
            finally
            {
                rig.Dispose();
            }
            if (piece < course.Pieces.Count) falls += 100;
            return (time, falls, log.ToString());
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

        /// <summary>A car left standing where an obstacle strikes is shoved, not fired off, and never pushed through the road.</summary>
        [Test]
        public void StandingCars_AreShoved_NotFiredOff()
        {
            var text = new StringBuilder();
            var problems = new List<string>();
            InWorld(library =>
            {
                var course = new StuntCourse(1);
                var dice = new System.Random(4);
                foreach (string name in new[] { "presses", "rams", "mallets", "rotors", "arms", "balls", "gates" }) course.Add(StuntPieceKit.Obstacles(name, dice));
                var track = StuntCourseRoad.Build("StuntStrikeBench", Start, course);
                try
                {
                    CarModelLibrary.Entry entry = null;
                    for (int i = 0; i < library.Count; i++) if (library[i].displayName == "Hatchback") entry = library[i];
                    foreach (var run in track.Runs)
                        foreach (float x in new[] { -3.4f, -1.5f, 1.5f, 3.4f })
                        foreach (float ahead in new[] { 0f, 1.6f, -2.3f })
                        foreach (float turn in run.Hazards[0].Kind == StuntHazard.Sort.Gate ? new[] { 0f, 50f, 90f } : new[] { 0f })
                        {
                            var hazard = run.Hazards[0];
                            foreach (var mover in track.Movers) mover.Put(0);
                            Physics.SyncTransforms();
                            using var rig = new Rig(entry, run.Start + run.Forward * (hazard.U + ahead) + run.Right * (turn > 0f ? Mathf.Sign(x) * 3.1f : x) + Vector3.up * 0.1f, Quaternion.LookRotation(run.Forward) * Quaternion.Euler(0f, turn, 0f), 0f);
                            float fastest = 0f, highest = 0f, lowest = 0f;
                            for (float time = 0f; time < 9f; time += Dt)
                            {
                                foreach (var mover in track.Movers) { mover.Move(time + Dt); mover.Squeeze(rig.body, time); }
                                rig.Step(0f, 0f);
                                Vector3 off = rig.body.position - run.Start;
                                if (off.y < -8f || Mathf.Abs(Vector3.Dot(off, run.Right)) > 7f) break;
                                fastest = Mathf.Max(fastest, rig.body.linearVelocity.magnitude);
                                highest = Mathf.Max(highest, off.y);
                                lowest = Mathf.Min(lowest, off.y);
                            }
                            string line = string.Format(CultureInfo.InvariantCulture, "{0} at x {1}, {5} m on, turned {6}: up to {2:0.0} m/s, {3:0.0} m up, {4:0.0} down", hazard.Kind, x, fastest, highest, lowest, ahead, turn);
                            text.AppendLine(line);
                            if (fastest > 26f || highest > 9f || lowest < -0.6f) problems.Add(line);
                        }
                }
                finally
                {
                    Object.DestroyImmediate(track.Root.gameObject);
                }
            });
            Directory.CreateDirectory("output/stunt_course");
            File.WriteAllText("output/stunt_course/strikes.txt", text.ToString());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [TestCase(11), TestCase(222), TestCase(3333), TestCase(5), TestCase(77)]
        public void CarsFinishWholeCourses(int seed)
        {
            var text = new StringBuilder();
            var problems = new List<string>();
            InWorld(library =>
            {
                {
                    var course = StuntAssembler.Build(seed);
                    var track = StuntCourseRoad.Build("StuntCourseBench", Start, course);
                    int all = 0;
                    try
                    {
                        Physics.SyncTransforms();
                        foreach (string name in new[] { "Hatchback", "Van", "992" })
                            foreach (float flatOut in new[] { 34f, 60f })
                                for (int i = 0; i < library.Count; i++)
                                {
                                    if (library[i].displayName != name) continue;
                                    var (seconds, falls, log) = Drive(course, track, library[i], 0f, flatOut, true);
                                    text.Append($"seed {seed}, {name}, up to {flatOut} m/s: {seconds:0} s, {falls} falls, {course.Length:0} m\n{log}");
                                    all += falls;
                                    if (falls >= 100) problems.Add($"seed {seed}, {name}, {flatOut} m/s: does not get to the end");
                                }
                        // a blow now and then over nearly 4 km is chance: counted over all six drives, not each
                        if (all is > 6 and < 100) problems.Add($"seed {seed}: {all} falls in six drives");
                    }
                    finally
                    {
                        Object.DestroyImmediate(track.Root.gameObject);
                    }
                }
            });
            Directory.CreateDirectory("output/stunt_course");
            File.WriteAllText($"output/stunt_course/drive_{seed}.txt", text.ToString());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
