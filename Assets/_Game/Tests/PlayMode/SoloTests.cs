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
            yield return WaitUntil(() => gm.State == GameState.Playing, 6f, "playing");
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

        [UnityTest]
        public IEnumerator Solo_RobberBotFindsLootInTheCity()
        {
            yield return StartSolo(1);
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
        public IEnumerator Solo_RemovingABotFreesItsSlot()
        {
            yield return StartSolo(3);
            Assert.IsFalse(SessionManager.Instance.CanAddBot, "room full");
            SessionManager.Instance.RemoveBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 3, 2f, "bot removed");
            Assert.IsTrue(SessionManager.Instance.CanAddBot);
            SessionManager.Instance.AddBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 4, 2f, "bot added back");
        }
    }
}
#endif
