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
    /// <summary>Four bots play each pitch; stills go to Recordings/FootballMaps (or FOOTBALL_OUT), log errors to errors.txt. A ball dropped in each goal mouth must score, behind a depth-limited goal must not. Explicit only.</summary>
    [Explicit, Category("Playtest")]
    public class FootballMapsPlaytest
    {
        const int Width = 1280, Height = 720;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("FOOTBALL_OUT") is { Length: > 0 } o ? o : "Recordings/Wave2/football");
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
                var goalsToWinField = typeof(FootballMode).GetField("goalsToWin", BindingFlags.Instance | BindingFlags.NonPublic);
                var redField = typeof(FootballMode).GetField("redGoals", BindingFlags.Instance | BindingFlags.NonPublic);
                var blueField = typeof(FootballMode).GetField("blueGoals", BindingFlags.Instance | BindingFlags.NonPublic);
                var depthField = typeof(FootballMode).GetField("goalDepth", BindingFlags.Instance | BindingFlags.NonPublic);
                var heightField = typeof(FootballMode).GetField("goalHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                object goalsToWin = goalsToWinField.GetValue(football);
                goalsToWinField.SetValue(football, 99);
                string only = Environment.GetEnvironmentVariable("FOOTBALL_ONLY") ?? string.Empty;
                bool trace = Environment.GetEnvironmentVariable("FOOTBALL_TRACE") == "1";
                foreach (string scene in all.Where(s => only.Length == 0 || only.Split(',').Any(o => o.Length > 0 && (all.Contains(o) ? s == o : s.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0))).ToArray())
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
                    int botGoals = 0, lastSum = 0, respawns = 0;
                    float maxBallY = -999f, minBallY = 999f;
                    for (int shot = 0; shot < 6; shot++)
                    {
                        float end = Time.time + 10f;
                        while (Time.time < end && gm.State == GameState.Playing)
                        {
                            int sum = (int)redField.GetValue(football) + (int)blueField.GetValue(football);
                            if (sum != lastSum) { botGoals += Math.Max(0, sum - lastSum); lastSum = sum; Debug.Log($"[FootballMaps] {scene}: GOAL by bots, {football.Status}"); }
                            float y = field.InverseTransformPoint(ball.position).y;
                            maxBallY = Mathf.Max(maxBallY, y); minBallY = Mathf.Min(minBallY, y);
                            if (trace && Time.frameCount % 60 == 0)
                                Debug.Log($"[FootballMaps] trace {scene} ball {field.InverseTransformPoint(ball.position)} v {ball.linearVelocity.magnitude:0.0} cars "
                                          + string.Join(" ", NetworkPlayer.All.Where(p => p).Select(p => $"{p.Slot}:{(Vector3Int.RoundToInt(field.InverseTransformPoint(p.transform.position)))}")));
                            yield return null;
                        }
                        if (gm.State != GameState.Playing) break;
                        Render(Camera.main, $"{scene}_play{shot}");
                        Debug.Log($"[FootballMaps] {scene} t{shot}: ball at {field.InverseTransformPoint(ball.position)}; {football.Status}");
                    }
                    string goalChecks = string.Empty;
                    if (gm.State == GameState.Playing)
                    {
                        float line = football.GoalLine, depth = (float)depthField.GetValue(football), height = (float)heightField.GetValue(football);
                        var probes = new List<(string tag, float x, bool scores)> { ("blue mouth", line + 1.6f, true), ("red mouth", -line - 1.6f, true) };
                        if (depth > 0f) { probes.Add(("behind blue", line + depth + 2.5f, false)); probes.Add(("behind red", -line - depth - 2.5f, false)); }
                        foreach (var (tag, x, scores) in probes)
                        {
                            yield return PlayFor(4.5f);
                            int now = (int)redField.GetValue(football) + (int)blueField.GetValue(football);
                            if (now > lastSum) botGoals += now - lastSum;
                            int before = (int)redField.GetValue(football) + (int)blueField.GetValue(football);
                            for (int f = 0; f < 20; f++)
                            {
                                if (!ball) { Debug.LogWarning($"[FootballMaps] {scene}: ball gone during '{tag}', state {gm.State}, clock {football.TimeRemaining:0.0}, t {Time.time:0.0}, map {football.MapKey}"); break; }
                                ball.isKinematic = false;
                                ball.linearVelocity = Vector3.zero;
                                ball.angularVelocity = Vector3.zero;
                                ball.position = field.TransformPoint(new Vector3(x, Mathf.Min(1.4f, height * 0.4f), 0f));
                                yield return new WaitForFixedUpdate();
                                if ((int)redField.GetValue(football) + (int)blueField.GetValue(football) != before) break;
                            }
                            bool scored = (int)redField.GetValue(football) + (int)blueField.GetValue(football) != before;
                            lastSum = (int)redField.GetValue(football) + (int)blueField.GetValue(football);
                            goalChecks += $" {tag}:{(scored == scores ? "ok" : (scored ? "SCORED-WRONGLY" : "NO-GOAL"))}";
                        }
                    }
                    Debug.Log($"[FootballMaps] SUMMARY {scene}: bot goals {botGoals}, ball y {minBallY:0.0}..{maxBallY:0.0}, goal checks{goalChecks}; {football.Status}");
                    gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
                scenesField.SetValue(football, all);
                goalsToWinField.SetValue(football, goalsToWin);
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        static bool NoShots => Environment.GetEnvironmentVariable("FOOTBALL_NOSHOTS") == "1" || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

        static void Overviews(string name, Transform field)
        {
            if (NoShots) return;
            var go = new GameObject("Overview camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            PostProcessing(cam);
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

        // the stills show the game's grading and bloom, as a player's camera does
        static void PostProcessing(Camera cam)
        {
            var type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (type == null) return;
            var data = cam.GetComponent(type) ?? cam.gameObject.AddComponent(type);
            type.GetProperty("renderPostProcessing")?.SetValue(data, true);
            cam.allowHDR = true;
        }

        static void Render(Camera cam, string name)
        {
            if (!cam || NoShots) return;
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
