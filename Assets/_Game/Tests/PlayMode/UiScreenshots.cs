#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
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

namespace CarParty.Tests
{
    /// <summary>Walks the menus by pressing buttons and saves each screen (the game camera with the UI over it) to Library/UiShots;
    /// also checks the menu ignores driving keys after a click and that a garage screen's page lines up with the pointer</summary>
    public class UiScreenshots
    {
        const int Width = 1920, Height = 1080;

        UIDocument document;
        PanelSettings original;
        RenderTexture target, view;
        Camera camera;
        GameUI ui;
        string folder;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            ui = UnityEngine.Object.FindFirstObjectByType<GameUI>();
            document = ui.GetComponent<UIDocument>();
            original = document.panelSettings;
            var copy = UnityEngine.Object.Instantiate(original);
            target = new RenderTexture(Width, Height, 24);
            copy.targetTexture = target;
            copy.clearColor = true;
            copy.colorClearValue = new Color(0f, 0f, 0f, 0f);
            document.panelSettings = copy;
            // the game camera draws at the shots' size, so the garage frames and the labels sit as on a 1080p screen
            var chase = UnityEngine.Object.FindFirstObjectByType<CarParty.Cameras.ChaseCamera>();
            camera = chase ? chase.GetComponent<Camera>() : Camera.main;
            view = new RenderTexture(Width, Height, 24);
            if (camera) camera.targetTexture = view;
            folder = Path.GetFullPath("Library/UiShots");
            Directory.CreateDirectory(folder);
            yield return null;
            yield return null;
            yield return WaitForGarage();
        }

