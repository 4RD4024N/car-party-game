#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>
    /// Taç Kapma on each of its maps, four bots for ~22 s each: the map asked for loads, the ring is set, bots reach it
    /// and hold the crown, falls are caught. Log only (no stills): Recordings/Wave2/hill/hill_playtest.txt.
    /// Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class HillMapsPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("HILL_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/hill");
        // HILL_ONLY: only the maps whose names hold one of these (comma separated); HILL_TICKS: frames between position lines.
        static readonly string[] Only = (Environment.GetEnvironmentVariable("HILL_ONLY") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries);
        static readonly int TraceTicks = int.TryParse(Environment.GetEnvironmentVariable("HILL_TICKS"), out int n) && n > 0 ? n : 150;
        readonly List<string> lines = new();
        readonly List<string> problems = new();

        void Note(string s) { lines.Add(s); Debug.Log("[HillMaps] " + s); }

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEachMap()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.StartSolo(3);
                yield return Wait(() => NetworkPlayer.All.Count == 4 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                var modes = gm.Modes.ToList();
                int index = modes.FindIndex(m => m is KingOfTheHillMode);
                Assert.GreaterOrEqual(index, 0, "No KotH mode");
                var mode = (KingOfTheHillMode)modes[index];
                var scenesField = typeof(GameMode).GetField("mapScenes", BindingFlags.Instance | BindingFlags.NonPublic);
                var all = (string[])scenesField.GetValue(mode) ?? Array.Empty<string>();
                Note($"mode maps: {string.Join(", ", all)}");
                var heldField = typeof(KingOfTheHillMode).GetField("held", BindingFlags.Instance | BindingFlags.NonPublic);
                var fallField = typeof(KingOfTheHillMode).GetField("fallHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                var radiusField = typeof(KingOfTheHillMode).GetField("hillRadius", BindingFlags.Instance | BindingFlags.NonPublic);
                var targetField = typeof(KingOfTheHillMode).GetField("targetSeconds", BindingFlags.Instance | BindingFlags.NonPublic);
                object target = targetField.GetValue(mode);
                targetField.SetValue(mode, 999f); // keep the round going
                Time.captureFramerate = 30;
                foreach (string scene in all.Where(s => Only.Length == 0 || Only.Any(s.Contains)))
                {
                    scenesField.SetValue(mode, new[] { scene });
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    var hill = mode.Hill;
                    float fallY = (float)fallField.GetValue(mode), radius = (float)radiusField.GetValue(mode);
                    Note($"{scene}: state {gm.State}, MapKey {mode.MapKey}, hill {(hill ? hill.position.ToString("F1") + " in " + hill.gameObject.scene.name : "NONE")} r {radius:0.0}, fallY {fallY:0.0}, name '{mode.MapName}'");
                    if (gm.State != GameState.Playing || !hill) problems.Add($"{scene}: did not start / no hill");
                    float minY = 999f, maxY = -999f, inRingTime = 0f, start = Time.time;
                    int outs = 0, lost = 0, tick = 0;
                    var wasIn = new Dictionary<NetworkPlayer, bool>();
                    while (Time.time < start + 22f && gm.State == GameState.Playing)
                    {
                        foreach (var p in NetworkPlayer.All.Where(p => p))
                        {
                            float y = p.transform.position.y;
                            if (p.IsInWorld) { minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                            if (y < fallY - 25f) lost++;
                            if (wasIn.TryGetValue(p, out bool w) && w && !p.IsInWorld) outs++;
                            wasIn[p] = p.IsInWorld;
                            if (hill && p.IsInWorld)
                            {
                                Vector3 o = p.transform.position - hill.position;
                                if (new Vector2(o.x, o.z).magnitude <= radius && Mathf.Abs(o.y) < 2.5f) inRingTime += Time.deltaTime;
                            }
                        }
                        if (TraceTicks < 150 && tick % TraceTicks == 0)
                            foreach (var p in NetworkPlayer.All.Where(p => p))
                                if (p.GetComponent<BotDriver>() is { } drv)
                                    Note($"    {p.DisplayName}: {(p.transform.position - (hill ? hill.position : Vector3.zero)):F1} fwd {p.transform.forward:F1} v {drv.DebugState.Substring(drv.DebugState.IndexOf("speed"))} up {p.transform.up.y:0.00}");
                        if (++tick % TraceTicks == 0)
                            Note($"  {scene} t{Time.time - start:0}: {mode.Status} | cars {string.Join(" ", NetworkPlayer.All.Where(p => p).Select(p => hill ? Vector3Int.RoundToInt(p.transform.position - hill.position).ToString() : "?"))}");
                        yield return null;
                    }
                    var held = (Dictionary<NetworkPlayer, float>)heldField.GetValue(mode);
                    float best = held.Count > 0 ? held.Values.Max() : 0f;
                    Note($"SUMMARY {scene}: best crown time {best:0.0}s, car-seconds in ring {inRingTime:0.0}, falls/respawns {outs}, car y {minY:0.0}..{maxY:0.0}, frames below fallY-25: {lost}");
                    gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                scenesField.SetValue(mode, all);
                targetField.SetValue(mode, target);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                lines.Add("---- errors ----");
                lines.AddRange(problems);
                File.WriteAllLines(Path.Combine(Folder, "hill_playtest.txt"), lines);
            }
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"{type}: {message}";
            if (type == LogType.Exception) line += " @ " + (stack ?? string.Empty).Split('\n').FirstOrDefault();
            if (problems.Count < 60 && !problems.Contains(line)) problems.Add(line);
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

        IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) problems.Add("gave up waiting");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Time.captureFramerate = 0;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
        }
    }
}
#endif
