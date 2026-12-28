using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>
    /// Garage station: the car on the lift is the editor; same rules as the flat page in GameUI.Garage.cs, which rooms still use.
    /// It opens on the whole car with two strips: CAR (the car itself) and CUSTOMIZATION, which puts a map pin on the car where
    /// each change is fitted (horn, rims, tyres, underglow, hat, aerial; the paint on the door; the car's own parts at its front, side and rear). A pin
    /// takes the camera there and lists only that change (paint and rims have a few, side by side). Back steps out one level.
    /// </summary>
    public partial class GameUI
    {
        // in tab order; EditorParts follows it. From Parts on: the car's modelled parts, one for each CarPartSlot
        enum EditorPart { Car, Paint, Finish, Pearl, Rims, RimStyle, Tyre, Neon, Hat, Topper, Horn, Plate, Parts }

        static readonly (EditorPart part, string key)[] EditorParts = WithParts(new[]
        {
            (EditorPart.Car, "ui.garage.car"), (EditorPart.Paint, "ui.garage.paint"),
            (EditorPart.Finish, "ui.garage.finish"), (EditorPart.Pearl, "ui.garage.pearl"),
            (EditorPart.Rims, "ui.garage.rims"),
            (EditorPart.RimStyle, "kit.rimstyle"), (EditorPart.Tyre, "kit.tyre"),
            (EditorPart.Neon, "kit.neon"),
            (EditorPart.Hat, "ui.garage.hat"), (EditorPart.Topper, "kit.topper"),
            (EditorPart.Horn, "ui.garage.horn"), (EditorPart.Plate, "ui.garage.plate"),
        });

        static (EditorPart, string)[] WithParts((EditorPart, string)[] fixedOnes)
        {
            var all = new List<(EditorPart, string)>(fixedOnes);
            for (int i = 0; i < CarPartSlots.Count; i++) all.Add((EditorPart.Parts + i, CarPartSlots.TextKey((CarPartSlot)i)));
            return all.ToArray();
        }

        static EditorPart[] PartsIn(CarPartArea area) => System.Array.ConvertAll(CarPartSlots.In(area), s => EditorPart.Parts + (int)s);

        static bool ModelledPart(EditorPart part, out CarPartSlot slot)
        {
            slot = (CarPartSlot)Mathf.Max(0, part - EditorPart.Parts);
            return part >= EditorPart.Parts;
        }

        // each pin: its camera, the changes made there and where it stands (MenuGarage.CarPoints); Car has no pin (the whole car)
        static readonly (string key, string shot, EditorPart[] parts, int point)[] EditorGroups =
        {
            ("ui.garage.car", "CarFront", new[] { EditorPart.Car }, -1),
            ("editor.group.paint", "CarSide", new[] { EditorPart.Paint, EditorPart.Finish, EditorPart.Pearl }, 0),
            ("editor.group.front", "CarFront", PartsIn(CarPartArea.Front), 1),
            ("part.engine", EngineShot, PartsIn(CarPartArea.Engine), 11),
            ("ui.garage.horn", "CarFront", new[] { EditorPart.Horn }, 2),
            ("editor.group.rims", "CarWheelRight", new[] { EditorPart.RimStyle, EditorPart.Rims }, 3),
            ("kit.tyre", "CarWheelRight", new[] { EditorPart.Tyre }, 4),
            ("editor.group.side", "CarSide", PartsIn(CarPartArea.Side), 5),
            ("kit.neon", "CarSide", new[] { EditorPart.Neon }, 6),
            ("editor.group.rear", "CarRear", PartsIn(CarPartArea.Rear), 7),
            ("ui.garage.hat", "Hat", new[] { EditorPart.Hat }, 8),
            ("kit.topper", "CarRoof", new[] { EditorPart.Topper }, 9),
            ("ui.garage.plate", "CarFront", new[] { EditorPart.Plate }, 10),
        };

        const string EngineShot = "CarEngine";

        /// <summary>A pin's shot for the car now chosen: an engine behind the seats is looked at from behind.</summary>
        static string ShotOf(string shot) => shot == EngineShot && EngineBehind() ? "CarEngineRear" : shot;

        static bool EngineBehind()
        {
            var entry = CurrentEntry();
            return entry != null && entry.EngineSpot(out var at) && at.z < entry.hullCenter.z;
        }

        static int GroupOf(EditorPart part)
        {
            for (int g = 0; g < EditorGroups.Length; g++)
                if (System.Array.IndexOf(EditorGroups[g].parts, part) >= 0) return g;
            return 0;
        }

        static bool KitPart(EditorPart part, out KitSlot slot)
        {
            slot = part switch
            {
                EditorPart.RimStyle => KitSlot.RimStyle,
                EditorPart.Tyre => KitSlot.Tyre,
                EditorPart.Neon => KitSlot.Neon,
                _ => KitSlot.Topper,
            };
            return part is EditorPart.RimStyle or EditorPart.Tyre or EditorPart.Neon or EditorPart.Topper;
        }

        EditorPart editorPart;
        // -1: the whole car (with its pins once CUSTOMIZATION is pressed); else the pin opened (EditorGroups)
        int editorGroup = -1, editorFocus, editorWholeFocus;
        bool editorPins;
        VisualElement garageEditor, editorPlate, editorTabs, editorLevelHolder, editorLevel, editorSwatch, editorStats, editorHotspots;
        Label editorGroupName;
        Button editorBackTab, editorCarTab, editorCustomTab;
        readonly List<Button> editorHotButtons = new();
        readonly Vector3[] editorPoints = new Vector3[CarPins.Count];
        // the editor docked in the room's Garage drawer (its strips and plate in the drawer, the pins on your own car)
        bool editorInRoom;
        readonly List<(int group, Vector2 at)> hotPlaced = new();
        // how far each pin leans aside from its neighbour now (eased; NaN while it is not out)
        readonly float[] hotLean = System.Array.ConvertAll(EditorGroups, _ => float.NaN);
        VisualElement editorLine;
        TextField editorPlateField;
        int plateClosedFrame = -10;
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

            editorHotspots = With(new VisualElement(), "editor-hotspots");
            editorHotspots.pickingMode = PickingMode.Ignore;
            for (int g = 0; g < EditorGroups.Length; g++)
            {
                int group = g;
                var hot = With(new Button(() => OpenEditorGroup(group)) { focusable = false }, "editor-hot");
                hot.RegisterCallback<PointerEnterEvent>(_ => FocusEditorGroup(group));
                // a map pin: a teardrop head whose point sits on the spot, a dot in it
                var head = With(new VisualElement(), "editor-hot-head");
                head.pickingMode = PickingMode.Ignore;
                hot.Add(head);
                var dot = With(new VisualElement(), "editor-hot-dot");
                dot.pickingMode = PickingMode.Ignore;
                hot.Add(dot);
                var name = Loc.Bind(Text("", "editor-hot-label"), EditorGroups[g].key);
                name.pickingMode = PickingMode.Ignore;
                hot.Add(name);
                hot.style.display = DisplayStyle.None;
                editorHotButtons.Add(hot);
                if (EditorGroups[g].point >= 0) editorHotspots.Add(hot);
            }
            garageEditor.Add(editorHotspots);

            editorPlate = With(new VisualElement(), "garage-editor-plate");
            editorGroupName = Text("", "garage-editor-group");
            editorPlate.Add(editorGroupName);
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
            editorPlate.Add(editorLine = line);
            editorPlate.Add(PlateField());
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
            // on the whole car: CAR and CUSTOMIZATION; with the pins out: back; in a pin: back, then its changes if more than one
            editorCarTab = Loc.Bind(Btn("", () => OpenEditorGroup(0), "tab"), "ui.garage.car");
            editorCarTab.RegisterCallback<PointerEnterEvent>(_ => FocusEditorWhole(0));
            editorTabs.Add(editorCarTab);
            editorCustomTab = Loc.Bind(Btn("", ShowEditorPins, "tab", "editor-custom-tab"), "editor.customization");
            editorCustomTab.RegisterCallback<PointerEnterEvent>(_ => FocusEditorWhole(1));
            editorTabs.Add(editorCustomTab);
            editorBackTab = Btn("◀", () => EditorBack(), "tab", "editor-back-tab", "sound-back");
            editorTabs.Add(editorBackTab);
            // in each pin's own order (RIM STYLE ahead of RIM COLOUR); kept by part for RefreshEditor
            var partTabs = new Button[EditorParts.Length];
            foreach (var group in EditorGroups)
                foreach (var part in group.parts)
                {
                    var which = part;
                    var tab = Loc.Bind(Btn("", () => SelectEditorPart(which), "tab"), EditorParts[(int)part].key);
                    partTabs[(int)part] = tab;
                    editorTabs.Add(tab);
                }
            editorTabButtons.AddRange(partTabs);
            garageEditor.Add(editorTabs);
            BuildPresetPanel();
            garageEditor.style.display = DisplayStyle.None;
            root.Add(garageEditor);
        }

        // the number plate's text: seen on the car with every key, kept and sent when the box is left
        TextField PlateField()
        {
            editorPlateField = With(new TextField { maxLength = CarPlate.MaxLength }, "field", "plate-field");
            editorPlateField.RegisterValueChangedCallback(e =>
            {
                string text = CarPlate.Clean(e.newValue, Loc.Language == "tr");
                if (text != e.newValue) editorPlateField.SetValueWithoutNotify(text);
                PreviewPlate(text);
                editorCount.text = PlateCount(text);
            });
            editorPlateField.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter)) return;
                ClosePlateField();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            editorPlateField.RegisterCallback<FocusOutEvent>(_ =>
            {
                plateClosedFrame = Time.frameCount;
                string text = CarPlate.Clean(editorPlateField.value, Loc.Language == "tr");
                if (text == PlayerProfile.Plate) return;
                var local = NetworkPlayer.Local;
                if (local) local.ChangePlate(text);
                else PlayerProfile.Plate = text;
                SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            });
            return editorPlateField;
        }

        static string PlateCount(string text) => Loc.T("ui.editor.count", ("a", text.Length), ("b", CarPlate.MaxLength));

        void PreviewPlate(string text)
        {
            var car = EditorCar;
            if (car && car.TryGetComponent(out CarVisuals visuals)) visuals.SetPlate(CarPlate.Shown(text, SessionManager.LocalPlayerName));
        }

        bool PlateFocused
        {
            get
            {
                var focused = editorPlateField?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == editorPlateField || editorPlateField.Contains(focused));
            }
        }

        void ClosePlateField()
        {
            editorPlateField.Blur();
            plateClosedFrame = Time.frameCount;
        }

        void ShowEditor(bool visible)
        {
            if (garageEditor == null) return;
            bool was = garageEditor.style.display == DisplayStyle.Flex;
            garageEditor.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible && !was)
            {
                editorPart = EditorPart.Car;
                editorGroup = -1;
                editorPins = false;
                editorFocus = 1;
                editorWholeFocus = 1;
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
        }

        // a pin is out while there is anything to change at it (the front, side and rear: on a car with parts for them)
        bool EditorGroupShown(int group) => System.Array.Exists(EditorGroups[group].parts, EditorPartShown);

        bool EditorPartShown(EditorPart part) => part == EditorPart.Pearl ? PearlPartShown()
            : !ModelledPart(part, out var slot) || PartCount(slot) > 0;

        void FocusEditorWhole(int which)
        {
            if (editorGroup >= 0 || editorPins || which == editorWholeFocus) return;
            editorWholeFocus = which;
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            RefreshEditor();
        }

        void ShowEditorPins()
        {
            if (editorPins && editorGroup < 0) return;
            SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            editorPins = true;
            editorGroup = -1;
            RefreshEditor();
            EditorMove();
        }

        void FocusEditorGroup(int group)
        {
            if (editorGroup >= 0 || !editorPins || group == editorFocus) return;
            editorFocus = group;
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            RefreshEditor();
        }

        void OpenEditorGroup(int group)
        {
            if (group < 0 || group >= EditorGroups.Length || !EditorGroupShown(group)) return;
            SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            editorGroup = group;
            if (group > 0) editorFocus = group;
            editorPins = group > 0;
            carTurn.Return();
            editorPart = System.Array.Find(EditorGroups[group].parts, EditorPartShown);
            RefreshEditor();
            EditorMove();
        }

        void CloseEditorGroup()
        {
            if (editorGroup < 0) return;
            SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
            editorGroup = -1;
            carTurn.Return();
            RefreshEditor();
            EditorMove();
        }

        /// <summary>Back in the garage editor, one level: a pin to the pins, the pins (or the car) to the whole car.</summary>
        bool EditorBack()
        {
            if (editorInRoom ? !RoomEditorOpen : page != Page.Garage) return false;
            if (editorGroup >= 0)
            {
                CloseEditorGroup();
                return true;
            }
            if (!editorPins) return false;
            SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
            editorPins = false;
            RefreshEditor();
            return true;
        }

        // the camera to what is being changed: the menu garage's moves, or the room's shots round your own car (held while a pin is open)
        void EditorMove()
        {
            if (!editorInRoom)
            {
                Go(EditorShot);
                return;
            }
            if (editorGroup < 0)
            {
                roomShot = null;
                return;
            }
            string shot = ShotOf(EditorGroups[editorGroup].shot);
            roomShot = editorPart == EditorPart.Neon ? "CarLow" : shot switch
            {
                "CarWheelRight" => "CarWheel",
                "Hat" => "CarRoof",
                _ => shot,
            };
            roomShotUntil = float.MaxValue;
        }

        Camera EditorCamera => editorInRoom ? chaseCamera ? chaseCamera.GetComponent<Camera>() : null : garageCam;

        CarController EditorCar => editorInRoom ? NetworkPlayer.Local ? NetworkPlayer.Local.Car : null : garage ? garage.ParkedCar : null;

        bool RoomEditorOpen => view == View.Room && menuOpen && roomDrawerOpen && roomTab == RoomTab.Garage;

        /// <summary>The room's Garage drawer: the editor's strips and plate move into it, the pins go on your own car.</summary>
        VisualElement BuildRoomEditor()
        {
            var dock = With(new VisualElement(), "editor-dock");
            dock.Add(LevelBlock());
            dock.Add(Loc.Bind(Text("", "muted", "editor-turn-hint"), "ui.editor.turn"));
            editorPlate.style.left = StyleKeyword.Null;
            editorPlate.style.top = StyleKeyword.Null;
            editorPlate.AddToClassList("editor-docked");
            editorTabs.AddToClassList("editor-docked");
            dock.Add(editorTabs);
            dock.Add(editorPlate);
            presetPanel.AddToClassList("editor-docked");
            dock.Add(presetPanel);
            if (!editorInRoom)
            {
                editorInRoom = true;
                editorGroup = -1;
                editorPins = false;
                editorFocus = editorWholeFocus = 1;
                browsing.Clear();
            }
            Show(editorLevelHolder, false);
            garageEditor.style.display = DisplayStyle.Flex;
            RefreshEditor();
            return dock;
        }

        // every frame: the pins follow your car in the room; the drawer closed (or the room left), the editor goes home
        void TickRoomEditor()
        {
            if (!editorInRoom) return;
            OpenEngineLid();
            if (!RoomEditorOpen || editorPlate.panel == null)
            {
                editorInRoom = false;
                editorPlate.RemoveFromClassList("editor-docked");
                editorTabs.RemoveFromClassList("editor-docked");
                garageEditor.Add(editorPlate);
                garageEditor.Add(editorTabs);
                presetPanel.RemoveFromClassList("editor-docked");
                garageEditor.Add(presetPanel);
                Show(editorLevelHolder, true);
                garageEditor.style.display = DisplayStyle.None;
                roomShot = null;
                return;
            }
            PlaceHotspots();
        }

        void EditorShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = GarageFov;
            string shot = editorGroup < 0 ? "CarOverview" : ShotOf(EditorGroups[editorGroup].shot);
            // the hat's shot rises with a tall car so the whole hat stays in frame
            if (shot == "Hat") garage.HatShot(fov, out position, out rotation);
            else garage.CarShot(shot, out position, out rotation);
            // breathing, never still
            float t = Time.unscaledTime;
            position += rotation * new Vector3(Mathf.Sin(t * 0.19f) * 0.04f, Mathf.Sin(t * 0.15f + 1f) * 0.02f, 0f);
        }

        // the bonnet (or engine lid) stands open while the turbo and the supercharger under it are being picked
        void OpenEngineLid()
        {
            if (editorGroup >= 0 && editorPart == EditorPart.Parts + (int)CarPartSlot.Engine && EditorCar) CarLid.HoldOpen(EditorCar);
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
                EditorPart.Rims or EditorPart.RimStyle or EditorPart.Tyre => lift + fwd * 1.3f + right * 0.9f + Vector3.up * 0.4f,
                _ when editorPart == EditorPart.Parts + (int)CarPartSlot.Engine && EngineBehind() => lift - fwd * 0.9f + right * 1.1f + Vector3.up * 1.6f,
                _ when GroupOf(editorPart) == GroupOf(EditorPart.Parts + (int)CarPartSlot.BumperRear) => lift - fwd * 1.2f + right * 1.5f + Vector3.up * 1.7f,
                EditorPart.Hat or EditorPart.Topper => lift + Vector3.up * (HatPlateHeight() + 0.1f),
                _ => lift - right * 0.9f + Vector3.up * 0.9f + fwd * 0.6f,
            };
        }

        // the pin's box and where its point is in it (CarParty.uss .editor-hot)
        const float PinWidth = 48f, PinHeight = 64f, PinTip = 62f, PinGap = 46f;

        void PlaceEditor()
        {
            if (garageEditor == null || garageEditor.style.display == DisplayStyle.None || !garageCam || editorInRoom) return;
            // pop-up headlamps stand up while they are being picked
            if (editorPart == EditorPart.Parts + (int)CarPartSlot.Headlamps) CarPopups.HoldOpen();
            OpenEngineLid();
            PlaceHotspots();
            if (editorGroup < 0) return;
            // seen from the shot itself: turning the car by hand leaves the plate where it is
            Vector3 at = Quaternion.Inverse(rig.Rotation) * (EditorAnchor() - rig.Position);
            float lens = garageCam.pixelHeight * 0.5f / Mathf.Tan(rig.Fov * 0.5f * Mathf.Deg2Rad);
            if (at.z > 0.01f) at = new Vector3(garageCam.pixelWidth * 0.5f + at.x / at.z * lens, garageCam.pixelHeight * 0.5f + at.y / at.z * lens, at.z);
            else at = new Vector3(garageCam.pixelWidth * 0.6f, garageCam.pixelHeight * 0.5f, 1f);
            PlaceNear(editorPlate, at, 70f * root.layout.height / Mathf.Max(1f, garageCam.pixelHeight));
            // the presets' plate (top right, in CAR): the part's plate keeps to its left
            if (presetPanel.resolvedStyle.display != DisplayStyle.Flex) return;
            Rect presets = presetPanel.layout;
            float w = editorPlate.resolvedStyle.width, left = editorPlate.style.left.value.value, top = editorPlate.style.top.value.value;
            if (!float.IsNaN(w) && left + w > presets.xMin - 16f && top < presets.yMax + 16f)
                editorPlate.style.left = Mathf.Max(24f, presets.xMin - 16f - w);
        }

        // the markers on the car, once the camera has got to the whole car; two close together: the lower steps down
        void PlaceHotspots()
        {
            float now = Time.unscaledTime;
            var cam = EditorCamera;
            bool settled = editorInRoom || !rig.Moving(now) || rig.Progress(now) >= 0.8f;
            bool up = editorGroup < 0 && editorPins && settled && root.panel != null && cam
                      && CarPins.Points(EditorCar, editorPoints);
            hotPlaced.Clear();
            for (int g = 0; g < EditorGroups.Length; g++)
            {
                var hot = editorHotButtons[g];
                int point = EditorGroups[g].point;
                bool visible = up && point >= 0 && EditorGroupShown(g);
                Vector3 at = default;
                if (visible)
                {
                    at = cam.WorldToScreenPoint(editorPoints[point]);
                    visible = at.z > 0.1f;
                }
                hot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible)
                {
                    hotLean[g] = float.NaN;
                    continue;
                }
                var panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, cam.pixelHeight - at.y));
                hotPlaced.Add((g, editorHotspots.WorldToLocal(panelPoint)));
            }
            // two points close together from this camera: the later pin leans aside by half a pin, measured from where the
            // others really point (not where they were moved to), so no pin is pushed along a row away from its spot
            hotPlaced.Sort((a, b) => a.at.x.CompareTo(b.at.x));
            var size = root.layout.size;
            for (int i = hotPlaced.Count - 1; i >= 0; i--)
            {
                var (g, at) = hotPlaced[i];
                float lean = 0f;
                for (int j = 0; j < i; j++)
                {
                    var other = hotPlaced[j].at;
                    if (Mathf.Abs(at.y - other.y) < PinHeight * 0.5f && at.x - other.x < PinGap * 0.5f)
                    {
                        lean = other.x + PinGap * 0.5f - at.x;
                        break;
                    }
                }
                // eased: two pins passing each other as the car turns swap places without a jump
                hotLean[g] = float.IsNaN(hotLean[g]) ? lean : Mathf.Lerp(hotLean[g], lean, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.12f));
                at.x += hotLean[g];
                var hot = editorHotButtons[g];
                hot.style.left = Mathf.Clamp(at.x - PinWidth * 0.5f, 24f, Mathf.Max(24f, size.x - PinWidth - 24f));
                hot.style.top = Mathf.Clamp(at.y - PinTip, 24f, Mathf.Max(24f, size.y - PinHeight - 160f));
            }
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
            bool open = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)
                        || pad != null && pad.buttonSouth.wasPressedThisFrame;
            int move = step != 0 ? step : part;
            if (editorGroup < 0 && !editorPins)
            {
                // the whole car: CAR or CUSTOMIZATION
                if (move != 0) FocusEditorWhole(1 - editorWholeFocus);
                if (open)
                {
                    if (editorWholeFocus == 0) OpenEditorGroup(0);
                    else ShowEditorPins();
                }
                return;
            }
            if (editorGroup < 0)
            {
                // the pins: any direction walks them, enter opens one
                if (move != 0)
                {
                    int count = EditorGroups.Length - 1, next = editorFocus;
                    for (int i = 0; i < count; i++)
                    {
                        next = (next - 1 + move + count) % count + 1;
                        if (EditorGroupShown(next)) break;
                    }
                    FocusEditorGroup(next);
                }
                if (open) OpenEditorGroup(editorFocus);
                return;
            }
            if (editorPart == EditorPart.Plate && (step != 0 || open))
            {
                // enter or the pad's button: into the box (not with the press that has just left it)
                if (open && Time.frameCount - plateClosedFrame > 1)
                {
                    editorPlateField.Focus();
                    if (pad != null && pad.buttonSouth.wasPressedThisFrame) ShowOnScreenKeyboard(editorPlateField);
                }
                return;
            }
            if (step != 0) StepEditor(step);
            if (part != 0)
            {
                // round the changes of this part of the car only
                var parts = EditorGroups[editorGroup].parts;
                int at = System.Array.IndexOf(parts, editorPart);
                for (int i = 0; i < parts.Length; i++)
                {
                    at = (at + part + parts.Length) % parts.Length;
                    if (EditorPartShown(parts[at])) break;
                }
                SelectEditorPart(parts[at]);
            }
        }

        // the pearl's second colour is only a choice while the car wears the pearl finish
        static bool PearlPartShown() => CurrentFinish() == (int)PaintFinish.Pearl;

        // the list for a part, in order; -1 is auto paint, stock rims, no hat
        static (int from, int to) EditorRange(EditorPart part, CarModelLibrary library) => KitPart(part, out var slot) ? (-1, CarKit.Count(slot) - 1)
            : ModelledPart(part, out var fitted) ? (-1, PartCount(fitted) - 1) : part switch
        {
            EditorPart.Car => (0, (library ? library.Count : 1) - 1),
            EditorPart.Paint => (-1, NetworkPlayer.PaintColors.Length - 1),
            EditorPart.Finish => (0, CarVisuals.FinishCount - 1),
            EditorPart.Pearl => (-1, NetworkPlayer.PaintColors.Length - 1),
            EditorPart.Rims => (-1, CarVisuals.RimColors.Length - 1),
            EditorPart.Horn => (-1, SoundBank.HornChoices.Length - 1),
            EditorPart.Plate => (0, 0),
            _ => (-1, CarVisuals.HatIds.Length - 1),
        };

        int EditorCurrent(EditorPart part) => KitPart(part, out var slot) ? CurrentKit()[slot]
            : ModelledPart(part, out var fitted) ? PartNow(fitted) : part switch
        {
            EditorPart.Car => CurrentModel(),
            EditorPart.Paint => CurrentColor(),
            EditorPart.Finish => CurrentFinish(),
            EditorPart.Pearl => CurrentPearl(),
            EditorPart.Rims => CurrentRim(),
            EditorPart.Horn => CurrentHorn(),
            EditorPart.Plate => 0,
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
            if (editorPart == EditorPart.Plate) return;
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
            if (ModelledPart(editorPart, out var partSlot))
            {
                PickPart(partSlot, next);
                RefreshEditor();
                return;
            }
            switch (editorPart)
            {
                case EditorPart.Car:
                    EditorLook(next, CurrentColor(), CurrentFinish());
                    SetDownOnLift();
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
            // another car without parts there: out of the pin, back to the whole car
            if (editorGroup >= 0 && !EditorGroupShown(editorGroup))
            {
                editorGroup = -1;
                EditorMove();
            }
            if (editorFocus < 1 || !EditorGroupShown(editorFocus)) editorFocus = 1;
            bool whole = editorGroup < 0;
            for (int g = 0; g < editorHotButtons.Count; g++)
                editorHotButtons[g].EnableInClassList("editor-hot--focus", g == editorFocus);
            Show(editorCarTab, whole && !editorPins);
            Show(editorCustomTab, whole && !editorPins);
            editorCarTab.EnableInClassList("tab--active", editorWholeFocus == 0);
            editorCustomTab.EnableInClassList("tab--active", editorWholeFocus == 1);
            Show(editorBackTab, !whole || editorPins);
            if (!whole && !EditorPartShown(editorPart)) editorPart = System.Array.Find(EditorGroups[editorGroup].parts, EditorPartShown);
            bool several = !whole && System.Array.FindAll(EditorGroups[editorGroup].parts, EditorPartShown).Length > 1;
            for (int i = 0; i < editorTabButtons.Count; i++)
            {
                var part = EditorParts[i].part;
                Show(editorTabButtons[i], several && GroupOf(part) == editorGroup && EditorPartShown(part));
                editorTabButtons[i].EnableInClassList("tab--active", part == editorPart);
            }
            Show(editorPlate, !whole);
            Show(editorHotspots, whole && editorPins);
            RefreshPresets();
            if (whole) return;
            editorGroupName.text = Loc.T(EditorGroups[editorGroup].key);
            Show(editorGroupName, several || ModelledPart(editorPart, out _));
            editorPartName.text = Loc.T(EditorParts[(int)editorPart].key);
            int shown = EditorShown(editorPart);
            bool open = EditorOpen(editorPart, shown, library);
            var (from, to) = EditorRange(editorPart, library);
            editorCount.text = Loc.T("ui.editor.count", ("a", shown - from + 1), ("b", to - from + 1));
            bool plate = editorPart == EditorPart.Plate;
            Show(editorLine, !plate);
            Show(editorPlateField, plate);
            Color? swatch = null;
            string lockText = null;
            string summary = null;
            bool stats = false;
            if (KitPart(editorPart, out var kitSlot))
            {
                editorItem.text = CarKit.ChoiceName(kitSlot, shown);
                if (kitSlot == KitSlot.Neon && shown >= 0) swatch = CarKit.NeonColors[shown];
            }
            else if (ModelledPart(editorPart, out var partSlot)) editorItem.text = PartName(partSlot, shown);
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
                case EditorPart.Plate:
                    if (!PlateFocused) editorPlateField.SetValueWithoutNotify(PlayerProfile.Plate);
                    editorCount.text = PlateCount(editorPlateField.value);
                    summary = Loc.T("ui.garage.plate.hint", ("a", CarPlate.MaxLength));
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
