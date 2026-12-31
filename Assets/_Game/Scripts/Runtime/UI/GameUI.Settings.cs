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

        static readonly string[] ControlKeys = { "ui.settings.camera", "ui.settings.pad", "ui.settings.keys" };

        VisualElement settingsTabs, settingsList;
        readonly List<Button> settingsTabButtons = new();
        int settingsControls;
        bool settingsAdvanced;

        // the bar over the open drawer: another category without going back out to the chest
        void BuildSettingsTabs()
        {
            settingsTabs = With(new VisualElement(), "segments", "page-tabs");
            settingsTabs.style.marginTop = 14;
            settingsTabs.Add(BarKey(-1));
            for (int i = 0; i < DrawerKeys.Length; i++)
            {
                int index = i;
                settingsTabButtons.Add(Loc.Bind(Btn("", () => OpenDrawer(index), "tab", "settings-nav"), DrawerKeys[i]));
                settingsTabs.Add(settingsTabButtons[i]);
            }
            settingsTabs.Add(BarKey(1));
            Show(settingsTabs, false);
            mainMenu.Add(settingsTabs);
        }

        void MarkSettingsTabs()
        {
            Show(settingsTabs, page == Page.Settings && settingsDrawer >= 0);
            for (int i = 0; i < settingsTabButtons.Count; i++) settingsTabButtons[i].EnableInClassList("tab--active", i == settingsDrawer);
        }

        /// <summary>All of it in one list (the pause panel); the keys have their own button there.</summary>
        void BuildSettings(VisualElement into)
        {
            // rows keep their height, a short panel would squeeze them together
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            for (int i = 0; i < DrawerKeys.Length; i++) BuildSettingsPart(list, i);
        }

        /// <summary>One category: 0 game (language, handling), 1 audio, 2 display and graphics, 3 camera and pad.</summary>
        void BuildSettingsPart(VisualElement into, int part)
        {
            switch (part)
            {
                case 0: SettingsGame(into); break;
                case 1: SettingsAudio(into); break;
                case 2: SettingsPicture(into); break;
                default:
                    into.Add(Loc.Bind(Text("", "section"), "ui.settings.camera"));
                    SettingsCamera(into);
                    into.Add(Loc.Bind(Text("", "section"), "ui.settings.pad"));
                    SettingsPad(into);
                    break;
            }
        }

        /// <summary>The Settings page: the open drawer's own category, the way back to the game's own values at its end.</summary>
        void BuildSettingsDrawer(VisualElement into)
        {
            settingsList = With(new VisualElement(), "settings");
            into.Add(settingsList);
            FillSettingsDrawer();
        }

        void FillSettingsDrawer()
        {
            settingsList.Clear();
            switch (settingsDrawer)
            {
                case 0:
                    SettingsGame(settingsList);
                    settingsList.Add(RestoreRow(() =>
                    {
                        CarController.ChooseDrivingVersion(null);
                        GameSettings.RestoreGame();
                    }));
                    break;
                case 1:
                    SettingsAudio(settingsList);
                    settingsList.Add(RestoreRow(() => GameSettings.RestoreSound(NetworkPlayer.All.Where(p => p).Select(p => p.SettingsKey))));
                    break;
                case 2:
                    SettingsPicture(settingsList);
                    settingsList.Add(RestoreRow(GraphicsOptions.RestorePicture));
                    break;
                default:
                    settingsList.Add(ControlTabs());
                    if (settingsControls == 0) SettingsCamera(settingsList);
                    else if (settingsControls == 1) SettingsPad(settingsList);
                    else BuildControls(settingsList);
                    if (settingsControls < 2)
                        settingsList.Add(RestoreRow(() => GraphicsOptions.Restore(settingsControls == 0 ? GraphicsOptions.Camera : GraphicsOptions.Pad)));
                    break;
            }
        }

        // camera, pad and keys: a row of their own under the bar
        VisualElement ControlTabs()
        {
            var bar = With(new VisualElement(), "segments", "settings-subtabs");
            bar.Add(With(new GlyphText("{SubTabs}"), "bar-key"));
            for (int i = 0; i < ControlKeys.Length; i++)
            {
                int index = i;
                var button = Loc.Bind(Btn("", () => PickControls(index), "tab", "settings-nav"), ControlKeys[i]);
                button.EnableInClassList("tab--active", i == settingsControls);
                bar.Add(button);
            }
            return bar;
        }

        bool ControlTabsShown => view == View.Main && page == Page.Settings && settingsDrawer == 3 && settingsList?.panel != null;

        void PickControls(int index)
        {
            if (index == settingsControls || Controls.KeyBindings.Busy) return;
            settingsControls = index;
            SetPadFocus(null);
            FillSettingsDrawer();
            var scroll = settingsList.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null) scroll.scrollOffset = Vector2.zero;
        }

        /// <summary>Back to the game's own values: asks once more on the button itself.</summary>
        VisualElement RestoreRow(Action restore)
        {
            var button = Btn("", null, "btn-small", "settings-restore");
            _ = new AskTwice(button, "ui.controls.reset", "ui.settings.restore.sure", () =>
            {
                restore();
                // the rows read their values again (the keys do it themselves)
                if (button.GetFirstAncestorOfType<ScrollView>() != null && settingsList != null && settingsList.Contains(button)) FillSettingsDrawer();
            });
            return With(Row(button), "settings-restore-row");
        }

        // what a choice is for on the left, the choice itself on the right
        static VisualElement ChoiceRow(string hintKey, params Button[] choices)
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Loc.Bind(Text("", "muted", "setting-hint"), hintKey));
            var chips = With(new VisualElement(), "chips");
            foreach (var choice in choices) chips.Add(choice);
            row.Add(chips);
            return row;
        }

        void OpenDrawer(int index)
        {
            index = Mathf.Clamp(index, 0, DrawerKeys.Length - 1);
            if (index == settingsDrawer || page != Page.Settings) return;
            bool across = garageActive && settingsDrawer >= 0;
            settingsDrawer = index;
            SetPadFocus(null);
            ShowPage(Page.Settings);
            // from tray to tray: a short hop, the page is what was asked for
            if (across && !GarageBusy) Go(PageShot, DrawerHop, arc: false);
        }

        const float DrawerHop = 0.45f;

        void SettingsGame(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "settings.language"));
            BuildLanguagePicker(into);

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.drift"));
            var drivingV1 = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.drift.classic");
            var drivingV2 = Loc.Bind(Btn("", () => { }, "chip"), "ui.settings.drift.relaxed");
            void MarkDriving()
            {
                // nothing picked: what the cars come with (classic when none is out, as in the menu)
                var versions = CarController.All.Where(c => c && c.Simulate).Select(c => c.SelectedDriftVersion).Distinct().ToArray();
                var selected = CarController.SessionDrivingVersion ?? (versions.Length == 1 ? versions[0] : DrivingVersion.V1);
                drivingV1.EnableInClassList("chip--active", selected == DrivingVersion.V1);
                drivingV2.EnableInClassList("chip--active", selected == DrivingVersion.V2);
            }
            drivingV1.clicked += () => { CarController.ChooseDrivingVersion(DrivingVersion.V1); MarkDriving(); };
            drivingV2.clicked += () => { CarController.ChooseDrivingVersion(DrivingVersion.V2); MarkDriving(); };
            MarkDriving();
            into.Add(ChoiceRow("ui.settings.drift.hint", drivingV1, drivingV2));

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.hints"));
            string[] hintKeys = { "ui.settings.hints.first", "ui.settings.hints.always", "ui.settings.hints.off" };
            var hintChips = hintKeys.Select(k => Loc.Bind(Btn("", () => { }, "chip"), k)).ToArray();
            void MarkHints()
            {
                for (int i = 0; i < hintChips.Length; i++) hintChips[i].EnableInClassList("chip--active", (int)GameSettings.Hints == i);
            }
            for (int i = 0; i < hintChips.Length; i++)
            {
                var words = (HintWords)i;
                hintChips[i].clicked += () => { GameSettings.Hints = words; MarkHints(); };
            }
            MarkHints();
            into.Add(ChoiceRow("ui.settings.hints.hint", hintChips));

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.chat"));
            into.Add(VolumeSlider(() => Loc.T("ui.settings.chat.opacity"), GameSettings.ChatOpacity, v => GameSettings.ChatOpacity = v));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.chat.hint"));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.local"));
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
            into.Add(ChoiceRow("ui.settings.limiter.hint", endless, limiter));
        }

        void SettingsPicture(VisualElement into)
        {
            into.Add(Loc.Bind(Text("", "section"), "ui.settings.display"));
            BuildDisplay(into);

            into.Add(Loc.Bind(Text("", "section"), "ui.settings.graphics"));
            into.Add(PresetRow());
            into.Add(SuggestedPresetRow());
            foreach (var setting in GraphicsOptions.Basic) into.Add(GraphicsRow(setting));

            // one by one only for who asks for it
            var more = new VisualElement();
            more.Add(Loc.Bind(Text("", "muted"), "ui.settings.graphics.hint"));
            foreach (var setting in GraphicsOptions.All)
                if (!GraphicsOptions.Basic.Contains(setting)) more.Add(GraphicsRow(setting));
            Button toggle = null;
            void Mark()
            {
                Loc.Bind(toggle, settingsAdvanced ? "ui.settings.advanced.hide" : "ui.settings.advanced");
                Show(more, settingsAdvanced);
            }
            toggle = Btn("", () =>
            {
                settingsAdvanced = !settingsAdvanced;
                Mark();
                if (!settingsAdvanced) return;
                // the opened rows up into sight, they start under the foot of the page
                toggle.schedule.Execute(() =>
                {
                    var scroll = toggle.GetFirstAncestorOfType<ScrollView>();
                    if (scroll != null) scroll.scrollOffset = new Vector2(0f, toggle.ChangeCoordinatesTo(scroll.contentContainer, Vector2.zero).y);
                }).ExecuteLater(50);
            }, "btn-small", "settings-nav");
            Mark();
            into.Add(With(Row(toggle), "settings-more"));
            into.Add(more);
        }

        void SettingsCamera(VisualElement into)
        {
            foreach (var setting in GraphicsOptions.Camera) into.Add(GraphicsRow(setting));
            into.Add(Loc.Bind(Text("", "muted"), "ui.settings.camera.hint"));
        }

        void SettingsPad(VisualElement into)
        {
            foreach (var setting in GraphicsOptions.Pad) into.Add(GraphicsRow(setting));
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

            // the arrows only choose: the screen changes on APPLY, and changes back unless the player keeps it
            int wanted = -1, shown = 0;
            var resolution = PickerRow("ui.display.resolution", out var resolutionValue, out var resolutionLess, out var resolutionMore);
            var question = Text("", "muted", "setting-hint");
            var apply = Loc.Bind(Btn("", null, "chip", "chip--active"), "ui.display.apply");
            var keep = Loc.Bind(Btn("", null, "chip"), "ui.display.keep");
            // last in the row, where APPLY was: a press too many goes back, it does not keep a picture nobody saw
            var back = Loc.Bind(Btn("", null, "chip"), "ui.display.revert");
            var answers = With(new VisualElement(), "graphics-row");
            answers.Add(question);
            answers.Add(With(Row(keep, apply, back), "chips"));
            void ShowResolution()
            {
                var list = DisplayOptions.Resolutions();
                var trial = DisplayOptions.Trial;
                int current = trial.HasValue ? Mathf.Max(0, list.FindIndex(s => DisplayOptions.Same(s, trial.Value))) : DisplayOptions.CurrentIndex(list);
                if (trial.HasValue || wanted == current || wanted >= list.Count) wanted = -1;
                shown = wanted < 0 ? current : wanted;
                resolutionValue.text = list[shown].Label;
                resolutionLess.SetEnabled(!trial.HasValue && shown < list.Count - 1);
                resolutionMore.SetEnabled(!trial.HasValue && shown > 0);
                question.text = trial.HasValue ? Loc.T("ui.display.keep.ask", ("a", DisplayOptions.TrialLeft)) : "";
                Show(answers, trial.HasValue || wanted >= 0);
                Show(apply, !trial.HasValue);
                Show(keep, trial.HasValue);
                Show(back, trial.HasValue);
            }
            void StepResolution(int bigger)
            {
                wanted = Mathf.Clamp(shown - bigger, 0, DisplayOptions.Resolutions().Count - 1);
                ShowResolution();
            }
            void Answer(Action what)
            {
                what();
                wanted = -1;
                ShowResolution();
            }
            resolutionLess.clicked += () => StepResolution(-1);
            resolutionMore.clicked += () => StepResolution(1);
            apply.clicked += () =>
            {
                var list = DisplayOptions.Resolutions();
                DisplayOptions.TryResolution(list[Mathf.Clamp(shown, 0, list.Count - 1)]);
                ShowResolution();
            };
            keep.clicked += () => Answer(DisplayOptions.KeepTrial);
            back.clicked += () => Answer(DisplayOptions.DropTrial);
            // timed out, moved or resized elsewhere: the row shows what is on the screen again
            void Refit() => wanted = -1;
            DisplayOptions.Changed += Refit;
            resolution.RegisterCallback<DetachFromPanelEvent>(_ => DisplayOptions.Changed -= Refit);
            ShowResolution();
            into.Add(resolution);
            into.Add(answers);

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
                    wanted = -1;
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

        void BuildControls(VisualElement into)
        {
            into.Add(With(GlyphText.FromKey("ui.controls.hint"), "muted", "key-hints"));

            var list = new VisualElement();
            into.Add(list);
            var head = With(new VisualElement(), "graphics-row", "key-head");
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

            into.Add(RestoreRow(() =>
            {
                Controls.KeyBindings.ResetAll();
                RefreshAll();
            }));

            into.Add(With(GlyphText.FromKey("ui.controls.fixed"), "muted", "key-hints"));

            // page closed while waiting for a key: drop the pending rebind
            list.RegisterCallback<DetachFromPanelEvent>(_ => Controls.KeyBindings.Cancel());
        }

        static T KeyColumn<T>(T element) where T : VisualElement => With(element, "key-cell");

        static void BuildLanguagePicker(VisualElement into)
        {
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
            into.Add(ChoiceRow("settings.language.hint", chips.Select(c => c.chip).ToArray()));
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
            // set one by one: none of the presets, said so
            var custom = Loc.Bind(Text("", "preset-custom"), "gfx.custom");
            chips.Add(custom);
            void Mark()
            {
                int preset = GraphicsOptions.Preset;
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("chip--active", i == preset);
                Show(custom, preset < 0);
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

        /// <summary>The preset this machine can carry (Core.CardSpeed), with a button to take it; never taken by itself.</summary>
        static VisualElement SuggestedPresetRow()
        {
            var row = With(new VisualElement(), "graphics-row");
            var says = Text("", "graphics-name", "muted");
            var take = Loc.Bind(Btn("", null, "chip"), "gfx.suggested.apply");
            int preset = -1;
            void Mark()
            {
                Show(row, preset >= 0);
                if (preset < 0) return;
                bool on = GraphicsOptions.Preset == preset;
                Loc.Bind(says, () => Loc.T(on ? "gfx.suggested.on" : "gfx.suggested", ("preset", Loc.T(GraphicsOptions.PresetNames[preset]))));
                Show(take, !on);
            }
            take.clicked += () => GraphicsOptions.Preset = preset;
            row.Add(says);
            row.Add(With(new VisualElement(), "chips"));
            row[1].Add(take);
            Mark();
            // the card is timed while the page stands, a little on each of some frames
            bool known = false;
            row.schedule.Execute(() =>
            {
                known = CardSpeed.Step();
                if (!known) return;
                preset = CardSpeed.Suggested();
                Mark();
            }).StartingIn(250).Every(20).Until(() => known);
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
            return With(Row(slider, shown), "setting-slider");
        }
    }
}
