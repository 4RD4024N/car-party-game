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
        // the garage's tool chest: one category a drawer, top to bottom
        static readonly string[] DrawerKeys = { "ui.drawer.1", "ui.drawer.2", "ui.drawer.3", "ui.drawer.4" };

        void BuildSettings(VisualElement into, bool withControls)
        {
            // rows keep their height, a short panel would squeeze them together
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            for (int i = 0; i < DrawerKeys.Length; i++) BuildSettingsPart(list, i, withControls);
        }

        /// <summary>One drawer's settings: 0 game (language, handling), 1 audio, 2 display and graphics, 3 camera, pad and keys.</summary>
        void BuildSettingsPart(VisualElement into, int part, bool withControls = true)
        {
            switch (part)
            {
                case 0: SettingsGame(into); break;
                case 1: SettingsAudio(into); break;
                case 2: SettingsPicture(into); break;
                default: SettingsControls(into, withControls); break;
            }
        }

        /// <summary>The Settings page in the garage: the open drawer's tray holds its own category and nothing else (another
        /// drawer is back out at the chest).</summary>
        void BuildSettingsDrawer(VisualElement into, int part)
        {
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            BuildSettingsPart(list, part);
        }

        void OpenDrawer(int index)
        {
            index = Mathf.Clamp(index, 0, DrawerKeys.Length - 1);
            if (index == settingsDrawer || page != Page.Settings) return;
            settingsDrawer = index;
            SetPadFocus(null);
            ShowPage(Page.Settings);
        }


        void SettingsGame(VisualElement into)
        {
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

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.chat"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.chat.hint"));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.chat.opacity"), GameSettings.ChatOpacity, v => GameSettings.ChatOpacity = v));
        }

        void SettingsAudio(VisualElement into)
        {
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
        }

        void SettingsPicture(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "ui.settings.display"));
            BuildDisplay(into);

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.graphics"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.graphics.hint"));
            into.Add(PresetRow());
            foreach (var setting in GraphicsOptions.All) into.Add(GraphicsRow(setting));
        }

        void SettingsControls(VisualElement into, bool withControls)
        {
            into.Add(Loc.Bind(Text("", "section"), "ui.settings.camera"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.camera.hint"));
            foreach (var setting in GraphicsOptions.Camera) into.Add(GraphicsRow(setting));
            into.Add(GraphicsRow(GraphicsOptions.Rumble));
            into.Add(GraphicsRow(GraphicsOptions.PadDeadzone));
            into.Add(GraphicsRow(GraphicsOptions.PadCurve));

            if (withControls) BuildControls(into);
        }

        static void BuildDisplay(VisualElement into)
        {
            // read back from the screen, Alt+Enter changes it too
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

            int shown = -1;
            var resolution = PickerRow("ui.display.resolution", out var resolutionValue, out var resolutionLess, out var resolutionMore);
            void ShowResolution()
            {
                var list = DisplayOptions.Resolutions();
                if (shown < 0 || shown >= list.Count) shown = DisplayOptions.CurrentIndex(list);
                resolutionValue.text = list[shown].Label;
                resolutionLess.SetEnabled(shown < list.Count - 1);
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
                    shown = -1;
                    DisplayOptions.MoveTo(list[at]);
                }
                monitorLess.clicked += () => StepMonitor(-1);
                monitorMore.clicked += () => StepMonitor(1);
                ShowMonitor();
                monitorRow.schedule.Execute(ShowMonitor).Every(500);
                into.Add(monitorRow);
            }

            // Alt+Enter or another monitor can change the screen under the page
            modeRow.schedule.Execute(() =>
            {
                if (picked == DisplayOptions.Window) picked = null;
                MarkMode();
                ShowResolution();
            }).Every(500);
            MarkMode();
        }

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

            into.Add(With(GlyphText.FromKey("ui.controls.fixed"), "muted", "key-hints"));

            // page closed while waiting for a key: drop the pending rebind
            list.RegisterCallback<DetachFromPanelEvent>(_ => Controls.KeyBindings.Cancel());
        }

        static T KeyColumn<T>(T element) where T : VisualElement
        {
            element.style.width = 120;
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
            return element;
        }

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
            // a preset changes several rows at once
            row.RegisterCallback<AttachToPanelEvent>(_ => GraphicsOptions.Changed += Mark);
            row.RegisterCallback<DetachFromPanelEvent>(_ => GraphicsOptions.Changed -= Mark);
            return row;
        }

        static VisualElement PresetRow()
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Loc.Bind(Text("", "graphics-name"), "gfx.preset"));
            var chips = With(new VisualElement(), "chips");
            var buttons = new List<Button>();
            void Mark()
            {
                int preset = GraphicsOptions.Preset;
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("chip--active", i == preset);
            }
            for (int i = 0; i < GraphicsOptions.PresetNames.Length; i++)
            {
                int index = i;
                var chip = Loc.Bind(Btn("", () => GraphicsOptions.Preset = index, "chip"), GraphicsOptions.PresetNames[index]);
                buttons.Add(chip);
                chips.Add(chip);
            }
            Mark();
            row.Add(chips);
            row.RegisterCallback<AttachToPanelEvent>(_ => GraphicsOptions.Changed += Mark);
            row.RegisterCallback<DetachFromPanelEvent>(_ => GraphicsOptions.Changed -= Mark);
            return row;
        }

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
