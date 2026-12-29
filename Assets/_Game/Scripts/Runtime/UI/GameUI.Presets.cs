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
    /// The garage's ten saved cars, the last place on the editor's bar: pick a slot, then put its car on or keep the car as it
    /// stands there.
    /// </summary>
    public partial class GameUI
    {
        VisualElement presetPanel;
        Label presetNote;
        Button presetSave, presetUse;
        readonly Button[] presetSlots = new Button[CarPresets.Count];
        readonly Label[] presetNames = new Label[CarPresets.Count];
        readonly Label[] presetNow = new Label[CarPresets.Count];
        readonly VisualElement[] presetSwatches = new VisualElement[CarPresets.Count];
        int presetTarget;
        // what the note says until another slot is picked (a save just made)
        string presetSaid;

        void BuildPresetPanel()
        {
            presetPanel = With(new VisualElement(), "preset-panel");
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
                presetNow[i] = Loc.Bind(Text("", "preset-slot-now"), "editor.preset.now");
                button.Add(presetNow[i]);
                presetSlots[i] = button;
                grid.Add(button);
            }
            presetPanel.Add(grid);
            presetNote = Text("", "muted", "preset-note");
            presetPanel.Add(presetNote);
            presetUse = Loc.Bind(Btn("", UsePreset, "btn-small"), "editor.preset.use");
            presetSave = Btn("", SavePreset, "btn-small", "btn-primary", "preset-save");
            presetPanel.Add(With(new VisualElement(), "preset-buttons"));
            presetPanel[presetPanel.childCount - 1].Add(presetUse);
            presetPanel[presetPanel.childCount - 1].Add(presetSave);
            presetPanel.style.display = DisplayStyle.None;
            editorChoices.Add(presetPanel);
        }

        CarPreset CurrentPreset() => new()
        {
            model = CurrentModel(), color = CurrentColor(), finish = CurrentFinish(), pearl = CurrentPearl(),
            rim = CurrentRim(), hat = CurrentHat(), horn = CurrentHorn(), kit = CurrentKit().Packed, parts = CurrentParts(),
        };

        void PresetSlot(int slot)
        {
            if (slot == presetTarget) return;
            presetTarget = slot;
            presetSaid = null;
            SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
            RefreshPresets();
        }

        void UsePreset()
        {
            if (CarPresets.TryGet(presetTarget, out var preset)) ApplyPreset(preset);
        }

        void SavePreset()
        {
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
                var offline = OfflineCar();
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

        void RefreshPresets()
        {
            if (presetPanel == null) return;
            var library = Library;
            var now = CurrentPreset();
            int filled = 0;
            bool targetHas = false, targetNow = false;
            for (int i = 0; i < CarPresets.Count; i++)
            {
                bool has = CarPresets.TryGet(i, out var preset), same = has && preset.Equals(now);
                if (has) filled++;
                if (i == presetTarget) (targetHas, targetNow) = (has, same);
                var slot = presetSlots[i];
                slot.EnableInClassList("preset-slot--empty", !has);
                slot.EnableInClassList("preset-slot--target", i == presetTarget);
                Show(presetNow[i], same);
                bool known = has && library && preset.model >= 0 && preset.model < library.Count;
                presetNames[i].text = !has ? Loc.T("editor.preset.empty")
                    : known ? CarModelLibrary.ShownName(library[preset.model].displayName) : "—";
                bool paint = has && preset.color >= 0 && preset.color < NetworkPlayer.PaintColors.Length;
                Show(presetSwatches[i], paint);
                if (paint) presetSwatches[i].style.backgroundColor = NetworkPlayer.PaintColors[preset.color];
            }
            presetUse.SetEnabled(targetHas && !targetNow);
            presetSave.SetEnabled(!targetNow);
            // over another car: the button says so
            presetSave.text = Loc.T(targetHas ? "editor.preset.over" : "editor.preset.save");
            string note = presetSaid ?? (filled == 0 ? Loc.T("editor.preset.none") : null);
            presetNote.text = note ?? "";
            Show(presetNote, note != null);
        }
    }
}
