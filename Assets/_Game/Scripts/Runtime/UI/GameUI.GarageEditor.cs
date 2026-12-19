using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Garage station: the car on the lift is the editor; same rules as the flat page in GameUI.Garage.cs, which rooms still use</summary>
    public partial class GameUI
    {
        // in tab order; EditorParts follows it
        enum EditorPart { Car, Paint, Finish, Pearl, Rims, RimStyle, Tyre, Spoiler, Front, Skirts, Neon, Hat, Topper, Horn }

        static readonly (EditorPart part, string key, string shot)[] EditorParts =
        {
            (EditorPart.Car, "ui.garage.car", "CarFront"), (EditorPart.Paint, "ui.garage.paint", "CarSide"),
            (EditorPart.Finish, "ui.garage.finish", "CarSide"), (EditorPart.Pearl, "ui.garage.pearl", "CarSide"),
            (EditorPart.Rims, "ui.garage.rims", "CarWheel"),
            (EditorPart.RimStyle, "kit.rimstyle", "CarWheel"), (EditorPart.Tyre, "kit.tyre", "CarWheel"),
            (EditorPart.Spoiler, "kit.spoiler", "CarRoof"), (EditorPart.Front, "kit.front", "CarFront"),
            (EditorPart.Skirts, "kit.skirts", "CarSide"), (EditorPart.Neon, "kit.neon", "CarSide"),
            (EditorPart.Hat, "ui.garage.hat", "CarRoof"), (EditorPart.Topper, "kit.topper", "CarRoof"),
            (EditorPart.Horn, "ui.garage.horn", "CarFront"),
        };

        static bool KitPart(EditorPart part, out KitSlot slot)
        {
            slot = part switch
            {
                EditorPart.RimStyle => KitSlot.RimStyle,
                EditorPart.Tyre => KitSlot.Tyre,
                EditorPart.Spoiler => KitSlot.Spoiler,
                EditorPart.Front => KitSlot.Front,
                EditorPart.Skirts => KitSlot.Skirts,
                EditorPart.Neon => KitSlot.Neon,
                _ => KitSlot.Topper,
            };
            return part is EditorPart.RimStyle or EditorPart.Tyre or EditorPart.Spoiler or EditorPart.Front or EditorPart.Skirts
                or EditorPart.Neon or EditorPart.Topper;
        }

        EditorPart editorPart;
        VisualElement garageEditor, editorPlate, editorTabs, editorLevelHolder, editorLevel, editorSwatch, editorStats;
        Label editorPartName, editorItem, editorLock, editorCount, editorSummary;
        readonly List<Button> editorTabButtons = new();
        readonly List<VisualElement[]> editorPips = new();
        // a locked item being looked at, per part (-2 none)
        readonly Dictionary<EditorPart, int> browsing = new();

        void BuildGarageEditor()
        {
            garageEditor = With(new VisualElement(), "garage-editor");
            garageEditor.pickingMode = PickingMode.Ignore;

            editorLevelHolder = With(new VisualElement(), "garage-editor-level");
            editorLevel = LevelBlock();
            editorLevelHolder.Add(editorLevel);
            // test only: max level, everything unlocked. remove before release
            editorLevelHolder.Add(Btn(Loc.T("ui.garage.devmax"), () =>
            {
                Progression.SetMaxLevel();
                browsing.Clear();
                RefreshEditor();
            }, "btn-small"));
            garageEditor.Add(editorLevelHolder);

            editorPlate = With(new VisualElement(), "garage-editor-plate");
            editorPartName = Text("", "garage-editor-part");
            editorPlate.Add(editorPartName);
            editorItem = Text("", "garage-editor-item");
            editorItem.enableRichText = false;
            editorSwatch = With(new VisualElement(), "garage-editor-swatch");
            var line = With(new VisualElement(), "garage-editor-line");
            line.Add(Btn("◀", () => StepEditor(-1), "btn-small", "garage-editor-arrow"));
            line.Add(editorSwatch);
            line.Add(editorItem);
            line.Add(Btn("▶", () => StepEditor(1), "btn-small", "garage-editor-arrow"));
            editorPlate.Add(line);
            editorLock = Text("", "garage-lock");
            editorPlate.Add(editorLock);
            editorSummary = Text("", "muted", "garage-editor-summary");
            editorPlate.Add(editorSummary);
            editorStats = With(new VisualElement(), "stat-grid");
            foreach (var (statName, kind) in new[] { ("ui.garage.speed", "stat--speed"), ("ui.garage.accel", "stat--accel"), ("ui.garage.grip", "stat--grip"), ("ui.garage.weight", "stat--weight") })
            {
                var cell = With(new VisualElement(), "stat", kind);
                cell.Add(Loc.Bind(Text("", "stat-name"), statName));
                var pips = With(new VisualElement(), "stat-pips");
                var five = new VisualElement[5];
                for (int i = 0; i < five.Length; i++) pips.Add(five[i] = With(new VisualElement(), "stat-pip"));
                cell.Add(pips);
                editorStats.Add(cell);
                editorPips.Add(five);
            }
            editorPlate.Add(editorStats);
            editorCount = Text("", "garage-editor-count");
            editorPlate.Add(editorCount);
            garageEditor.Add(editorPlate);

            editorTabs = With(new VisualElement(), "garage-editor-tabs");
            for (int i = 0; i < EditorParts.Length; i++)
            {
                var part = EditorParts[i].part;
                var tab = Loc.Bind(Btn("", () => SelectEditorPart(part), "tab"), EditorParts[i].key);
                editorTabButtons.Add(tab);
                editorTabs.Add(tab);
            }
            garageEditor.Add(editorTabs);
            garageEditor.style.display = DisplayStyle.None;
            root.Add(garageEditor);
        }

        void ShowEditor(bool visible)
        {
            if (garageEditor == null) return;
            bool was = garageEditor.style.display == DisplayStyle.Flex;
            garageEditor.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible && !was)
            {
                editorPart = EditorPart.Car;
                browsing.Clear();
                var fresh = LevelBlock();
                editorLevelHolder.Insert(0, fresh);
                editorLevel.RemoveFromHierarchy();
                editorLevel = fresh;
                RefreshEditor();
            }
        }

        void SelectEditorPart(EditorPart part)
        {
            if (part == editorPart) return;
            editorPart = part;
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            RefreshEditor();
            Go(EditorShot);
        }

        void EditorShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = GarageFov;
            // the hat's shot rises with a tall car so the whole hat stays in frame
            if (editorPart == EditorPart.Hat) garage.HatShot(fov, out position, out rotation);
            else garage.CarShot(EditorParts[(int)editorPart].shot, out position, out rotation);
            // breathing, never still
            float t = Time.unscaledTime;
            position += rotation * new Vector3(Mathf.Sin(t * 0.19f) * 0.04f, Mathf.Sin(t * 0.15f + 1f) * 0.02f, 0f);
        }

        // how high the car and its hat stand over the lift
        float HatPlateHeight() => garage.ParkedBounds(out var b) ? Mathf.Max(1.2f, b.max.y - garage.CarLift.position.y) : 1.4f;

        // where the plate sits: by the part being changed
        Vector3 EditorAnchor()
        {
            Vector3 lift = garage.CarLift.position;
            Vector3 fwd = garage.Outward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            return editorPart switch
            {
                EditorPart.Car => lift + fwd * 2.2f + right * 1.0f + Vector3.up * 0.9f,
                EditorPart.Rims => lift + fwd * 1.3f - right * 0.9f + Vector3.up * 0.4f,
                EditorPart.Hat => lift + Vector3.up * (HatPlateHeight() + 0.1f),
                _ => lift - right * 0.9f + Vector3.up * 0.9f + fwd * 0.6f,
            };
        }

        void PlaceEditor()
        {
            if (garageEditor == null || garageEditor.style.display == DisplayStyle.None || !garageCam) return;
            var at = garageCam.WorldToScreenPoint(EditorAnchor());
            if (at.z <= 0f) at = new Vector3(garageCam.pixelWidth * 0.6f, garageCam.pixelHeight * 0.5f, 1f);
            PlaceNear(editorPlate, at, 70f * root.layout.height / Mathf.Max(1f, garageCam.pixelHeight));
        }

        void EditorInput(Keyboard keys, Gamepad pad, bool typing)
        {
            if (typing) return;
            int step = 0, part = 0;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) step = -1;
                else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) step = 1;
                else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) part = -1;
                else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) part = 1;
                else if (keys.tabKey.wasPressedThisFrame) part = keys.shiftKey.isPressed ? -1 : 1;
            }
            if (pad != null && step == 0 && part == 0)
            {
                var dir = PadDirection(pad);
                if (dir.x != 0f) step = (int)dir.x;
                else if (dir.y != 0f) part = dir.y > 0f ? -1 : 1;
                if (pad.leftShoulder.wasPressedThisFrame) part = -1;
                if (pad.rightShoulder.wasPressedThisFrame) part = 1;
            }
            if (step != 0) StepEditor(step);
            if (part != 0)
            {
                int count = EditorParts.Length;
                int next = ((int)editorPart + part + count) % count;
                if ((EditorPart)next == EditorPart.Pearl && !PearlPartShown()) next = (next + part + count) % count;
                SelectEditorPart((EditorPart)next);
            }
        }

        // the pearl's second colour is only a choice while the car wears the pearl finish
        static bool PearlPartShown() => CurrentFinish() == (int)PaintFinish.Pearl;

        // a car with a wing of its own takes no kit spoiler
        static bool SpoilerPartShown(CarModelLibrary library) => !library || !library[CurrentModel()].ownWing;

        // the list for a part, in order; -1 is auto paint, stock rims, no hat
        static (int from, int to) EditorRange(EditorPart part, CarModelLibrary library) => KitPart(part, out var slot) ? (-1, CarKit.Count(slot) - 1) : part switch
        {
            EditorPart.Car => (0, (library ? library.Count : 1) - 1),
            EditorPart.Paint => (-1, NetworkPlayer.PaintColors.Length - 1),
            EditorPart.Finish => (0, CarVisuals.FinishCount - 1),
            EditorPart.Pearl => (-1, NetworkPlayer.PaintColors.Length - 1),
            EditorPart.Rims => (-1, CarVisuals.RimColors.Length - 1),
            EditorPart.Horn => (-1, SoundBank.HornChoices.Length - 1),
            _ => (-1, CarVisuals.HatIds.Length - 1),
        };

        int EditorCurrent(EditorPart part) => KitPart(part, out var slot) ? CurrentKit()[slot] : part switch
        {
            EditorPart.Car => CurrentModel(),
            EditorPart.Paint => CurrentColor(),
            EditorPart.Finish => CurrentFinish(),
            EditorPart.Pearl => CurrentPearl(),
            EditorPart.Rims => CurrentRim(),
            EditorPart.Horn => CurrentHorn(),
            _ => CurrentHat(),
        };

        int EditorShown(EditorPart part) => browsing.TryGetValue(part, out int b) && b != -2 ? b : EditorCurrent(part);

        static bool EditorOpen(EditorPart part, int index, CarModelLibrary library) => part switch
        {
            EditorPart.Car => Progression.IsCarOpen(library, index),
            EditorPart.Paint => Progression.IsPaintOpen(index),
            EditorPart.Finish => Progression.IsFinishOpen(index),
            _ => true,
        };

        void StepEditor(int step)
        {
            var library = Library;
            var (from, to) = EditorRange(editorPart, library);
            int count = to - from + 1;
            if (count <= 0) return;
            int at = EditorShown(editorPart);
            int next = editorPart == EditorPart.Car && library ? library.Step(at, step) : ((at - from + step) % count + count) % count + from;
            SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
            if (!EditorOpen(editorPart, next, library))
            {
                // looked at, not put on
                browsing[editorPart] = next == EditorCurrent(editorPart) ? -2 : next;
                RefreshEditor();
                return;
            }
            browsing[editorPart] = -2;
            if (KitPart(editorPart, out var kitSlot))
            {
                PickKit(CurrentKit().With(kitSlot, next));
                RefreshEditor();
                return;
            }
            switch (editorPart)
            {
                case EditorPart.Car:
                    EditorLook(next, CurrentColor(), CurrentFinish());
                    // a quick set-down on the lift with the new car
                    var car = garage ? garage.ParkedCar : null;
                    if (car)
                    {
                        car.Teleport(garage.CarLift.position + Vector3.up * 0.55f, car.transform.rotation, freshStart: true);
                        SoundBank.PlayUi(SoundBank.LiftThunk, 0.55f);
                    }
                    break;
                case EditorPart.Paint: EditorLook(CurrentModel(), next, CurrentFinish()); break;
                case EditorPart.Finish: EditorLook(CurrentModel(), CurrentColor(), next); break;
                case EditorPart.Pearl: EditorExtras(CurrentRim(), CurrentHat(), next); break;
                case EditorPart.Rims: EditorExtras(next, CurrentHat(), CurrentPearl()); break;
                case EditorPart.Horn: PickHorn(next); RefreshEditor(); break;
                default: EditorExtras(CurrentRim(), next, CurrentPearl()); break;
            }
        }

        void EditorLook(int model, int color, int finish)
        {
            var local = NetworkPlayer.Local;
            if (local) local.ChangeLook(model, color, finish);
            else
            {
                PlayerProfile.CarModel = model;
                PlayerProfile.ColorIndex = color;
                PlayerProfile.Finish = finish;
                ApplyOfflineLook();
            }
            RefreshEditor();
        }

        void EditorExtras(int rim, int hat, int pearl)
        {
            var local = NetworkPlayer.Local;
            if (local) local.ChangeExtras(rim, hat, pearl);
            else
            {
                PlayerProfile.RimColor = rim;
                PlayerProfile.Hat = hat;
                PlayerProfile.PearlColor = pearl;
                ApplyOfflineLook();
            }
            RefreshEditor();
        }

        void RefreshEditor()
        {
            if (garageEditor == null) return;
            var library = Library;
            if (editorPart == EditorPart.Pearl && !PearlPartShown()) editorPart = EditorPart.Finish;
            bool spoilerShown = SpoilerPartShown(library);
            if (editorPart == EditorPart.Spoiler && !spoilerShown) editorPart = EditorPart.Tyre;
            for (int i = 0; i < editorTabButtons.Count; i++) editorTabButtons[i].EnableInClassList("tab--active", i == (int)editorPart);
            Show(editorTabButtons[(int)EditorPart.Pearl], PearlPartShown());
            Show(editorTabButtons[(int)EditorPart.Spoiler], spoilerShown);
            editorPartName.text = Loc.T(EditorParts[(int)editorPart].key);
            int shown = EditorShown(editorPart);
            bool open = EditorOpen(editorPart, shown, library);
            var (from, to) = EditorRange(editorPart, library);
            editorCount.text = Loc.T("ui.editor.count", ("a", shown - from + 1), ("b", to - from + 1));
            Color? swatch = null;
            string lockText = null;
            string summary = null;
            bool stats = false;
            if (KitPart(editorPart, out var kitSlot))
            {
                editorItem.text = CarKit.ChoiceName(kitSlot, shown);
                if (kitSlot == KitSlot.Neon && shown >= 0) swatch = CarKit.NeonColors[shown];
            }
            else switch (editorPart)
            {
                case EditorPart.Car:
                {
                    editorItem.text = library ? CarModelLibrary.ShownName(library[shown].displayName) : "—";
                    if (!open && library) lockText = Loc.T("ui.garage.locked", ("a", Progression.CarLevel(library[shown].displayName)));
                    var tuning = library ? library[shown].tuning : null;
                    if (tuning != null)
                    {
                        summary = CarModelLibrary.ShownSummary(library[shown].displayName, tuning.summary);
                        stats = true;
                        int[] ratings = { tuning.SpeedRating, tuning.AccelerationRating, tuning.HandlingRating, tuning.WeightRating };
                        for (int s = 0; s < ratings.Length; s++)
                            for (int i = 0; i < 5; i++) editorPips[s][i].EnableInClassList("stat-pip--on", i < ratings[s]);
                    }
                    break;
                }
                case EditorPart.Paint:
                    editorItem.text = shown < 0 ? Loc.T("ui.rules.auto") : PlayerProfile.ColorName(shown);
                    if (shown >= 0) swatch = NetworkPlayer.PaintColors[shown];
                    if (!open) lockText = Loc.T("ui.garage.locked", ("a", Progression.PaintLevel(shown)));
                    break;
                case EditorPart.Finish:
                    editorItem.text = PlayerProfile.FinishName(shown);
                    if (!open) lockText = Loc.T("ui.garage.locked", ("a", Progression.FinishLevel(shown)));
                    break;
                case EditorPart.Pearl:
                    editorItem.text = shown < 0 ? Loc.T("ui.garage.pearl.shift") : PlayerProfile.ColorName(shown);
                    if (shown >= 0) swatch = NetworkPlayer.PaintColors[shown];
                    break;
                case EditorPart.Rims:
                    editorItem.text = PlayerProfile.RimName(shown);
                    if (shown >= 0) swatch = CarVisuals.RimColors[shown];
                    break;
                case EditorPart.Horn:
                    editorItem.text = PlayerProfile.HornName(shown);
                    break;
                default:
                    editorItem.text = PlayerProfile.HatName(shown);
                    break;
            }
            editorItem.EnableInClassList("picker-name--locked", !open);
            editorLock.text = lockText ?? "";
            Show(editorLock, lockText != null);
            editorSummary.text = summary ?? "";
            Show(editorSummary, summary != null);
            Show(editorStats, stats);
            Show(editorSwatch, swatch != null);
            if (swatch != null) editorSwatch.style.backgroundColor = swatch.Value;
        }
    }
}
