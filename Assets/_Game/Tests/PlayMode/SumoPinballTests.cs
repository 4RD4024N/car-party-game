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
    /// Dev Langırt (Map_Sumo_Pinball), the sumo's giant pinball table: its flippers' timetable, that every start
    /// stands on the field, that a pop bumper and a slingshot kick a car, the drain takes one and a flipper bats one
    /// up the table, that eight cars fit and the bots last a while - and, on request, a round of bots traced second
    /// by second (<see cref="BotsPlayARound"/>, explicit: PINBALL_OUT / PINBALL_SECONDS / PINBALL_ROUNDS; with
    /// PINBALL_GOALS=1 each bot's goal and input too, with PINBALL_SHOTS=1 and a graphics device five stills of the
    /// first round).
    /// </summary>
    public class SumoPinballTests
    {
        const string Scene = "Map_Sumo_Pinball";
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        GameManager gm;
        SumoMode sumo;

        // ================= The timetable (no game needed) =================

        [Test]
        public void Flippers_WarnBeforeTheyFlick_OneAtATime_NeverInTheFirstSeconds()
        {
            var order = new[]
            {
                SumoPinballRig.FlipStage.Rest, SumoPinballRig.FlipStage.Warn, SumoPinballRig.FlipStage.Flick, SumoPinballRig.FlipStage.Up,
                SumoPinballRig.FlipStage.Drop,
            };
            const float Step = 0.02f;
            var last = new[] { SumoPinballRig.FlipStage.Rest, SumoPinballRig.FlipStage.Rest };
            var lastRaise = new float[2];
            var flicks = new int[2];
            for (float t = 0f; t < SumoPinballRig.FirstWarn + 4f * SumoPinballRig.Cycle - 0.5f; t += Step)
            {
                int away = 0;
                for (int flipper = 0; flipper < 2; flipper++)
                {
                    var stage = SumoPinballRig.StageAt(t, flipper);
                    float raise = SumoPinballRig.RaiseAt(t, flipper);
                    Assert.That(raise, Is.InRange(0f, 1f), $"flipper {flipper} at {t:0.00}");
                    if (t < SumoPinballRig.FirstWarn) Assert.AreEqual(SumoPinballRig.FlipStage.Rest, stage, $"flipper {flipper}: nothing in the first seconds");
                    if (stage is SumoPinballRig.FlipStage.Rest or SumoPinballRig.FlipStage.Warn) Assert.AreEqual(0f, raise, $"flipper {flipper} lies at rest while {stage} at {t:0.00}");
                    if (stage == SumoPinballRig.FlipStage.Up) Assert.AreEqual(1f, raise, $"flipper {flipper} stands up while {stage} at {t:0.00}");
                    // A bat, not a catapult: no more than a tenth of its swing in a fiftieth of a second.
                    Assert.Less(Mathf.Abs(raise - lastRaise[flipper]), 0.1f, $"flipper {flipper} does not jump at {t:0.00}");
                    if (stage != last[flipper])
                    {
                        int was = Array.IndexOf(order, last[flipper]), now = Array.IndexOf(order, stage);
                        Assert.AreEqual((was + 1) % order.Length, now, $"flipper {flipper}: {last[flipper]} then {stage} at {t:0.00}");
                        if (stage == SumoPinballRig.FlipStage.Flick) flicks[flipper]++;
                    }
                    last[flipper] = stage;
                    lastRaise[flipper] = raise;
                    if (stage != SumoPinballRig.FlipStage.Rest) away++;
                }
                Assert.LessOrEqual(away, 1, $"one flipper at a time: the drain's edge is never bare on both sides ({t:0.00})");
            }
            Assert.AreEqual(4, flicks[0], "the left flipper flicks once a cycle");
            Assert.AreEqual(4, flicks[1], "the right flipper flicks once a cycle, half a cycle after the left");
        }

        // ================= In the game =================

        // A solo match of sumo on the pinball table, up to the round's first moment of play. Without drones: the
        // room's own setting, for a test that parks cars (the car that falls would fly one and drop a tyre on them).
        IEnumerator StartOnTable(int bots, bool localIsBot, bool drones = true)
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
            Assert.AreEqual(Scene, sumo.MapScene, "on the pinball table");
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

        // The way a flipper moves as it flicks: square to where it lies at rest, up the table.
        static Vector3 FlickWay(SumoPinballRig rig, int flipper) =>
            Quaternion.AngleAxis(90f * Mathf.Sign(rig.FlipperSwing(flipper)), Vector3.up) * rig.FlipperRest(flipper);

        // Every start stands on the field on four wheels, apart from the others, with floor ahead of it; the field
        // reaches its edges and stops there; the drain is a hole, the tongue between the flippers' tips floor.
        [UnityTest]
        public IEnumerator EveryStart_StandsOnTheField_WithFloorAhead()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return SceneManager.LoadSceneAsync(Scene, LoadSceneMode.Additive);
            yield return null;
            var set = UnityEngine.Object.FindObjectsByType<SumoArenaSet>().FirstOrDefault(s => s.gameObject.scene.name == Scene);
            Assert.IsNotNull(set, "the table's arena set");
            Assert.AreEqual(1, set.Arenas.Count, "one arena");
            var arena = set.Arenas[0];
            Assert.AreEqual(8, arena.spawns.Length, "eight starts");
            var rig = SumoPinballRig.Instance;
            Assert.IsNotNull(rig, "the table's rig is loaded with its scene");
            Vector3 centre = arena.center.position;
            Assert.Less(Vector3.Distance(Flat(centre), Flat(rig.Centre)), 0.1f, "the arena's middle is the dome's");
            Assert.AreEqual(2, rig.FlipperCount, "two flippers");
            Assert.AreEqual(4, rig.BumperCount, "four pop bumpers");
            Assert.AreEqual(2, rig.SlingCount, "two slingshots");

            var car = UnityEngine.Object.FindAnyObjectByType<LocalCarDriver>().GetComponent<CarController>();
            var starts = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                var pose = arena.SpawnPose(i, 0.3f);
                foreach (var other in starts)
                    Assert.Greater(Vector3.Distance(other, pose.position), 3.6f, $"start {i + 1}: apart from the others");
                starts.Add(pose.position);
                Vector3 ahead = pose.rotation * Vector3.forward;
                for (float d = 2f; d <= 8f; d += 2f)
                    Assert.IsTrue(BotDriver.FixedGroundUnder(pose.position + ahead * d), $"start {i + 1}: floor {d:0} m ahead");
                for (int b = 0; b < rig.BumperCount; b++)
                    Assert.Greater(Flat(pose.position - rig.BumperAt(b)).magnitude, rig.BumperRadius + 3f, $"start {i + 1}: clear of bumper {b + 1}");
                Assert.IsFalse(rig.Unsafe(pose.position), $"start {i + 1}: not where a flipper lies nor on the outlane");
                car.Teleport(pose.position, pose.rotation);
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(4, car.GroundedWheelCount, $"start {i + 1}: on four wheels");
                Assert.Less(Vector3.Distance(car.transform.position, pose.position), 1.5f, $"start {i + 1}: stays put");
                Assert.Greater(car.transform.position.y, arena.FloorY - 0.5f, $"start {i + 1}: on the field");
            }

            // The field: floor from the middle out to both sides (19 m) and none past them, up the table to the arch
            // (29 m) and none past it, down the funnel to the drain's mouth - where the floor ends in the drain.
            Vector3 down = Flat(rig.Mouth - centre).normalized, across = Vector3.Cross(Vector3.up, down), over = Vector3.up * 0.5f;
            foreach (var side in new[] { across, -across })
            {
                for (float d = 4f; d <= 19f; d += 5f)
                    Assert.IsTrue(BotDriver.FixedGroundUnder(centre + side * d + over), $"field {d:0} m to the side of the middle");
                Assert.IsFalse(BotDriver.FixedGroundUnder(centre + side * 26f + over), "no field 26 m to the side of the middle");
            }
            foreach (float d in new[] { 4f, 9f, 14f, 24f, 29f })
                Assert.IsTrue(BotDriver.FixedGroundUnder(centre - down * d + over), $"field {d:0} m up the table");
            Assert.IsFalse(BotDriver.FixedGroundUnder(centre - down * 36f + over), "no field past the arch");
            float toMouth = Flat(rig.Mouth - centre).magnitude;
            for (float d = 4f; d < toMouth - 1f; d += 4f)
                Assert.IsTrue(BotDriver.FixedGroundUnder(centre + down * d + over), $"field {d:0} m down the funnel");
            Assert.IsTrue(BotDriver.FixedGroundUnder(rig.Mouth - down * 1.5f + over), "the tongue between the flippers' tips is floor");
            Assert.IsFalse(BotDriver.FixedGroundUnder(rig.Mouth + down * 3f + over), "the drain is a hole");

            // The flippers: mirror images, lying from their pivots down toward the mouth, a swing to make up the table.
            Assert.Less(rig.FlipperSwing(0) * rig.FlipperSwing(1), 0f, "the flippers swing opposite ways");
            for (int f = 0; f < 2; f++)
            {
                Assert.That(Mathf.Abs(rig.FlipperSwing(f)), Is.InRange(40f, 75f), $"flipper {f}: its swing");
                Assert.Greater(Vector3.Dot(rig.FlipperRest(f), down), 0.3f, $"flipper {f} lies down toward the drain");
                Assert.Less(Vector3.Dot(FlickWay(rig, f), down), -0.5f, $"flipper {f} flicks up the table");
                Vector3 tip = rig.FlipperPivot(f) + rig.FlipperRest(f) * rig.FlipperLength(f);
                Assert.That(Flat(tip - rig.Mouth).magnitude, Is.InRange(2.5f, 5.5f), $"flipper {f}: its tip is at the mouth's side");
                Assert.IsTrue(rig.Unsafe(rig.FlipperPivot(f) + rig.FlipperRest(f) * (rig.FlipperLength(f) * 0.5f)), $"flipper {f}: where it lies is no floor for the bots");
                Assert.AreEqual(0f, rig.RaiseNow(f), $"flipper {f} lies at rest outside a round");
            }
            // The slingshots face each other across the funnel.
            Assert.Less(Vector3.Dot(rig.SlingNormal(0), rig.SlingNormal(1)), -0.5f, "the slingshots kick toward each other");
        }

        // A car against a pop bumper is kicked away from it, one against a slingshot's face across the funnel; a car
        // in the drain is out; a flipper, warned and flicked on its timetable, bats the car that leans on it up the
        // table - and the bots are told to keep out of its sweep meanwhile.
        [UnityTest]
        public IEnumerator Kickers_KickACar_DrainTakesOne_FlipperBatsOneUpTheTable()
        {
            // The mode's own surprises are other tests': no drone for the car that falls (it would drop a tyre on the
            // parked ones), and neither riser nor bar (from the twelfth second otherwise).
            yield return StartOnTable(bots: 3, localIsBot: false, drones: false);
            Assert.IsFalse(gm.ChaosOpen, "no drones in this round");
            ((HazardClock)typeof(SumoMode).GetField("hazards", Hidden).GetValue(sumo)).Reset(first: 600f);
            var rig = SumoPinballRig.Instance;
            Assert.IsNotNull(rig, "the table's rig is loaded with its scene");
            Vector3 centre = sumo.Arena.center.position;
            Vector3 down = Flat(rig.Mouth - centre).normalized;
            string Parked(NetworkPlayer p)
            {
                Vector3 off = p.transform.position - centre;
                return $"{p.DisplayName} at ({off.x:0.0}, {off.y:0.0}, {off.z:0.0}) from the middle, {p.Car.GroundedWheelCount} wheels down, at {p.Car.Velocity.magnitude:0.0} m/s";
            }

            // The bots' map was made in the countdown: the field is on it, a bumper and the drain are not.
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            Assert.IsNotNull(grid, "sumo's bots drive by the arena's map");
            Assert.IsTrue(grid.IsOpen(centre - down * 10f), "the field is on the bots' map");
            Assert.IsFalse(grid.IsOpen(rig.BumperAt(0)), "a bumper is not");
            Assert.IsFalse(grid.IsOpen(rig.Mouth + down * 3.5f), "nor is the drain");

            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            foreach (var b in bots) b.GetComponent<BotDriver>().enabled = false;
            foreach (var b in bots) b.SetBotInput(default);
            Assert.Less(gm.RoundElapsed, SumoPinballRig.FirstWarn - 3.5f, "parked well before the first warning");

            // The local car: leaning on the left flipper's up-table side, its tail to it, half way along.
            Vector3 way = FlickWay(rig, 0);
            Vector3 leaning = rig.FlipperPivot(0) + rig.FlipperRest(0) * (rig.FlipperLength(0) * 0.55f) + way * 3.6f + Vector3.up * 0.5f;
            Assert.IsTrue(BotDriver.FixedGroundUnder(leaning), "the floor beside the flipper");
            NetworkPlayer.Local.Teleport(leaning, Quaternion.LookRotation(way));
            Assert.IsFalse(rig.Unsafe(leaning), "the flipper's sweep is floor while it rests");

            // A bot nose to a bumper from the middle's side, a bot broadside to the left slingshot's face, a bot over the drain.
            int kicksBefore = rig.Kicks;
            Vector3 bumper = rig.BumperAt(0), fromBumper = Flat(centre - bumper).normalized;
            bots[0].Teleport(bumper + fromBumper * 3.7f + Vector3.up * 0.5f, Quaternion.LookRotation(-fromBumper));
            Vector3 face = rig.SlingMiddle(0), kick = rig.SlingNormal(0);
            bots[1].Teleport(face + kick * 1.35f + Vector3.up * 0.5f, Quaternion.LookRotation(Vector3.Cross(Vector3.up, kick)));
            bots[2].Teleport(rig.Mouth + down * 3.5f + Vector3.up * 0.6f, Quaternion.LookRotation(down));

            // Both kicks land at once (the host sees both cars touching); each car leaves the way its kicker kicks.
            float bestFromBumper = 0f, bestFromSling = 0f;
            float until = Time.time + 2.5f;
            while (Time.time < until)
            {
                bestFromBumper = Mathf.Max(bestFromBumper, Vector3.Dot(Flat(bots[0].Car.Velocity), fromBumper));
                bestFromSling = Mathf.Max(bestFromSling, Vector3.Dot(Flat(bots[1].Car.Velocity), kick));
                yield return null;
            }
            Assert.GreaterOrEqual(rig.Kicks - kicksBefore, 2, "a bumper and a slingshot kicked");
            Assert.Greater(bestFromBumper, SumoPinballRig.BumperKick * 0.55f, $"the bumper kicked its car away ({Parked(bots[0])})");
            Assert.Greater(bestFromSling, SumoPinballRig.SlingKick * 0.45f, $"the slingshot kicked its car off its face ({Parked(bots[1])})");
            Assert.Greater(Flat(bots[0].transform.position - bumper).magnitude, rig.BumperRadius + 3.2f, $"and it went ({Parked(bots[0])})");
            Assert.IsTrue(sumo.Alive.Contains(bots[0]), "the car the bumper kicked toward the middle is still up");

            // A car in the drain is out.
            yield return WaitUntil(() => !sumo.Alive.Contains(bots[2]) || gm.State != GameState.Playing, 10f, "the car in the drain is out");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on");
            Assert.IsFalse(sumo.Alive.Contains(bots[2]), "a car in the drain falls out");

            // The left flipper: warned, then flicked. The car leaning on it goes up the table and stays on it.
            yield return WaitUntil(() => gm.RoundElapsed > SumoPinballRig.FirstWarn + 0.3f || gm.State != GameState.Playing, 20f, "the first warning");
            Assert.AreEqual(GameState.Playing, gm.State, "the round goes on");
            Assert.AreEqual(SumoPinballRig.FlipStage.Warn, rig.StageNow(0), "the left flipper warns");
            Assert.AreEqual(SumoPinballRig.FlipStage.Rest, rig.StageNow(1), "the right one rests meanwhile");
            Assert.AreEqual(0f, rig.RaiseNow(0), "it lies at rest while it warns");
            Assert.IsTrue(rig.Unsafe(leaning), "the bots are told its sweep is no floor now");
            Assert.IsTrue(rig.LeaveSoon(leaning, out Vector3 escape), "and a bot standing there is told to leave");
            Assert.Less(Vector3.Dot(Flat(escape - leaning), down), -3f, "up the table");
            Vector3 before = NetworkPlayer.Local.transform.position;
            Assert.Less(Flat(before - leaning).magnitude, 2f, $"the car still leans on the flipper ({Parked(NetworkPlayer.Local)})");

            float flicked = SumoPinballRig.FirstWarn + SumoPinballRig.Warn + SumoPinballRig.Flick;
            yield return WaitUntil(() => gm.RoundElapsed > flicked + 0.5f || gm.State != GameState.Playing, 20f, "the flick");
            Assert.AreEqual(SumoPinballRig.FlipStage.Up, rig.StageNow(0), "the flipper stands up");
            Assert.AreEqual(1f, rig.RaiseNow(0), 0.01f, "all the way");
            Vector3 after = NetworkPlayer.Local.transform.position;
            Assert.Greater(Vector3.Dot(Flat(after - before), way), 2.5f, $"the car that leaned on it was batted up the table ({Parked(NetworkPlayer.Local)})");
            Assert.IsFalse(BotDriver.FixedGroundUnder(rig.FlipperPivot(0) + rig.FlipperRest(0) * (rig.FlipperLength(0) * 0.6f) - way * 1.2f + Vector3.up * 0.5f),
                "the drain's edge under the flipper is bare");

            float home = flicked + SumoPinballRig.Up + SumoPinballRig.Drop;
            yield return WaitUntil(() => gm.RoundElapsed > home + 0.6f || gm.State != GameState.Playing, 20f, "the flipper home");
            if (gm.State == GameState.Playing)
            {
                Assert.AreEqual(0f, rig.RaiseNow(0), 0.01f, "the flipper lies at rest again");
                Assert.IsFalse(rig.Unsafe(leaning), "and its sweep is floor again");
                Assert.IsTrue(sumo.Alive.Contains(NetworkPlayer.Local), $"the batted car is still on the table ({Parked(NetworkPlayer.Local)})");
            }
        }

        // Eight cars: every one starts on its wheels on the field, and with the bots driving nobody is off in the first
        // seconds and most of them are still up when the first flipper has come and gone.
        [UnityTest]
        public IEnumerator EightCars_Fit_AndTheBotsLastAWhile()
        {
            yield return StartOnTable(bots: 7, localIsBot: true);
            Assert.AreEqual(8, sumo.Alive.Count, "eight cars in the round");
            Vector3 centre = sumo.Arena.center.position;
            var rig = SumoPinballRig.Instance;
            yield return WaitUntil(() => gm.RoundElapsed > 0.5f, 10f, "the first half second");
            var cars = sumo.Alive.Where(p => p).ToList();
            for (int i = 0; i < cars.Count; i++)
            {
                Assert.Less(Flat(cars[i].transform.position - centre).magnitude, 16f, $"{cars[i].DisplayName} starts on the ring round the dome");
                Assert.Greater(cars[i].transform.position.y, centre.y - 0.5f, $"{cars[i].DisplayName} starts on the floor");
                for (int j = i + 1; j < cars.Count; j++)
                    Assert.Greater(Vector3.Distance(cars[i].transform.position, cars[j].transform.position), 3f, "no two cars start in one spot");
            }
            yield return WaitUntil(() => gm.RoundElapsed > 3f || gm.State != GameState.Playing, 20f, "the first seconds");
            Assert.GreaterOrEqual(sumo.Alive.Count, 7, "nobody drives straight off the table");
            // (Sumo's bots shove each other off for a living: half of them up after ten seconds is a round going well.)
            yield return WaitUntil(() => gm.RoundElapsed > 10f || gm.State != GameState.Playing, 60f, "ten seconds");
            Assert.GreaterOrEqual(sumo.Alive.Count, 4, $"the bots last a while (alive {sumo.Alive.Count} at {gm.RoundElapsed:0.0} s)");
            // The bots' own rules of the table: where a flipper lies is no floor to plan on, the field is.
            Assert.IsTrue(rig.Unsafe(rig.FlipperPivot(1) + rig.FlipperRest(1) * (rig.FlipperLength(1) * 0.5f)), "where a flipper lies is no floor for the bots to plan on");
            Assert.IsFalse(rig.Unsafe(centre + Vector3.Cross(Vector3.up, Flat(rig.Mouth - centre).normalized) * 9f), "the field is");
        }

        // ================= A round of bots, traced (explicit) =================

        [UnityTest, Explicit, Category("Playtest"), Timeout(int.MaxValue)]
        public IEnumerator BotsPlayARound()
        {
            string folder = Path.GetFullPath(Environment.GetEnvironmentVariable("PINBALL_OUT") is { Length: > 0 } o ? o : "Recordings/Pinball");
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("PINBALL_SECONDS"), out float s) ? s : 60f;
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("PINBALL_ROUNDS"), out int n) ? Mathf.Max(1, n) : 1;
            Directory.CreateDirectory(folder);
            var report = new List<string>();
            var problems = new List<string>();
            void Log(string line)
            {
                report.Add(line);
                Debug.Log("[Pinball] " + line);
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
                yield return StartOnTable(bots: 7, localIsBot: true);
                for (int round = 1; round <= rounds; round++)
                {
                    int number = gm.RoundNumber;
                    yield return Trace(round, seconds, Log, round == 1 ? folder : null);
                    if (gm.State == GameState.Playing || round == rounds)
                    {
                        if (gm.State == GameState.Playing) gm.RequestEndMatch(); // a round still going at the trace's end: no next one
                        break;
                    }
                    // The match goes on by itself: sumo again (the only mode chosen), on the table again.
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

        static bool Shots => Environment.GetEnvironmentVariable("PINBALL_SHOTS") == "1" && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        // A still from a camera of its own (the main one's settings), placed and aimed about the arena's middle.
        static void Shot(string folder, string name, Vector3 centre, Vector3 from, Vector3 at)
        {
            const int Width = 640, Height = 360;
            var go = new GameObject("Pinball still");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 600f;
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
            bool shotCalm = !Shots || shotFolder == null, shotFlick = shotCalm;
            var rig = SumoPinballRig.Instance;
            Vector3 centre = sumo.Arena.center.position;
            Vector3 down = Flat(rig.Mouth - centre).normalized, across = Vector3.Cross(Vector3.up, down);
            var grid = BotGrid.For(sumo, gm.RoundNumber);
            log($"ROUND {round}: bots' map {grid?.OpenCount} cells; flippers swing {rig.FlipperSwing(0):0} / {rig.FlipperSwing(1):0} deg, {rig.FlipperLength(0):0.0} m long; " +
                $"{rig.BumperCount} bumpers, {rig.SlingCount} slingshots; mouth {Flat(rig.Mouth - centre).magnitude:0.0} m from the middle; alive {sumo.Alive.Count}");

            // Where a point is, by the plan: the field, the funnel between the slingshots, a flipper's sweep, the outlane, off it.
            string Where(Vector3 p)
            {
                if (p.y < centre.y - 1f) return "FALLING";
                if (rig.OnOutlane(p)) return "outlane";
                if (!BotDriver.FixedGroundUnder(new Vector3(p.x, centre.y + 0.5f, p.z))) return "OFF";
                if (rig.Unsafe(p)) return "sweep!";
                float along = Vector3.Dot(Flat(p - centre), down);
                return along > 6f ? "funnel" : along < -12f ? "top" : "field";
            }

            bool goals = Environment.GetEnvironmentVariable("PINBALL_GOALS") == "1";
            var lastPos = new Dictionary<NetworkPlayer, Vector3>();
            var lastWhere = new Dictionary<NetworkPlayer, string>();
            var wasAlive = new HashSet<NetworkPlayer>(sumo.Alive.Where(p => p));
            float next = 0f, t = 0f, speedSum = 0f;
            int outs = 0, samples = 0, early = 0, kicksFrom = rig.Kicks, drained = 0;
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
                    // Down the drain: it went out between the aprons, in front of the flippers' line.
                    bool drain = Vector3.Dot(Flat(off), down) > Flat(rig.Mouth - centre).magnitude - 6f && Mathf.Abs(Vector3.Dot(Flat(off), across)) < 10f;
                    if (drain) drained++;
                    log($"  OUT t{t:0.0} {p.DisplayName}: last on {lastWhere.GetValueOrDefault(p, "?")}{(drain ? " (DRAIN)" : string.Empty)}, flippers {rig.StageNow(0)}/{rig.StageNow(1)}, " +
                        $"at ({Vector3.Dot(off, across):0.0} across, {Vector3.Dot(off, down):0.0} down)");
                }
                if (!shotCalm && t >= 3f)
                {
                    shotCalm = true;
                    Shot(shotFolder, "1_table", centre, down * 44f + Vector3.up * 20f, -down * 6f);
                    Shot(shotFolder, "2_nest", centre, across * 3f + Vector3.up * 3.6f - down * 2f, -down * 19f + Vector3.up * 1f);
                    Shot(shotFolder, "3_below", centre, down * 58f + across * 44f + Vector3.down * 22f, Vector3.down * 4f);
                }
                if (!shotFlick && t >= SumoPinballRig.FirstWarn + SumoPinballRig.Warn + SumoPinballRig.Flick + 0.5f)
                {
                    shotFlick = true;
                    Shot(shotFolder, "4_flipper", centre, down * 6f + Vector3.up * 5f, down * 22f + Vector3.up * 0.3f);
                    Shot(shotFolder, "5_head", centre, down * 12f + Vector3.up * 5f, -down * 54f + Vector3.up * 16f);
                }
                if (t >= next)
                {
                    next += 1f;
                    string cars = string.Join(" | ", sumo.Alive.Where(p => p).Select(p =>
                    {
                        Vector3 off = p.transform.position - centre;
                        string line = $"{p.DisplayName.Split(' ')[0]} {Where(p.transform.position)} v{p.Car.Velocity.magnitude:0}";
                        if (!goals) return line;
                        // Where the mode sends it (across, down the table from the middle) and how fast, and what its driver does with that.
                        var goal = sumo.GetBotGoal(p);
                        var driver = p.GetComponent<BotDriver>();
                        string input = driver ? driver.DebugState.Substring(driver.DebugState.LastIndexOf("input", StringComparison.Ordinal) + 6) : "-";
                        Vector3 to = goal.Target - centre;
                        return line + $" at({Vector3.Dot(off, across):0},{Vector3.Dot(off, down):0})"
                                    + (goal.Active ? $" to({Vector3.Dot(to, across):0},{Vector3.Dot(to, down):0})@{goal.Speed:0}" : " idle") + $" in:{input}";
                    }));
                    log($"  t{t:00} flippers:{rig.StageNow(0)} {rig.RaiseNow(0):0.0} / {rig.StageNow(1)} {rig.RaiseNow(1):0.0} kicks {rig.Kicks - kicksFrom} alive {sumo.Alive.Count}: {cars}");
                }
                yield return null;
            }
            log($"SUMMARY round {round}: played {t:0.0} s, outs {outs} (in the first 4 s: {early}; down the drain: {drained}), alive {sumo.Alive.Count}, " +
                $"avg speed {(samples > 0 ? speedSum / samples : 0f):0.0}, kicks {rig.Kicks - kicksFrom}, state {gm.State}");
        }
    }
}
#endif
