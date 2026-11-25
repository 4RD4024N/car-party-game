#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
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
    /// Yörünge İstasyonu (Map_Sumo_Station): its gangways' timetable, that a shut gangway carries a car and an open one
    /// drops it, that the bots' map of the arena has the gangways in it - and, on request, a round of bots traced
    /// second by second (<see cref="BotsPlayARound"/>, explicit: STATION_OUT / STATION_SECONDS / STATION_ROUNDS; with
    /// STATION_SHOTS=1 and a graphics device, four stills of the first round too).
    /// </summary>
    public class SumoStationTests
    {
        const string Scene = "Map_Sumo_Station";
        const float RimRadius = 30f; // the ring's outer edge (SumoStation.py RING_OUT), for the trace's words only
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        GameManager gm;
        SumoMode sumo;

        // ================= The timetable (no game needed) =================

        [Test]
        public void Gangways_OpenOnePairAtATime_NeverInTheFirstSeconds()
        {
            int[] openings = new int[2];
            var last = new[] { SumoStationRig.Stage.Shut, SumoStationRig.Stage.Shut };
            for (float t = 0f; t < 4f * SumoStationRig.Cycle; t += 0.02f)
            {
                for (int pair = 0; pair < 2; pair++)
                {
                    var stage = SumoStationRig.StageAt(t, pair);
                    float open = SumoStationRig.OpenAt(t, pair);
                    Assert.That(open, Is.InRange(0f, 1f), $"pair {pair} at {t:0.00}");
                    if (stage is SumoStationRig.Stage.Shut or SumoStationRig.Stage.Warning) Assert.AreEqual(0f, open, $"pair {pair} level while {stage} at {t:0.00}");
                    if (stage == SumoStationRig.Stage.Open) Assert.AreEqual(1f, open, $"pair {pair} hanging while open at {t:0.00}");
                    if (t < SumoStationRig.FirstWarn) Assert.AreEqual(SumoStationRig.Stage.Shut, stage, $"pair {pair}: nothing in the first seconds");
                    if (stage == SumoStationRig.Stage.Opening && last[pair] != SumoStationRig.Stage.Opening)
                    {
                        Assert.AreEqual(SumoStationRig.Stage.Warning, last[pair], $"pair {pair} warned before it opened at {t:0.00}");
                        openings[pair]++;
                    }
                    last[pair] = stage;
                }
                Assert.IsTrue(SumoStationRig.OpenAt(t, 0) == 0f || SumoStationRig.OpenAt(t, 1) == 0f, $"one pair is level at {t:0.00}: the hub can be reached");
            }
            Assert.AreEqual(4, openings[0], "the first pair opens once a cycle");
            Assert.That(openings[1], Is.InRange(3, 4), "the second pair half a cycle behind");
        }

        // ================= In the game =================

        IEnumerator StartOnStation(int bots, bool localIsBot)
        {
            // Without a graphics device (-nographics) the renderer logs errors of its own every frame: not this test's.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(bots);
            yield return WaitUntil(() => NetworkPlayer.All.Count == bots + 1 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f, "bots join");
            gm = GameManager.Instance;
            if (localIsBot) MakeLocalABot();
            var modes = gm.Modes.ToList();
            int index = modes.FindIndex(m => m is SumoMode);
            Assert.GreaterOrEqual(index, 0, "no sumo mode");
            sumo = (SumoMode)modes[index];
            typeof(SumoMode).GetField("onlyMap", Hidden).SetValue(sumo, Scene);
            yield return WaitUntil(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f, "the room");
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 120f, "playing");
            Assert.AreEqual(Scene, sumo.MapScene, "on the station");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Time.captureFramerate = 0;
            if (sumo) typeof(SumoMode).GetField("onlyMap", Hidden).SetValue(sumo, string.Empty);
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
            SessionManager.LastError = null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", Hidden);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            var input = local.GetComponent<CarInput>();
            if (input) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }

        // Every start stands on the deck on four wheels, apart from the others, with deck ahead of it (nobody starts
        // facing a pit or the rim).
        [UnityTest]
        public IEnumerator EveryStart_StandsOnTheDeck_WithDeckAhead()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Additive);
            yield return null;
            var set = UnityEngine.Object.FindObjectsByType<SumoArenaSet>().FirstOrDefault(s => s.gameObject.scene.name == Scene);
            Assert.IsNotNull(set, "the station's arena set");
            Assert.AreEqual(1, set.Arenas.Count, "one arena");
            var arena = set.Arenas[0];
            Assert.AreEqual(8, arena.spawns.Length, "eight starts");
            var car = UnityEngine.Object.FindFirstObjectByType<LocalCarDriver>().GetComponent<CarController>();
            var starts = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                var pose = arena.SpawnPose(i, 0.3f);
                foreach (var other in starts)
                    Assert.Greater(Vector3.Distance(other, pose.position), 3.6f, $"start {i + 1}: apart from the others");
                starts.Add(pose.position);
                Vector3 ahead = pose.rotation * Vector3.forward;
                for (float d = 2f; d <= 8f; d += 2f)
                    Assert.IsTrue(BotDriver.FixedGroundUnder(pose.position + ahead * d), $"start {i + 1}: deck {d:0} m ahead");
                car.Teleport(pose.position, pose.rotation);
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(4, car.GroundedWheelCount, $"start {i + 1}: on four wheels");
                Assert.Less(Vector3.Distance(car.transform.position, pose.position), 1.5f, $"start {i + 1}: stays put");
                Assert.Greater(car.transform.position.y, arena.FloorY - 0.5f, $"start {i + 1}: on the deck");
            }
        }

        // A shut gangway is floor (to a car and to the bots' map); the first pair's opening drops the car parked on it,
        // and the leaves are level again after.
        [UnityTest]
        public IEnumerator Gangway_CarriesACarWhileShut_DropsItWhenItOpens()
        {
            yield return StartOnStation(bots: 2, localIsBot: false);
            var rig = SumoStationRig.Instance;
            Assert.IsNotNull(rig, "the station's rig is loaded with its scene");
            Assert.AreEqual(4, rig.Gangways.Count, "four gangways");
            Assert.AreEqual(2, rig.Gangways.Count(g => g.pair == 0), "two of them open first");

            var first = rig.Gangways.First(g => g.pair == 0);
            var second = rig.Gangways.First(g => g.pair == 1);
            Vector3 Middle(SumoStationRig.Gangway g) => (g.hubLeaf.position + g.ringLeaf.position) * 0.5f;
            Vector3 Along(SumoStationRig.Gangway g) => Vector3.ProjectOnPlane(g.ringLeaf.position - g.hubLeaf.position, Vector3.up).normalized;
            // A metre onto each leaf from where they meet (the middle itself is the hair's breadth between them).
            bool FloorOnBothLeaves(SumoStationRig.Gangway g) => BotDriver.FixedGroundUnder(Middle(g) + Along(g) + Vector3.up * 0.5f)
                                                                 && BotDriver.FixedGroundUnder(Middle(g) - Along(g) + Vector3.up * 0.5f);

            // The bots' map was made in the countdown, the leaves level: both gangways' middles are on it.
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            Assert.IsNotNull(grid, "sumo's bots drive by the arena's map");
            Assert.IsTrue(grid.IsOpen(Middle(first)), "the first pair's gangway is on the bots' map");
            Assert.IsTrue(grid.IsOpen(Middle(second)), "the second pair's gangway is on the bots' map");
            Assert.IsTrue(FloorOnBothLeaves(first) && FloorOnBothLeaves(second), "shut gangways are floor");

            // Both bots parked, one on a gangway of each pair, across it (a car's length fits its width).
            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            foreach (var b in bots) b.GetComponent<BotDriver>().enabled = false;
            foreach (var b in bots) b.SetBotInput(default);
            bots[0].Teleport(Middle(first) + Vector3.up * 0.6f, Quaternion.LookRotation(Along(first)));
            bots[1].Teleport(Middle(second) + Vector3.up * 0.6f, Quaternion.LookRotation(Along(second)));
            Assert.Less(gm.RoundElapsed, SumoStationRig.FirstWarn - 1.5f, "parked well before the first warning");

            yield return WaitUntil(() => gm.RoundElapsed > SumoStationRig.FirstWarn - 0.5f, 30f, "the calm before the first warning");
            Assert.AreEqual(4, bots[0].Car.GroundedWheelCount, "a shut gangway carries a car (first pair)");
            Assert.AreEqual(4, bots[1].Car.GroundedWheelCount, "a shut gangway carries a car (second pair)");
            Assert.AreEqual(0f, rig.OpenNow(0), "level before the warning");

            float open = SumoStationRig.FirstWarn + SumoStationRig.Warn + SumoStationRig.Swing;
            yield return WaitUntil(() => gm.RoundElapsed > open + 0.3f || gm.State != GameState.Playing, 30f, "the first pair open");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on (three cars)");
            Assert.AreEqual(1f, rig.OpenNow(0), 0.01f, "the first pair hangs open");
            Assert.AreEqual(0f, rig.OpenNow(1), "the second pair is level");
            float tilt = Vector3.Angle(first.hubLeaf.up, Vector3.up);
            Assert.AreEqual(SumoStationRig.OpenAngle, tilt, 1f, "the leaf hangs at its open angle");
            Assert.IsFalse(BotDriver.FixedGroundUnder(Middle(first) + Along(first) + Vector3.up * 0.5f)
                           || BotDriver.FixedGroundUnder(Middle(first) - Along(first) + Vector3.up * 0.5f), "no floor where the first pair's gangway was");
            Assert.IsTrue(rig.Unsafe(Middle(first)), "the bots are told the open gangway is no floor");
            Assert.IsFalse(rig.Unsafe(Middle(second)), "and that the shut one is");

            yield return WaitUntil(() => !sumo.Alive.Contains(bots[0]) || gm.State != GameState.Playing, 10f, "the car on it falls out");
            Assert.IsFalse(sumo.Alive.Contains(bots[0]), "the car on the open gangway went down with it");
            Assert.IsTrue(sumo.Alive.Contains(bots[1]), "the car on the other pair's gangway is still there");
            Assert.AreEqual(4, bots[1].Car.GroundedWheelCount, "and on its wheels");

            float shut = open + SumoStationRig.Open + SumoStationRig.Close;
            yield return WaitUntil(() => gm.RoundElapsed > shut + 0.3f || gm.State != GameState.Playing, 30f, "the first pair shut again");
            if (gm.State == GameState.Playing)
            {
                Assert.AreEqual(0f, rig.OpenNow(0), "level again");
                Assert.IsTrue(FloorOnBothLeaves(first), "the gangway is floor again");
            }
        }

        // ================= A round of bots, traced (explicit) =================

        [UnityTest, Explicit, Category("Playtest"), Timeout(int.MaxValue)]
        public IEnumerator BotsPlayARound()
        {
            string folder = Path.GetFullPath(Environment.GetEnvironmentVariable("STATION_OUT") is { Length: > 0 } o ? o : "Recordings/Station");
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("STATION_SECONDS"), out float s) ? s : 60f;
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("STATION_ROUNDS"), out int n) ? Mathf.Max(1, n) : 1;
            Directory.CreateDirectory(folder);
            var report = new List<string>();
            var problems = new List<string>();
            void Log(string line)
            {
                report.Add(line);
                Debug.Log("[Station] " + line);
            }
            void Listen(string message, string stack, LogType type)
            {
                if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
                if (problems.Count < 100 && !problems.Contains(message)) problems.Add($"{type}: {message}");
            }
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                // In real time (no capture frame rate): the gangways go by the server's clock, which a sped-up game leaves behind.
                yield return StartOnStation(bots: 5, localIsBot: true);
                for (int round = 1; round <= rounds; round++)
                {
                    int number = gm.RoundNumber;
                    yield return Trace(round, seconds, Log, round == 1 ? folder : null);
                    if (gm.State == GameState.Playing || round == rounds)
                    {
                        if (gm.State == GameState.Playing) gm.RequestEndMatch(); // a round still going at the trace's end: no next one
                        break;
                    }
                    // The match goes on by itself: sumo again (the only mode chosen), on the station again.
                    yield return WaitUntil(() => gm.State == GameState.Playing && gm.RoundNumber != number || gm.State is GameState.MatchEnd or GameState.Lobby, 90f, "the next round");
                    if (gm.State != GameState.Playing) break;
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
                File.WriteAllLines(Path.Combine(folder, "errors.txt"), problems);
            }
        }

        static bool Shots => Environment.GetEnvironmentVariable("STATION_SHOTS") == "1" && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        // A still from a camera of its own (the main one's settings), placed and aimed about the arena's middle.
        static void Shot(string folder, string name, Vector3 centre, Vector3 from, Vector3 at)
        {
            const int Width = 640, Height = 360;
            var go = new GameObject("Station still");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            cam.fieldOfView = 60f;
            go.transform.SetPositionAndRotation(centre + from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
            UnityEngine.Object.Destroy(go);
        }

        IEnumerator Trace(int round, float seconds, Action<string> log, string shotFolder = null)
        {
            bool shotCalm = !Shots || shotFolder == null, shotOpen = shotCalm;
            var rig = SumoStationRig.Instance;
            Vector3 centre = sumo.Arena.center.position;
            float hub = rig.Gangways.Min(g => Vector3.ProjectOnPlane(g.hubLeaf.position - centre, Vector3.up).magnitude);
            float ringIn = rig.Gangways.Min(g => Vector3.ProjectOnPlane(g.ringLeaf.position - centre, Vector3.up).magnitude);
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            log($"ROUND {round}: bots' map {grid?.OpenCount} cells, gangways on it {rig.Gangways.Count(g => grid != null && grid.IsOpen((g.hubLeaf.position + g.ringLeaf.position) * 0.5f))}/4");

            // Where a point is, by the plan: the hub, a gangway, a pit, the ring, past the rim.
            string Where(Vector3 p)
            {
                Vector3 off = Vector3.ProjectOnPlane(p - centre, Vector3.up);
                float r = off.magnitude;
                foreach (var g in rig.Gangways)
                {
                    Vector3 radial = Vector3.ProjectOnPlane(g.ringLeaf.position - g.hubLeaf.position, Vector3.up);
                    float length = radial.magnitude;
                    radial /= length;
                    Vector3 rel = Vector3.ProjectOnPlane(p - g.hubLeaf.position, Vector3.up);
                    float along = Vector3.Dot(rel, radial), aside = Vector3.Dot(rel, Vector3.Cross(Vector3.up, radial));
                    if (along >= 0f && along <= length && Mathf.Abs(aside) <= rig.HalfWidth) return $"gangway{(g.pair == 0 ? "A" : "B")}({g.stage})";
                }
                if (r <= hub + 0.75f) return "hub";
                if (r < ringIn - 0.4f) return "PIT";
                return r <= RimRadius + 0.2f ? "ring" : "RIM";
            }

            var lastPos = new Dictionary<NetworkPlayer, Vector3>();
            var wasAlive = new HashSet<NetworkPlayer>(sumo.Alive.Where(p => p));
            float next = 0f, t = 0f;
            int outs = 0;
            float speedSum = 0f;
            int samples = 0;
            while (gm.State == GameState.Playing && gm.RoundElapsed < seconds)
            {
                t = gm.RoundElapsed;
                foreach (var p in sumo.Alive)
                {
                    if (!p) continue;
                    lastPos[p] = p.transform.position;
                    speedSum += p.Car.Velocity.magnitude;
                    samples++;
                }
                foreach (var p in wasAlive.Where(p => p && !sumo.Alive.Contains(p)).ToList())
                {
                    wasAlive.Remove(p);
                    outs++;
                    Vector3 at = lastPos.GetValueOrDefault(p);
                    Vector3 off = at - centre;
                    log($"  OUT t{t:0.0} {p.DisplayName}: {Where(at)} r {new Vector2(off.x, off.z).magnitude:0.0} at ({off.x:0.0}, {off.z:0.0})");
                }
                if (!shotCalm && t >= 3f)
                {
                    shotCalm = true;
                    Shot(shotFolder, "1_air", centre, new Vector3(-40f, 60f, -62f), new Vector3(0f, 0f, 6f));
                    Shot(shotFolder, "2_ring", centre, new Vector3(21.8f, 3.2f, -8f), new Vector3(14f, 1.5f, 22f));
                }
                if (!shotOpen && t >= SumoStationRig.FirstWarn + SumoStationRig.Warn + SumoStationRig.Swing + 1.5f)
                {
                    shotOpen = true;
                    Shot(shotFolder, "3_gangway", centre, new Vector3(25f, 3.6f, -3f), new Vector3(0f, 3f, 0.5f));
                    Shot(shotFolder, "4_port", centre, new Vector3(3f, 2.6f, -6f), new Vector3(0f, 2.2f, 30f));
                }
                if (t >= next)
                {
                    next += 1f;
                    string cars = string.Join(" | ", sumo.Alive.Where(p => p).Select(p =>
                    {
                        Vector3 off = p.transform.position - centre;
                        return $"{p.DisplayName.Split(' ')[0]} {Where(p.transform.position)} r{new Vector2(off.x, off.z).magnitude:0} v{p.Car.Velocity.magnitude:0}";
                    }));
                    log($"  t{t:00} A:{SumoStationRig.StageAt(t, 0)} B:{SumoStationRig.StageAt(t, 1)} alive {sumo.Alive.Count}: {cars}");
                }
                yield return null;
            }
            log($"SUMMARY round {round}: played {t:0.0} s, outs {outs}, alive {sumo.Alive.Count}, avg speed {(samples > 0 ? speedSum / samples : 0f):0.0}, state {gm.State}");
        }
    }
}
#endif
