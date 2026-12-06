#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CarParty.Tests
{
    /// <summary>The paint war, the red light, the drift king and Tron, hosted alone: each one's main rule.</summary>
    public class NewModeTests
    {
        GameManager gm;
        NetworkPlayer player;

        [UnitySetUp]
        public IEnumerator HostInPlayground()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.HostLocal();
            yield return Wait.Until(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "player spawn");
            gm = GameManager.Instance;
            player = NetworkPlayer.Local;
        }

        [UnityTearDown]
        public IEnumerator Shutdown() => Wait.ShutDown();

        IEnumerator StartMode<T>() where T : GameMode
        {
            int index = gm.Modes.ToList().FindIndex(m => m is T);
            Assert.GreaterOrEqual(index, 0, $"{typeof(T).Name} is in the Playground");
            gm.SelectMode(index);
            player.ToggleReady();
            yield return Wait.Until(() => player.IsReady, 2f, "ready");
            gm.RequestStartMatch();
            Assert.IsInstanceOf<T>(gm.Mode);
            yield return Wait.Until(() => gm.State == GameState.Playing, 25f, "playing");
            yield return new WaitForSeconds(0.4f);
        }

        static void EndSoon(GameMode mode) =>
            typeof(GameMode).GetProperty(nameof(GameMode.TimeRemaining)).SetValue(mode, 0.05f);

        [UnityTest]
        public IEnumerator Paint_DrivingPaintsYourColourAndTheMostWins()
        {
            // first arena (Boya Fabrikasi): the spots below are clear there
            typeof(PaintMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is PaintMode), 0);
            yield return StartMode<PaintMode>();
            var mode = (PaintMode)gm.Mode;
            var net = PartyModeNet.Instance;
            Assert.IsTrue(player.TeamColorIs(PaintMode.PaintColor(1)), "the car wears its paint");
            int cell = mode.CellAt(player.transform.position);
            Assert.GreaterOrEqual(cell, 0, "the car starts on the floor");
            Vector3 start = player.transform.position;
            yield return Wait.Until(() => mode.PaintAt(start) == 1, 2f, "the floor under the car painted");
            Assert.AreEqual(0, mode.PaintAt(start + new Vector3(19.4f, 0f, 1.4f)), "not where it has not been");
            Vector3 elsewhere = mode.CellCenter(cell) + new Vector3(19.4f, 0.6f, 1.4f);
            player.Teleport(elsewhere, Quaternion.identity);
            yield return Wait.Until(() => mode.PaintAt(elsewhere) == 1, 3f, "painted where it went");
            Assert.AreEqual(1, mode.PaintAt(elsewhere + new Vector3(0.7f, 0f, 1.8f)), "the whole footprint, 2 x 4.5 m");
            Assert.AreEqual(0, mode.PaintAt(elsewhere + new Vector3(2.5f, 0f, 0f)), "and no wider");
            // two footprints of 9 m2: 36 texels each
            yield return Wait.Until(() => player.ModeValue >= 50, 2f, "the texels counted");
            Assert.Less(player.ModeValue, 400, "a footprint or two, not cells");
            var rank = mode.HudRank(player, gm.Players);
            Assert.AreEqual(Mathf.RoundToInt(player.ModeValue * 100f / mode.PaintableTexels), (int)rank.Value, "the share of the paintable floor");
            EndSoon(mode);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "the whistle");
            Assert.AreEqual(GameManager.WinPoints, player.Score, "the most paint wins");
        }

        // a straight run of open mask cells with open rows either side, on the first arena: its start cell and the cells it runs for (along +x)
        static (int cell, int cells) OpenLane(int needed)
        {
            var rows = Resources.Load<TextAsset>(PaintMode.MaskResourceFor("Map_Paint_Factory")).text.Replace("\r", "").Split('\n');
            const int side = PaintMode.ModelledCells;
            bool Open(int x, int z) => rows[z - 1][x] == '.' && rows[z][x] == '.' && rows[z + 1][x] == '.';
            for (int z = 2; z < side - 2; z++)
            for (int x = 2, run = 0; x < side - 2; x++)
            {
                run = Open(x, z) ? run + 1 : 0;
                if (run >= needed) return (z * side + x - run + 1, run);
            }
            Assert.Fail("no open lane in the paint factory's mask");
            return default;
        }

        // the car put along a line a physics step at a time (its height left to its springs); returns where it ended
        IEnumerator Drive(Vector3 from, Vector3 direction, float distance, float speed)
        {
            var body = player.GetComponent<Rigidbody>();
            var rotation = Quaternion.LookRotation(direction);
            var wait = new WaitForFixedUpdate();
            float step = speed * Time.fixedDeltaTime;
            int steps = Mathf.RoundToInt(distance / Mathf.Max(step, 0.01f));
            // at rest at the start, the run, at rest at the end
            for (int k = -25; k <= steps + 25; k++)
            {
                bool moving = k > 0 && k <= steps && speed > 0f;
                Vector3 at = from + direction * (Mathf.Clamp(k, 0, steps) * step);
                at.y = player.transform.position.y;
                player.transform.SetPositionAndRotation(at, rotation);
                Vector3 velocity = moving ? direction * speed : Vector3.zero;
                velocity.y = body.linearVelocity.y;
                body.linearVelocity = velocity;
                body.angularVelocity = Vector3.zero;
                yield return wait;
            }
        }

        [UnityTest]
        public IEnumerator Paint_AStraightDrivePaintsAStripAsWideAsTheFootprint_WhateverTheCar()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var paint = (PaintMode)gm.Modes.First(m => m is PaintMode);
            typeof(PaintMode).GetField("onlyArena", hidden).SetValue(paint, 0);
            // no bomb's splash in the sums
            typeof(PaintMode).GetField("maxBombs", hidden).SetValue(paint, -1);
            typeof(PaintMode).GetField("finaleSeconds", hidden).SetValue(paint, 0f);
            yield return StartMode<PaintMode>();
            var mode = (PaintMode)gm.Mode;
            var net = PartyModeNet.Instance;
            var reset = typeof(PaintMode).GetMethod("ResetPaint", hidden);
            var model = (NetworkVariable<byte>)typeof(NetworkPlayer).GetField("carModel", hidden).GetValue(player);
            var library = player.GetComponentInChildren<CarVisuals>(true).Library;
            int first = player.CarModel, second = first;
            for (int m = 0; m < library.Count && second == first; m++)
                if (library.Selectable(m) != first) second = library.Selectable(m);
            Assert.AreNotEqual(first, second, "two car models to compare");

            var (cell, _) = OpenLane(12);
            // two cells into the lane, 24 m along it
            Vector3 from = mode.CellCenter(cell + 2) + Vector3.up * 0.6f, along = Vector3.right;
            const float distance = 24f, speed = 20f;
            var painted = new float[2];
            for (int run = 0; run < 2; run++)
            {
                model.Value = (byte)(run == 0 ? first : second);
                player.Teleport(from, Quaternion.LookRotation(along));
                yield return new WaitForSeconds(1.2f);
                Assert.AreEqual(run == 0 ? first : second, player.DrivenModel, "the car model driven");
                yield return Drive(from, along, 0f, 0f);
                reset.Invoke(mode, new object[] { net });
                yield return Drive(from, along, 0f, 0f);
                yield return new WaitForSeconds(0.35f);
                int before = player.ModeValue;
                Assert.That(before * mode.TexelArea, Is.InRange(mode.FootprintWidth * mode.FootprintLength * 0.8f, mode.FootprintWidth * mode.FootprintLength * 1.6f),
                    "standing still: one footprint");
                yield return Drive(from, along, distance, speed);
                yield return new WaitForSeconds(0.35f);
                painted[run] = (player.ModeValue - before) * mode.TexelArea;
                Debug.Log($"[NewModeTests] paint strip, model {player.DrivenModel}: {painted[run]:F1} m2 over {distance} m (footprint {mode.FootprintWidth} m wide)");
                Assert.AreEqual(mode.FootprintWidth * distance, painted[run], mode.FootprintWidth * distance * 0.1f, "area = footprint width x distance");
                Assert.AreEqual(0, mode.PaintAt(from + along * (distance * 0.5f) + Vector3.forward * (mode.FootprintWidth * 0.5f + 0.8f)), "bare beside the strip");
                Assert.AreEqual(1, mode.PaintAt(from + along * (distance * 0.5f) + Vector3.forward * (mode.FootprintWidth * 0.5f - 0.3f)), "painted to the strip's edge");
            }
            Assert.AreEqual(painted[0], painted[1], mode.FootprintWidth * distance * 0.03f, "every car paints the same strip");
        }

        /// <summary>Not a check: a still of painted floor (strips, a crossing, a splash) to ArtSource/Renders/paint_voronoi_ingame.png. Run by name.</summary>
        [UnityTest, Explicit]
        public IEnumerator Paint_Picture()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var paint = (PaintMode)gm.Modes.First(m => m is PaintMode);
            typeof(PaintMode).GetField("onlyArena", hidden).SetValue(paint, 0);
            typeof(PaintMode).GetField("maxBombs", hidden).SetValue(paint, -1);
            yield return StartMode<PaintMode>();
            var mode = (PaintMode)gm.Mode;
            var grid = (PaintGrid)typeof(PaintMode).GetProperty("Grid", hidden).GetValue(mode);
            var (cell, _) = OpenLane(12);
            Vector3 middle = mode.CellCenter(cell + 6);
            // grid metres of the lane's middle
            float half = PaintMode.FineSide * grid.Texel * 0.5f, mx = middle.x - mode.Center.x + half, mz = middle.z - mode.Center.z + half;
            float hw = mode.FootprintWidth * 0.5f, hl = mode.FootprintLength * 0.5f;
            void Strip(Vector2 from, Vector2 to, byte colour, float bend)
            {
                Vector2 last = from;
                float lastYaw = Mathf.Atan2(to.x - from.x, to.y - from.y);
                for (int k = 1; k <= 60; k++)
                {
                    float t = k / 60f;
                    Vector2 at = Vector2.Lerp(from, to, t) + Vector2.Perpendicular(to - from).normalized * Mathf.Sin(t * Mathf.PI) * bend;
                    float yaw = Mathf.Atan2(at.x - last.x, at.y - last.y);
                    grid.StampSweep(mx + last.x, mz + last.y, lastYaw, mx + at.x, mz + at.y, yaw, hw, hl, colour);
                    last = at;
                    lastYaw = yaw;
                }
            }
            Strip(new Vector2(-16f, -1.5f), new Vector2(16f, 1.5f), 2, 0f);
            Strip(new Vector2(-12f, 3.5f), new Vector2(10f, -3.5f), 5, 2.2f);
            Strip(new Vector2(4f, -4f), new Vector2(15f, 3.5f), 3, -1.5f);
            grid.StampDisc(mx - 9f, mz - 1f, 3.2f, 7);
            player.Teleport(middle + new Vector3(-30f, 0.6f, 0f), Quaternion.identity);
            yield return new WaitForSeconds(0.5f);

            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 50f;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            cameraObject.transform.position = middle + new Vector3(1f, 15f, -6f);
            cameraObject.transform.LookAt(middle + new Vector3(0f, 0f, 0.5f));
            yield return null;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            string folder = System.IO.Path.GetFullPath("ArtSource/Renders");
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(folder + "/paint_voronoi_ingame.png", image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(cameraObject);
            target.Release();
        }

        [UnityTest]
        public IEnumerator RedLight_MovingOnRedSendsYouBack_TheFinishWins()
        {
            // first arena (straight strip): the teleport below is along z, off the road on the others
            typeof(RedLightMode).GetField("onlyArena", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(gm.Modes.First(m => m is RedLightMode), 0);
            yield return StartMode<RedLightMode>();
            var mode = (RedLightMode)gm.Mode;
            var net = PartyModeNet.Instance;
            Assert.AreEqual(RedLightMode.Green, net.Phase, "it starts on green");
            Vector3 start = player.transform.position;
            player.Teleport(start + new Vector3(0f, 0f, 60f), Quaternion.identity);
            // At worst a long first green, amber, a faked green and amber again: ~16 s.
            yield return Wait.Until(() => net.Phase == RedLightMode.Red, 20f, "red");
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(player.InputEnabled, "standing still on red is fine");
            player.Knock(player.transform.forward * 9f, 0f);
            yield return Wait.Until(() => !player.InputEnabled, 2f, "caught moving");
            yield return new WaitForSeconds(0.3f);
            Assert.Less(Vector3.Distance(player.transform.position, start), 4f, "sent back to the start");

            yield return Wait.Until(() => player.InputEnabled, 3f, "let go again");
            player.Teleport(mode.FinishPoint + Vector3.up * 0.6f, Quaternion.identity);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "over the line");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator Drift_SetsTheDriftSetup_ReportsCountAndTheMostWins()
        {
            yield return StartMode<DriftMode>();
            var mode = (DriftMode)gm.Mode;
            Assert.AreEqual(CarHandling.Drift, player.Car.Handling, "every car in the drift setup");
            // as a drift banks: combo first, then banked points (host caps a bank at the last combo it heard)
            float until = Time.realtimeSinceStartup + 3f;
            while (player.ModeValue != 800 && Time.realtimeSinceStartup < until)
            {
                player.ReportToMode(0, 800);
                yield return null;
                player.ReportToMode(800, 0);
                yield return null;
            }
            Assert.AreEqual(800, player.ModeValue, "the points counted");
            player.ReportToMode(10_000_000, 0);
            yield return new WaitForSeconds(0.3f);
            Assert.Less(player.ModeValue, 10_000, "an impossible jump is held back");
            EndSoon(mode);
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "the whistle");
            Assert.AreEqual(GameManager.WinPoints, player.Score);
        }

        [UnityTest]
        public IEnumerator Tron_StandingStillPutsTheLightOut()
        {
            yield return StartMode<TronMode>();
            yield return Wait.Until(() => !player.IsInWorld, 8f, "the light out");
            yield return Wait.Until(() => gm.State == GameState.RoundEnd, 3f, "nobody left");
            Assert.AreEqual(0, player.Score);
        }

        [UnityTest]
        public IEnumerator Tron_CrossingATrailBlowsYouUp()
        {
            yield return StartMode<TronMode>();
            var mode = (TronMode)gm.Mode;
            typeof(TronMode).GetField("slowSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(mode, 1000f);
            Vector3 a = mode.Center + new Vector3(0f, 0.6f, -20f);
            for (int k = 0; k < 6; k++)
            {
                player.Teleport(a + Vector3.forward * (4f * k), Quaternion.identity);
                yield return new WaitForSeconds(1.15f);
                Assert.IsTrue(player.IsInWorld, $"laying the trail, step {k}");
            }
            var net = PartyModeNet.Instance;
            Assert.GreaterOrEqual(net.TrailCount, 5, "the trail's points are out");
            player.Teleport(a + new Vector3(5f, 0f, 2f), Quaternion.Euler(0f, -90f, 0f));
            yield return new WaitForSeconds(1.15f);
            Assert.IsTrue(player.IsInWorld, "not touching it yet");
            player.Knock(Vector3.left * 10f, 0f);
            yield return Wait.Until(() => !player.IsInWorld, 2f, "blown up on the trail");
        }

        [UnityTest]
        public IEnumerator NewArenas_Pictures()
        {
            // Not a check: renders the new arenas to Library/PartyPreviews for a look.
            foreach (var mode in gm.Modes)
                if (mode is PaintMode or RedLightMode or DriftMode or TronMode) mode.ShowMap();
            yield return new WaitForSeconds(0.3f);
            string folder = System.IO.Path.GetFullPath("Library/PartyPreviews");
            System.IO.Directory.CreateDirectory(folder);
            var cameraObject = new GameObject("TestCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 2000f;
            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            void Shot(string name, Vector3 position, Vector3 lookAt)
            {
                cameraObject.transform.position = position;
                cameraObject.transform.LookAt(lookAt);
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = null;
                System.IO.File.WriteAllBytes($"{folder}/{name}.png", image.EncodeToPNG());
                UnityEngine.Object.Destroy(image);
            }
            var paint = ((PaintMode)gm.Modes.First(m => m is PaintMode)).Center;
            Shot("paint", paint + new Vector3(0f, 70f, -120f), paint);
            var red = (RedLightMode)gm.Modes.First(m => m is RedLightMode);
            Shot("redlight", red.FinishPoint + new Vector3(0f, 12f, -260f), red.FinishPoint + Vector3.up * 10f);
            Shot("redlight_watcher", red.FinishPoint + new Vector3(18f, 10f, -40f), red.FinishPoint + new Vector3(0f, 14f, 40f));
            var drift = ((DriftMode)gm.Modes.First(m => m is DriftMode)).Center;
            Shot("drift", drift + new Vector3(0f, 190f, -150f), drift);
            Shot("drift_close", drift + new Vector3(-30f, 8f, -110f), drift + new Vector3(20f, 0f, -85f));
            var tron = ((TronMode)gm.Modes.First(m => m is TronMode)).Center;
            Shot("tron", tron + new Vector3(0f, 80f, -130f), tron);
            RenderSettings.fog = fog;
            camera.targetTexture = null;
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(cameraObject);
        }
    }

    /// <summary>Three bots play each new mode for a while: no errors, and they get about.</summary>
    public class NewModeBotTests
    {
        [UnitySetUp]
        public IEnumerator Solo()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            SessionManager.Instance.StartSolo(3);
            yield return Wait.Until(() => NetworkPlayer.All.Count == 4 && GameManager.Instance.IsSpawned, 6f, "players");
        }

        [UnityTearDown]
        public IEnumerator Shutdown() => Wait.ShutDown();

        static IEnumerator Play<T>(float seconds, float minimumDistance) where T : GameMode
        {
            var gm = GameManager.Instance;
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is T));
            gm.RequestStartMatch();
            yield return Wait.Until(() => gm.State == GameState.Playing, 25f, "playing");
            var bots = NetworkPlayer.All.Where(p => p && p.IsBot).ToList();
            var start = bots.ToDictionary(b => b, b => b.transform.position);
            var furthest = bots.ToDictionary(b => b, _ => 0f);
            for (float t = 0f; t < seconds && gm.State == GameState.Playing; t += Time.deltaTime)
            {
                foreach (var b in bots)
                    if (b && b.IsInWorld) furthest[b] = Mathf.Max(furthest[b], Vector3.Distance(b.transform.position, start[b]));
                yield return null;
            }
            foreach (var b in bots)
                Debug.Log($"[NewModeBotTests] {typeof(T).Name} {b.DisplayName}: furthest {furthest[b]:F0} m, value {b.ModeValue}, in world {b.IsInWorld}");
            Assert.IsTrue(bots.Any(b => furthest[b] > minimumDistance), $"the bots get about in {typeof(T).Name}");
        }

        [UnityTest] public IEnumerator Bots_Paint() => Play<PaintMode>(12f, 25f);
        [UnityTest] public IEnumerator Bots_RedLight() => Play<RedLightMode>(14f, 30f);
        [UnityTest] public IEnumerator Bots_Drift() => Play<DriftMode>(14f, 60f);
        [UnityTest] public IEnumerator Bots_Tron() => Play<TronMode>(12f, 25f);
    }

    static class Wait
    {
        // game time like the modes' own: a slow frame doesn't eat the wait
        public static IEnumerator Until(Func<bool> condition, float timeout, string what)
        {
            float end = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        public static IEnumerator ShutDown()
        {
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                yield return Until(() => !NetworkManager.Singleton.IsListening, 5f, "shutdown");
            }
            SessionManager.LastError = null;
        }
    }
}
#endif
