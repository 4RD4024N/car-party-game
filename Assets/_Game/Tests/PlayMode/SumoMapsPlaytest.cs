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
    /// Sumo on each of its maps (forced through onlyMap), six bots, ~20 s each, no stills: logs the map and arena,
    /// how cars went out (and where), the lowest car and the errors to Recordings/Wave2/sumo (or SUMO_OUT).
    /// Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class SumoMapsPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("SUMO_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/sumo");
        readonly List<string> problems = new();
        readonly List<string> report = new();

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
                SessionManager.Instance.StartSolo(5);
                yield return Wait(() => NetworkPlayer.All.Count == 6 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                var modes = gm.Modes.ToList();
                int index = modes.FindIndex(m => m is SumoMode);
                Assert.GreaterOrEqual(index, 0, "No sumo mode");
                var sumo = (SumoMode)modes[index];
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
                var only = typeof(SumoMode).GetField("onlyMap", F);
                var all = (string[])typeof(GameMode).GetField("mapScenes", F).GetValue(sumo);
                Log("maps: " + string.Join(", ", all));
                string filter = Environment.GetEnvironmentVariable("SUMO_ONLY") ?? string.Empty;
                Time.captureFramerate = 30;
                foreach (string scene in all.Where(s => filter.Length == 0 || filter.Split(',').Any(f => f.Length > 0 && s.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray())
                {
                    only.SetValue(sumo, scene);
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    var arena = sumo.Arena;
                    Vector3 center = arena != null && arena.center ? arena.center.position : Vector3.zero;
                    bool sceneLoaded = SceneManager.GetSceneByName(scene).isLoaded;
                    Log($"{scene}: state {gm.State}, MapScene {sumo.MapScene} {(sumo.MapScene == scene ? "ok" : "WRONG")}, loaded {sceneLoaded}, name [{sumo.MapName}], arena {(arena != null ? arena.name : "NONE")} center {center} spawns {arena?.spawns?.Length ?? 0}");
                    var lastPos = new Dictionary<NetworkPlayer, Vector3>();
                    var wasAlive = new HashSet<NetworkPlayer>(sumo.Alive.Where(p => p));
                    foreach (var p in wasAlive) Log($"  spawn {p.name} at {(p.transform.position - center):F1}");
                    float minY = 999f, maxDist = 0f, speedSum = 0f;
                    int outs = 0, early = 0, samples = 0;
                    float start = Time.time, end = Time.time + (float.TryParse(Environment.GetEnvironmentVariable("SUMO_SECONDS"), out float seconds) ? seconds : 20f), next = Time.time + 5f;
                    while (Time.time < end && gm.State == GameState.Playing)
                    {
                        foreach (var p in sumo.Alive)
                        {
                            if (!p) continue;
                            var pos = p.transform.position;
                            lastPos[p] = pos;
                            minY = Mathf.Min(minY, pos.y - center.y);
                            maxDist = Mathf.Max(maxDist, Vector3.Distance(Flat(pos), Flat(center)));
                            var rb = p.GetComponent<Rigidbody>();
                            if (rb) { speedSum += rb.linearVelocity.magnitude; samples++; }
                        }
                        foreach (var p in wasAlive.Where(p => p && !sumo.Alive.Contains(p)).ToList())
                        {
                            wasAlive.Remove(p);
                            outs++;
                            float t = Time.time - start;
                            if (t < 4f) early++;
                            Log($"  {p.name} out at t{t:0.0} from {(lastPos.GetValueOrDefault(p) - center):F1}");
                        }
                        if (Time.time >= next)
                        {
                            if (next - start < 6f && sumo.Alive.FirstOrDefault(p => p) is { } d)
                            {
                                var rb = d.GetComponent<Rigidbody>();
                                string Ray(Vector3 at) => Physics.Raycast(new Vector3(at.x, center.y + 4f, at.z), Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore)
                                    ? $"{h.collider.name}@{h.point.y - center.y:0.0} rb:{(h.rigidbody ? h.rigidbody.name : "-")} layer:{h.collider.gameObject.layer}" : "nothing";
                                var drv = d.GetComponent<BotDriver>();
                                Log($"  diag {d.name}: pos {(d.transform.position - center):F1} kin {rb?.isKinematic} cons {rb?.constraints} inWorld {d.IsInWorld} bot {(drv ? drv.enabled.ToString() : "none")}; ray at car {Ray(d.transform.position)}; ray mid {Ray(center)}; goal {G(sumo.GetBotGoal(d))}");
                            }
                            next += 5f;
                            Log($"  t{Time.time - start:0}: alive {sumo.Alive.Count}; {sumo.Status}");
                        }
                        yield return null;
                    }
                    Log($"SUMMARY {scene}: played {Time.time - start:0.0} s, outs {outs} (early {early}), alive {sumo.Alive.Count}, minY {minY:0.0}, maxDist {maxDist:0.0}, avg speed {(samples > 0 ? speedSum / samples : 0):0.0}, state {gm.State}");
                    if (gm.State == GameState.Playing) gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                only.SetValue(sumo, string.Empty);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static string G(BotGoal g) => g.Active ? $"to {g.Target:F0} speed {g.Speed:0}" : "inactive";

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[SumoMaps] " + line);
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
            if (!condition()) Debug.LogWarning("[SumoMaps] gave up waiting");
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
