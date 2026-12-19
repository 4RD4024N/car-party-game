using CarParty.Audio;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// The garage's ten saved cars on a steel plate beside the car. With CUSTOMIZATION's pins out it saves: pick a slot,
    /// SAVE PRESET keeps the car as it stands. In CAR it puts one on: only the saved ones, a click and the car is that.
    /// </summary>
    public partial class GameUI
    {
        VisualElement presetPanel;
        Label presetNote;
        Button presetSave;
        readonly Button[] presetSlots = new Button[CarPresets.Count];
        readonly Label[] presetNames = new Label[CarPresets.Count];
        readonly VisualElement[] presetSwatches = new VisualElement[CarPresets.Count];
        int presetTarget;
        bool presetSaving;
        // what the note says until the plate changes mode (a save just made)
        string presetSaid;

        void BuildPresetPanel()
        {
            presetPanel = With(new VisualElement(), "preset-panel");
            presetPanel.Add(Loc.Bind(Text("", "preset-title"), "editor.presets"));
            var grid = With(new VisualElement(), "preset-grid");
            for (int i = 0; i < CarPresets.Count; i++)
            {
                int slot = i;
                var button = With(new Button(() => PresetSlot(slot)) { focusable = false, text = "" }, "preset-slot");
                button.Add(Text((i + 1).ToString(), "preset-slot-num"));
                presetSwatches[i] = With(new VisualElement(), "preset-slot-swatch");
                button.Add(presetSwatches[i]);
                presetNames[i] = Text("", "preset-slot-name");
                button.Add(presetNames[i]);
                presetSlots[i] = button;
                grid.Add(button);
            }
            presetPanel.Add(grid);
            presetNote = Text("", "muted", "preset-note");
            presetPanel.Add(presetNote);
            presetSave = Loc.Bind(Btn("", SavePreset, "btn-small", "preset-save"), "editor.preset.save");
            presetPanel.Add(presetSave);
            presetPanel.style.display = DisplayStyle.None;
            garageEditor.Add(presetPanel);
        }

        CarPreset CurrentPreset() => new()
        {
            model = CurrentModel(), color = CurrentColor(), finish = CurrentFinish(), pearl = CurrentPearl(),
            rim = CurrentRim(), hat = CurrentHat(), horn = CurrentHorn(), kit = CurrentKit().Packed, parts = CurrentParts(),
        };

        void PresetSlot(int slot)
        {
            if (presetSaving)
            {
                if (slot == presetTarget) return;
                presetTarget = slot;
                presetSaid = null;
                SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
                RefreshPresets();
                return;
            }
            if (CarPresets.TryGet(slot, out var preset)) ApplyPreset(preset);
        }

        void SavePreset()
        {
            if (!presetSaving) return;
            CarPresets.Save(presetTarget, CurrentPreset());
            SoundBank.PlayUi(SoundBank.UiClick, 0.7f);
            presetSaid = Loc.T("editor.preset.saved", ("a", presetTarget + 1));
            RefreshPresets();
        }

        void ApplyPreset(CarPreset preset)
        {
            var library = Library;
            int model = library ? Mathf.Clamp(preset.model, 0, library.Count - 1) : preset.model;
            if (library && !Progression.IsCarOpen(library, model))
            {
                SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
                presetSaid = Loc.T("ui.garage.locked", ("a", Progression.CarLevel(library[model].displayName)));
                RefreshPresets();
                return;
            }
            bool newCar = model != CurrentModel();
            int color = Progression.OpenPaint(preset.color), finish = Progression.OpenFinish(preset.finish);
            var kit = new CarKit(preset.kit);
            var local = NetworkPlayer.Local;
            if (local)
            {
                local.ChangeLook(model, color, finish);
                local.ChangeExtras(preset.rim, preset.hat, preset.pearl);
                local.ChangeKit(kit);
                local.ChangeParts(model, preset.parts);
                local.ChangeHorn(preset.horn);
            }
            else
            {
                PlayerProfile.CarModel = model;
                PlayerProfile.ColorIndex = color;
                PlayerProfile.Finish = finish;
                PlayerProfile.RimColor = preset.rim;
                PlayerProfile.Hat = preset.hat;
                PlayerProfile.PearlColor = preset.pearl;
                PlayerProfile.Kit = kit;
                PlayerProfile.SetParts(model, preset.parts);
                PlayerProfile.Horn = preset.horn;
                var offline = FindAnyObjectByType<OfflineOnly>();
                if (offline && offline.TryGetComponent(out CarLights lights)) lights.HornStyle = preset.horn;
                ApplyOfflineLook();
            }
            browsing.Clear();
            presetSaid = null;
            SoundBank.PlayUi(SoundBank.UiClick, 0.7f);
            if (newCar) SetDownOnLift();
            RefreshEditor();
        }

        // a quick set-down on the lift with a new car (the menu garage only)
        void SetDownOnLift()
        {
            var car = garage && !editorInRoom ? garage.ParkedCar : null;
            if (!car) return;
            car.Teleport(garage.CarLift.position + Vector3.up * 0.55f, car.transform.rotation, freshStart: true);
            SoundBank.PlayUi(SoundBank.LiftThunk, 0.55f);
        }

        // shown with CUSTOMIZATION's pins (saving) and in CAR (putting one on)
        void RefreshPresets()
        {
            if (presetPanel == null) return;
            bool saving = editorGroup < 0 && editorPins;
            bool picking = editorGroup == 0;
            Show(presetPanel, saving || picking);
            if (!saving && !picking) return;
            if (saving != presetSaving)
            {
                presetSaving = saving;
                presetSaid = null;
                if (saving)
                {
                    int empty = CarPresets.FirstEmpty();
                    presetTarget = empty >= 0 ? empty : 0;
                }
            }
            var library = Library;
            var now = CurrentPreset();
            int filled = 0;
            for (int i = 0; i < CarPresets.Count; i++)
            {
                bool has = CarPresets.TryGet(i, out var preset);
                if (has) filled++;
                var slot = presetSlots[i];
                Show(slot, saving || has);
                slot.EnableInClassList("preset-slot--empty", !has);
                slot.EnableInClassList("preset-slot--target", saving && i == presetTarget);
                slot.EnableInClassList("preset-slot--current", has && preset.Equals(now));
                bool known = has && library && preset.model >= 0 && preset.model < library.Count;
                presetNames[i].text = !has ? Loc.T("editor.preset.empty")
                    : known ? CarModelLibrary.ShownName(library[preset.model].displayName) : "—";
                bool paint = has && preset.color >= 0 && preset.color < NetworkPlayer.PaintColors.Length;
                Show(presetSwatches[i], paint);
                if (paint) presetSwatches[i].style.backgroundColor = NetworkPlayer.PaintColors[preset.color];
            }
            Show(presetSave, saving);
            string note = presetSaid ?? (saving ? Loc.T("editor.preset.pick", ("a", presetTarget + 1))
                : filled == 0 ? Loc.T("editor.preset.none") : null);
            presetNote.text = note ?? "";
            Show(presetNote, note != null);
        }
    }
}
