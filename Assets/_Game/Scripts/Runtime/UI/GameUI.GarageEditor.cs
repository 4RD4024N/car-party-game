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
    /// One bar along the bottom has every part of the car; the open one's choices stand beside the car all at once, a click puts
    /// one on. While a car is being picked the parts are also map pins on the car itself, each opening its place on the bar.
    /// </summary>
    public partial class GameUI
    {
        // in tab order; EditorParts follows it. From Parts on: the car's modelled parts, one for each CarPartSlot
        enum EditorPart { Car, Paint, Finish, Pearl, Rims, RimStyle, Tyre, Neon, Hat, Topper, Horn, Plate, Saved, Parts }

        static readonly (EditorPart part, string key)[] EditorParts = WithParts(new[]
        {
            (EditorPart.Car, "ui.garage.car"), (EditorPart.Paint, "ui.garage.paint"),
            (EditorPart.Finish, "ui.garage.finish"), (EditorPart.Pearl, "ui.garage.pearl"),
            (EditorPart.Rims, "ui.garage.rims"),
            (EditorPart.RimStyle, "kit.rimstyle"), (EditorPart.Tyre, "kit.tyre"),
            (EditorPart.Neon, "kit.neon"),
            (EditorPart.Hat, "ui.garage.hat"), (EditorPart.Topper, "kit.topper"),
            (EditorPart.Horn, "ui.garage.horn"), (EditorPart.Plate, "ui.garage.plate"),
            (EditorPart.Saved, "editor.saved"),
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

        // the bar, in order: a part of the car, the camera that shows it and what is changed there
        static readonly (string key, string shot, EditorPart[] parts)[] EditorGroups =
        {
            ("ui.garage.car", "CarOverview", new[] { EditorPart.Car }),
            ("editor.group.paint", "CarSide", new[] { EditorPart.Paint, EditorPart.Finish, EditorPart.Pearl }),
            ("editor.group.front", "CarFront", PartsIn(CarPartArea.Front)),
            ("editor.group.side", "CarSide", PartsIn(CarPartArea.Side)),
            ("editor.group.rear", "CarRear", PartsIn(CarPartArea.Rear)),
            ("part.engine", EngineShot, PartsIn(CarPartArea.Engine)),
            ("editor.group.wheels", "CarWheelRight", new[] { EditorPart.RimStyle, EditorPart.Rims, EditorPart.Tyre }),
            ("kit.neon", "CarSide", new[] { EditorPart.Neon }),
            ("editor.group.extras", "Hat", new[] { EditorPart.Hat, EditorPart.Topper }),
            ("ui.garage.horn", "CarFront", new[] { EditorPart.Horn }),
            ("ui.garage.plate", "CarFront", new[] { EditorPart.Plate }),
            ("editor.saved", "CarOverview", new[] { EditorPart.Saved }),
        };

        // the pins on the car: a name, what it opens and where it stands (MenuGarage.CarPoints)
        static readonly (string key, EditorPart part, int point)[] EditorPinSpots =
        {
            ("editor.group.paint", EditorPart.Paint, 0),
            ("editor.group.front", PartsIn(CarPartArea.Front)[0], 1),
            ("ui.garage.horn", EditorPart.Horn, 2),
            ("editor.group.rims", EditorPart.RimStyle, 3),
            ("kit.tyre", EditorPart.Tyre, 4),
            ("editor.group.side", PartsIn(CarPartArea.Side)[0], 5),
            ("kit.neon", EditorPart.Neon, 6),
            ("editor.group.rear", PartsIn(CarPartArea.Rear)[0], 7),
            ("ui.garage.hat", EditorPart.Hat, 8),
            ("kit.topper", EditorPart.Topper, 9),
            ("ui.garage.plate", EditorPart.Plate, 10),
            ("part.engine", PartsIn(CarPartArea.Engine)[0], 11),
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
        // the open place on the bar (EditorGroups)
        int editorGroup;
        VisualElement garageEditor, editorPlate, editorTabs, editorSubtabs, editorStats, editorHotspots, editorGrid;
        ScrollView editorChoices;
        GlyphText editorHint;
        int editorOpenedFrame;
        readonly List<Button> editorHotButtons = new(), editorGroupTabs = new();
        readonly Vector3[] editorPoints = new Vector3[CarPins.Count];
        // the editor docked in the room's Garage drawer (its bar and choices in the drawer, the pins on your own car)
        bool editorInRoom;
        Button editorReset;
        readonly List<(int pin, Vector2 at)> hotPlaced = new();
        // how far each pin leans aside from its neighbour now (eased; NaN while it is not out)
        readonly float[] hotLean = System.Array.ConvertAll(EditorPinSpots, _ => float.NaN);
        VisualElement editorLine;
        TextField editorPlateField;
        int plateClosedFrame = -10;
        Label editorItem, editorLock, editorCount, editorSummary;
        // the paint catalogue: the shown paint as a chip with its codes, and a dot for each family that goes to it in the list
        VisualElement paintChip, paintFamilies;
        Label paintCode, paintHex;
        readonly List<Button> paintDots = new();
        readonly Dictionary<PaintFamily, VisualElement> paintHeads = new();
        readonly List<Button> editorTabButtons = new();
        readonly List<VisualElement[]> editorPips = new();
        // the choices on show, in order, and their tiles
        readonly List<int> editorItems = new();
        readonly List<Button> editorPicks = new();
        // where each tile stands
        readonly List<(int row, int column)> editorSpots = new();
        string editorGridKey;
        // a locked item being looked at, per part (-2 none)
        readonly Dictionary<EditorPart, int> browsing = new();

        void BuildGarageEditor()
        {
            garageEditor = With(new VisualElement(), "garage-editor");
            garageEditor.pickingMode = PickingMode.Ignore;

            editorHotspots = With(new VisualElement(), "editor-hotspots");
            editorHotspots.pickingMode = PickingMode.Ignore;
            foreach (var (pinKey, pinPart, _) in EditorPinSpots)
            {
                var part = pinPart;
                var hot = With(new Button(() => OpenEditorPart(part)) { focusable = false }, "editor-hot");
                // a map pin: a teardrop head whose point sits on the spot, a dot in it
                var head = With(new VisualElement(), "editor-hot-head");
                head.pickingMode = PickingMode.Ignore;
                hot.Add(head);
                var dot = With(new VisualElement(), "editor-hot-dot");
                dot.pickingMode = PickingMode.Ignore;
                hot.Add(dot);
                var name = Loc.Bind(Text("", "editor-hot-label"), pinKey);
                name.pickingMode = PickingMode.Ignore;
                hot.Add(name);
                hot.style.display = DisplayStyle.None;
                editorHotButtons.Add(hot);
                editorHotspots.Add(hot);
            }
            garageEditor.Add(editorHotspots);

            editorPlate = With(new VisualElement(), "garage-editor-plate");
            editorSubtabs = With(new VisualElement(), "segments", "editor-subtabs");
            editorPlate.Add(editorSubtabs);
            BuildPaintChip();
            editorItem = Text("", "garage-editor-item");
            editorItem.enableRichText = false;
            editorCount = Text("", "garage-editor-count");
            editorPlate.Add(editorLine = With(new VisualElement(), "garage-editor-line"));
            editorLine.Add(editorItem);
            editorLine.Add(editorCount);
            editorLock = Text("", "garage-lock");
            editorPlate.Add(editorLock);
            editorPlate.Add(PlateField());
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
            BuildPaintFamilies();
            editorChoices = With(new ScrollView(ScrollViewMode.Vertical), "editor-choices");
            editorChoices.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            editorGrid = With(new VisualElement(), "editor-grid");
            editorChoices.Add(editorGrid);
            editorPlate.Add(editorChoices);
            editorPlate.Add(editorReset = DevReset(() =>
            {
                browsing.Clear();
                RefreshEditor();
            }));
            garageEditor.Add(editorPlate);

            editorTabs = With(new VisualElement(), "segments", "garage-editor-tabs");
            editorTabs.Add(BarKey(-1));
            // in each group's own order; kept by part for RefreshEditor
            var partTabs = new Button[EditorParts.Length];
            for (int g = 0; g < EditorGroups.Length; g++)
            {
                int group = g;
                var place = Loc.Bind(Btn("", () => OpenEditorGroup(group), "tab"), EditorGroups[g].key);
                editorGroupTabs.Add(place);
                editorTabs.Add(place);
                foreach (var part in EditorGroups[g].parts)
                {
                    var which = part;
                    var tab = Loc.Bind(Btn("", () => SelectEditorPart(which), "tab"), EditorParts[(int)part].key);
                    partTabs[(int)part] = tab;
                    editorSubtabs.Add(tab);
                }
            }
            editorTabButtons.AddRange(partTabs);
            editorTabs.Add(BarKey(1));
            garageEditor.Add(editorTabs);

            // lower left: out of here, and the keys for what is open
            var foot = With(new VisualElement(), "editor-foot");
            foot.pickingMode = PickingMode.Ignore;
            foot.Add(Loc.Bind(Btn("", LeaveEditor, "btn-small", "sound-back"), "ui.back"));
            foot.Add(editorHint = With(new GlyphText(), "editor-foot-keys"));
            garageEditor.Add(foot);
            BuildPresetPanel();
            garageEditor.style.display = DisplayStyle.None;
            root.Add(garageEditor);
        }

        // the shown paint, large, with its catalogue code and its HEX code on it
        void BuildPaintChip()
        {
            paintChip = With(new VisualElement(), "paint-chip");
            paintCode = Text("", "paint-chip-code");
            paintHex = Text("", "paint-chip-hex");
            paintChip.Add(paintCode);
            paintChip.Add(paintHex);
            editorPlate.Add(paintChip);
        }

        void BuildPaintFamilies()
        {
            paintFamilies = With(new VisualElement(), "paint-families");
            foreach (PaintFamily family in System.Enum.GetValues(typeof(PaintFamily)))
            {
                var which = family;
                var dot = With(new Button(() => ShowPaintFamily(which)) { focusable = false, text = "" }, "paint-family");
                // the family's own look: the paint in the middle of it
                var members = System.Array.FindAll(PaintCatalog.Order, i => PaintCatalog.Paints[i].Family == which);
                var colour = With(new VisualElement(), "paint-family-dot");
                colour.pickingMode = PickingMode.Ignore;
                colour.style.backgroundColor = PaintCatalog.Colors[members[(members.Length - 1) / 2]];
                dot.Add(colour);
                paintDots.Add(dot);
                paintFamilies.Add(dot);
            }
            editorPlate.Add(paintFamilies);
        }

        // the list to a family's heading; the car keeps its paint
        void ShowPaintFamily(PaintFamily family)
        {
            if (!paintHeads.TryGetValue(family, out var head)) return;
            float room = editorChoices.contentViewport.layout.height, all = editorChoices.contentContainer.layout.height;
            if (!(room > 0f && all > 0f)) return;
            SoundBank.PlayUi(SoundBank.UiTick, 0.5f);
            editorChoices.scrollOffset = new Vector2(0f, Mathf.Clamp(head.layout.y, 0f, Mathf.Max(0f, all - room)));
        }

        static bool PaintPart(EditorPart part) => part is EditorPart.Paint or EditorPart.Pearl;

        void RefreshPaintChip(int shown)
        {
            bool paints = PaintPart(editorPart);
            Show(paintChip, paints);
            Show(paintFamilies, paints);
            if (!paints) return;
            // no paint of its own chosen (the room's colour, the plain hue shift): the car's colour, without a code
            var local = NetworkPlayer.Local;
            int paint = shown >= 0 ? shown : editorPart == EditorPart.Pearl ? CurrentColor() : -1;
            var colour = paint >= 0 && paint < PaintCatalog.Count ? PaintCatalog.Colors[paint] : local ? local.OwnColor : NetworkPlayer.SlotColors[0];
            paintChip.style.backgroundColor = colour;
            paintCode.text = shown >= 0 ? PaintCatalog.Paints[shown].Code : "";
            paintHex.text = shown >= 0 ? PaintCatalog.Paints[shown].Hex : "";
            // dark ink on a light paint
            bool light = 0.2126f * colour.r + 0.7152f * colour.g + 0.0722f * colour.b > 0.55f;
            paintChip.EnableInClassList("paint-chip--light", light);
            for (int i = 0; i < paintDots.Count; i++)
                paintDots[i].EnableInClassList("paint-family--on", shown >= 0 && (int)PaintCatalog.Paints[shown].Family == i);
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
                editorGroup = 0;
                browsing.Clear();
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

        void OpenEditorGroup(int group)
        {
            if (group < 0 || group >= EditorGroups.Length || !EditorGroupShown(group)) return;
            OpenEditorPart(System.Array.Find(EditorGroups[group].parts, EditorPartShown));
        }

        void OpenEditorPart(EditorPart part)
        {
            int group = GroupOf(part);
            if (!EditorGroupShown(group)) return;
            if (!EditorPartShown(part)) part = System.Array.Find(EditorGroups[group].parts, EditorPartShown);
            bool moved = group != editorGroup;
            if (!moved && part == editorPart) return;
            SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            editorGroup = group;
            editorPart = part;
            presetSaid = null;
            if (moved) carTurn.Return();
            RefreshEditor();
            if (moved) EditorMove();
        }

        // Q / E and the shoulder buttons: the next part of the car on the bar
        void StepEditorGroup(int step)
        {
            int at = editorGroup;
            do at = (at + step + EditorGroups.Length) % EditorGroups.Length;
            while (!EditorGroupShown(at) && at != editorGroup);
            OpenEditorGroup(at);
        }

        // Tab and the triggers: the next change at the same part
        void StepEditorPart(int step)
        {
            var shown = System.Array.FindAll(EditorGroups[editorGroup].parts, EditorPartShown);
            if (shown.Length < 2) return;
            SelectEditorPart(shown[(System.Array.IndexOf(shown, editorPart) + step + shown.Length) % shown.Length]);
        }

        void LeaveEditor()
        {
            if (editorInRoom) CloseRoomDrawer();
            else GarageBackStep();
        }

        // the whole car in the picture: its parts are pins too
        bool EditorWholeCar => editorPart is EditorPart.Car or EditorPart.Saved;

        // the camera to what is being changed: the menu garage's moves, or the room's shots round your own car (held while a part is open)
        void EditorMove()
        {
            if (!editorInRoom)
            {
                Go(EditorShot);
                return;
            }
            if (EditorWholeCar)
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

        /// <summary>The room's Car tab: the same editor as the menu garage's, over the lobby, round your own car.</summary>
        void OpenRoomEditor()
        {
            if (!editorInRoom)
            {
                editorInRoom = true;
                editorOpenedFrame = Time.frameCount;
                editorGroup = 0;
                editorPart = EditorPart.Car;
                browsing.Clear();
            }
            garageEditor.style.display = DisplayStyle.Flex;
            RefreshEditor();
        }

        // every frame: the pins follow your car in the room; the tab left (or the room), the editor goes home
        void TickRoomEditor()
        {
            if (!editorInRoom) return;
            OpenEngineLid();
            if (!RoomEditorOpen)
            {
                editorInRoom = false;
                garageEditor.style.display = DisplayStyle.None;
                roomShot = null;
                return;
            }
            PlaceHotspots();
            // the host put another car on you than the one written here
            if (editorSeen != EditorSeen()) RefreshEditor();
            // not with the press that opened it
            if (Time.frameCount == editorOpenedFrame || IntroPlaying) return;
            var pad = PadActive() ? Gamepad.current : null;
            bool typing = ChatFocused || PlateFocused;
            EditorInput(Keyboard.current, pad, typing);
            if (pad == null || !pad.buttonEast.wasPressedThisFrame) return;
            PlayBackSound();
            if (PlateFocused) ClosePlateField();
            else CloseRoomDrawer();
        }

        void EditorShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            // a narrow screen has less room beside the choices: the whole car needs a wider lens
            fov = GarageFov * Mathf.Lerp(1.25f, 1f, Mathf.InverseLerp(4f / 3f, 1.6f, garageCam ? garageCam.aspect : 1.78f));
            string shot = ShotOf(EditorGroups[editorGroup].shot);
            // side on the car is at its longest, and the choices take a fifth of the screen
            if (shot == "CarSide") fov *= 1.2f;
            // the hat's shot rises with a tall car so the whole hat stays in frame
            if (shot == "Hat" && editorPart == EditorPart.Hat) garage.HatShot(fov, out position, out rotation);
            else garage.CarShot(shot == "Hat" ? "CarRoof" : shot, out position, out rotation);
            // the choices lie over the right side and the bar over the top: the car to the middle of what is left
            float across = root.layout.width, up = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float covered = editorPlate.layout.width;
            if (across > 1f && !float.IsNaN(covered) && garageCam)
            {
                float yaw = Mathf.Atan((covered + 32f) / across * up * garageCam.aspect) * Mathf.Rad2Deg;
                rotation *= Quaternion.Euler(Mathf.Atan(-0.05f * up) * Mathf.Rad2Deg, yaw, 0f);
                // turned about its own upright, the picture stays level
                rotation = Quaternion.LookRotation(rotation * Vector3.forward);
            }
            // breathing, never still
            float t = UiClock.Now;
            position += rotation * new Vector3(Mathf.Sin(t * 0.19f) * 0.04f, Mathf.Sin(t * 0.15f + 1f) * 0.02f, 0f);
        }

        // the bonnet (or engine lid) stands open while the turbo and the supercharger under it are being picked
        void OpenEngineLid()
        {
            if (editorPart == EditorPart.Parts + (int)CarPartSlot.Engine && EditorCar) CarLid.HoldOpen(EditorCar);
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
        }

        // the markers on the car, once the camera has got to the whole car; two close together: the lower steps down
        void PlaceHotspots()
        {
            float now = UiClock.Now;
            var cam = EditorCamera;
            bool settled = editorInRoom || !rig.Moving(now) || rig.Progress(now) >= 0.8f;
            bool up = EditorWholeCar && settled && root.panel != null && cam
                      && CarPins.Points(EditorCar, editorPoints);
            hotPlaced.Clear();
            for (int g = 0; g < EditorPinSpots.Length; g++)
            {
                var hot = editorHotButtons[g];
                int point = EditorPinSpots[g].point;
                bool visible = up && EditorGroupShown(GroupOf(EditorPinSpots[g].part));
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
                hotLean[g] = float.IsNaN(hotLean[g]) ? lean : Mathf.Lerp(hotLean[g], lean, 1f - Mathf.Exp(-UiClock.Delta / 0.12f));
                at.x += hotLean[g];
                var hot = editorHotButtons[g];
                hot.style.left = Mathf.Clamp(at.x - PinWidth * 0.5f, 24f, Mathf.Max(24f, size.x - PinWidth - 24f));
                hot.style.top = Mathf.Clamp(at.y - PinTip, 84f, Mathf.Max(84f, size.y - PinHeight - 80f));
            }
        }

        void EditorInput(Keyboard keys, Gamepad pad, bool typing)
        {
            if (typing) return;
            int across = 0, down = 0, part = 0, sub = 0;
            bool save = false;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) across = -1;
                else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) across = 1;
                else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) down = -1;
                else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) down = 1;
                else if (keys.qKey.wasPressedThisFrame) part = -1;
                else if (keys.eKey.wasPressedThisFrame) part = 1;
                else if (keys.tabKey.wasPressedThisFrame) sub = keys.shiftKey.isPressed ? -1 : 1;
                save = keys.xKey.wasPressedThisFrame;
            }
            if (pad != null && across == 0 && down == 0 && part == 0 && sub == 0)
            {
                var dir = PadDirection(pad);
                if (dir.x != 0f) across = (int)dir.x;
                else if (dir.y != 0f) down = dir.y > 0f ? -1 : 1;
                if (pad.leftShoulder.wasPressedThisFrame) part = -1;
                if (pad.rightShoulder.wasPressedThisFrame) part = 1;
                if (pad.leftTrigger.wasPressedThisFrame) sub = -1;
                if (pad.rightTrigger.wasPressedThisFrame) sub = 1;
                save |= pad.buttonWest.wasPressedThisFrame;
            }
            if (part != 0)
            {
                StepEditorGroup(part);
                return;
            }
            if (sub != 0)
            {
                StepEditorPart(sub);
                return;
            }
            bool open = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)
                        || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (editorPart == EditorPart.Plate)
            {
                // enter or the pad's button: into the box (not with the press that has just left it)
                if (open && Time.frameCount - plateClosedFrame > 1)
                {
                    editorPlateField.Focus();
                    if (pad != null && pad.buttonSouth.wasPressedThisFrame) ShowOnScreenKeyboard(editorPlateField);
                }
                return;
            }
            if (editorPart == EditorPart.Saved)
            {
                if (across + down != 0) PresetSlot((presetTarget + across + down + CarPresets.Count) % CarPresets.Count);
                else if (open) UsePreset();
                else if (save && presetSave.enabledSelf) SavePreset();
                return;
            }
            if (across != 0) StepEditor(across, wrap: true);
            else if (down != 0) StepEditorRow(down);
        }

        // tiles in a row (CarParty.uss .pick--colour, .pick--card)
        const int ColourColumns = 6;

        static bool ColourPart(EditorPart part) => part is EditorPart.Paint or EditorPart.Pearl or EditorPart.Rims or EditorPart.Neon;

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
            EditorPart.Plate or EditorPart.Saved => (0, 0),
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
            EditorPart.Plate or EditorPart.Saved => 0,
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

        // up and down: the tile under or over this one, or the last of a shorter row
        void StepEditorRow(int down)
        {
            if (editorSpots.Count == 0) return;
            int at = Mathf.Max(0, editorItems.IndexOf(EditorShown(editorPart)));
            var (row, column) = editorSpots[at];
            int to = editorSpots.FindLastIndex(s => s.row == row + down && s.column <= column);
            if (to >= 0) StepEditor(to - at, wrap: false);
        }

        // along the tiles: sideways round the end, up and down only while there is a row
        void StepEditor(int step, bool wrap)
        {
            int count = editorItems.Count;
            if (count == 0 || step == 0) return;
            int at = Mathf.Max(0, editorItems.IndexOf(EditorShown(editorPart))), next = at + step;
            if (wrap) next = (next + count) % count;
            else if (next < 0 || next >= count) return;
            PickEditorItem(editorItems[next]);
            if (next < editorPicks.Count) ShowEditorPick(editorPicks[next]);
        }

        // the pick in the middle of the list, so the ones before and after it are in sight too
        bool ShowEditorPick(VisualElement pick)
        {
            float room = editorChoices.contentViewport.layout.height, all = editorChoices.contentContainer.layout.height;
            if (!(room > 0f && all > 0f && pick.layout.height > 0f)) return false; // not laid out yet (NaN too)
            float at = pick.ChangeCoordinatesTo(editorChoices.contentContainer, Vector2.zero).y + pick.layout.height * 0.5f;
            editorChoices.scrollOffset = new Vector2(0f, Mathf.Clamp(at - room * 0.5f, 0f, Mathf.Max(0f, all - room)));
            return true;
        }

        void PickEditorItem(int next)
        {
            var library = Library;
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

        string EditorItemName(EditorPart part, int index, CarModelLibrary library)
        {
            if (KitPart(part, out var kitSlot)) return CarKit.ChoiceName(kitSlot, index);
            if (ModelledPart(part, out var partSlot)) return PartName(partSlot, index);
            return part switch
            {
                EditorPart.Car => library ? CarModelLibrary.ShownName(library[index].displayName) : "—",
                EditorPart.Paint => index < 0 ? Loc.T("ui.rules.auto") : PlayerProfile.ColorName(index),
                EditorPart.Finish => PlayerProfile.FinishName(index),
                EditorPart.Pearl => index < 0 ? Loc.T("ui.garage.pearl.shift") : PlayerProfile.ColorName(index),
                EditorPart.Rims => PlayerProfile.RimName(index),
                EditorPart.Horn => PlayerProfile.HornName(index),
                EditorPart.Hat => PlayerProfile.HatName(index),
                _ => "",
            };
        }

        static Color? EditorItemColour(EditorPart part, int index) => index < 0 ? null : part switch
        {
            EditorPart.Paint or EditorPart.Pearl => NetworkPlayer.PaintColors[index],
            EditorPart.Rims => CarVisuals.RimColors[index],
            EditorPart.Neon => CarKit.NeonColors[index],
            _ => null,
        };

        static int EditorItemLevel(EditorPart part, int index) => part switch
        {
            EditorPart.Paint => Progression.PaintLevel(index),
            _ => Progression.FinishLevel(index),
        };

        // every choice of the open part as a tile; built again only for another list
        void BuildEditorPicks(CarModelLibrary library)
        {
            // the car's own parts differ from car to car
            string key = $"{editorPart}:{(ModelledPart(editorPart, out _) ? CurrentModel() : -1)}:{Progression.Xp}:{WheelTickets.Spent}:{Progression.ExtraCar}:{Loc.Language}";
            if (key == editorGridKey) return;
            editorGridKey = key;
            editorItems.Clear();
            editorPicks.Clear();
            editorSpots.Clear();
            paintHeads.Clear();
            editorGrid.Clear();
            if (editorPart is EditorPart.Plate or EditorPart.Saved) return;
            var (from, to) = EditorRange(editorPart, library);
            bool colours = ColourPart(editorPart), paints = PaintPart(editorPart);
            int row = -1, column = 0;
            int last = editorPart == EditorPart.Car && Progression.ExtraCar ? to + 1 : to;
            for (int n = from; n <= last; n++)
            {
                // the paints stand by family, each under its name
                int i = n > to ? CarModelLibrary.Extra : paints && n >= 0 ? PaintCatalog.Order[n] : n;
                bool heads = paints && i >= 0 && !paintHeads.ContainsKey(PaintCatalog.Paints[i].Family);
                if (heads)
                {
                    var family = PaintCatalog.Paints[i].Family;
                    var head = Text(Loc.T(PaintCatalog.FamilyKey(family)), "paint-head");
                    paintHeads[family] = head;
                    editorGrid.Add(head);
                }
                if (editorPart == EditorPart.Car && library && library.Selectable(i) != i) continue;
                int index = i;
                var tile = With(new Button(() => PickEditorItem(index)) { focusable = false, text = "" }, "pick", colours ? "pick--colour" : "pick--card");
                string name = EditorItemName(editorPart, i, library);
                var colour = EditorItemColour(editorPart, i);
                bool newRow = row < 0 || heads || colour == null || editorItems[^1] < 0 || ++column >= ColourColumns;
                if (newRow) (row, column) = (row + 1, 0);
                editorSpots.Add((row, column));
                if (paints && i >= 0) tile.AddToClassList("pick--paint");
                if (colour != null) tile.style.backgroundColor = colour.Value;
                else
                {
                    if (colours) tile.AddToClassList("pick--plain");
                    var label = Text(name, "pick-name");
                    label.enableRichText = false;
                    label.pickingMode = PickingMode.Ignore;
                    tile.Add(label);
                }
                if (colours)
                {
                    var tick = With(new VisualElement(), "pick-tick");
                    tick.Add(Tick());
                    tick.pickingMode = PickingMode.Ignore;
                    tile.Add(tick);
                }
                if (!EditorOpen(editorPart, i, library))
                {
                    tile.AddToClassList("pick--locked");
                    var level = Text(editorPart == EditorPart.Car ? Loc.T("ui.feed.wheel") : Loc.T("editor.level", ("a", EditorItemLevel(editorPart, i))), "pick-lock");
                    level.pickingMode = PickingMode.Ignore;
                    tile.Add(level);
                }
                editorItems.Add(i);
                editorPicks.Add(tile);
                editorGrid.Add(tile);
            }
            editorChoices.scrollOffset = Vector2.zero;
            int now = editorItems.IndexOf(EditorShown(editorPart));
            if (now < 0) return;
            var shown = editorPicks[now];
            // a list just opened gets its size a few frames later: again until it stays where it is
            float before = -1f;
            bool settled = false;
            shown.schedule.Execute(() =>
            {
                if (!ShowEditorPick(shown)) return;
                settled = Mathf.Approximately(before, editorChoices.scrollOffset.y);
                before = editorChoices.scrollOffset.y;
            }).StartingIn(30).Every(40).Until(() => settled);
        }

        (int, int, int, int, int, int) editorSeen;

        static (int, int, int, int, int, int) EditorSeen() =>
            (CurrentModel(), CurrentColor(), CurrentFinish(), CurrentRim(), CurrentHat(), CurrentPearl());

        void RefreshEditor()
        {
            if (garageEditor == null) return;
            editorSeen = EditorSeen();
            var library = Library;
            if (editorPart == EditorPart.Pearl && !PearlPartShown()) editorPart = EditorPart.Finish;
            // another car without parts there: back to the whole car
            if (!EditorGroupShown(editorGroup))
            {
                editorGroup = 0;
                editorPart = EditorPart.Car;
                EditorMove();
            }
            if (!EditorPartShown(editorPart)) editorPart = System.Array.Find(EditorGroups[editorGroup].parts, EditorPartShown);
            for (int g = 0; g < editorGroupTabs.Count; g++)
            {
                Show(editorGroupTabs[g], EditorGroupShown(g));
                editorGroupTabs[g].EnableInClassList("tab--active", g == editorGroup);
            }
            bool several = System.Array.FindAll(EditorGroups[editorGroup].parts, EditorPartShown).Length > 1;
            Show(editorSubtabs, several);
            for (int i = 0; i < editorTabButtons.Count; i++)
            {
                var part = EditorParts[i].part;
                Show(editorTabButtons[i], several && GroupOf(part) == editorGroup && EditorPartShown(part));
                editorTabButtons[i].EnableInClassList("tab--active", part == editorPart);
            }
            Show(editorHotspots, EditorWholeCar);
            bool plate = editorPart == EditorPart.Plate, saved = editorPart == EditorPart.Saved;
            Show(presetPanel, saved);
            Show(editorGrid, !plate && !saved);
            BuildEditorPicks(library);
            if (saved) RefreshPresets();

            editorHint.Key = saved ? "ui.editor.hint.saved" : plate ? "ui.editor.hint.plate" : several ? "ui.editor.hint.sub" : "ui.editor.hint";
            int shown = EditorShown(editorPart), current = EditorCurrent(editorPart);
            bool open = EditorOpen(editorPart, shown, library);
            for (int i = 0; i < editorPicks.Count; i++)
            {
                bool on = editorItems[i] == current;
                editorPicks[i].EnableInClassList("pick--on", on);
                editorPicks[i].EnableInClassList("pick--look", !open && editorItems[i] == shown);
                var tick = editorPicks[i].Q(className: "pick-tick");
                if (tick != null) Show(tick, on);
            }
            Show(editorReset, editorPart == EditorPart.Car && !editorInRoom);
            Show(editorLine, !saved);
            Show(editorPlateField, plate);
            Show(editorCount, plate);
            RefreshPaintChip(shown);
            editorItem.text = plate ? "" : EditorItemName(editorPart, shown, library);
            editorItem.EnableInClassList("picker-name--locked", !open);
            Show(editorLock, !open);
            if (!open) editorLock.text = editorPart == EditorPart.Car ? Loc.T("ui.garage.car.locked") : Loc.T("ui.garage.locked", ("a", EditorItemLevel(editorPart, shown)));
            string summary = null;
            var tuning = editorPart == EditorPart.Car && library ? library[shown].tuning : null;
            Show(editorStats, tuning != null);
            if (tuning != null)
            {
                summary = CarModelLibrary.ShownSummary(library[shown].displayName, tuning.summary);
                int[] ratings = { tuning.SpeedRating, tuning.AccelerationRating, tuning.HandlingRating, tuning.WeightRating };
                for (int s = 0; s < ratings.Length; s++)
                    for (int i = 0; i < 5; i++) editorPips[s][i].EnableInClassList("stat-pip--on", i < ratings[s]);
            }
            if (plate)
            {
                if (!PlateFocused) editorPlateField.SetValueWithoutNotify(PlayerProfile.Plate);
                editorCount.text = PlateCount(editorPlateField.value);
                summary = Loc.T("ui.garage.plate.hint", ("a", CarPlate.MaxLength));
            }
            editorSummary.text = summary ?? "";
            Show(editorSummary, summary != null);
        }
    }
}
