#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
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
            // the mode has other maps; pin it to the city
            typeof(CopsAndRobbersMode).GetField("onlyMap", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gm.Modes[index], "Map_Cops_Gen_Kiyi");
            gm.SelectMode(index);
            foreach (var p in players)
                if (!p.IsReady) p.ToggleReady();
            yield return WaitUntil(() => players.All(p => p.IsReady), 2f, "ready");
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(0.5f);
        }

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
        public IEnumerator Robber_DeliversBagsOneByOneAndWins()
        {
            yield return StartCopsAndRobbers(host);
            Assert.AreEqual(CopsAndRobbersMode.RobberBadge, host.Badge, "alone, the host is a robber");
            Assert.AreEqual(4, host.Car.GroundedWheelCount, "starts on the ground at the hideout");
            var money = Counter("hud.cops.vault");
            Assert.AreEqual(0f, money.Value, "nothing delivered");
            int bags = Mathf.RoundToInt(money.Max);
            Assert.AreEqual(CopsRules.BagsForOne, bags, "one robber's bags are out and counted");
            var zone = GameObject.Find("City").transform.Find("CopsAndRobbers").Cast<Transform>().Single(z => z.name.StartsWith("DropZone_"));
            Assert.IsTrue(zone.gameObject.activeSelf, "the delivery point is open from the start");
            Assert.Less(Vector3.Distance(zone.position, host.transform.position), 13f, "and is where the robber started");

            for (int i = 0; i < bags; i++)
            {
                host.Teleport(ActiveLoot().transform.position + Vector3.up * 0.6f, Quaternion.identity);
                yield return WaitUntil(() => CopsRules.CarryingOf(host.ModeValue), 2f, $"take bag {i + 1}");
                if (i == 0)
                {
                    host.Teleport(ActiveLoot().transform.position + Vector3.up * 0.6f, Quaternion.identity);
                    yield return new WaitForSeconds(0.5f);
                    Assert.AreEqual(bags - 1, UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Count(t => t.name.StartsWith("Loot_")), "one bag at a time");
                }
                int delivered = i + 1;
                host.Teleport(zone.position + Vector3.up * 0.6f, Quaternion.identity);
                yield return WaitUntil(() => CopsRules.DeliveredOf(host.ModeValue) == delivered, 2f, $"deliver bag {delivered}");
            }
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "won with the last bag");
            Assert.AreEqual(GameManager.WinPoints, host.Score, "the robber won the round");
        }

        [UnityTest]
        public IEnumerator Cop_ArrestsRobberByHoldingIt()
        {
            SessionManager.Instance.AddBot();
            yield return WaitUntil(() => NetworkPlayer.All.Count == 2, 2f, "second player");
            var other = NetworkPlayer.All.First(p => p.IsBot);
            yield return StartCopsAndRobbers(host, other);

            var cop = NetworkPlayer.All.First(p => p.Badge == CopsAndRobbersMode.CopBadge);
            var robber = NetworkPlayer.All.First(p => p.Badge.StartsWith(CopsAndRobbersMode.RobberBadge));
            var garage = cop.GetComponent<CarVisuals>().Library;
            CollectionAssert.Contains(CopsAndRobbersMode.PoliceCars, garage[cop.DrivenModel].model.name, "the cop drives a police car");
            Assert.IsFalse(garage.IsSelectable(cop.DrivenModel), "which nobody can pick");
            var bar = cop.transform.Find("Body/PoliceLightBar");
            Assert.IsNotNull(bar, "the police car has a light bar");

            // kept beside the cop: no single touch arrests, the gauge has to fill
            float from = Time.time;
            while (gm.State == GameState.Playing && Time.time - from < 12f)
            {
                if (Vector3.Distance(robber.transform.position, cop.transform.position) > 5f)
                    robber.Teleport(cop.transform.position + cop.transform.right * 3f, cop.transform.rotation);
                yield return null;
            }
            Assert.AreEqual(GameState.RoundEnd, gm.State, "the only robber arrested ends the round");
            Assert.Greater(Time.time - from, CopsRules.BustSeconds - 0.5f, "not at once");
            Assert.AreEqual(GameManager.WinPoints, cop.Score, "the cop won the round");
        }

        [UnityTest]
        public IEnumerator PoliceCar_Pictures()
        {
            // not a check: renders to Library/CarPreviews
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

            // Library/CarPreviews/cop_tracker.png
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
            yield return null;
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
