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
    /// The bomb on all four arenas (factory, scrapyard, quarry, metro), six bots, ~20 s each, no stills: logs the
    /// arena built, bomb passes, how cars went out (blown up or fell) and the errors in the log to Recordings/Wave2/bomb
    /// (or BOMB_OUT). Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class BombMapsPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("BOMB_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/bomb");
        readonly List<string> problems = new();
        readonly List<string> report = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEachArena()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.StartSolo(5);
                yield return Wait(() => NetworkPlayer.All.Count == 6 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                var modes = gm.Modes.ToList();
                int index = modes.FindIndex(m => m is BombMode);
                Assert.GreaterOrEqual(index, 0, "No bomb mode");
                var bomb = (BombMode)modes[index];
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
                var only = typeof(BombMode).GetField("onlyArena", F);
                var centerProp = typeof(BombMode).GetProperty("center", F);
                var fallProp = typeof(BombMode).GetProperty("FallY", F);
                var aliveField = typeof(BombMode).GetField("alive", F);
                var passesField = typeof(BombMode).GetField("passes", F);
                Time.captureFramerate = 30;
                string[] names = { "factory", "scrapyard", "quarry", "metro" };
                foreach (int arena in new[] { 3, 0, 1, 2 })
                {
                    only.SetValue(bomb, arena);
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    string key = bomb.MapKey;
                    string expect = arena == 0 ? "code:BombMode" : $"code:BombMode#{arena}";
                    Vector3 center = (Vector3)centerProp.GetValue(bomb);
                    float fallY = (float)fallProp.GetValue(bomb);
                    Log($"{names[arena]}: state {gm.State} key {key} {(key == expect ? "ok" : "WRONG (want " + expect + ")")} center {center} fallY {fallY:0.0}");
                    var alive = (List<NetworkPlayer>)aliveField.GetValue(bomb);
                    var lastPos = new Dictionary<NetworkPlayer, Vector3>();
                    var wasAlive = new HashSet<NetworkPlayer>(alive.Where(p => p));
                    int fell = 0, blown = 0;
                    float minY = 999f, maxDist = 0f;
                    float start = Time.time, end = Time.time + 20f, next = Time.time + 5f;
                    while (Time.time < end && gm.State == GameState.Playing)
                    {
                        foreach (var p in alive)
                        {
                            if (!p) continue;
                            var pos = p.transform.position;
                            lastPos[p] = pos;
                            minY = Mathf.Min(minY, pos.y - center.y);
                            maxDist = Mathf.Max(maxDist, Vector3.Distance(Flat(pos), Flat(center)));
                        }
                        foreach (var p in wasAlive.Where(p => p && !alive.Contains(p)).ToList())
                        {
                            wasAlive.Remove(p);
                            var at = lastPos.GetValueOrDefault(p);
                            bool f = at.y < fallY + 1.5f;
                            if (f) fell++; else blown++;
                            Log($"{names[arena]}: {p.name} out ({(f ? "FELL" : "blown")}) at {(at - center):F1}");
                        }
                        if (Time.time >= next)
                        {
                            next += 5f;
                            Log($"{names[arena]} t{Time.time - start:0}: alive {alive.Count}, passes {Passes(passesField.GetValue(bomb))}; {bomb.Status}");
                        }
                        yield return null;
                    }
                    Log($"SUMMARY {names[arena]}: passes {Passes(passesField.GetValue(bomb))}, blown {blown}, fell {fell}, alive {alive.Count}, minY {minY:0.0}, maxDist {maxDist:0.0}, state {gm.State}");
                    if (gm.State == GameState.Playing) gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                only.SetValue(bomb, -1);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        static int Passes(object dict) => dict is IDictionary d ? d.Values.Cast<object>().Sum(v => Convert.ToInt32(v)) : -1;

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[BombMaps] " + line);
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"{type}: {message}";
            if (type == LogType.Exception) line += "\n    " + stack.Replace("\n", "\n    ");
            if (problems.Count < 100 && !problems.Contains(line)) problems.Add(line);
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

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[BombMaps] gave up waiting");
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
