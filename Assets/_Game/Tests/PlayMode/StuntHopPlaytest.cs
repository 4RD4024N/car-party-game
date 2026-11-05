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
    /// Cars hopping on the stunt tracks: six bots race a few rounds while every physics step each car is watched for a
    /// kick up off the road (its speed along its own up jumping by more than a hard landing's in one step while its
    /// wheels were down) and for blips (all wheels off the road for under a third of a second on flat-ish road, then
    /// down again). Each is logged with where it was; the counts per car-minute close the log. Explicit.
    /// </summary>
    [Explicit, Category("Playtest")]
    public class StuntHopPlaytest
    {
        const float KickAcceleration = 140f; // m/s² along the car's up in one step
        const float BlipSeconds = 0.33f;

        readonly List<string> events = new();
        int kicks, blips, nearSeam;
        StuntRaceMode stunt;
        float carSeconds;

        [UnityTest, Timeout(int.MaxValue)]
        public IEnumerator WatchForHops()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(5);
            float wait = Time.realtimeSinceStartup + 30f;
            while ((NetworkPlayer.All.Count < 6 || !GameManager.Instance || !GameManager.Instance.IsSpawned) && Time.realtimeSinceStartup < wait) yield return null;
            var gm = GameManager.Instance;
            MakeLocalABot();
            var modes = gm.Modes.ToList();
            int index = modes.FindIndex(m => m is StuntRaceMode);
            var mode = stunt = (StuntRaceMode)modes[index];
            var mapField = typeof(StuntRaceMode).GetField("map", BindingFlags.Instance | BindingFlags.NonPublic);
            var onlyField = typeof(StuntRaceMode).GetField("onlyMap", BindingFlags.Instance | BindingFlags.NonPublic);
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("HOP_ROUNDS"), out int r) ? r : 3;
            for (int round = 0; round < rounds; round++)
            {
                onlyField?.SetValue(mode, (round + (int.TryParse(Environment.GetEnvironmentVariable("HOP_FIRST"), out int first) ? first : 0)) % 5);
                while (!(gm.State == GameState.Lobby && !gm.LobbyLoading)) yield return null;
                gm.SelectMode(index);
                yield return null;
                gm.RequestStartMatch();
                float until = Time.realtimeSinceStartup + 120f;
                while (gm.State != GameState.Playing && Time.realtimeSinceStartup < until) yield return null;
                Debug.Log($"[Hops] round {round}: map {mapField.GetValue(mode)}");
                yield return Watch(45f, round);
                Debug.Log($"[Hops] round {round} end: {mode.Status}");
                gm.RequestEndMatch();
                until = Time.realtimeSinceStartup + 60f;
                while (!(gm.State == GameState.Lobby && !gm.LobbyLoading) && Time.realtimeSinceStartup < until) yield return null;
            }
            float minutes = carSeconds / 60f;
            foreach (var e in events.Take(80)) Debug.Log("[Hops] " + e);
            Debug.Log($"[Hops] RESULT kicks {kicks} ({nearSeam} within 4 m of a piece seam), blips {blips} over {minutes:0.0} car-minutes: " +
                      $"{kicks / Mathf.Max(0.01f, minutes):0.00} kicks and {blips / Mathf.Max(0.01f, minutes):0.00} blips a car-minute");
        }

        class Watch1
        {
            public Vector3 velocity;
            public int grounded;
            public float airSince = -1f;
            public Vector3 airAt;
        }

        IEnumerator Watch(float seconds, int round)
        {
            float nextShot = Time.time + 6f;
            int shot = 0;
            var state = new Dictionary<NetworkPlayer, Watch1>();
            float end = Time.time + seconds;
            var fixedWait = new WaitForFixedUpdate();
            while (Time.time < end)
            {
                yield return fixedWait;
                if (Time.time >= nextShot && Camera.main)
                {
                    nextShot = Time.time + 12f;
                    Shot(Camera.main, $"map{round}_{shot++}");
                }
                float dt = Time.fixedDeltaTime;
                foreach (var p in NetworkPlayer.All)
                {
                    if (!p || !p.IsInWorld || p.TeleportPending || !p.Car) { state.Remove(p); continue; }
                    var body = p.Car.GetComponent<Rigidbody>();
                    if (!body) continue;
                    int grounded = p.Car.GroundedWheelCount;
                    Vector3 v = body.linearVelocity;
                    Vector3 up = p.Car.transform.up;
                    carSeconds += dt;
                    if (state.TryGetValue(p, out var w))
                    {
                        float kick = Vector3.Dot(v - w.velocity, up) / dt;
                        bool crowded = NetworkPlayer.All.Any(o => o && o != p && o.IsInWorld && (o.transform.position - p.transform.position).sqrMagnitude < 7f * 7f);
                        if (w.grounded >= 3 && kick > KickAcceleration && v.magnitude > 3f && !crowded)
                        {
                            kicks++;
                            float seam = SeamDistance(p.transform.position);
                            if (seam < 4f) nearSeam++;
                            events.Add($"kick {kick:0} m/s² at {p.transform.position} speed {v.magnitude:0.0} up.y {up.y:0.00} seam {seam:0.0} m");
                        }
                        if (w.grounded >= 3 && grounded == 0 && up.y > 0.9f)
                        {
                            w.airSince = Time.time;
                            w.airAt = p.transform.position;
                        }
                        if (grounded >= 3 && w.airSince >= 0f)
                        {
                            float air = Time.time - w.airSince;
                            if (air < BlipSeconds)
                            {
                                blips++;
                                events.Add($"blip {air:0.00}s at {w.airAt} speed {v.magnitude:0.0}");
                            }
                            w.airSince = -1f;
                        }
                    }
                    else state[p] = w = new Watch1();
                    w.velocity = v;
                    w.grounded = grounded;
                }
            }
        }

        // How far from the nearest piece end (the track's checkpoints are the piece ends that join flat).
        float SeamDistance(Vector3 at)
        {
            var cps = stunt ? stunt.Checkpoints : null;
            if (cps == null) return float.MaxValue;
            float best = float.MaxValue;
            foreach (var c in cps) best = Mathf.Min(best, Vector3.Distance(at, c.position - Vector3.up * 0.6f));
            return best;
        }

        static void Shot(Camera cam, string name)
        {
            string folder = Path.GetFullPath("Recordings/StuntHops");
            Directory.CreateDirectory(folder);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), tex.EncodeToJPG(85));
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(tex);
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

        [UnityTearDown]
        public IEnumerator Shutdown()
        {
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
