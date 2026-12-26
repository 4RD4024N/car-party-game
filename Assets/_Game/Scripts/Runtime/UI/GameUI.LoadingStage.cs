using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    // the match loading screen: the mode's own little scene (cars move as their machines load), the full rules and keys,
    // and ENTER to say "ready"; the round starts when everyone has, or ReadyWait after the last one loaded
    public partial class GameUI
    {
        Loading.LoadingStage loadingStage;
        GlyphText loadingHowTo, loadingModeKeys;
        Label loadingReady;
        readonly List<Loading.LoadingStage.Player> stagePlayers = new();
        string howToShown, stageReadyShown;

        void BuildLoadingStage(VisualElement panel, VisualElement after)
        {
            loadingStage = new Loading.LoadingStage();
            panel.Insert(panel.IndexOf(after) + 1, loadingStage);
            loadingHowTo = new GlyphText();
            loadingHowTo.AddToClassList("loading-howto");
            loadingModeKeys = new GlyphText();
            loadingModeKeys.AddToClassList("loading-keys");
            loadingReady = Text("", "loading-ready");
            Show(loadingStage, false);
            Show(loadingHowTo, false);
            Show(loadingModeKeys, false);
            Show(loadingReady, false);
        }

        // after loadingRule / loadingKeys / loadingTitle are in the panel
        void PlaceLoadingStageText(VisualElement panel)
        {
            panel.Insert(panel.IndexOf(loadingRule) + 1, loadingHowTo);
            panel.Insert(panel.IndexOf(loadingKeys) + 1, loadingModeKeys);
            panel.Insert(panel.IndexOf(loadingTitle) + 1, loadingReady);
        }

        void RefreshLoadingStage(GameManager gm, bool shown)
        {
            Show(loadingStage, shown);
            Show(loadingHowTo, shown);
            Show(loadingReady, shown);
            ListenForReady(shown);
            if (!shown)
            {
                Show(loadingModeKeys, false);
                return;
            }
            var mode = gm.Mode;
            int token = gm.MapToken;
            string modeName = mode ? mode.GetType().Name : string.Empty;
            var accent = mode ? ModeCard.LookOf(mode).color : new Color(1f, 0.78f, 0.17f);

            stagePlayers.Clear();
            var local = NetworkPlayer.Local;
            foreach (var p in NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot))
                stagePlayers.Add(new Loading.LoadingStage.Player
                {
                    name = p.DisplayName, color = p.Color, progress = p.LoadProgress(token),
                    ready = gm.IsReadyToPlay(p), local = p == local,
                });
            loadingStage.Refresh(modeName, accent, token, stagePlayers);

            // the whole rules, not just the goal: there is time to read them here
            string howTo = mode ? mode.Instructions : string.Empty;
            if (howToShown != howTo)
            {
                howToShown = howTo;
                loadingHowTo.Template = howTo;
            }
            loadingModeKeys.Key = ModeIntro.KeysKey(mode);
            Show(loadingModeKeys, !loadingModeKeys.IsEmpty);

            if (readyToken != token)
            {
                // another map: its rules are to be read too
                readyToken = token;
                readyPressed = false;
            }
            bool meReady = local && gm.IsReadyToPlay(local);
            if (!meReady && local) SendReady(gm);

            int waiting = 0;
            foreach (var p in stagePlayers) if (!p.ready) waiting++;
            float left = gm.ReadyWaitRemaining;
            string text;
            if (!meReady) text = Loc.T("ui.loading.ready.press");
            else if (waiting > 0) text = Loc.T("ui.loading.ready.waiting", ("a", waiting));
            else text = Loc.T("ui.loading.ready.go");
            if (left >= 0f && waiting > 0) text += "   ·   " + Loc.T("ui.loading.ready.auto", ("a", Mathf.CeilToInt(left)));
            if (stageReadyShown != text)
            {
                stageReadyShown = text;
                SetText(loadingReady, text);
            }
            loadingReady.EnableInClassList("loading-ready--done", meReady);
            // a slow pulse while it waits for this player's key
            loadingReady.style.scale = meReady ? new Scale(Vector2.one)
                : new Scale(Vector2.one * (1f + 0.035f * Mathf.Sin(Time.unscaledTime * 4f)));
        }

        // a key press as the input system hears it, not as a frame happens to find it: loading has frames long enough for the key to go
        // down and up in one of them
        InputAction readyKey;
        bool readyPressed, readyScreen;
        int readyToken = -1;
        float nextReadySend;
        const float ReadyResend = 0.4f;

        void ListenForReady(bool on)
        {
            if (on == readyScreen) return;
            readyScreen = on;
            readyPressed = false;
            nextReadySend = 0f;
            if (!on)
            {
                readyKey?.Disable();
                return;
            }
            // a cursor left in one of the room's text boxes would take every ENTER here
            if (ChatFocused) CloseChat();
            if (PlateFocused) ClosePlateField();
            if (ModeSearchFocused) CloseModeSearch();
            if (readyKey == null)
            {
                readyKey = new InputAction("ReadyToPlay", InputActionType.Button);
                readyKey.AddBinding("<Keyboard>/enter");
                readyKey.AddBinding("<Keyboard>/numpadEnter");
                readyKey.AddBinding("<Gamepad>/buttonSouth");
                // over the pause menu it is that menu's own key
                readyKey.performed += _ => readyPressed |= !menuOpen && Application.isFocused;
            }
            readyKey.Enable();
        }

        // said again until the host's list has this player: one that comes before the host is on this map is not counted
        void SendReady(GameManager gm)
        {
            if (!readyPressed || Time.unscaledTime < nextReadySend) return;
            nextReadySend = Time.unscaledTime + ReadyResend;
            gm.PressReadyToPlay();
        }
    }
}
