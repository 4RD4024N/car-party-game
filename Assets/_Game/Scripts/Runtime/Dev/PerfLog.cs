using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CarParty.Core;
using CarParty.Players;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace CarParty.Dev
{
    /// <summary>Dev builds only (<c>-noperflog</c> disables): main-thread time per profiler marker, reported to persistentDataPath/PerfLogs every <see cref="WindowSeconds"/>. Times are inclusive.</summary>
    public class PerfLog : MonoBehaviour
    {
        const float WindowSeconds = 10f;
        const float SpikeMs = 33.3f;
        const int SpikesPerWindow = 10, SpikeTopMarkers = 25, StartupFrames = 10;
        const long BrokenNs = 5_000_000_000; // some job markers report nonsense; a frame can't hold 5 s of one marker
        // Markers that measure the profiler itself or only wrap the whole frame.
        static readonly HashSet<string> SkippedCategories = new() { "Profiler", "Overhead", "Internal" };

        class Marker
        {
            public string name, category;
            public ProfilerRecorder recorder;
            public long sum, max, frameValue;
            public int hits;
            public bool fresh = true;
        }

        readonly List<Marker> markers = new();
        readonly HashSet<string> known = new();
        readonly List<ProfilerRecorderHandle> handles = new();
        readonly List<Marker> hitThisFrame = new();
        readonly List<float> frameTimes = new();
        readonly FrameTiming[] timing = new FrameTiming[1];
        readonly Stopwatch clock = Stopwatch.StartNew(), overhead = new();
        ProfilerRecorder drawCalls, batches, setPass, triangles, gcAlloc, usedMemory;
        // what the memory is made of, so a slow climb names its kind (counts are cheap: the profiler keeps them anyway)
        static readonly (string label, string counter, bool bytes)[] MemoryKinds =
        {
            ("GC heap", "GC Used Memory", true), ("gfx", "Gfx Used Memory", true), ("textures", "Texture Memory", true),
            ("meshes", "Mesh Memory", true), ("objects", "Object Count", false), ("GameObjects", "Game Object Count", false),
            ("materials", "Material Count", false), ("meshes#", "Mesh Count", false), ("textures#", "Texture Count", false),
            ("audio#", "AudioClip Count", false),
        };
        // the maps whose memory was written down last: a new one is listed once, in its second window (loading is over)
        string listedMaps, seenMaps;
        readonly ProfilerRecorder[] memory = new ProfilerRecorder[MemoryKinds.Length];
        StreamWriter writer;
        double lastFrameStart, windowStart;
        float emaMs = 16f, previousFrameMs;
        int frames, spikes, timingFrames;
        double cpuMain, cpuRender, gpu, drawSum, batchSum, setPassSum, triSum, gcSum;

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-noperflog") >= 0) return;
            var go = new GameObject("PerfLog");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfLog>();
        }
#endif

        void Start()
        {
            string folder = Path.Combine(Application.persistentDataPath, "PerfLogs");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"perf_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
            writer = new StreamWriter(path, false, new UTF8Encoding(false));
            Debug.Log("[PerfLog] Writing to " + path);
            writer.WriteLine($"PerfLog {Application.productName} {Application.version}  Unity {Application.unityVersion}");
            writer.WriteLine($"{SystemInfo.processorType} ({SystemInfo.processorCount} threads) | {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} " +
                             $"{SystemInfo.graphicsMemorySize} MB | RAM {SystemInfo.systemMemorySize} MB");
            writer.WriteLine($"Screen {Screen.width}x{Screen.height} {Screen.fullScreenMode} | vSync {QualitySettings.vSyncCount} | " +
                             $"targetFrameRate {Application.targetFrameRate} | quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            writer.WriteLine("Marker times are main-thread, inclusive (parents contain children), in ms.");
            writer.Flush();

            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            usedMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            for (int i = 0; i < MemoryKinds.Length; i++)
                memory[i] = ProfilerRecorder.StartNew(ProfilerCategory.Memory, MemoryKinds[i].counter);
                UnityEngine.Profiling.Profiler.enabled = true;
            AddNewMarkers();

            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var first = loop.subSystemList[0];
            var systems = new List<PlayerLoopSystem>(first.subSystemList ?? Array.Empty<PlayerLoopSystem>());
            systems.Insert(0, new PlayerLoopSystem { type = typeof(PerfLog), updateDelegate = OnFrameStart });
            first.subSystemList = systems.ToArray();
            loop.subSystemList[0] = first;
            PlayerLoop.SetPlayerLoop(loop);
            lastFrameStart = windowStart = clock.Elapsed.TotalMilliseconds;
        }

        // script markers appear once their method has run, so rescan every window
        void AddNewMarkers()
        {
            handles.Clear();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                var desc = ProfilerRecorderHandle.GetDescription(handle);
                if (desc.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || (desc.Flags & MarkerFlags.Counter) != 0) continue;
                string category = desc.Category.Name;
                if (SkippedCategories.Contains(category) || !known.Add(desc.Name)) continue;
                markers.Add(new Marker
                {
                    name = ShortName(desc.Name),
                    category = category,
                    recorder = new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.Default
                        | ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread),
                });
            }
        }

        // "CarParty.Runtime.dll!CarParty.Cars::CarController.FixedUpdate() [Invoke]" -> "CarParty.Cars::CarController.FixedUpdate()"
        static string ShortName(string name)
        {
            int bang = name.IndexOf(".dll!", StringComparison.Ordinal);
            if (bang >= 0) name = name.Substring(bang + 5);
            return name.Replace(" [Invoke]", "");
        }

        // Recorders publish a frame one frame late: here they hold the frame before the one that just ended,
        // so its duration is the one measured on the previous call.
        void OnFrameStart()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            float frameMs = previousFrameMs;
            previousFrameMs = (float)(now - lastFrameStart);
            lastFrameStart = now;
            overhead.Start();
            bool counting = Time.frameCount > StartupFrames;

            hitThisFrame.Clear();
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                if (m.recorder.Count == 0) continue;
                long v = m.recorder.LastValue;
                if (v > BrokenNs)
                {
                    m.recorder.Dispose();
                    markers[i--] = markers[^1];
                    markers.RemoveAt(markers.Count - 1);
                    continue;
                }
                if (m.fresh || !counting)
                {
                    m.fresh = false; // the first sample can hold time from before the recorder was attached
                    continue;
                }
                if (v == 0 || v > (frameMs + 1f) * 1e6f) continue; // GC.Resize and the like sometimes report more than the frame took
                m.sum += v;
                m.hits++;
                if (v > m.max) m.max = v;
                m.frameValue = v;
                hitThisFrame.Add(m);
            }

            if (counting)
            {
                frames++;
                frameTimes.Add(frameMs);
                drawSum += drawCalls.LastValue;
                batchSum += batches.LastValue;
                setPassSum += setPass.LastValue;
                triSum += triangles.LastValue;
                gcSum += gcAlloc.LastValue;

                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
                {
                    cpuMain += timing[0].cpuMainThreadFrameTime;
                    cpuRender += timing[0].cpuRenderThreadFrameTime;
                    gpu += timing[0].gpuFrameTime;
                    timingFrames++;
                }

                if (frameMs > SpikeMs && frameMs > emaMs * 2f && spikes++ < SpikesPerWindow) WriteSpike(frameMs);
                emaMs = Mathf.Lerp(emaMs, frameMs, 0.05f);
            }

            if (now - windowStart >= WindowSeconds * 1000 && frames > 0) WriteWindow(now);
            overhead.Stop();
        }

        void WriteSpike(float frameMs)
        {
            hitThisFrame.Sort((a, b) => b.frameValue.CompareTo(a.frameValue));
            writer.WriteLine($"\n!! SPIKE {DateTime.Now:HH:mm:ss.fff} frame {Time.frameCount - 2}:{frameMs:F1} ms (recent avg {emaMs:F1})  " +
                             $"{Context()}  gc {gcAlloc.LastValue / 1024f:F1} KB");
            for (int i = 0; i < hitThisFrame.Count && i < SpikeTopMarkers; i++)
                writer.WriteLine($"   {hitThisFrame[i].frameValue * 1e-6,8:F2} ms  {hitThisFrame[i].category,-12} {hitThisFrame[i].name}");
            writer.Flush();
        }

        void WriteWindow(double now)
        {
            double seconds = (now - windowStart) / 1000;
            frameTimes.Sort();
            float sum = 0f;
            int over33 = 0;
            foreach (float t in frameTimes)
            {
                sum += t;
                if (t > SpikeMs) over33++;
            }
            float P(float p) => frameTimes[Mathf.Min(frames - 1, (int)(p * frames))];

            var sb = new StringBuilder();
            sb.AppendLine($"\n==== {DateTime.Now:HH:mm:ss}  {Context()}");
            sb.AppendLine($"FPS {frames / seconds:F0} | frame ms avg {sum / frames:F2}  p50 {P(.5f):F2}  p95 {P(.95f):F2}  p99 {P(.99f):F2}  " +
                          $"max {frameTimes[frames - 1]:F2} | >33ms: {over33}/{frames}");
            if (timingFrames > 0)
                sb.AppendLine($"CPU main {cpuMain / timingFrames:F2} ms | render thread {cpuRender / timingFrames:F2} ms | GPU {gpu / timingFrames:F2} ms");
            sb.AppendLine($"Draw calls {drawSum / frames:F0} | batches {batchSum / frames:F0} | SetPass {setPassSum / frames:F0} | " +
                          $"tris {triSum / frames / 1000:F0}K | GC alloc {gcSum / frames / 1024:F1} KB/frame | " +
                          $"used memory {usedMemory.LastValue / (1024 * 1024)} MB");
            sb.Append("Memory");
            for (int i = 0; i < MemoryKinds.Length; i++)
            {
                if (!memory[i].Valid) continue;
                long v = memory[i].LastValue;
                sb.Append(MemoryKinds[i].bytes ? $" | {MemoryKinds[i].label} {v / (1024 * 1024)} MB" : $" | {MemoryKinds[i].label} {v}");
            }
            sb.AppendLine();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            string maps = Maps();
            if (maps == seenMaps && maps != listedMaps)
            {
                listedMaps = maps;
                sb.Append(HeldAssets.Biggest(10));
            }
            seenMaps = maps;
#endif
            sb.AppendLine($"PerfLog overhead {overhead.Elapsed.TotalMilliseconds / frames:F3} ms/frame, {markers.Count} markers");
            sb.AppendLine($"{"avg ms",9} {"max ms",8} {"frames%",8}  {"category",-12} marker");

            markers.Sort((a, b) => b.sum.CompareTo(a.sum));
            foreach (var m in markers)
            {
                if (m.hits == 0) continue;
                double avg = m.sum * 1e-6 / frames, max = m.max * 1e-6;
                if (avg >= 0.005 || max >= 0.5)
                    sb.AppendLine($"{avg,9:F3} {max,8:F2} {100f * m.hits / frames,7:F0}%  {m.category,-12} {m.name}");
                m.sum = m.max = 0;
                m.hits = 0;
            }
            writer.Write(sb.ToString());
            writer.Flush();

            frameTimes.Clear();
            cpuMain = cpuRender = gpu = drawSum = batchSum = setPassSum = triSum = gcSum = 0;
            frames = timingFrames = spikes = 0;
            overhead.Reset();
            AddNewMarkers();
            windowStart = clock.Elapsed.TotalMilliseconds;
        }

        static string Context()
        {
            var gm = GameManager.Instance;
            string state = gm && gm.IsSpawned ? $"{gm.State} {(gm.Mode ? gm.Mode.GetType().Name : "-")}" : "offline";
            return $"scene {Scenes()} ({SceneManager.sceneCount} loaded) | {state} | players {NetworkPlayer.All.Count}";
        }

        // a map built in code has no scene of its own: its mode names it
        static string Maps()
        {
            var gm = GameManager.Instance;
            return Scenes() + (gm && gm.IsSpawned && gm.State != GameState.Lobby && gm.Mode ? gm.Mode.GetType().Name : "");
        }

        static string Scenes()
        {
            // every loaded scene, so a map loaded beside the playground is named
            var names = new StringBuilder(SceneManager.GetActiveScene().name);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != SceneManager.GetActiveScene() && scene.isLoaded) names.Append('+').Append(scene.name);
            }
            return names.ToString();
        }

        void OnDestroy()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            var first = loop.subSystemList[0];
            if (first.subSystemList != null)
            {
                first.subSystemList = Array.FindAll(first.subSystemList, s => s.type != typeof(PerfLog));
                loop.subSystemList[0] = first;
                PlayerLoop.SetPlayerLoop(loop);
            }
            foreach (var m in markers) m.recorder.Dispose();
            drawCalls.Dispose();
            batches.Dispose();
            setPass.Dispose();
            triangles.Dispose();
            gcAlloc.Dispose();
            usedMemory.Dispose();
            foreach (var r in memory) r.Dispose();
            writer?.Dispose();
        }
    }
}
