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
    /// GECE AVI on each of its four maps (forced through onlyArena), six bots, no stills, the hunters let out early so a
    /// short round shows them hunting. Logs per car how far it got, its lowest point and any jump back to a start. Writes to
    /// Recordings/Wave2/nighthunt (or NIGHTHUNT_OUT). Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class NightHuntMapsPlaytest
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("NIGHTHUNT_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/nighthunt");
        static readonly string[] RootNames = { "NightHuntVillage", "NightHuntZoo", "ShroomForest", "HauntDrown" };

        // Every model key the maps ask for by a fixed name; the thickets are numbered, their count is in the art.
        static readonly string[] Keys =
        {
            "HauntAltar", "HauntBarnRoof", "HauntBarnWall", "HauntBigCrypt", "HauntBus", "HauntBush", "HauntChapelRoof", "HauntChapelWall", "HauntCrate", "HauntCross", "HauntCrypt", "HauntCulvert",
            "HauntDrownBell", "HauntDrownBoat", "HauntDrownBridge", "HauntDrownCauseway", "HauntDrownDam", "HauntDrownGarage", "HauntDrownHouse", "HauntDrownHouseTall", "HauntDrownLamp", "HauntDrownQuay",
            "HauntDrownRail", "HauntDrownRailTall", "HauntDrownRamp", "HauntDrownRoof", "HauntDrownSign", "HauntDrownSnag", "HauntDrownStreetEnd", "HauntDrownTower", "HauntDrownWall",
            "HauntFence", "HauntFloor", "HauntGrave", "HauntGraveHole", "HauntHay", "HauntHayWall", "HauntLamp", "HauntPew", "HauntRuinCorner", "HauntRuinWall", "HauntScarecrow", "HauntShedRoof", "HauntShedWall",
            "HauntShroomFloor", "HauntShroomGiant", "HauntShroomGiantGlow", "HauntShroomGiantTeal", "HauntShroomLog", "HauntShroomRamp", "HauntShroomRampGlow", "HauntShroomSmall", "HauntShroomSmallGlow",
            "HauntShroomSpore", "HauntShroomSporePuff", "HauntShroomThicket0", "HauntShroomThicketGlow0", "HauntShroomWall",
            "HauntSteeple", "HauntTallGrass", "HauntTarp", "HauntTree", "HauntWall", "HauntWell", "HauntWreck",
            "HauntZooAquarium", "HauntZooAviary", "HauntZooBaobab", "HauntZooBird", "HauntZooCage", "HauntZooCageBear", "HauntZooCroc", "HauntZooElephantSleep", "HauntZooFence", "HauntZooFish", "HauntZooFlamingo",
            "HauntZooGate", "HauntZooGiraffe", "HauntZooGround", "HauntZooHedge", "HauntZooKiosk", "HauntZooLake", "HauntZooLamp", "HauntZooOffice", "HauntZooReptile", "HauntZooRock", "HauntZooShark", "HauntZooTree", "HauntZooWall", "HauntZooWillow",
        };

        readonly List<string> problems = new();
        readonly List<string> report = new();
        NightHuntMode mode;

        class Track
        {
            public Vector3 start, last;
            public float path, minY = 999f, far, lastMove;
            public int jumps;
        }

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
                int index = modes.FindIndex(m => m is NightHuntMode);
                Assert.GreaterOrEqual(index, 0, "No GECE AVI mode");
                mode = (NightHuntMode)modes[index];

                var missing = Keys.Where(k => !ArenaKit.HasModel(k)).ToArray();
                Log(missing.Length == 0 ? $"models: all {Keys.Length} resolve" : "MODELS MISSING: " + string.Join(", ", missing));

                var only = typeof(NightHuntMode).GetField("onlyArena", F);
                var head = typeof(NightHuntMode).GetField("headStart", F);
                float normalHead = (float)head.GetValue(mode);
                head.SetValue(mode, 4f);

                for (int a = 0; a < 4; a++)
                {
                    only.SetValue(mode, a);
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    Describe(gm, a);
                    yield return Watch(gm, 24f, a);
                    if (gm.State != GameState.Lobby) gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                only.SetValue(mode, -1);
                head.SetValue(mode, normalHead);
            }
            finally
            {
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        T Get<T>(string field) => (T)typeof(NightHuntMode).GetField(field, F).GetValue(mode);

        void Describe(GameManager gm, int a)
        {
            int built = (int)typeof(NightHuntMode).GetProperty("Arena", F).GetValue(mode);
            string name = (string)typeof(NightHuntMode).GetProperty("ArenaName", F).GetValue(mode);
            var root = Get<Transform>("root");
            int renderers = root ? root.GetComponentsInChildren<Renderer>(true).Length : 0;
            int colliders = root ? root.GetComponentsInChildren<Collider>(true).Length : 0;
            string top = root ? string.Join(",", root.GetComponentsInChildren<Transform>(true).Select(t => t.name).GroupBy(n => n).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{g.Key}x{g.Count()}")) : "-";
            Log($"== map {a}: state {gm.State}, built {built} {(built == a ? "ok" : "WRONG")} [{name}], root {(root ? root.name : "NONE")} {(root && root.name == RootNames[a] ? "ok" : "WRONG ROOT")}, renderers {renderers}, colliders {colliders}, top {top}");
            Log($"  lists: hider starts {Get<List<Vector3>>("hiderSpots").Count}, hunter starts {Get<List<Vector3>>("hunterSpots").Count}, hiding places {Get<List<Vector3>>("hidingPlaces").Count}, patrol {Get<List<Vector3>>("patrol").Count}; hunters {Get<HashSet<NetworkPlayer>>("hunters").Count}, hiders {Get<List<NetworkPlayer>>("hiding").Count}");
            Vector3 c = Get<Vector3>("center");
            foreach (var p in NetworkPlayer.All)
                if (p) Log($"  spawn {p.name} {(NightHuntMode.IsHunter(p) ? "HUNTER" : "hider")} at {(p.transform.position - c):F1} yaw {p.transform.eulerAngles.y:0}");

            // The place a car spawns must have ground right under it, or it starts by falling.
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool ground = Physics.Raycast(p.transform.position + Vector3.up * 2f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore);
                if (!ground || hit.point.y < c.y - 5f) Log($"  SPAWN WITHOUT GROUND {p.name} at {(p.transform.position - c):F1}");
            }

            // Every spot the bots are sent to: ground under it and nothing solid on it.
            Physics.SyncTransforms();
            foreach (var (what, list) in new[] { ("hiding", Get<List<Vector3>>("hidingPlaces")), ("patrol", Get<List<Vector3>>("patrol")) })
            {
                var bad = new List<string>();
                foreach (var spot in list)
                {
                    bool floor = false;
                    foreach (var hit in Physics.RaycastAll(spot + Vector3.up * 3f, Vector3.down, 7f, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.attachedRigidbody) floor = true;
                    bool free = true;
                    foreach (var other in Physics.OverlapBox(spot + Vector3.up * 0.9f, new Vector3(0.8f, 0.4f, 0.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!other.attachedRigidbody) free = false;
                    if (!floor || !free) bad.Add($"{(spot - c):F0}{(floor ? " blocked" : " no floor")}");
                }
                Log($"  {what} spots: {list.Count - bad.Count}/{list.Count} ok{(bad.Count > 0 ? " BAD " + string.Join("; ", bad.Take(8)) : string.Empty)}");
            }
        }

        IEnumerator Watch(GameManager gm, float seconds, int a)
        {
            Vector3 c = Get<Vector3>("center");
            var tracks = new Dictionary<NetworkPlayer, Track>();
            foreach (var p in NetworkPlayer.All)
                if (p) tracks[p] = new Track { start = p.transform.position, last = p.transform.position, lastMove = Time.time };
            int startHiders = Get<List<NetworkPlayer>>("hiding").Count;
            float begin = Time.time, end = begin + seconds, next = begin + 6f;
            while (Time.time < end && gm.State == GameState.Playing)
            {
                foreach (var pair in tracks)
                {
                    var p = pair.Key;
                    if (!p || !p.IsInWorld) continue;
                    var t = pair.Value;
                    Vector3 pos = p.transform.position;
                    float step = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(t.last.x, 0f, t.last.z));
                    if (step > 15f)
                    {
                        t.jumps++;
                        Log($"  t{Time.time - begin:0.0} JUMP {p.name} from {(t.last - c):F1} to {(pos - c):F1}");
                    }
                    else t.path += step;
                    if (step > 0.02f) t.lastMove = Time.time;
                    t.last = pos;
                    t.minY = Mathf.Min(t.minY, pos.y - c.y);
                    t.far = Mathf.Max(t.far, Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(c.x, c.z)));
                }
                if (Time.time >= next)
                {
                    next += 6f;
                    Log($"  t{Time.time - begin:0}: {mode.Status}");
                }
                yield return null;
            }
            float minY = 999f, far = 0f;
            foreach (var pair in tracks)
            {
                var (p, t) = (pair.Key, pair.Value);
                if (!p) continue;
                minY = Mathf.Min(minY, t.minY);
                far = Mathf.Max(far, t.far);
                string role = NightHuntMode.IsHunter(p) ? "HUNTER" : "hider";
                Log($"  {p.name} {role}: path {t.path:0} m, net {Vector3.Distance(t.start, t.last):0} m, end {(t.last - c):F0}, minY {t.minY:0.0}, far {t.far:0}, jumps {t.jumps}, still for {Time.time - t.lastMove:0.0} s, in world {p.IsInWorld}, unsticks {(p.GetComponent<BotDriver>() ? p.GetComponent<BotDriver>().Unsticks : -1)}");
            }
            int caught = Get<List<NetworkPlayer>>("caught").Count;
            Log($"SUMMARY map {a}: played {Time.time - begin:0.0} s, hiders {startHiders}, caught {caught}, minY {minY:0.0}, far {far:0}, state {gm.State}");
        }

        void Log(string line)
        {
            report.Add(line);
            Debug.Log("[NightHuntMaps] " + line);
        }

        void Listen(string message, string stack, LogType type)
        {
            if (message.StartsWith("[NightHuntMaps]")) return;
            if (message.Contains("Bot map") || message.Contains("Gece Hayvanat") || message.Contains("Mantar") || message.Contains("Kasaba") || message.Contains("Haunt"))
                if (report.Count < 500) report.Add("  log: " + message.Split('\n')[0]);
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
            if (!condition()) Debug.LogWarning("[NightHuntMaps] gave up waiting");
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
