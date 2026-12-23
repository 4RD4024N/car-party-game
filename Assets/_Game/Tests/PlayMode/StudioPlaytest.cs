#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using CarParty.Cameras.Studio;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace CarParty.Tests
{
    /// <summary>
    /// Not a check run with the rest: the spectator role and the studio camera in a practice room with bots. The host turns
    /// spectator, a derby runs without it, the auto director films it, then each hand shot in turn, then the host drives again.
    /// Films Recordings/Studio/*.mp4 (the game camera's picture; the panels are not in it) and logs "[Studio]" lines.
    /// Run alone with a GPU: -testFilter CarParty.Tests.StudioPlaytest. Env: TRAILER_FFMPEG
    /// </summary>
    [Explicit, Category("Trailer")]
    public class StudioPlaytest
    {
        const int Fps = 30, Width = 1280, Height = 720;
        static readonly string Folder = Path.GetFullPath("Recordings/Studio");
        static string Ffmpeg => Environment.GetEnvironmentVariable("TRAILER_FFMPEG") is { Length: > 0 } f ? f : "ffmpeg";
        const BindingFlags Statics = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        RenderTexture target;
        Texture2D readback;
        byte[] frame;
        readonly List<string> moments = new();
        int failures;

        void Check(bool ok, string what)
        {
            Debug.Log($"[Studio] {(ok ? "OK  " : "FAIL")} {what}");
            if (!ok) failures++;
        }

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            typeof(StudioPlaytest).Assembly.GetType("CarParty.Tests.TrailerCapture")?.GetMethod("ShowTheGamesLook", Statics)?.Invoke(null, null);

            SessionManager.Instance.StartSolo(5);
            yield return Wait(() => NetworkPlayer.All.Count == 6 && GameManager.Instance && GameManager.Instance.IsSpawned, 30f);
            var gm = GameManager.Instance;
            var local = NetworkPlayer.Local;
            Check(gm && local, "practice room with five bots is up");
            var rules = gm.Rules;
            rules.Points = MatchRules.MaxPoints;
            rules.Mutators = (byte)MatchRules.MutatorChance.Off;
            gm.SetRules(rules);

            // 1. the host turns spectator in the room
            local.RequestSpectator(true);
            yield return Wait(() => local.IsSpectator, 5f);
            yield return null;
            Check(local.IsSpectator, "host is a spectator");
            Check(!NetworkPlayer.All.Contains(local), $"spectator left out of the players ({NetworkPlayer.All.Count} players, {NetworkPlayer.Spectators.Count} spectator)");
            Check(!local.IsInWorld, "spectator's car is out of the world");
            Check(StudioCam.Active && StudioCam.Instance.Shot == StudioShot.Auto, "studio opened by itself on the auto director");
            Check(gm.CanStartMatch, $"match can start without the spectator ready ({gm.Players.Count} players)");

            // 2. a derby: the spectator never drives in it
            int derby = gm.Modes.ToList().FindIndex(m => m is DerbyMode);
            if (derby < 0) derby = gm.Modes.ToList().FindIndex(m => m is SumoMode);
            Check(derby >= 0, "derby (or sumo) mode found");
            gm.SelectMode(derby);
            gm.RequestStartMatch();
            yield return Wait(() => gm.State == GameState.Playing, 90f);
            Check(gm.State == GameState.Playing, $"round playing: {gm.Mode?.GetType().Name}");
            Check(!local.IsInWorld, "spectator stays out of the round");

            HighlightFeed.Raised += OnMoment;
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            target.Create();
            readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            frame = new byte[Width * Height * 3];
            Time.captureFramerate = Fps;
            try
            {
                // 3. the auto director on its own
                var cuts = new List<string>();
                yield return Film("auto_director", 90f, () =>
                {
                    var cam = StudioCam.Instance;
                    string now = $"{cam.ShownShot} on {(cam.Target ? cam.Target.DisplayName : "-")}{(cam.Director.Reason.Length > 0 ? " (" + cam.Director.Reason + ")" : "")}";
                    if (cuts.Count == 0 || cuts[^1] != now)
                    {
                        cuts.Add(now);
                        Debug.Log($"[Studio] cut {Time.time:0.0}s: {now}");
                    }
                });
                // the director holds shots by the wall clock; the capture runs faster, so count against the real seconds
                int kinds = cuts.Select(c => c.Split(' ')[0]).Distinct().Count();
                Check(cuts.Count >= Mathf.Max(3, filmed / 7f) && kinds >= 3, $"auto director cut {cuts.Count} times in {filmed:0} real s, {kinds} kinds of shot");
                Debug.Log($"[Studio] drone among the director's shots: {cuts.Count(c => c.StartsWith("Drone"))} times");
                Check(moments.Count > 0, $"moments noticed: {moments.Count} ({string.Join(", ", moments.GroupBy(m => m).Select(g => g.Key + " x" + g.Count()))})");

                // 4. each hand shot on the busiest car
                var studio = StudioCam.Instance;
                foreach (var shot in new[] { StudioShot.Tracking, StudioShot.FrontChase, StudioShot.Wheel, StudioShot.Heli, StudioShot.Orbit, StudioShot.Drone, StudioShot.Tripod })
                {
                    var car = NetworkPlayer.All.Where(p => p && p.IsInWorld && p.Car).OrderByDescending(p => p.Car.Velocity.magnitude).FirstOrDefault();
                    if (!car) break;
                    studio.Target = car;
                    studio.Select(shot);
                    if (shot == StudioShot.Tripod) studio.StandTripodNear(car.transform.position + car.Car.Velocity * 2f, car);
                    Vector3 start = StudioCam.Position;
                    yield return Film("shot_" + shot.ToString().ToLowerInvariant(), 6f, null);
                    float moved = Vector3.Distance(start, StudioCam.Position);
                    float gap = Vector3.Distance(StudioCam.Position, car.transform.position);
                    Check(StudioCam.Live && float.IsFinite(gap), $"{shot}: lens {gap:0.0} m from {car.DisplayName}, moved {moved:0.0} m, fov {StudioCam.FieldOfView:0}");
                }

                // 5. the drone on autopilot, as the director flies it: it should stay with its car
                studio.Select(StudioShot.Auto);
                yield return null;
                var chased = NetworkPlayer.All.Where(p => p && p.IsInWorld && p.Car).OrderByDescending(p => p.Car.Velocity.magnitude).FirstOrDefault();
                if (chased)
                {
                    studio.Target = chased;
                    studio.CutTo(StudioShot.Drone, 1.2f);
                    float far = 0f;
                    Vector3 from = StudioCam.Position;
                    yield return Film("auto_drone", 8f, () => far = Mathf.Max(far, Vector3.Distance(StudioCam.Position, chased.transform.position)));
                    float gap = Vector3.Distance(StudioCam.Position, chased.transform.position);
                    Check(studio.Drone.Autopilot && gap < 25f, $"autopilot drone: {gap:0.0} m from {chased.DisplayName} at the end (farthest {far:0.0} m), flew {Vector3.Distance(from, StudioCam.Position):0.0} m");
                }
            }
            finally
            {
                Time.captureFramerate = 0;
                HighlightFeed.Raised -= OnMoment;
                target.Release();
                UnityEngine.Object.Destroy(readback);
            }

            // 5. back to the room, the host drives again
            gm.RequestEndMatch();
            yield return Wait(() => gm.State == GameState.Lobby, 30f);
            yield return Wait(() => gm.State == GameState.Lobby && NetworkPlayer.All.Any(p => p.IsInWorld), 30f);
            local.RequestSpectator(false);
            yield return Wait(() => !local.IsSpectator && local.IsInWorld, 10f);
            yield return null;
            Check(!local.IsSpectator && NetworkPlayer.All.Contains(local), "host is a player again");
            Check(local.IsInWorld, "host's car is back in the park");
            Check(!StudioCam.Active, "studio closed so the car can drive");
            Debug.Log($"[Studio] done: {failures} failed, films in {Folder}");
        }

        // a floor (not a car) just above the lens means it is inside it; else how far down the nearest floor is
        static void Ground(Vector3 lens, ref int under, ref float lowest)
        {
            foreach (var hit in Physics.RaycastAll(lens + Vector3.up * 3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.normal.y > 0.3f && StudioRig.Blocks(hit.collider) && hit.point.y > lens.y + 0.02f)
                {
                    if (under++ % 30 == 0)
                        Debug.Log($"[Studio] under {StudioCam.Instance.ShownShot}: {hit.collider.name} ({hit.collider.GetType().Name}) top {hit.point.y - lens.y:0.00} m above the lens at {lens}");
                    return;
                }
            foreach (var terrain in Terrain.activeTerrains)
                if (terrain && terrain.terrainData && InsideTerrain(terrain, lens) && lens.y < terrain.SampleHeight(lens) + terrain.transform.position.y - 0.02f)
                {
                    under++;
                    return;
                }
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(lens, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore))
                if (StudioRig.Blocks(hit.collider)) nearest = Mathf.Min(nearest, hit.distance);
            if (nearest < lowest) lowest = nearest;
        }

        // anything solid (a car too) touching a 20 cm ball at the lens; invisible barriers left out
        static void Inside(Vector3 lens, ref int inside)
        {
            foreach (var c in Physics.OverlapSphere(lens, 0.2f, ~0, QueryTriggerInteraction.Ignore))
                if (StudioRig.Blocks(c, true))
                {
                    if (inside++ % 30 == 0) Debug.Log($"[Studio] inside {StudioCam.Instance.ShownShot}: {c.name} ({c.GetType().Name}) at {lens}");
                    return;
                }
        }

        static bool InsideTerrain(Terrain terrain, Vector3 p)
        {
            var local = p - terrain.transform.position;
            var size = terrain.terrainData.size;
            return local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z;
        }

        float filmed;

        [DefaultExecutionOrder(32000)]
        sealed class AfterAllLateUpdates : MonoBehaviour
        {
            public Action Each;
            void LateUpdate() => Each?.Invoke();
        }

        void OnMoment(HighlightFeed.Moment m)
        {
            moments.Add(m.Kind.ToString());
            Debug.Log($"[Studio] moment {Time.time:0.0}s: {m.Kind} {(m.Player ? m.Player.DisplayName : "")} weight {m.Weight:0.0}");
        }

        IEnumerator Film(string name, float seconds, Action each)
        {
            string file = Path.Combine(Folder, name + ".mp4");
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = Ffmpeg,
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {Width}x{Height} -r {Fps} -i - -vf vflip " +
                            $"-c:v libx264 -preset fast -crf 20 -pix_fmt yuv420p \"{file}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            });
            var stream = process.StandardInput.BaseStream;
            int frames = Mathf.RoundToInt(seconds * Fps);
            int under = 0, inside = 0;
            float realStart = Time.realtimeSinceStartup, unscaledStart = Time.unscaledTime, gameStart = Time.time;
            float lowest = float.PositiveInfinity;
            var cam = Camera.main;
            // each frame is taken after every LateUpdate (the studio's pose, the game camera's), as the game renders it:
            // the lens and the cars of the same frame (WaitForEndOfFrame never comes in batch mode)
            var hook = new GameObject("StudioFilmHook").AddComponent<AfterAllLateUpdates>();
            int taken = 0;
            hook.Each = () =>
            {
                if (taken >= frames) return;
                each?.Invoke();
                var previous = RenderTexture.active;
                cam.targetTexture = target;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                RenderTexture.active = previous;
                readback.GetRawTextureData<byte>().CopyTo(frame);
                stream.Write(frame, 0, frame.Length);
                Ground(StudioCam.Position, ref under, ref lowest);
                Inside(StudioCam.Position, ref inside);
                taken++;
            };
            try
            {
                while (taken < frames) yield return null;
            }
            finally
            {
                UnityEngine.Object.Destroy(hook.gameObject);
                stream.Close();
                process.WaitForExit(60000);
            }
            filmed = Time.realtimeSinceStartup - realStart;
            Debug.Log($"[Studio] film {name}.mp4 ({seconds:0} s): real {Time.realtimeSinceStartup - realStart:0.0} s, unscaled {Time.unscaledTime - unscaledStart:0.0} s, game {Time.time - gameStart:0.0} s");
            Check(under == 0, $"{name}: lens under the ground in {under}/{frames} frames, lowest {lowest:0.00} m above it");
            Check(inside == 0, $"{name}: lens inside a car or a solid in {inside}/{frames} frames");
        }

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
            Time.captureFramerate = 0;
            if (StudioCam.Active) StudioCam.Instance.Close();
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
            SessionManager.LastError = null;
        }

        static IEnumerator Wait(Func<bool> condition, float realSeconds)
        {
            float end = Time.realtimeSinceStartup + realSeconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            if (!condition()) Debug.LogWarning("[Studio] gave up waiting");
        }
    }
}
#endif
