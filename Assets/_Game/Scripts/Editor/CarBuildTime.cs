using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using UnityEditor;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>What the slow parts of building a car cost, model by model, without the game running:
    /// -executeMethod CarParty.EditorTools.CarBuildTime.Measure. First: a model not met yet; again: the same model once more.</summary>
    public static class CarBuildTime
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Measure()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Cars/Car.prefab");
            var type = typeof(CarVisuals);
            var log = new StringBuilder("[CarBuildTime] ms, first / again\n");
            var sums = new Dictionary<string, (double first, double again)>();
            var clock = new System.Diagnostics.Stopwatch();
            var library = (CarModelLibrary)type.GetField("library", Any).GetValue(prefab.GetComponent<CarVisuals>());
            for (int model = -1; model < library.Count; model++)
            {
                // the first car pays for the JIT: left out
                var entry = library[Mathf.Max(0, model)];
                var line = new StringBuilder(entry.model.name.PadRight(24));
                var firsts = new Dictionary<string, double>();
                for (int round = 0; round < 2; round++)
                {
                    var car = UnityEngine.Object.Instantiate(prefab);
                    var visuals = car.GetComponent<CarVisuals>();
                    type.GetField("model", Any).SetValue(visuals, Mathf.Max(0, model));
                    void Time(string name, Action act)
                    {
                        clock.Restart();
                        act();
                        double ms = clock.Elapsed.TotalMilliseconds;
                        if (round == 0) { firsts[name] = ms; return; }
                        line.Append($"  {name} {firsts[name]:0.0}/{ms:0.0}");
                        if (model < 0) return;
                        sums.TryGetValue(name, out var sum);
                        sums[name] = (sum.first + firsts[name], sum.again + ms);
                    }
                    Time("build", visuals.Build);
                    var body = (Transform)type.GetField("body", Any).GetValue(visuals);
                    var placing = type.GetMethod("MeasureKit", Any);
                    Time("kit places", () => placing.Invoke(visuals, new object[] { entry }));
                    var wheels = type.GetMethod("FitWheels", Any);
                    Time("kit wheels", () => wheels.Invoke(visuals, new object[] { entry, 1, 2 }));
                    // stock wheels again
                    visuals.Build();
                    body = (Transform)type.GetField("body", Any).GetValue(visuals);
                    // the same for a car that waits for its wheels: what it still costs in a frame at most
                    var kit = default(CarKit).With(KitSlot.RimStyle, KitRims.FirstModel + 1).With(KitSlot.Tyre, 1);
                    double worst = 0;
                    for (bool ready = false; !ready; System.Threading.Thread.Sleep(4))
                    {
                        clock.Restart();
                        ready = visuals.WheelsReady(Mathf.Max(0, model), kit);
                        worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds);
                    }
                    Time("wheels made ahead", () => wheels.Invoke(visuals, new object[] { entry, kit.RimStyle, kit.Tyre }));
                    if (round == 0) line.Append($"  worst frame ahead {worst:0.0}");
                    var damage = car.GetComponent<CarDamage>() ? car.GetComponent<CarDamage>() : car.AddComponent<CarDamage>();
                    Time("damage", () => damage.Bind(body, entry.wheelNodes));
                    Time("damage again", () => damage.Bind(body, entry.wheelNodes));
                    UnityEngine.Object.DestroyImmediate(car);
                }
                log.AppendLine(line.ToString());
            }
            log.AppendLine("AVERAGE " + string.Join("  ", sums.Select(s => $"{s.Key} {s.Value.first / library.Count:0.0}/{s.Value.again / library.Count:0.0}")));
            Debug.Log(log.ToString());
        }
    }
}
