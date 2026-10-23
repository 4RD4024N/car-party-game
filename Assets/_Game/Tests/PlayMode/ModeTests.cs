#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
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
        public IEnumerator EveryModeStartsOnSolidGround()
        {
            int count = gm.Modes.Count;
            for (int index = 0; index < count; index++)
            {
                var mode = gm.Modes[index];
                gm.SelectMode(index);
                if (!player.IsReady) player.ToggleReady();
                yield return WaitUntil(() => player.IsReady, 2f, "ready");
                gm.RequestStartMatch();
                yield return WaitUntil(() => gm.State == GameState.Playing, 20f, $"{mode.DisplayName} playing");
                yield return new WaitForSeconds(0.5f);
                Assert.AreEqual(4, player.Car.GroundedWheelCount, $"{mode.DisplayName}: car stands on its arena");
                Assert.IsFalse(string.IsNullOrEmpty(gm.ModeStatus), $"{mode.DisplayName}: has a status line");

                // Back to the room for the next mode.
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
                yield return HostInPlayground();
            }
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
            Assert.AreEqual(1, player.Score);
            Assert.That(gm.ModeStatus, Does.Contain("GOOOL"));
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
            Assert.AreEqual(1, player.Score);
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
            Assert.That(gm.ModeStatus, Does.Contain("Bomba"));
        }
    }
}
#endif
