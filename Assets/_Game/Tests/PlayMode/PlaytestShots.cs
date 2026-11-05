#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using CarParty.UI;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CarParty.Tests
{
    /// <summary>
    /// A playtest by eye: every mode played once by eight bots (this machine's player one of them), through the game's
    /// own camera with its UI over it, and a few stills of each round saved to Recordings/Playtest (the card, 3-2-1,
    /// moments of play, the round's end), with whatever the log complained about on the way in errors.txt.
    /// Explicit: not part of a test run. PLAYTEST_MODES (class names, comma separated) plays only those.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class PlaytestShots
    {
        const int Width = 1920, Height = 1080;
        const float MaxRound = 100f;

        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("PLAYTEST_OUT") is { Length: > 0 } o ? o : "Recordings/Playtest");

        GameManager gm;
        UIDocument document;
        PanelSettings original;
        RenderTexture ui, world;
        Texture2D uiPixels, worldPixels;
        string current = "boot";
        readonly List<string> problems = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEveryMode()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            var wanted = (Environment.GetEnvironmentVariable("PLAYTEST_MODES") ?? string.Empty)
                .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);

            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            TrailerLook.Show();
            SessionManager.Instance.StartSolo(7);
            yield return Wait(() => NetworkPlayer.All.Count == 8 && GameManager.Instance && GameManager.Instance.IsSpawned, 20f);
            gm = GameManager.Instance;
            TrailerLook.MakeLocalABot();
            var rules = gm.Rules;
            rules.Points = MatchRules.MaxPoints;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);

            document = Object.FindFirstObjectByType<GameUI>().GetComponent<UIDocument>();
            original = document.panelSettings;
            var copy = Object.Instantiate(original);
            ui = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            copy.targetTexture = ui;
            copy.clearColor = true;
            copy.colorClearValue = new Color(0f, 0f, 0f, 0f);
            document.panelSettings = copy;
            world = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            uiPixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            worldPixels = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            Time.captureFramerate = 60;

            try
            {
                yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
                current = "lobby";
                yield return PlayFor(3f);
                yield return Shot("00_lobby");

                var modes = gm.Modes.ToList();
                for (int i = 0; i < modes.Count; i++)
                {
                    string type = modes[i].GetType().Name;
                    if (wanted.Count > 0 && !wanted.Contains(type)) continue;
                    yield return PlayMode(i, $"{i + 1:00}_{type.Replace("Mode", "").ToLowerInvariant()}");
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                if (document) document.panelSettings = original;
                ui.Release();
                world.Release();
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        IEnumerator PlayMode(int index, string name)
        {
            current = name;
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Countdown, 90f);
            Debug.Log($"[Playtest] {name} on {(gm.Mode ? gm.Mode.MapKey : "?")}");
            yield return PlayFor(1.2f);
            yield return Shot($"{name}_a_card");
            yield return Wait(() => gm.State != GameState.Countdown || gm.StateTimeRemaining < 1.6f, 30f);
            yield return Shot($"{name}_b_countdown");
            yield return Wait(() => gm.State == GameState.Playing, 30f);
            float began = Time.time;
            foreach (float at in new[] { 2f, 14f, 35f })
            {
                while (Time.time - began < at && gm.State == GameState.Playing) yield return null;
                if (gm.State != GameState.Playing) break;
                yield return Shot($"{name}_c_play{at:00}");
            }
            while (gm.State == GameState.Playing && Time.time - began < MaxRound) yield return null;
            if (gm.State == GameState.RoundEnd)
            {
                yield return PlayFor(1.2f);
                yield return Shot($"{name}_d_end");
            }
            Debug.Log($"[Playtest] {name} done after {Time.time - began:0} s ({gm.State})");
            gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"[{current}] {type}: {message}";
            if (type == LogType.Exception) line += "\n    " + stack.Replace("\n", "\n    ");
            if (problems.Count < 400 && !problems.Contains(line)) problems.Add(line);
        }

        // The world through the game's camera, the UI laid over it.
        IEnumerator Shot(string name)
        {
            yield return null;
            var cam = Camera.main;
            var previous = RenderTexture.active;
            cam.targetTexture = world;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = world;
            worldPixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            RenderTexture.active = ui;
            uiPixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            RenderTexture.active = previous;
            var under = worldPixels.GetPixels32();
            var over = uiPixels.GetPixels32();
            for (int i = 0; i < under.Length; i++)
            {
                int a = over[i].a;
                if (a == 0) continue;
                under[i].r = (byte)Mathf.Min(255, over[i].r + under[i].r * (255 - a) / 255);
                under[i].g = (byte)Mathf.Min(255, over[i].g + under[i].g * (255 - a) / 255);
                under[i].b = (byte)Mathf.Min(255, over[i].b + under[i].b * (255 - a) / 255);
            }
            worldPixels.SetPixels32(under);
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), worldPixels.EncodeToJPG(88));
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
            if (!condition()) Debug.LogWarning("[Playtest] gave up waiting");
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
            SessionManager.LastError = null;
        }
    }

    /// <summary>The game as players see it, in batch mode (sky, fog, post-processing), and the local car a bot's.</summary>
    static class TrailerLook
    {
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        public static void Show()
        {
            typeof(PartyAtmosphere).GetMethod("EnsureInstance", Statics)?.Invoke(null, null);
            Apply();
            SceneManager.sceneLoaded -= OnLoad;
            SceneManager.sceneLoaded += OnLoad;
            var instance = typeof(ModeGrading).GetField("instance", Statics);
            if (instance != null && !(instance.GetValue(null) as ModeGrading))
            {
                var go = new GameObject("ModeGrading") { hideFlags = HideFlags.DontSave };
                Object.DontDestroyOnLoad(go);
                instance.SetValue(null, go.AddComponent<ModeGrading>());
            }
        }

        static void OnLoad(Scene scene, LoadSceneMode mode) => Apply();

        static void Apply()
        {
            foreach (string step in new[] { "ApplySkyboxAndLighting", "ApplyPipelineShadowSettings", "EnsurePostProcessingVolume", "PolishSceneVisuals" })
                typeof(PartyAtmosphere).GetMethod(step, Statics)?.Invoke(null, null);
            if (Camera.main) typeof(PartyAtmosphere).GetMethod("EnableCameraPostProcessing", Statics)?.Invoke(null, new object[] { Camera.main });
        }

        public static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            var input = local.GetComponent<CarParty.Cars.CarInput>();
            if (input) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }
    }
}
#endif
