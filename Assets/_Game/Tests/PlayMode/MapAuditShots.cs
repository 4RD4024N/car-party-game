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
    /// The map revision's audit by eye (docs/MapRevision): every mode played by eight bots on its flagship map (the
    /// brief's table), through the game's own camera with the UI over it, a few stills of each saved to
    /// Recordings/MapRevision/_audit (MAPAUDIT_OUT), and each map's lighting numbers to lighting.txt.
    /// Explicit: not part of a test run. MAPAUDIT_MODES (class names, comma separated) plays only those;
    /// MAPAUDIT_TAG names the stills (default "audit": "before" / "after" for a map's own shots).
    /// </summary>
    [Explicit, Category("Playtest")]
    public class MapAuditShots
    {
        const int Width = 1600, Height = 900;
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>Mode class to its flagship: a code arena's number (onlyArena / onlyMap), or a scene's name.</summary>
        static readonly Dictionary<string, (string label, int arena, string scene)> Flagships = new()
        {
            ["FootballMode"] = ("football_beach", -1, "Map_Football_Beach"),
            ["SumoMode"] = ("sumo_market", -1, "Map_Sumo_06_market"),
            ["KingOfTheHillMode"] = ("hill_circus", -1, "Map_Hill_01"),
            ["RaceMode"] = ("race_grandprix", -1, "Map_Race_GrandPrix"),
            ["CombatRaceMode"] = ("combat_poligon", -1, "Map_Combat_Poligon"),
            ["DriftMode"] = ("drift_port", -1, "Map_Drift_Port"),
            ["CopsAndRobbersMode"] = ("cops_capp", -1, "Map_Cops_Capp"),
            ["ParkingMode"] = ("parking_mall", -1, null),
            ["DynoMode"] = ("dyno_workshop", 0, null),
            ["BombMode"] = ("bomb_factory", 0, null),
            ["SpleefMode"] = ("spleef_greenhouse", 1, null),
            ["NumberFloorMode"] = ("number_studio", 0, null),
            ["RedLightMode"] = ("redlight_tulip", 1, null),
            ["CaptureTheFlagMode"] = ("ctf_pirate", 3, null),
            ["DerbyMode"] = ("derby_colosseum", 2, null),
            ["KingCarMode"] = ("king_joust", 0, null),
            ["LabyrinthMode"] = ("maze_corn", 1, null),
            ["MineRaceMode"] = ("mine_savanna", 2, null),
            ["PaintMode"] = ("paint_holi", 1, null),
            ["TronMode"] = ("tron_retro", 2, null),
            ["NightHuntMode"] = ("night_village", 0, null),
            ["TrafficHuntMode"] = ("traffic_istanbul", 1, null),
            ["StuntRaceMode"] = ("stunt_clock", 2, null),
        };

        static string Folder => Path.GetFullPath(Environment.GetEnvironmentVariable("MAPAUDIT_OUT") is { Length: > 0 } o ? o : "Recordings/MapRevision/_audit");
        /// <summary>MAPAUDIT_LOOK: "ModeClass:Preset,..." puts a MapLook preset on those modes' maps for the shots.</summary>
        static Dictionary<string, MapLookPreset> Looks => (Environment.GetEnvironmentVariable("MAPAUDIT_LOOK") ?? string.Empty)
            .Split(',').Select(s => s.Split(':')).Where(p => p.Length == 2 && Enum.TryParse<MapLookPreset>(p[1].Trim(), out _))
            .ToDictionary(p => p[0].Trim(), p => Enum.Parse<MapLookPreset>(p[1].Trim()), StringComparer.OrdinalIgnoreCase);

        static string Tag => Environment.GetEnvironmentVariable("MAPAUDIT_TAG") is { Length: > 0 } t ? t : "audit";

        GameManager gm;
        UIDocument document;
        PanelSettings original;
        RenderTexture ui, world;
        Texture2D uiPixels, worldPixels;
        string current = "boot";
        readonly List<string> problems = new();
        readonly List<string> lighting = new();
        readonly List<(object owner, FieldInfo field, object value)> restore = new();

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator AuditFlagships()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Listen;
            var wanted = (Environment.GetEnvironmentVariable("MAPAUDIT_MODES") ?? string.Empty)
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
                var modes = gm.Modes.ToList();
                for (int i = 0; i < modes.Count; i++)
                {
                    string type = modes[i].GetType().Name;
                    if (!Flagships.TryGetValue(type, out var flagship)) continue;
                    if (wanted.Count > 0 && !wanted.Contains(type)) continue;
                    Force(modes[i], flagship.arena, flagship.scene);
                    yield return PlayMode(i, $"{flagship.label}_{Tag}", Looks.TryGetValue(type, out var look) ? look : null);
                }
            }
            finally
            {
                foreach (var (owner, field, value) in restore) field.SetValue(owner, value);
                Time.captureFramerate = 0;
                Application.logMessageReceived -= Listen;
                if (document) document.panelSettings = original;
                ui.Release();
                world.Release();
                File.WriteAllLines(Path.Combine(Folder, $"errors_{Tag}.txt"), problems);
                File.WriteAllLines(Path.Combine(Folder, $"lighting_{Tag}.txt"), lighting);
            }
        }

        // The mode on its flagship only: its onlyArena / onlyMap, or its scene list cut to the one scene.
        void Force(GameMode mode, int arena, string scene)
        {
            for (var t = mode.GetType(); t != null && t != typeof(GameMode); t = t.BaseType)
            {
                if (arena < 0) break;
                var field = t.GetField("onlyArena", Fields) ?? t.GetField("onlyMap", Fields);
                if (field == null) continue;
                restore.Add((mode, field, field.GetValue(mode)));
                field.SetValue(mode, arena);
                return;
            }
            if (scene == null) return;
            var scenes = typeof(GameMode).GetField("mapScenes", Fields);
            restore.Add((mode, scenes, scenes.GetValue(mode)));
            scenes.SetValue(mode, new[] { scene });
        }

        IEnumerator PlayMode(int index, string name, MapLookPreset? look)
        {
            current = name;
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
            gm.SelectMode(index);
            yield return null;
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Countdown, 90f);
            Debug.Log($"[MapAudit] {name} on {(gm.Mode ? gm.Mode.MapKey : "?")}");
            yield return Wait(() => gm.State == GameState.Playing, 30f);
            // The preview: the map's own atmosphere (or atmospheres) on the preset instead of its own numbers.
            if (look.HasValue)
                foreach (var air in Object.FindObjectsByType<DriftAtmosphere>())
                    air.UsePreset(look.Value);
            float began = Time.time;
            foreach (float at in new[] { 3f, 12f, 24f })
            {
                while (Time.time - began < at && gm.State == GameState.Playing) yield return null;
                if (gm.State != GameState.Playing) break;
                yield return Shot($"{name}_{at:00}");
            }
            Measure(name);
            gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby && !gm.LobbyLoading, 40f);
        }

        // The numbers the art bible compares: sun, ambient, fog, sky, and the volumes in play.
        void Measure(string name)
        {
            var sun = RenderSettings.sun;
            if (!sun)
                foreach (var l in Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
            string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
            var lights = Object.FindObjectsByType<Light>();
            // Volume lives in the render pipeline's assembly, which the tests do not reference: by name.
            var volumes = Object.FindObjectsByType<Behaviour>().Where(b => b.GetType().Name == "Volume" && b.isActiveAndEnabled)
                .Select(b => (b.name, priority: b.GetType().GetProperty("priority")?.GetValue(b) is float p ? p : 0f));
            lighting.Add(string.Join(" | ",
                name,
                sun ? $"sun {Hex(sun.color)} x{sun.intensity:0.00} rot {sun.transform.eulerAngles.x:0},{sun.transform.eulerAngles.y:0} shadow {sun.shadowStrength:0.00}" : "sun none",
                $"ambient {RenderSettings.ambientMode} sky {Hex(RenderSettings.ambientSkyColor)} eq {Hex(RenderSettings.ambientEquatorColor)} gnd {Hex(RenderSettings.ambientGroundColor)} int {RenderSettings.ambientIntensity:0.00}",
                RenderSettings.fog ? $"fog {RenderSettings.fogMode} {Hex(RenderSettings.fogColor)} d {RenderSettings.fogDensity:0.0000} {RenderSettings.fogStartDistance:0}-{RenderSettings.fogEndDistance:0}" : "fog off",
                $"sky {(RenderSettings.skybox ? RenderSettings.skybox.name : "none")}",
                $"lights {lights.Length} ({lights.Count(l => l.type != LightType.Directional)} local)",
                $"volumes {string.Join(",", volumes.Select(v => $"{v.name}@{v.priority:0}"))}",
                $"renderers {Object.FindObjectsByType<Renderer>().Length}"));
        }

        void Listen(string message, string stack, LogType type)
        {
            if (type is not (LogType.Error or LogType.Exception or LogType.Assert)) return;
            string line = $"[{current}] {type}: {message}";
            if (problems.Count < 400 && !problems.Contains(line)) problems.Add(line);
        }

        IEnumerator Shot(string name)
        {
            yield return null;
            var cam = Camera.main;
            if (!cam) yield break;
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
            File.WriteAllBytes(Path.Combine(Folder, name + ".jpg"), worldPixels.EncodeToJPG(85));
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[MapAudit] gave up waiting");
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
}
#endif
