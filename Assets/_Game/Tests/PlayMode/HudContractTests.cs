#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Modes.Hud;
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
    /// The HUD data contract (H-01): a mode moved to it gives every machine the same HUD from replicated state alone.
    /// The race is played hosted alone; then the host's own rule state (its track pick, the round's players, the
    /// winner) is taken away for a moment - what a client has - and the HUD must come out the same.
    /// </summary>
    public class HudContractTests
    {
        GameManager gm;
        NetworkPlayer player;

        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            gm = GameManager.Instance;
            player = NetworkPlayer.Local;
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Loc.ResetForTesting();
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

        [UnityTest]
        public IEnumerator Race_HudComesFromReplicatedState()
        {
            int index = gm.Modes.ToList().FindIndex(m => m.GetType() == typeof(RaceMode));
            Assert.GreaterOrEqual(index, 0, "the race is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);

            var race = (RaceMode)gm.Mode;
            Assert.AreEqual(HudArchetype.Race, race.HudLayout);
            var gates = race.Gates;
            for (int i = 0; i < 2; i++)
            {
                var gate = gates[i % gates.Count];
                player.Teleport(gate.position + Vector3.up * 0.6f, gate.rotation);
                int passed = i;
                yield return WaitUntil(() => player.ModeValue > passed, 2f, $"gate {i}");
            }
            yield return null;

            var host = Snapshot(race);
            Assert.AreEqual(1, host.ranks.Count(r => r.Player == player), "the local player has a row");
            Assert.AreEqual("hud.race.gate", host.personal.Sub.Key);
            Assert.AreEqual(3f, host.personal.Sub.A, "two gates passed: the third is next");
            Assert.AreEqual(gates.Count, (int)host.personal.Sub.B);
            Assert.AreEqual("hud.race.lap", host.objective.Counters.Single().Key);
            Assert.AreEqual(1, host.arrows.Count, "the next gate");
            Assert.AreEqual(gates[2 % gates.Count].position, host.arrows[0].Position);

            // What a client has: no track pick, no round player list, no winner.
            var trackField = typeof(RaceMode).GetField("track", BindingFlags.Instance | BindingFlags.NonPublic);
            var playersField = typeof(GameMode).GetField("<Players>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(trackField, "RaceMode.track");
            Assert.IsNotNull(playersField, "GameMode.Players");
            object track = trackField.GetValue(race), players = playersField.GetValue(race);
            trackField.SetValue(race, null);
            playersField.SetValue(race, null);
            try
            {
                yield return null; // a new frame: nothing cached from the host's pass
                var client = Snapshot(race);
                CollectionAssert.AreEqual(host.ranks.Select(Row).ToList(), client.ranks.Select(Row).ToList(), "the tower");
                Assert.AreEqual(host.personal.Main.ToString(), client.personal.Main.ToString(), "the plate");
                Assert.AreEqual(host.personal.Sub.ToString(), client.personal.Sub.ToString(), "the plate's line");
                Assert.AreEqual(host.objective.Counters.Single().Value, client.objective.Counters.Single().Value, "the lap");
                Assert.AreEqual(host.arrows[0].Position, client.arrows[0].Position, "the next gate");
            }
            finally
            {
                trackField.SetValue(race, track);
                playersField.SetValue(race, players);
            }

            // Rendered on this machine, in its language: no host text in it.
            Loc.SetLanguage("tr", save: false);
            Assert.AreEqual($"KAPI 3/{gates.Count}", host.personal.Sub.Render());
            Loc.SetLanguage("en", save: false);
            Assert.AreEqual($"GATE 3/{gates.Count}", host.personal.Sub.Render());
        }

        // M-01: the other race modes on the same contract - laid out as a race, no host text, and the same HUD with the
        // host's round player list taken away (what a client has).
        [UnityTest] public IEnumerator StuntRace_HudComesFromReplicatedState() => RaceFamily<StuntRaceMode>();
        [UnityTest] public IEnumerator MineRace_HudComesFromReplicatedState() => RaceFamily<MineRaceMode>();
        [UnityTest] public IEnumerator RedLight_HudComesFromReplicatedState() => RaceFamily<RedLightMode>();
        [UnityTest] public IEnumerator Labyrinth_HudComesFromReplicatedState() => RaceFamily<LabyrinthMode>();

        // M-02: the combat race on the race's contract, and the power-up in hand in zone F - a "?" turning over, then
        // forward and back for one aimed at a car, one slot for one dropped behind - with its icon on the tower's row.
        [UnityTest]
        public IEnumerator CombatRace_PowerUpInTheSlots()
        {
            yield return RaceFamily<CombatRaceMode>();
            var mode = (CombatRaceMode)gm.Mode;
            var slots = new List<HudSlot>();

            player.SetBadge(Weapons.Name(WeaponType.Rocket));
            yield return null;
            mode.FillHudSlots(player, slots);
            Assert.AreEqual(HudIcon.PowerUp, slots[0].Icon, "a \"?\" while it turns over");
            yield return new WaitForSeconds(0.6f);
            slots.Clear();
            mode.FillHudSlots(player, slots);
            Assert.AreEqual(2, slots.Count, "forward and back");
            Assert.AreEqual(HudIcon.Rocket, slots[0].Icon);
            Assert.AreEqual("Fire", slots[0].Action);
            Assert.AreEqual("FireBack", slots[1].Action);
            Assert.IsTrue(Loc.Has(slots[0].NameKey), slots[0].NameKey);

            player.SetBadge(Weapons.Name(WeaponType.Mine));
            yield return null;
            slots.Clear();
            mode.FillHudSlots(player, slots);
            yield return new WaitForSeconds(0.6f);
            slots.Clear();
            mode.FillHudSlots(player, slots);
            Assert.AreEqual(1, slots.Count, "a mine is dropped behind either way: one slot");
            Assert.AreEqual(HudIcon.Mine, slots[0].Icon);

            var ranks = new List<HudRankEntry>();
            mode.HudRanks(gm.Players, ranks);
            Assert.AreEqual(HudIcon.Mine, ranks.Single(r => r.Player == player).Badge, "held, on the tower's row");

            player.SetBadge(string.Empty);
            yield return null;
            slots.Clear();
            mode.FillHudSlots(player, slots);
            Assert.AreEqual(0, slots.Count, "empty-handed: no slot");
        }

        // M-08: the points modes on the contract (a map built in code has no name to show).
        [UnityTest] public IEnumerator KingOfTheHill_HudComesFromReplicatedState() => RaceFamily<KingOfTheHillMode>(HudArchetype.Points, named: false);
        [UnityTest] public IEnumerator Parking_HudComesFromReplicatedState() => RaceFamily<ParkingMode>(HudArchetype.Points, named: false);
        [UnityTest] public IEnumerator Paint_HudComesFromReplicatedState() => RaceFamily<PaintMode>(HudArchetype.Points);
        [UnityTest] public IEnumerator Drift_HudComesFromReplicatedState() => RaceFamily<DriftMode>(HudArchetype.Points, named: false);

        // M-06: the team modes on the contract (a map built in code has no name to show).
        [UnityTest] public IEnumerator Football_HudComesFromReplicatedState() => RaceFamily<FootballMode>(HudArchetype.Team, named: false);
        [UnityTest] public IEnumerator CaptureTheFlag_HudComesFromReplicatedState() => RaceFamily<CaptureTheFlagMode>(HudArchetype.Team);
        [UnityTest] public IEnumerator KingCar_HudComesFromReplicatedState() => RaceFamily<KingCarMode>(HudArchetype.Team);

        // M-07: the hunts on the contract: laid out asymmetric, the local side only on the tower.
        [UnityTest] public IEnumerator CopsAndRobbers_HudComesFromReplicatedState() => RaceFamily<CopsAndRobbersMode>(HudArchetype.Asymmetric, named: false);
        [UnityTest] public IEnumerator NightHunt_HudComesFromReplicatedState() => RaceFamily<NightHuntMode>(HudArchetype.Asymmetric);
        [UnityTest] public IEnumerator TrafficHunt_HudComesFromReplicatedState() => RaceFamily<TrafficHuntMode>(HudArchetype.Asymmetric);

        // M-03: the elimination rounds on the contract.
        [UnityTest] public IEnumerator Sumo_HudComesFromReplicatedState() => RaceFamily<SumoMode>(HudArchetype.Elimination, named: false);
        [UnityTest] public IEnumerator Spleef_HudComesFromReplicatedState() => RaceFamily<SpleefMode>(HudArchetype.Elimination);
        [UnityTest] public IEnumerator NumberFloor_HudComesFromReplicatedState() => RaceFamily<NumberFloorMode>(HudArchetype.Elimination);
        [UnityTest] public IEnumerator Tron_HudComesFromReplicatedState() => RaceFamily<TronMode>(HudArchetype.Elimination);

        // M-04: the bomb on the contract as an elimination round: the fuse a bar with no number, the bomb on the
        // carrier's row, the throw in zone F, the plate's "you have it".
        [UnityTest]
        public IEnumerator Bomb_FuseAndThrow()
        {
            yield return RaceFamily<BombMode>(HudArchetype.Elimination);
            var mode = (BombMode)gm.Mode;
            Assert.AreEqual("BOMBA", player.Badge, "alone: the bomb is the host's");
            var objective = new HudObjective();
            mode.FillHudObjective(objective);
            Assert.That(objective.Fuse, Is.InRange(0.01f, 1f), "the fuse burns under the header");
            var ranks = new List<HudRankEntry>();
            mode.HudRanks(gm.Players, ranks);
            Assert.AreEqual(HudIcon.Bomb, ranks.Single(r => r.Player == player).Badge, "the bomb on the carrier's row");
            var personal = new HudPersonal();
            mode.FillHudPersonal(player, personal);
            Assert.AreEqual("hud.bomb.you", personal.Sub.Key);
            var slots = new List<HudSlot>();
            mode.FillHudSlots(player, slots);
            Assert.AreEqual(1, slots.Count, "the throw");
            Assert.AreEqual(HudIcon.Bomb, slots[0].Icon);
            Assert.AreEqual("Horn", slots[0].Action);
            Assert.IsFalse(slots[0].Lit, "nobody to throw it at");
            Assert.IsTrue(mode.HudCarrying(player, out float seconds) && seconds > 5f, "a fresh fuse");
            Assert.IsTrue(mode.HudCenter(player).main.IsEmpty, "no last call with a fresh fuse");
        }

        // M-09: the dyno on the contract (its own middle): the best power on the tower and the plate, and this machine's
        // console - the key strip, the three heat tries, first gear - read from its own run.
        [UnityTest]
        public IEnumerator Dyno_ConsoleFromTheLocalRun()
        {
            yield return RaceFamily<DynoMode>(HudArchetype.Special);
            var mode = (DynoMode)gm.Mode;
            Assert.IsTrue(mode.HudConsole(out var view), "a console while the round is on");
            Assert.AreEqual(DynoMode.DynoPhase.Running, view.Phase);
            Assert.AreEqual(4, view.Keys.Count, "the key to press and the three after it");
            Assert.AreEqual(view.Heat, view.HeatLeft, "every heat try left");
            Assert.AreEqual(1, view.Gear);
            Assert.That(view.Left, Is.InRange(0.01f, 1f), "the first key's time running");
            foreach (int key in view.Keys) Assert.AreNotEqual("?", DynoMode.KeyLabel(key));
            var personal = new HudPersonal();
            mode.FillHudPersonal(player, personal);
            Assert.AreEqual("hud.dyno.peak", personal.Main.Key);
            Assert.AreEqual("hud.dyno.now", personal.Sub.Key);
            player.ReportToMode(240, 0);
            yield return WaitUntil(() => player.ModeValue == 240, 2f, "power counted");
            var ranks = new List<HudRankEntry>();
            mode.HudRanks(gm.Players, ranks);
            Assert.AreEqual(240f, ranks.Single(r => r.Player == player).Value, "the best on the tower");
        }

        // M-05: the derby on the contract as an elimination round, a health bar per car on the tower.
        [UnityTest]
        public IEnumerator Derby_HealthOnTheTower()
        {
            yield return RaceFamily<DerbyMode>(HudArchetype.Elimination);
            var ranks = new List<HudRankEntry>();
            gm.Mode.HudRanks(gm.Players, ranks);
            var row = ranks.Single(r => r.Player == player);
            Assert.AreEqual(HudValueKind.Health, row.Kind);
            Assert.AreEqual(100f, row.Max, "a bar out of 100");
            Assert.AreEqual(100f, row.Value, "sound at the start");
            var personal = new HudPersonal();
            gm.Mode.FillHudPersonal(player, personal);
            Assert.AreEqual("hud.derby.health", personal.Main.Key);
            var objective = new HudObjective();
            gm.Mode.FillHudObjective(objective);
            Assert.IsTrue(objective.Counters.Count > 0, "how many still run");
        }

        IEnumerator RaceFamily<T>(HudArchetype layout = HudArchetype.Race, bool named = true) where T : GameMode
        {
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            Assert.GreaterOrEqual(index, 0, $"{typeof(T).Name} is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);

            var mode = gm.Mode;
            Assert.IsInstanceOf<T>(mode);
            Assert.AreEqual(layout, mode.HudLayout);
#pragma warning disable CS0618 // the old text path, checked gone
            Assert.IsEmpty(mode.Status ?? string.Empty, "no status line from the host");
            Assert.IsEmpty(mode.DescribeForPlayer(player) ?? string.Empty, "no personal line");
            Assert.IsEmpty(mode.CenterText(player).main ?? string.Empty, "no middle text");
#pragma warning restore CS0618

            var host = Snapshot(mode);
            Assert.AreEqual(1, host.ranks.Count(r => r.Player == player), "the local player has a row");
            Assert.IsFalse(host.personal.Main.IsEmpty, "the plate has its big value");
            if (named) Assert.IsNotNull(host.objective.MapKey, "the map's name");
            if (host.objective.MapKey != null) Assert.IsTrue(Loc.Has(host.objective.MapKey), $"{host.objective.MapKey} in the tables");
            Assert.IsTrue(Loc.Has(host.personal.Main.Key), $"{host.personal.Main.Key} in the tables");

            var playersField = typeof(GameMode).GetField("<Players>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(playersField, "GameMode.Players");
            object players = playersField.GetValue(mode);
            playersField.SetValue(mode, null);
            try
            {
                yield return null;
                var client = Snapshot(mode);
                CollectionAssert.AreEqual(host.ranks.Select(Row).ToList(), client.ranks.Select(Row).ToList(), "the tower");
                Assert.AreEqual(host.personal.Main.ToString(), client.personal.Main.ToString(), "the plate");
                Assert.AreEqual(host.objective.MapKey, client.objective.MapKey, "the map's name");
            }
            finally
            {
                playersField.SetValue(mode, players);
            }
        }

        static string Row(HudRankEntry e) => $"{(e.Player ? e.Player.NetworkObjectId : 0)}:{e.Rank}:{e.State}:{e.Kind}:{Mathf.Round(e.Value)}";

        static (List<HudRankEntry> ranks, HudPersonal personal, HudObjective objective, List<HudArrow> arrows) Snapshot(GameMode mode)
        {
            var local = NetworkPlayer.Local;
            var ranks = new List<HudRankEntry>();
            mode.HudRanks(GameManager.Instance.Players, ranks);
            var personal = new HudPersonal();
            mode.FillHudPersonal(local, personal);
            var objective = new HudObjective();
            mode.FillHudObjective(objective);
            var arrows = new List<HudArrow>();
            mode.FillHudArrows(local, arrows);
            return (ranks, personal, objective, arrows);
        }
    }
}
#endif
