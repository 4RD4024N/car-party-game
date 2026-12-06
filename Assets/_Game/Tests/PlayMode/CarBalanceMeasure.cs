#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Balance bench: every selectable car drives the same set of runs on a flat plain, side by side, and the numbers
    /// go to a table (log, and Recordings/CarBalance/&lt;label&gt;.tsv and .txt). Explicit: run by name,
    /// <c>-runTests -testPlatform PlayMode -testFilter CarParty.Tests.CarBalanceMeasure</c> (batch mode, with graphics).
    /// Environment: CARBALANCE_OUT folder, CARBALANCE_LABEL file name, CARBALANCE_ONLY car names (comma separated
    /// substrings), CARBALANCE_PHASES (accel,prep,brake,boost,skid,circle,turn,ram,shove,jump), CARBALANCE_TRACE car names
    /// whose launch is written step by step, CARBALANCE_SPEED physics steps per frame, CARBALANCE_OVERRIDES files of
    /// trial tunings (';' separated, one table each; lines "Car name | field=value field=value" over CarTuning).
    /// </summary>
    [Explicit, Category("Balance")]
    public class CarBalanceMeasure
    {
        const string CarPrefabPath = "Assets/_Game/Prefabs/Cars/Car.prefab";
        const string ReferenceCar = "Sedan";
        static readonly Vector3 Origin = new(0f, 500f, 0f);
        const float FloorSize = 4200f;
        const float LaneGap = 24f;
        const float V50 = 50f / 3.6f, V100 = 100f / 3.6f, V150 = 150f / 3.6f;
        const float RamSpeed = 15f, TurnSpeed = 20f, RollSpeed = 20f, JumpSpeed = 20f;
        const float SkidRadius = 30f;
        static readonly WaitForFixedUpdate Fixed = new();

        class Lane
        {
            public int index;
            public string name;
            public CarController car;
            public CarTuning tuning;
            public readonly Dictionary<string, float> m = new();
            public float this[string key]
            {
                get => m.TryGetValue(key, out float v) ? v : float.NaN;
                set => m[key] = value;
            }
            public bool Has(string key) => m.ContainsKey(key);
            public void Max(string key, float value) => m[key] = m.TryGetValue(key, out float v) ? Mathf.Max(v, value) : value;
            public void Add(string key, float value) => m[key] = (m.TryGetValue(key, out float v) ? v : 0f) + value;
        }

        // column, header, format, +1 higher is better / -1 lower is better / 0 neither
        static readonly (string key, string head, string format, int better)[] Columns =
        {
            ("mass", "mass", "0", 0), ("front", "frnt%", "0", 0), ("com", "comH", "0.00", 0),
            ("t50", "0-50", "0.00", -1), ("t100", "0-100", "0.00", -1), ("t150", "0-150", "0.0", -1), ("vmax", "vmax", "0", 1),
            ("d2", "d2s", "0.0", 1), ("spin_s", "spin", "0.00", -1), ("slip_max", "slipMx", "0.00", 0), ("tc_s", "tc", "0.00", 0),
            ("pitch", "pitch", "0.0", 0), ("lift_s", "lift", "0.00", 0), ("yaw", "yaw", "0.0", 0),
            ("p_t100", "p0-100", "0.00", -1), ("p_d2", "p_d2s", "0.0", 1), ("p_spin", "pSpin", "0.00", 0), ("p_yaw", "pYaw", "0.0", 0),
            ("brk_d", "brk100", "0.0", -1),
            ("t100b", "0-100b", "0.00", -1), ("roll_gain", "boost+", "0.0", 1),
            ("skid_v", "skidV", "0.0", 1), ("skid_g", "skidG", "0.00", 1),
            ("circ_v", "circV", "0", 0), ("circ_r", "circR", "0.0", -1), ("circ_g", "circG", "0.00", 1), ("circ_tilt", "tilt", "0.0", 0),
            ("t90", "t90", "0.00", -1), ("adv90", "adv90", "0.0", -1),
            ("ram_push", "push", "0.0", 1), ("ram_taken", "taken", "0.0", -1), ("shove", "shove", "0.0", 1),
            ("jump_d", "jump", "0.0", 0), ("land_keep", "land%", "0", 1), ("land_tilt", "landT", "0", 0),
            ("col_l", "colL", "0.00", 0), ("col_w", "colW", "0.00", 0), ("col_top", "colT", "0.00", 0),
            ("hit_l", "L%", "0", 0), ("hit_w", "W%", "0", 0), ("hit_top", "dTop", "0.00", 0),
        };

        static string Env(string key) => Environment.GetEnvironmentVariable(key);

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator MeasureAllCars()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("SumoArena");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "BalanceFloor";
            floor.transform.position = Origin + Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(FloorSize, 1f, FloorSize);

            var library = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath).GetComponent<CarVisuals>().Library;
            string[] only = (Env("CARBALANCE_ONLY") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var lanes = new List<Lane>();
            int reference = -1;
            for (int i = 0; i < library.Count; i++)
            {
                if (library[i].displayName == ReferenceCar) reference = i;
                if (!library.IsSelectable(i)) continue;
                if (only.Length > 0 && !only.Any(o => library[i].displayName.IndexOf(o.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                lanes.Add(new Lane { index = i, name = library[i].displayName });
            }
            Assert.IsNotEmpty(lanes, "no car to measure");
            Assert.GreaterOrEqual(reference, 0, "the reference car is in the library");
            for (int i = 0; i < lanes.Count; i++) lanes[i].car = Spawn(lanes[i].index, Straight(i, lanes.Count, 0f));

            int stepsPerFrame = int.TryParse(Env("CARBALANCE_SPEED"), out int s) ? Mathf.Clamp(s, 1, 10) : 5;
            Time.captureFramerate = Mathf.Max(1, Mathf.RoundToInt(1f / (Time.fixedDeltaTime * stepsPerFrame)));
            string outDir = Env("CARBALANCE_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Directory.GetCurrentDirectory(), "Recordings", "CarBalance");
            Directory.CreateDirectory(outDir);
            string label = Env("CARBALANCE_LABEL");
            if (string.IsNullOrEmpty(label)) label = "table";
            string[] variants = (Env("CARBALANCE_OVERRIDES") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (variants.Length == 0) variants = new string[] { null };
            try
            {
                foreach (string variant in variants)
                {
                    var overrides = ReadOverrides(variant);
                    foreach (var lane in lanes)
                    {
                        lane.m.Clear();
                        lane.tuning = Overridden(library[lane.index].tuning, overrides, lane.name);
                        lane.car.ApplyTuning(lane.tuning);
                    }
                    string name = variant == null ? label : label + "_" + Path.GetFileNameWithoutExtension(variant);
                    yield return Bench(lanes, reference, outDir, name);
                    Report(lanes, outDir, name);
                }
            }
            finally
            {
                Time.captureFramerate = 0;
            }
        }

        IEnumerator Bench(List<Lane> lanes, int reference, string outDir, string label)
        {
            string phases = Env("CARBALANCE_PHASES");
            bool Runs(string phase) => string.IsNullOrEmpty(phases) || phases.IndexOf(phase, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Runs("accel")) yield return Accel(lanes, outDir, label);
            if (Runs("prep")) yield return PreparedLaunch(lanes);
            if (Runs("brake")) yield return Brake(lanes);
            if (Runs("boost")) yield return Boost(lanes);
            if (Runs("skid")) yield return Skidpad(lanes);
            if (Runs("circle")) yield return Circle(lanes);
            if (Runs("turn")) yield return TurnIn(lanes);
            if (Runs("ram")) yield return Ram(lanes, reference);
            if (Runs("shove")) yield return Shove(lanes, reference);
            if (Runs("jump")) yield return Jump(lanes);
        }

        // ---- set-up ----

        static CarController Spawn(int model, Vector3 position, float yaw = 0f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
            var car = Object.Instantiate(prefab).GetComponent<CarController>();
            car.GetComponent<CarInput>().enabled = false;
            if (car.TryGetComponent(out LocalCarDriver driver)) driver.enabled = false;
            car.GetComponent<CarVisuals>().SetModel(model);
            car.Teleport(position, Quaternion.Euler(0f, yaw, 0f), true);
            return car;
        }

        static Vector3 Straight(int i, int count, float z) => Origin + new Vector3((i - (count - 1) * 0.5f) * LaneGap, 0.6f, z);

        static Vector3 Grid(int i, int count, float gap)
        {
            int side = Mathf.CeilToInt(Mathf.Sqrt(count));
            return Origin + new Vector3((i % side - (side - 1) * 0.5f) * gap, 0.6f, (i / side - (side - 1) * 0.5f) * gap);
        }

        static void Place(CarController car, Vector3 position, float yaw = 0f)
        {
            car.Teleport(position, Quaternion.Euler(0f, yaw, 0f), true);
            car.SetInput(0f, 0f, false, false);
        }

        static IEnumerator Steps(float seconds, Func<float, bool> step)
        {
            int n = Mathf.CeilToInt(seconds / Time.fixedDeltaTime);
            for (int i = 0; i <= n; i++)
            {
                if (!step(i * Time.fixedDeltaTime)) yield break;
                yield return Fixed;
            }
        }

        static IEnumerator Settle(float seconds = 1.2f)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime) yield return Fixed;
        }

        static bool At(float t, float moment) => Mathf.Abs(t - moment) < Time.fixedDeltaTime * 0.5f;

        // time the speed passed a mark, between two steps
        static void Cross(Lane lane, string key, float mark, float before, float now, float t)
        {
            if (lane.Has(key) || now < mark) return;
            float share = now > before ? Mathf.Clamp01((mark - before) / (now - before)) : 1f;
            lane[key] = t - Time.fixedDeltaTime * (1f - share);
        }

        static float Yaw(CarController car) => Mathf.DeltaAngle(0f, car.Body.rotation.eulerAngles.y);
        static float Tilt(CarController car) => Vector3.Angle(car.transform.up, Vector3.up);
        // flat out up to the speed, easing off over the half metre a second past it: every car settles just above it
        static float HoldSpeed(CarController car, float target) => Mathf.Clamp01((target + 0.5f - car.ForwardSpeed) * 2f);

        // ---- runs ----

        // flat out from rest: launch quality, 0-50 / 0-100 / 0-150, top speed
        IEnumerator Accel(List<Lane> lanes, string outDir, string label)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Straight(i, n, -1950f));
            yield return Settle();
            foreach (var lane in lanes) Statics(lane);
            string[] traced = (Env("CARBALANCE_TRACE") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var traces = lanes.Where(l => traced.Any(t => l.name.IndexOf(t.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                .ToDictionary(l => l, _ => new StringBuilder("t\tkmh\taccel\tslipDriven\tslipFree\ttread\tpitch\tyaw\tgear\tdrive\ttc\tfrontLoad\trearLoad\n"));
            var start = lanes.Select(l => l.car.Body.position).ToArray();
            var before = new float[n];
            var rollAt = Enumerable.Repeat(-1f, n).ToArray();
            float dt = Time.fixedDeltaTime;
            yield return Steps(34f, t =>
            {
                for (int i = 0; i < n; i++)
                {
                    var lane = lanes[i];
                    var car = lane.car;
                    float v = car.ForwardSpeed;
                    Cross(lane, "t50", V50, before[i], v, t);
                    Cross(lane, "t100", V100, before[i], v, t);
                    Cross(lane, "t150", V150, before[i], v, t);
                    if (rollAt[i] < 0f && v >= RollSpeed) rollAt[i] = t;
                    if (rollAt[i] >= 0f && At(t, rollAt[i] + 2.5f)) lane["roll_nb"] = v * 3.6f;
                    if (At(t, 1f)) lane["v1"] = v * 3.6f;
                    if (At(t, 2f)) lane["d2"] = car.Body.position.z - start[i].z;
                    if (At(t, 4f)) lane["d4"] = car.Body.position.z - start[i].z;
                    if (t <= 5f)
                    {
                        float driven = 0f, free = 0f, tread = 0f, frontLoad = 0f, rearLoad = 0f;
                        bool frontDown = false;
                        foreach (var wheel in car.Sim.Wheels)
                        {
                            if (wheel.IsSteerable) { frontDown |= wheel.IsGrounded; frontLoad += wheel.Load; }
                            else rearLoad += wheel.Load;
                            if (!wheel.IsGrounded) continue;
                            if (car.Sim.IsDriven(wheel.Source))
                            {
                                driven = Mathf.Max(driven, wheel.Slip);
                                tread = Mathf.Max(tread, wheel.SurfaceSpeed);
                            }
                            else free = Mathf.Max(free, Mathf.Abs(wheel.Slip));
                        }
                        lane.Max("slip_max", driven);
                        if (driven > 0.25f) lane.Add("spin_s", dt);
                        else lane.Add("spin_s", 0f);
                        lane.Add("tc_s", car.Sim.TractionControlActive ? dt : 0f);
                        lane.Add("lift_s", frontDown ? 0f : dt);
                        float pitch = Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                        lane.Max("pitch", pitch);
                        lane.Max("yaw", Mathf.Abs(Yaw(car)));
                        lane.Max("side", Mathf.Abs(car.Body.position.x - start[i].x));
                        if (traces.TryGetValue(lane, out var trace))
                            trace.Append(string.Format(CultureInfo.InvariantCulture,
                                "{0:0.00}\t{1:0.0}\t{2:0.00}\t{3:0.000}\t{4:0.000}\t{5:0.0}\t{6:0.00}\t{7:0.00}\t{8}\t{9:0.00}\t{10}\t{11:0}\t{12:0}\n",
                                t, v * 3.6f, (v - before[i]) / dt, driven, free, tread * 3.6f, pitch, Yaw(car), car.Gearbox.Gear,
                                car.Gearbox.DriveFactor, car.Sim.TractionControlActive ? 1 : 0, frontLoad, rearLoad));
                    }
                    before[i] = v;
                    car.SetInput(1f, 0f, false, false);
                }
                return true;
            });
            foreach (var lane in lanes) lane["vmax"] = lane.car.ForwardSpeed * 3.6f;
            foreach (var pair in traces)
                File.WriteAllText(Path.Combine(outDir, $"{label}_trace_{CarModelLibrary.Slug(pair.Key.name)}.tsv"), pair.Value.ToString());
        }

        // brake and gas held for 1.5 s (the burnout start), then the brake let go
        IEnumerator PreparedLaunch(List<Lane> lanes)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Straight(i, n, -1950f));
            yield return Settle();
            var start = lanes.Select(l => l.car.Body.position).ToArray();
            var before = new float[n];
            float dt = Time.fixedDeltaTime;
            yield return Steps(1.5f, t =>
            {
                for (int i = 0; i < n; i++)
                {
                    lanes[i].Max("p_creep", Vector3.Distance(lanes[i].car.Body.position, start[i]));
                    lanes[i].car.SetInput(1f, 0f, false, false, true);
                }
                return true;
            });
            for (int i = 0; i < n; i++) start[i] = lanes[i].car.Body.position;
            yield return Steps(7f, t =>
            {
                for (int i = 0; i < n; i++)
                {
                    var lane = lanes[i];
                    var car = lane.car;
                    float v = car.ForwardSpeed;
                    Cross(lane, "p_t50", V50, before[i], v, t);
                    Cross(lane, "p_t100", V100, before[i], v, t);
                    if (At(t, 2f)) lane["p_d2"] = car.Body.position.z - start[i].z;
                    if (t <= 5f)
                    {
                        float driven = 0f;
                        foreach (var wheel in car.Sim.Wheels)
                            if (wheel.IsGrounded && car.Sim.IsDriven(wheel.Source)) driven = Mathf.Max(driven, wheel.Slip);
                        lane.Add("p_spin", driven > 0.25f ? dt : 0f);
                        lane.Max("p_yaw", Mathf.Abs(Yaw(car)));
                        lane.Max("p_side", Mathf.Abs(car.Body.position.x - start[i].x));
                        lane.Max("p_pitch", Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg);
                    }
                    before[i] = v;
                    car.SetInput(1f, 0f, false, false);
                }
                return true;
            });
        }

        // full brake from 100 km/h
        IEnumerator Brake(List<Lane> lanes)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Straight(i, n, -1950f));
            yield return Settle();
            var state = new int[n];
            var from = new Vector3[n];
            var since = new float[n];
            yield return Steps(45f, t =>
            {
                bool busy = false;
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    if (state[i] == 0 && car.ForwardSpeed >= V100)
                    {
                        state[i] = 1;
                        from[i] = car.Body.position;
                        since[i] = t;
                    }
                    else if (state[i] == 1)
                    {
                        lanes[i].Max("brk_yaw", Mathf.Abs(Yaw(car)));
                        if (car.ForwardSpeed < 0.3f)
                        {
                            state[i] = 2;
                            lanes[i]["brk_d"] = Vector3.Distance(car.Body.position, from[i]);
                            lanes[i]["brk_t"] = t - since[i];
                        }
                    }
                    car.SetInput(state[i] == 0 ? 1f : state[i] == 1 ? -1f : 0f, 0f, false, false);
                    busy |= state[i] != 2;
                }
                return busy;
            });
        }

        // boost held from rest, and a full tank spent from a 72 km/h roll
        IEnumerator Boost(List<Lane> lanes)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Straight(i, n, -1950f));
            yield return Settle();
            var start = lanes.Select(l => l.car.Body.position).ToArray();
            var before = new float[n];
            yield return Steps(7f, t =>
            {
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    float v = car.ForwardSpeed;
                    Cross(lanes[i], "t50b", V50, before[i], v, t);
                    Cross(lanes[i], "t100b", V100, before[i], v, t);
                    if (At(t, 4f)) lanes[i]["d4b"] = car.Body.position.z - start[i].z;
                    lanes[i].Add("boost_s", car.IsBoosting ? Time.fixedDeltaTime : 0f);
                    before[i] = v;
                    car.SetInput(1f, 0f, false, true);
                }
                return true;
            });

            for (int i = 0; i < n; i++) Place(lanes[i].car, Straight(i, n, -1950f));
            yield return Settle();
            var rollAt = Enumerable.Repeat(-1f, n).ToArray();
            yield return Steps(30f, t =>
            {
                bool busy = false;
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    if (rollAt[i] < 0f && car.ForwardSpeed >= RollSpeed) rollAt[i] = t;
                    bool boosting = rollAt[i] >= 0f && t < rollAt[i] + 2.5f;
                    if (rollAt[i] >= 0f && At(t, rollAt[i] + 2.5f))
                    {
                        lanes[i]["roll_b"] = car.ForwardSpeed * 3.6f;
                        lanes[i]["roll_gain"] = lanes[i]["roll_b"] - lanes[i]["roll_nb"];
                    }
                    car.SetInput(1f, 0f, false, boosting);
                    busy |= rollAt[i] < 0f || t < rollAt[i] + 2.6f;
                }
                return busy;
            });
        }

        // a 30 m circle driven ever faster until the car runs wide: the speed it still held
        IEnumerator Skidpad(List<Lane> lanes)
        {
            int n = lanes.Count;
            const float gap = 130f;
            var centre = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                centre[i] = Grid(i, n, gap);
                Place(lanes[i].car, centre[i] + Vector3.left * SkidRadius);
            }
            yield return Settle();
            var integral = new float[n];
            var smoothed = new float[n];
            var best = new float[n];
            var done = new bool[n];
            float dt = Time.fixedDeltaTime;
            yield return Steps(75f, t =>
            {
                bool busy = false;
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    if (done[i]) { car.SetInput(0f, 0f, false, false); continue; }
                    Vector3 d = car.Body.position - centre[i];
                    d.y = 0f;
                    float r = Mathf.Max(0.1f, d.magnitude), error = r - SkidRadius;
                    Vector3 tangent = new Vector3(d.z, 0f, -d.x) / r, inward = -d / r;
                    float lead = Mathf.Atan(error / 9f);
                    Vector3 wanted = tangent * Mathf.Cos(lead) + inward * Mathf.Sin(lead);
                    Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up);
                    float heading = Vector3.SignedAngle(forward, wanted, Vector3.up) * Mathf.Deg2Rad;
                    float steer = 3.5f * heading + integral[i];
                    if (Mathf.Abs(steer) < 1f) integral[i] = Mathf.Clamp(integral[i] + 0.3f * error * dt, -1f, 1f);
                    float v = car.ForwardSpeed;
                    float target = Mathf.Min(10f + 0.5f * t, 38f);
                    smoothed[i] = Mathf.Lerp(smoothed[i], v, dt / 0.5f);
                    if (t > 4f && Mathf.Abs(error) < 2f) best[i] = Mathf.Max(best[i], smoothed[i]);
                    Vector3 velocity = car.Body.linearVelocity;
                    float slide = v > 3f ? Mathf.Abs(Mathf.Atan2(Vector3.Dot(velocity, car.transform.right), v)) * Mathf.Rad2Deg : 0f;
                    if (error > 6f || error < -8f || slide > 40f)
                    {
                        done[i] = true;
                        lanes[i]["skid_end"] = slide > 40f ? 2f : 1f; // 1 ran wide, 2 spun
                        continue;
                    }
                    lanes[i].Max("skid_tilt", Tilt(car));
                    car.SetInput(Mathf.Clamp((target - v) * 0.8f, 0f, 1f), Mathf.Clamp(steer, -1f, 1f), false, false);
                    busy = true;
                }
                return busy;
            });
            for (int i = 0; i < n; i++)
            {
                lanes[i]["skid_v"] = best[i] * 3.6f;
                lanes[i]["skid_g"] = best[i] * best[i] / SkidRadius / UnityEngine.Physics.gravity.magnitude;
                if (!lanes[i].Has("skid_end")) lanes[i]["skid_end"] = 0f; // never lost it: out of power
            }
        }

        // gas and full lock held from rest: the circle it settles into
        IEnumerator Circle(List<Lane> lanes)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Grid(i, n, 130f));
            yield return Settle();
            var speed = new float[n];
            var turn = new float[n];
            int samples = 0;
            yield return Steps(10f, t =>
            {
                if (t >= 7f) samples++;
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    if (t >= 7f)
                    {
                        speed[i] += car.Body.linearVelocity.magnitude;
                        turn[i] += car.Body.angularVelocity.y;
                    }
                    lanes[i].Max("circ_tilt", Tilt(car));
                    car.SetInput(1f, 1f, false, false);
                }
                return true;
            });
            for (int i = 0; i < n; i++)
            {
                float v = speed[i] / samples, w = turn[i] / samples;
                lanes[i]["circ_v"] = v * 3.6f;
                lanes[i]["circ_r"] = Mathf.Abs(w) > 0.01f ? v / Mathf.Abs(w) : float.NaN;
                lanes[i]["circ_g"] = v * Mathf.Abs(w) / UnityEngine.Physics.gravity.magnitude;
                if (w < 0f) Debug.LogWarning($"[CarBalance] {lanes[i].name}: steer +1 turned left");
            }
        }

        // 72 km/h, then gas and full lock: time and road used to turn a right angle
        IEnumerator TurnIn(List<Lane> lanes)
        {
            int n = lanes.Count;
            for (int i = 0; i < n; i++) Place(lanes[i].car, Grid(i, n, 220f) + new Vector3(-40f, 0f, -90f));
            yield return Settle();
            var state = new int[n];
            var from = new Vector3[n];
            var since = new float[n];
            yield return Steps(40f, t =>
            {
                bool busy = false;
                for (int i = 0; i < n; i++)
                {
                    var car = lanes[i].car;
                    if (state[i] == 0)
                    {
                        car.SetInput(HoldSpeed(car, TurnSpeed), 0f, false, false);
                        if (car.ForwardSpeed >= TurnSpeed)
                        {
                            state[i] = 1;
                            from[i] = car.Body.position;
                            since[i] = t;
                        }
                    }
                    else if (state[i] == 1)
                    {
                        car.SetInput(1f, 1f, false, false);
                        lanes[i].Max("turn_tilt", Tilt(car));
                        if (Yaw(car) >= 90f || t - since[i] > 8f)
                        {
                            state[i] = 2;
                            lanes[i]["t90"] = t - since[i];
                            lanes[i]["adv90"] = car.Body.position.z - from[i].z;
                            lanes[i]["v90"] = car.Body.linearVelocity.magnitude * 3.6f;
                        }
                    }
                    else car.SetInput(0f, 0f, false, false);
                    busy |= state[i] != 2;
                }
                return busy;
            });
        }

        // T-bone at 54 km/h, off the gas at contact: how far it shoves a parked reference car, then how far the reference shoves it
        IEnumerator Ram(List<Lane> lanes, int reference)
        {
            int n = lanes.Count;
            var others = new CarController[n];
            for (int i = 0; i < n; i++) others[i] = Spawn(reference, Straight(i, n, 150f), 90f);
            for (int pass = 0; pass < 2; pass++)
            {
                var rammers = new CarController[n];
                var victims = new CarController[n];
                for (int i = 0; i < n; i++)
                {
                    rammers[i] = pass == 0 ? lanes[i].car : others[i];
                    victims[i] = pass == 0 ? others[i] : lanes[i].car;
                    Place(rammers[i], Straight(i, n, 0f));
                    Place(victims[i], Straight(i, n, 150f), 90f);
                }
                yield return Settle();
                var start = victims.Select(v => v.Body.position).ToArray();
                var hitAt = Enumerable.Repeat(-1f, n).ToArray();
                int p = pass;
                yield return Steps(26f, t =>
                {
                    bool busy = false;
                    for (int i = 0; i < n; i++)
                    {
                        var rammer = rammers[i];
                        var victim = victims[i];
                        float gap = victim.Body.position.z - rammer.Body.position.z - rammer.BodyBounds.max.z - victim.BodyBounds.extents.x;
                        if (hitAt[i] < 0f && gap < 0.6f) hitAt[i] = t;
                        rammer.SetInput(hitAt[i] < 0f ? HoldSpeed(rammer, RamSpeed) : 0f, 0f, false, false);
                        victim.SetInput(0f, 0f, false, false);
                        if (hitAt[i] >= 0f)
                        {
                            if (p == 0 && At(t, hitAt[i] + 0.6f)) lanes[i]["ram_keep"] = rammer.ForwardSpeed / RamSpeed * 100f;
                            if (p == 1) lanes[i].Max("ram_tilt", Tilt(victim));
                            if (At(t, hitAt[i] + 5f)) lanes[i][p == 0 ? "ram_push" : "ram_taken"] = victim.Body.position.z - start[i].z;
                        }
                        busy |= hitAt[i] < 0f || t < hitAt[i] + 5.1f;
                    }
                    return busy;
                });
            }
            foreach (var other in others) Object.Destroy(other.gameObject);
            yield return null;
        }

        // nose to nose with the reference car, both flat out for five seconds: metres gained
        IEnumerator Shove(List<Lane> lanes, int reference)
        {
            int n = lanes.Count;
            var others = new CarController[n];
            for (int i = 0; i < n; i++)
            {
                Place(lanes[i].car, Straight(i, n, 0f));
                others[i] = Spawn(reference, Straight(i, n, 12f), 180f);
            }
            yield return Settle(0.3f);
            for (int i = 0; i < n; i++)
                Place(others[i], Straight(i, n, lanes[i].car.BodyBounds.max.z + others[i].BodyBounds.max.z + 0.4f), 180f);
            yield return Settle();
            var start = lanes.Select(l => l.car.Body.position).ToArray();
            yield return Steps(5f, t =>
            {
                for (int i = 0; i < n; i++)
                {
                    lanes[i].car.SetInput(1f, 0f, false, false);
                    others[i].SetInput(1f, 0f, false, false);
                    lanes[i].Max("shove_tilt", Tilt(lanes[i].car));
                }
                return true;
            });
            for (int i = 0; i < n; i++) lanes[i]["shove"] = lanes[i].car.Body.position.z - start[i].z;
            foreach (var other in others) Object.Destroy(other.gameObject);
            yield return null;
        }

        // the Playground's small ramp (12 degrees, 10 m) taken at 72 km/h, hands off in the air
        IEnumerator Jump(List<Lane> lanes)
        {
            int n = lanes.Count;
            const float rampZ = 0f, slope = 12f, length = 10f;
            var ramps = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                Place(lanes[i].car, Straight(i, n, rampZ - 130f));
                var ramp = ramps[i] = GameObject.CreatePrimitive(PrimitiveType.Cube);
                float rad = slope * Mathf.Deg2Rad;
                Vector3 foot = Straight(i, n, rampZ);
                foot.y = Origin.y;
                Vector3 top = foot + new Vector3(0f, Mathf.Sin(rad), Mathf.Cos(rad)) * (length * 0.5f);
                ramp.transform.SetPositionAndRotation(top - new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad)) * 0.2f, Quaternion.Euler(-slope, 0f, 0f));
                ramp.transform.localScale = new Vector3(8f, 0.4f, length);
            }
            yield return Settle();
            var state = new int[n]; // 0 run-up, 1 on the ramp, 2 flying, 3 landed
            var from = new Vector3[n];
            var since = new float[n];
            var takeoff = new float[n];
            yield return Steps(30f, t =>
            {
                bool busy = false;
                for (int i = 0; i < n; i++)
                {
                    var lane = lanes[i];
                    var car = lane.car;
                    float z = car.Body.position.z - Origin.z;
                    if (state[i] == 0 && z + car.BodyBounds.max.z > rampZ) state[i] = 1;
                    else if (state[i] == 1 && car.GroundedWheelCount == 0 && z > rampZ + length * 0.5f)
                    {
                        state[i] = 2;
                        from[i] = car.Body.position;
                        takeoff[i] = car.Body.linearVelocity.magnitude;
                        lane["jump_v"] = takeoff[i] * 3.6f;
                    }
                    else if (state[i] == 2)
                    {
                        lane.Max("jump_h", car.Body.position.y - from[i].y);
                        if (car.GroundedWheelCount >= 2)
                        {
                            state[i] = 3;
                            since[i] = t;
                            lane["jump_d"] = car.Body.position.z - from[i].z;
                            lane["land_pitch"] = Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                        }
                    }
                    else if (state[i] == 3)
                    {
                        lane.Max("land_tilt", Tilt(car));
                        if (At(t, since[i] + 1f)) lane["land_keep"] = car.ForwardSpeed / Mathf.Max(1f, takeoff[i]) * 100f;
                    }
                    car.SetInput(state[i] == 0 ? HoldSpeed(car, JumpSpeed) : 0f, 0f, false, false);
                    busy |= state[i] < 3 || t < since[i] + 2.5f;
                }
                return busy;
            });
            foreach (var ramp in ramps) Object.Destroy(ramp);
            yield return null;
        }

        // ---- still measurements ----

        static void Statics(Lane lane)
        {
            var car = lane.car;
            lane["mass"] = car.Body.mass;
            lane["com"] = car.Body.worldCenterOfMass.y - Origin.y;
            float front = 0f, total = 0f, frontZ = 0f, rearZ = 0f, track = 0f;
            foreach (var wheel in car.Sim.Wheels)
            {
                total += wheel.Load;
                if (wheel.IsSteerable) { front += wheel.Load; frontZ += wheel.LocalCenter.z * 0.5f; }
                else rearZ += wheel.LocalCenter.z * 0.5f;
                track = Mathf.Max(track, Mathf.Abs(wheel.LocalCenter.x) * 2f);
            }
            lane["front"] = total > 0f ? front / total * 100f : float.NaN;
            lane["wheelbase"] = frontZ - rearZ;
            lane["track"] = track;
            lane["wheel_r"] = car.WheelRadius;

            Bounds collider = car.BodyBounds;
            lane["col_l"] = collider.size.z;
            lane["col_w"] = collider.size.x;
            lane["col_top"] = collider.max.y;
            if (!VisualBounds(car, out Bounds visual)) return;
            lane["vis_l"] = visual.size.z;
            lane["vis_w"] = visual.size.x;
            lane["vis_top"] = visual.max.y;
            lane["hit_l"] = collider.size.z / visual.size.z * 100f;
            lane["hit_w"] = collider.size.x / visual.size.x * 100f;
            lane["hit_top"] = collider.max.y - visual.max.y;
            lane["hit_front"] = collider.max.z - visual.max.z;
            lane["hit_back"] = visual.min.z - collider.min.z;
        }

        // what is drawn (body and wheels, no lamp shells), car space
        static bool VisualBounds(CarController car, out Bounds bounds)
        {
            bounds = default;
            var body = car.transform.Find("Body");
            if (!body) return false;
            var lampRig = body.Find("LampRig");
            Matrix4x4 toCar = car.transform.worldToLocalMatrix;
            bool any = false;
            Bounds found = default;
            void Take(Vector3 world)
            {
                Vector3 p = toCar.MultiplyPoint3x4(world);
                if (any) found.Encapsulate(p);
                else found = new Bounds(p, Vector3.zero);
                any = true;
            }
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                if (lampRig && renderer.transform.IsChildOf(lampRig)) continue;
                if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
                if (renderer.name.Contains("Lamp") || renderer.name.Contains("Beam") || renderer.name.Contains("Glow")) continue;
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    var baked = new Mesh();
                    skin.BakeMesh(baked, true);
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    foreach (var v in baked.vertices) Take(toWorld.MultiplyPoint3x4(v));
                    Object.Destroy(baked);
                }
                else if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh && filter.sharedMesh.isReadable)
                {
                    Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                    foreach (var v in filter.sharedMesh.vertices) Take(toWorld.MultiplyPoint3x4(v));
                }
                else
                {
                    Take(renderer.bounds.min);
                    Take(renderer.bounds.max);
                }
            }
            bounds = found;
            return any;
        }

        // ---- trial tunings ----

        static Dictionary<string, Dictionary<string, string>> ReadOverrides(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(path)) return result;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                int bar = line.IndexOf('|');
                if (line.Length == 0 || line[0] == '#' || bar < 0) continue;
                var fields = new Dictionary<string, string>();
                foreach (string pair in line.Substring(bar + 1).Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = pair.IndexOf('=');
                    if (eq > 0) fields[pair.Substring(0, eq)] = pair.Substring(eq + 1);
                }
                result[line.Substring(0, bar).Trim()] = fields;
            }
            return result;
        }

        static CarTuning Overridden(CarTuning source, Dictionary<string, Dictionary<string, string>> overrides, string name)
        {
            var tuning = JsonUtility.FromJson<CarTuning>(JsonUtility.ToJson(source ?? new CarTuning()));
            foreach (string key in new[] { "*", name })
            {
                if (!overrides.TryGetValue(key, out var fields)) continue;
                foreach (var pair in fields)
                {
                    var field = typeof(CarTuning).GetField(pair.Key, BindingFlags.Instance | BindingFlags.Public);
                    if (field == null) { Debug.LogWarning($"[CarBalance] {name}: no tuning field {pair.Key}"); continue; }
                    if (field.FieldType == typeof(float)) field.SetValue(tuning, float.Parse(pair.Value, CultureInfo.InvariantCulture));
                    else if (field.FieldType == typeof(int)) field.SetValue(tuning, int.Parse(pair.Value, CultureInfo.InvariantCulture));
                }
            }
            return tuning;
        }

        // ---- the table ----

        static void Report(List<Lane> lanes, string outDir, string label)
        {
            var keys = new List<string>();
            foreach (var lane in lanes)
                foreach (string key in lane.m.Keys)
                    if (!keys.Contains(key)) keys.Add(key);
            var tsv = new StringBuilder("car\tfrontDriveShare\tgearCount\tshiftTime\t" + string.Join("\t", keys) + "\n");
            foreach (var lane in lanes)
                tsv.Append(lane.name).Append('\t')
                    .Append(lane.tuning.frontDriveShare.ToString("0.##", CultureInfo.InvariantCulture)).Append('\t')
                    .Append(lane.tuning.gearCount).Append('\t')
                    .Append(lane.tuning.shiftTime.ToString("0.##", CultureInfo.InvariantCulture)).Append('\t')
                    .Append(string.Join("\t", keys.Select(k => lane[k].ToString("0.###", CultureInfo.InvariantCulture)))).Append('\n');
            File.WriteAllText(Path.Combine(outDir, label + ".tsv"), tsv.ToString());

            var shown = Columns.Where(c => lanes.Any(l => l.Has(c.key))).ToArray();
            const int nameWidth = 18;
            string Cell(string text) => text.PadLeft(7);
            var table = new StringBuilder();
            table.Append("car".PadRight(nameWidth)).Append(string.Concat(shown.Select(c => Cell(c.head)))).Append('\n');
            foreach (var lane in lanes)
                table.Append(Clip(lane.name, nameWidth).PadRight(nameWidth))
                    .Append(string.Concat(shown.Select(c => Cell(Number(lane[c.key], c.format))))).Append('\n');
            var medians = shown.ToDictionary(c => c.key, c => Median(lanes.Select(l => l[c.key])));
            table.Append("MEDIAN".PadRight(nameWidth)).Append(string.Concat(shown.Select(c => Cell(Number(medians[c.key], c.format))))).Append('\n');
            table.Append("min %".PadRight(nameWidth)).Append(string.Concat(shown.Select(c =>
                Cell(Number((lanes.Min(l => Finite(l[c.key], float.MaxValue)) / medians[c.key] - 1f) * 100f, "0"))))).Append('\n');
            table.Append("max %".PadRight(nameWidth)).Append(string.Concat(shown.Select(c =>
                Cell(Number((lanes.Max(l => Finite(l[c.key], float.MinValue)) / medians[c.key] - 1f) * 100f, "0"))))).Append('\n');

            // per car: how far each judged number sits from the median, as an advantage (+) or handicap (-), in percent
            table.Append("\nadvantage over the median, % (+ better); over 10 % is marked\n");
            var judged = shown.Where(c => c.better != 0).ToArray();
            table.Append("car".PadRight(nameWidth)).Append(string.Concat(judged.Select(c => Cell(c.head)))).Append(Cell("sum")).Append('\n');
            foreach (var lane in lanes)
            {
                table.Append(Clip(lane.name, nameWidth).PadRight(nameWidth));
                float sum = 0f;
                foreach (var c in judged)
                {
                    float value = lane[c.key], median = medians[c.key];
                    if (float.IsNaN(value) || float.IsNaN(median) || Mathf.Abs(median) < 1e-4f) { table.Append(Cell("-")); continue; }
                    float edge = (value / median - 1f) * 100f * c.better;
                    sum += edge;
                    table.Append(Cell((Mathf.Abs(edge) > 10f ? "*" : "") + edge.ToString("+0;-0", CultureInfo.InvariantCulture)));
                }
                table.Append(Cell(sum.ToString("+0;-0", CultureInfo.InvariantCulture))).Append('\n');
            }
            string text = table.ToString();
            File.WriteAllText(Path.Combine(outDir, label + ".txt"), text);
            Debug.Log($"[CarBalance] {label} ({lanes.Count} cars)\n{text}");
        }

        static string Clip(string text, int width) => text.Length < width ? text : text.Substring(0, width - 1);
        static float Finite(float value, float otherwise) => float.IsNaN(value) || float.IsInfinity(value) ? otherwise : value;
        static string Number(float value, string format) =>
            float.IsNaN(value) || float.IsInfinity(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        static float Median(IEnumerable<float> values)
        {
            var sorted = values.Where(v => !float.IsNaN(v) && !float.IsInfinity(v)).OrderBy(v => v).ToList();
            if (sorted.Count == 0) return float.NaN;
            return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) * 0.5f;
        }
    }
}
#endif
