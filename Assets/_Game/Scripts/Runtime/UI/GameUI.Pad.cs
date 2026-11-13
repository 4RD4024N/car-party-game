using System.Collections.Generic;
using System.Linq;
using CarParty.Controls;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The menus with a gamepad (task G-03; UI_HUD_PLAN 12) and the emote wheel (G-02).
    /// <para>Every panel is gone through with the pad without the mouse: the open panel's buttons, choices, sliders and
    /// text boxes take a yellow focus frame; the d-pad or the left stick moves it to the nearest one that way, A
    /// presses it (a slider: left / right move it; a text box: Steam's on-screen keyboard), B goes back (a page, the
    /// settings, the panel), LB / RB change tabs (the room's, the online page's). The buttons stay unfocusable for
    /// UI Toolkit itself (Space and the arrows drive the car): the frame is this file's own. The room's Kick shows on
    /// the pad too.</para>
    /// <para>The emote wheel: d-pad up held, the right stick points at one of the four, letting go sends it.</para>
    /// </summary>
    public partial class GameUI
    {
        const float PadRepeatFirst = 0.35f, PadRepeat = 0.14f;
        static readonly string[] EmoteDirs = { "up", "right", "down", "left" };

        VisualElement padFocus, padScope;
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
                var texture = Resources.Load<Texture2D>($"Emotes/{NetworkPlayer.Emotes[i].icon}");
                if (texture) icon.style.backgroundImage = texture;
                slot.Add(icon);
                slot.Add(Text(NetworkPlayer.Emotes[i].word, "emote-word"));
                emoteWheel.Add(slot);
                emoteSlots[i] = slot;
            }
            foreach (var e in emoteWheel.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            Show(emoteWheel, false);
            root.Add(emoteWheel);
        }

        void RefreshPad()
        {
            bool padMode = PadInput.Active;
            root.EnableInClassList("pad-mode", padMode);
            RefreshEmoteWheel();

            var scope = padMode ? ActivePadScope() : null;
            if (scope == null)
            {
                SetPadFocus(null);
                padScope = null;
                return;
            }
            var pad = Gamepad.current;
            // Typing (the on-screen keyboard is up): B leaves the box, nothing else moves.
            if (root.panel?.focusController?.focusedElement is TextField typingIn)
            {
                if (pad.buttonEast.wasPressedThisFrame) typingIn.Blur();
                return;
            }
            var items = PadTargets(scope);
            if (scope != padScope || padFocus == null || !items.Contains(padFocus))
            {
                padScope = scope;
                SetPadFocus(DefaultPadFocus(scope, items));
            }

            Vector2 dir = PadDirection(pad);
            if (dir != Vector2.zero && padFocus != null)
            {
                if (Mathf.Abs(dir.x) > 0.5f && NudgeSlider(padFocus, dir.x)) { }
                else
                {
                    var next = NearestPadTarget(items, padFocus, dir);
                    if (next != null) SetPadFocus(next);
                }
            }
            if (pad.buttonSouth.wasPressedThisFrame && padFocus != null) PadPress(padFocus);
            if (pad.buttonEast.wasPressedThisFrame) PadBack();
            if (pad.leftShoulder.wasPressedThisFrame) PadTab(-1);
            if (pad.rightShoulder.wasPressedThisFrame) PadTab(1);
        }

        // ---------- Which panel, what can be focused in it ----------

        VisualElement ActivePadScope()
        {
            foreach (var panel in new[] { resultsPanel, pausePanel, roomPanel, mainMenu, titleScreen })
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
                // A box inside a slider or a text field is the control's own part, not a target of its own.
                if (e.parent != null && e.GetFirstAncestorOfType<Slider>() != null && e is not Slider) return;
                list.Add(e);
            });
            return list;
        }

        VisualElement DefaultPadFocus(VisualElement scope, List<VisualElement> items)
        {
            if (items.Count == 0) return null;
            // The room: the host's START (or READY); elsewhere the panel's main button, else the first.
            if (scope == roomPanel)
            {
                if (startButton != null && items.Contains(startButton)) return startButton;
                if (readyButton != null && items.Contains(readyButton)) return readyButton;
            }
            return items.FirstOrDefault(e => e.ClassListContains("btn-primary")) ?? items[0];
        }

        void SetPadFocus(VisualElement target)
        {
            if (padFocus == target) return;
            padFocus?.RemoveFromClassList("pad-focus");
            padFocus = target;
            if (padFocus == null) return;
            padFocus.AddToClassList("pad-focus");
            padFocus.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(padFocus);
        }

        // ---------- Moving ----------

        // The d-pad or the left stick, once on a push and again while held (quicker after a moment).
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

        // The nearest target that way (screen space: up is -y), across the way counting double.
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

        static bool NudgeSlider(VisualElement e, float x)
        {
            switch (e)
            {
                case Slider slider:
                    slider.value = Mathf.Clamp(slider.value + Mathf.Sign(x) * (slider.highValue - slider.lowValue) / 20f, slider.lowValue, slider.highValue);
                    return true;
                case SliderInt sliderInt:
                    sliderInt.value = Mathf.Clamp(sliderInt.value + (int)Mathf.Sign(x), sliderInt.lowValue, sliderInt.highValue);
                    return true;
                default:
                    return false;
            }
        }

        // ---------- A, B, LB / RB ----------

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

        // Steam's own keyboard over the box (the Deck, Big Picture); without Steam the box just takes the focus.
        static void ShowOnScreenKeyboard(TextField field)
        {
            if (!SteamBootstrap.IsReady) return;
            try
            {
                // Found by name: the call is newer than some Steamworks builds (none there: the box just has the focus).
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

        // B: one step back - the page, the settings in the panel, the panel itself.
        void PadBack()
        {
            if (padScope == pausePanel)
            {
                if (pauseSettingsOpen) ShowPauseSettings(false);
                else menuOpen = false;
            }
            else if (padScope == roomPanel)
            {
                if (roomGarageOpen) ToggleRoomGarage();
                else if (roomSettingsOpen) ToggleRoomSettings();
                else menuOpen = false;
            }
            else if (padScope == mainMenu) ShowPage(Page.Title);
        }

        // LB / RB: the room's tabs, the online page's tabs.
        void PadTab(int step)
        {
            if (padScope == roomPanel && !roomGarageOpen && !roomSettingsOpen)
            {
                int count = roomTabButtons.Length;
                OpenRoomTab((RoomTab)(((int)roomTab + step + count) % count));
                SetPadFocus(null);
            }
            else if (padScope == mainMenu && page == Page.Online)
            {
                int count = TabNames.Length;
                SelectTab((Tab)(((int)tab + step + count) % count));
                SetPadFocus(null);
            }
        }

        // ---------- The emote wheel ----------

        void RefreshEmoteWheel()
        {
            var local = NetworkPlayer.Local;
            bool can = local && !menuOpen && !ChatFocused && !IntroPlaying && view is View.Room or View.Match;
            bool open = can && PadInput.UpHeld;
            if (open && emoteWheel.style.display == DisplayStyle.None) emotePick = -1; // a new opening
            Show(emoteWheel, open);
            if (open)
            {
                // The last way the stick pointed holds (letting the stick go back a moment early still picks it).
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
