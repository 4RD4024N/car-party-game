#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cameras;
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
    /// <summary>Single player: a closed local host with bots in the empty slots, driven by the modes' bot goals.</summary>
    public class SoloTests
    {
        GameManager gm;

        IEnumerator StartSolo(int bots)
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(bots);
            yield return WaitUntil(() => NetworkPlayer.All.Count == bots + 1, 6f, "bots join");
            gm = GameManager.Instance;
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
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

        IEnumerator Play<T>() where T : GameMode
        {
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is T));
            Assert.IsTrue(gm.CanStartMatch, "single player starts without readying up");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
        }

        [UnityTest]
        public IEnumerator Solo_ThreeBotsJoinAndRace()
        {
            yield return StartSolo(3);
            Assert.AreEqual(SessionMode.Solo, SessionManager.Instance.Mode);
            Assert.AreEqual(3, NetworkPlayer.All.Count(p => p.IsBot));
            Assert.IsNotNull(NetworkPlayer.Local);
            Assert.IsFalse(NetworkPlayer.Local.IsBot, "the camera's player is the human");
            Assert.AreEqual(4, NetworkPlayer.All.Select(p => p.Slot).Distinct().Count(), "everyone has a slot");

            yield return Play<RaceMode>();
            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            yield return WaitUntil(() => bots.Any(b => b.ModeValue >= 3), 40f, "a bot passes three gates");
            Debug.Log("[SoloTests] race progress: " + string.Join(", ", bots.Select(b => $"{b.DisplayName} {b.ModeValue}")));
        }

        // An emote goes round the room and pops up over the car; one a second at most. A bot's plate is over its car.
        [UnityTest]
        public IEnumerator Emote_ShowsOverTheCar_AndPlatesFloatOverOthers()
        {
            yield return StartSolo(2);
            var local = NetworkPlayer.Local;
            local.SendEmote(1);
            yield return WaitUntil(() => local.Emote == 1, 3f, "the emote comes back from the host");
            float first = local.EmoteTime;
            local.SendEmote(2);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(1, local.Emote, "a second emote straight after is held back");
            Assert.AreEqual(first, local.EmoteTime);

            var root = UnityEngine.Object.FindFirstObjectByType<CarParty.UI.GameUI>().GetComponent<UnityEngine.UIElements.UIDocument>().rootVisualElement;
            yield return null;
            var bubbles = UnityEngine.UIElements.UQueryExtensions.Query(root, null, "plate-emote").ToList()
                .Where(e => e.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.Flex
                            && e.parent.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.Flex).ToList();
            Assert.AreEqual(1, bubbles.Count, "the emote shows over the local car");
            var names = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(root, null, "plate-name").ToList()
                .Where(l => l.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.Flex && l.parent.resolvedStyle.display == UnityEngine.UIElements.DisplayStyle.Flex)
                .Select(l => l.text).ToList();
            Debug.Log("[SoloTests] plates: " + string.Join(", ", names));
            Assert.IsFalse(names.Contains(local.DisplayName), "no plate over the local car");
        }

        // Sumo: a car already going over the edge (held there, just past it and below the floor) is not chased off it.
        [UnityTest]
        public IEnumerator Sumo_BotDoesNotFollowACarOverTheEdge()
        {
            yield return StartSolo(2);
            yield return Play<SumoMode>();
            var mode = (SumoMode)gm.Mode;
            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            var (chaser, faller) = (bots[0], bots[1]);
            Vector3 middle = mode.Arena != null && mode.Arena.center ? mode.Arena.center.position : chaser.transform.position;
            float floor = mode.Arena != null ? mode.Arena.FloorY : middle.y;
            // The edge out from the chaser's start, away from the middle (some islands have a hole in the middle).
            Vector3 start = chaser.transform.position;
            Vector3 dir = new Vector3(start.x - middle.x, 0f, start.z - middle.z);
            dir = dir.sqrMagnitude > 0.5f ? dir.normalized : Vector3.right;
            Vector3 edge = new Vector3(start.x, floor, start.z);
            for (float d = 0.5f; d < 120f; d += 0.5f)
            {
                var p = new Vector3(start.x, floor, start.z) + dir * d;
                if (!BotDriver.FixedGroundUnder(p + Vector3.up * 0.5f)) break;
                edge = p;
            }
            Assert.IsFalse(BotDriver.FixedGroundUnder(edge + dir * 2.5f + Vector3.up * 0.5f), "found the edge");

            NetworkPlayer.Local.Teleport(new Vector3(middle.x, floor + 0.6f, middle.z), Quaternion.identity);
            chaser.Teleport(edge - dir * 4f + Vector3.up * 0.6f, Quaternion.LookRotation(dir));
            faller.Teleport(edge + dir * 2.5f + Vector3.up * -0.5f, Quaternion.LookRotation(dir));
            yield return new WaitForFixedUpdate();
            faller.Car.Body.isKinematic = true; // held there, going over for good
            for (float t = 0f; t < 3f; t += Time.deltaTime) yield return null;
            Vector3 at = chaser.transform.position;
            Debug.Log($"[SoloTests] sumo chaser at {at}, edge {edge}, floor {floor}");
            Assert.IsTrue(chaser.IsInWorld, "still in the round");
            Assert.Greater(at.y, floor - 1f, "did not drive off after it");
            Assert.IsTrue(BotDriver.FixedGroundUnder(at), "on the platform");
            // Not even up to the edge after it (from standing it can still brake there; at a ram's speed it could not).
            Assert.Greater(Vector3.Dot(edge - at, dir), 2f, "kept well back from the edge it went over");
        }

        [UnityTest]
        public IEnumerator Solo_CombatRace_BotsPickUpAndFire()
        {
            yield return StartSolo(3);
            yield return Play<CombatRaceMode>();
            Assert.IsInstanceOf<CombatRaceMode>(gm.Mode);
            ((CombatRaceMode)gm.Mode).LogShots = true;
            var show = GameObject.Find("CombatRaceShow");
            Assert.IsNotNull(show, "the power-up boxes are shown");
            int boxes = show.transform.Cast<Transform>().Count(t => t.name.StartsWith("Pickup_"));
            Debug.Log($"[SoloTests] combat race: {boxes} power-up boxes on the track");
            Assert.Greater(boxes, 6, "rows of boxes along the track");

            var bots = NetworkPlayer.All.Where(p => p.IsBot).ToList();
            var held = new HashSet<NetworkPlayer>();
            int used = 0;
            bool kitShown = false;
            float end = Time.realtimeSinceStartup + 75f;
            while (Time.realtimeSinceStartup < end && used < 2)
            {
                foreach (var bot in bots)
                {
                    bool holding = !string.IsNullOrEmpty(bot.Badge);
                    if (holding && bot.transform.Find("Body") is Transform body && body.Cast<Transform>().Any(t => t.name.StartsWith("Kit_")))
                        kitShown = true;
                    if (holding) held.Add(bot);
                    else if (held.Remove(bot)) used++;
                }
                yield return null;
            }
            Debug.Log($"[SoloTests] combat race: power-ups used by bots: {used}");
            Assert.GreaterOrEqual(used, 2, "bots pick power-ups up and use them");
            Assert.IsTrue(kitShown, "a car holding a power-up carries its kit");
        }

        // The catch-up within a combat race, as numbers: none for the leader, eased in with the gap, and what a "?" box
        // gives by how much help a car gets (the table is logged for tuning).
        [Test]
        public void CombatCatchUp_ScalesWithTheGap_AndTheLeaderGetsNone()
        {
            Assert.AreEqual(0f, CombatCatchUp.Help(0f), "the leader: none");
            Assert.AreEqual(0f, CombatCatchUp.Help(CombatCatchUp.GapStart), "close behind: none");
            Assert.AreEqual(1f, CombatCatchUp.Help(CombatCatchUp.GapFull), 1e-4f, "far behind: full");
            Assert.AreEqual(1f, CombatCatchUp.Help(CombatCatchUp.GapFull * 3f), 1e-4f);
            float last = 0f;
            for (float gap = 0f; gap <= CombatCatchUp.GapFull + 20f; gap += 10f)
            {
                float h = CombatCatchUp.Help(gap);
                Assert.GreaterOrEqual(h, last, $"never less help further back ({gap} m)");
                last = h;
            }
            // Help 0: everything as it always was.
            Assert.AreEqual(1f, CombatCatchUp.HitScale(0f));
            Assert.AreEqual(0.5f, CombatCatchUp.Keep(0.5f, 0f));
            Assert.AreEqual(Weapons.PickupRespawn, CombatCatchUp.Respawn(0f));
            Assert.AreEqual(Weapons.MysteryChance, CombatCatchUp.Mystery(0f));
            Assert.AreEqual(0f, CombatCatchUp.ItemHelp(0f, 0f));
            // Full help: softer hits, boxes back sooner.
            Assert.Less(CombatCatchUp.HitScale(1f), 1f);
            Assert.Greater(CombatCatchUp.Keep(0.5f, 1f), 0.5f);
            Assert.Less(CombatCatchUp.Respawn(1f), Weapons.PickupRespawn);
            Debug.Log($"[SoloTests] catch-up at full help: hits x{CombatCatchUp.HitScale(1f):F2}, a rocket leaves {CombatCatchUp.Keep(0.5f, 1f):P0} " +
                      $"of the speed (not 50%), boxes back in {CombatCatchUp.Respawn(1f):F1} s (not {Weapons.PickupRespawn} s), " +
                      $"{CombatCatchUp.Mystery(1f):P0} of them \"?\", boost x{1f + NetworkPlayer.HelpBoostPower:F2} push, " +
                      $"x{1f + NetworkPlayer.HelpBoostRefill:F1} refill, wait x{1f - NetworkPlayer.HelpBoostDelayCut:F1}");

            // A "?" box by help: the leader's draws untouched, more strong ones further back, never a drop alone at the back.
            var rng = new System.Random(7);
            const int draws = 40000;
            var strong = new HashSet<WeaponType> { WeaponType.Leader, WeaponType.Homing, WeaponType.Shockwave, WeaponType.Teleport,
                WeaponType.Hook, WeaponType.Shield, WeaponType.Nitro };
            float lastStrong = -1f;
            var table = new System.Text.StringBuilder("[SoloTests] \"?\" box by help (strong / nitro+leader missile / drop):");
            foreach (float h in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            foreach (bool alone in new[] { false, true })
            {
                int strongCount = 0, gapCloser = 0, drops = 0;
                for (int i = 0; i < draws; i++)
                {
                    var drawn = Weapons.Pick((float)rng.NextDouble());
                    var got = Weapons.CatchUp(drawn, h, alone, (float)rng.NextDouble(), (float)rng.NextDouble());
                    if (h <= 0f) Assert.AreEqual(drawn, got, "the leader gets just what was drawn");
                    if (strong.Contains(got)) strongCount++;
                    if (got is WeaponType.Nitro or WeaponType.Leader) gapCloser++;
                    if (Weapons.StrikesBehindOnly(got)) drops++;
                }
                float s = strongCount / (float)draws;
                table.Append($"\n  help {h:F2}{(alone ? " alone" : "      ")}: {s:P0} / {gapCloser / (float)draws:P0} / {drops / (float)draws:P0}");
                if (alone && h > 0f) Assert.AreEqual(0, drops, "alone at the back: no drop with nobody behind");
                if (!alone)
                {
                    Assert.Greater(s, lastStrong - 0.01f, "more strong power-ups further back");
                    lastStrong = s;
                }
            }
            Debug.Log(table.ToString());
        }

        // In a race: the human's car, left at the start (nobody drives it), falls far behind - it gets the catch-up on the
        // host and, replicated, on its car (the boost) and the HUD; the leader gets none, and more help further back.
        [UnityTest]
        public IEnumerator Solo_CombatRace_CatchUpHelpsTheBackNotTheLeader()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            yield return StartSolo(3);
            yield return Play<CombatRaceMode>();
            var mode = (CombatRaceMode)gm.Mode;
            var held = NetworkPlayer.Local;
            yield return WaitUntil(() => mode.GapOf(held) > CombatCatchUp.GapFull + 20f, 60f, "the field drives away from the car at the start");
            yield return new WaitForSeconds(0.6f); // the help worked out again and replicated

            var racing = NetworkPlayer.All.Where(p => p.IsInWorld).OrderBy(mode.GapOf).ToList();
            var leader = racing[0];
            Debug.Log("[SoloTests] catch-up: " + string.Join(", ", racing.Select(p =>
                $"{p.DisplayName} {mode.GapOf(p):F0} m help {mode.CatchUpOf(p):F2} (car {p.ModeHelp:F2})")));
            Assert.AreEqual(0f, mode.GapOf(leader), 0.01f);
            Assert.AreEqual(0f, mode.CatchUpOf(leader), "the leader gets no help");
            Assert.AreEqual(0f, leader.ModeHelp, "nor on its car");
            for (int i = 1; i < racing.Count; i++)
                Assert.GreaterOrEqual(mode.CatchUpOf(racing[i]), mode.CatchUpOf(racing[i - 1]), "more help further back");
            Assert.Greater(mode.CatchUpOf(held), 0.95f, "far behind: full help");
            Assert.AreEqual(mode.CatchUpOf(held), held.ModeHelp, 0.02f, "the help is on the car (the boost)");
            var header = new CarParty.Modes.Hud.HudObjective();
            mode.FillHudObjective(header);
            Assert.IsTrue(header.Chips.Any(c => c.Key == "hud.combat.catchup"), "the HUD tells the player");
        }

        [UnityTest]
        public IEnumerator CombatRace_RocketsFlyDownTheRoad()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            // Every combat race track, each a scene of its own (Scenes/Maps/Map_Combat_*).
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (System.IO.Path.GetFileName(path).StartsWith("Map_Combat"))
                    yield return SceneManager.LoadSceneAsync(System.IO.Path.GetFileNameWithoutExtension(path), LoadSceneMode.Additive);
            }
            yield return null;
            var tracks = UnityEngine.Object.FindObjectsByType<RaceTrackSet>().SelectMany(s => s.Tracks).ToList();
            Assert.IsNotEmpty(tracks);
            int shots = 0, early = 0;
            var flights = new List<float>();
            foreach (var track in tracks)
            foreach (var gate in track.gates)
            {
                // Fired from a car at the gate, straight down the road.
                Vector3 forward = Vector3.ProjectOnPlane(gate.forward, Vector3.up).normalized;
                Vector3 position = gate.position + forward * 3.2f + Vector3.up * Weapons.FlyHeight;
                Vector3 velocity = forward * Weapons.RocketSpeed;
                float flown = 0f;
                for (float t = 0f; t < 1f; t += 0.02f)
                {
                    CombatRaceNet.Step(ref position, ref velocity, null, 0.02f, out bool hit, out _);
                    if (hit) break;
                    flown = t + 0.02f;
                }
                shots++;
                flights.Add(flown);
                if (flown < 0.3f) early++;
            }
            flights.Sort();
            Debug.Log($"[SoloTests] rockets: {shots} shots from the gates, {early} down within 0.3 s, median flight {flights[flights.Count / 2]:F2} s (of 1 s)");
            Assert.Less(early, Mathf.Max(2, shots / 5), "a rocket flies down the road, it doesn't nose into it");
        }

        [UnityTest]
        public IEnumerator RoomChat_ReachesTheRoom_AndGoesWithIt()
        {
            yield return StartSolo(1);
            var me = NetworkPlayer.Local;
            me.SendChat("  merhaba ​  dünya ");
            yield return WaitUntil(() => RoomChat.Lines.Count == 1, 3f, "the line arrives");
            Assert.AreEqual("merhaba dünya", RoomChat.Lines[0].Text, "trimmed, spaces squeezed, invisible characters gone");
            Assert.AreEqual(me.DisplayName, RoomChat.Lines[0].Name);
            me.SendChat(new string('x', 300));
            yield return null;
            Assert.AreEqual(2, RoomChat.Lines.Count);
            Assert.IsTrue(RoomChat.Lines[1].IsNotice, "too long: not sent, the player is told");

            // Not during a match: the chat is the lobby's.
            yield return Play<RaceMode>();
            me.SendChat("maçta");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(2, RoomChat.Lines.Count, "no chat mid-match");

            SessionManager.Instance.LeaveRoom();
            yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "leave");
            yield return null;
            yield return null;
            Assert.AreEqual(0, RoomChat.Lines.Count, "what was said in the room is gone with it");
        }

        [Test]
        public void RoomChat_Guard_StopsFloods()
        {
            var guard = new RoomChat.Guard();
            float t = 0f;
            Assert.AreEqual(RoomChat.Refusal.None, guard.Check("selam", t));
            Assert.AreEqual(RoomChat.Refusal.TooFast, guard.Check("hemen", t + 0.2f), "a short gap between lines");
            Assert.AreEqual(RoomChat.Refusal.TooLong, guard.Check(new string('x', RoomChat.MaxLength + 1), t + 1f));
            // The same line: twice is fine, a third time in a row is not.
            Assert.AreEqual(RoomChat.Refusal.None, guard.Check("gg", t += 1f));
            Assert.AreEqual(RoomChat.Refusal.None, guard.Check("GG", t += 1f));
            Assert.AreEqual(RoomChat.Refusal.Repeated, guard.Check("gg", t += 1f));
            // Five lines in ten seconds; the sixth mutes for a while.
            for (int i = 0; i < 2; i++) Assert.AreEqual(RoomChat.Refusal.None, guard.Check($"satır {i}", t += 1f));
            Assert.AreEqual(RoomChat.Refusal.Muted, guard.Check("bir tane daha", t += 1f));
            Assert.Greater(guard.MutedFor(t), 10f);
            Assert.AreEqual(RoomChat.Refusal.Muted, guard.Check("hâlâ", t + 5f), "still muted");
            Assert.AreEqual(RoomChat.Refusal.None, guard.Check("tamam", t + RoomChat.Guard.MuteTime + 0.1f), "free again");
        }

        [UnityTest]
        public IEnumerator Solo_RobberBotFindsLootInTheCity()
        {
            yield return StartSolo(1);
            typeof(CopsAndRobbersMode).GetField("onlyMap", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is CopsAndRobbersMode), "Map_City");
            yield return Play<CopsAndRobbersMode>();
            var bot = NetworkPlayer.All.First(p => p.IsBot);
            Assert.That(bot.Badge, Does.StartWith(CopsAndRobbersMode.RobberBadge), "with two players the bot is the robber this round");
            var nav = gm.Mode.Navigation;
            Debug.Log($"[SoloTests] city graph: {nav.Count} points, {nav.LinkCount} links, {nav.IsolatedCount} isolated");
            var driver = bot.GetComponent<BotDriver>();
            for (int i = 0; i < 12 && bot.ModeValue < 1; i++)
            {
                yield return new WaitForSeconds(5f);
                Debug.Log($"[SoloTests] t={5 * (i + 1)}s {driver.DebugState} badge {bot.Badge}");
            }
            Assert.GreaterOrEqual(bot.ModeValue, 1, "the robber bot picks up a bag");
            Debug.Log($"[SoloTests] robber bot: {bot.Badge}, status {gm.ModeStatus}");
        }

        [UnityTest]
        public IEnumerator Camera_EliminationCyclesSurvivorsAndReturnsOnRespawn()
        {
            yield return StartSolo(3);
            yield return Play<BombMode>();
            var camera = UnityEngine.Object.FindAnyObjectByType<ChaseCamera>();
            var local = NetworkPlayer.Local;
            Assert.IsNotNull(camera);
            Assert.AreEqual(local.transform, camera.Target);
            Assert.IsFalse(camera.IsSpectating);

            local.SetInWorld(false);
            yield return null;
            Assert.IsTrue(camera.IsSpectating);
            Assert.IsNotNull(camera.SpectatedPlayer);
            Assert.IsTrue(camera.SpectatedPlayer.IsBot);
            Assert.AreEqual(camera.SpectatedPlayer.transform, camera.Target);
            var first = camera.SpectatedPlayer;
            camera.CycleSpectator(1);
            Assert.AreNotEqual(first, camera.SpectatedPlayer);
            camera.CycleSpectator(-1);
            Assert.AreEqual(first, camera.SpectatedPlayer, "cycling wraps in slot order");

            first.SetInWorld(false);
            yield return null;
            Assert.AreNotEqual(first, camera.SpectatedPlayer, "eliminated targets are skipped automatically");
            var second = camera.SpectatedPlayer;
            second.NetworkObject.Despawn();
            yield return null;
            Assert.AreNotEqual(second, camera.SpectatedPlayer, "disconnected targets are skipped");
            Assert.IsNotNull(camera.SpectatedPlayer);

            foreach (CarCameraMode mode in Enum.GetValues(typeof(CarCameraMode)))
            {
                camera.SetMode(mode);
                yield return null;
                Assert.AreEqual(mode, camera.Mode);
                Assert.IsTrue(camera.IsSpectating);
                Assert.IsFalse(float.IsNaN(camera.transform.position.x));
            }
            camera.SetMode(CarCameraMode.Follow);
            camera.SpectatedPlayer.SetInWorld(false);
            yield return null;
            Assert.IsNull(camera.Target, "no survivors: do not follow the eliminated local car");
            foreach (CarCameraMode mode in Enum.GetValues(typeof(CarCameraMode)))
            {
                camera.SetMode(mode);
                Vector3 heldPosition = camera.transform.position;
                yield return null;
                Assert.AreEqual(heldPosition, camera.transform.position, "no survivors: hold every camera mode");
            }

            local.SetInWorld(true);
            yield return null;
            Assert.IsFalse(camera.IsSpectating);
            Assert.AreEqual(local.transform, camera.Target);
            Assert.IsNull(camera.SpectatedPlayer);
        }

        [UnityTest]
        public IEnumerator Solo_RemovingABotFreesItsSlot()
        {
            yield return StartSolo(7);
            Assert.AreEqual(8, SessionManager.Instance.MaxPlayers, "rooms of eight");
            Assert.IsFalse(SessionManager.Instance.CanAddBot, "room full");
            SessionManager.Instance.RemoveBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 7, 2f, "bot removed");
            Assert.IsTrue(SessionManager.Instance.CanAddBot);
            SessionManager.Instance.AddBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 8, 2f, "bot added back");
        }

        // Eight cars on arenas and tracks drawn for four: everyone gets a start of their own.
        static void AssertStartsApart(string what)
        {
            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld).ToList();
            for (int i = 0; i < cars.Count; i++)
                for (int j = i + 1; j < cars.Count; j++)
                    Assert.Greater(Vector3.Distance(cars[i].transform.position, cars[j].transform.position), 2.5f,
                        $"{what}: {cars[i].DisplayName} and {cars[j].DisplayName} start apart");
        }

        /// <summary>
        /// Every mode with a full room of eight, one after another (back to the room between them, not a new one):
        /// everyone starts apart; once it plays every car stands on its four wheels and the mode has a status line; and
        /// where bots route over a map of the arena (<see cref="BotGrid"/>) the map has the starts on it and a route
        /// between the two furthest apart that runs into nothing fixed. Failures are gathered, every mode is seen.
        /// </summary>
        [UnityTest]
        [Timeout(600000)]
        public IEnumerator EightPlayers_EveryModeStartsWell()
        {
            yield return StartSolo(7);
            var failures = new List<string>();
            var report = new List<string>();
            int count = gm.Modes.Count;
            for (int index = 0; index < count; index++)
            {
                if (gm.State != GameState.Lobby)
                {
                    gm.SendMessage("ReturnToLobby");
                    yield return WaitUntil(() => gm.State == GameState.Lobby, 3f, "back in the room");
                }
                gm.SelectMode(index);
                gm.RequestStartMatch();
                yield return WaitUntil(() => gm.State == GameState.Countdown, 20f, "countdown");
                yield return new WaitForSeconds(0.6f);
                var mode = gm.Mode;
                string name = mode.DisplayName;
                AssertStartsApart(name);

                yield return WaitUntil(() => gm.State == GameState.Playing, 25f, $"{name} playing");
                yield return new WaitForSeconds(0.5f);
                // (Not on the dyno: the cars are set on its rollers and held there, a wheel can sit over a roller's gap.)
                foreach (var p in NetworkPlayer.All.Where(p => p && p.IsInWorld && p.Car && !(mode is DynoMode)))
                    if (p.Car.GroundedWheelCount != 4)
                        failures.Add($"{name}: {p.DisplayName} on {p.Car.GroundedWheelCount} wheels, not standing on the arena");
                // A mode still on text has its status line; one on the HUD data (UI_HUD_PLAN 10) a row per player instead.
                if (mode.HudLayout == CarParty.Modes.Hud.HudArchetype.Legacy)
                {
                    if (string.IsNullOrEmpty(gm.ModeStatus)) failures.Add($"{name}: no status line");
                }
                else
                {
                    var rows = new List<CarParty.Modes.Hud.HudRankEntry>();
                    mode.HudRanks(gm.Players, rows);
                    if (rows.Count == 0) failures.Add($"{name}: no rows in the HUD's tower");
                }

                // The bots' map of the arena.
                if (!mode.BotsUseGrid || mode.Navigation != null) continue;
                BotGrid.Clear();
                float built = Time.realtimeSinceStartup;
                var grid = BotGrid.For(mode, gm.RoundNumber);
                float ms = (Time.realtimeSinceStartup - built) * 1000f;
                if (grid == null || grid.OpenCount <= 60)
                {
                    failures.Add($"{name}: no bot map, or hardly any drivable ground ({grid?.OpenCount ?? 0} cells)");
                    continue;
                }
                var starts = Enumerable.Range(0, 8).Select(s => mode.GetSpawnPose(s).position).ToList();
                int onMap = starts.Count(grid.IsOpen);
                var (a, b) = starts.SelectMany(p => starts, (p, q) => (p, q)).OrderByDescending(t => (t.p - t.q).sqrMagnitude).First();
                var route = grid.Path(a, b);
                int clear = 0;
                Vector3 from = a;
                foreach (var point in route)
                {
                    if (BotNavGraph.Clear(from, point)) clear++;
                    from = point;
                }
                report.Add($"{name}: {grid.Width}x{grid.Depth}@{grid.CellSize:F1} m, {grid.OpenCount} open, {ms:F0} ms, starts {onMap}/8, route {route.Count} legs, {clear} clear");
                if (onMap < 6) failures.Add($"{name}: only {onMap}/8 starts on the bot map");
                if (clear < route.Count - 1) failures.Add($"{name}: the bots' route runs into something ({clear}/{route.Count} legs clear)");
                if (ms > 1500f) failures.Add($"{name}: the bot map took {ms:F0} ms to build");
            }
            Debug.Log("[SoloTests] bot maps:\n" + string.Join("\n", report));
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator CopsAndRobbers_TheHostsSplit()
        {
            yield return StartSolo(6);
            var rules = gm.Rules;
            rules.Cops = 2;
            gm.SetRules(rules);
            yield return null;
            yield return Play<CopsAndRobbersMode>();
            Assert.AreEqual(2, NetworkPlayer.All.Count(p => p.Badge == CopsAndRobbersMode.CopBadge), "two cops");
            Assert.AreEqual(5, NetworkPlayer.All.Count(p => p.Badge.StartsWith(CopsAndRobbersMode.RobberBadge)), "five robbers");
        }

        [UnityTest]
        public IEnumerator Football_ThreeAgainstFour()
        {
            yield return StartSolo(6);
            var rules = gm.Rules;
            rules.FootballRed = 3;
            gm.SetRules(rules);
            yield return null;
            yield return Play<FootballMode>();
            Assert.AreEqual(3, NetworkPlayer.All.Count(p => p.Badge == FootballMode.RedTeam), "three for Kırmızı");
            Assert.AreEqual(4, NetworkPlayer.All.Count(p => p.Badge == FootballMode.BlueTeam), "four for Mavi");
        }

        [UnityTest]
        public IEnumerator Sumo_InTeams_TheLastTeamStandingScores()
        {
            yield return StartSolo(3);
            var rules = gm.Rules;
            rules.SumoTeams = true;
            gm.SetRules(rules);
            yield return null;
            yield return Play<SumoMode>();
            var red = NetworkPlayer.All.Where(p => p.Badge == SumoMode.RedTeam).ToList();
            var blue = NetworkPlayer.All.Where(p => p.Badge == SumoMode.BlueTeam).ToList();
            Assert.AreEqual(2, red.Count, "two a side");
            Assert.AreEqual(2, blue.Count, "two a side");
            foreach (var p in blue) p.Teleport(p.transform.position + Vector3.down * 60f, p.transform.rotation);
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 5f, "Mavi is out");
            CollectionAssert.AreEquivalent(red, gm.RoundWinners.ToList(), "all of Kırmızı scores");
        }

        [UnityTest]
        public IEnumerator NightHunt_HuntersAndHiders_ATouchCatches()
        {
            yield return StartSolo(3);
            var rules = gm.Rules;
            rules.Creatures = 1;
            gm.SetRules(rules);
            yield return null;
            yield return Play<NightHuntMode>();
            var hunters = NetworkPlayer.All.Where(NightHuntMode.IsHunter).ToList();
            var hiders = NetworkPlayer.All.Where(NightHuntMode.IsHider).ToList();
            Assert.AreEqual(1, hunters.Count, "one hunter");
            Assert.AreEqual(3, hiders.Count, "three hiders");
            Assert.IsFalse(hunters[0].InputEnabled, "the hunter waits in the chapel");
            Assert.IsTrue(hiders.All(h => gm.Mode.AllowsMuffle(h)), "hiders may shut their exhaust");
            Assert.IsFalse(gm.Mode.AllowsMuffle(hunters[0]), "the hunter may not");

            yield return WaitUntil(() => hunters[0].InputEnabled, 15f, "the hunter let out");
            var prey = hiders[0];
            var hunter = hunters[0];
            hunter.Teleport(prey.transform.position + prey.transform.right * 2.2f, prey.transform.rotation);
            yield return WaitUntil(() => !prey.IsInWorld, 3f, "caught by a touch");
            Assert.AreEqual(1, hunter.ModeValue, "the hunter's catch counted");
        }

        [UnityTest]
        public IEnumerator TrafficHunt_PoliceAndHiders_StreetCarsAndATouchCatches()
        {
            yield return StartSolo(3);
            var rules = gm.Rules;
            rules.Chasers = 1;
            rules.Traffic = (byte)MatchRules.TrafficLevel.Light;
            gm.SetRules(rules);
            yield return null;
            yield return Play<TrafficHuntMode>();
            var hunters = NetworkPlayer.All.Where(TrafficHuntMode.IsHunter).ToList();
            var hiders = NetworkPlayer.All.Where(TrafficHuntMode.IsHider).ToList();
            Assert.AreEqual(1, hunters.Count, "one police car");
            Assert.AreEqual(3, hiders.Count, "three hiders");
            Assert.IsFalse(hunters[0].InputEnabled, "the police wait at the station");
            var street = UnityEngine.Object.FindObjectsByType<TrafficCar>();
            Assert.AreEqual(rules.TrafficCars, street.Length, "the street traffic is out");
            var before = street.Select(c => c.transform.position).ToList();
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(street.Where((c, i) => Vector3.Distance(c.transform.position, before[i]) > 3f).Count() > street.Length / 2,
                "the street cars drive");

            yield return WaitUntil(() => hunters[0].InputEnabled, 20f, "the police let out");
            var prey = hiders[0];
            var hunter = hunters[0];
            hunter.Teleport(prey.transform.position + prey.transform.right * 2.2f, prey.transform.rotation);
            yield return WaitUntil(() => !prey.IsInWorld, 3f, "caught by a touch");
            Assert.AreEqual(1, hunter.ModeValue, "the catch counted");
        }

        [UnityTest]
        public IEnumerator ModeList_PlaysOnlyTheChosenModes()
        {
            yield return StartSolo(1);
            int sumo = gm.Modes.ToList().FindIndex(m => m is SumoMode);
            int bomb = gm.Modes.ToList().FindIndex(m => m is BombMode);
            Assert.AreEqual(gm.Modes.Count, gm.EnabledModeCount, "every mode is in the list at first");
            gm.SetAllModes(false);
            yield return null;
            Assert.AreEqual(0, gm.EnabledModeCount);
            Assert.IsFalse(gm.CanStartMatch, "nothing to play");
            gm.ToggleMode(sumo);
            gm.ToggleMode(bomb);
            yield return null;
            Assert.AreEqual(2, gm.EnabledModeCount);
            gm.RequestStartMatch();
            var played = new List<GameMode>();
            for (int round = 0; round < 3; round++)
            {
                yield return WaitUntil(() => gm.State == GameState.Countdown, 20f, "a round");
                played.Add(gm.Mode);
                gm.SendMessage("ReturnToLobby");
                yield return WaitUntil(() => gm.State == GameState.Lobby, 3f, "back in the room");
                gm.RequestStartMatch();
            }
            Assert.IsTrue(played.All(m => m is SumoMode || m is BombMode), "only the chosen modes");
        }
    }
}
#endif
