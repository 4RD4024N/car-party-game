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
    /// game or on PATH): 30 frames a second of wall-clock time, read back from the GPU off the main thread's way, the game's
    /// sound (FilmSound) put in when the film ends.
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
                // macOS: an app opened from the Dock or the Hub does not get the shell's PATH
                if (Application.platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer)
                    places.AddRange(new[] { "/opt/homebrew/bin", "/usr/local/bin" });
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
        Thread writer, finisher;
        FilmSound sound;
        FilmSoundTap tap;
        BlockingCollection<byte[]> frames;
        readonly ConcurrentBag<byte[]> spare = new();
        RenderTexture screen, scaled;
        int width, height, frameBytes, framesSent;
        float startedAt, momentsFrom;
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
            if (Recording) Listen();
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

        // the ear can change with the map's camera: the tap goes with it
        void Listen()
        {
            if (!tap || !tap.TryGetComponent(out AudioListener ear) || !ear.isActiveAndEnabled)
            {
                AudioListener now = null;
                foreach (var l in FindObjectsByType<AudioListener>())
                    if (l.isActiveAndEnabled) { now = l; break; }
                if (now)
                {
                    StopListening();
                    tap = now.gameObject.AddComponent<FilmSoundTap>();
                    tap.Sound = sound;
                }
            }
            sound.KeepUp(Seconds);
        }

        void StopListening()
        {
            if (!tap) return;
            tap.Sound = null;
            Destroy(tap);
            tap = null;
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
            momentsFrom = FilmClock.Now;
            sound = new FilmSound(Path.ChangeExtension(file, ".wav"), AudioSettings.outputSampleRate);
            Listen();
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
            var heard = sound;
            string film = file;
            StopListening();
            heard.End();
            sound = null;
            process = null;
            writer = null;
            autoStarted = false;
            WriteMoments();
            if (screen) screen.Release();
            if (scaled) scaled.Release();
            Destroy(screen);
            Destroy(scaled);
            // ffmpeg finishes the file on its own time
            finisher = new Thread(() =>
            {
                w?.Join(10000);
                bool whole = false;
                try { whole = p.WaitForExit(60000) && p.ExitCode == 0; } catch (InvalidOperationException) { }
                p.Dispose();
                if (heard.Finish(10000) && whole) AddSound(film, heard.Path);
            }) { IsBackground = true };
            finisher.Start();
            Debug.Log($"[CarParty] film done: {file}");
        }

        // the picture as it is, the sound beside it; on any trouble the silent film and the wav both stay
        static void AddSound(string film, string wav)
        {
            string draft = film + ".part";
            try
            {
                using (var p = Process.Start(new ProcessStartInfo { FileName = ffmpeg, Arguments = SoundArguments(film, wav, draft), UseShellExecute = false, CreateNoWindow = true }))
                {
                    if (p == null) return;
                    if (!p.WaitForExit(120000))
                    {
                        p.Kill();
                        return;
                    }
                    if (p.ExitCode != 0) return;
                }
                // replaced in one step: never a moment with neither
                File.Replace(draft, film, null);
                File.Delete(wav);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CarParty] film left without sound: " + e.Message);
            }
        }

        /// <summary>The film's own length decides: sound is filled up with silence or cut to it.</summary>
        public static string SoundArguments(string film, string wav, string target) =>
            $"-nostdin -y -loglevel error -i {Quote(film)} -i {Quote(wav)} -map 0:v -map 1:a -c:v copy -af apad -c:a aac -b:a 192k -ac 2 " +
            $"-shortest -movflags +faststart -f mp4 {Quote(target)}";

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
                    float t = m.At - momentsFrom;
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

        void OnApplicationQuit()
        {
            Stop();
            // the last film gets its sound before the threads go
            finisher?.Join(15000);
        }

        static string Sanitize(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        static string Quote(string path) => "\"" + path.Replace("\"", "") + "\"";

        static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
