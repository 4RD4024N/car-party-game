using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// How each model drives, by its physics alone (<see cref="SimCarPhysics"/> on a flat plain, no play mode): off the line,
    /// off the line with the wheel turned, a fast bend, and gas in a bend then let go. Numbers go to Recordings/CarBalance/feel.txt.
    /// Trial tunings: Recordings/CarBalance/feel_overrides.txt, lines "Car name | field=value field=value" over the library's.
    /// </summary>
    public class CarFeelBench
    {
        const string Folder = "Recordings/CarBalance";
        const float Dt = 0.02f;
        static readonly Vector3 Origin = new(0f, 4000f, 9000f); // clear of whatever scene is open

        public struct Feel
        {
            public string name;
            public float zeroToHundred, spinPeak, launchSlide, bendYaw, bendG, bendSlide, gasSlide, gasTurn, recover, keysSlide, fastSlide, fastSnap, flickSlide, topKmh;
            public float fastRecover; // s from letting go of everything after fastSlide to pointing where it goes
            public float turnIn, slowYaw, stop, lift; // s to two thirds of its turning at 72 km/h; deg/s at 36 km/h; m from 100 km/h; km/h lost in 2 s off the gas
        }

        sealed class Rig : IDisposable
        {
            readonly GameObject car;
            public readonly Rigidbody body;
            public readonly SimCarPhysics sim;
            public readonly Gearbox gearbox = new();
            readonly float top;
            public float time;

            public Rig(CarModelLibrary.Entry entry, CarTuning tuning)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
                var controller = prefab.GetComponent<CarController>();
                T Field<T>(string name) => (T)typeof(CarController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(controller);

                car = new GameObject("FeelBenchCar") { hideFlags = HideFlags.DontSave };
                car.transform.position = Origin + Vector3.up * 0.1f;
                car.transform.localScale = prefab.transform.localScale;
                body = car.AddComponent<Rigidbody>();
                var box = car.AddComponent<BoxCollider>();
                var source = prefab.GetComponent<BoxCollider>();
                box.center = entry.ownChassis ? entry.hullCenter : source.center;
                box.size = entry.ownChassis ? entry.hullSize : source.size;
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
                var profile = tuning.Apply(Field<SimCarProfile>("simProfile"));
                profile.SettleForRoad();
                float radius = entry.ownChassis && entry.wheelRadius > 0f ? entry.wheelRadius : Field<float>("wheelRadius");
                sim = new SimCarPhysics(car.transform, body, wheels, radius, ~0, profile) { MaxSteerAngle = Field<float>("maxSteerAngle") };
                sim.Setup();
                top = Field<float>("topSpeed") * tuning.topSpeedScale;
                gearbox.Configure(tuning.gearCount, tuning.shiftTime, top, tuning.engineSound);
                Physics.SyncTransforms();
                for (int k = 0; k < 60; k++) Step(0f, 0f);
                time = 0f;
            }

            readonly float[] heat = new float[4];
            public float Smoke { get; private set; }
            public float Mark { get; private set; }

            public float Speed => Vector3.Dot(body.linearVelocity, car.transform.forward);
            public float FlatSpeed => new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
            public float Yaw => Vector3.Dot(body.angularVelocity, Vector3.up);

            /// <summary>Degrees between where it points and where it goes.</summary>
            public float Slide
            {
                get
                {
                    Vector3 v = body.linearVelocity, f = car.transform.forward;
                    v.y = f.y = 0f;
                    return v.magnitude < 2f ? 0f : Vector3.Angle(v, f);
                }
            }

            public float WheelSpin
            {
                get
                {
                    float most = 0f;
                    foreach (var w in sim.Wheels)
                        if (sim.IsDriven(w.Source)) most = Mathf.Max(most, w.SurfaceSpeed - w.ForwardSpeed);
                    return most;
                }
            }

            public void Step(float throttle, float steer, bool handbrake = false)
            {
                gearbox.Step(Speed, throttle, Dt, sim.DrivenTread(Speed), sim.SlideAngle > 14f);
                sim.EnginePull = gearbox.Pull;
                sim.EngineRevs = gearbox.Rpm;
                sim.Step(throttle, steer, handbrake, top, 10f, Dt, gearbox.DriveFactor, gearTopSpeed: gearbox.CurrentGearTopSpeed);
                Physics.Simulate(Dt);
                time += Dt;
                // as CarController gives them to the effects
                Smoke = Mark = 0f;
                for (int i = 0; i < sim.Wheels.Count && i < 4; i++)
                {
                    var w = sim.Wheels[i];
                    float rub = w.IsGrounded ? TyreHeat.Rub(w.CombinedSlip, w.SlipSpeed, w.LoadShare) : 0f;
                    heat[i] = TyreHeat.Step(heat[i], rub, Dt);
                    Smoke = Mathf.Max(Smoke, TyreHeat.Smoke(heat[i], rub));
                    Mark = Mathf.Max(Mark, TyreHeat.Mark(rub));
                }
            }

            public void Launch(float speed)
            {
                body.linearVelocity = car.transform.forward * speed;
                sim.Reset();
                sim.StartRolling();
            }

            public void Dispose() => Object.DestroyImmediate(car);
        }

        static Feel Measure(CarModelLibrary.Entry entry, CarTuning tuning)
        {
            var feel = new Feel { name = entry.displayName };
            using (var rig = new Rig(entry, tuning))
            {
                while (rig.time < 22f)
                {
                    rig.Step(1f, 0f);
                    if (rig.time < 2.5f) feel.spinPeak = Mathf.Max(feel.spinPeak, rig.WheelSpin);
                    if (feel.zeroToHundred == 0f && rig.Speed >= 100f / 3.6f) feel.zeroToHundred = rig.time;
                }
                feel.topKmh = rig.Speed * 3.6f;
            }
            using (var rig = new Rig(entry, tuning))
                while (rig.time < 4f)
                {
                    rig.Step(1f, rig.time < 2.5f ? 0.6f : 0f);
                    feel.launchSlide = Mathf.Max(feel.launchSlide, rig.Slide);
                }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(22f);
                int n = 0;
                while (rig.time < 4f)
                {
                    rig.Step(rig.FlatSpeed < 22f ? 0.6f : 0f, 1f);
                    if (rig.time < 1.5f) continue;
                    feel.bendYaw += rig.Yaw * Mathf.Rad2Deg;
                    feel.bendG += rig.Yaw * rig.FlatSpeed / 9.81f;
                    feel.bendSlide += rig.Slide;
                    n++;
                }
                feel.bendYaw /= n;
                feel.bendG /= n;
                feel.bendSlide /= n;
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(14f);
                float before = 0f, after = 0f;
                while (rig.time < 1f)
                {
                    rig.Step(0.2f, 0.6f);
                    before = rig.Yaw * rig.FlatSpeed;
                }
                while (rig.time < 3f)
                {
                    rig.Step(1f, 0.6f);
                    if (rig.time < 1.6f) after = rig.Yaw * rig.FlatSpeed;
                    feel.gasSlide = Mathf.Max(feel.gasSlide, rig.Slide);
                }
                feel.gasTurn = (after / before - 1f) * 100f;
                // off the gas, wheel straight: how long until it points where it goes
                feel.recover = 5f;
                for (float t = 0f; t < 5f; t += Dt)
                {
                    rig.Step(0f, 0f);
                    feel.gasSlide = Mathf.Max(feel.gasSlide, rig.Slide);
                    if (rig.Slide > 4f) feel.recover = 5f;
                    else if (feel.recover == 5f) feel.recover = t;
                }
            }
            // a keyboard's worst: everything held
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(14f);
                while (rig.time < 4f)
                {
                    rig.Step(1f, 1f);
                    feel.keysSlide = Mathf.Max(feel.keysSlide, rig.Slide);
                }
            }
            // 90 km/h: everything held, and a quick left-right on the gas
            using (var rig = new Rig(entry, tuning))
            {
                var past = new List<float>();
                rig.Launch(25f);
                while (rig.time < 2.5f)
                {
                    rig.Step(1f, 1f);
                    feel.fastSlide = Mathf.Max(feel.fastSlide, rig.Slide);
                    // how suddenly it goes: degrees of slide gained within a quarter second
                    past.Add(rig.Slide);
                    if (past.Count > 12) feel.fastSnap = Mathf.Max(feel.fastSnap, rig.Slide - past[^13]);
                }
                for (float t = Dt; t < 5f; t += Dt)
                {
                    rig.Step(0f, 0f);
                    if (rig.Slide > 4f) feel.fastRecover = t;
                }
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(25f);
                while (rig.time < 3f)
                {
                    rig.Step(1f, rig.time < 0.6f ? 1f : rig.time < 1.3f ? -1f : 0f);
                    feel.flickSlide = Mathf.Max(feel.flickSlide, rig.Slide);
                }
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(20f);
                var yaws = new List<float>();
                while (rig.time < 1.2f)
                {
                    rig.Step(rig.FlatSpeed < 20f ? 0.5f : 0f, 1f);
                    yaws.Add(rig.Yaw);
                }
                float most = Mathf.Max(yaws.ToArray());
                feel.turnIn = (yaws.FindIndex(y => y >= most * 0.67f) + 1) * Dt;
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(10f);
                int n = 0;
                while (rig.time < 2f)
                {
                    rig.Step(rig.FlatSpeed < 10f ? 0.5f : 0f, 1f);
                    if (rig.time < 0.8f) continue;
                    feel.slowYaw += rig.Yaw * Mathf.Rad2Deg;
                    n++;
                }
                feel.slowYaw /= n;
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(100f / 3.6f);
                while (rig.time < 8f && rig.Speed > 0.6f)
                {
                    rig.Step(-1f, 0f);
                    feel.stop += rig.FlatSpeed * Dt;
                }
            }
            using (var rig = new Rig(entry, tuning))
            {
                rig.Launch(25f);
                while (rig.time < 2f) rig.Step(0f, 0f);
                feel.lift = (25f - rig.Speed) * 3.6f;
            }
            return feel;
        }

        static CarTuning Copy(CarTuning t) => JsonUtility.FromJson<CarTuning>(JsonUtility.ToJson(t));

        static Dictionary<string, string> Overrides()
        {
            var found = new Dictionary<string, string>();
            string path = Path.Combine(Folder, "feel_overrides.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path))
                {
                    var parts = line.Split('|');
                    if (parts.Length == 2) found[parts[0].Trim()] = parts[1].Trim();
                }
            return found;
        }

        static List<Feel> MeasureAll(Func<string, bool> wanted, bool overrides)
        {
            var trial = overrides ? Overrides() : new Dictionary<string, string>();
            var feels = new List<Feel>();
            OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                {
                    var entry = library[i];
                    if (!wanted(entry.displayName)) continue;
                    var tuning = Copy(entry.tuning);
                    if (trial.TryGetValue(entry.displayName, out string fields))
                        foreach (string pair in fields.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var kv = pair.Split('=');
                            typeof(CarTuning).GetField(kv[0]).SetValue(tuning, float.Parse(kv[1], CultureInfo.InvariantCulture));
                        }
                    feels.Add(Measure(entry, tuning));
                }
            });
            return feels;
        }

        static void OnPlain(Action<CarModelLibrary> run)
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

        [Test]
        public void Table()
        {
            var text = new StringBuilder("car                 0-100   top  spin | launch slide | 22m/s: deg/s    g  slide | gas in bend: slide  turn%  recover | keys held 50: slide | at 90: held  snap  flick | turn-in  slow deg/s  stop m  lift\n");
            foreach (var f in MeasureAll(_ => true, true))
            {
                text.Append(string.Format(CultureInfo.InvariantCulture,
                    "{0,-18} {1,6:0.00} {2,5:0} {3,5:0.0} | {4,12:0} | {5,12:0} {6,4:0.00} {7,6:0.0} | {8,18:0} {9,6:0} {10,8:0.0} | {11,19:0} | {12,11:0} {13,5:0} {14,6:0} | {15,7:0.00} {16,11:0} {17,7:0.0} {18,5:0.0}\n",
                    f.name, f.zeroToHundred, f.topKmh, f.spinPeak, f.launchSlide, f.bendYaw, f.bendG, f.bendSlide, f.gasSlide, f.gasTurn, f.recover, f.keysSlide, f.fastSlide, f.fastSnap, f.flickSlide,
                    f.turnIn, f.slowYaw, f.stop, f.lift));
                Assert.That(float.IsFinite(f.bendYaw) && f.zeroToHundred > 0f, f.name);
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "feel.txt"), text.ToString());
            TestContext.WriteLine(text);
        }

        /// <summary>One car through a drive, step by step: launch, corner on the gas, lift, cruise, stab of the gas, brake.</summary>
        static void Drive(string name, Action<Rig, string> each)
        {
            OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                {
                    if (library[i].displayName != name) continue;
                    using var rig = new Rig(library[i], Copy(library[i].tuning));
                    void Phase(string what, float seconds, float throttle, float steer)
                    {
                        for (float t = 0f; t < seconds; t += Dt)
                        {
                            rig.Step(throttle, steer);
                            each(rig, what);
                        }
                    }
                    Phase("launch", 5f, 1f, 0f);
                    Phase("lift", 1f, 0f, 0f);
                    Phase("cruise", 5f, 0.25f, 0f);
                    Phase("stab", 1.5f, 1f, 0f);
                    Phase("brake", 3f, -1f, 0f);
                }
            });
        }

        // the chain as one: what the tyres do is what the revs do
        [Test]
        public void RevsFollowTheWheels()
        {
            float spunRevs = 0f, grippedRevs = 1f, apart = 0f, spunSpeed = 0f, cruise = 0f, stab = 0f, longest = 0f, limited = 0f;
            int cruiseGear = 0, stabGear = 99, brakeGear = 99, shifts = 0, was = 1;
            float brakeRevs = 0f;
            Drive("Charger", (rig, what) =>
            {
                var g = rig.gearbox;
                if (g.Gear != was) { shifts++; was = g.Gear; }
                limited = g.Limiting ? limited + Dt : 0f;
                longest = Mathf.Max(longest, limited);
                if (what == "launch" && rig.WheelSpin > 4f && g.Rpm > spunRevs) { spunRevs = g.Rpm; spunSpeed = rig.Speed; }
                if (what == "launch" && g.Gear == 2 && !g.Shifting && rig.WheelSpin < 1.5f)
                {
                    grippedRevs = Mathf.Min(grippedRevs, g.Rpm);
                    apart = Mathf.Max(apart, Mathf.Abs(g.Rpm - rig.Speed / g.CurrentGearTopSpeed));
                }
                if (what == "cruise") { cruise = g.Rpm; cruiseGear = g.Gear; }
                if (what == "stab") { stab = Mathf.Max(stab, g.Rpm); stabGear = Mathf.Min(stabGear, g.Gear); }
                if (what == "brake" && rig.Speed is > 8f and < 12f) { brakeGear = Mathf.Min(brakeGear, g.Gear); brakeRevs = Mathf.Max(brakeRevs, g.Rpm); }
            });
            Assert.That(spunRevs, Is.GreaterThan(0.9f), "spinning tyres send the revs up");
            Assert.That(spunSpeed, Is.LessThan(14f), "long before the car is as fast");
            Assert.That(grippedRevs, Is.LessThan(spunRevs - 0.2f), "they bite, the revs fall");
            Assert.That(apart, Is.LessThan(0.08f), "to what the car's speed makes in that gear");
            Assert.That(longest, Is.LessThan(0.8f), "not left on the limiter");
            Assert.That(cruise, Is.LessThan(0.55f), "light gas, low revs");
            Assert.That(stabGear, Is.LessThan(cruiseGear), "a stab of the gas takes a lower gear");
            Assert.That(stab, Is.GreaterThan(cruise + 0.25f));
            Assert.That(brakeGear, Is.LessThan(cruiseGear), "down the gears on the brake");
            Assert.That(brakeRevs, Is.GreaterThan(0.35f), "with the revs up");
            Assert.That(shifts, Is.LessThan(12), "no hunting for a gear");
        }

        /// <summary>Most smoke and marks over a few seconds from speed (m/s), by car.</summary>
        static Dictionary<string, (float smoke, float mark)> SmokeOver(float speed, float seconds, float throttle, Func<float, float> steer, bool handbrake = false)
        {
            var found = new Dictionary<string, (float, float)>();
            OnPlain(library =>
            {
                for (int i = 0; i < library.Count; i++)
                {
                    using var rig = new Rig(library[i], Copy(library[i].tuning));
                    if (speed > 0f) rig.Launch(speed);
                    float smoke = 0f, mark = 0f;
                    while (rig.time < seconds)
                    {
                        rig.Step(throttle, steer(rig.time), handbrake);
                        smoke = Mathf.Max(smoke, rig.Smoke);
                        mark = Mathf.Max(mark, rig.Mark);
                    }
                    found[library[i].displayName] = (smoke, mark);
                }
            });
            return found;
        }

        [Test]
        public void SmokeIsEarned()
        {
            var launch = SmokeOver(0f, 3f, 1f, _ => 0f);
            var fastBend = SmokeOver(25f, 2f, 0.6f, _ => 0.7f);
            var flick = SmokeOver(25f, 2f, 0.8f, t => t < 0.6f ? 1f : t < 1.2f ? -1f : 0f);
            var handbrake = SmokeOver(18f, 1.5f, 0f, _ => 1f, true);
            var text = new StringBuilder("smoke (marks), 0..1   launch        90 bend       90 flick      handbrake\n");
            foreach (string name in launch.Keys)
                text.Append(string.Format(CultureInfo.InvariantCulture, "{0,-18}", name))
                    .Append(string.Join("  ", Array.ConvertAll(new[] { launch, fastBend, flick, handbrake },
                        d => string.Format(CultureInfo.InvariantCulture, "{0,5:0.00} ({1:0.00})", d[name].smoke, d[name].mark)))).Append('\n');
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "smoke.txt"), text.ToString());

            foreach (string name in launch.Keys)
            {
                Assert.That(fastBend[name].smoke, Is.LessThan(0.05f), $"{name} smokes in a bend it holds");
                Assert.That(flick[name].smoke, Is.LessThan(0.15f), $"{name} smokes at a flick left and right");
                Assert.That(handbrake[name].smoke, Is.GreaterThan(0.5f), $"{name} does not smoke with the rear locked");
            }
            Assert.That(launch["Charger"].smoke, Is.GreaterThan(0.6f), "the Charger smokes off the line");
            Assert.That(launch["Fütüristik"].smoke, Is.LessThan(0.05f), "the electric does not");
        }

        [Test]
        public void LightGasShiftsEarlierThanFull()
        {
            float At(float pedal)
            {
                var box = new Gearbox();
                box.Configure(5, 0.3f, 30f);
                for (float v = 0f; v < 40f; v += 0.04f)
                {
                    box.Step(v, pedal, Dt);
                    if (box.Gear == 2) return v;
                }
                return 99f;
            }
            Assert.That(At(0.2f), Is.LessThan(At(1f) * 0.8f));
        }

        [Test]
        public void NoShiftInASlide()
        {
            var box = new Gearbox();
            box.Configure(5, 0.3f, 30f);
            for (int i = 0; i < 100; i++) box.Step(8f, 0.6f, Dt);
            int gear = box.Gear;
            for (int i = 0; i < 20; i++) box.Step(12f, 0.6f, Dt, 12f, true);
            Assert.That(box.Gear, Is.EqualTo(gear));
        }

        [Test]
        public void Trace([Values("Charger", "Hatchback", "Fütüristik")] string name)
        {
            var text = new StringBuilder("phase    time  km/h  tread  gear  revs  pull drive  spin\n");
            int n = 0;
            Drive(name, (rig, what) =>
            {
                if (n++ % 5 != 0) return;
                var g = rig.gearbox;
                text.Append(string.Format(CultureInfo.InvariantCulture, "{0,-7} {1,5:0.0} {2,5:0} {3,6:0} {4,5} {5,5:0.00} {6,5:0.00} {7,5:0.00} {8,5:0.0}\n",
                    what, rig.time, rig.Speed * 3.6f, rig.sim.DrivenTread(rig.Speed) * 3.6f, g.Gear, g.Rpm, g.Pull, g.DriveFactor, rig.WheelSpin));
            });
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, $"trace_{name}.txt"), text.ToString());
            Assert.That(n, Is.GreaterThan(0));
        }

        [Test]
        public void ModelsKeepTheirCharacter()
        {
            var cars = new Dictionary<string, Feel>();
            foreach (var f in MeasureAll(_ => true, false)) cars[f.name] = f;
            foreach (var f in cars.Values)
            {
                Assert.That(f.recover, Is.LessThan(1.5f), $"{f.name} does not come back off the gas");
                // at 90 km/h with every key held the tail may go, but never round, nor all at once, and it comes back when let go
                Assert.That(f.fastSlide, Is.LessThan(60f), $"{f.name} goes round at 90");
                Assert.That(f.fastRecover, Is.LessThan(2.5f), $"{f.name} does not come back from a slide at 90");
                Assert.That(f.fastSnap, Is.LessThan(8f), $"{f.name} lets go suddenly at 90");
            }
            Feel charger = cars["Charger"], electric = cars["Fütüristik"], hatch = cars["Hatchback"], van = cars["Van"];
            foreach (string name in new[] { "Sedan", "Hatchback", "Mk5", "Misket", "Afacan" })
            {
                Assert.That(cars[name].fastSlide, Is.LessThan(15f), $"front-driven {name} loses its tail on the gas");
                Assert.That(cars[name].bendSlide, Is.LessThan(20f), $"front-driven {name} goes round on full lock");
            }
            Assert.That(charger.gasSlide, Is.GreaterThan(20f), "the Charger's tail comes out on the gas in a slow bend");
            Assert.That(charger.launchSlide, Is.GreaterThan(electric.launchSlide * 1.5f), "and off the line");
            Assert.That(charger.flickSlide, Is.LessThan(12f), "but it sits at 90");
            Assert.That(electric.keysSlide, Is.LessThan(10f), "the electric holds the road");
            Assert.That(hatch.gasTurn, Is.LessThan(0f), "a front-driven car runs wide on the gas");
            Assert.That(charger.gasTurn, Is.GreaterThan(20f), "a rear-driven one tucks in");
            Assert.That(van.bendYaw, Is.LessThan(hatch.bendYaw * 0.9f), "the van turns slower");
            Assert.That(charger.topKmh, Is.GreaterThan(electric.topKmh + 3f), "what is hard to drive is quicker on the straight");
        }
    }
}
