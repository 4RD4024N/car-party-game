using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace CarParty.EditorTools
{
    /// <summary>What a changed car costs the frame it is built in, step by step, and what a piece cut off it costs.
    /// -batchmode -executeMethod CarParty.EditorTools.CarBuildBench.Batch</summary>
    public static class CarBuildBench
    {
        const string CarPrefab = "Assets/_Game/Prefabs/Cars/Car.prefab";
        static readonly string[] Steps = { "Car build", "Car build: model", "Car build: parts", "Car build: trim", "Car build: plates", "Car build: bind",
            "Car build: wheel mesh", "Car build: tyres", "Car build: arches", "Car build: kit", "Car build: damage" };
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        public static void Batch()
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefab));
            var car = go.GetComponent<CarVisuals>();
            car.DressInEditor = true;
            var damage = go.TryGetComponent(out CarDamage had) ? had : go.AddComponent<CarDamage>();
            var breakaway = go.TryGetComponent(out CarBreakaway loose) ? loose : go.AddComponent<CarBreakaway>();
            typeof(CarBreakaway).GetMethod("Awake", Any).Invoke(breakaway, null);
            var measure = typeof(WheelBlur).GetMethods(Any).First(m => m.Name == "MeasureRim" && m.GetParameters()[1].ParameterType == typeof(Renderer));
            var watch = new Stopwatch();
            var sums = new SortedDictionary<string, List<double>>(StringComparer.Ordinal);
            void Note(string what, double ms)
            {
                if (!sums.TryGetValue(what, out var list)) sums[what] = list = new List<double>();
                list.Add(ms);
            }
            double Time(Action act)
            {
                watch.Restart();
                act();
                return watch.Elapsed.TotalMilliseconds;
            }
            void Wait(int model, CarKit kit)
            {
                while (!car.WheelsReady(model, kit)) System.Threading.Thread.Sleep(1);
            }
            var recorders = Steps.ToDictionary(s => s, s => ProfilerRecorder.StartNew(new ProfilerCategory("Scripts"), s, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.StartImmediately));
            for (int round = 0; round < 2; round++)
                for (int model = 0; model < car.Library.Count; model++)
                {
                    if (!car.Library[model].model) continue;
                    string pass = round == 0 ? "first" : "again";
                    var kit = car.Kit;
                    var look = new CarVisuals.Look { model = model, color = Color.red, finish = PaintFinish.Metallic, rimColor = 2, hat = 1, kit = kit, plate = "BENCH" };
                    Wait(model, kit);
                    var before = recorders.ToDictionary(r => r.Key, r => r.Value.CurrentValue);
                    double whole = Time(() => car.SetLook(look));
                    foreach (var r in recorders) Note($"{pass} | step {r.Key}", (r.Value.CurrentValue - before[r.Key]) / 1e6);
                    Note($"{pass} | set look", whole);
                    var body = go.transform.Find("Body");
                    // the last car's copies: Destroy in edit mode only writes an error, which would be timed with it
                    var bound = (System.Collections.IList)typeof(CarDamage).GetField("parts", Any).GetValue(damage);
                    foreach (var part in bound)
                        if (part.GetType().GetField("mesh", Any).GetValue(part) is Mesh copy && copy) UnityEngine.Object.DestroyImmediate(copy);
                    bound.Clear();
                    Note($"{pass} | damage bind", Time(() => damage.Bind(body, car.Library[model].wheelNodes)));
                    Note($"{pass} | rim measure x4", Time(() =>
                    {
                        foreach (string node in car.Library[model].wheelNodes)
                        {
                            var filter = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == node)?.GetComponentInChildren<MeshFilter>();
                            if (filter) measure.Invoke(null, new object[] { filter.sharedMesh, filter.GetComponent<Renderer>(), filter.sharedMesh.bounds.center, 1f, 0f, 0f });
                        }
                    }));
                    typeof(CarBreakaway).GetField("body", Any).SetValue(breakaway, body);
                    var holders = (System.Collections.IList)typeof(CarBreakaway).GetField("holders", Any).GetValue(breakaway);
                    holders.Clear();
                    Note($"{pass} | loose parts gathered", Time(() => typeof(CarBreakaway).GetMethod("Gather", Any).Invoke(breakaway, null)));
                    foreach (var p in (System.Collections.IList)typeof(CarDamage).GetField("panels", Any).GetValue(damage))
                    {
                        if (p.GetType().GetField("nodes", Any).GetValue(p) == null) continue;
                        GameObject piece = null;
                        Note($"{pass} | panel copied off", Time(() => piece = (GameObject)typeof(CarDamage).GetMethod("CopyNodes", Any).Invoke(damage, new object[] { p, Vector3.zero })));
                        if (piece) UnityEngine.Object.DestroyImmediate(piece);
                    }
                    var parts = (System.Collections.IList)typeof(CarDamage).GetField("parts", Any).GetValue(damage);
                    foreach (var part in parts) Note($"{pass} | one part gets its own mesh", Time(() => part.GetType().GetMethod("Own", Any)?.Invoke(part, null)));
                    if (holders.Count == 0) continue;
                    var extract = typeof(CarBreakaway).GetMethod("Extract", Any);
                    foreach (var h in holders)
                    {
                        // a part with no loose shell of its own
                        var shells = h.GetType().GetProperty("Shells", Any).GetValue(h);
                        if (((Array)shells.GetType().GetField("pieces", Any).GetValue(shells)).Length == 0) continue;
                        Note($"{pass} | loose part cut", Time(() => extract.Invoke(breakaway, new object[] { h, 0, null })));
                    }
                }
            foreach (var pair in sums)
            {
                var sorted = pair.Value.OrderBy(v => v).ToList();
                Debug.Log($"[CarBuildBench] {pair.Key}: middle {sorted[sorted.Count / 2]:0.00} ms, worst {sorted[^1]:0.0} ms, of {sorted.Count}");
            }
            foreach (var r in recorders.Values) r.Dispose();
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
