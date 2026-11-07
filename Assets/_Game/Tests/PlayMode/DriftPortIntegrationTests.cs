#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    public class DriftPortIntegrationTests
    {
        [UnityTearDown]
        public IEnumerator Shutdown() => Wait.ShutDown();

        [UnityTest]
        public IEnumerator HostLoadsPortBeforeSpawningAndCourseIsClear()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return Wait.Until(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            var manager = GameManager.Instance;
            var player = NetworkPlayer.Local;
            int index = manager.Modes.ToList().FindIndex(m => m is DriftMode);
            Assert.GreaterOrEqual(index, 0);
            var mode = (DriftMode)manager.Modes[index];
            // The mode picks among its maps: this test is about the port.
            typeof(DriftMode).GetField("onlyMap", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(mode, "Map_Drift_Port");
            Assert.AreEqual("Map_Drift_Port", mode.MapScene);
            manager.SelectMode(index);
            player.ToggleReady();
            yield return Wait.Until(() => player.IsReady, 2f, "ready");
            manager.RequestStartMatch();
            yield return Wait.Until(() => manager.State == GameState.Playing, 30f, "drift round");

            Assert.IsTrue(SceneManager.GetSceneByName("Map_Drift_Port").isLoaded);
            Assert.IsTrue(MapLinks.IsReady("Map_Drift_Port"));
            Assert.IsTrue(mode.OnCourse(player.transform.position), "the player starts on the authored course");
            Physics.SyncTransforms();
            for (int slot = 0; slot < 8; slot++)
            {
                var pose = mode.GetSpawnPose(slot);
                Assert.IsTrue(mode.OnCourse(pose.position), $"slot {slot} starts on the course");
                var hits = Physics.OverlapBox(pose.position + Vector3.up * .5f, new Vector3(.85f, .45f, 1.4f),
                    pose.rotation, ~0, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(hits.Any(h => !h.GetComponentInParent<NetworkPlayer>()), $"slot {slot} is blocked");
            }
        }
    }
}
#endif
