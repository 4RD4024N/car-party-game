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
    /// <summary>TRON on its four arenas with six bots: plain (with overview shots), fast-closing edge, head-on obstacle drive; logs to Recordings/TronNew (or TRON_OUT); explicit</summary>
    [Explicit, Category("Playtest")]
    public class TronMapsPlaytest
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("TRON_OUT") is { Length: > 0 } o ? o : "Recordings/TronNew");
        static readonly string[] Names = { "circuit", "city", "caldera", "orbit" };
        const int Width = 1280, Height = 720;
        readonly List<string> problems = new();
        readonly List<string> report = new();
        TronMode tron;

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
                int index = modes.FindIndex(m => m is TronMode);
                Assert.GreaterOrEqual(index, 0, "No TRON mode");
                tron = (TronMode)modes[index];

                var models = Resources.LoadAll<GameObject>("Party").Where(m => m.name.StartsWith("Tron")).Select(m => m.name).OrderBy(n => n).ToArray();
                Log($"models: {models.Length} Tron* ({string.Join(", ", models)})");

                var onlyField = typeof(TronMode).GetField("onlyArena", F);
                var after = typeof(TronMode).GetField("shrinkAfter", F);
                var time = typeof(TronMode).GetField("shrinkTime", F);
                var slow = typeof(TronMode).GetField("slowSeconds", F);
                float normalAfter = (float)after.GetValue(tron), normalTime = (float)time.GetValue(tron), normalSlow = (float)slow.GetValue(tron);

                // real time: the edge and trails run on the network clock, not the captured frame rate
                for (int a = 0; a < 4; a++)
                {
                    onlyField.SetValue(tron, a);

                    yield return StartRound(gm, index, a, "plain");
                    yield return Watch(gm, 20f, $"arena{a} plain");
                    yield return EndRound(gm);

                    after.SetValue(tron, 1f);
                    time.SetValue(tron, 12f);
                    yield return StartRound(gm, index, a, "closing");
                    yield return Watch(gm, 22f, $"arena{a} closing");
                    yield return EndRound(gm);
                    after.SetValue(tron, normalAfter);
                    time.SetValue(tron, normalTime);

                    {
                        slow.SetValue(tron, 1000f);
                        yield return StartRound(gm, index, a, "headon");
                        yield return HeadOn(gm, a);
                        yield return EndRound(gm);
                        slow.SetValue(tron, normalSlow);
                    }
                }
                onlyField.SetValue(tron, -1);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        IEnumerator StartRound(GameManager gm, int index, int arena, string label)
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Playing, 120f);
            int built = (int)Call("get_Arena");
            var root = (Transform)typeof(TronMode).GetField("root", F).GetValue(tron);
            string names = root ? string.Join(",", root.GetComponentsInChildren<Transform>(true).Select(t => t.name).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(4).Select(g => $"{g.Key}x{g.Count()}")) : "-";
            int renderers = root ? root.GetComponentsInChildren<Renderer>(true).Length : 0;
            int colliders = root ? root.GetComponentsInChildren<Collider>(true).Length : 0;
            Log($"== arena {arena} {label}: state {gm.State}, built {built} {(built == arena ? "ok" : "WRONG")} [{Call("get_Current").GetType().Name}], root {(root ? root.name : "NONE")}, renderers {renderers}, colliders {colliders}, top {names}");
            if (label == "plain")
            {
                Vector3 c = tron.Center;
                foreach (var p in tron.AliveCars()) Log($"  spawn {p.name} at {(p.transform.position - c):F1} yaw {p.transform.eulerAngles.y:0}, in obstacle {(bool)Call("HitsObstacle", new Vector2(p.transform.position.x - c.x, p.transform.position.z - c.z), new Vector2(p.transform.position.x - c.x, p.transform.position.z - c.z))}");
                Overviews(Names[arena], c);
            }
        }

        IEnumerator EndRound(GameManager gm)
        {
            // end the match whatever the state, a finished round goes on to the next
            if (gm.State != GameState.Lobby) gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
        }

        IEnumerator Watch(GameManager gm, float seconds, string label, float period = 5f)
        {
            Vector3 c = tron.Center;
            var last = new Dictionary<NetworkPlayer, (Vector3 pos, Vector3 fwd, float speed)>();
            var was = new HashSet<NetworkPlayer>(tron.AliveCars());
            int starters = was.Count, outs = 0, early = 0, samples = 0;
            int byEdge = 0, byObstacle = 0, byOther = 0, byFell = 0;
            float minY = 999f, maxDist = 0f, speedSum = 0f, worstPast = -999f;
            float start = Time.time, end = start + seconds, next = start + period;
            while (Time.time < end && gm.State == GameState.Playing)
            {
                float edge = (float)Call("get_EdgeHalf");
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p || !p.IsInWorld) continue;
                    minY = Mathf.Min(minY, p.transform.position.y - c.y);
                }
                foreach (var p in tron.AliveCars())
                {
                    var pos = p.transform.position;
                    float speed = p.Car ? p.Car.Velocity.magnitude : 0f;
                    last[p] = (pos, p.transform.forward, speed);
                    maxDist = Mathf.Max(maxDist, Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(c.x, c.z)));
                    speedSum += speed;
                    samples++;
                    worstPast = Mathf.Max(worstPast, -(float)Call("RoomToEdge", new Vector2(pos.x - c.x, pos.z - c.z), edge));
                }
                foreach (var p in was.Where(p => p && !tron.AliveCars().Contains(p)).ToList())
                {
                    was.Remove(p);
                    outs++;
                    float t = Time.time - start;
                    if (t < 4f) early++;
                    string cause = "trail/other";
                    if (last.TryGetValue(p, out var l))
                    {
                        Vector2 mid = new(l.pos.x - c.x, l.pos.z - c.z);
                        Vector2 nose = mid + new Vector2(l.fwd.x, l.fwd.z).normalized * (float)typeof(TronMode).GetField("noseAhead", F).GetValue(tron);
                        if (l.pos.y - c.y < -7f) { cause = "fell"; byFell++; }
                        else if ((bool)Call("PastEdge", nose, edge - 0.4f)) { cause = "edge"; byEdge++; }
                        else if ((bool)Call("HitsObstacle", nose, mid)) { cause = "obstacle"; byObstacle++; }
                        else byOther++;
                        Log($"  t{t:0.0} {p.name} out: {cause}, at {(l.pos - c):F0}, speed {l.speed:0}, edge {edge:0}");
                    }
                }
                if (Time.time >= next)
                {
                    next += period;
                    Log($"  t{Time.time - start:0}: {tron.Status}; edge {edge:0}; {Visuals()}");
                }
                yield return null;
            }
            Log($"SUMMARY {label}: played {Time.time - start:0.0} s, starters {starters}, outs {outs} (early {early}; edge {byEdge}, obstacle {byObstacle}, trail/other {byOther}, fell {byFell}), alive {tron.AliveCars().Count}, minY {minY:0.0}, maxDist {maxDist:0.0}, avg speed {(samples > 0 ? speedSum / samples : 0):0.0}, past edge max {worstPast:0.0}, {Visuals()}, state {gm.State}");
        }

        string Visuals()
        {
            var root = (Transform)typeof(TronMode).GetField("root", F).GetValue(tron);
            if (!root) return "no root";
            Vector3 c = tron.Center;
            var lights = root.GetComponentsInChildren<Transform>(false).Where(t => t.name == "EdgeLight").ToArray();
            string edge = lights.Length == 0 ? "lights 0" : $"lights {lights.Length} reach {Vector2.Distance(new Vector2(lights[0].position.x, lights[0].position.z), new Vector2(c.x, c.z)):0.0} scale {lights[0].lossyScale.x:0.0}x{lights[0].lossyScale.z:0.0}";
            var stones = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0 && t.parent == root).ToArray();
            if (stones.Length == 0) return edge;
            return $"{edge}, stones {stones.Count(s => s.gameObject.activeSelf)}/{stones.Length} up, lowest {stones.Min(s => s.position.y) - c.y:0.0}";
        }

        IEnumerator HeadOn(GameManager gm, int arena)
        {
            Vector3 c = tron.Center;
            var at = new List<Vector2>();
            float ring = 15f;
            for (; ring < 80f && at.Count == 0; ring += 3f)
            for (int deg = 0; deg < 360; deg++)
            {
                Vector2 p = new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad)) * ring;
                if ((bool)Call("HitsObstacle", p, p))
                {
                    int until = deg;
                    while (until < 359 && (bool)Call("HitsObstacle", P(until + 1, ring), P(until + 1, ring))) until++;
                    at.Add(P((deg + until) * 0.5f, ring));
                    deg = until + 20;
                }
            }
            Log($"  obstacles found on the ring {ring - 3f:0}: {at.Count}");
            yield return new WaitForSeconds(2f);
            var cars = tron.AliveCars().Take(Mathf.Min(3, at.Count)).ToList();
            var aim = new Dictionary<NetworkPlayer, Vector3>();
            for (int i = 0; i < cars.Count; i++)
            {
                var p = cars[i];
                Vector2 o = at[i * at.Count / cars.Count];
                Vector3 dir = new Vector3(o.x, 0f, o.y).normalized;
                Vector3 from = c + new Vector3(o.x, 0f, o.y) - dir * 12f + Vector3.up * 0.6f;
                var driver = p.GetComponent<BotDriver>();
                if (driver) driver.enabled = false;
                p.Teleport(from, Quaternion.LookRotation(dir), true);
                aim[p] = dir;
                var box = p.GetComponentsInChildren<Collider>().Where(k => !k.isTrigger).Select(k => k.bounds).DefaultIfEmpty().Aggregate((x, y) => { x.Encapsulate(y); return x; });
                Log($"  headon {p.name}: from {(from - c):F1} at obstacle ({o.x:0.0},{o.y:0.0}), car bounds {box.size:F1}");
            }
            yield return new WaitForSeconds(0.3f);
            float start = Time.time;
            var open = new HashSet<NetworkPlayer>(cars);
            while (open.Count > 0 && Time.time < start + 5f && gm.State == GameState.Playing)
            {
                foreach (var p in open.ToList())
                {
                    if (!tron.AliveCars().Contains(p))
                    {
                        Log($"  headon {p.name}: KILLED after {Time.time - start:0.00} s");
                        open.Remove(p);
                        continue;
                    }
                    var rb = p.GetComponent<Rigidbody>();
                    float toGo = Time.time - start;
                    if (rb && toGo < 3f) rb.linearVelocity = aim[p] * 18f + Vector3.up * rb.linearVelocity.y;
                }
                yield return null;
            }
            foreach (var p in open)
            {
                Vector3 pos = p.transform.position - c;
                Log($"  headon {p.name}: SURVIVED {Time.time - start:0.0} s (state {gm.State}), ended at {pos:F1}, speed {(p.Car ? p.Car.Velocity.magnitude : 0f):0.0}");
            }
            foreach (var p in cars)
            {
                var driver = p ? p.GetComponent<BotDriver>() : null;
                if (driver) driver.enabled = true;
            }
        }

        static void Overviews(string name, Vector3 center)
        {
            var go = new GameObject("Overview camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 3000f;
            void Shot(string tag, Vector3 from, Vector3 at)
            {
                go.transform.SetPositionAndRotation(center + from, Quaternion.LookRotation(at - from));
                Render(cam, $"{name}_{tag}");
            }
            Shot("air", new Vector3(0f, 120f, -150f), new Vector3(0f, 0f, 10f));
            Shot("low", new Vector3(-40f, 4f, -60f), new Vector3(10f, 1f, 30f));
            UnityEngine.Object.Destroy(go);
        }

        static void Render(Camera cam, string name)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), tex.EncodeToJPG(88));
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }

        static Vector2 P(float deg, float ring) => new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad)) * ring;

        object Call(string method, params object[] args) => typeof(TronMode).GetMethod(method, F | BindingFlags.Public).Invoke(tron, args);

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[TronMaps] " + line);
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
            if (!condition()) Debug.LogWarning("[TronMaps] gave up waiting");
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

    static class TronPlaytestExtensions
    {
        // read off the mode's private list of runners
        public static List<NetworkPlayer> AliveCars(this TronMode mode)
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var list = (IEnumerable)typeof(TronMode).GetField("alive", Flags).GetValue(mode);
            var cars = new List<NetworkPlayer>();
            foreach (object runner in list)
            {
                var player = runner.GetType().GetField("player", Flags).GetValue(runner) as NetworkPlayer;
                if (player) cars.Add(player);
            }
            return cars;
        }
    }
}
#endif
