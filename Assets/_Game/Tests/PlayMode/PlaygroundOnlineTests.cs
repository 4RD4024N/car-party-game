#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using CarParty.Cameras;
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
    /// <summary>
    /// Opening a room from the Playground (local transport, no Steam): the offline car makes way for the
    /// networked one, props become host-simulated network objects and matches move to the sky platform.
    /// </summary>
    public class PlaygroundOnlineTests
    {
        [UnitySetUp]
        public IEnumerator LoadPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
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
        public IEnumerator HostLocal_SwapsOfflineCarForNetworkedCar()
        {
            var offlineCar = GameObject.Find("Player");
            Assert.IsNotNull(SessionManager.Instance, "Playground should bootstrap the NetworkRoot");

            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            yield return null;

            var gm = GameManager.Instance;
            var player = NetworkPlayer.Local;
            Assert.IsFalse(offlineCar.activeSelf, "offline car is removed once online");
            Assert.Less(Vector3.Distance(player.transform.position, gm.GetSpawnPose(0).position), 1.5f,
                "room starts at the start line");
            Assert.AreEqual(player.transform, UnityEngine.Object.FindFirstObjectByType<ChaseCamera>().Target,
                "camera follows the networked car");

            // The props are in the room's park, a scene of its own loaded once the room is up.
            yield return WaitUntil(() => UnityEngine.Object.FindObjectsByType<NetworkProp>(FindObjectsSortMode.None).Length > 0, 20f, "the park's props");
            var props = UnityEngine.Object.FindObjectsByType<NetworkProp>(FindObjectsSortMode.None);
            Assert.Greater(props.Length, 0);
            Assert.IsTrue(props.All(p => p.IsSpawned), "props are shared over the network");
            Assert.IsTrue(props.Where(p => p.name == "Crate").All(p => !p.GetComponent<Rigidbody>().isKinematic),
                "host simulates the props");
        }

        [UnityTest]
        public IEnumerator StartMatch_MovesPlayersToSkyArena()
        {
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");

            var gm = GameManager.Instance;
            var player = NetworkPlayer.Local;
            // One mode (sumo, on its island), not the shuffled list: some modes move the cars on as the countdown starts.
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is CarParty.Modes.SumoMode));
            player.ToggleReady();
            yield return WaitUntil(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();

            // The round's map loads first (its own scene, behind the loading screen), then the countdown.
            yield return WaitUntil(() => gm.State == GameState.Countdown, 30f, "countdown");
            Assert.Less(Vector3.Distance(player.transform.position, gm.GetArenaSpawnPose(0).position), 1.5f,
                "round starts on the arena platform");

            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(player.IsInWorld, "standing on the platform is not an elimination");
            Assert.AreEqual(4, player.Car.GroundedWheelCount, "car rests on the sky platform");
        }
    }
}
#endif
