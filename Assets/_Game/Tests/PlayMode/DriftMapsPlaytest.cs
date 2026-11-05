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
    /// The drift mode on each of its land maps (the pass, the canyon), played by four bots for half a minute: the round
    /// starts, the cars stay on the course, and stills of it go to Recordings/DriftMaps (or DRIFT_OUT), with what the
    /// log complained about in errors.txt. Explicit: not part of a test run.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class DriftMapsPlaytest
    {
        const int Width = 1600, Height = 900;
        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("DRIFT_OUT") is { Length: > 0 } o ? o : "Recordings/DriftMaps");
        readonly List<string> problems = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator PlayEachLandMap()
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
                int index = modes.FindIndex(m => m is DriftMode);
                Assert.GreaterOrEqual(index, 0, "No drift mode");
                var drift = (DriftMode)modes[index];
                var scenesField = typeof(GameMode).GetField("mapScenes", BindingFlags.Instance | BindingFlags.NonPublic);
                Time.captureFramerate = 60;

                foreach (var course in new[] { DriftCourses.Pass, DriftCourses.Canyon })
                {
                    scenesField.SetValue(drift, new[] { course.Scene });
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                    gm.SelectMode(index);
                    yield return null;
                    gm.RequestStartMatch();
                    yield return Wait(() => gm.State == GameState.Playing, 120f);
                    Debug.Log($"[DriftMaps] {course.Scene}: {gm.State} on {drift.MapKey}");
                    Assert.AreEqual(course.Scene, drift.MapKey, "The round is not on the map asked for");
                    var line = course.Line3(3f);
                    Vector3 origin = new(-1400f, 300f, -2600f);
                    for (int shot = 0; shot < 4; shot++)
                    {
                        yield return PlayFor(8f);
                        Shot($"{course.Scene}_{shot}");
                        foreach (var p in NetworkPlayer.All)
                        {
                            if (!p) continue;
                            Vector3 local = p.transform.position - origin;
                            float off = line.Min(q => Vector2.Distance(new Vector2(q.x, q.z), new Vector2(local.x, local.z)));
                            Debug.Log($"[DriftMaps] {course.Scene} t{shot} {p.name}: {off:0.0} m off the line, height {local.y:0.0}, score {p.Score}");
                        }
                    }
                    yield return Perf(course, line, origin);
                    if (Environment.GetEnvironmentVariable("DRIFT_PERF_ONLY") != "1") yield return Scenery(course);
                    gm.RequestEndMatch();
                    yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 60f);
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                File.WriteAllLines(Path.Combine(Folder, "errors.txt"), problems);
            }
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"{type}: {message}";
            if (type == LogType.Exception) line += "\n    " + stack.Replace("\n", "\n    ");
            if (problems.Count < 200 && !problems.Contains(line)) problems.Add(line);
        }

        // The map's moving things and its off-road dressing, each seen up close by a camera of its own, twice a little
        // apart so the motion shows.
        static IEnumerator Scenery(DriftCourse course)
        {
            bool pass = course == DriftCourses.Pass;
            string[] targets = pass
                ? new[] { "Cableway/Cabins/Cabin", "Cableway/Towers", "Pasture/Sheep/Sheep", "Lake/Boat", "Lake/Chimney smoke", "Eagles/Flock/Bird", "Marshals/Marshal" }
                : new[] { "Pumpjack", "Wind pump", "Tumbleweeds/Tumbleweed", "Balloons/Balloon", "Vultures/Flock/Bird", "Power line/Poles", "Canyon/Dust devil", "Marshals/Marshal" };
            var scene = SceneManager.GetSceneByName(course.Scene);
            var root = scene.IsValid() ? scene.GetRootGameObjects().FirstOrDefault(g => g.name.StartsWith("Drift "))?.transform : null;
            if (!root)
            {
                Debug.LogError($"[DriftMaps] no root in {course.Scene}");
                yield break;
            }
            var go = new GameObject("Scenery camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            foreach (string path in targets)
            {
                var target = root.Find(path);
                if (!target)
                {
                    Debug.LogError($"[DriftMaps] {course.Scene}: no {path}");
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    var bounds = new Bounds(target.position, Vector3.one);
                    foreach (var r in target.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                    float size = Mathf.Min(bounds.extents.magnitude, 60f);
                    Vector3 at = bounds.center;
                    Vector3 from = at + new Vector3(-1f, 0.45f, -1f).normalized * (size * 2.2f + 6f);
                    go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    Render(cam, $"{course.Scene}_scenery_{path.Replace('/', '_')}_{k}");
                    yield return PlayFor(1.5f);
                }
            }
            Object.Destroy(go);
        }

        // The cost of drawing the map from a few views (the chase camera at the start and at a bend, over the paddock,
        // high over it all): each drawn 20 times, waited for every time (a pixel read back), the mean in ms.
        static IEnumerator Perf(DriftCourse course, List<Vector3> line, Vector3 origin)
        {
            var go = new GameObject("Perf camera");
            var cam = go.AddComponent<Camera>();
            if (Camera.main) cam.CopyFrom(Camera.main);
            cam.enabled = false;
            cam.farClipPlane = 1500f;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;
            int start = 0;
            float best = float.MaxValue;
            for (int i = 0; i < line.Count; i++)
            {
                float along = 0f;
                for (int k = 1; k <= i; k++) along += Vector3.Distance(line[k - 1], line[k]);
                if (Mathf.Abs(along - course.StartDistance) < best) { best = Mathf.Abs(along - course.StartDistance); start = i; }
            }
            int n = line.Count;
            Vector3 P(int i) => origin + line[(i % n + n) % n];
            var views = new (string name, Vector3 from, Vector3 at)[]
            {
                ("start", P(start - 10) + Vector3.up * 3f, P(start + 10) + Vector3.up),
                ("bend", P(start + n / 3 - 8) + Vector3.up * 3f, P(start + n / 3 + 6) + Vector3.up),
                ("far", P(start + 2 * n / 3 - 8) + Vector3.up * 3f, P(start + 2 * n / 3 + 6) + Vector3.up),
                ("air", origin + new Vector3(-260f, 260f, -420f), origin),
            };
            // Every view drawn until the editor has no shaders left to compile (new variants compile in the background
            // and would be counted otherwise), a minute at most.
            float until = Time.realtimeSinceStartup + 60f;
            int quiet = 0;
            while (quiet < 30 && Time.realtimeSinceStartup < until)
            {
                foreach (var (_, from, at) in views)
                {
                    go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    cam.Render();
                }
                quiet = UnityEditor.ShaderUtil.anythingCompiling ? 0 : quiet + 1;
                yield return null;
            }
            // Diagnosis (DRIFT_PERF_DIAG=1): the same views without the terrain's trees, then without shadows.
            foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) terrain.drawTreesAndFoliage = false;
            for (int k = 0; k < 10; k++) { foreach (var v in views) { go.transform.SetPositionAndRotation(v.from, Quaternion.LookRotation(v.at - v.from)); cam.Render(); } yield return null; }
            foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) terrain.drawTreesAndFoliage = true;
            string mode = Environment.GetEnvironmentVariable("DRIFT_PERF_DIAG") == "1" ? "trees,shadows,props" : "";
            Measure(course, cam, rt, pixel, views, "");
            if (mode.Length == 0) goto done;
            yield return null;
            foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) terrain.drawTreesAndFoliage = false;
            Measure(course, cam, rt, pixel, views, " no-trees");
            foreach (var terrain in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None)) terrain.drawTreesAndFoliage = true;
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList();
            var was = lights.Select(l => l.shadows).ToList();
            foreach (var l in lights) l.shadows = LightShadows.None;
            Measure(course, cam, rt, pixel, views, " no-shadows");
            for (int i = 0; i < lights.Count; i++) lights[i].shadows = was[i];
            var scene = SceneManager.GetSceneByName(course.Scene);
            var hidden = new List<Renderer>();
            foreach (var g in scene.GetRootGameObjects())
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                    if (r.enabled && PrefabUtilityIsModel(r)) { r.enabled = false; hidden.Add(r); }
            Measure(course, cam, rt, pixel, views, $" no-props({hidden.Count})");
            foreach (var r in hidden) r.enabled = true;
            done:
            cam.targetTexture = null;
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(pixel);
            Object.Destroy(go);
        }

        // A renderer of one of the placed models (spectators, stands, tents...): anything under a prefab instance.
        static bool PrefabUtilityIsModel(Renderer r) => UnityEditor.PrefabUtility.IsPartOfPrefabInstance(r.gameObject);

        static void Measure(DriftCourse course, Camera cam, RenderTexture rt, Texture2D pixel, (string name, Vector3 from, Vector3 at)[] views, string tag)
        {
            var go = cam.gameObject;
            float total = 0f;
            var timer = new System.Diagnostics.Stopwatch();
            foreach (var (name, from, at) in views)
            {
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                for (int k = 0; k < 3; k++) cam.Render();
                timer.Restart();
                for (int k = 0; k < 20; k++)
                {
                    cam.Render();
                    RenderTexture.active = rt;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                    RenderTexture.active = null;
                }
                float ms = (float)timer.Elapsed.TotalMilliseconds / 20f;
                total += ms;
                Debug.Log($"[DriftPerf] {course.Scene}{tag} {name}: {ms:0.00} ms");
            }
            Debug.Log($"[DriftPerf] {course.Scene}{tag} mean: {total / views.Length:0.00} ms");
        }

        static void Shot(string name)
        {
            var cam = Camera.main;
            if (cam) Render(cam, name);
        }

        static void Render(Camera cam, string name)
        {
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

        // This machine's player driven by a bot too.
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
            if (!condition()) Debug.LogWarning("[DriftMaps] gave up waiting");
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
