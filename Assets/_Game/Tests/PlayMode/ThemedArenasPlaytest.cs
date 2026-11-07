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
    public class ThemedArenasPlaytest
    {
        const int Width = 1600, Height = 900;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("THEMES_OUT") is { Length: > 0 } o ? o : "Recordings/ThemedArenas");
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
                string only = Environment.GetEnvironmentVariable("THEMES_ONLY") ?? string.Empty;
                foreach (var (type, names, order) in new (Type, string[], int[])[]
                         {
                             (typeof(LabyrinthMode), new[] { "maze_garden", "maze_corn", "maze_temple", "maze_library" }, new[] { 1, 2, 3 }),
                             (typeof(CaptureTheFlagMode), new[] { "ctf_golf", "ctf_forest", "ctf_mars", "ctf_pirate" }, new[] { 0, 1, 2, 3 }),
                             (typeof(NumberFloorMode), new[] { "number_studio", "number_disco", "number_bayou", "number_hive" }, new[] { 0, 1, 2, 3 }),
                             (typeof(DerbyMode), new[] { "derby_dirt", "derby_farm", "derby_colosseum", "derby_skate" }, new[] { 1, 2, 3 }),
                             (typeof(RedLightMode), new[] { "redlight_park", "redlight_tulip", "redlight_site", "redlight_museum" }, new[] { 1, 2, 3 }),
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
                        Debug.Log($"[Themes] {names[arena]}: {gm.State} on {key}");
                        string want = arena == 0 ? $"code:{type.Name}" : $"code:{type.Name}#{arena}";
                        if (key != want) Debug.LogError($"[Themes] {names[arena]}: built {key}, asked for {want}");
                        Overviews(names[arena], center, type);
                        for (int shot = 0; shot < 3; shot++)
                        {
                            yield return PlayFor(8f);
                            Render(Camera.main, $"{names[arena]}_play{shot}");
                            int inWorld = NetworkPlayer.All.Count(p => p && p.IsInWorld);
                            Debug.Log($"[Themes] {names[arena]} t{shot}: {inWorld} cars in; {mode.Status}");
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

        // The arena from high up and from a few spots round it.
        static void Overviews(string name, Vector3 center, Type type)
        {
            var go = new GameObject("Overview camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 2500f;
            cam.fieldOfView = 60f;
            void Shot(string tag, Vector3 from, Vector3 at)
            {
                go.transform.SetPositionAndRotation(center + from, Quaternion.LookRotation(at - from));
                Render(cam, $"{name}_{tag}");
            }
            if (type == typeof(RedLightMode))
            {
                Shot("air", new Vector3(-60f, 60f, -230f), new Vector3(0f, 0f, -40f));
                Shot("low", new Vector3(8f, 3f, -190f), new Vector3(0f, 2f, 0f));
                Shot("side", new Vector3(30f, 25f, 40f), new Vector3(-10f, 0f, 120f));
                Shot("finish", new Vector3(-10f, 6f, 120f), new Vector3(0f, 10f, 240f));
            }
            else if (type == typeof(LabyrinthMode))
            {
                Shot("air", new Vector3(0f, 160f, -150f), new Vector3(0f, 0f, 0f));
                Shot("corridor", new Vector3(3.5f, 9f, 3.5f), new Vector3(3.5f, 0f, 12f));
                Shot("edge", new Vector3(-150f, 30f, -150f), new Vector3(0f, 0f, 0f));
                Shot("top", new Vector3(10f, 40f, 10f), new Vector3(10f, 0f, 11f));
            }
            else
            {
                Shot("air", new Vector3(0f, 70f, -110f), new Vector3(0f, 0f, 0f));
                Shot("corner", new Vector3(-60f, 10f, -45f), new Vector3(0f, 1f, 0f));
                Shot("low", new Vector3(30f, 3f, -25f), new Vector3(-10f, 2f, 20f));
                Shot("far", new Vector3(110f, 25f, 70f), new Vector3(0f, 0f, 0f));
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
            if (!condition()) Debug.LogWarning("[Themes] gave up waiting");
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
