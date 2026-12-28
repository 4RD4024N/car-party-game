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
    /// <summary>The party modes whose arenas are built in code, hosted alone: each one's main rule.</summary>
    public class PartyModeTests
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
            yield return new WaitForSeconds(0.4f);
        }

        [UnityTest]
        public IEnumerator Labyrinth_OutOfTheMazeWins()
        {
            yield return StartMode<LabyrinthMode>();
            var mode = (LabyrinthMode)gm.Mode;
            Assert.AreNotEqual(0, PartyModeNet.Instance.MazeSeed, "a maze was grown for the round");
            Assert.IsTrue(GameObject.Find("LabyrinthWalls"), "the walls are up");
            Assert.IsTrue(RenderSettings.fog, "fog in the maze");
            var cam = Camera.main.transform;
            Assert.Greater(Vector3.Dot(cam.forward, Vector3.down), 0.95f, "the camera looks almost straight down");

            player.Teleport(mode.Center + Vector3.right * (mode.HalfSpan + 6f) + Vector3.up * 0.6f, Quaternion.identity);
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "out of the maze");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator Spleef_CellLeftBehindFalls()
        {
            // The whole square: the other arenas carve cells away, and the car is moved three cells over.
            typeof(SpleefMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is SpleefMode), 0);
            yield return StartMode<SpleefMode>();
            var mode = (SpleefMode)gm.Mode;
            int start = mode.CellAt(player.transform.position);
            Assert.GreaterOrEqual(start, 0, "the car starts on the floor");
            Vector3 elsewhere = mode.CellCenter(start) + new Vector3(24f, 0.6f, 0f);
            player.Teleport(elsewhere, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(PartyModeNet.Warning, PartyModeNet.StateOf(PartyModeNet.Instance.Cell(start)), "the cell left behind crumbles");
            yield return new WaitForSeconds(2.2f);
            Assert.AreEqual(PartyModeNet.Gone, PartyModeNet.StateOf(PartyModeNet.Instance.Cell(start)), "and is gone two seconds later");
        }

        // Closing the room mid-match despawns every car; that is no player leaving, so the room's park must not be
        // loaded back into a session that is going (leaving Play then threw in NGO's SceneEventProgress).
        [UnityTest]
        public IEnumerator LeavingMidMatch_StartsNoSceneEvent()
        {
            yield return StartMode<SpleefMode>();
            var scenes = NetworkManager.Singleton.SceneManager;
            int started = 0;
            void Count(SceneEvent e)
            {
                if (e.SceneEventType is SceneEventType.Load or SceneEventType.Unload) started++;
            }
            scenes.OnSceneEvent += Count;
            try
            {
                SessionManager.Instance.LeaveRoom();
                yield return WaitUntil(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
            finally
            {
                scenes.OnSceneEvent -= Count;
            }
            Assert.AreEqual(0, started, "no scene loads or unloads while the session closes");
        }

        [UnityTest]
        public IEnumerator NumberFloor_PicksANumberAndMarksCells()
        {
            yield return StartMode<NumberFloorMode>();
            var net = PartyModeNet.Instance;
            Assert.AreEqual(NumberFloorMode.Shuffle, net.Phase);
            yield return WaitUntil(() => net.Phase == NumberFloorMode.Reveal, 6f, "the reveal");
            int pick = net.Pick;
            Assert.That(pick, Is.InRange(1, 4));
            int safe = Enumerable.Range(0, net.CellCount).Count(i => PartyModeNet.LabelOf(net.Cell(i)) == pick);
            Assert.AreEqual(40, safe, "40 cells carry the number the first time");
            string main = gm.Mode.HudCenter(player).main.Render();
            StringAssert.Contains(pick.ToString(), main, "the number is on the screen");
            yield return WaitUntil(() => net.Phase == NumberFloorMode.Vanish, 5f, "the vanish");
            yield return WaitUntil(() => net.Phase == NumberFloorMode.Shuffle, 3f, "the next shuffle");
            int gone = Enumerable.Range(0, net.CellCount).Count(i => PartyModeNet.StateOf(net.Cell(i)) == PartyModeNet.Gone);
            Assert.AreEqual(60, gone, "the other 60 cells are gone");
        }

        [UnityTest]
        public IEnumerator CaptureTheFlag_TakeAndBringHome()
        {
            // The golf club: its bases are on the floor (the cove's flags stand on decks a teleport to the base would miss).
            typeof(CaptureTheFlagMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is CaptureTheFlagMode), 0);
            yield return StartMode<CaptureTheFlagMode>();
            var mode = (CaptureTheFlagMode)gm.Mode;
            Assert.AreEqual(CaptureTheFlagMode.RedTeam, player.Badge, "slot 0 plays for Kırmızı");
            player.Teleport(mode.BaseOf(CaptureTheFlagMode.BlueTeam) + Vector3.up * 0.6f, Quaternion.identity);
            yield return WaitUntil(() => player.Badge == CaptureTheFlagMode.CarrierBadge, 2f, "the flag taken");
            player.Teleport(mode.BaseOf(CaptureTheFlagMode.RedTeam) + Vector3.up * 0.6f, Quaternion.identity);
            yield return WaitUntil(() => player.ModeValue >= 1, 2f, "the capture");
            Assert.AreEqual(CaptureTheFlagMode.RedTeam, player.Badge, "the flag went home");
        }

        [UnityTest]
        public IEnumerator StuntRace_AllCheckpointsFinish()
        {
            yield return StartMode<StuntRaceMode>();
            var mode = (StuntRaceMode)gm.Mode;
            var checkpoints = mode.Checkpoints;
            Assert.Greater(checkpoints.Count, 8, "a track of many pieces");
            for (int i = 1; i < checkpoints.Count; i++)
            {
                // through its arch, not only up to it
                player.Teleport(checkpoints[i].position - checkpoints[i].rotation * Vector3.forward * 4f, checkpoints[i].rotation);
                int reached = i;
                yield return WaitUntil(() => !player.TeleportPending, 2f, $"put before checkpoint {i}");
                yield return new WaitForSeconds(0.15f);
                Assert.Less(player.ModeValue, reached, "standing before a checkpoint does not count");
                player.Car.Body.linearVelocity = checkpoints[i].rotation * Vector3.forward * 20f;
                yield return WaitUntil(() => player.ModeValue >= reached || gm.State != GameState.Playing, 2f, $"checkpoint {i}");
            }
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "finish");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator PartyArenas_Pictures()
        {
            // Not a check: renders every party arena with its models to Library/PartyPreviews for a look.
            Assert.IsTrue(PartyArt.Instance && PartyArt.Instance.Get("SpleefCell"), "the models are wired in");
            yield return StartMode<LabyrinthMode>(); // grows a maze, for its walls
            // other code-built arenas exist only while played
            foreach (var mode in gm.Modes) if (mode is not LabyrinthMode) mode.ShowMap();
            yield return new WaitForSeconds(0.3f);

            string folder = System.IO.Path.GetFullPath("Library/PartyPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 1500f;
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

            var maze = new Vector3(-500f, 300f, -600f);
            Shot("labyrinth", maze + new Vector3(-30f, 45f, -110f), maze);
            Shot("labyrinth_close", maze + new Vector3(10f, 8f, -2f), maze + new Vector3(30f, 2f, 20f));
            var spleef = new Vector3(-500f, 300f, 400f);
            Shot("spleef", spleef + new Vector3(0f, 60f, -140f), spleef);
            var number = new Vector3(-500f, 300f, -100f);
            Shot("numberfloor", number + new Vector3(0f, 30f, -50f), number);
            var flag = new Vector3(0f, 300f, 1000f);
            Shot("ctf", flag + new Vector3(0f, 55f, -95f), flag);
            Shot("ctf_flag", flag + new Vector3(-48f, 4f, -8f), flag + new Vector3(-56f, 2.5f, 0f));
            var dyno = new Vector3(0f, 300f, 400f);
            Shot("dyno", dyno + new Vector3(0f, 9f, -30f), dyno + new Vector3(0f, 3f, 5f));
            var stunt = (StuntRaceMode)gm.Modes.First(m => m is StuntRaceMode);
            var hall = GameObject.Find("StuntMap").transform;
            var finish = hall.GetComponentsInChildren<Transform>().First(t => t.name == "FinishGate");
            Shot("stunt_finish", finish.position + finish.forward * -22f + Vector3.up * 5f, finish.position + Vector3.up * 3f);
            var way = stunt.Checkpoints[1];
            Shot("stunt_course", way.position + way.rotation * new Vector3(0f, 14f, -30f), way.position);
            Shot("dyno_screen", dyno + new Vector3(0f, 6f, -2f), dyno + new Vector3(0f, 6f, 12f));

            RenderSettings.fog = fog;
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(cameraObject);
        }

        [UnityTest]
        public IEnumerator Dyno_ReportedPowerCountsAndThreeMissesEndTheRun()
        {
            yield return StartMode<DynoMode>();
            Assert.IsFalse(player.InputEnabled, "the car stays on the rollers");
            player.ReportToMode(120, 0);
            yield return WaitUntil(() => player.ModeValue == 120, 2f, "power counted");
            player.ReportToMode(150, 3);
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "the run over");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }
    }
}
#endif
