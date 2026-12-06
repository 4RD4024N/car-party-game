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
    /// <summary>The paint war on each modelled arena (Boya Fabrikası, Buz Gölü, Lale Bahçesi, Grafiti Parkı) with bots (PAINT_BOTS: comma list of counts, default "7,3,1"), ~20 s each. Logs to Recordings/Wave2/paint (or PAINT_OUT). Explicit</summary>
    [Explicit, Category("Playtest")]
    public class PaintMapsPlaytest
    {
        static readonly string[] Arenas = { "Map_Paint_Factory", "Map_Paint_IceLake", "Map_Paint_Tulip", "Map_Paint_Graffiti" };
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("PAINT_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/paint");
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
                string list = Environment.GetEnvironmentVariable("PAINT_BOTS");
                foreach (int bots in (string.IsNullOrEmpty(list) ? "7,3,1" : list).Split(',').Select(int.Parse))
                {
                    if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
                    {
                        SessionManager.Instance.LeaveRoom();
                        yield return Wait(() => !NetworkManager.Singleton.IsListening, 10f);
                    }
                    Log($"=== {bots + 1} players");
                    yield return PlayAll(bots);
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        IEnumerator PlayAll(int bots)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(bots);
            yield return Wait(() => NetworkPlayer.All.Count == bots + 1 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
            var gm = GameManager.Instance;
            MakeLocalABot();
            var modes = gm.Modes.ToList();
            int index = modes.FindIndex(m => m is PaintMode);
            Assert.GreaterOrEqual(index, 0, "No paint mode");
            var paint = (PaintMode)modes[index];
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(PaintMode);
            var only = type.GetField("onlyArena", F);
            var rootField = type.GetField("root", F);
            var countsField = type.GetProperty("Counts", F);
            var bombsField = type.GetField("bombs", F);
            var blocked = type.GetMethod("CellBlocked", F);
            var cellCount = type.GetProperty("PaintableCells", F);
            var texelCount = type.GetProperty("PaintableTexels");
            var arenaProp = type.GetProperty("Arena", F);
            var nameProp = type.GetProperty("ArenaName", F);
            var sideX = type.GetProperty("SideX", F);
            var sideZ = type.GetProperty("SideZ", F);
            var fallDepth = type.GetField("fallDepth", F);
            var scenes = (string[])typeof(GameMode).GetField("mapScenes", F).GetValue(paint);
            CollectionAssert.AreEqual(Arenas, scenes, "the paint war's arenas: the modelled scenes, in arena order");
            foreach (string scene in scenes) Assert.IsTrue(Resources.Load<TextAsset>(PaintMode.MaskResourceFor(scene)), "no mask for " + scene);
            Time.captureFramerate = 30;
            for (int arena = 0; arena < scenes.Length; arena++)
            {
                only.SetValue(paint, arena);
                yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                gm.SelectMode(index);
                yield return null;
                gm.RequestStartMatch();
                yield return Wait(() => gm.State == GameState.Playing, 120f);
                string name = (string)nameProp.GetValue(paint);
                string expect = scenes[arena];
                int built = (int)arenaProp.GetValue(paint);
                var root = rootField.GetValue(paint) as Transform;
                Vector3 center = paint.Center;
                int renderers = root ? root.GetComponentsInChildren<Renderer>(false).Length : -1;
                int colliders = root ? root.GetComponentsInChildren<Collider>(false).Length : -1;
                Log($"{name}: key {paint.MapKey} {(paint.MapKey == expect ? "ok" : "WRONG want " + expect)} arena {built} root {(root ? root.name : "NONE")} cells {sideX.GetValue(paint)}x{sideZ.GetValue(paint)} paintable {cellCount.GetValue(paint)} (texels {texelCount.GetValue(paint)} of {PaintMode.FineSide}x{PaintMode.FineSide}) center {center} renderers {renderers} colliders {colliders}");
                    if (root)
                    {
                        var top = root.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).GroupBy(r => r.transform.parent == root ? r.name : r.transform.parent.name)
                            .OrderByDescending(g => g.Count()).Take(9).Select(g => $"{g.Key}:{g.Count()}");
                        Log($"{name} enabled renderers {root.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled)}: {string.Join(" ", top)}");
                    }
                    Survey(paint, name, center, (int)sideX.GetValue(paint) * (int)sideZ.GetValue(paint), blocked);

                var players = NetworkPlayer.All.Where(p => p).ToList();
                var last = new Dictionary<NetworkPlayer, Vector3>();
                var path = players.ToDictionary(p => p, _ => 0f);
                var mark = new Dictionary<NetworkPlayer, Vector3>();
                var still = players.ToDictionary(p => p, _ => 0);
                float minY = 999f, maxY = -999f, maxX = 0f, maxZ = 0f;
                int inSolid = 0, samples = 0, teleports = 0, startInSolid = 0;
                float fallY = -(float)fallDepth.GetValue(paint);
                foreach (var p in players)
                {
                    last[p] = p.transform.position;
                    mark[p] = p.transform.position;
                    int c = paint.CellAt(p.transform.position);
                    if (c >= 0 && (bool)blocked.Invoke(paint, new object[] { c })) startInSolid++;
                }
                float start = Time.time, end = Time.time + 20f, next = Time.time + 5f;
                while (Time.time < end && gm.State == GameState.Playing)
                {
                    foreach (var p in players)
                    {
                        if (!p) continue;
                        var pos = p.transform.position;
                        float step = Vector3.Distance(pos, last[p]);
                        if (step > 15f)
                        {
                            teleports++;
                            var near = Physics.OverlapSphere(last[p], 4f, ~0, QueryTriggerInteraction.Ignore).Where(k => k.name != "Floor" && !k.transform.IsChildOf(p.transform))
                                .Select(k => k.GetComponentInParent<NetworkPlayer>() ? "car" : k.name).Distinct();
                            Log($"{name}: {p.name} JUMP from {(last[p] - center):F1} to {(pos - center):F1}, near [{string.Join(",", near)}]");
                        }
                        else path[p] += step;
                        last[p] = pos;
                        var local = pos - center;
                        minY = Mathf.Min(minY, local.y);
                        maxY = Mathf.Max(maxY, local.y);
                        maxX = Mathf.Max(maxX, Mathf.Abs(local.x));
                        maxZ = Mathf.Max(maxZ, Mathf.Abs(local.z));
                        samples++;
                        int c = paint.CellAt(pos);
                        if (c >= 0 && (bool)blocked.Invoke(paint, new object[] { c })) inSolid++;
                    }
                    if (Time.time >= next)
                    {
                        next += 5f;
                        foreach (var p in players)
                        {
                            if (!p) continue;
                            if (Vector3.Distance(p.transform.position, mark[p]) < 2f) still[p]++;
                            mark[p] = p.transform.position;
                        }
                        var counts = (int[])countsField.GetValue(paint);
                        Log($"{name} t{Time.time - start:0}: bare texels {counts[0]}/{texelCount.GetValue(paint)}, bombs {((List<int>)bombsField.GetValue(paint)).Count}; {paint.Status}");
                    }
                    yield return null;
                }
                var final = (int[])countsField.GetValue(paint);
                int total = (int)texelCount.GetValue(paint);
                int sum = final.Sum();
                var dist = players.Where(p => p).Select(p => path[p]).OrderBy(d => d).ToList();
                Log($"SUMMARY {name}: painted {100f - final[0] * 100f / Mathf.Max(1, total):0.0}% of {total} texels, sumCounts {sum}/{total}, perPlayer [{string.Join(",", final.Skip(1))}], path min {dist.First():0} med {dist[dist.Count / 2]:0} max {dist.Last():0}, stuck5s [{string.Join(",", players.Where(p => p).Select(p => still[p]))}], startInSolid {startInSolid}, inSolid {inSolid}/{samples}, jumps {teleports}, minY {minY:0.0} (fall {fallY:0.0}), maxY {maxY:0.0}, maxX {maxX:0.0}, maxZ {maxZ:0.0}, state {gm.State}");
                if (gm.State == GameState.Playing) gm.RequestEndMatch();
                yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
            }
            only.SetValue(paint, -1);
        }

        // every cell from above against the mask: solid where the rules say, flat where open
        void Survey(PaintMode paint, string name, Vector3 center, int cellCount, MethodInfo blocked)
        {
            int solidFlat = 0, openRaised = 0, none = 0;
            var odd = new List<string>();
            for (int i = 0; i < cellCount; i++)
            {
                Vector3 c = paint.CellCenter(i);
                float top = float.NegativeInfinity;
                foreach (var hit in Physics.RaycastAll(c + Vector3.up * 24f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.collider.GetComponentInParent<NetworkPlayer>()) top = Mathf.Max(top, hit.point.y - center.y);
                bool solid = (bool)blocked.Invoke(paint, new object[] { i });
                if (float.IsNegativeInfinity(top)) { none++; if (odd.Count < 6) odd.Add($"none@{(c - center).x:0},{(c - center).z:0}"); }
                else if (!solid && top > 0.5f) { openRaised++; if (odd.Count < 6) odd.Add($"raised{top:0.0}@{(c - center).x:0},{(c - center).z:0}"); }
                else if (solid && top < 0.5f) solidFlat++;
            }
            Log($"{name} survey: cells {cellCount}, openRaised {openRaised}, solidFlat {solidFlat}, noFloor {none} [{string.Join(" ", odd)}]");
        }

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[PaintMaps] " + line);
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
            if (!condition()) Debug.LogWarning("[PaintMaps] gave up waiting");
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
