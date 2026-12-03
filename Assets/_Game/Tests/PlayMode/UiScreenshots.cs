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
    /// <summary>
    /// Walks the menus by pressing their buttons and saves each screen to Library/UiShots (the UI drawn into a texture,
    /// over black), to look the layout over. Also checks the menu doesn't react to driving keys after a click.
    /// </summary>
    public class UiScreenshots
    {
        const int Width = 1920, Height = 1080;

        UIDocument document;
        PanelSettings original;
        RenderTexture target;
        string folder;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            yield return SceneManager.LoadSceneAsync("Playground");
            yield return null;
            document = UnityEngine.Object.FindFirstObjectByType<GameUI>().GetComponent<UIDocument>();
            original = document.panelSettings;
            var copy = UnityEngine.Object.Instantiate(original);
            target = new RenderTexture(Width, Height, 24);
            copy.targetTexture = target;
            copy.clearColor = true;
            copy.colorClearValue = new Color(0.08f, 0.09f, 0.12f);
            document.panelSettings = copy;
            folder = Path.GetFullPath("Library/UiShots");
            Directory.CreateDirectory(folder);
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Teardown()
        {
            if (document) document.panelSettings = original;
            if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
            {
                SessionManager.Instance.LeaveRoom();
                float end = Time.realtimeSinceStartup + 5f;
                while (NetworkManager.Singleton.IsListening && Time.realtimeSinceStartup < end) yield return null;
            }
            SessionManager.LastError = null;
        }

        VisualElement Root => document.rootVisualElement;

        Button FindButton(string text) =>
            Root.Query<Button>().ToList().FirstOrDefault(b => b.text == text && b.resolvedStyle.display == DisplayStyle.Flex
                                                                && b.panel != null && IsShown(b));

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
            // (WaitForEndOfFrame never comes in batch mode; a few frames let the panel lay out and draw.) Then a
            // moment for panels and pages to finish sliding in (GameUI.PlayIn, the title's buttons the longest).
            for (int i = 0; i < 3; i++) yield return null;
            float settled = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < settled) yield return null;
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            UnityEngine.Object.Destroy(image);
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

        [UnityTest]
        public IEnumerator MenuScreens()
        {
            yield return Shot("01_title");
            yield return Press(Loc.T("ui.title.online"));
            yield return Shot("02_online");
            yield return Press(Loc.T("ui.back"));
            yield return Press(Loc.T("ui.title.garage"));
            yield return Shot("03_garage");
            yield return Press(Loc.T("ui.back"));
            yield return Press(Loc.T("ui.title.settings"));
            yield return Shot("04_settings");
            yield return Press(Loc.T("ui.back"));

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

        // A round with a twist: the card's plate, the banner under 3-2-1 and a moment into the round, the chip after.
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

        // A round's end: the winner's banner, the standings, the confetti (a goal in a one-goal football round).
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
            // After clicking a garage button, a focused button would be "pressed" again by Space (the handbrake) and
            // moved between by the arrow keys while driving.
            SessionManager.Instance.HostLocal();
            yield return WaitUntil(() => NetworkPlayer.Local && GameManager.Instance.IsSpawned, 5f, "room");
            // The room's panel shows once its park (a scene of its own) is in.
            yield return WaitUntil(() => FindButton(Loc.T("ui.room.garage")) != null, 15f, "the room's garage button");
            yield return Press(Loc.T("ui.room.garage"));
            yield return Press("▶");
            var focusable = Root.Query<Button>().ToList().Where(b => b.focusable).Select(b => b.text).ToList();
            Assert.IsEmpty(focusable, "no button can take the keyboard focus");
        }
    }
}
#endif
