using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    // the match loading screen (Loading.MatchLoading): the map's picture, the round in three lines, everyone's progress, and ENTER to
    // say "ready"; the round starts when everyone has, or ReadyWait after the last one loaded
    public partial class GameUI
    {
        Loading.MatchLoading matchLoading;
        readonly List<Loading.LoadingStage.Player> stagePlayers = new();

        void BuildLoadingStage(VisualElement panel)
        {
            matchLoading = new Loading.MatchLoading();
            matchLoading.ReadyClicked += () => readyPressed |= readyScreen && !menuOpen;
            Show(matchLoading, false);
            panel.Add(matchLoading);
        }

        void RefreshLoadingStage(GameManager gm, bool shown)
        {
            Show(matchLoading, shown);
            ListenForReady(shown);
            if (!shown)
            {
                matchLoading.Leave();
                return;
            }
            var mode = gm.Mode;
            int token = gm.MapToken;

            stagePlayers.Clear();
            var local = NetworkPlayer.Local;
            foreach (var p in NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot))
                stagePlayers.Add(new Loading.LoadingStage.Player
                {
                    name = p.DisplayName, color = p.OwnColor, progress = p.LoadProgress(token),
                    ready = gm.IsReadyToPlay(p), local = p == local,
                });

            if (readyToken != token)
            {
                // another map: its rules are to be read too
                readyToken = token;
                readyPressed = false;
            }
            bool meReady = local && gm.IsReadyToPlay(local);
            if (!meReady && local) SendReady(gm);
            matchLoading.Refresh(mode, mode ? mode.MapNameKey : null, token, stagePlayers, meReady, gm.ReadyWaitRemaining);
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
