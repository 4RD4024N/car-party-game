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
    /// The king's car on its courtyards (the garden, the desert kasbah, the ice castle) and the collapsing floor on its
    /// arenas (the sky platform, the lava lake, the glacier), played by six bots: the arena asked for is the one built,
    /// the round runs, and stills of it - the game's camera, the arena from above and from its corners - go to
    /// Recordings/KingSpleefArenas (or KS_OUT), with what the log complained about in errors.txt. Explicit: not part of
    /// a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class KingSpleefArenasPlaytest
    {
        const int Width = 1600, Height = 900;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("KS_OUT") is { Length: > 0 } o ? o : "Recordings/KingSpleefArenas");
        readonly List<string> problems = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEachArena()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            try
            {
                yield return SceneManager.LoadSceneAsync("Playground");
                yield return null;
                SessionManager.Instance.StartSolo(5);
                yield return Wait(() => NetworkPlayer.All.Count == 6 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
                var gm = GameManager.Instance;
                MakeLocalABot();
                Time.captureFramerate = 60;
                string only = Environment.GetEnvironmentVariable("KS_ONLY") ?? string.Empty;
                foreach (var (type, names, order) in new (Type, string[], int[])[]
                         {
                             (typeof(KingCarMode), new[] { "king_joust", "king_desert", "king_toy", "king_atlantis" }, new[] { 1, 2, 3, 0 }),
                             (typeof(SpleefMode), new[] { "spleef_crystal", "spleef_greenhouse", "spleef_opera", "spleef_puzzle" }, new[] { 1, 2, 3, 0 }),
                         })
                {
                    var modes = gm.Modes.ToList();
                    int index = modes.FindIndex(m => m && m.GetType() == type);
                    Assert.GreaterOrEqual(index, 0, "No " + type.Name);
                    var mode = modes[index];
                    var onlyField = type.GetField("onlyArena", BindingFlags.Instance | BindingFlags.NonPublic);
                    var center = (Vector3)type.GetField("center", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(mode);
                    foreach (int arena in order)
                    {
                        if (only.Length > 0 && !only.Contains(names[arena])) continue;
                        onlyField.SetValue(mode, arena);
                        yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                        gm.SelectMode(index);
                        yield return null;
                        gm.RequestStartMatch();
                        yield return Wait(() => gm.State == GameState.Playing, 120f);
                        string key = mode.MapKey;
                        Debug.Log($"[KingSpleef] {names[arena]}: {gm.State} on {key}");
                        Assert.AreEqual(arena == 0 ? $"code:{type.Name}" : $"code:{type.Name}#{arena}", key, "Not the arena asked for");
                        Overviews(names[arena], center, type == typeof(SpleefMode));
                        for (int shot = 0; shot < 3; shot++)
                        {
                            yield return PlayFor(type == typeof(SpleefMode) ? 6f : 9f);
                            Render(Camera.main, $"{names[arena]}_play{shot}");
                            int inWorld = NetworkPlayer.All.Count(p => p && p.IsInWorld);
                            Debug.Log($"[KingSpleef] {names[arena]} t{shot}: {inWorld} cars in; {mode.Status}");
                        }
                        gm.RequestEndMatch();
                        yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    }
                    onlyField.SetValue(mode, -1);
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        // The arena from high over its south side, and from its corners a little up.
        static void Overviews(string name, Vector3 center, bool floor)
        {
            var go = new GameObject("Overview camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 2000f;
            void Shot(string tag, Vector3 from, Vector3 at)
            {
                go.transform.SetPositionAndRotation(center + from, Quaternion.LookRotation(at - from));
                Render(cam, $"{name}_{tag}");
            }
            if (floor)
            {
                Shot("air", new Vector3(0f, 70f, -95f), new Vector3(0f, -10f, 5f));
                Shot("side", new Vector3(-70f, 12f, -50f), new Vector3(0f, -8f, 0f));
                Shot("low", new Vector3(30f, 3f, -30f), new Vector3(-20f, -6f, 30f));
                Shot("below", new Vector3(0f, -25f, -80f), new Vector3(0f, -5f, 0f));
            }
            else
            {
                Shot("air", new Vector3(0f, 110f, -150f), new Vector3(0f, 0f, 5f));
                Shot("castle", new Vector3(30f, 10f, -30f), new Vector3(0f, 4f, -70f));
                Shot("middle", new Vector3(-40f, 7f, -40f), new Vector3(0f, 2f, 0f));
                Shot("flank", new Vector3(55f, 4f, -20f), new Vector3(30f, 2f, 40f));
            }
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
            if (!condition()) Debug.LogWarning("[KingSpleef] gave up waiting");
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
