#if UNITY_EDITOR
using System;
using System.Collections;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>Room flow over the local (direct IP) transport, no Steam: host, spawn, ready up, start, leave</summary>
    public class SessionFlowTests
    {
        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            yield return SceneManager.LoadSceneAsync("SumoArena");
            yield return null;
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

        [UnityTest]
        public IEnumerator HostLocal_CreatesRoomWithHostPlayer()
        {
            var session = SessionManager.Instance;
            Assert.IsNotNull(session, "NetworkRoot should be bootstrapped by the scene");

            session.HostLocal();
            yield return WaitUntil(() => session.Status == SessionStatus.InRoom, 5f, "room");
            yield return WaitUntil(() => NetworkPlayer.All.Count == 1 && GameManager.Instance.IsSpawned, 5f, "player spawn");

            var gm = GameManager.Instance;
            var player = NetworkPlayer.Local;
            Assert.AreEqual(GameState.Lobby, gm.State);
            Assert.IsNotNull(player);
            Assert.IsTrue(player.IsHostPlayer);
            Assert.AreEqual(0, player.Slot);
            Assert.IsFalse(string.IsNullOrEmpty(player.DisplayName));
            Assert.IsTrue(player.Car.Simulate, "host simulates its car");
            Assert.Less(Vector3.Distance(player.transform.position, gm.GetSpawnPose(0).position), 1.5f, "spawned at slot 0");
        }

        [UnityTest]
        public IEnumerator ReadyAndStart_GoesToCountdownThenPlaying()
        {
            var session = SessionManager.Instance;
            session.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");

            var gm = GameManager.Instance;
            var player = NetworkPlayer.Local;
            Assert.IsFalse(gm.CanStartMatch, "not everyone is ready yet");
            Assert.IsTrue(gm.HostCanStart, "the host's own start button does not wait for the host");

            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            Assert.IsTrue(gm.CanStartMatch);

            gm.RequestStartMatch();
            Assert.AreEqual(GameState.Countdown, gm.State);
            Assert.IsFalse(player.Car.InputEnabled, "input locked during countdown");

            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            Assert.IsTrue(player.Car.InputEnabled);
            Assert.Greater(gm.RoundTimeRemaining, 0f);
        }

        [UnityTest]
        public IEnumerator LeaveRoom_ReturnsToOffline()
        {
            var session = SessionManager.Instance;
            session.HostLocal();
            yield return WaitUntil(() => session.Status == SessionStatus.InRoom, 5f, "room");

            session.LeaveRoom();
            yield return WaitUntil(() => session.Status == SessionStatus.Offline && !NetworkManager.Singleton.IsListening,
                5f, "offline");
            Assert.IsNull(SessionManager.LastError, "leaving voluntarily is not an error");
        }
    }
}
#endif
