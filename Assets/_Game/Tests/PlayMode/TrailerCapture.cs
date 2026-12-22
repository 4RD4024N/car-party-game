#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace CarParty.Tests
{
    /// <summary>
    /// Not a check: films trailer footage, eight bots in turn with a camera rig of its own, one ffmpeg clip per shot in Recordings/Trailer/raw.
    /// Run alone with a GPU: -testFilter CarParty.Tests.TrailerCapture. Env: TRAILER_FFMPEG, TRAILER_SEGMENTS (comma list).
    /// </summary>
    [Explicit, Category("Trailer")]
    public partial class TrailerCapture
    {
        const int Fps = 60;
        // TRAILER_VERTICAL=1 films 9:16 for reels
        static readonly bool Vertical = Environment.GetEnvironmentVariable("TRAILER_VERTICAL") == "1";
        public static bool VerticalFrame => Vertical;
        // TRAILER_DRAFT=1: small frames, to look a take over quickly
        static readonly int Shrink = Environment.GetEnvironmentVariable("TRAILER_DRAFT") == "1" ? 4 : 1;
        static readonly int RenderWidth = (Vertical ? 1440 : 2560) / Shrink, RenderHeight = (Vertical ? 2560 : 1440) / Shrink;
        static readonly int OutWidth = Vertical ? 1080 : 1920, OutHeight = Vertical ? 1920 : 1080;

        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("TRAILER_OUT") is { Length: > 0 } o ? o : "Recordings/Trailer/raw");
        static string Ffmpeg => Environment.GetEnvironmentVariable("TRAILER_FFMPEG") is { Length: > 0 } f ? f : "ffmpeg";

        GameManager gm;
        TrailerRig rig;
        RenderTexture target;
        Texture2D readback;
        byte[] frameBytes;
        string segment;
        int shotIndex;

        static readonly int[] Showroom = { 10, 13, 14, 11, 1, 8, 15, 12, 3, 5, 0, 2, 6, 7, 4 };
        int showroomOffset;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator Record()
        {
            Directory.CreateDirectory(Folder);
            // a game error mid-take should cost that take, not the rest of the shoot
            LogAssert.ignoreFailingMessages = true;
            var wanted = (Environment.GetEnvironmentVariable("TRAILER_SEGMENTS") ?? string.Empty)
                .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool Want(string name) => wanted.Count == 0 || wanted.Contains(name);

            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            ShowTheGamesLook();
            int cars = wanted.Count == 1 && (wanted.Contains("talk") || wanted.Contains("hunt")) ? 3 : 8;
            SessionManager.Instance.StartSolo(cars - 1);
            yield return Wait(() => NetworkPlayer.All.Count == cars && GameManager.Instance && GameManager.Instance.IsSpawned, 20f);
            gm = GameManager.Instance;
            MakeLocalABot();
            var rules = gm.Rules;
            rules.BotLevel = (byte)MatchRules.BotDifficulty.Hard;
            rules.Points = MatchRules.MaxPoints;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);

            target = new RenderTexture(RenderWidth, RenderHeight, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            target.Create();
            readback = new Texture2D(RenderWidth, RenderHeight, TextureFormat.RGB24, false);
            frameBytes = new byte[RenderWidth * RenderHeight * 3];
            var cam = Camera.main;
            Assert.IsNotNull(cam, "the game's camera");
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 2500f);
            rig = cam.gameObject.AddComponent<TrailerRig>();
            Time.captureFramerate = Fps;

            try
            {
                foreach (var seg in Segments())
                {
                    // a sketch of its own, not trailer footage: only when asked for
                    if (!Want(seg.name) || seg.name is "talk" or "hunt" && wanted.Count == 0) continue;
                    segment = seg.name;
                    shotIndex = 0;
                    Debug.Log($"[Trailer] segment {seg.name}");
                    yield return seg.film();
                    rig.Clear();
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                SceneManager.sceneLoaded -= ApplyLookOnLoad;
                if (rig) Object.Destroy(rig);
                target.Release();
                Object.Destroy(readback);
            }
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

        IEnumerable<(string name, Func<IEnumerator> film)> Segments()
        {
            yield return ("showroom", Showroom_);
            yield return ("talk", Talk);
            yield return ("hunt", Hunt);
            yield return ("race", () => Race(2));
            yield return ("drift", Drift);
            yield return ("sumo", () => Mode<SumoMode>(2f,
                S(Style.Crane, 6), S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Lead, 3, slow: 2), S(Style.Top, 5)));
            yield return ("football", () => Mode<FootballMode>(2f,
                S(Style.Crane, 6, focus: Ball), S(Style.Chase, 5), S(Style.Orbit, 6, focus: Ball), S(Style.Lead, 4, slow: 2)));
            yield return ("bomb", () => Mode<BombMode>(1f,
                S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Crane, 6), S(Style.Lead, 4), S(Style.Crane, 14)));
            yield return ("combat", () => Mode<CombatRaceMode>(4f,
                S(Style.Chase, 6), S(Style.Lead, 5), S(Style.FlyBy, 5), S(Style.Wheel, 4), S(Style.Chase, 6), S(Style.Lead, 4, slow: 2), S(Style.Rear, 5)));
            yield return ("derby", () => Mode<DerbyMode>(1f,
                S(Style.Crane, 6), S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Lead, 3, slow: 2), S(Style.Chase, 5), S(Style.Crane, 8), S(Style.Rear, 5), S(Style.Side, 5)));
            yield return ("tron", () => Mode<TronMode>(6f,
                S(Style.Top, 6), S(Style.Chase, 5), S(Style.Crane, 6), S(Style.Lead, 4)));
            yield return ("paint", () => Mode<PaintMode>(25f,
                S(Style.Top, 6), S(Style.Chase, 5), S(Style.Crane, 7)));
            yield return ("redlight", () => Mode<RedLightMode>(1f,
                S(Style.Lead, 6), S(Style.Crane, 7), S(Style.Chase, 5), S(Style.Lead, 6)));
            yield return ("spleef", () => Mode<SpleefMode>(30f,
                S(Style.Crane, 7), S(Style.Chase, 5), S(Style.Top, 6)));
            yield return ("numberfloor", () => Mode<NumberFloorMode>(3f,
                S(Style.Crane, 12), S(Style.Chase, 6), S(Style.Crane, 10)));
            yield return ("labyrinth", () => Mode<LabyrinthMode>(3f, S(Style.Game, 7), S(Style.Chase, 6)));
            yield return ("kingcar", () => Mode<KingCarMode>(2f, S(Style.Crane, 6), S(Style.Chase, 6), S(Style.Orbit, 5)));
            yield return ("ctf", () => Mode<CaptureTheFlagMode>(3f, S(Style.Crane, 6), S(Style.Chase, 6), S(Style.Lead, 4)));
            yield return ("mines", () => Mode<MineRaceMode>(2f, S(Style.Lead, 6), S(Style.Chase, 5), S(Style.Crane, 7)));
            yield return ("stunt", () => Mode<StuntRaceMode>(3f,
                S(Style.Chase, 7), S(Style.Wheel, 4), S(Style.FlyBy, 5), S(Style.Lead, 5), S(Style.Chase, 7), S(Style.Crane, 6), S(Style.Side, 6)));
            yield return ("traffic", () => Mode<TrafficHuntMode>(17f, S(Style.Crane, 6), S(Style.Chase, 6), S(Style.Lead, 5)));
            yield return ("dyno", () => Mode<DynoMode>(4f, S(Style.Game, 8), S(Style.Game, 6)));
            yield return ("parking", () => Mode<ParkingMode>(3f, S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Orbit, 5)));
            yield return ("hill", () => Mode<KingOfTheHillMode>(3f, S(Style.Crane, 6), S(Style.Chase, 5)));
            yield return ("cops", () => Mode<CopsAndRobbersMode>(3f,
                S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Crane, 6), S(Style.FlyBy, 5), S(Style.Chase, 6), S(Style.Rear, 6), S(Style.Side, 5)));
            yield return ("nighthunt", () => Mode<NightHuntMode>(14f, S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Crane, 6)));
            yield return ("mutators", Mutators);
        }

        static Shot S(Style style, float seconds, int slow = 1, Func<GameManager, Vector3?> focus = null) =>
            new() { style = Plain ? Simpler(style) : style, seconds = seconds, slow = slow, focus = focus };

        // TRAILER_PLAIN=1: no circling, rising or swooping lens; trackers, the game's camera and tripods only
        static readonly bool Plain = Environment.GetEnvironmentVariable("TRAILER_PLAIN") == "1";

        static Style Simpler(Style style) => style switch
        {
            Style.Orbit or Style.FlyBy => Style.Tripod,
            Style.Crane or Style.Top => Style.Wide,
            Style.Lead => Style.Game,
            Style.Wheel => Style.Side,
            _ => style,
        };

        IEnumerator Mode<T>(float lead, params Shot[] shots) where T : GameMode
        {
            yield return StartMatch<T>();
            if (gm.State != GameState.Playing) yield break;
            yield return PlayFor(lead);
            foreach (var shot in shots) yield return Film(shot);
            yield return EndMatch();
        }

        IEnumerator Race(int rounds)
        {
            for (int round = 0; round <= rounds; round++)
            {
                if (round == 0) yield return StartMatch<RaceMode>(waitForPlay: false);
                else yield return NextRound();
                string map = gm.Mode ? gm.Mode.MapKey : "";
                Debug.Log($"[Trailer] race on {map}");
                yield return Wait(() => gm.State == GameState.Countdown && gm.StateTimeRemaining < gm.CountdownSeconds + 0.6f, 30f);
                yield return Film(S(Style.Grid, 7));
                yield return PlayFor(6f);
                yield return Film(S(Style.Chase, 6));
                yield return Film(S(Style.Lead, 5));
                yield return Film(S(Style.FlyBy, 5));
                yield return Film(S(Style.Wheel, 4));
                yield return Film(S(Style.Crane, 6));
                yield return Film(S(Style.Chase, 6));
                yield return Film(S(Style.FlyBy, 5));
            }
            yield return Film(S(Style.Side, 6));
            yield return Film(S(Style.Rear, 5));
            yield return EndMatch();
        }

        IEnumerator Drift()
        {
            var filmed = new HashSet<bool>();
            for (int attempt = 0; attempt < 6 && filmed.Count < 2; attempt++)
            {
                yield return StartMatch<DriftMode>();
                if (gm.State != GameState.Playing) yield break;
                bool night = PortDaylight.Night;
                if (filmed.Add(night))
                {
                    Debug.Log($"[Trailer] drift port {(night ? "night" : "day")}");
                    yield return PlayFor(3f);
                    yield return Film(S(Style.Chase, 6));
                    yield return Film(S(Style.Wheel, 5));
                    yield return Film(S(Style.FlyBy, 5));
                    yield return Film(S(Style.Orbit, 6));
                    yield return Film(S(Style.Lead, 5));
                    yield return Film(S(Style.Crane, 6));
                    yield return Film(S(Style.Chase, 5, slow: 2));
                    yield return Film(S(Style.Side, 6));
                }
                yield return EndMatch();
            }
        }

        IEnumerator Mutators()
        {
            var rules = gm.Rules;
            rules.Mutators = (byte)MatchRules.MutatorChance.Always;
            gm.SetRules(rules);
            foreach (var start in new Func<IEnumerator>[] { () => StartMatch<SumoMode>(), () => StartMatch<DerbyMode>(), () => StartMatch<FootballMode>() })
            {
                yield return start();
                if (gm.State != GameState.Playing) continue;
                yield return PlayFor(2f);
                yield return Film(S(Style.Crane, 6));
                yield return Film(S(Style.Chase, 5));
                yield return EndMatch();
            }
            rules = gm.Rules;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);
        }

        IEnumerator Showroom_()
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 30f);
            yield return PlayFor(1f);
            var players = NetworkPlayer.All.OrderBy(p => p.Slot).ToList();
            var models = Showroom.Where(m => m != 9).ToList();
            var start = gm.GetSpawnPose(0);
            for (int batch = 0; batch * players.Count < models.Count; batch++)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    int model = models[(batch * players.Count + i) % models.Count];
                    SetCarModel(players[i], model);
                }
                yield return PlayFor(0.3f);
                Vector3 right = start.rotation * Vector3.right, forward = start.rotation * Vector3.forward;
                for (int i = 0; i < players.Count; i++)
                    players[i].Teleport(start.position + right * ((i - (players.Count - 1) * 0.5f) * 8.5f) + Vector3.up * 0.3f,
                        Quaternion.LookRotation(forward), freshStart: true);
                yield return PlayFor(1.2f);
                var row = players.Select(p => p.transform).ToList();
                yield return Film(new Shot { style = Style.Dolly, seconds = 8, row = row });
                yield return Film(new Shot { style = Style.Orbit, seconds = 5, hero = players[0], row = row });
                yield return Film(new Shot { style = Style.Orbit, seconds = 5, hero = players[players.Count / 2], row = row });
            }
            yield return Film(S(Style.Crane, 8));
            showroomOffset = 0;
        }

        IEnumerator StartMatch<T>(bool waitForPlay = true) where T : GameMode
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            if (index < 0)
            {
                Debug.LogWarning($"[Trailer] no {typeof(T).Name} in the Playground");
                yield break;
            }
            var players = NetworkPlayer.All.OrderBy(p => p.Slot).ToList();
            for (int i = 0; i < players.Count; i++) SetCarModel(players[i], Showroom[(i + showroomOffset) % Showroom.Length]);
            showroomOffset += 3;
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State is GameState.Countdown or GameState.Playing, 60f);
            if (waitForPlay) yield return Wait(() => gm.State == GameState.Playing, 30f);
            Debug.Log($"[Trailer] {typeof(T).Name} on {(gm.Mode ? gm.Mode.MapKey : "?")}, twist {gm.Mutator}");
        }

        IEnumerator NextRound()
        {
            // a race ends when someone finishes: hurry it along
            gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            yield return StartMatch<RaceMode>(waitForPlay: false);
        }

        IEnumerator EndMatch()
        {
            gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby, 30f);
        }

        IEnumerator PlayFor(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[Trailer] gave up waiting");
        }

        static Vector3? Ball(GameManager gm)
        {
            if (gm.Mode is not FootballMode football) return null;
            var field = typeof(FootballMode).GetField("ball", BindingFlags.Instance | BindingFlags.NonPublic);
            return field?.GetValue(football) is Rigidbody body && body ? body.position : null;
        }

        const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // sky, sun, fog and post-processing stay off in batch mode; the trailer wants the real look
        static void ShowTheGamesLook()
        {
            typeof(PartyAtmosphere).GetMethod("EnsureInstance", Statics)?.Invoke(null, null);
            ApplyLook();
            SceneManager.sceneLoaded -= ApplyLookOnLoad;
            SceneManager.sceneLoaded += ApplyLookOnLoad;
            var instance = typeof(ModeGrading).GetField("instance", Statics);
            if (instance != null && !(instance.GetValue(null) as ModeGrading))
            {
                var go = new GameObject("ModeGrading") { hideFlags = HideFlags.DontSave };
                Object.DontDestroyOnLoad(go);
                instance.SetValue(null, go.AddComponent<ModeGrading>());
            }
        }

        // horizon, grass, air, sun and reflections of the map (MapLook.Bootstrap, which batch mode skips)
        static void ShowTheMapsLook()
        {
            var type = typeof(MapLook);
            var instance = type.GetField("instance", Statics);
            if (instance == null || instance.GetValue(null) as Component) return;
            var go = new GameObject("MapLook");
            Object.DontDestroyOnLoad(go);
            instance.SetValue(null, go.AddComponent(type));
            foreach (string part in new[] { "MapGrass", "MapAir", "MapSun" })
                if (type.Assembly.GetType("CarParty.Fx." + part) is { } add) go.AddComponent(add);
        }

        static void ApplyLookOnLoad(Scene scene, LoadSceneMode mode) => ApplyLook();

        static void ApplyLook()
        {
            foreach (string step in new[] { "EnsureSkyMaterial", "ApplyPipelineShadowSettings", "EnsurePostProcessingVolume", "PolishSceneVisuals" })
                typeof(PartyAtmosphere).GetMethod(step, Statics)?.Invoke(null, null);
            if (PartyAtmosphere.SkyMaterial) RenderSettings.skybox = PartyAtmosphere.SkyMaterial;
            PartyAtmosphere.Relight();
            if (Camera.main) Camera.main.clearFlags = CameraClearFlags.Skybox;
            if (Camera.main) typeof(PartyAtmosphere).GetMethod("EnableCameraPostProcessing", Statics)?.Invoke(null, new object[] { Camera.main });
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

        static void SetCarModel(NetworkPlayer player, int model)
        {
            var field = typeof(NetworkPlayer).GetField("carModel", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(player) is NetworkVariable<byte> value) value.Value = (byte)model;
        }

        IEnumerator Film(Shot shot)
        {
            if (shot.style != Style.Grid && shot.style != Style.Dolly && gm.State != GameState.Lobby)
                yield return Wait(() => gm.State == GameState.Playing, 30f);
            string name = $"{segment}_{shotIndex++:00}_{shot.style.ToString().ToLowerInvariant()}{(shot.slow > 1 ? "_slow" : "")}";
            string file = Path.Combine(Folder, name + ".mp4");
            shot.hero ??= PickHero(shot.style);

            int frames = Mathf.RoundToInt(shot.seconds * Fps);
            Time.captureFramerate = Fps * shot.slow;
            var process = StartEncoder(file);
            var stream = process.StandardInput.BaseStream;
            var cam = Camera.main;
            int written = 0;
            // the mix, frame-locked to captureFramerate; a slowed shot would come out short, so it stays silent
            bool withSound = shot.slow == 1 && AudioRenderer.Start();
            int channels = Channels(AudioSettings.speakerMode);
            var sound = new List<float>();
            rig.Pushes = 0;
            // filmed from the rig's LateUpdate: WaitForEndOfFrame never comes in batch mode
            rig.Capture = () =>
            {
                if (written >= frames) return;
                if (withSound)
                {
                    int count = AudioRenderer.GetSampleCountForCaptureFrame();
                    using var buffer = new Unity.Collections.NativeArray<float>(count * channels, Unity.Collections.Allocator.Temp);
                    AudioRenderer.Render(buffer);
                    sound.AddRange(buffer);
                }
                var previous = RenderTexture.active;
                cam.targetTexture = target;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, RenderWidth, RenderHeight), 0, 0, false);
                RenderTexture.active = previous;
                readback.GetRawTextureData<byte>().CopyTo(frameBytes);
                stream.Write(frameBytes, 0, frameBytes.Length);
                written++;
            };
            rig.Begin(shot, gm);
            try
            {
                float giveUp = Time.realtimeSinceStartup + 600f;
                while (written < frames && rig.Capture != null && Time.realtimeSinceStartup < giveUp) yield return null;
            }
            finally
            {
                rig.Capture = null;
                if (withSound) AudioRenderer.Stop();
                stream.Close();
                process.WaitForExit(60000);
                Time.captureFramerate = Fps;
                rig.Clear();
            }
            if (withSound) WriteWav(Path.ChangeExtension(file, ".wav"), sound, channels, AudioSettings.outputSampleRate);
            float peak = sound.Count > 0 ? sound.Max(Mathf.Abs) : 0f;
            Debug.Log($"[Trailer] {name}: sound {(withSound ? $"{sound.Count / Mathf.Max(1, channels)} samples, peak {peak:0.000}" : "off")}, lens pushed out of cars {rig.Pushes}x");
            string mapKey = gm.Mode && gm.State != GameState.Lobby ? gm.Mode.MapKey : "lobby";
            File.AppendAllText(Path.Combine(Folder, "shots.jsonl"),
                $"{{\"file\":\"{name}.mp4\",\"segment\":\"{segment}\",\"style\":\"{shot.style}\",\"seconds\":{shot.seconds:0.##},\"slow\":{shot.slow}," +
                $"\"map\":\"{mapKey}\",\"twist\":\"{gm.Mutator}\",\"night\":{(PortDaylight.Night ? "true" : "false")}," +
                $"\"hero\":\"{(shot.hero ? shot.hero.DisplayName : "")}\"}}\n");
            Debug.Log($"[Trailer] filmed {name} ({frames} frames), game time {Time.time:0.0}, server time {NetworkManager.Singleton.ServerTime.Time:0.0}, real {Time.realtimeSinceStartup:0.0}");
        }

        static int Channels(AudioSpeakerMode mode) => mode switch
        {
            AudioSpeakerMode.Mono => 1,
            AudioSpeakerMode.Quad => 4,
            AudioSpeakerMode.Surround => 5,
            AudioSpeakerMode.Mode5point1 => 6,
            AudioSpeakerMode.Mode7point1 => 8,
            _ => 2,
        };

        static void WriteWav(string path, List<float> samples, int channels, int rate)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = samples.Count * 4;
            w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)3); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 4); w.Write((short)(channels * 4)); w.Write((short)32);
            w.Write("data".ToCharArray()); w.Write(bytes);
            foreach (float s in samples) w.Write(s);
        }

        static Process StartEncoder(string file)
        {
            var info = new ProcessStartInfo
            {
                FileName = Ffmpeg,
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {RenderWidth}x{RenderHeight} -r {Fps} -i - " +
                            $"-vf \"vflip,scale={OutWidth}:{OutHeight}:flags=lanczos\" -c:v libx264 -preset fast -crf 15 -pix_fmt yuv420p \"{file}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            };
            return Process.Start(info);
        }

        static NetworkPlayer PickHero(Style style)
        {
            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld).ToList();
            if (cars.Count == 0) return NetworkPlayer.All.FirstOrDefault();
            float Score(NetworkPlayer p)
            {
                float speed = p.Car ? p.Car.Velocity.magnitude : 0f;
                int near = cars.Count(o => o != p && Vector3.Distance(o.transform.position, p.transform.position) < 14f);
                return speed * (style is Style.Lead or Style.Chase or Style.Wheel or Style.FlyBy or Style.Side or Style.Rear or Style.Tripod ? 0.6f : 0.25f) + near * 4f + Random.value * 3f;
            }
            return cars.OrderByDescending(Score).First();
        }

        public enum Style { Chase, Lead, Orbit, Crane, FlyBy, Wheel, Top, Grid, Dolly, Game, Side, Rear, Tripod, Wide, Placed }

        public class Shot
        {
            public Style style;
            public float seconds;
            public int slow = 1;
            public NetworkPlayer hero;
            public Func<GameManager, Vector3?> focus;
            public List<Transform> row;
            /// <summary>Style.Placed: the lens, what it looks at and its vertical fov, by the shot's seconds.</summary>
            public Func<float, (Vector3 pos, Vector3 look, float fov)> place;
        }
    }

    /// <summary>The trailer's camera: after the game's own (it overrides the chase camera's pose every frame).</summary>
    [DefaultExecutionOrder(32000)]
    public class TrailerRig : MonoBehaviour
    {
        Camera lens;
        TrailerCapture.Shot shot;
        GameManager gm;
        float t;
        bool first;
        Vector3 pos, posVelocity, heading, up, center, centerVelocity, anchor;
        float angle0, side;
        NetworkPlayer hero;

        void Awake() => lens = GetComponent<Camera>();

        public void Begin(TrailerCapture.Shot value, GameManager manager)
        {
            shot = value;
            gm = manager;
            hero = shot.hero;
            t = 0f;
            first = true;
            side = Random.value < 0.5f ? -1f : 1f;
            angle0 = Random.Range(0f, 360f);
        }

        public void Clear() => shot = null;

        public Action Capture;

        void LateUpdate()
        {
            Pose();
            try { Capture?.Invoke(); }
            catch (Exception e)
            {
                Debug.LogWarning("[Trailer] frame lost: " + e.Message);
                Capture = null;
            }
        }

        void Pose()
        {
            if (shot == null || shot.style == TrailerCapture.Style.Game) return;
            if (shot.style == TrailerCapture.Style.Placed)
            {
                var (at, target, tall) = shot.place(t);
                transform.SetPositionAndRotation(at, Quaternion.LookRotation(target - at));
                lens.fieldOfView = tall;
                lens.nearClipPlane = 0.15f;
                CameraDirector.Set(at, transform.rotation, tall);
                t += Time.deltaTime;
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!hero || !hero.IsInWorld)
            {
                var next = NetworkPlayer.All.Where(p => p && p.IsInWorld)
                    .OrderBy(p => hero ? Vector3.Distance(p.transform.position, hero.transform.position) : 0f).FirstOrDefault();
                if (next) { hero = next; first = true; }
            }
            if (!hero) return;
            Transform car = hero.transform;
            Vector3 velocity = hero.Car ? hero.Car.Velocity : Vector3.zero;
            Vector3 wantHeading = velocity.magnitude > 3f ? velocity.normalized : car.forward;
            Vector3 wantUp = car.up.y > 0.2f ? Vector3.Lerp(Vector3.up, car.up, 0.5f).normalized : car.up;
            if (shot.style is TrailerCapture.Style.Chase or TrailerCapture.Style.Lead or TrailerCapture.Style.Orbit or TrailerCapture.Style.Crane or TrailerCapture.Style.Side)
                wantUp = car.up.y > 0.6f ? Vector3.up : car.up;
            if (first)
            {
                heading = wantHeading;
                up = wantUp;
            }
            heading = Vector3.Slerp(heading, wantHeading, 1f - Mathf.Exp(-dt * 4f)).normalized;
            up = Vector3.Slerp(up, wantUp, 1f - Mathf.Exp(-dt * 3f)).normalized;
            Vector3 right = Vector3.Cross(up, heading).normalized;

            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld).Select(p => p.transform.position).ToList();
            Vector3 focusPoint = shot.focus?.Invoke(gm) ?? Centroid(cars, car.position);
            float spread = cars.Count > 0 ? cars.Max(c => Vector3.Distance(c, focusPoint)) : 10f;
            spread = Mathf.Clamp(spread, 8f, 60f);
            if (first) center = focusPoint;
            center = Vector3.SmoothDamp(center, focusPoint, ref centerVelocity, 0.6f, Mathf.Infinity, dt);

            Vector3 want;
            Vector3 look;
            float fov = 55f;
            float u = Mathf.Clamp01(t / Mathf.Max(0.1f, shot.seconds));
            switch (shot.style)
            {
                case TrailerCapture.Style.Chase:
                    want = car.position - heading * 6.8f + up * 1.9f + right * 0.6f * side;
                    look = car.position + heading * 5f + up * 0.9f;
                    fov = 58f + Mathf.Clamp(velocity.magnitude - 15f, 0f, 30f) * 0.25f;
                    pos = first ? want : Vector3.SmoothDamp(pos, want, ref posVelocity, 0.09f, Mathf.Infinity, dt);
                    break;
                case TrailerCapture.Style.Lead:
                    want = car.position + heading * (8.5f + velocity.magnitude * 0.05f) + up * 1.2f + right * 2.2f * side;
                    look = car.position + up * 0.7f;
                    fov = 44f;
                    pos = first ? want : Vector3.SmoothDamp(pos, want, ref posVelocity, 0.12f, Mathf.Infinity, dt);
                    break;
                case TrailerCapture.Style.Orbit:
                {
                    if (first) center = car.position;
                    center = Vector3.SmoothDamp(center, car.position, ref centerVelocity, 0.15f, Mathf.Infinity, dt);
                    float a = (angle0 + 24f * t * side) * Mathf.Deg2Rad;
                    Vector3 around = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    want = center + around * (shot.row != null ? 6f : 7.5f) + Vector3.up * (1.6f + 0.8f * Mathf.Sin(u * Mathf.PI));
                    look = center + Vector3.up * 0.6f;
                    fov = 50f;
                    pos = want;
                    break;
                }
                case TrailerCapture.Style.Crane:
                {
                    float r = spread * 1.15f + 12f;
                    float a = (angle0 + 10f * t * side) * Mathf.Deg2Rad;
                    float e = u * u * (3f - 2f * u);
                    Vector3 around = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    want = center + around * Mathf.Lerp(r * 1.05f, r * 0.85f, e) + Vector3.up * Mathf.Lerp(4f, r * 0.75f, e);
                    look = center + Vector3.up * 1f;
                    fov = 52f;
                    pos = want;
                    break;
                }
                case TrailerCapture.Style.FlyBy:
                    if (first) anchor = FlyByAnchor(car.position, heading, right, velocity.magnitude);
                    pos = anchor;
                    look = car.position + up * 0.6f;
                    fov = Mathf.Lerp(38f, 60f, Mathf.Clamp01(1f - Vector3.Distance(anchor, car.position) / 60f));
                    break;
                case TrailerCapture.Style.Wheel:
                    pos = car.TransformPoint(new Vector3(2.1f * side, 0.45f, -0.6f));
                    look = car.TransformPoint(new Vector3(0f, 0.3f, 9f));
                    up = car.up;
                    fov = 62f;
                    break;
                case TrailerCapture.Style.Side:
                    // long lens tracking alongside, far enough that a tall frame still holds the whole car
                    want = car.position + right * 9.5f * side + up * 0.9f + heading * 1.2f;
                    look = car.position + up * 0.6f + heading * 0.6f;
                    fov = 44f;
                    pos = first ? want : Vector3.SmoothDamp(pos, want, ref posVelocity, 0.1f, Mathf.Infinity, dt);
                    break;
                case TrailerCapture.Style.Rear:
                    // fixed ahead of the bumper, looking back over the car at whoever follows
                    pos = car.TransformPoint(new Vector3(0.6f * side, 2.6f, 5.2f));
                    look = car.TransformPoint(new Vector3(0f, 0.4f, -16f));
                    up = car.up;
                    fov = 60f;
                    break;
                case TrailerCapture.Style.Tripod:
                    // planted beside the line the car will take; it only pans
                    if (first) anchor = FlyByAnchor(car.position, heading, right, velocity.magnitude * 0.6f);
                    pos = anchor;
                    look = car.position + up * 0.7f;
                    fov = 46f;
                    break;
                case TrailerCapture.Style.Wide:
                {
                    // one fixed high spot on the edge of the action, held for the whole take
                    if (first)
                    {
                        float a = angle0 * Mathf.Deg2Rad;
                        // close enough that the cars read as cars, not the whole arena
                        float r = Mathf.Clamp(spread * 0.45f + 12f, 16f, 28f);
                        anchor = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r + Vector3.up * (r * 0.5f + 2f);
                    }
                    pos = anchor;
                    look = center + Vector3.up * 1f;
                    fov = 50f;
                    break;
                }
                case TrailerCapture.Style.Top:
                {
                    float h = spread * 1.5f + 22f;
                    float a = (angle0 + 6f * t) * Mathf.Deg2Rad;
                    pos = center + Vector3.up * h * Mathf.Lerp(1.08f, 0.92f, u);
                    var forward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.down, forward));
                    Apply(48f);
                    return;
                }
                case TrailerCapture.Style.Grid:
                {
                    if (first)
                    {
                        anchor = Centroid(cars, car.position);
                        heading = NetworkPlayer.All.Where(p => p).Select(p => p.transform.forward).Aggregate(Vector3.zero, (s, f) => s + f).normalized;
                        if (heading.sqrMagnitude < 0.5f) heading = car.forward;
                        right = Vector3.Cross(Vector3.up, heading).normalized;
                    }
                    var flat = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
                    var r2 = Vector3.Cross(Vector3.up, flat).normalized;
                    float e = u * u * (3f - 2f * u);
                    pos = anchor + flat * Mathf.Lerp(14f, 2f, e) + r2 * 6f * side + Vector3.up * Mathf.Lerp(1.0f, 9f, e);
                    look = Vector3.Lerp(anchor, center, e) + Vector3.up * 0.8f - flat * Mathf.Lerp(4f, -10f, e);
                    fov = 50f;
                    break;
                }
                case TrailerCapture.Style.Dolly:
                {
                    var row = shot.row;
                    Vector3 a0 = row[0].position, a1 = row[row.Count - 1].position;
                    Vector3 along = (a1 - a0).normalized;
                    Vector3 facing = row[0].forward;
                    float e = u * u * (3f - 2f * u);
                    Vector3 point = Vector3.Lerp(a0 - along * 3f, a1 + along * 3f, e);
                    pos = point + facing * 7.5f + Vector3.up * 1.4f - along * 2f;
                    look = point + Vector3.up * 0.6f + along * 1.5f;
                    fov = 42f;
                    break;
                }
                default:
                    return;
            }
            // a side shot pulled in front of whatever passes ends up pressed against the car's door
            if (shot.style is not (TrailerCapture.Style.FlyBy or TrailerCapture.Style.Wheel or TrailerCapture.Style.Rear
                or TrailerCapture.Style.Tripod or TrailerCapture.Style.Wide or TrailerCapture.Style.Side))
                pos = Unblock(look, pos, dt);
            pos = OutOfCars(pos);
            float n1 = Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f, n2 = Mathf.PerlinNoise(3.1f, t * 0.35f) - 0.5f;
            float shake = shot.style is TrailerCapture.Style.Tripod or TrailerCapture.Style.Wide ? 0.3f : 1.2f;
            if (shot.style is TrailerCapture.Style.Tripod or TrailerCapture.Style.Wide) up = Vector3.up;
            var rotation = Quaternion.LookRotation(look - pos, up) * Quaternion.Euler(n1 * shake, n2 * shake, 0f);
            transform.SetPositionAndRotation(pos, rotation);
            Apply(fov);
        }

        float reach = 1f;
        public int Pushes;
        const float Margin = 0.6f;

        // Unblock lets cars pass between lens and subject; this keeps the lens out of every car's drawn body
        Vector3 OutOfCars(Vector3 p)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool moved = false;
                foreach (var player in NetworkPlayer.All)
                {
                    if (!player || !player.IsInWorld) continue;
                    var car = player.transform;
                    if ((car.position - p).sqrMagnitude > 100f) continue;
                    if (!BodyBounds(car, out var box)) continue;
                    box.Expand(Margin * 2f);
                    Vector3 local = car.InverseTransformPoint(p);
                    if (!box.Contains(local)) continue;
                    // leave through the nearest face, never the floor
                    float[] gaps = { box.max.x - local.x, local.x - box.min.x, box.max.y - local.y, box.max.z - local.z, local.z - box.min.z };
                    int best = 0;
                    for (int i = 1; i < gaps.Length; i++) if (gaps[i] < gaps[best]) best = i;
                    switch (best)
                    {
                        case 0: local.x = box.max.x; break;
                        case 1: local.x = box.min.x; break;
                        case 2: local.y = box.max.y; break;
                        case 3: local.z = box.max.z; break;
                        default: local.z = box.min.z; break;
                    }
                    p = car.TransformPoint(local);
                    moved = true;
                }
                if (!moved) break;
                Pushes++;
            }
            return p;
        }

        static readonly List<Renderer> bodyParts = new();

        static bool BodyBounds(Transform car, out Bounds box)
        {
            box = default;
            bool any = false;
            bodyParts.Clear();
            car.GetComponentsInChildren(false, bodyParts);
            foreach (var r in bodyParts)
            {
                if (!r.enabled || r is not (MeshRenderer or SkinnedMeshRenderer)) continue;
                var b = r.localBounds;
                if (Vector3.Scale(b.size, r.transform.lossyScale).magnitude > 14f) continue; // halos, decals, not body
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var at = car.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { box = new Bounds(at, Vector3.zero); any = true; }
                    else box.Encapsulate(at);
                }
            }
            return any;
        }

        // pulls in front of the nearest solid thing at once, eases back out
        Vector3 Unblock(Vector3 from, Vector3 to, float dt)
        {
            Vector3 line = to - from;
            float length = line.magnitude;
            if (length < 0.5f) return to;
            float want = 1f;
            foreach (var hit in Physics.SphereCastAll(from, 0.3f, line / length, length, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.attachedRigidbody || hit.distance <= 0f) continue;
                want = Mathf.Min(want, Mathf.Max(0.05f, (hit.distance - 0.3f) / length));
            }
            if (first) reach = want;
            reach = want < reach ? want : Mathf.MoveTowards(reach, want, dt * 0.6f);
            return from + line * reach;
        }

        static bool Clear(Vector3 a, Vector3 b)
        {
            foreach (var hit in Physics.RaycastAll(a, b - a, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.attachedRigidbody) return false;
            return true;
        }

        Vector3 FlyByAnchor(Vector3 car, Vector3 heading, Vector3 right, float speed)
        {
            float ahead = Mathf.Clamp(speed * 1.9f, 14f, 70f);
            Vector3 best = car + heading * ahead + Vector3.up * 2f;
            foreach (float far in new[] { 1f, 0.7f, 0.45f })
            foreach (float lateral in new[] { 7f, 4.5f, 10f })
            foreach (float s in new[] { side, -side })
            foreach (float high in new[] { 1.1f, 2.6f })
            {
                Vector3 spot = car + heading * ahead * far + right * lateral * s;
                if (!Physics.Raycast(spot + Vector3.up * 8f, Vector3.down, out var ground, 24f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (ground.collider.attachedRigidbody) continue;
                spot = ground.point + Vector3.up * high;
                if (Mathf.Abs(spot.y - car.y) > 6f) continue;
                Vector3 target = car + Vector3.up * 0.8f;
                if (Clear(spot, target) && Clear(spot, target + heading * ahead * far * 0.6f))
                {
                    side = s;
                    return spot;
                }
            }
            return best;
        }

        void Apply(float fov)
        {
            // a tall frame keeps the vertical fov: open it so the sides do not crop the cars
            lens.fieldOfView = TrailerCapture.VerticalFrame ? 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.55f) * Mathf.Rad2Deg : fov;
            lens.nearClipPlane = 0.15f;
            CameraDirector.Set(transform.position, transform.rotation, fov);
            t += Time.deltaTime;
            first = false;
        }

        static Vector3 Centroid(List<Vector3> points, Vector3 fallback)
        {
            if (points.Count == 0) return fallback;
            var near = points.Where(p => Vector3.Distance(p, fallback) < 45f).ToList();
            if (near.Count == 0) near = points;
            return near.Aggregate(Vector3.zero, (s, p) => s + p) / near.Count;
        }
    }
}
#endif