        // the title's labels show once the camera holds the shot (the flat menu if the garage could not be built)
        IEnumerator WaitForGarage()
        {
            float end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end && !(ui.GarageMenuActive && ui.GarageSettled)) yield return null;
            for (int i = 0; i < 4; i++) yield return null;
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            if (document) document.panelSettings = original;
            if (camera) camera.targetTexture = null;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
            SessionManager.LastError = null;
        }

        VisualElement Root => document.rootVisualElement;

        Button FindButton(string text)
        {
            var roots = GameUI.DeviceRoot != null ? new[] { Root, GameUI.DeviceRoot } : new[] { Root };
            return roots.SelectMany(r => r.Query<Button>().ToList()).FirstOrDefault(b => b.text == text && b.resolvedStyle.display == DisplayStyle.Flex
                                                                && b.panel != null && IsShown(b));
        }

        static bool IsShown(VisualElement e)
        {
            for (var v = e; v != null; v = v.parent)
                if (v.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        IEnumerator Press(string text)
        {
            var button = FindButton(text);
            Assert.IsNotNull(button, $"a visible '{text}' button");
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = button;
                button.SendEvent(e);
            }
            yield return null;
            yield return null;
        }

        IEnumerator Shot(string name)
        {
            // WaitForEndOfFrame never comes in batch mode: wait a few frames for layout, then for the slide-in (GameUI.PlayIn)
            for (int i = 0; i < 3; i++) yield return null;
            float settled = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < settled) yield return null;
            var image = Read(target);
            if (camera && camera.targetTexture == view)
            {
                // the UI over the camera's picture
                var under = Read(view);
                if (name == "01_title") File.WriteAllBytes(Path.Combine(folder, name + "_camera.png"), under.EncodeToPNG());
                var top = image.GetPixels32();
                var back = under.GetPixels32();
                for (int i = 0; i < top.Length; i++)
                {
                    float a = top[i].a / 255f;
                    top[i] = new Color32((byte)Mathf.Min(255f, top[i].r + back[i].r * (1f - a)), (byte)Mathf.Min(255f, top[i].g + back[i].g * (1f - a)),
                        (byte)Mathf.Min(255f, top[i].b + back[i].b * (1f - a)), 255);
                }
                image.SetPixels32(top);
                UnityEngine.Object.Destroy(under);
            }
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
        }

        static Texture2D Read(RenderTexture from)
        {
            RenderTexture.active = from;
            var image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            return image;
        }

        IEnumerator Settle()
        {
            yield return null;
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end && ui.GarageMenuActive && !ui.GarageSettled) yield return null;
            for (int i = 0; i < 3; i++) yield return null;
        }

        // a button on the garage screen: its middle, shown on the game screen and mapped back, lands on it again
        void CheckScreenPointer()
        {
            if (!ui.GarageMenuActive || GameUI.DeviceRoot == null) return;
            var button = GameUI.DeviceRoot.Query<Button>().ToList().FirstOrDefault(b => b.panel != null && IsShown(b) && b.worldBound.width > 4f);
            Assert.IsNotNull(button, "a button on the screen's page");
            Vector2 middle = button.worldBound.center;
            Assert.IsTrue(ui.DevicePanelToScreen(middle, out var onScreen), "the button is in front of the camera");
            Assert.That(onScreen.x, Is.InRange(0f, Width).And.Not.NaN, "on the picture");
            var back = ui.DeviceScreenToPanel(new Vector2(onScreen.x, camera.pixelHeight - onScreen.y));
            Assert.Less(Vector2.Distance(back, middle), 3f, $"pointer maps back onto it ({back} vs {middle})");
            var picked = button.panel.Pick(back);
            Assert.IsTrue(picked == button || (picked != null && button.Contains(picked)), $"picking there finds '{button.text}', not {picked}");
            // nothing on the main overlay catches the pointer there
            var over = Root.panel.Pick(RuntimePanelUtils.ScreenToPanel(Root.panel, new Vector2(onScreen.x, Height - onScreen.y)));
            Assert.IsNull(over, $"the overlay lets it through, not {over?.name} [{string.Join(" ", over?.GetClasses() ?? Enumerable.Empty<string>())}] under {over?.parent?.name} [{string.Join(" ", over?.parent?.GetClasses() ?? Enumerable.Empty<string>())}]");
        }

        static IEnumerator WaitUntil(Func<bool> condition, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"Timed out waiting for {what}");
                yield return null;
            }
        }

        // a frame of a camera move under way, half a second in
        IEnumerator MidMove(string name)
        {
            float end = Time.realtimeSinceStartup + 0.45f;
            while (Time.realtimeSinceStartup < end) yield return null;
            if (ui.GarageMoving) yield return Shot(name);
        }

        [UnityTest]
        public IEnumerator MenuScreens()
        {
            yield return Shot("01_title");
            var set = ui.GarageSet;
            if (ui.GarageMenuActive && set)
            {
                Assert.IsTrue(set.Sited, "the garage stands on the free-roam ground");
                Assert.IsEmpty(set.FootprintClashes, "nothing of the map inside its walls");
                Debug.Log($"[UiShots] garage at {set.transform.position} yaw {set.transform.eulerAngles.y}, room {set.RoomBounds}");
            }
            yield return Press(Loc.T("ui.title.online"));
            yield return MidMove("02a_online_mid");
            yield return Settle();
            CheckScreenPointer();
            yield return Shot("02_online");
            yield return Press(Loc.T("ui.back"));
            yield return Settle();
            yield return Press(Loc.T("ui.title.garage"));
            yield return Settle();
            yield return Shot("03_garage");
            if (ui.GarageMenuActive)
            {
                yield return Press(Loc.T("ui.garage.rims"));
                yield return MidMove("03a_garage_mid");
                yield return Settle();
                yield return Shot("03b_garage_rims");
                yield return Press(Loc.T("ui.garage.hat"));
                yield return Settle();
                yield return Shot("03c_garage_hat");
            }
            yield return Press(Loc.T("ui.back"));
            yield return Settle();
            yield return Press(Loc.T("ui.title.settings"));
            yield return MidMove("04a_settings_mid");
            yield return Settle();
            if (!ui.GarageMenuActive) CheckScreenPointer();
            yield return Shot("04_settings");
            if (ui.GarageMenuActive)
            {
                // the chest from in front, a name on each drawer; one opens into its tray, back steps out to the chest
                yield return Press(Loc.T("ui.drawer.3"));
                yield return Settle();
                CheckScreenPointer();
                yield return Shot("04e_settings_drawer3");
                yield return Press(Loc.T("ui.back"));
                yield return Settle();
            }
            yield return Press(Loc.T("ui.back"));
            yield return Settle();
            yield return Press(Loc.T("ui.title.stats"));
            yield return Settle();
            yield return new WaitForSeconds(0.5f);
            yield return Shot("04b_stats");
            if (ui.GarageMenuActive)
            {
                ui.FocusTrophyForTest(0);
                yield return Settle();
                yield return Shot("04f_trophy");
                // the whole wall with every tier on it, then a diamond and a gold close up
                ui.ShowAllTrophiesForTest(true);
                ui.FocusTrophyForTest(-1);
                yield return Settle();
                yield return Shot("04g_trophies_all");
                ui.FocusTrophyForTest("mode_wins_all");
                yield return Settle();
                yield return Shot("04h_trophy_diamond");
                ui.FocusTrophyForTest("round_wins_100");
                yield return Settle();
                yield return Shot("04i_trophy_gold");
                ui.ShowAllTrophiesForTest(false);
                yield return Press(Loc.T("ui.back"));
                yield return Settle();
            }
            yield return Press(Loc.T("ui.back"));
            yield return Settle();
            yield return Press(Loc.T("ui.title.quit"));
            yield return Settle();
            yield return Shot("04c_quit");
            yield return Press(Loc.T("ui.back"));
            yield return Settle();

            // free drive: out through the roller door onto the ground; the menu again flies back in and the car is on the lift
            if (ui.GarageMenuActive && set && set.OnFreeRoam)
            {
                var car = UnityEngine.Object.FindFirstObjectByType<CarParty.Cars.LocalCarDriver>().transform;
                Assert.Less((car.position - set.CarLift.position).magnitude, 1f, "the car is on the garage's lift");
                yield return Press(Loc.T("ui.title.freedrive"));
                yield return MidMove("04g_freedrive_mid");
                yield return WaitUntil(() => !ui.GarageMenuActive, 14f, "the drive out");
                Assert.IsFalse(set.RoomBounds.Contains(car.position), $"the car drove out of the garage ({car.position})");
                yield return Shot("04d_freedrive");
                ui.OpenMenu();
                yield return null;
                yield return MidMove("04h_return_mid");
                yield return WaitForGarage();
                Assert.IsTrue(ui.GarageMenuActive, "the menu opens the garage again");
                Assert.Less((car.position - set.CarLift.position).magnitude, 1.5f, "and the car is on the lift again");
                yield return Shot("04i_back_in");
            }

            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "room");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("05_room");
            yield return Press(Loc.T("ui.room.garage"));
            yield return Shot("06_room_garage");
            yield return Press("▶");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("07_room_garage_next");
            yield return Press(Loc.T("ui.room.backtoroom"));
            yield return Shot("08_room_back");
        }

        [UnityTest]
        public IEnumerator SoloAndMatchScreens()
        {
            yield return Press(Loc.T("ui.title.solo"));
            yield return WaitUntil(() => NetworkPlayer.All.Count == 4, 6f, "bots");
            yield return new WaitForSeconds(0.3f);
            yield return Shot("10_solo_room");
            var gm = GameManager.Instance;
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is CopsAndRobbersMode));
            yield return new WaitForSeconds(0.2f);
            yield return Shot("11_solo_room_mode");
            yield return Press(Loc.T("room.start"));
            yield return new WaitForSeconds(1f);
            yield return Shot("12_countdown");
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            yield return new WaitForSeconds(1f);
            yield return Shot("13_hud");
            UnityEngine.Object.FindFirstObjectByType<GameUI>().OpenMenu();
            yield return Shot("14_pause");
        }

        [UnityTest]
        public IEnumerator MutatorScreens()
        {
            yield return Press(Loc.T("ui.title.solo"));
            yield return WaitUntil(() => NetworkPlayer.All.Count == 4, 6f, "bots");
            var gm = GameManager.Instance;
            var rules = gm.Rules;
            rules.Mutators = (byte)MatchRules.MutatorChance.Always;
            gm.SetRules(rules);
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is BombMode));
            yield return new WaitForSeconds(0.2f);
            yield return Press(Loc.T("room.start"));
            yield return WaitUntil(() => gm.State == GameState.Countdown, 20f, "countdown");
            Assert.AreNotEqual(RoundMutator.None, gm.Mutator);
            yield return new WaitForSeconds(0.9f);
            yield return Shot("30_twist_card");
            yield return WaitUntil(() => gm.StateTimeRemaining < gm.CountdownSeconds - 0.8f, 10f, "3-2-1");
            yield return Shot("31_twist_countdown");
            yield return WaitUntil(() => gm.State == GameState.Playing, 10f, "playing");
            yield return Shot("32_twist_round_start");
            yield return new WaitForSeconds(2.6f);
            yield return Shot("33_twist_chip");
        }

        [UnityTest]
        public IEnumerator RoundEndScreen()
        {
            yield return Press(Loc.T("ui.title.solo"));
            yield return WaitUntil(() => NetworkPlayer.All.Count == 4, 6f, "bots");
            var gm = GameManager.Instance;
            var rules = gm.Rules;
            rules.Goals = 1;
            gm.SetRules(rules);
            gm.SelectMode(gm.Modes.ToList().FindIndex(m => m is FootballMode));
            gm.RequestStartMatch();
            yield return WaitUntil(() => gm.State == GameState.Playing, 20f, "playing");
            var mode = (FootballMode)gm.Mode;
            var ball = GameObject.Find("Ball").GetComponent<Rigidbody>();
            float side = NetworkPlayer.Local.Badge == FootballMode.RedTeam ? 1f : -1f;
            ball.position = mode.Field.TransformPoint(new Vector3(side * (mode.GoalLine + 2f), 1.6f, 0f));
            ball.linearVelocity = Vector3.zero;
            yield return WaitUntil(() => gm.State == GameState.RoundEnd, 3f, "goal");
            yield return new WaitForSeconds(0.9f);
            yield return Shot("15_round_end");
        }

        [UnityTest]
        public IEnumerator GarageButtons_DontTakeTheDrivingKeys()
        {
            // a focused button would be pressed again by Space (the handbrake) and moved by the arrow keys
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "room");
            yield return WaitUntil(() => FindButton(Loc.T("ui.room.garage")) != null, 15f, "the room's garage button");
            yield return Press(Loc.T("ui.room.garage"));
            yield return Press("▶");
            var focusable = Root.Query<Button>().ToList().Where(b => b.focusable).Select(b => b.text).ToList();
            Assert.IsEmpty(focusable, "no button can take the keyboard focus");
        }
    }
}
#endif
