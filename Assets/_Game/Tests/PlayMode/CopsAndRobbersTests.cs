#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Core;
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
    /// <summary>Cops and robbers in the city, hosted locally (a bot as the other player).</summary>
    public class CopsAndRobbersTests
    {

        GameManager gm;
        NetworkPlayer host;

        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            gm = GameManager.Instance;
            host = NetworkPlayer.Local;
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

        IEnumerator StartCopsAndRobbers(params NetworkPlayer[] players)
        {
            int index = gm.Modes.ToList().FindIndex(m => m is CopsAndRobbersMode);
            Assert.GreaterOrEqual(index, 0, "the mode is in the Playground");
            // These tests read the city's objects: the mode has other maps, so hold it to this one.
            typeof(CopsAndRobbersMode).GetField("onlyMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm.Modes[index], "Map_City");
            gm.SelectMode(index);
            foreach (var p in players)
                if (!p.IsReady) p.ToggleReady();
            yield return WaitUntil(() => players.All(p => p.IsReady), 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);
        }

        // The HUD's goal line, as every machine works it out (the vault, the arrests).
        static HudCounter Counter(string key)
        {
            var objective = new HudObjective();
            GameManager.Instance.Mode.FillHudObjective(objective);
            return objective.Counters.First(c => c.Key == key);
        }

        static GameObject ActiveLoot() =>
            GameObject.Find("City").transform.Find("CopsAndRobbers").Cast<Transform>()
                .FirstOrDefault(t => t.name.StartsWith("Loot_") && t.gameObject.activeSelf)?.gameObject;

        [UnityTest]
        public IEnumerator Robber_PicksUpAndBanksLoot()
        {
            yield return StartCopsAndRobbers(host);
            Assert.AreEqual(CopsAndRobbersMode.RobberBadge, host.Badge, "alone, the host is a robber");
            Assert.AreEqual(4, host.Car.GroundedWheelCount, "starts on the ground at the hideout");
            var vault = Counter("hud.cops.vault");
            Assert.AreEqual(0f, vault.Value, "the vault is empty");
            Assert.AreEqual(3f, vault.Max, "one robber: three bags to win");

            // Three bags (the most a robber carries), then the hideout.
            for (int i = 0; i < 3; i++)
            {
                var bag = ActiveLoot();
                Assert.IsNotNull(bag, "bags lie in the city");
                host.Teleport(bag.transform.position + Vector3.up * 0.6f, Quaternion.identity);
                yield return WaitUntil(() => host.ModeValue == i + 1, 3f, $"pick up bag {i + 1}");
            }
            Assert.AreEqual($"{CopsAndRobbersMode.RobberBadge} $3", host.Badge);

            var hideout = GameObject.Find("DropZone_MK_HIDEOUT").transform;
            host.Teleport(hideout.position + Vector3.up * 0.6f, Quaternion.identity);
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "banked the loot");
            Assert.AreEqual(GameManager.WinPoints, host.Score, "the robbers won the round");
        }

        [UnityTest]
        public IEnumerator Cop_ArrestsRobberByRamming()
        {
            // A bot as the other player.
            SessionManager.Instance.AddBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 2, 2f, "second player");
            var other = NetworkPlayer.All.First(p => p.IsBot);
            yield return StartCopsAndRobbers(host, other);

            var cop = NetworkPlayer.All.First(p => p.Badge == CopsAndRobbersMode.CopBadge);
            var robber = NetworkPlayer.All.First(p => p.Badge.StartsWith(CopsAndRobbersMode.RobberBadge));

            // Names are hidden in this mode: the tower shows only the local player's own side.
            var rows = new List<HudRankEntry>();
            gm.Mode.HudRanks(gm.Players, rows);
            bool hostIsCop = host.Badge == CopsAndRobbersMode.CopBadge;
            Assert.AreEqual(1, rows.Count, "one car on each side: only the host's own row");
            Assert.AreEqual(host, rows[0].Player);
            Assert.AreEqual(hostIsCop, rows[0].Player.Badge == CopsAndRobbersMode.CopBadge);
            Assert.AreEqual(0, cop.DrivenModel, "the cop drives the police car");
            Assert.IsTrue(cop.InputEnabled, "no waiting at the station");
            Assert.IsTrue(robber.InputEnabled, "the robber drives off at once");

            yield return new WaitForSeconds(0.3f);
            var bar = cop.transform.Find("Body/PoliceLightBar");
            Assert.IsNotNull(bar, "the police car has a light bar");
            Assert.IsTrue(bar.gameObject.activeInHierarchy);

            // Alongside is not an arrest any more...
            robber.Teleport(cop.transform.position + cop.transform.right * 3f, cop.transform.rotation);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(robber.IsInWorld, "a cop parked alongside arrests nobody");

            // ...a hit is: the cop driven into the robber.
            Vector3 ahead = cop.transform.forward;
            robber.Teleport(cop.transform.position + ahead * 9f, cop.transform.rotation);
            yield return new WaitForSeconds(0.2f);
            cop.Knock(ahead * 16f, 0f, 0f);
            yield return WaitUntil(() => !robber.IsInWorld, 3f, "the arrest");
            Assert.AreEqual(1, cop.ModeValue, "one arrest for the cop");
            yield return WaitUntil(() => Counter("hud.cops.arrests").Value == 1f && Counter("hud.cops.arrests").Max == 2f, 1f, "the HUD counts the arrest");

            yield return WaitUntil(() => robber.IsInWorld, 9f, "out of jail");
            Assert.AreEqual(CopsAndRobbersMode.RobberBadge, robber.Badge);
        }

        [UnityTest]
        public IEnumerator PoliceCar_Pictures()
        {
            // Not a check: renders the police car and the city to Library/CarPreviews for a look.
            yield return StartCopsAndRobbers(host);
            host.SetModelOverride(0);
            host.SetTeamColor(new Color32(25, 55, 150, 255));
            host.SetBadge(CopsAndRobbersMode.CopBadge);
            yield return new WaitForSeconds(0.6f);

            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 1500f;
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;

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

            var car = host.transform;
            Shot("police_car", car.position + car.rotation * new Vector3(-4f, 2.2f, 5f), car.position + Vector3.up * 0.8f);
            var city = GameObject.Find("City").transform.position;
            Shot("city_overview", city + new Vector3(-150f, 160f, -260f), city);
            Shot("city_street", car.position + car.rotation * new Vector3(0f, 3f, -9f), car.position + car.forward * 20f);
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(cameraObject);
        }

        [UnityTest]
        public IEnumerator Cop_TrackerArrowPointsAtTheRobber()
        {
            SessionManager.Instance.AddBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 2, 2f, "second player");
            var other = NetworkPlayer.All.First(p => p.IsBot);
            yield return StartCopsAndRobbers(host, other);
            Assert.AreEqual(CopsAndRobbersMode.CopBadge, host.Badge, "the host is the cop this round");
            var mode = (CopsAndRobbersMode)gm.Mode;
            var tracker = host.GetComponent<CopTracker>();

            yield return WaitUntil(() => host.InputEnabled, 10f, "the cops released");
            if (!mode.TrackerShowing) Assert.AreEqual(0, tracker.ShownArrows, "no arrow between pulses");
            yield return WaitUntil(() => mode.TrackerShowing && tracker.ShownArrows == 1, 11f, "the tracker shows");

            yield return null;
            var arrow = host.transform.Find("CopTrackerArrow/Pivot");
            Vector3 toRobber = other.transform.position - host.transform.position;
            toRobber.y = 0f;
            Assert.Greater(Vector3.Dot(arrow.forward, toRobber.normalized), 0.97f, "the arrow points at the robber");

            // A picture to look at once the arrow has popped up: Library/CarPreviews/cop_tracker.png.
            yield return new WaitForSeconds(0.5f);
            string folder = System.IO.Path.GetFullPath("Library/CarPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var camera = Camera.main;
            var cameraObject = camera.gameObject;
            var chase = cameraObject.GetComponent<CarParty.Cameras.ChaseCamera>();
            if (chase) chase.enabled = false;
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            var car = host.transform;
            cameraObject.transform.position = car.position + car.rotation * new Vector3(0f, 4f, -9f);
            cameraObject.transform.LookAt(car.position + Vector3.up * 2f);
            yield return null; // the arrow turns to face the camera where it is now
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"{folder}/cop_tracker.png", image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(target);
            if (chase) chase.enabled = true;

            yield return WaitUntil(() => !mode.TrackerShowing, 4f, "the pulse ends");
            yield return null;
            Assert.AreEqual(0, tracker.ShownArrows, "arrows gone after the pulse");
        }
    }
}
#endif
