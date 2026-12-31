#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;

namespace CarParty.Dev
{
    /// <summary>
    /// Frame times of the real game: a solo room of eight bots plays the modes one after another at 1920x1080 without vsync, each graphics preset
    /// measured in the same round; whole frame, processor (main and render thread) and card apart. Made and run with FrameBenchBuild, whose
    /// build has a name of its own: it changes the graphics settings, which must not be the player's.
    /// <c>-framebench out.txt -nosteam -noperflog -modes CombatRaceMode,SumoMode -presets 0,2 -seconds 10</c>
    /// </summary>
    public class FrameBench : MonoBehaviour
    {
        const float SettleSeconds = 3f;

        string file;
        string[] wanted;
        string mapName, still;
        int[] presets;
        float seconds;
        readonly StringBuilder report = new();
        readonly FrameTiming[] timing = new FrameTiming[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name, string other) => Array.IndexOf(args, name) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : other;
            string file = Arg("-framebench", null);
            if (file == null) return;
            RoomSetup.Off = true;
            var go = new GameObject("FrameBench");
            DontDestroyOnLoad(go);
            var bench = go.AddComponent<FrameBench>();
            bench.file = file;
            bench.wanted = Arg("-modes", "CombatRaceMode").Split(',');
            bench.mapName = Arg("-map", null);
            bench.still = Arg("-still", null); // a png of the last measured moment
            bench.presets = Arg("-presets", "0,2").Split(',').Select(int.Parse).ToArray();
            bench.seconds = float.Parse(Arg("-seconds", "10"), System.Globalization.CultureInfo.InvariantCulture);
        }

        void Line(string text)
        {
            report.AppendLine(text);
            File.WriteAllText(file, report.ToString());
        }

        IEnumerator Start()
        {
            // the game picks a preset for the card on a first start
            yield return new WaitForSecondsRealtime(4f);
            GraphicsOptions.VSync.Index = 0;
            GraphicsOptions.FrameCap.Index = GraphicsOptions.FrameCap.Options.Length - 1;
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1f);
            Line($"FrameBench {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} | {Screen.width}x{Screen.height} | " +
                 $"vSync {QualitySettings.vSyncCount} cap {Application.targetFrameRate} | 8 cars");
            Line("mode\tmap\tpreset\tframes\tavg\tp50\tp95\tp99\tmax\tover16\tover33\tcpuMain\tcpuRender\tgpu\tgcKB\tdraws\ttrisK\tcasters\tfocus");

            float until = Time.realtimeSinceStartup + 30f;
            while (!SessionManager.Instance && Time.realtimeSinceStartup < until) yield return null;
            SessionManager.Instance.StartSolo(7);
            while (!(NetworkPlayer.All.Count == 8 && GameManager.Instance && GameManager.Instance.IsSpawned) && Time.realtimeSinceStartup < until) yield return null;
            var gm = GameManager.Instance;
            if (!gm || NetworkPlayer.All.Count != 8)
            {
                Line("FAILED: no room");
                Application.Quit(1);
                yield break;
            }
            MakeLocalABot();
            var rules = gm.Rules;
            rules.Points = MatchRules.MaxPoints;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);

            var modes = gm.Modes.ToList();
            foreach (string name in wanted)
            {
                int index = modes.FindIndex(m => m && m.GetType().Name == name);
                if (index < 0)
                {
                    Line($"{name}\tNO SUCH MODE");
                    continue;
                }
                until = Time.realtimeSinceStartup + 60f;
                while ((gm.State != GameState.Lobby || gm.LobbyLoading) && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                gm.SelectMode(index);
                if (mapName != null && gm.MapPickMask(index) == 0)
                    for (int option = 0; option < modes[index].MapOptionCount; option++)
                        if (modes[index].MapOptionKey(option).Contains(mapName)) gm.ToggleMapPick(index, option);
                yield return null;
                gm.RequestStartMatch();
                until = Time.realtimeSinceStartup + 120f;
                while (gm.State != GameState.Playing && Time.realtimeSinceStartup < until) yield return null;
                foreach (int preset in presets)
                {
                    GraphicsOptions.Preset = preset;
                    yield return new WaitForSecondsRealtime(SettleSeconds);
                    if (gm.State != GameState.Playing)
                    {
                        Line($"{name}\t{gm.State}: round not running for preset {preset}");
                        continue;
                    }
                    yield return Measure(gm, name, preset);
                    if (still != null) ScreenCapture.CaptureScreenshot(still);
                    yield return new WaitForSecondsRealtime(still != null ? 0.5f : 0f);
                }
                gm.RequestEndMatch();
                yield return null;
            }
            Line("DONE");
            Application.Quit(0);
        }

        IEnumerator Measure(GameManager gm, string name, int preset)
        {
            using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            var frames = new List<float>(4096);
            double main = 0, render = 0, gpu = 0, gcSum = 0, drawSum = 0, triSum = 0, casterSum = 0;
            int timed = 0, focused = 0;
            float end = Time.realtimeSinceStartup + seconds;
            yield return null;
            while (Time.realtimeSinceStartup < end && gm.State == GameState.Playing)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
                gcSum += gc.LastValue;
                drawSum += draws.LastValue;
                triSum += tris.LastValue;
                casterSum += casters.LastValue;
                if (Application.isFocused) focused++;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
                main += timing[0].cpuMainThreadFrameTime;
                render += timing[0].cpuRenderThreadFrameTime;
                gpu += timing[0].gpuFrameTime;
                timed++;
            }
            if (frames.Count < 30)
            {
                Line($"{name}\ttoo few frames for preset {preset}");
                yield break;
            }
            int n = frames.Count, over16 = frames.Count(f => f > 1000f / 60f), over33 = frames.Count(f => f > 1000f / 30f);
            float avg = frames.Average();
            frames.Sort();
            float P(float p) => frames[Mathf.Min(n - 1, (int)(p * n))];
            string map = gm.Mode ? gm.Mode.MapKey : "?";
            int t = Mathf.Max(1, timed);
            Line(FormattableString.Invariant($"{name}\t{map}\t{GraphicsOptions.PresetNames[preset]}\t{n}\t{avg:F2}\t{P(.5f):F2}\t{P(.95f):F2}\t{P(.99f):F2}\t{frames[n - 1]:F1}\t{over16}\t{over33}\t{main / t:F2}\t{render / t:F2}\t{gpu / t:F2}\t{gcSum / n / 1024:F1}\t{drawSum / n:F0}\t{triSum / n / 1000:F0}\t{casterSum / n:F0}\t{100 * focused / n}%"));
        }

        static void MakeLocalABot()
        {
            var local = NetworkPlayer.Local;
            if (!local) return;
            var field = typeof(NetworkPlayer).GetField("isBot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(local) is NetworkVariable<bool> isBot) isBot.Value = true;
            if (local.TryGetComponent(out CarInput input)) input.enabled = false;
            if (!local.GetComponent<BotDriver>()) local.gameObject.AddComponent<BotDriver>();
        }
    }
}
#endif
