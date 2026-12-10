#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Profiling;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Not a check: eight bots play each mode in real time while the editor profiler records; writes per-mode frame cost,
    /// GC, draw calls, the worst load hitch and the scripts that cost or allocate most to Recordings/Perf/perf_{PERF_LABEL}.txt.
    /// Run alone, with graphics: -testFilter CarParty.Tests.PerfSweep. Env: PERF_MODES (comma list of mode class names), PERF_LABEL.
    /// </summary>
    [Explicit, Category("Perf")]
    public class PerfSweep
    {
        const float WarmSeconds = 3f;
        const int Frames = 240;
        static readonly string Folder = Path.GetFullPath("Recordings/Perf");

        GameManager gm;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator Sweep()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            var wanted = (Environment.GetEnvironmentVariable("PERF_MODES") ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            string label = Environment.GetEnvironmentVariable("PERF_LABEL") is { Length: > 0 } l ? l : DateTime.Now.ToString("MMdd_HHmm");
            var report = new StringBuilder();
            report.AppendLine($"PerfSweep {label}  {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} | editor play mode, 8 bots, {Frames} frames per mode");

            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(7);
            float wait = 0f;
            while (!(NetworkPlayer.All.Count == 8 && GameManager.Instance && GameManager.Instance.IsSpawned) && wait < 30f) { wait += Time.unscaledDeltaTime; yield return null; }
            gm = GameManager.Instance;
            Assert.IsTrue(gm, "no GameManager");
            MakeLocalABot();
            var rules = gm.Rules;
            rules.Points = MatchRules.MaxPoints;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);

            using var drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using var gcFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");

            var modes = gm.Modes.ToList();
            for (int index = 0; index < modes.Count; index++)
            {
                var mode = modes[index];
                string name = mode.GetType().Name;
                if (wanted.Count > 0 && !wanted.Contains(name)) continue;

                yield return Until(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                if (Environment.GetEnvironmentVariable("PERF_MAP") is { Length: > 0 } onlyMap)
                    mode.GetType().GetField("onlyMap", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(mode, onlyMap);
                gm.SelectMode(index);
                yield return null;
                float hitch = 0f;
                gm.RequestStartMatch();
                float t = 0f;
                while (gm.State != GameState.Playing && t < 90f)
                {
                    hitch = Mathf.Max(hitch, Time.unscaledDeltaTime);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (gm.State != GameState.Playing)
                {
                    report.AppendLine($"\n## {name}: never reached Playing");
                    continue;
                }
                for (float w = 0f; w < WarmSeconds; w += Time.unscaledDeltaTime) yield return null;

                ProfilerDriver.ClearAllFrames();
                ProfilerDriver.profileEditor = false;
                ProfilerDriver.enabled = true;
                var frameMs = new List<float>();
                double draws = 0, batch = 0, gc = 0;
                for (int f = 0; f < Frames; f++)
                {
                    yield return null;
                    frameMs.Add(Time.unscaledDeltaTime * 1000f);
                    draws += drawCalls.LastValue;
                    batch += batches.LastValue;
                    gc += gcFrame.LastValue;
                }
                ProfilerDriver.enabled = false;
                string map = gm.Mode ? gm.Mode.MapKey : "?";
                frameMs.Sort();
                report.AppendLine($"\n## {name} on {map}");
                report.AppendLine($"frame ms avg {frameMs.Average():F2}  p95 {frameMs[(int)(Frames * 0.95f)]:F2}  max {frameMs[^1]:F2} | " +
                                  $"GC {gc / Frames / 1024:F1} KB/frame | draw calls {draws / Frames:F0} | batches {batch / Frames:F0} | load hitch {hitch * 1000f:F0} ms");
                Analyse(report);
                if (Environment.GetEnvironmentVariable("PERF_GPU") == "1" && Camera.main) yield return GpuBreakdown.Run(Camera.main, report);
                Debug.Log($"[PerfSweep] {name} done");

                gm.RequestEndMatch();
                yield return Until(() => gm.State == GameState.Lobby, 30f);
            }
            string file = Path.Combine(Folder, $"perf_{label}.txt");
            File.WriteAllText(file, report.ToString());
            Debug.Log("[PerfSweep] wrote " + file + "\n" + report);
        }

        // script markers (and their children) summed over the recorded frames: time and GC per frame
        static void Analyse(StringBuilder report)
        {
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (first < 0 || last < first)
            {
                report.AppendLine("(no profiler frames)");
                return;
            }
            var time = new Dictionary<string, double>();
            var alloc = new Dictionary<string, double>();
            // with -deepprofiling: every GC.Alloc sample charged to the method that made it
            var allocBy = new Dictionary<string, double>();
            bool deep = ProfilerDriver.deepProfiling;
            int frames = 0;
            var children = new List<int>();
            var stack = new Stack<int>();
            var deepStack = new Stack<(int id, string parent)>();
            for (int frame = first; frame <= last; frame++)
            {
                using var view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                    HierarchyFrameDataView.columnTotalTime, false);
                if (view == null || !view.valid) continue;
                frames++;
                if (deep)
                {
                    // charged to the innermost game method above it, with the engine call that allocated
                    deepStack.Clear();
                    deepStack.Push((view.GetRootItemID(), ""));
                    var engineCall = new Dictionary<int, string>();
                    while (deepStack.Count > 0)
                    {
                        var (id, owner) = deepStack.Pop();
                        string itemName = view.GetItemName(id);
                        if (itemName == "GC.Alloc")
                        {
                            string key = owner + "  <- " + engineCall.GetValueOrDefault(id, "?");
                            allocBy[key] = allocBy.GetValueOrDefault(key) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                            continue;
                        }
                        if (view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory) <= 0f) continue;
                        string next = itemName.Contains("CarParty") ? Short(itemName) : owner;
                        children.Clear();
                        view.GetItemChildren(id, children);
                        foreach (int c in children)
                        {
                            if (!itemName.Contains("CarParty")) engineCall[c] = Short(itemName);
                            deepStack.Push((c, next));
                        }
                    }
                }
                stack.Clear();
                stack.Push(view.GetRootItemID());
                while (stack.Count > 0)
                {
                    int id = stack.Pop();
                    string itemName = view.GetItemName(id);
                    bool script = itemName.Contains("CarParty") || itemName.Contains("Netcode") || itemName.StartsWith("Toolkit");
                    if (script)
                    {
                        time[itemName] = time.GetValueOrDefault(itemName) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                        alloc[itemName] = alloc.GetValueOrDefault(itemName) + view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                        continue; // children are inside the total
                    }
                    children.Clear();
                    view.GetItemChildren(id, children);
                    foreach (int c in children) stack.Push(c);
                }
            }
            if (frames == 0) return;
            report.AppendLine("  top time (ms/frame):");
            foreach (var kv in time.OrderByDescending(kv => kv.Value).Take(10))
                report.AppendLine($"    {kv.Value / frames,7:F3}  {kv.Key}");
            report.AppendLine("  top GC (KB/frame):");
            foreach (var kv in alloc.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Take(10))
                report.AppendLine($"    {kv.Value / frames / 1024,7:F2}  {kv.Key}");
            if (allocBy.Count == 0) return;
            report.AppendLine("  allocating methods (KB/frame, deep profile):");
            foreach (var kv in allocBy.OrderByDescending(kv => kv.Value).Take(20))
                report.AppendLine($"    {kv.Value / frames / 1024,7:F2}  {kv.Key}");
        }

        static string Short(string name)
        {
            int bang = name.IndexOf(".dll!", StringComparison.Ordinal);
            return (bang >= 0 ? name.Substring(bang + 5) : name).Replace(" [Invoke]", "");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            ProfilerDriver.enabled = false;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
            SessionManager.LastError = null;
        }

        static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            var input = local.GetComponent<CarParty.Cars.CarInput>();
            if (input) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }
    }
}
#endif
