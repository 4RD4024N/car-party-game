#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// Football on each of its pitches (the stadium, the beach, the street cage), played by four bots for half a minute:
    /// the pitch asked for is the one loaded, its balls are in play, and stills of it go to Recordings/FootballMaps (or
    /// FOOTBALL_OUT), with what the log complained about in errors.txt. Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class FootballMapsPlaytest
    {
        const int Width = 1600, Height = 900;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("FOOTBALL_OUT") is { Length: > 0 } o ? o : "Recordings/FootballMaps");
        readonly List<string> problems = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEachPitch()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.StartSolo(3);
                yield return Wait(() => NetworkPlayer.All.Count == 4 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                var modes = gm.Modes.ToList();
                int index = modes.FindIndex(m => m is FootballMode);
                Assert.GreaterOrEqual(index, 0, "No football mode");
                var football = (FootballMode)modes[index];
                var scenesField = typeof(GameMode).GetField("mapScenes", BindingFlags.Instance | BindingFlags.NonPublic);
                var all = (string[])scenesField.GetValue(football);
                Debug.Log($"[FootballMaps] the mode's pitches: {string.Join(", ", all)}");
                var ballField = typeof(FootballMode).GetField("ball", BindingFlags.Instance | BindingFlags.NonPublic);
                var fieldField = typeof(FootballMode).GetField("field", BindingFlags.Instance | BindingFlags.NonPublic);
                Time.captureFramerate = 60;
                foreach (string scene in new[] { "Map_Football_Beach", "Map_Football_Street", "Map_Football" })
                {
                    scenesField.SetValue(football, new[] { scene });
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    Debug.Log($"[FootballMaps] {scene}: {gm.State} on {football.MapKey}");
                    Assert.AreEqual(scene, football.MapKey);
                    var field = (Transform)fieldField.GetValue(football);
                    var ball = (Rigidbody)ballField.GetValue(football);
                    Assert.IsTrue(field && field.gameObject.scene.name == scene, "The pitch frame is not this map's");
                    Assert.IsTrue(ball && ball.gameObject.scene.name == scene, "The ball is not this map's");
                    Overviews(scene, field);
                    for (int shot = 0; shot < 3; shot++)
                    {
                        yield return PlayFor(9f);
                        Render(Camera.main, $"{scene}_play{shot}");
                        Debug.Log($"[FootballMaps] {scene} t{shot}: ball at {field.InverseTransformPoint(ball.position)}; {football.Status}");
                    }
                    gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                scenesField.SetValue(football, all);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        static void Overviews(string name, Transform field)
        {
            var go = new GameObject("Overview camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            void Shot(string tag, Vector3 from, Vector3 at)
            {
                Vector3 f = field.TransformPoint(from), a = field.TransformPoint(at);
                go.transform.SetPositionAndRotation(f, Quaternion.LookRotation(a - f));
                Render(cam, $"{name}_{tag}");
            }
            Shot("air", new Vector3(-70f, 55f, -80f), new Vector3(0f, 0f, 0f));
            Shot("goal_red", new Vector3(-12f, 5f, 0f), new Vector3(-38f, 3f, 0f));
            Shot("side_low", new Vector3(0f, 2.5f, -20f), new Vector3(0f, 3f, 30f));
            Shot("outside", new Vector3(55f, 14f, 50f), new Vector3(0f, 2f, 0f));
            Object.Destroy(go);
        }

        static void Render(Camera cam, string name)
        {
            if (!cam) return;
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), tex.EncodeToJPG(88));
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"{type}: {message}";
            if (type == LogType.Exception) line += "\n    " + stack.Replace("\n", "\n    ");
            if (problems.Count < 200 && !problems.Contains(line)) problems.Add(line);
        }

        static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            var input = local.GetComponent<CarParty.Cars.CarInput>();
            if (input) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }

        static IEnumerator PlayFor(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[FootballMaps] gave up waiting");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Time.captureFramerate = 0;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
        }
    }
}
#endif
