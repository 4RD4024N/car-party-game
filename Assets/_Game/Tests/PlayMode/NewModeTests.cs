#if UNITY_EDITOR
using System;
using System.Collections;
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
    /// <summary>The paint war, the red light, the drift king and Tron, hosted alone: each one's main rule.</summary>
    public class NewModeTests
    {
        GameManager gm;
        NetworkPlayer player;

        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return Wait.Until(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            gm = GameManager.Instance;
            player = NetworkPlayer.Local;
        }

        [UnityTearDown]
        public IEnumerator Shutdown() => Wait.ShutDown();

        IEnumerator StartMode<T>() where T : GameMode
        {
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            Assert.GreaterOrEqual(index, 0, $"{typeof(T).Name} is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return Wait.Until(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            Assert.IsInstanceOf<T>(gm.Mode);
            yield return Wait.Until(() => gm.State == GameState.Playing, 25f, "playing");
            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>The round's clock run down (its rules then end it as at the whistle).</summary>
        static void EndSoon(GameMode mode) =>
            typeof(GameMode).GetProperty(nameof(GameMode.TimeRemaining)).SetValue(mode, 0.05f);

        [UnityTest]
        public IEnumerator Paint_DrivingPaintsYourColourAndTheMostWins()
        {
            // On the first arena (the studio): the spots below are clear there (the tile courtyard has a column near one).
            typeof(PaintMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is PaintMode), 0);
            yield return StartMode<PaintMode>();
            var mode = (PaintMode)gm.Mode;
            var net = PartyModeNet.Instance;
            Assert.IsTrue(player.TeamColorIs(PaintMode.PaintColor(1)), "the car wears its paint");
            int cell = mode.CellAt(player.transform.position);
            Assert.GreaterOrEqual(cell, 0, "the car starts on the floor");
            yield return Wait.Until(() => (net.Cell(cell) & 0x0F) == 1, 2f, "the floor under the car painted");
            Vector3 elsewhere = mode.CellCenter(cell) + new Vector3(18f, 0.6f, 0f);
            player.Teleport(elsewhere, Quaternion.identity);
            int other = mode.CellAt(elsewhere);
            yield return Wait.Until(() => (net.Cell(other) & 0x0F) == 1, 3f, "painted where it went");
            yield return Wait.Until(() => player.ModeValue >= 4, 2f, "the cells counted");
            EndSoon(mode);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "the whistle");
            Assert.AreEqual(GameManager.WinPoints, player.Score, "the most paint wins");
        }

        [UnityTest]
        public IEnumerator RedLight_MovingOnRedSendsYouBack_TheFinishWins()
        {
            // On the first arena (the straight strip): the teleport below is along z, off the road on the others.
            typeof(RedLightMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is RedLightMode), 0);
            yield return StartMode<RedLightMode>();
            var mode = (RedLightMode)gm.Mode;
            var net = PartyModeNet.Instance;
            Assert.AreEqual(RedLightMode.Green, net.Phase, "it starts on green");
            Vector3 start = player.transform.position;
            player.Teleport(start + new Vector3(0f, 0f, 60f), Quaternion.identity);
            // At worst a long first green, amber, a faked green and amber again: ~16 s.
            yield return Wait.Until(() => net.Phase == RedLightMode.Red, 20f, "red");
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(player.InputEnabled, "standing still on red is fine");
            player.Knock(player.transform.forward * 9f, 0f);
            yield return Wait.Until(() => !player.InputEnabled, 2f, "caught moving");
            yield return new WaitForSeconds(0.3f);
            Assert.Less(Vector3.Distance(player.transform.position, start), 4f, "sent back to the start");

            yield return Wait.Until(() => player.InputEnabled, 3f, "let go again");
            player.Teleport(mode.FinishPoint + Vector3.up * 0.6f, Quaternion.identity);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "over the line");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator Drift_SetsTheDriftSetup_ReportsCountAndTheMostWins()
        {
            yield return StartMode<DriftMode>();
            var mode = (DriftMode)gm.Mode;
            Assert.AreEqual(CarHandling.Drift, player.Car.Handling, "every car in the drift setup");
            // As a drift banks: the combo first, then the banked points (the host takes a banked jump as big as the
            // combo it last heard of, and otherwise only as fast as any drift can score).
            float until = Time.realtimeSinceStartup + 3f;
            while (player.ModeValue != 800 && Time.realtimeSinceStartup < until)
            {
                player.ReportToMode(0, 800);
                yield return null;
                player.ReportToMode(800, 0);
                yield return null;
            }
            Assert.AreEqual(800, player.ModeValue, "the points counted");
            player.ReportToMode(10_000_000, 0);
            yield return new WaitForSeconds(0.3f);
            Assert.Less(player.ModeValue, 10_000, "an impossible jump is held back");
            EndSoon(mode);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "the whistle");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator Tron_StandingStillPutsTheLightOut()
        {
            yield return StartMode<TronMode>();
            yield return Wait.Until(() => !player.IsInWorld, 8f, "the light out");
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "nobody left");
            Assert.AreEqual(0, player.Score);
        }

        [UnityTest]
        public IEnumerator Tron_CrossingATrailBlowsYouUp()
        {
            yield return StartMode<TronMode>();
            var mode = (TronMode)gm.Mode;
            typeof(TronMode).GetField("slowSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(mode, 1000f);
            // A trail along +z, laid a few metres at a time (each step once the teleport has landed).
            Vector3 a = mode.Center + new Vector3(0f, 0.6f, -20f);
            for (int k = 0; k < 6; k++)
            {
                player.Teleport(a + Vector3.forward * (4f * k), Quaternion.identity);
                yield return new WaitForSeconds(1.15f);
                Assert.IsTrue(player.IsInWorld, $"laying the trail, step {k}");
            }
            var net = PartyModeNet.Instance;
            Assert.GreaterOrEqual(net.TrailCount, 5, "the trail's points are out");
            // Beside its start, facing across it, then shoved over it.
            player.Teleport(a + new Vector3(5f, 0f, 2f), Quaternion.Euler(0f, -90f, 0f));
            yield return new WaitForSeconds(1.15f);
            Assert.IsTrue(player.IsInWorld, "not touching it yet");
            player.Knock(Vector3.left * 10f, 0f);
            yield return Wait.Until(() => !player.IsInWorld, 2f, "blown up on the trail");
        }

        [UnityTest]
        public IEnumerator NewArenas_Pictures()
        {
            // Not a check: renders the new arenas to Library/PartyPreviews for a look.
            foreach (var mode in gm.Modes)
                if (mode is PaintMode or RedLightMode or DriftMode or TronMode) mode.ShowMap();
            yield return new WaitForSeconds(0.3f);
            string folder = System.IO.Path.GetFullPath("Library/PartyPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 2000f;
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            void Shot(string name, Vector3 position, Vector3 lookAt)
            {
                cameraObject.transform.position = position;
                cameraObject.transform.LookAt(lookAt);
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{folder}/{name}.png", image.EncodeToPNG());
                UnityEngine.Object.Destroy(image);
            }
            var paint = ((PaintMode)gm.Modes.First(m => m is PaintMode)).Center;
            Shot("paint", paint + new Vector3(0f, 70f, -120f), paint);
            var red = (RedLightMode)gm.Modes.First(m => m is RedLightMode);
            Shot("redlight", red.FinishPoint + new Vector3(0f, 12f, -260f), red.FinishPoint + Vector3.up * 10f);
            Shot("redlight_watcher", red.FinishPoint + new Vector3(18f, 10f, -40f), red.FinishPoint + new Vector3(0f, 14f, 40f));
            var drift = ((DriftMode)gm.Modes.First(m => m is DriftMode)).Center;
            Shot("drift", drift + new Vector3(0f, 190f, -150f), drift);
            Shot("drift_close", drift + new Vector3(-30f, 8f, -110f), drift + new Vector3(20f, 0f, -85f));
            var tron = ((TronMode)gm.Modes.First(m => m is TronMode)).Center;
            Shot("tron", tron + new Vector3(0f, 80f, -130f), tron);
            RenderSettings.fog = fog;
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(cameraObject);
        }
    }

    /// <summary>Three bots play each new mode for a while: no errors, and they get about.</summary>
    public class NewModeBotTests
    {
        [UnitySetUp]
        public IEnumerator Solo()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(3);
            yield return Wait.Until(() => NetworkPlayer.All.Count == 4 && GameManager.Instance.IsSpawned, 6f, "players");
        }

        [UnityTearDown]
        public IEnumerator Shutdown() => Wait.ShutDown();

        static IEnumerator Play<T>(float seconds, float minimumDistance) where T : GameMode
        {
            var gm = GameManager.Instance;
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is T));
            gm.RequestStartMatch();
            yield return Wait.Until(() => gm.State == GameState.Playing, 25f, "playing");
            var bots = NetworkPlayer.All.Where(p => p && p.IsBot).ToList();
            var start = bots.ToDictionary(b => b, b => b.transform.position);
            var furthest = bots.ToDictionary(b => b, _ => 0f);
            for (float t = 0f; t < seconds && gm.State == GameState.Playing; t += Time.deltaTime)
            {
                foreach (var b in bots)
                    if (b && b.IsInWorld) furthest[b] = Mathf.Max(furthest[b], Vector3.Distance(b.transform.position, start[b]));
                yield return null;
            }
            foreach (var b in bots)
                Debug.Log($"[NewModeBotTests] {typeof(T).Name} {b.DisplayName}: furthest {furthest[b]:F0} m, value {b.ModeValue}, in world {b.IsInWorld}");
            Assert.IsTrue(bots.Any(b => furthest[b] > minimumDistance), $"the bots get about in {typeof(T).Name}");
        }

        [UnityTest] public IEnumerator Bots_Paint() => Play<PaintMode>(12f, 25f);
        [UnityTest] public IEnumerator Bots_RedLight() => Play<RedLightMode>(14f, 30f);
        [UnityTest] public IEnumerator Bots_Drift() => Play<DriftMode>(14f, 60f);
        [UnityTest] public IEnumerator Bots_Tron() => Play<TronMode>(12f, 25f);
    }

    static class Wait
    {
        // In game time, as the modes count theirs: a slow frame (a busy machine) doesn't eat into the wait.
        public static IEnumerator Until(Func<bool> condition, float timeout, string what)
        {
            float end = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        public static IEnumerator ShutDown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return Until(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
            SessionManager.LastError = null;
        }
    }
}
#endif
