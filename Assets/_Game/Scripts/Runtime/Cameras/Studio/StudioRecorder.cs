using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace CarParty.Cameras.Studio
{
    /// <summary>Films the screen to an mp4 through ffmpeg, when ffmpeg is on this machine (CARPARTY_FFMPEG, TRAILER_FFMPEG, next to the
    /// game or on PATH): 30 frames a second of wall-clock time, read back from the GPU off the main thread's way, without sound.
    /// Beside each film a .json lists the moments in it (HighlightFeed) for Tools/trailer/cut_highlights.py.
    /// The auto recorder films every round on its own</summary>
    public class StudioRecorder : MonoBehaviour
    {
        public const int Fps = 30;
        const int MaxWidth = 1920, MaxHeight = 1080;
        const int MaxQueued = 45;
        const string AutoKey = "carparty.studio.autorec";

        public static StudioRecorder Instance { get; private set; }

        /// <summary>Where films and photos go: Videos/CarParty.</summary>
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "CarParty");

        static string ffmpeg;
        static bool looked;

        /// <summary>ffmpeg's path, or null when this machine has none.</summary>
        public static string Ffmpeg
        {
            get
            {
                if (looked) return ffmpeg;
                looked = true;
                foreach (string name in new[] { "CARPARTY_FFMPEG", "TRAILER_FFMPEG" })
                    if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } set && File.Exists(set)) return ffmpeg = set;
                string exe = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "ffmpeg.exe" : "ffmpeg";
                var places = new List<string> { Path.GetDirectoryName(Application.dataPath) ?? string.Empty };
                places.AddRange((Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator));
                foreach (string dir in places)
                {
                    try
                    {
                        string path = Path.Combine(dir.Trim('"'), exe);
                        if (File.Exists(path)) return ffmpeg = path;
                    }
                    catch (ArgumentException)
                    {
                    }
                }
                return null;
            }
        }

        public static bool Available => Ffmpeg != null;

        /// <summary>Every round filmed on its own (kept between sessions).</summary>
        public static bool AutoRecord
        {
            get => PlayerPrefs.GetInt(AutoKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(AutoKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public bool Recording => process != null;
        public float Seconds => Recording ? Time.unscaledTime - startedAt : 0f;
        public string LastFile { get; private set; }

        Process process;
        Thread writer;
        BlockingCollection<byte[]> frames;
        readonly ConcurrentBag<byte[]> spare = new();
        RenderTexture screen, scaled;
        int width, height, frameBytes, framesSent;
        float startedAt;
        bool autoStarted;
        string file;
        readonly List<HighlightFeed.Moment> moments = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<StudioRecorder>()) return;
            var go = new GameObject("StudioRecorder");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StudioRecorder>();
        }

        void OnEnable() => HighlightFeed.Raised += OnMoment;

        void OnDisable() => HighlightFeed.Raised -= OnMoment;

        void OnMoment(HighlightFeed.Moment moment)
        {
            if (Recording) moments.Add(moment);
        }

        void Update()
        {
            if (!AutoRecord || !Available) return;
            // the auto recorder: from a round's start to a moment after its end
            var gm = GameManager.Instance;
            var state = gm && gm.IsSpawned ? gm.State : GameState.Lobby;
            if (!Recording && state == GameState.Playing)
            {
                string mode = gm.Mode ? gm.Mode.GetType().Name.Replace("Mode", string.Empty) : "round";
                autoStarted = Begin($"round{gm.RoundNumber:00}_{mode}");
            }
            else if (Recording && autoStarted && state != GameState.Playing && state != GameState.RoundEnd)
                Stop();
            else if (Recording && autoStarted && state == GameState.RoundEnd && gm.StateTimeRemaining < 1f)
                Stop();
        }

        /// <summary>By hand: starts or stops a film.</summary>
        public void Toggle(string name = "studio")
        {
            if (Recording) Stop();
            else if (Begin(name)) autoStarted = false;
        }

        bool Begin(string name)
        {
            if (Recording || !Available) return false;
            width = Mathf.Min(Screen.width, MaxWidth);
            height = Mathf.RoundToInt(width * Screen.height / (float)Mathf.Max(1, Screen.width));
            if (height > MaxHeight)
            {
                height = MaxHeight;
                width = Mathf.RoundToInt(height * Screen.width / (float)Mathf.Max(1, Screen.height));
            }
            width &= ~1;
            height &= ~1;
            if (width < 16 || height < 16) return false;
            frameBytes = width * height * 4;

            Directory.CreateDirectory(Folder);
            file = Path.Combine(Folder, $"{DateTime.Now:yyyyMMdd_HHmmss}_{Sanitize(name)}.mp4");
            var info = new ProcessStartInfo
            {
                FileName = Ffmpeg,
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {Fps} -i - " +
                            "-vf vflip -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p -movflags +faststart " + Quote(file),
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            };
            try
            {
                process = Process.Start(info);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CarParty] film not started: " + e.Message);
                process = null;
                return false;
            }
            if (process == null) return false;

            frames = new BlockingCollection<byte[]>(MaxQueued);
            var stream = process.StandardInput.BaseStream;
            var queue = frames;
            writer = new Thread(() =>
            {
                try
                {
                    foreach (var frame in queue.GetConsumingEnumerable())
                    {
                        stream.Write(frame, 0, frame.Length);
                        spare.Add(frame);
                    }
                }
                catch (IOException)
                {
                    // ffmpeg went away: the rest is dropped
                }
                finally
                {
                    try { stream.Close(); } catch (IOException) { }
                }
            }) { IsBackground = true, Name = "StudioRecorder" };
            writer.Start();

            screen = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            scaled = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            framesSent = 0;
            startedAt = Time.unscaledTime;
            moments.Clear();
            LastFile = file;
            StartCoroutine(Capture());
            Debug.Log($"[CarParty] filming {width}x{height} to {file}");
            return true;
        }

        public void Stop()
        {
            if (!Recording) return;
            StopAllCoroutines();
            frames.CompleteAdding();
            var p = process;
            var w = writer;
            process = null;
            writer = null;
            autoStarted = false;
            WriteMoments();
            if (screen) screen.Release();
            if (scaled) scaled.Release();
            Destroy(screen);
            Destroy(scaled);
            // ffmpeg finishes the file on its own time
            new Thread(() =>
            {
                w?.Join(10000);
                try { p.WaitForExit(60000); } catch (InvalidOperationException) { }
                p.Dispose();
            }) { IsBackground = true }.Start();
            Debug.Log($"[CarParty] film done: {file}");
        }

        IEnumerator Capture()
        {
            var end = new WaitForEndOfFrame();
            while (Recording)
            {
                yield return end;
                // frames by the wall clock: a slow frame is repeated, a fast one skipped
                int due = Mathf.FloorToInt((Time.unscaledTime - startedAt) * Fps) + 1;
                int count = due - framesSent;
                if (count <= 0) continue;
                framesSent = due;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                // the grab comes upside down where the GPU's rows start at the top; the readback then reads it bottom up (vflip)
                if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(screen, scaled, new Vector2(1f, -1f), new Vector2(0f, 1f));
                else Graphics.Blit(screen, scaled);
                var queue = frames;
                AsyncGPUReadback.Request(scaled, 0, TextureFormat.RGBA32, request =>
                {
                    if (request.hasError || queue.IsAddingCompleted) return;
                    var data = request.GetData<byte>();
                    for (int i = 0; i < count; i++)
                    {
                        if (!spare.TryTake(out var bytes) || bytes.Length != frameBytes) bytes = new byte[frameBytes];
                        data.CopyTo(bytes);
                        // the encoder fell behind: drop rather than eat memory
                        if (!queue.TryAdd(bytes)) break;
                    }
                });
            }
        }

        void WriteMoments()
        {
            try
            {
                var json = new StringBuilder("{\n  \"fps\": ").Append(Fps).Append(",\n  \"moments\": [\n");
                for (int i = 0; i < moments.Count; i++)
                {
                    var m = moments[i];
                    float t = m.At - startedAt;
                    json.Append("    {\"t\": ").Append(t.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))
                        .Append(", \"kind\": \"").Append(m.Kind.ToString().ToLowerInvariant())
                        .Append("\", \"weight\": ").Append(m.Weight.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))
                        .Append(", \"player\": \"").Append(Escape(m.Player ? m.Player.DisplayName : string.Empty)).Append("\"}")
                        .Append(i < moments.Count - 1 ? ",\n" : "\n");
                }
                json.Append("  ]\n}\n");
                File.WriteAllText(Path.ChangeExtension(file, ".json"), json.ToString());
            }
            catch (IOException e)
            {
                Debug.LogWarning("[CarParty] moments not written: " + e.Message);
            }
        }

        /// <summary>A still of the screen in Pictures/CarParty; the path it goes to.</summary>
        public static string Photo()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "CarParty");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            ScreenCapture.CaptureScreenshot(path);
            return path;
        }

        void OnDestroy() => Stop();

        void OnApplicationQuit() => Stop();

        static string Sanitize(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        static string Quote(string path) => "\"" + path.Replace("\"", "") + "\"";

        static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
