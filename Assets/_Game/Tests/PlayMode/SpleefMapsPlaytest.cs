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
    /// Çöken Zemin on each of its four arenas (forced through onlyArena), six bots, no stills: logs the arena built,
    /// its art keys, how far cars moved, how they went out, the lowest car and the log's errors to
    /// Recordings/Wave2/spleef (or SPLEEF_OUT). SPLEEF_SECONDS sets the time per map (default 20),
    /// SPLEEF_ONLY a comma list of arena numbers. Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class SpleefMapsPlaytest
    {
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("SPLEEF_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/spleef");

        static readonly string[] Names = { "crystal", "greenhouse", "opera", "puzzle" };

        static readonly string[][] Keys =
        {
            new[] { "SpleefCrystalCell", "SpleefCrystalCellLow", "SpleefCrystalCaveBackdrop", "SpleefCrystalStalactite", "SpleefCrystalHeart", "SpleefCrystalOutcrop", "SpleefCrystalCluster" },
            new[] { "SpleefGreenhouseCell", "SpleefGreenhouseHills", "SpleefGreenhouseGarden", "SpleefGreenhouseFrame", "SpleefGreenhousePalm", "SpleefGreenhouseFern", "SpleefGreenhousePedestal", "SpleefGreenhousePlanter" },
            new[] { "SpleefOperaCell", "SpleefOperaCurtain", "SpleefOperaArch", "SpleefOperaBalcony", "SpleefOperaSeats", "SpleefOperaFootlight", "SpleefOperaChandelier", "SpleefOperaLamp" },
            new[] { "SpleefPuzzleCell", "SpleefPuzzleCellBridge", "SpleefPuzzleCellSky", "SpleefPuzzleCellCloud", "SpleefPuzzleCellSun", "SpleefPuzzleCellPeak", "SpleefPuzzleCellForest", "SpleefPuzzleCellMeadow", "SpleefPuzzleCellFlower", "SpleefPuzzleCellLake", "SpleefPuzzleTable", "SpleefPuzzleBox", "SpleefPuzzleTea", "SpleefPuzzlePencil", "SpleefPuzzleLamp" },
        };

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
                int index = modes.FindIndex(m => m is SpleefMode);
                Assert.GreaterOrEqual(index, 0, "No spleef mode");
                var spleef = (SpleefMode)modes[index];
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(SpleefMode);
                var only = type.GetField("onlyArena", F);
                var centerField = type.GetField("center", F);
                var aliveField = type.GetField("alive", F);
                var rootField = type.GetField("root", F);
                var arenaProp = type.GetProperty("Arena", F);
                var killProp = type.GetProperty("KillPlaneY", F);
                string filter = Environment.GetEnvironmentVariable("SPLEEF_ONLY") ?? string.Empty;
                float seconds = float.TryParse(Environment.GetEnvironmentVariable("SPLEEF_SECONDS"), out float s) ? s : 20f;
                for (int arena = 0; arena < Names.Length; arena++)
                {
                    if (filter.Length > 0 && !filter.Split(',').Contains(arena.ToString())) continue;
                    only.SetValue(spleef, arena);
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);

                    var center = (Vector3)centerField.GetValue(spleef);
                    var alive = (List<NetworkPlayer>)aliveField.GetValue(spleef);
                    var root = (Transform)rootField.GetValue(spleef);
                    int built = (int)arenaProp.GetValue(spleef);
                    int side = spleef.ArenaSide;
                    float killY = (float)killProp.GetValue(spleef) - center.y;
                    string missing = string.Join(", ", Keys[arena].Where(k => !ArenaKit.HasModel(k)));
                    Log($"{Names[arena]}: state {gm.State}, arena {built} {(built == arena ? "ok" : "WRONG")}, key {spleef.MapKey}, side {side}, kill {killY:0.0}, root {(root ? "yes" : "NONE")}, renderers {(root ? root.GetComponentsInChildren<Renderer>(true).Length : 0)}, colliders {(root ? root.GetComponentsInChildren<Collider>(true).Length : 0)}, lights {(root ? root.GetComponentsInChildren<Light>(true).Length : 0)}, missing art [{missing}]");
                    Log($"  floor {Floor(side)}; {spleef.Status}");

                    var net = PartyModeNet.Instance;
                    var wasAlive = new HashSet<NetworkPlayer>(alive.Where(p => p));
                    var lastPos = new Dictionary<NetworkPlayer, Vector3>();
                    var travelled = new Dictionary<NetworkPlayer, float>();
                    var cellsCrossed = new Dictionary<NetworkPlayer, HashSet<int>>();
                    var lastGround = new Dictionary<NetworkPlayer, string>();
                    foreach (var p in wasAlive)
                    {
                        int cell = spleef.CellAt(p.transform.position);
                        Log($"  spawn {p.name} at {(p.transform.position - center):F1} cell {cell} state {(net && cell >= 0 ? PartyModeNet.StateOf(net.Cell(cell)) : -1)}");
                    }

                    float minY = 999f, maxDist = 0f;
                    int outs = 0, early = 0, lowerFrames = 0, airFrames = 0, frames = 0;
                    float start = Time.time, end = start + seconds, next = start + 5f;
                    while (Time.time < end && gm.State == GameState.Playing)
                    {
                        foreach (var p in alive)
                        {
                            if (!p) continue;
                            var pos = p.transform.position;
                            if (lastPos.TryGetValue(p, out var last)) travelled[p] = travelled.GetValueOrDefault(p) + Vector3.Distance(Flat(pos), Flat(last));
                            lastPos[p] = pos;
                            if (!cellsCrossed.TryGetValue(p, out var set)) cellsCrossed[p] = set = new HashSet<int>();
                            set.Add(spleef.CellAt(pos));
                            float y = pos.y - center.y;
                            minY = Mathf.Min(minY, y);
                            maxDist = Mathf.Max(maxDist, Vector3.Distance(Flat(pos), Flat(center)));
                            frames++;
                            if (y < -5f) lowerFrames++;
                            if (p.Car && p.Car.GroundedWheelCount == 0) airFrames++;
                            else if (p.Car)
                            {
                                int on = spleef.CellAt(pos);
                                var body = p.Car.Body;
                                lastGround[p] = $"{(pos - center):F0} cell {on} state {(net && on >= 0 ? PartyModeNet.StateOf(net.Cell(on)) : -1)} vel {new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z):F0} fwd {p.Car.ForwardSpeed:0}";
                            }
                        }
                        foreach (var p in wasAlive.Where(p => p && !alive.Contains(p)).ToList())
                        {
                            wasAlive.Remove(p);
                            outs++;
                            float t = Time.time - start;
                            if (t < 4f) early++;
                            Log($"  {p.name} out at t{t:0.0} from {(lastPos.GetValueOrDefault(p) - center):F1}; last on the ground {lastGround.GetValueOrDefault(p)}");
                        }
                        if (Time.time >= next)
                        {
                            next += 5f;
                            Log($"  t{Time.time - start:0}: alive {alive.Count}; floor {Floor(side)}; {spleef.Status}");
                        }
                        yield return null;
                    }
                    string moved = string.Join(", ", travelled.Select(p => $"{p.Key.name}:{p.Value:0}m/{cellsCrossed[p.Key].Count}c"));
                    Log($"SUMMARY {Names[arena]}: played {Time.time - start:0.0} s, outs {outs} (early {early}), alive {alive.Count}, minY {minY:0.0}, maxDist {maxDist:0.0}, lowerShare {(frames > 0 ? lowerFrames / (float)frames : 0f):0.00}, airShare {(frames > 0 ? airFrames / (float)frames : 0f):0.00}, floor {Floor(side)}, state {gm.State}");
                    Log($"  moved {moved}");
                    if (gm.State != GameState.Lobby) gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    Log($"  after: state {gm.State}, old root gone {(!root ? "yes" : "NO")}");
                }
                only.SetValue(spleef, -1);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        // Upper floor cells only: solid / warning / gone.
        static string Floor(int side)
        {
            var net = PartyModeNet.Instance;
            if (!net) return "no net";
            int solid = 0, warning = 0, gone = 0;
            for (int i = 0; i < side * side; i++)
            {
                int state = PartyModeNet.StateOf(net.Cell(i));
                if (state == PartyModeNet.Solid) solid++;
                else if (state == PartyModeNet.Warning) warning++;
                else gone++;
            }
            return $"{solid}/{warning}/{gone}";
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[SpleefMaps] " + line);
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
            if (!condition()) Debug.LogWarning("[SpleefMaps] gave up waiting");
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
