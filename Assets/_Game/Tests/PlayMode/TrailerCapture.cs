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
    /// Not a check: films the trailers' footage. Eight bots (the local player handed to a bot too) play the modes one
    /// after another while a camera rig of its own (chase, lead, orbit, crane, fly-by, wheel, top) films them; every
    /// shot is piped to ffmpeg as its own clip in Recordings/Trailer/raw, listed in shots.jsonl. The game runs on
    /// a fixed clock (<see cref="Time.captureFramerate"/>), so nothing is dropped however slow the frames are; a slow
    /// motion shot is filmed at a multiple of the frame rate.
    /// <para>Run alone, in batch mode with a GPU (no -nographics):
    /// <c>-runTests -testPlatform PlayMode -testFilter CarParty.Tests.TrailerCapture</c>. Environment:
    /// TRAILER_FFMPEG (ffmpeg.exe), TRAILER_SEGMENTS (a comma list of segment names to film, default all).</para>
    /// </summary>
    [Explicit, Category("Trailer")]
    public class TrailerCapture
    {
        const int Fps = 60;
        const int RenderWidth = 2560, RenderHeight = 1440;
        const int OutWidth = 1920, OutHeight = 1080;

        static readonly string Folder = Path.GetFullPath(Environment.GetEnvironmentVariable("TRAILER_OUT") is { Length: > 0 } o ? o : "Recordings/Trailer/raw");
        static string Ffmpeg => Environment.GetEnvironmentVariable("TRAILER_FFMPEG") is { Length: > 0 } f ? f : "ffmpeg";

        GameManager gm;
        TrailerRig rig;
        RenderTexture target;
        Texture2D readback;
        byte[] frameBytes;
        string segment;
        int shotIndex;

        // Real cars first: what the bots drive, turned round every segment.
        static readonly int[] Showroom = { 10, 13, 14, 11, 1, 8, 15, 12, 3, 5, 0, 2, 6, 7, 4 };
        int showroomOffset;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator Record()
        {
            Directory.CreateDirectory(Folder);
            var wanted = (Environment.GetEnvironmentVariable("TRAILER_SEGMENTS") ?? string.Empty)
                .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool Want(string name) => wanted.Count == 0 || wanted.Contains(name);

            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            ShowTheGamesLook();
            SessionManager.Instance.StartSolo(7);
            yield return Wait(() => NetworkPlayer.All.Count == 8 && GameManager.Instance && GameManager.Instance.IsSpawned, 20f);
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
                    if (!Want(seg.name)) continue;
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

        // ================= The film =================

        IEnumerable<(string name, Func<IEnumerator> film)> Segments()
        {
            yield return ("showroom", Showroom_);
            yield return ("race", () => Race(2));
            yield return ("drift", Drift);
            yield return ("sumo", () => Mode<SumoMode>(2f,
                S(Style.Crane, 6), S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Lead, 3, slow: 2), S(Style.Top, 5)));
            yield return ("football", () => Mode<FootballMode>(2f,
                S(Style.Crane, 6, focus: Ball), S(Style.Chase, 5), S(Style.Orbit, 6, focus: Ball), S(Style.Lead, 4, slow: 2)));
            yield return ("bomb", () => Mode<BombMode>(1f,
                S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Crane, 6), S(Style.Lead, 4), S(Style.Crane, 14)));
            yield return ("combat", () => Mode<CombatRaceMode>(4f,
                S(Style.Chase, 6), S(Style.Lead, 5), S(Style.FlyBy, 5), S(Style.Wheel, 4), S(Style.Chase, 6), S(Style.Lead, 4, slow: 2)));
            yield return ("derby", () => Mode<DerbyMode>(1f,
                S(Style.Crane, 6), S(Style.Chase, 5), S(Style.Orbit, 5), S(Style.Lead, 3, slow: 2), S(Style.Chase, 5), S(Style.Crane, 8)));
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
                S(Style.Chase, 7), S(Style.Wheel, 4), S(Style.FlyBy, 5), S(Style.Lead, 5), S(Style.Chase, 7), S(Style.Crane, 6)));
            yield return ("traffic", () => Mode<TrafficHuntMode>(17f, S(Style.Crane, 6), S(Style.Chase, 6), S(Style.Lead, 5)));
            yield return ("dyno", () => Mode<DynoMode>(4f, S(Style.Game, 8), S(Style.Game, 6)));
            yield return ("parking", () => Mode<ParkingMode>(3f, S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Orbit, 5)));
            yield return ("hill", () => Mode<KingOfTheHillMode>(3f, S(Style.Crane, 6), S(Style.Chase, 5)));
            yield return ("cops", () => Mode<CopsAndRobbersMode>(3f,
                S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Crane, 6), S(Style.FlyBy, 5), S(Style.Chase, 6)));
            yield return ("nighthunt", () => Mode<NightHuntMode>(14f, S(Style.Chase, 6), S(Style.Lead, 5), S(Style.Crane, 6)));
            yield return ("mutators", Mutators);
        }

        static Shot S(Style style, float seconds, int slow = 1, Func<GameManager, Vector3?> focus = null) =>
            new() { style = style, seconds = seconds, slow = slow, focus = focus };

        IEnumerator Mode<T>(float lead, params Shot[] shots) where T : GameMode
        {
            yield return StartMatch<T>();
            if (gm.State != GameState.Playing) yield break;
            yield return PlayFor(lead);
            foreach (var shot in shots) yield return Film(shot);
            yield return EndMatch();
        }

        // Every track once (each round another), the grid and the start filmed too.
        IEnumerator Race(int rounds)
        {
            for (int round = 0; round <= rounds; round++)
            {
                if (round == 0) yield return StartMatch<RaceMode>(waitForPlay: false);
                else yield return NextRound();
                string map = gm.Mode ? gm.Mode.MapKey : "";
                Debug.Log($"[Trailer] race on {map}");
                // The grid: the card is up, then 3-2-1 and away.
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
            yield return EndMatch();
        }

        // The drift port, by day and by night (a coin each time the port comes up).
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
                }
                yield return EndMatch();
            }
        }

        // The twists: a few rounds of sumo and the derby, every round with one.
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

        // The cars in a row in the room's park, every model in turn: a dolly along the row and an orbit round each.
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
            // The park itself from the air.
            yield return Film(S(Style.Crane, 8));
            showroomOffset = 0;
        }

        // ================= The match =================

        IEnumerator StartMatch<T>(bool waitForPlay = true) where T : GameMode
        {
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            if (index < 0)
            {
                Debug.LogWarning($"[Trailer] no {typeof(T).Name} in the Playground");
                yield break;
            }
            // Other cars each time.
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
            // The round is over when it is over; a race ends when someone finishes - hurry it along.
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

        // ================= The game's look =================

        const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        // The sky, sun, fog and post-processing (PartyAtmosphere, ModeGrading) stay off in batch mode, as tests need
        // nothing drawn: the trailer wants the game as players see it, so they are put up by hand here.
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

        static void ApplyLookOnLoad(Scene scene, LoadSceneMode mode) => ApplyLook();

        static void ApplyLook()
        {
            foreach (string step in new[] { "ApplySkyboxAndLighting", "ApplyPipelineShadowSettings", "EnsurePostProcessingVolume", "PolishSceneVisuals" })
                typeof(PartyAtmosphere).GetMethod(step, Statics)?.Invoke(null, null);
            if (Camera.main) typeof(PartyAtmosphere).GetMethod("EnableCameraPostProcessing", Statics)?.Invoke(null, new object[] { Camera.main });
        }

        // The local player is driven like the others: its car is in every shot as one of the eight.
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

        // ================= A shot =================

        IEnumerator Film(Shot shot)
        {
            // A round between rounds: wait for play (a race's grid is filmed in the countdown).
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
            // Filmed from the rig's LateUpdate, its pose and the cars' of the same frame (WaitForEndOfFrame never
            // comes in batch mode).
            rig.Capture = () =>
            {
                if (written >= frames) return;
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
                stream.Close();
                process.WaitForExit(60000);
                Time.captureFramerate = Fps;
                rig.Clear();
            }
            string mapKey = gm.Mode && gm.State != GameState.Lobby ? gm.Mode.MapKey : "lobby";
            File.AppendAllText(Path.Combine(Folder, "shots.jsonl"),
                $"{{\"file\":\"{name}.mp4\",\"segment\":\"{segment}\",\"style\":\"{shot.style}\",\"seconds\":{shot.seconds:0.##},\"slow\":{shot.slow}," +
                $"\"map\":\"{mapKey}\",\"twist\":\"{gm.Mutator}\",\"night\":{(PortDaylight.Night ? "true" : "false")}," +
                $"\"hero\":\"{(shot.hero ? shot.hero.DisplayName : "")}\"}}\n");
            Debug.Log($"[Trailer] filmed {name} ({frames} frames), game time {Time.time:0.0}, server time {NetworkManager.Singleton.ServerTime.Time:0.0}, real {Time.realtimeSinceStartup:0.0}");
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

        // The car with the most going on round it: speed, and other cars close by.
        static NetworkPlayer PickHero(Style style)
        {
            var cars = NetworkPlayer.All.Where(p => p && p.IsInWorld).ToList();
            if (cars.Count == 0) return NetworkPlayer.All.FirstOrDefault();
            float Score(NetworkPlayer p)
            {
                float speed = p.Car ? p.Car.Velocity.magnitude : 0f;
                int near = cars.Count(o => o != p && Vector3.Distance(o.transform.position, p.transform.position) < 14f);
                return speed * (style is Style.Lead or Style.Chase or Style.Wheel or Style.FlyBy ? 0.6f : 0.25f) + near * 4f + Random.value * 3f;
            }
            return cars.OrderByDescending(Score).First();
        }

        public enum Style { Chase, Lead, Orbit, Crane, FlyBy, Wheel, Top, Grid, Dolly, Game }

        public class Shot
        {
            public Style style;
            public float seconds;
            public int slow = 1;
            public NetworkPlayer hero;
            public Func<GameManager, Vector3?> focus;
            public List<Transform> row;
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

        /// <summary>Films the frame, once the pose is set.</summary>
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
            if (shot.style is TrailerCapture.Style.Chase or TrailerCapture.Style.Lead or TrailerCapture.Style.Orbit or TrailerCapture.Style.Crane)
                wantUp = car.up.y > 0.6f ? Vector3.up : car.up; // a loop or a wall ride: turn with the car
            if (first)
            {
                heading = wantHeading;
                up = wantUp;
            }
            heading = Vector3.Slerp(heading, wantHeading, 1f - Mathf.Exp(-dt * 4f)).normalized;
            up = Vector3.Slerp(up, wantUp, 1f - Mathf.Exp(-dt * 3f)).normalized;
            Vector3 right = Vector3.Cross(up, heading).normalized;

            // Where the action is: the cars in the world, near the hero (or the mode's focus, the ball).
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
                    // Low at the front of the grid, rising and pulling back over the cars as they go.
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
            // Nothing between the camera and what it films: pulled in front of a wall, a stand, a tree.
            if (shot.style is not (TrailerCapture.Style.FlyBy or TrailerCapture.Style.Wheel))
                pos = Unblock(look, pos, dt);
            // A hand on the camera: a slow, small wander.
            float n1 = Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f, n2 = Mathf.PerlinNoise(3.1f, t * 0.35f) - 0.5f;
            var rotation = Quaternion.LookRotation(look - pos, up) * Quaternion.Euler(n1 * 1.2f, n2 * 1.2f, 0f);
            transform.SetPositionAndRotation(pos, rotation);
            Apply(fov);
        }

        float reach = 1f;

        // The camera brought in along the line from what it looks at, in front of the nearest solid thing in the way
        // (cars, props and triggers do not count); it pulls in at once and eases back out.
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

        // A spot by the road ahead of the car, on the ground, that sees the car now and where it will be.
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
            lens.fieldOfView = fov;
            lens.nearClipPlane = 0.15f;
            CameraDirector.Set(transform.position, transform.rotation, fov);
            t += Time.deltaTime;
            first = false;
        }

        static Vector3 Centroid(List<Vector3> points, Vector3 fallback)
        {
            if (points.Count == 0) return fallback;
            // The middle of the pack round the fallback (the hero), not of cars strewn across the map.
            var near = points.Where(p => Vector3.Distance(p, fallback) < 45f).ToList();
            if (near.Count == 0) near = points;
            return near.Aggregate(Vector3.zero, (s, p) => s + p) / near.Count;
        }
    }
}
#endif
