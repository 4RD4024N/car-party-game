using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        /// <summary>
        /// The settings (this machine's only, see <see cref="GameSettings"/>): the volumes, each player's car on its own,
        /// how a car on the rev limiter sounds, the screen; the controls on the title screen's page.
        /// </summary>
        void BuildSettings(VisualElement into, bool withControls)
        {
            // One column whose rows keep their height (see .settings in the style sheet): squeezed into a short panel
            // they would otherwise shrink and run into each other.
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            into = list;
            BuildLanguagePicker(into);
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.local"));
            into.Add(Loc.Bind(Text("", "section"), "ui.settings.drift"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.drift.hint"));
            var drivingV1 = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.drift.classic");
            var drivingV2 = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.drift.relaxed");
            void MarkDriving()
            {
                var versions = CarController.All.Where(c => c && c.Simulate).Select(c => c.SelectedDriftVersion).Distinct().ToArray();
                DrivingVersion? selected = CarController.SessionDrivingVersion
                    ?? (versions.Length == 1 ? versions[0] : (DrivingVersion?)null);
                drivingV1.EnableInClassList("chip--active", selected == DrivingVersion.V1);
                drivingV2.EnableInClassList("chip--active", selected == DrivingVersion.V2);
            }
            drivingV1.clicked += () => { CarController.SetSessionDrivingVersion(DrivingVersion.V1); MarkDriving(); };
            drivingV2.clicked += () => { CarController.SetSessionDrivingVersion(DrivingVersion.V2); MarkDriving(); };
            MarkDriving();
            into.Add(With(Row(drivingV1, drivingV2), "chips"));
            into.Add(Loc.Bind(Text("", "section"), "ui.settings.sound"));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.master"), GameSettings.MasterVolume, v => GameSettings.MasterVolume = v));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.cars"), GameSettings.CarVolume, v => GameSettings.CarVolume = v));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.effects"), GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.music"), GameSettings.MusicVolume, v => GameSettings.MusicVolume = v));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.ui"), GameSettings.UiVolume, v => GameSettings.UiVolume = v));

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.playercars"));
            var players = NetworkPlayer.All.Where(p => p).ToList();
            if (players.Count == 0)
                into.Add(Loc.Bind(Text("", "muted"), "ui.settings.playercars.hint"));
            foreach (var p in players)
            {
                string key = p.SettingsKey;
                string shownName = p.DisplayName;
                bool self = p == NetworkPlayer.Local;
                var row = VolumeSlider(() => self ? Loc.T("ui.settings.playercars.you", ("player", shownName)) : shownName,
                    GameSettings.PlayerCarVolume(key), v => GameSettings.SetPlayerCarVolume(key, v));
                row.Q<Label>().style.color = p.TextColor;
                into.Add(row);
            }

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.limiter"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.limiter.hint"));
            var endless = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.limiter.endless");
            var limiter = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.limiter.cut");
            void Mark()
            {
                endless.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.EndlessShift);
                limiter.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.Limiter);
            }
            endless.clicked += () => { GameSettings.Limiter = LimiterSound.EndlessShift; Mark(); };
            limiter.clicked += () => { GameSettings.Limiter = LimiterSound.Limiter; Mark(); };
            Mark();
            into.Add(With(Row(endless, limiter), "chips"));

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.display"));
            BuildDisplay(into);

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.graphics"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.graphics.hint"));
            foreach (var setting in GraphicsOptions.All) into.Add(GraphicsRow(setting));

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.camera"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.camera.hint"));
            foreach (var setting in GraphicsOptions.Camera) into.Add(GraphicsRow(setting));
            into.Add(GraphicsRow(GraphicsOptions.Rumble));

            if (withControls) BuildControls(into);
        }

        /// <summary>
        /// The window: its mode (exclusive fullscreen, borderless, a window), the resolution and, with several
        /// monitors, which one (<see cref="DisplayOptions"/>). Vertical sync and the frame cap are in the graphics.
        /// </summary>
        static void BuildDisplay(VisualElement into)
        {
            // The window mode: chips, the one in use lit (read back from the screen: Alt+Enter changes it too).
            var modeRow = With(new VisualElement(), "graphics-row");
            modeRow.Add(Loc.Bind(Text("", "graphics-name"), "ui.display.mode"));
            var modeChips = With(new VisualElement(), "chips");
            var modeKeys = new[] { "ui.display.mode.fullscreen", "ui.display.mode.borderless", "ui.display.mode.windowed" };
            var modeButtons = new List<Button>();
            DisplayOptions.WindowMode? picked = null;
            void MarkMode()
            {
                var mode = picked ?? DisplayOptions.Window;
                for (int i = 0; i < modeButtons.Count; i++) modeButtons[i].EnableInClassList("chip--active", i == (int)mode);
            }
            for (int i = 0; i < modeKeys.Length; i++)
            {
                var mode = (DisplayOptions.WindowMode)i;
                var chip = Loc.Bind(Btn("", () =>
                {
                    picked = mode;
                    DisplayOptions.Window = mode;
                    MarkMode();
                }, "chip"), modeKeys[i]);
                modeButtons.Add(chip);
                modeChips.Add(chip);
            }
            modeRow.Add(modeChips);
            into.Add(modeRow);

            // The resolution: stepped through the monitor's own list (largest first).
            int shown = -1;
            var resolution = PickerRow("ui.display.resolution", out var resolutionValue, out var resolutionLess, out var resolutionMore);
            void ShowResolution()
            {
                var list = DisplayOptions.Resolutions();
                if (shown < 0 || shown >= list.Count) shown = DisplayOptions.CurrentIndex(list);
                resolutionValue.text = list[shown].Label;
                resolutionLess.SetEnabled(shown < list.Count - 1); // smaller
                resolutionMore.SetEnabled(shown > 0);
            }
            void StepResolution(int bigger)
            {
                var list = DisplayOptions.Resolutions();
                shown = Mathf.Clamp((shown < 0 ? DisplayOptions.CurrentIndex(list) : shown) - bigger, 0, list.Count - 1);
                DisplayOptions.SetResolution(list[shown]);
                ShowResolution();
            }
            resolutionLess.clicked += () => StepResolution(-1);
            resolutionMore.clicked += () => StepResolution(1);
            ShowResolution();
            into.Add(resolution);

            // The monitor, when there is more than one.
            if (DisplayOptions.Monitors().Count > 1)
            {
                var monitorRow = PickerRow("ui.display.monitor", out var monitorValue, out var monitorLess, out var monitorMore);
                void ShowMonitor()
                {
                    var list = DisplayOptions.Monitors();
                    int at = DisplayOptions.MonitorIndex(list);
                    monitorValue.text = list.Count > 0 ? DisplayOptions.MonitorLabel(list, at) : "—";
                    monitorLess.SetEnabled(at > 0);
                    monitorMore.SetEnabled(at < list.Count - 1);
                }
                void StepMonitor(int step)
                {
                    var list = DisplayOptions.Monitors();
                    int at = Mathf.Clamp(DisplayOptions.MonitorIndex(list) + step, 0, list.Count - 1);
                    shown = -1; // the new monitor's own resolutions
                    DisplayOptions.MoveTo(list[at]);
                }
                monitorLess.clicked += () => StepMonitor(-1);
                monitorMore.clicked += () => StepMonitor(1);
                ShowMonitor();
                monitorRow.schedule.Execute(ShowMonitor).Every(500);
                into.Add(monitorRow);
            }

            // The screen may change under the page (Alt+Enter, another monitor): the values follow it.
            modeRow.schedule.Execute(() =>
            {
                if (picked == DisplayOptions.Window) picked = null;
                MarkMode();
                ShowResolution();
            }).Every(500);
            MarkMode();
        }

        /// <summary>A setting stepped with ‹ and ›: its name, the value between the two.</summary>
        static VisualElement PickerRow(string nameKey, out Label value, out Button less, out Button more)
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Loc.Bind(Text("", "graphics-name"), nameKey));
            less = Btn("‹", null, "chip");
            more = Btn("›", null, "chip");
            value = Text("", "slider-value");
            value.style.minWidth = 190;
            value.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(With(Row(less, value, more), "chips"));
            return row;
        }

        /// <summary>
        /// The controls (the settings page, and the pause menu's own button): every rebindable action with its key and
        /// its pad button. A click waits for the new key (Esc cancels); a key another action had is swapped with it.
        /// Saved at once (<see cref="Controls.KeyBindings"/>); every key hint in the game shows the new key.
        /// </summary>
        static void BuildControls(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "ui.controls"));
            into.Add(With(GlyphText.FromKey("ui.controls.hint"), "muted", "key-hints"));

            var list = new VisualElement();
            into.Add(list);
            var head = With(new VisualElement(), "graphics-row");
            head.Add(Text("", "graphics-name"));
            var heads = With(new VisualElement(), "chips");
            heads.Add(KeyColumn(Loc.Bind(Text("", "muted"), "ui.controls.keyboard")));
            heads.Add(KeyColumn(Loc.Bind(Text("", "muted"), "ui.controls.gamepad")));
            head.Add(heads);
            list.Add(head);

            var refreshers = new List<Action>();
            void RefreshAll()
            {
                foreach (var refresh in refreshers) refresh();
            }
            foreach (var entry in Controls.KeyBindings.Entries)
            {
                var row = With(new VisualElement(), "graphics-row");
                row.Add(Loc.Bind(Text("", "graphics-name"), entry.NameKey));
                var chips = With(new VisualElement(), "chips");
                foreach (bool pad in new[] { false, true })
                {
                    bool onPad = pad;
                    var bindingEntry = entry;
                    Button chip = null;
                    chip = KeyColumn(Btn("", () =>
                    {
                        if (Controls.KeyBindings.IsRebinding) return;
                        chip.text = Loc.T("ui.controls.press");
                        chip.AddToClassList("chip--active");
                        Controls.KeyBindings.Rebind(bindingEntry, onPad, RefreshAll);
                    }, "chip"));
                    void Refresh()
                    {
                        string shownKey = Controls.KeyBindings.Display(bindingEntry, onPad);
                        chip.text = shownKey ?? "—";
                        chip.SetEnabled(shownKey != null);
                        chip.RemoveFromClassList("chip--active");
                    }
                    Refresh();
                    refreshers.Add(Refresh);
                    chips.Add(chip);
                }
                row.Add(chips);
                list.Add(row);
            }

            var reset = Loc.Bind(Btn("", () =>
            {
                Controls.KeyBindings.ResetAll();
                RefreshAll();
            }, "btn-small"), "ui.controls.reset");
            into.Add(Row(reset));

            // What cannot be rebound: the mouse look, the emotes, the chat and the menu.
            into.Add(With(GlyphText.FromKey("ui.controls.fixed"), "muted", "key-hints"));

            // The page closed while waiting for a key: no rebinding left behind.
            list.RegisterCallback<DetachFromPanelEvent>(_ => Controls.KeyBindings.Cancel());
        }

        static T KeyColumn<T>(T element) where T : VisualElement
        {
            element.style.width = 120;
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
            return element;
        }

        /// <summary>
        /// The language: a chip per language in its own name (never translated, so anyone finds theirs). The open
        /// screen follows at once: its labels are bound to their keys (Loc.Bind).
        /// </summary>
        static void BuildLanguagePicker(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "settings.language"));
            into.Add(Loc.Bind(Text("", "muted"), "settings.language.hint"));
            var chips = new List<(Button chip, LocLanguage language)>();
            void Mark()
            {
                foreach (var (chip, language) in chips) chip.EnableInClassList("chip--active", language == Loc.Current);
            }
            foreach (var language in Loc.Offered)
            {
                var chip = Btn(language.NativeName, () =>
                {
                    Loc.SetLanguage(language.Code);
                    Mark();
                }, "chip");
                chips.Add((chip, language));
            }
            Mark();
            var row = With(new VisualElement(), "chips");
            foreach (var (chip, _) in chips) row.Add(chip);
            into.Add(row);
        }

        /// <summary>One graphics setting: its name, then a chip for each choice (the picked one lit).</summary>
        static VisualElement GraphicsRow(GraphicsOptions.Setting setting)
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Loc.Bind(Text("", "graphics-name"), () => setting.Name));
            var chips = With(new VisualElement(), "chips");
            var buttons = new List<Button>();
            void Mark()
            {
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("chip--active", i == setting.Index);
            }
            for (int i = 0; i < setting.Options.Length; i++)
            {
                int index = i;
                var chip = Loc.Bind(Btn("", () =>
                {
                    setting.Index = index;
                    Mark();
                }, "chip"), () => setting.Options[index].Label);
                buttons.Add(chip);
                chips.Add(chip);
            }
            Mark();
            row.Add(chips);
            return row;
        }

        /// <summary>A 0-100% slider with its value beside it.</summary>
        static VisualElement VolumeSlider(Func<string> label, float value, Action<float> set)
        {
            var slider = With(new Slider(label(), 0f, 1f) { value = value, focusable = false }, "slider");
            Loc.Bind(slider.labelElement, label);
            var shown = Loc.Bind(Text("", "muted", "slider-value"), () => Loc.T("unit.percent", ("v", Mathf.RoundToInt(slider.value * 100f))));
            slider.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                shown.text = Loc.T("unit.percent", ("v", Mathf.RoundToInt(e.newValue * 100f)));
            });
            slider.style.flexGrow = 1;
            return Row(slider, shown);
        }
    }
}
