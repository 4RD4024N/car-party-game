using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Controls;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Gamepad menu navigation with its own focus frame (UI Toolkit focus would fight car keys) and the emote wheel.</summary>
    public partial class GameUI
    {
        const float PadRepeatFirst = 0.35f, PadRepeat = 0.14f;
        static readonly string[] EmoteDirs = { "up", "right", "down", "left" };

        VisualElement padFocus, padScope;
        // where the focus was: a list built again under it (a mode ticked) keeps the place, not the first item
        Vector2 padFocusAt;
        bool padFocusKept;
        int padFocusLostFrame;
        float padNextMove;
        Vector2 padLastDir;
        VisualElement emoteWheel;
        readonly VisualElement[] emoteSlots = new VisualElement[4];
        int emotePick = -1;

        void BuildPad()
        {
            emoteWheel = With(new VisualElement(), "emote-wheel");
            emoteWheel.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < emoteSlots.Length && i < NetworkPlayer.Emotes.Length; i++)
            {
                var slot = With(new VisualElement(), "emote-slot", "emote-slot--" + EmoteDirs[i]);
                var icon = With(new VisualElement(), "emote-icon");
                var texture = Resources.Load<Texture2D>($"Emotes/{NetworkPlayer.Emotes[i]}");
                if (texture) icon.style.backgroundImage = texture;
                slot.Add(icon);
                emoteWheel.Add(slot);
                emoteSlots[i] = slot;
            }
            foreach (var e in emoteWheel.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            Show(emoteWheel, false);
            root.Add(emoteWheel);
        }

        void RefreshPad()
        {
            // arrow keys work a garage screen's page the same way
            bool keysMode = garageActive && page != Page.Title && menuKeys && !PadInput.Active;
            bool padMode = PadInput.Active || keysMode;
            root.EnableInClassList("pad-mode", padMode);
            deviceRoot?.EnableInClassList("pad-mode", padMode);
            RefreshEmoteWheel();
            TabKeys();

            var scope = padMode ? ActivePadScope() : null;
            if (scope == null)
            {
                SetPadFocus(null);
                padScope = null;
                return;
            }
            var pad = keysMode ? null : Gamepad.current;
            var keys = Keyboard.current;
            // on-screen keyboard up: B leaves the box
            if (scope.panel?.focusController?.focusedElement is TextField typingIn)
            {
                if (pad != null && pad.buttonEast.wasPressedThisFrame) typingIn.Blur();
                return;
            }
            var items = PadTargets(scope);
            if (scope != padScope || padFocus == null)
            {
                padScope = scope;
                SetPadFocus(DefaultPadFocus(scope, items));
            }
            else if (!items.Contains(padFocus))
            {
                // what took its place has no size until the next layout
                if (padFocusLostFrame == 0) padFocusLostFrame = Time.frameCount;
                if (padFocusKept && Time.frameCount - padFocusLostFrame < 3) return;
                SetPadFocus(padFocusKept && items.Count > 0
                    ? items.OrderBy(e => (e.worldBound.center - padFocusAt).sqrMagnitude).First() : DefaultPadFocus(scope, items));
            }
            if (padFocus != null)
            {
                padFocusAt = padFocus.worldBound.center;
                padFocusKept = true;
                padFocusLostFrame = 0;
            }

            Vector2 dir = pad != null ? PadDirection(pad) : KeyDirection(keys);
            if (dir != Vector2.zero && padFocus != null)
            {
                if (Mathf.Abs(dir.x) > 0.5f && NudgeSlider(padFocus, dir.x)) { }
                else
                {
                    var next = NearestPadTarget(items, padFocus, dir);
                    if (next != null) SetPadFocus(next);
                }
            }
            bool submit = pad != null ? pad.buttonSouth.wasPressedThisFrame
                : keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
            if (submit && padFocus != null) PadPress(padFocus);
            if (pad == null) return;
            if (pad.buttonEast.wasPressedThisFrame) PadBack();
            else if (pad.leftShoulder.wasPressedThisFrame) StepTabs(-1);
            else if (pad.rightShoulder.wasPressedThisFrame) StepTabs(1);
            else if (pad.leftTrigger.wasPressedThisFrame) StepSubTabs(-1);
            else if (pad.rightTrigger.wasPressedThisFrame) StepSubTabs(1);
        }

        // Q and E step along the open screen's bar of tabs, Tab along the choices under it (the car editor reads its own: EditorInput)
        void TabKeys()
        {
            var keys = Keyboard.current;
            if (keys == null || !menuOpen || IntroPlaying || KeyBindings.Busy || EditorUp || garageActive && GarageBusy) return;
            int step = keys.qKey.wasPressedThisFrame ? -1 : keys.eKey.wasPressedThisFrame ? 1 : 0;
            int sub = keys.tabKey.wasPressedThisFrame ? keys.shiftKey.isPressed ? -1 : 1 : 0;
            if (step == 0 && sub == 0) return;
            if (ChatFocused || root.panel?.focusController?.focusedElement is TextField
                || deviceRoot?.panel?.focusController?.focusedElement is TextField) return;
            if (step != 0) StepTabs(step);
            else StepSubTabs(sub);
        }

        // the car's editor has the screen, in the menu garage or in the room
        bool EditorUp => RoomEditorOpen || garageActive && page == Page.Garage;

        /// <summary>The key at an end of a bar of tabs, as the device in use has it.</summary>
        static GlyphText BarKey(int step) => With(new GlyphText(step < 0 ? "{TabPrev}" : "{TabNext}"), "bar-key");

        static Vector2 KeyDirection(Keyboard keys)
        {
            if (keys == null) return Vector2.zero;
            if (keys.upArrowKey.wasPressedThisFrame) return Vector2.up;
            if (keys.downArrowKey.wasPressedThisFrame) return Vector2.down;
            if (keys.leftArrowKey.wasPressedThisFrame) return Vector2.left;
            if (keys.rightArrowKey.wasPressedThisFrame) return Vector2.right;
            return Vector2.zero;
        }

        VisualElement ActivePadScope()
        {
            // the garage's title is worked by GameUI.MenuGarage (labels in the 3D scene), its quit question here
            // the trophy shelf is worked by GameUI.Trophies until its screen has the camera
            var menu = garageActive && page == Page.Stats && !StatsScreenFocused ? null : mainMenu;
            // the car's editor works its own tiles (EditorInput)
            foreach (var panel in new[] { resultsPanel, pausePanel, RoomEditorOpen ? null : roomPanel, quitPlate, menu, garageActive ? null : titleScreen })
                if (panel != null && IsShownOnScreen(panel)) return panel;
            return null;
        }

        static bool IsShownOnScreen(VisualElement e)
        {
            for (var v = e; v != null; v = v.parent)
                if (v.resolvedStyle.display == DisplayStyle.None || !v.visible) return false;
            return e.worldBound.width > 1f && e.worldBound.height > 1f;
        }

        static List<VisualElement> PadTargets(VisualElement scope)
        {
            var list = new List<VisualElement>();
            scope.Query<VisualElement>().ForEach(e =>
            {
                if (e is not (Button or Slider or SliderInt or TextField or Toggle)) return;
                if (!e.enabledInHierarchy || !IsShownOnScreen(e)) return;
                // sub-elements of a slider are not targets
                if (e.parent != null && e.GetFirstAncestorOfType<Slider>() != null && e is not Slider) return;
                list.Add(e);
            });
            return list;
        }

        VisualElement DefaultPadFocus(VisualElement scope, List<VisualElement> items)
        {
            if (items.Count == 0) return null;
            if (scope == roomPanel)
            {
                // a page: its first choice, not the button that leaves it
                if (roomDrawerOpen)
                    return items.FirstOrDefault(e => e.ClassListContains("mode-card") || e.ClassListContains("preset-card"))
                           ?? items.FirstOrDefault(e => roomDrawer.Contains(e)) ?? items[0];
                if (startButton != null && items.Contains(startButton)) return startButton;
                if (readyButton != null && items.Contains(readyButton)) return readyButton;
                if (items.Contains(summaryModesOpen)) return summaryModesOpen;
            }
            // the settings: the first row, not the way out or a tab (LB / RB work those)
            if (scope == mainMenu && page == Page.Settings)
                return items.FirstOrDefault(e => tabPage.Contains(e) && !e.ClassListContains("tab")) ?? items[0];
            return items.FirstOrDefault(e => e.ClassListContains("btn-primary")) ?? items[0];
        }

        void SetPadFocus(VisualElement target)
        {
            if (padFocus == target) return;
            padFocus?.RemoveFromClassList("pad-focus");
            padFocus = target;
            padFocusKept = false;
            padFocusLostFrame = 0;
            if (padFocus == null) return;
            padFocus.AddToClassList("pad-focus");
            padFocus.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(padFocus);
        }

        Vector2 PadDirection(Gamepad pad)
        {
            Vector2 raw = pad.dpad.ReadValue();
            Vector2 stick = pad.leftStick.ReadValue();
            if (raw.sqrMagnitude < 0.25f && stick.sqrMagnitude > 0.36f) raw = stick;
            Vector2 dir = raw.sqrMagnitude < 0.25f ? Vector2.zero
                : Mathf.Abs(raw.x) > Mathf.Abs(raw.y) ? new Vector2(Mathf.Sign(raw.x), 0f) : new Vector2(0f, Mathf.Sign(raw.y));
            float now = Time.unscaledTime;
            if (dir == Vector2.zero)
            {
                padLastDir = Vector2.zero;
                return Vector2.zero;
            }
            if (dir != padLastDir)
            {
                padLastDir = dir;
                padNextMove = now + PadRepeatFirst;
                return dir;
            }
            if (now < padNextMove) return Vector2.zero;
            padNextMove = now + PadRepeat;
            return dir;
        }

        // screen space, up is -y; off-axis distance counts double
        static VisualElement NearestPadTarget(List<VisualElement> items, VisualElement from, Vector2 dir)
        {
            Vector2 at = from.worldBound.center;
            Vector2 way = new(dir.x, -dir.y);
            VisualElement best = null;
            float bestCost = float.MaxValue;
            foreach (var e in items)
            {
                if (e == from) continue;
                Vector2 d = e.worldBound.center - at;
                float along = Vector2.Dot(d, way);
                if (along < 4f) continue;
                float across = Mathf.Abs(way.x != 0f ? d.y : d.x);
                float cost = along + across * 2f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = e;
                }
            }
            return best;
        }

        const float NudgeSeconds = 0.14f;
        Slider nudged;
        float nudgeTo, nudgeSet, nudgeSpeed;

        // a press moves the handle on by a step: it slides there, a mouse taking hold of it ends that
        void TickNudge()
        {
            if (nudged == null) return;
            if (nudged.panel == null || !Mathf.Approximately(nudged.value, nudgeSet))
            {
                nudged = null;
                return;
            }
            nudgeSet = Mathf.MoveTowards(nudgeSet, nudgeTo, nudgeSpeed * Time.unscaledDeltaTime);
            nudged.value = nudgeSet;
            if (nudgeSet == nudgeTo) nudged = null;
        }

        bool NudgeSlider(VisualElement e, float x)
        {
            switch (e)
            {
                case Slider slider:
                    float from = nudged == slider ? nudgeTo : slider.value;
                    float to = Mathf.Clamp(from + Mathf.Sign(x) * (slider.highValue - slider.lowValue) / 20f, slider.lowValue, slider.highValue);
                    // the stage's own clock writes this one every frame
                    if (slider == stageTime)
                    {
                        slider.value = to;
                        return true;
                    }
                    nudged = slider;
                    nudgeTo = to;
                    nudgeSet = slider.value;
                    nudgeSpeed = Mathf.Abs(to - nudgeSet) / NudgeSeconds;
                    SoundBank.PlayUi(SoundBank.UiTick, 0.4f);
                    return true;
                case SliderInt sliderInt:
                    sliderInt.value = Mathf.Clamp(sliderInt.value + (int)Mathf.Sign(x), sliderInt.lowValue, sliderInt.highValue);
                    return true;
                default:
                    return false;
            }
        }

        void PadPress(VisualElement e)
        {
            switch (e)
            {
                case Button button:
                    using (var submit = NavigationSubmitEvent.GetPooled())
                    {
                        submit.target = button;
                        button.SendEvent(submit);
                    }
                    break;
                case Toggle toggle:
                    toggle.value = !toggle.value;
                    break;
                case TextField field:
                    field.Focus();
                    ShowOnScreenKeyboard(field);
                    break;
            }
        }

        static void ShowOnScreenKeyboard(TextField field)
        {
            if (!SteamBootstrap.IsReady) return;
            try
            {
                // looked up by name, newer than some Steamworks builds
                var utils = System.AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("Steamworks.SteamUtils", false)).FirstOrDefault(t => t != null);
                var show = utils?.GetMethods().FirstOrDefault(m => m.Name == "ShowFloatingGamepadTextInput" && m.GetParameters().Length == 5);
                if (show == null) return;
                var box = field.worldBound;
                var singleLine = System.Enum.ToObject(show.GetParameters()[0].ParameterType, 0);
                show.Invoke(null, new object[] { singleLine, (int)box.x, (int)box.y, (int)box.width, (int)box.height });
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[CarParty] On-screen keyboard: {e.Message}");
            }
        }

        void PadBack()
        {
            if (padScope == pausePanel || padScope == roomPanel || padScope == quitPlate
                || padScope == mainMenu && !(garageActive && GarageBusy) && (garageActive || page != Page.Title))
                PlayBackSound();
            if (padScope == pausePanel)
            {
                if (pauseSettingsOpen) ShowPauseSettings(false);
                else menuOpen = false;
            }
            else if (padScope == roomPanel)
            {
                if (roomDrawerOpen) CloseRoomDrawer();
                else menuOpen = false;
            }
            else if (padScope == mainMenu)
            {
                if (garageActive) GarageBackStep();
                else ShowPage(Page.Title);
            }
            else if (padScope == quitPlate) CancelQuit();
        }

        // the room's bar in order: the room itself, its pages, the car last (its editor takes the whole screen and the same keys)
        static readonly RoomTab[] RoomPages = { RoomTab.Modes, RoomTab.Rules, RoomTab.Settings, RoomTab.Garage };

        void StepTabs(int step)
        {
            if (view == View.Room && menuOpen)
            {
                int at = roomDrawerOpen ? System.Array.IndexOf(RoomPages, roomTab) + 1 : 0;
                int next = Mathf.Clamp(at + step, 0, RoomPages.Length);
                if (next == at) return;
                if (next == 0) CloseRoomDrawer();
                else OpenRoomTab(RoomPages[next - 1]);
            }
            else if (view == View.Main && page == Page.Online)
                SelectTab((Tab)(((int)tab + step + TabNames.Length) % TabNames.Length));
            else if (view == View.Main && page == Page.Settings && settingsDrawer >= 0)
                OpenDrawer((settingsDrawer + step + DrawerKeys.Length) % DrawerKeys.Length);
            else return;
            SoundBank.PlayUi(SoundBank.UiClick, 0.5f);
            SetPadFocus(null);
        }

        // the groups over the room's modes, camera / pad / keys in the settings
        void StepSubTabs(int step)
        {
            if (ControlTabsShown)
            {
                PickControls((settingsControls + step + ControlKeys.Length) % ControlKeys.Length);
                SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
                return;
            }
            if (view != View.Room || !menuOpen || !roomDrawerOpen || roomTab != RoomTab.Modes) return;
            roomModeFilter = (roomModeFilter + step + ModeFilterKeys.Length) % ModeFilterKeys.Length;
            modesSignature = null;
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            SetPadFocus(null);
        }

        void RefreshEmoteWheel()
        {
            var local = NetworkPlayer.Local;
            bool can = local && !menuOpen && !ChatFocused && !IntroPlaying && view is View.Room or View.Match;
            bool open = can && PadInput.UpHeld;
            if (open && emoteWheel.style.display == DisplayStyle.None) emotePick = -1;
            Show(emoteWheel, open);
            if (open)
            {
                // last direction holds, so releasing the stick early still picks it
                int quarter = PadInput.RightStickQuarter;
                if (quarter >= 0) emotePick = quarter;
                for (int i = 0; i < emoteSlots.Length; i++)
                    emoteSlots[i]?.EnableInClassList("emote-slot--picked", i == emotePick);
            }
            else if (PadInput.UpLetGoAfterHold)
            {
                if (can && emotePick >= 0) local.SendEmote(emotePick);
                emotePick = -1;
            }
        }
    }
}
