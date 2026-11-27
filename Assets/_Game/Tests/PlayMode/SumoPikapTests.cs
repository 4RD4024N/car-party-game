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
    /// Dev Pikap (Map_Sumo_01_dohyo), the sumo's giant turntable: its timetable (the tonearm's turn, the record's
    /// rewind), that every start stands on the record, that the platter carries a car round, the tonearm sweeps the
    /// arm board clean and a car over the edge is out, that eight cars fit and the bots last a while - and, on request,
    /// a round of bots traced second by second (<see cref="BotsPlayARound"/>, explicit: PIKAP_OUT / PIKAP_SECONDS /
    /// PIKAP_ROUNDS; with PIKAP_GOALS=1 each bot's goal and input too, with PIKAP_SHOTS=1 and a graphics device five
    /// stills of the first round).
    /// </summary>
    public class SumoPikapTests
    {
        const string Scene = "Map_Sumo_01_dohyo";
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        GameManager gm;
        SumoMode sumo;

        // ================= The timetable (no game needed) =================

        [Test]
        public void Tonearm_IsCuedBeforeItSwings_AndTheRecordRewindsOnlyWhileItIsHome()
        {
            var order = new[]
            {
                SumoPikapRig.ArmStage.Rest, SumoPikapRig.ArmStage.Cue, SumoPikapRig.ArmStage.SwingIn, SumoPikapRig.ArmStage.Play,
                SumoPikapRig.ArmStage.Lift, SumoPikapRig.ArmStage.Return,
            };
            const float Step = 0.02f, DropShare = 0.5f;
            var last = SumoPikapRig.ArmStage.Rest;
            float lastSpeed = 0f, lastSwing = 0f;
            int cues = 0, rewinds = 0;
            bool wasBack = false, warnedSince = false;
            for (float t = 0f; t < SumoPikapRig.FirstCue + 4f * SumoPikapRig.Cycle - 0.5f; t += Step)
            {
                var stage = SumoPikapRig.StageAt(t);
                float swing = SumoPikapRig.SwingAt(t, DropShare), lift = SumoPikapRig.LiftAt(t), speed = SumoPikapRig.RecordSpeedAt(t);
                Assert.That(swing, Is.InRange(0f, 1f), $"swing at {t:0.00}");
                Assert.That(lift, Is.InRange(0f, 1f), $"lift at {t:0.00}");
                if (t < SumoPikapRig.FirstCue) Assert.AreEqual(SumoPikapRig.ArmStage.Rest, stage, "nothing in the first seconds");
                if (stage is SumoPikapRig.ArmStage.Rest or SumoPikapRig.ArmStage.Cue) Assert.AreEqual(0f, swing, $"at rest while {stage} at {t:0.00}");
                if (stage == SumoPikapRig.ArmStage.Lift) Assert.AreEqual(1f, swing, $"at the label while it lifts at {t:0.00}");
                if (stage == SumoPikapRig.ArmStage.Play) Assert.That(swing, Is.InRange(DropShare - 0.001f, 1f), $"on the record while it plays at {t:0.00}");
                if (stage == SumoPikapRig.ArmStage.Rest) Assert.AreEqual(0f, lift, 0.001f, $"down while it rests at {t:0.00}");
                Assert.Less(Mathf.Abs(swing - lastSwing), 0.03f, $"the arm does not jump at {t:0.00}");
                if (stage != last)
                {
                    int was = Array.IndexOf(order, last), now = Array.IndexOf(order, stage);
                    Assert.AreEqual((was + 1) % order.Length, now, $"{last} then {stage} at {t:0.00}");
                    if (stage == SumoPikapRig.ArmStage.Cue) cues++;
                }
                last = stage;

                // The record: up to speed in the first seconds, never a jump, backwards only with the arm home and
                // only after its warning.
                if (t > SumoPikapRig.SpinUp && t < SumoPikapRig.FirstCue) Assert.AreEqual(SumoPikapRig.Speed33, speed, 0.001f, $"playing speed at {t:0.00}");
                Assert.Less(Mathf.Abs(speed - lastSpeed), 0.5f, $"the record does not jerk at {t:0.00}");
                lastSpeed = speed;
                if (SumoPikapRig.RewindWarningAt(t))
                {
                    warnedSince = true;
                    Assert.AreEqual(SumoPikapRig.Speed33, speed, 0.001f, $"still turning its own way while the rewind is announced at {t:0.00}");
                    Assert.AreEqual(SumoPikapRig.ArmStage.Rest, stage, $"the arm is home when a rewind is announced at {t:0.00}");
                }
                bool back = speed < 0f;
                if (back) Assert.AreEqual(SumoPikapRig.ArmStage.Rest, stage, $"the arm is home while the record runs backwards at {t:0.00}");
                if (back && !wasBack)
                {
                    Assert.IsTrue(warnedSince, $"a rewind without its warning at {t:0.00}");
                    warnedSince = false;
                    rewinds++;
                }
                wasBack = back;
                lastSwing = swing;
            }
            Assert.AreEqual(4, cues, "the arm is cued once a cycle");
            Assert.AreEqual(4, rewinds, "the record is pulled back once a cycle");
            Assert.AreEqual(0f, SumoPikapRig.RecordSpeedAt(0f), "the platter stands as the round starts");
        }

        // ================= In the game =================

        // A solo match of sumo on the turntable, up to the round's first moment of play. Without drones: the room's own
        // setting, for a test that parks cars (the car that falls would fly one and drop a tyre on them).
        IEnumerator StartOnTurntable(int bots, bool localIsBot, bool drones = true)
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
            if (!drones)
            {
                var rules = gm.Rules;
                rules.NoChaos = true;
                gm.SetRules(rules);
            }
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 120f, "playing");
            Assert.AreEqual(Scene, sumo.MapScene, "on the turntable");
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

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // Every start stands on the record on four wheels, apart from the others, with floor ahead of it; the deck
        // reaches its edges and stops there.
        [UnityTest]
        public IEnumerator EveryStart_StandsOnTheRecord_WithFloorAhead()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Additive);
            yield return null;
            var set = UnityEngine.Object.FindObjectsByType<SumoArenaSet>().FirstOrDefault(s => s.gameObject.scene.name == Scene);
            Assert.IsNotNull(set, "the turntable's arena set");
            Assert.AreEqual(1, set.Arenas.Count, "one arena");
            var arena = set.Arenas[0];
            Assert.AreEqual(8, arena.spawns.Length, "eight starts");
            var rig = SumoPikapRig.Instance;
            Assert.IsNotNull(rig, "the turntable's rig is loaded with its scene");
            Vector3 centre = arena.center.position;
            Assert.Less(Vector3.Distance(Flat(centre), Flat(rig.Centre)), 0.1f, "the arena's middle is the platter's");

            var car = UnityEngine.Object.FindAnyObjectByType<LocalCarDriver>().GetComponent<CarController>();
            var starts = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                var pose = arena.SpawnPose(i, 0.3f);
                foreach (var other in starts)
                    Assert.Greater(Vector3.Distance(other, pose.position), 3.6f, $"start {i + 1}: apart from the others");
                starts.Add(pose.position);
                Assert.Less(Flat(pose.position - centre).magnitude, rig.PlatterRadius - 3f, $"start {i + 1}: well on the record");
                Vector3 ahead = pose.rotation * Vector3.forward;
                for (float d = 2f; d <= 8f; d += 2f)
                    Assert.IsTrue(BotDriver.FixedGroundUnder(pose.position + ahead * d), $"start {i + 1}: floor {d:0} m ahead");
                car.Teleport(pose.position, pose.rotation);
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(4, car.GroundedWheelCount, $"start {i + 1}: on four wheels");
                Assert.Less(Vector3.Distance(car.transform.position, pose.position), 1.5f, $"start {i + 1}: stays put (the platter stands outside a round)");
                Assert.Greater(car.transform.position.y, arena.FloorY - 0.5f, $"start {i + 1}: on the record");
            }

            // The deck: floor from the middle out to every edge (19 m at least), none past its far corner; the tonearm
            // at rest lies along an edge, its head over the deck.
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                for (float d = 3f; d <= 19f; d += 4f)
                    Assert.IsTrue(BotDriver.FixedGroundUnder(centre + dir * d + Vector3.up * 0.5f), $"deck {d:0} m {dir} of the middle");
                Assert.IsFalse(BotDriver.FixedGroundUnder(centre + dir * 34f + Vector3.up * 0.5f), $"no deck 34 m {dir} of the middle");
            }
            Assert.Greater(Mathf.Abs(rig.EndDegrees), 30f, "the tonearm has a swing to make");
            Vector3 headAtRest = rig.Pivot + rig.RestDirection * (rig.Reach - 3f);
            headAtRest.y = centre.y + 0.5f;
            Assert.IsTrue(BotDriver.FixedGroundUnder(headAtRest), "the arm rests over the deck");
            Assert.IsFalse(BotDriver.FixedGroundUnder(headAtRest + Vector3.Cross(Vector3.up, rig.RestDirection) * Mathf.Sign(rig.EndDegrees) * -4f),
                "and along its edge: no deck 4 m out from it");
        }

        // The platter carries a car parked on it round at the record's pace; a car over the edge is out; the tonearm,
        // cued and swung in on its timetable, sweeps a car parked on the arm board off the deck on its way back.
        [UnityTest]
        public IEnumerator Platter_CarriesACar_EdgeDropsIt_TonearmSweepsTheArmBoard()
        {
            // The mode's own surprises are other tests': no drone for the car that falls (it would drop a tyre on the
            // parked ones), and neither riser nor bar at the record's middle (from the twelfth second otherwise).
            yield return StartOnTurntable(bots: 3, localIsBot: false, drones: false);
            Assert.IsFalse(gm.ChaosOpen, "no drones in this round");
            ((HazardClock)typeof(SumoMode).GetField("hazards", Hidden).GetValue(sumo)).Reset(first: 600f);
            var rig = SumoPikapRig.Instance;
            Assert.IsNotNull(rig, "the turntable's rig is loaded with its scene");
            Vector3 centre = sumo.Arena.center.position;
            string Parked(NetworkPlayer p)
            {
                Vector3 off = p.transform.position - centre;
                return $"{p.DisplayName} at ({off.x:0.0}, {off.y:0.0}, {off.z:0.0}) from the middle, {p.Car.GroundedWheelCount} wheels down, at {p.Car.Velocity.magnitude:0.0} m/s";
            }
            Vector3 lane = rig.Pivot + Quaternion.AngleAxis(rig.EndDegrees * 0.3f, Vector3.up) * rig.RestDirection * 13f;
            lane.y = centre.y;
            Assert.IsTrue(BotDriver.FixedGroundUnder(lane + Vector3.up * 0.5f), "the arm board is floor");

            // The bots' map was made in the countdown: the record and the arm board are on it, the arm's tower is not.
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            Assert.IsNotNull(grid, "sumo's bots drive by the arena's map");
            Assert.IsTrue(grid.IsOpen(centre + Vector3.right * 10f), "the record is on the bots' map");
            Assert.IsTrue(grid.IsOpen(lane), "the arm board is on the bots' map");
            Assert.IsFalse(grid.IsOpen(rig.Pivot), "the tonearm's tower is not");

            // Everyone parked: one bot on the label (carried), one over the left edge (falls), one kept for the arm
            // board; the player's own car by the spindle, out of everything's way.
            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            foreach (var b in bots) b.GetComponent<BotDriver>().enabled = false;
            foreach (var b in bots) b.SetBotInput(default);
            Vector3 radial = Flat(centre - rig.Pivot).normalized; // away from the tonearm
            Vector3 side = Vector3.Cross(Vector3.up, radial);
            bots[0].Teleport(centre + radial * 4.5f + Vector3.up * 0.6f, Quaternion.LookRotation(side));
            bots[1].Teleport(centre - radial * 3f + side * 3f + Vector3.up * 0.6f, Quaternion.LookRotation(side));
            bots[2].Teleport(centre + radial * 40f + Vector3.up * 0.6f, Quaternion.LookRotation(radial));
            NetworkPlayer.Local.Teleport(centre - radial * 2.6f - side * 2.6f + Vector3.up * 0.6f, Quaternion.LookRotation(-side));
            Assert.Less(gm.RoundElapsed, SumoPikapRig.FirstCue - 3f, "parked well before the first cue");

            // A car past the edge is out.
            yield return WaitUntil(() => !sumo.Alive.Contains(bots[2]) || gm.State != GameState.Playing, 10f, "the car over the edge is out");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on");
            Assert.IsFalse(sumo.Alive.Contains(bots[2]), "a car past the deck's edge falls out");

            // Up to speed: from here to the cue the car on the label goes round with the record.
            yield return WaitUntil(() => gm.RoundElapsed > SumoPikapRig.SpinUp + 0.4f, 20f, "the platter up to speed");
            Assert.AreEqual(SumoPikapRig.Speed33, rig.SpeedNow, 0.3f, "the platter turns at its playing speed");
            Assert.AreEqual(0f, rig.SwingNow, "the arm rests before its cue");
            Assert.IsFalse(rig.Unsafe(lane), "the arm board is safe while the arm is home");
            Vector3 from = Flat(bots[0].transform.position - centre);
            float turnedFrom = rig.Turned;
            yield return WaitUntil(() => gm.RoundElapsed > SumoPikapRig.FirstCue - 0.3f, 20f, "the calm before the first cue");
            Vector3 to = Flat(bots[0].transform.position - centre);
            float carried = Vector3.SignedAngle(from, to, Vector3.up), turned = rig.Turned - turnedFrom;
            Assert.Greater(turned, 15f, "the platter turned (clockwise seen from above)");
            Assert.AreEqual(turned, carried, 4f, $"the car on the record went round with it ({Parked(bots[0])})");
            Assert.AreEqual(4.5f, to.magnitude, 1.2f, $"and stayed where it stood on it ({Parked(bots[0])})");
            Assert.AreEqual(4, bots[0].Car.GroundedWheelCount, "on its wheels");

            // The arm: cued, swung in, playing. A car parked on the arm board now is between it and the edge.
            float playing = SumoPikapRig.FirstCue + SumoPikapRig.Cue + SumoPikapRig.SwingIn;
            yield return WaitUntil(() => gm.RoundElapsed > playing + 1f || gm.State != GameState.Playing, 30f, "the needle down");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on");
            Assert.AreEqual(SumoPikapRig.ArmStage.Play, rig.StageNow, "the arm plays the record");
            Assert.That(rig.SwingNow, Is.InRange(rig.DropShare, 1f), "it is in over the record");
            Assert.Less(Flat(rig.StylusNow - centre).magnitude, rig.PlatterRadius, "its stylus is on the record");
            Assert.IsTrue(rig.Unsafe(lane), "the bots are told the arm board will be swept");
            bots[1].Teleport(lane + Vector3.up * 0.6f, Quaternion.LookRotation(rig.RestDirection));
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(sumo.Alive.Contains(bots[1]), "the car on the arm board stands there while the arm plays");

            float home = playing + SumoPikapRig.Play + SumoPikapRig.Lift + SumoPikapRig.Return;
            yield return WaitUntil(() => !sumo.Alive.Contains(bots[1]) || gm.RoundElapsed > home + 4f || gm.State != GameState.Playing, 40f, "the arm back home");
            Assert.IsFalse(sumo.Alive.Contains(bots[1]), "the arm swept the car on the arm board off the deck");
            Assert.IsTrue(sumo.Alive.Contains(bots[0]), "the car on the label is still there");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on (two cars)");
            yield return WaitUntil(() => gm.RoundElapsed > home + 0.5f || gm.State != GameState.Playing, 20f, "the arm at rest again");
            if (gm.State == GameState.Playing)
            {
                Assert.AreEqual(0f, rig.SwingNow, 0.01f, "the arm is home");
                Assert.IsFalse(rig.Unsafe(lane), "and the arm board safe again");
            }
        }

        // Eight cars: every one starts on its wheels on the record, and with the bots driving nobody is off in the
        // first seconds and most of them are still up when the arm has come and gone.
        [UnityTest]
        public IEnumerator EightCars_Fit_AndTheBotsLastAWhile()
        {
            yield return StartOnTurntable(bots: 7, localIsBot: true);
            Assert.AreEqual(8, sumo.Alive.Count, "eight cars in the round");
            Vector3 centre = sumo.Arena.center.position;
            var rig = SumoPikapRig.Instance;
            yield return WaitUntil(() => gm.RoundElapsed > 0.5f, 10f, "the first half second");
            var cars = sumo.Alive.Where(p => p).ToList();
            for (int i = 0; i < cars.Count; i++)
            {
                Assert.Less(Flat(cars[i].transform.position - centre).magnitude, rig.PlatterRadius, $"{cars[i].DisplayName} starts on the record");
                Assert.Greater(cars[i].transform.position.y, centre.y - 0.5f, $"{cars[i].DisplayName} starts on the floor");
                for (int j = i + 1; j < cars.Count; j++)
                    Assert.Greater(Vector3.Distance(cars[i].transform.position, cars[j].transform.position), 3f, "no two cars start in one spot");
            }
            yield return WaitUntil(() => gm.RoundElapsed > 3f || gm.State != GameState.Playing, 20f, "the first seconds");
            Assert.GreaterOrEqual(sumo.Alive.Count, 7, "nobody drives straight off the deck");
            // (Sumo's bots shove each other off for a living: half of them up after ten seconds is a round going well.)
            yield return WaitUntil(() => gm.RoundElapsed > 10f || gm.State != GameState.Playing, 60f, "ten seconds");
            Assert.GreaterOrEqual(sumo.Alive.Count, 4, $"the bots last a while (alive {sumo.Alive.Count} at {gm.RoundElapsed:0.0} s)");
            // The bots' own rules of the deck: the ledges and the swept arm board are no floor to plan on, the record is.
            Assert.IsTrue(rig.OnLedge(centre + Vector3.forward * (rig.PlatterRadius + 1.2f)) || rig.OnLedge(centre + Vector3.back * (rig.PlatterRadius + 1.2f)),
                "the ledge beside the platter is no floor for the bots to plan on");
            Assert.IsFalse(rig.OnLedge(centre + Vector3.right * 9f), "the record is");
        }

        // ================= A round of bots, traced (explicit) =================

        [UnityTest, Explicit, Category("Playtest"), Timeout(int.MaxValue)]
        public IEnumerator BotsPlayARound()
        {
            string folder = Path.GetFullPath(Environment.GetEnvironmentVariable("PIKAP_OUT") is { Length: > 0 } o ? o : "Recordings/Pikap");
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("PIKAP_SECONDS"), out float s) ? s : 60f;
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("PIKAP_ROUNDS"), out int n) ? Mathf.Max(1, n) : 1;
            Directory.CreateDirectory(folder);
            var report = new List<string>();
            var problems = new List<string>();
            void Log(string line)
            {
                report.Add(line);
                Debug.Log("[Pikap] " + line);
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
                // In real time (no capture frame rate): the rig goes by the server's clock, which a sped-up game leaves behind.
                yield return StartOnTurntable(bots: 7, localIsBot: true);
                for (int round = 1; round <= rounds; round++)
                {
                    int number = gm.RoundNumber;
                    yield return Trace(round, seconds, Log, round == 1 ? folder : null);
                    if (gm.State == GameState.Playing || round == rounds)
                    {
                        if (gm.State == GameState.Playing) gm.RequestEndMatch(); // a round still going at the trace's end: no next one
                        break;
                    }
                    // The match goes on by itself: sumo again (the only mode chosen), on the turntable again.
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

        static bool Shots => Environment.GetEnvironmentVariable("PIKAP_SHOTS") == "1" && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        // A still from a camera of its own (the main one's settings), placed and aimed about the arena's middle.
        static void Shot(string folder, string name, Vector3 centre, Vector3 from, Vector3 at)
        {
            const int Width = 640, Height = 360;
            var go = new GameObject("Pikap still");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 400f;
            cam.fieldOfView = 62f;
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
            bool shotCalm = !Shots || shotFolder == null, shotPlay = shotCalm;
            var rig = SumoPikapRig.Instance;
            Vector3 centre = sumo.Arena.center.position;
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            log($"ROUND {round}: bots' map {grid?.OpenCount} cells; arm swing {rig.EndDegrees:0.0} deg (needle down at {rig.DropShare:0.00}), reach {rig.Reach:0.0} m; " +
                $"platter r {rig.PlatterRadius:0.0} m; alive {sumo.Alive.Count}");

            // Where a point is, by the plan: the record, the rest of the deck (the arm board when the arm can reach it), off it.
            string Where(Vector3 p)
            {
                if (p.y < centre.y - 1f) return "FALLING";
                if (Flat(p - centre).magnitude <= rig.PlatterRadius) return "record";
                if (!BotDriver.FixedGroundUnder(new Vector3(p.x, centre.y + 0.5f, p.z))) return "OFF";
                return Flat(p - rig.Pivot).magnitude < rig.Reach ? (rig.Unsafe(p) ? "armboard!" : "armboard") : "deck";
            }

            bool goals = Environment.GetEnvironmentVariable("PIKAP_GOALS") == "1";
            var lastPos = new Dictionary<NetworkPlayer, Vector3>();
            var lastWhere = new Dictionary<NetworkPlayer, string>();
            var wasAlive = new HashSet<NetworkPlayer>(sumo.Alive.Where(p => p));
            float next = 0f, t = 0f, speedSum = 0f;
            int outs = 0, samples = 0, early = 0;
            while (gm.State == GameState.Playing && gm.RoundElapsed < seconds)
            {
                t = gm.RoundElapsed;
                foreach (var p in sumo.Alive)
                {
                    if (!p) continue;
                    lastPos[p] = p.transform.position;
                    string where = Where(p.transform.position);
                    if (where != "FALLING" && where != "OFF") lastWhere[p] = where;
                    speedSum += p.Car.Velocity.magnitude;
                    samples++;
                }
                foreach (var p in wasAlive.Where(p => p && !sumo.Alive.Contains(p)).ToList())
                {
                    wasAlive.Remove(p);
                    outs++;
                    if (t < 4f) early++;
                    Vector3 off = lastPos.GetValueOrDefault(p) - centre;
                    log($"  OUT t{t:0.0} {p.DisplayName}: last on {lastWhere.GetValueOrDefault(p, "?")}, arm {SumoPikapRig.StageAt(t)}, at ({off.x:0.0}, {off.z:0.0}) r {new Vector2(off.x, off.z).magnitude:0.0}");
                }
                if (!shotCalm && t >= 3f)
                {
                    shotCalm = true;
                    Vector3 toArm = Flat(rig.Pivot - centre).normalized, along = rig.RestDirection;
                    Shot(shotFolder, "1_deck", centre, -toArm * 30f + Vector3.up * 16f - along * 6f, toArm * 6f);
                    Shot(shotFolder, "2_stage", centre, -along * 6f + Vector3.up * 4.5f, along * 60f + Vector3.up * 2f);
                    Shot(shotFolder, "3_below", centre, -toArm * 44f + Vector3.down * 30f + along * 20f, Vector3.down * 9f);
                }
                if (!shotPlay && t >= SumoPikapRig.FirstCue + SumoPikapRig.Cue + SumoPikapRig.SwingIn + 2.5f)
                {
                    shotPlay = true;
                    Vector3 toArm = Flat(rig.Pivot - centre).normalized, along = rig.RestDirection;
                    Shot(shotFolder, "4_arm", centre, toArm * 3f + along * 16f + Vector3.up * 3.2f, rig.StylusNow - centre + Vector3.up * 1.2f);
                    Shot(shotFolder, "5_corner", centre, -toArm * 4f - along * 2f + Vector3.up * 3.4f, -toArm * 17f + along * 10f + Vector3.up * 0.5f);
                }
                if (t >= next)
                {
                    next += 1f;
                    string cars = string.Join(" | ", sumo.Alive.Where(p => p).Select(p =>
                    {
                        Vector3 off = p.transform.position - centre;
                        string line = $"{p.DisplayName.Split(' ')[0]} {Where(p.transform.position)} r{new Vector2(off.x, off.z).magnitude:0} v{p.Car.Velocity.magnitude:0}";
                        if (!goals) return line;
                        // Where the mode sends it (about the middle) and how fast, and what its driver does with that.
                        var goal = sumo.GetBotGoal(p);
                        var driver = p.GetComponent<BotDriver>();
                        string input = driver ? driver.DebugState.Substring(driver.DebugState.LastIndexOf("input", StringComparison.Ordinal) + 6) : "-";
                        return line + $" at({off.x:0},{off.z:0})" + (goal.Active ? $" to({goal.Target.x - centre.x:0},{goal.Target.z - centre.z:0})@{goal.Speed:0}" : " idle") + $" in:{input}";
                    }));
                    log($"  t{t:00} arm:{rig.StageNow} {rig.SwingNow:0.00} record:{rig.SpeedNow:0.0} alive {sumo.Alive.Count}: {cars}");
                }
                yield return null;
            }
            log($"SUMMARY round {round}: played {t:0.0} s, outs {outs} (in the first 4 s: {early}), alive {sumo.Alive.Count}, " +
                $"avg speed {(samples > 0 ? speedSum / samples : 0f):0.0}, platter turned {rig.Turned:0} deg, state {gm.State}");
        }
    }
}
#endif
