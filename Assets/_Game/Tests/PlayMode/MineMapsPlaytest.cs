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
    /// MAYIN TARLASI on each of its four maps (forced through onlyArena), six bots, no stills. Plays each round until it
    /// ends or the watch runs out, logging progress, mines blown, respawns, the lowest car and the squares marked off the
    /// map's mask. Logs to Recordings/Wave2/mine (or MINE_OUT). Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class MineMapsPlaytest
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly float[] WatchSeconds = { 70f, 40f, 70f, 125f };
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("MINE_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/mine");
        static readonly string[] Expected = { "MineField", "MineRetro", "MineSavanna", "MineSalt" };
        readonly List<string> problems = new();
        readonly List<string> report = new();
        MineRaceMode mine;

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
                int index = modes.FindIndex(m => m is MineRaceMode);
                Assert.GreaterOrEqual(index, 0, "No minefield mode");
                mine = (MineRaceMode)modes[index];

                var keys = Directory.GetFiles("Assets/_Game/Art/Resources/Party", "Mine*.fbx").Select(Path.GetFileNameWithoutExtension).ToArray();
                var missing = keys.Where(k => !ArenaKit.HasModel(k)).ToArray();
                Log(missing.Length == 0 ? $"models: all {keys.Length} resolve" : "MODELS MISSING: " + string.Join(", ", missing));

                var only = typeof(MineRaceMode).GetField("onlyArena", F);
                for (int a = 0; a < 4; a++)
                {
                    only.SetValue(mine, a);
                    yield return StartRound(gm, index, a);
                    yield return Watch(gm, a);
                    if (gm.State != GameState.Lobby) gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                only.SetValue(mine, -1);
            }
            finally
            {
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        IEnumerator StartRound(GameManager gm, int index, int arena)
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Playing, 120f);
            int built = (int)Get("Arena");
            var root = (Transform)Get("root");
            bool rootOk = root && root.name == Expected[arena];
            string top = root ? string.Join(",", root.GetComponentsInChildren<Transform>(true).Select(t => t.name).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{g.Key}x{g.Count()}")) : "-";
            int renderers = root ? root.GetComponentsInChildren<Renderer>(true).Length : 0;
            int colliders = root ? root.GetComponentsInChildren<Collider>(true).Length : 0;
            int minesLaid = ((bool[])Get("mines"))?.Count(m => m) ?? -1;
            int cells = (int)Get("CellCount");
            var net = PartyModeNet.Instance;
            Log($"== map {arena}: state {gm.State}, built {built} {(built == arena ? "ok" : "WRONG")} [{Get("ArenaName")}], root {(root ? root.name : "NONE")} {(rootOk ? "ok" : "WRONG")}, grid {Get("columns")}x{Get("rows")} cell {Get("cell")} center {Get("center")}, cells {cells} net {(net ? net.CellCount : -1)}, mines {minesLaid}, renderers {renderers}, colliders {colliders}, top {top}");
            Log($"  instructions: {mine.Instructions}");
            Vector3 c = (Vector3)Get("center");
            foreach (var p in NetworkPlayer.All.Where(p => p && p.IsInWorld))
            {
                Vector3 pos = p.transform.position;
                string ground = Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? $"{hit.collider.name} {hit.point.y - c.y:0.00}" : "NONE";
                Log($"  spawn {p.name} at {(pos - c):F1} yaw {p.transform.eulerAngles.y:0} ground {ground}");
            }
        }

        IEnumerator Watch(GameManager gm, int arena)
        {
            Vector3 c = (Vector3)Get("center");
            var last = new Dictionary<NetworkPlayer, Vector3>();
            var firstDone = new Dictionary<NetworkPlayer, float>();
            var bestAt = new Dictionary<NetworkPlayer, (int value, float time)>();
            float minY = 999f, start = Time.time, next = start + 10f, dtSum = 0f, dtMax = 0f;
            float minX = 9e9f, maxX = -9e9f, minZ = 9e9f, maxZ = -9e9f;
            int jumps = 0, frames = 0;
            string lowestWho = "-";
            string cellsNote = "cells never read";
            int worstOffMask = 0;
            float nextCells = start + 1f;
            var moved = new Dictionary<NetworkPlayer, (Vector3 pos, float time)>();
            var stuckLogged = new Dictionary<NetworkPlayer, float>();
            float stuckSeconds = 0f;
            var finished = (IList<NetworkPlayer>)Get("finished");
            while (Time.time < start + WatchSeconds[arena] && gm.State == GameState.Playing)
            {
                dtSum += Time.unscaledDeltaTime;
                dtMax = Mathf.Max(dtMax, Time.unscaledDeltaTime);
                frames++;
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p || !p.IsInWorld) continue;
                    Vector3 pos = p.transform.position, local = pos - c;
                    if (local.y < minY) { minY = local.y; lowestWho = $"{p.name} at {local:F0}"; }
                    minX = Mathf.Min(minX, local.x); maxX = Mathf.Max(maxX, local.x);
                    minZ = Mathf.Min(minZ, local.z); maxZ = Mathf.Max(maxZ, local.z);
                    if (last.TryGetValue(p, out var was) && (was - pos).sqrMagnitude > 225f)
                    {
                        jumps++;
                        if (jumps <= 8) Log($"  t{Time.time - start:0.0} {p.name} put back: {(was - c):F0} -> {local:F0}");
                    }
                    last[p] = pos;
                    if (!bestAt.TryGetValue(p, out var b) || p.ModeValue > b.value) bestAt[p] = (p.ModeValue, Time.time - start);
                    if (finished.Contains(p) && !firstDone.ContainsKey(p)) firstDone[p] = Time.time - start;
                }
                if (Time.time >= nextCells)
                {
                    nextCells += 1f;
                    cellsNote = CellSummary(out int offMask);
                    worstOffMask = Mathf.Max(worstOffMask, offMask);
                    foreach (var p in NetworkPlayer.All)
                    {
                        if (!p || !p.IsInWorld || finished.Contains(p)) continue;
                        Vector3 pos = p.transform.position;
                        if (!moved.TryGetValue(p, out var m) || (m.pos - pos).sqrMagnitude > 4f) { moved[p] = (pos, Time.time); continue; }
                        if (Time.time - m.time < 5f) continue;
                        stuckSeconds += 1f;
                        if (stuckLogged.TryGetValue(p, out float at) && Time.time < at + 10f) continue;
                        stuckLogged[p] = Time.time;
                        var goal = mine.GetBotGoal(p);
                        string ground = Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.name : "NONE";
                        Log($"  t{Time.time - start:0} STUCK {p.name} {Time.time - m.time:0}s at {(pos - c):F1} up {p.transform.up.y:0.00} speed {(p.Car ? p.Car.Velocity.magnitude : 0f):0.0} wheels {(p.Car ? p.Car.GroundedWheelCount : -1)} goal {(goal.Target - c):F0} v{goal.Speed:0} under {ground} progress {p.ModeValue}");
                    }
                }
                if (Time.time >= next)
                {
                    next += 10f;
                    Log($"  t{Time.time - start:0}: {mine.Status}; " + string.Join(" ", NetworkPlayer.All.Where(p => p).Select(p => $"{p.ModeValue}%({(p.transform.position - c).x:0},{(p.transform.position - c).z:0})")));
                }
                yield return null;
            }
            float played = Time.time - start;
            var blown = (IDictionary<NetworkPlayer, int>)Get("blownUp");
            int booms = blown.Values.Sum();
            string progress = string.Join(" ", bestAt.Select(kv => $"{kv.Value.value}%@{kv.Value.time:0}s"));
            string done = string.Join(" ", firstDone.Values.OrderBy(t => t).Select(t => $"{t:0}s"));
            Log($"SUMMARY map {arena} [{Get("ArenaName")}]: played {played:0.0} s, state {gm.State}, finished {firstDone.Count}/{last.Count} ({done}), booms {booms}, put back {jumps}, best {progress}, minY {minY:0.0} ({lowestWho}), x {minX:0}..{maxX:0} z {minZ:0}..{maxZ:0}, {cellsNote}, worst off mask {worstOffMask}, stuck car-seconds {stuckSeconds:0}, frames {frames} avg {(frames > 0 ? dtSum / frames * 1000f : 0f):0} ms max {dtMax * 1000f:0} ms");
        }

        // How the squares stand when the watch ends, and how many are marked off the map's mask (must be none).
        string CellSummary(out int offMask)
        {
            offMask = 0;
            var net = PartyModeNet.Instance;
            int cells = (int)Get("CellCount");
            if (!net || net.CellCount != cells) return $"cells unreadable (net {(net ? net.CellCount : -1)} / {cells})";
            var inMask = typeof(MineRaceMode).GetMethod("InCellMask", F);
            int crossed = 0, craters = 0, other = 0, mask = 0;
            for (int i = 0; i < cells; i++)
            {
                byte state = net.Cell(i);
                bool inside = (bool)inMask.Invoke(mine, new object[] { i });
                if (inside) mask++;
                if (state == 1) crossed++;
                else if (state == 2) craters++;
                else if (state != 0) other++;
                if (state != 0 && !inside) offMask++;
            }
            return $"cells: mask {mask}, crossed {crossed}, craters {craters}, other {other}, marked off mask {offMask}";
        }

        object Get(string name)
        {
            var type = typeof(MineRaceMode);
            var field = type.GetField(name, F);
            if (field != null) return field.GetValue(mine);
            return type.GetProperty(name, F).GetValue(mine);
        }

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[MineMaps] " + line);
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
            if (!condition()) Debug.LogWarning("[MineMaps] gave up waiting");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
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
