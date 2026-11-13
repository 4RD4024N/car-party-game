#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>Each Playground mini-game, hosted alone: round setup in its arena and its win condition.</summary>
    public class ModeTests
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

        IEnumerator StartMode<T>() where T : GameMode
        {
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            Assert.GreaterOrEqual(index, 0, $"{typeof(T).Name} is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            Assert.IsInstanceOf<T>(gm.Mode);
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(player.IsInWorld);
            Assert.AreEqual(4, player.Car.GroundedWheelCount, $"car stands in the {typeof(T).Name} arena");
        }


        [UnityTest]
        public IEnumerator Football_GoalWinsRoundForScoringTeam()
        {
            // A round of one goal (the room's setting; the mode's own takes two).
            var rules = gm.Rules;
            rules.Goals = 1;
            gm.SetRules(rules);
            yield return StartMode<FootballMode>();
            Assert.AreEqual(FootballMode.RedTeam, player.Badge, "slot 0 plays for Kırmızı");

            // Put the ball into Mavi's goal (+X of the pitch frame).
            var mode = (FootballMode)gm.Mode;
            var ball = GameObject.Find("Ball").GetComponent<Rigidbody>();
            ball.position = mode.Field.TransformPoint(new Vector3(mode.GoalLine + 2f, 1.6f, 0f));
            ball.linearVelocity = Vector3.zero;
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "goal");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
            // The score reaches every machine as the cars' value (their team's goals; a hundred per goal of their own).
            Assert.AreEqual(1, player.ModeValue % 100, "Kırmızı's goal on its car");
        }

        [UnityTest]
        public IEnumerator Race_PassingAllGatesWins()
        {
            yield return StartMode<RaceMode>();
            var race = (RaceMode)gm.Mode;
            Assert.IsNotNull(race.Track, "the round is on one of the modelled tracks");
            var gates = race.Gates;
            int total = race.TotalGates;
            for (int i = 0; i < total; i++)
            {
                var gate = gates[i % gates.Count];
                player.Teleport(gate.position + Vector3.up * 0.6f, gate.rotation);
                yield return WaitUntil(() => player.ModeValue > i || gm.State != GameState.Playing, 2f, $"gate {i}");
            }
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 2f, "finish");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator KingOfTheHill_HoldingTheRingCounts()
        {
            yield return StartMode<KingOfTheHillMode>();
            var hill = ((KingOfTheHillMode)gm.Mode).Hill;
            player.Teleport(hill.position + Vector3.up * 0.6f, Quaternion.identity);
            yield return new WaitForSeconds(2.2f);
            // The king's badge carries its time in the ring ("KRAL 2/15").
            StringAssert.StartsWith("KRAL", player.Badge);
            Assert.GreaterOrEqual(player.ModeValue, 1);
        }

        [UnityTest]
        public IEnumerator Bomb_SomeoneCarriesIt()
        {
            yield return StartMode<BombMode>();
            yield return null;
            Assert.AreEqual("BOMBA", player.Badge, "the only player gets the bomb");
            var slots = new List<CarParty.Modes.Hud.HudSlot>();
            gm.Mode.FillHudSlots(player, slots);
            Assert.AreEqual(1, slots.Count, "the carrier's throw slot");
            Assert.AreEqual("Horn", slots[0].Action);
        }

        [UnityTest]
        public IEnumerator Mutators_EveryTwistComesUp_NeverTwiceInARow()
        {
            var rules = gm.Rules;
            rules.Mutators = (byte)MatchRules.MutatorChance.Always;
            gm.SetRules(rules);
            yield return StartMode<BombMode>();
            Assert.AreNotEqual(RoundMutator.None, gm.Mutator, "every round has a twist");
            var pick = typeof(GameManager).GetMethod("PickMutator", BindingFlags.Instance | BindingFlags.NonPublic);
            var seen = new HashSet<RoundMutator>();
            var last = RoundMutator.None;
            for (int i = 0; i < 400; i++)
            {
                var twist = (RoundMutator)pick.Invoke(gm, null);
                Assert.AreNotEqual(RoundMutator.None, twist);
                Assert.AreNotEqual(last, twist, "never the same twist twice in a row");
                Assert.IsNotEmpty(GameManager.MutatorName(twist), $"{twist} has a name");
                Assert.IsNotEmpty(GameManager.MutatorHint(twist), $"{twist} has a hint");
                seen.Add(twist);
                last = twist;
            }
            Assert.AreEqual(GameManager.MutatorCount, seen.Count, "every twist comes up");
        }

        [UnityTest]
        public IEnumerator Mutator_LowGravity_TheCarFallsSlowly()
        {
            yield return StartMode<BombMode>();
            SetMutator(RoundMutator.LowGravity);
            yield return new WaitForFixedUpdate();
            var start = player.transform.position + Vector3.up * 40f;
            player.Teleport(start, player.transform.rotation);
            yield return WaitUntil(() => Vector3.Distance(player.transform.position, start) < 1f, 2f, "up in the air");
            yield return new WaitForSeconds(0.6f);
            float fall = -player.Car.Velocity.y;
            Assert.Greater(fall, 0.5f, "it still falls");
            Assert.Less(fall, -Physics.gravity.y * 0.6f * 0.6f, "slower than under the world's gravity");
        }

        [Test]
        public void Mutator_BumperCars_CrashesBounceHarder()
        {
            Assert.Less(CarParty.Cars.CarController.CrashRestitution(12f), 0.5f, "a crash loses most of its bounce");
            try
            {
                CarParty.Cars.CarController.BouncyCrashes = true;
                Assert.Greater(CarParty.Cars.CarController.CrashRestitution(12f), 1f, "the one hit leaves faster");
            }
            finally
            {
                CarParty.Cars.CarController.BouncyCrashes = false;
            }
        }

        [Test]
        public void Emp_ShufflesTheKeys_NoneKeepsItsWay()
        {
            for (int hit = 0; hit < 30; hit++)
            {
                player.Scramble(4f, shuffleKeys: true);
                string text = player.KeyMapText;
                Assert.IsNotNull(text, "the shuffle is shown");
                var ways = text.Split(new[] { "   " }, StringSplitOptions.None).Select(p => p.Split(':')[1].Trim()).ToArray();
                Assert.AreEqual(4, ways.Distinct().Count(), "each key drives another way: " + text);
                for (int i = 0; i < 4; i++) Assert.AreNotEqual(NetworkPlayer.KeyWays[i], ways[i], "no key keeps its own way: " + text);
                Assert.AreNotEqual(new[] { "GERİ", "SAĞ", "İLERİ", "SOL" }, ways, "not just backwards");
            }
            player.Scramble(4f);
            Assert.IsNull(player.KeyMapText, "a plain scramble (the paint bomb) is all backwards");
        }

        [Test]
        public void Emp_ShuffledKeysDriveTheirNewWay()
        {
            // W turns right, A goes back, S turns left, D goes ahead.
            int[] map = { 3, 2, 1, 0 };
            Assert.AreEqual((0f, 1f), NetworkPlayer.RemapKeys(1f, 0f, map), "W");
            Assert.AreEqual((-1f, 0f), NetworkPlayer.RemapKeys(0f, -1f, map), "A");
            Assert.AreEqual((0f, -1f), NetworkPlayer.RemapKeys(-1f, 0f, map), "S");
            Assert.AreEqual((1f, 0f), NetworkPlayer.RemapKeys(0f, 1f, map), "D");
            Assert.AreEqual((1f, 1f), NetworkPlayer.RemapKeys(1f, 1f, map), "W and D together");
        }

        void SetMutator(RoundMutator value)
        {
            var field = typeof(GameManager).GetField("mutator", BindingFlags.Instance | BindingFlags.NonPublic);
            ((NetworkVariable<RoundMutator>)field.GetValue(gm)).Value = value;
        }
    }
}
#endif
