using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>The title menu as a 3D garage on the free-roam ground; the camera swings between its stations.</summary>
    public partial class GameUI
    {
        const float AnchorWidth = 640f, AnchorHeight = 56f, LabelGap = 54f;
        readonly List<(VisualElement anchor, Vector2 at, float wide)> placed = new();
        // the art's cameras are framed for 55 degrees
        const float TitleFov = 55f, GarageFov = 46f, ScreenFov = 55f, ExitFov = 55f;
        // single player: the screen goes dark as the camera nears the board, and the session starts on the dark frame
        // (starting the host stalls a few frames; the loading panel after it is the same navy)
        const float SoloDarkFrom = 0.35f, SoloDarkTo = 0.95f, SoloStart = 1.05f;

        static readonly (GarageSpot spot, string key)[] SpotKeys =
        {
            (GarageSpot.Solo, "ui.title.solo"), (GarageSpot.Online, "ui.title.online"), (GarageSpot.FreeDrive, "ui.title.freedrive"),
            (GarageSpot.Garage, "ui.title.garage"), (GarageSpot.Stats, "ui.title.stats"), (GarageSpot.Settings, "ui.title.settings"),
            (GarageSpot.Quit, "ui.title.quit"),
        };

        MenuGarage garage;
        bool garageFailed, garageActive, garageEnteredOnce;
        Camera garageCam;
        readonly GarageCameraRig rig = new();
        GarageDisplay? station;
        Action garagePending;
        float garagePendingAt;
        bool menuKeys;

        VisualElement garageLabels, quitPlate, garageFade, garageWhite, garageHints;
        Label garageHintText;
        readonly Dictionary<GarageSpot, Button> spotLabels = new();
        Label spotOnlineTag;
        GarageSpot focusSpot = GarageSpot.Solo;
        float fadeOutFrom = -1f;
        float soloAt = -1f;

        // quit: 1 at the door asking, 2 walking out
        int quitStage;
        float quitAt;
        // free drive: 1 the car rolling out, 2 the camera settling in behind it
        int driveStage;
        float driveAt;
        LocalCarDriver driving;
        // back from free roam: 1 the dip, 2 flying in
        int returnStage;
        float returnAt;

        UIDocument deviceDoc;
        PanelSettings devicePanel;
        RenderTexture deviceTexture;
        VisualElement deviceRoot;
        GarageDisplay? deviceOn;
        bool devicePowered;
        int mainMenuIndex = -1;

        int settingsDrawer;

        /// <summary>The panel the garage's screens show (tests look for buttons in it).</summary>
        public static VisualElement DeviceRoot { get; private set; }

        /// <summary>True while the title menu is the 3D garage.</summary>
        public bool GarageMenuActive => garageActive;

        /// <summary>The garage set (tests check where it stands).</summary>
        public MenuGarage GarageSet => garage;

        /// <summary>The camera has arrived and holds its shot, nothing is in motion.</summary>
        public bool GarageSettled => garageActive && rig.Settled(UiClock.Now) && driveStage == 0 && returnStage == 0 && arriveStage == 0 && quitStage != 2
                                     && (deviceOn == null || devicePowered && garage.DisplayPowered(deviceOn.Value));

        /// <summary>A camera move is under way (tests take a frame of one).</summary>
        public bool GarageMoving => garageActive && rig.Moving(UiClock.Now);

        void BuildGarageTitle()
        {
            garageLabels = With(new VisualElement(), "garage-labels");
            garageLabels.pickingMode = PickingMode.Ignore;
            foreach (var (spot, key) in SpotKeys)
            {
                var which = spot;
                var label = Loc.Bind(With(new Button(() => GarageSelect(which)) { focusable = false }, "garage-label"), key);
                label.RegisterCallback<PointerEnterEvent>(_ => FocusSpot(which));
                var pin = With(new VisualElement(), "garage-label-pin");
                pin.pickingMode = PickingMode.Ignore;
                label.Add(pin);
                if (spot == GarageSpot.Online)
                {
                    spotOnlineTag = Loc.Bind(Text("", "garage-label-tag"), "menu.online.off");
                    spotOnlineTag.pickingMode = PickingMode.Ignore;
                    label.Add(spotOnlineTag);
                }
                label.style.display = DisplayStyle.None;
                spotLabels[spot] = label;
                // a wide box at the point, the strip centred in it at the width of its text
                var anchor = With(new VisualElement(), "garage-label-anchor");
                anchor.pickingMode = PickingMode.Ignore;
                anchor.Add(label);
                garageLabels.Add(anchor);
            }
            root.Add(garageLabels);
            BuildChestLabels();
            titleScreen.pickingMode = PickingMode.Ignore;

            BuildTrophyPlaque();
            BuildGarageEditor();

            garageHints = With(new VisualElement(), "garage-hints");
            garageHints.Add(Loc.Bind(Btn("", () => GarageBackStep(), "btn-small", "sound-back"), "ui.back"));
            garageHintText = Text("", "garage-hints-text");
            garageHintText.pickingMode = PickingMode.Ignore;
            garageHints.Add(garageHintText);
            garageHints.pickingMode = PickingMode.Ignore;
            garageHints.style.display = DisplayStyle.None;
            root.Add(garageHints);

            quitPlate = With(new VisualElement(), "panel", "garage-quit", "anim-in", "pop");
            quitPlate.Add(Loc.Bind(Text("", "garage-quit-title"), "ui.title.quit.ask"));
            var buttons = With(new VisualElement(), "row");
            buttons.Add(Loc.Bind(Btn("", ConfirmQuit, "btn-primary", "grow"), "ui.title.quit.yes"));
            buttons.Add(Loc.Bind(Btn("", CancelQuit, "grow", "sound-back"), "ui.title.quit.no"));
            quitPlate.Add(buttons);
            quitPlate.Add(With(GlyphText.FromKey("ui.title.quit.keys"), "muted", "garage-quit-keys"));
            quitPlate.style.display = DisplayStyle.None;
            root.Add(quitPlate);

            garageFade = With(new VisualElement(), "garage-fade");
            garageFade.pickingMode = PickingMode.Ignore;
            garageFade.style.opacity = 0f;
            garageFade.style.display = DisplayStyle.None;
            root.Add(garageFade);

            garageWhite = With(new VisualElement(), "garage-white");
            garageWhite.pickingMode = PickingMode.Ignore;
            garageWhite.style.opacity = 0f;
            garageWhite.style.display = DisplayStyle.None;
            root.Add(garageWhite);

            Achievements.Hook();
            Achievements.Earned += OnAchievement;
        }

        void OnAchievement(Achievements.Achievement a)
        {
            if (feed == null) return;
            feed.Push(Loc.T("ach.earned"), a.Name, new Color(1f, 0.78f, 0.17f));
        }

        bool UseGarage() => !garageFailed && (garageActive || chaseCamera || Camera.main);

        static bool GroundLoaded()
        {
            foreach (var name in new[] { "Map_Ground", "Map_Lobby" })
            {
                var s = SceneManager.GetSceneByName(name);
                if (s.IsValid() && s.isLoaded) return true;
            }
            return false;
        }

        // the building stands on the free-roam ground and in the room lobby whenever one is loaded, menu or not
        void TickGarageSite()
        {
            if (garageFailed) return;
            if (!garage)
            {
                if (!GroundLoaded()) return;
                if (!TryMakeGarage()) return;
            }
            // its screens' own panel a frame after the garage itself: with the menu's first frame it was 60 ms
            else if (!deviceDoc && styleSheet) EnsureDevicePanel();
            garage.RefreshSite();
        }

        bool TryMakeGarage()
        {
            try
            {
                garage = MenuGarage.Create();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[CarParty] Menu garage failed, keeping the flat menu: {e}");
                garageFailed = true;
                if (garage) Destroy(garage.gameObject);
                return false;
            }
        }

        bool EnterGarage()
        {
            garageCam = chaseCamera ? chaseCamera.GetComponent<Camera>() : null;
            if (!garageCam) garageCam = Camera.main;
            if (!garageCam) return false;
            if (!garage && !TryMakeGarage()) return false;
            chaseFov = garageCam.fieldOfView;
            try
            {
                garage.RefreshSite();
                if (!garage.HasLogo) garage.SetLogo(LogoTexture());
                EnsureDevicePanel();
            }
            catch (Exception e)
            {
                Debug.LogError($"[CarParty] Menu garage failed, keeping the flat menu: {e}");
                garageFailed = true;
                if (garage) Destroy(garage.gameObject);
                return false;
            }
            if (!offlineCar)
            {
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            // driven up to the door: it is rolling in by itself
            bool arriving = arriveStage == 1 && garage.OnFreeRoam && offlineCar && offlineCar.isActiveAndEnabled;
            if (arriveStage == 1 && !arriving) StopArrival();
            bool carOut = !arriving && garageEnteredOnce && garage.OnFreeRoam && offlineCar && offlineCar.isActiveAndEnabled
                          && (offlineCar.transform.position - garage.CarLift.position).sqrMagnitude > 1f;
            garage.Enter(garageCam, snap: !carOut && !arriving);
            if (chaseCamera) chaseCamera.enabled = false;
            garageActive = true;
            titleScreen.AddToClassList("title-screen--garage");
            mainMenuIndex = root.IndexOf(mainMenu);
            quitStage = driveStage = 0;
            if (arriving) BeginArrivalInside();
            else if (carOut)
            {
                // back from a drive: a short dip while the car is put back on the lift, then the camera flies in through the door
                returnStage = 1;
                returnAt = UiClock.Now;
                rig.From(garageCam.transform.position, garageCam.transform.rotation, garageCam.fieldOfView);
                var hold = (garageCam.transform.position, garageCam.transform.rotation, garageCam.fieldOfView);
                rig.Hold((out Vector3 p, out Quaternion r, out float f) => { p = hold.position; r = hold.rotation; f = hold.fieldOfView; });
            }
            else
            {
                if (offlineCar && offlineCar.isActiveAndEnabled) garage.Park(offlineCar);
                // a cut, no move: it comes up out of the intro's black
                rig.Cut(TitleShot);
            }
            garageEnteredOnce = true;
            ApplyGaragePage(cut: !carOut && !arriving);
            garage.SetFocus(page == Page.Title ? focusSpot : null);
            MarkFocus();
            return true;
        }

        void LeaveGarage(bool handOff = false)
        {
            if (!garageActive) return;
            garageActive = false;
            quitStage = driveStage = returnStage = 0;
            if (arriveStage != 0)
            {
                StopArrival();
                SetFade(0f);
            }
            garagePending = null;
            soloAt = -1f;
            Show(quitPlate, false);
            Show(garageHints, false);
            ShowEditor(false);
            ShowPlaque(false);
            SetWhite(0f);
            UnmountDevice();
            titleScreen.RemoveFromClassList("title-screen--garage");
            foreach (var label in spotLabels.Values) label.style.display = DisplayStyle.None;
            foreach (var label in drawerLabels) label.style.display = DisplayStyle.None;
            if (driving)
            {
                driving.Autopilot = null;
                driving = null;
            }
            if (garage)
            {
                if (handOff) garage.Release(garageCam);
                else garage.Exit(garageCam);
            }
            if (garageCam && chaseFov > 1f) garageCam.fieldOfView = chaseFov;
            if (chaseCamera)
            {
                chaseCamera.enabled = true;
                var target = chaseCamera.Target;
                if (target) chaseCamera.Target = target; // snaps behind the car where it is now
            }
        }

        Texture LogoTexture()
        {
            var mark = titleScreen?.Q(className: "logo-mark");
            return mark?.resolvedStyle.backgroundImage.texture;
        }

        // ---- device panel: the pages on the garage's screens ----

        void EnsureDevicePanel()
        {
            if (deviceDoc) return;
            var source = GetComponent<UIDocument>().panelSettings;
            devicePanel = Instantiate(source);
            devicePanel.name = "GarageScreens";
            devicePanel.scaleMode = PanelScaleMode.ConstantPixelSize;
            devicePanel.scale = 1f;
            devicePanel.clearColor = true;
            devicePanel.colorClearValue = new Color(0.035f, 0.045f, 0.06f, 1f);
            devicePanel.sortingOrder = source.sortingOrder - 1;
            deviceTexture = MakeDeviceTexture(1600, 1000);
            devicePanel.targetTexture = deviceTexture;
            devicePanel.SetScreenToPanelSpaceFunction(DeviceScreenToPanel);
            // panel first, then enabled; not under this object, a UIDocument there would join this one's tree as a child
            var go = new GameObject("GarageScreensUI");
            // the UI gallery's: never seen in or saved with the open scene
            if (!Application.isPlaying) go.hideFlags = HideFlags.HideAndDontSave;
            go.SetActive(false);
            deviceDoc = go.AddComponent<UIDocument>();
            deviceDoc.panelSettings = devicePanel;
            go.SetActive(true);
            deviceRoot = deviceDoc.rootVisualElement;
            if (styleSheet) deviceRoot.styleSheets.Add(styleSheet);
            deviceRoot.AddToClassList("cp-root");
            deviceRoot.AddToClassList("device-root");
            deviceRoot.pickingMode = PickingMode.Ignore;
            RegisterMenuSounds(deviceRoot);
            DeviceRoot = deviceRoot;
        }

        static RenderTexture MakeDeviceTexture(int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "GarageScreen",
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp,
            };
            rt.Create();
            return rt;
        }

        void MountDevice(GarageDisplay which)
        {
            float aspect = Mathf.Clamp(garage.DisplayAspect(which), 0.6f, 2.4f);
            int height = which == GarageDisplay.Online ? 1000 : 960;
            int width = Mathf.Min(2048, Mathf.RoundToInt(height * aspect));
            if (deviceTexture.width != width || deviceTexture.height != height)
            {
                var old = deviceTexture;
                deviceTexture = MakeDeviceTexture(width, height);
                devicePanel.targetTexture = deviceTexture;
                old.Release();
                MenuGarageGraybox.Discard(old);
            }
            if (deviceOn != which) devicePowered = false;
            deviceOn = which;
            if (mainMenu.parent != deviceRoot) deviceRoot.Add(mainMenu);
            bool tray = MenuGarage.TrayIndex(which) >= 0;
            devicePanel.colorClearValue = tray ? new Color(0.07f, 0.07f, 0.075f, 1f) : new Color(0.035f, 0.045f, 0.06f, 1f);
            deviceRoot.EnableInClassList("device-root--monitor", which == GarageDisplay.Online);
            deviceRoot.EnableInClassList("device-root--tablet", which == GarageDisplay.Settings);
            deviceRoot.EnableInClassList("device-root--tray", tray);
            deviceRoot.EnableInClassList("device-root--shelf", which == GarageDisplay.Stats);
        }

        void UnmountDevice()
        {
            deviceOn = null;
            devicePowered = false;
            if (mainMenu.parent != root)
            {
                if (mainMenuIndex >= 0 && mainMenuIndex <= root.childCount) root.Insert(mainMenuIndex, mainMenu);
                else root.Add(mainMenu);
            }
            if (garage) garage.ShowOn(null, null);
        }

        /// <summary>Screen position (top-left origin, as the panel gets it) to the screen page's pixels: a ray through the
        /// camera onto the screen's UV square; NaN when the pointer is not on it.</summary>
        public Vector2 DeviceScreenToPanel(Vector2 screenPosition)
        {
            var nowhere = new Vector2(float.NaN, float.NaN);
            if (!garageActive || deviceOn == null || !garageCam || !garage || !deviceTexture) return nowhere;
            var ray = garageCam.ScreenPointToRay(new Vector2(screenPosition.x, garageCam.pixelHeight - screenPosition.y));
            if (!garage.DisplayUv(deviceOn.Value, ray, out var uv)) return nowhere;
            return new Vector2(uv.x * deviceTexture.width, (1f - uv.y) * deviceTexture.height);
        }

        /// <summary>Where a point of the screen page shows on the game screen (bottom-left origin); for tests.</summary>
        public bool DevicePanelToScreen(Vector2 panelPoint, out Vector2 screenPoint)
        {
            screenPoint = default;
            if (!garageActive || deviceOn == null || !garageCam) return false;
            var uv = new Vector2(panelPoint.x / deviceTexture.width, 1f - panelPoint.y / deviceTexture.height);
            var world = garage.DisplayPoint(deviceOn.Value, uv);
            var p = garageCam.WorldToScreenPoint(world);
            screenPoint = p;
            return p.z > 0f;
        }

        // ---- pages and shots ----

        GarageDisplay SettingsDisplay => garage.HasDisplay(MenuGarage.Tray(settingsDrawer)) ? MenuGarage.Tray(settingsDrawer) : GarageDisplay.Settings;

        void ApplyGaragePage(bool cut = false)
        {
            if (!garageActive) return;
            if (quitStage != 0)
            {
                quitStage = 0;
                garage.SetExitDoor(0f);
            }
            Show(quitPlate, false);
            SetWhite(0f);
            station = page switch
            {
                Page.Online => GarageDisplay.Online,
                Page.Settings when settingsDrawer >= 0 => SettingsDisplay,
                Page.Stats => GarageDisplay.Stats,
                _ => null,
            };
            if (station != null && !garage.HasDisplay(station.Value)) station = null;
            if (station != null) MountDevice(station.Value);
            else UnmountDevice();
            if (page != Page.Settings) garage.SetDrawer(-1);
            if (page == Page.Stats) EnterTrophies();
            else LeaveTrophies();
            ShowEditor(page == Page.Garage);
            garage.SetFocus(page == Page.Title ? focusSpot : page == Page.Garage ? GarageSpot.Garage : null);
            if (returnStage != 0 || arriveStage != 0) return;
            if (cut) rig.Cut(PageShot);
            else Go(PageShot);
        }

        void PageShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            switch (page)
            {
                case Page.Settings when settingsDrawer < 0:
                    ChestShot(out position, out rotation, out fov);
                    return;
                case Page.Settings:
                    DrawerShot(out position, out rotation, out fov);
                    return;
                case Page.Online when station != null:
                    fov = ScreenFov;
                    garage.DisplayCamera(GarageDisplay.Online, fov, garageCam.aspect, out position, out rotation);
                    return;
                case Page.Stats:
                    StatsShot(out position, out rotation, out fov);
                    return;
                case Page.Garage:
                    EditorShot(out position, out rotation, out fov);
                    return;
                default:
                    TitleShot(out position, out rotation, out fov);
                    return;
            }
        }

        // a move from where the camera is now, round what is in the way
        void Go(GarageCameraRig.Shot shot, float time = -1f, bool arc = true, IReadOnlyList<Vector3> vias = null)
        {
            if (!garage) return;
            shot(out var end, out _, out _);
            vias ??= garage.PathVias(rig.Position, end, arc);
            rig.MoveTo(shot, vias, UiClock.Now, time);
        }

        void TitleShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            float t = UiClock.Now;
            fov = TitleFov;
            garage.CameraPair("Title", out position, out var target);
            var look = Quaternion.LookRotation(target - position);
            // a slow drift, never still, never swinging
            position += look * new Vector3(Mathf.Sin(t * 0.21f) * 0.12f, Mathf.Sin(t * 0.17f + 1f) * 0.05f, Mathf.Sin(t * 0.11f + 2f) * 0.06f);
            target += look * new Vector3(Mathf.Sin(t * 0.13f + 2f) * 0.08f, Mathf.Sin(t * 0.1f) * 0.03f, 0f);
            rotation = Quaternion.LookRotation(target - position);
        }

        void DrawerShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = ScreenFov;
            var which = SettingsDisplay;
            if (garage.HasDisplay(which)) garage.DisplayCamera(which, fov, garageCam.aspect, out position, out rotation);
            else garage.ChestCamera(fov, out position, out rotation);
        }

        void ExitShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = ExitFov;
            garage.CameraPair("Exit", out position, out var target);
            rotation = Quaternion.LookRotation(target - position);
        }

        void ExitThroughShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = ExitFov - 6f;
            if (!garage.CameraPair("ExitThrough", out position, out var target))
                garage.CameraPair("Exit", out position, out target);
            rotation = Quaternion.LookRotation(target - position);
        }

        Vector3 soloFrom;

        void SoloShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = TitleFov;
            var board = garage.Hotspots.TryGetValue(GarageSpot.Solo, out var hot) ? garage.HotspotBounds(hot).center : garage.CarFocus;
            position = Vector3.Lerp(soloFrom, board, 0.3f);
            rotation = Quaternion.LookRotation(board - position);
        }

        // ---- every frame ----

        void UpdateGarage()
        {
            if (!garageActive && !EnterGarage())
            {
                garageFailed = true;
                return;
            }
            if (chaseCamera && chaseCamera.enabled) chaseCamera.enabled = false;
            if (!garage.HasLogo) garage.SetLogo(LogoTexture());
            float now = UiClock.Now;
            TickSolo(now);
            if (garagePending != null && now >= garagePendingAt)
            {
                var act = garagePending;
                garagePending = null;
                act();
                if (!garageActive) return;
            }
            TickReturn(now);
            TickDrive(now);
            TickArrive(now);
            if (!garageActive) return;
            TickQuit(now);
            TickStation(now);
            rig.Tick(now, UiClock.Delta);
            // between stations the camera stays in the room; only the ways out (driving, the exit door, coming back in) leave it
            bool outside = driveStage != 0 || returnStage != 0 || arriveStage != 0 || quitStage == 2;
            Vector3 camAt = rig.Position;
            Quaternion camTurn = rig.Rotation;
            LookAround(ref camAt, ref camTurn, UiClock.Delta);
            if (!outside) TurnGarageCar(ref camAt, ref camTurn, UiClock.Delta);
            else carTurn.Clear();
            garageCam.transform.SetPositionAndRotation(outside ? camAt : garage.KeepInside(camAt, 0.3f), camTurn);
            garageCam.fieldOfView = rig.Fov;
            // in the room: sharp on what the camera looks at, the room behind soft (not out on the drive)
            if (!outside) Fx.ModeGrading.FocusMiddle();
            PlaceLabels();
            PlaceChestLabels();
            PlacePlaque();
            PlaceEditor();
            GarageInput();
        }

        // the car on the lift turned by hand (the right button held), all the way round
        readonly CarTurn carTurn = new();

        /// <summary>The right button held on an empty spot (or a pin on the car): how far to turn this frame, in degrees.</summary>
        bool ReadCarDrag(bool allowed, out Vector2 turn)
        {
            turn = default;
            // the pad's right stick turns it too
            Vector2 stick = allowed && PadActive() ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;
            if (stick.sqrMagnitude > 0.06f)
            {
                float upright = Core.GraphicsOptions.InvertLook.Value > 0f ? -1f : 1f, by = Time.unscaledDeltaTime * Core.GraphicsOptions.LookSensitivity.Value;
                turn = new Vector2(stick.x * 130f * by, -stick.y * 70f * upright * by);
                carTurn.Dragging = true;
                return true;
            }
            var mouse = Mouse.current;
            if (!allowed || mouse == null || !mouse.rightButton.isPressed)
            {
                carTurn.Dragging = false;
                return false;
            }
            if (mouse.rightButton.wasPressedThisFrame) carTurn.Dragging = CarDragFrom(mouse.position.ReadValue());
            if (!carTurn.Dragging) return false;
            float vertical = Core.GraphicsOptions.InvertLook.Value > 0f ? -1f : 1f;
            Vector2 d = mouse.delta.ReadValue() * Core.GraphicsOptions.LookSensitivity.Value;
            turn = new Vector2(d.x * 0.25f, -d.y * 0.15f * vertical);
            return true;
        }

        bool CarDragFrom(Vector2 screen)
        {
            if (root.panel == null) return false;
            var over = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y)));
            return over == null || editorHotspots != null && editorHotspots.Contains(over);
        }

        void TurnGarageCar(ref Vector3 position, ref Quaternion rotation, float dt)
        {
            bool allowed = page == Page.Garage && !GarageBusy && !IntroPlaying && quitStage == 0;
            if (ReadCarDrag(allowed, out var turn)) carTurn.Add(turn, position, garage.CarFocus);
            else if (!allowed) carTurn.Return();
            carTurn.Ease(dt);
            if (!carTurn.Turned) return;
            carTurn.Apply(garage.CarFocus, ref position, ref rotation);
            position = garage.RoundTheCar(position);
        }

        // the trophy shelf: the right button held on an empty spot swings the camera round what
        // it looks at, within a few degrees; leaving the page brings it back
        const float LookYawLimit = 35f, LookPitchDown = 10f, LookPitchUp = 15f;
        float lookYaw, lookPitch;
        bool lookDragging;

        void LookAround(ref Vector3 position, ref Quaternion rotation, float dt)
        {
            var mouse = Mouse.current;
            bool allowed = page == Page.Stats && !GarageBusy && !IntroPlaying && quitStage == 0;
            if (allowed && mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame && !PointerOverOverlay(mouse.position.ReadValue())) lookDragging = true;
                if (!mouse.rightButton.isPressed) lookDragging = false;
                if (lookDragging)
                {
                    Vector2 d = mouse.delta.ReadValue() * Core.GraphicsOptions.LookSensitivity.Value;
                    float vertical = Core.GraphicsOptions.InvertLook.Value > 0f ? -1f : 1f;
                    lookYaw = Mathf.Clamp(lookYaw + d.x * 0.15f, -LookYawLimit, LookYawLimit);
                    lookPitch = Mathf.Clamp(lookPitch - d.y * 0.1f * vertical, -LookPitchDown, LookPitchUp);
                }
            }
            else
            {
                lookDragging = false;
                float k = 1f - Mathf.Exp(-dt * 6f);
                lookYaw = Mathf.Lerp(lookYaw, 0f, k);
                lookPitch = Mathf.Lerp(lookPitch, 0f, k);
            }
            if (Mathf.Abs(lookYaw) < 0.01f && Mathf.Abs(lookPitch) < 0.01f) return;
            Vector3 forward = rotation * Vector3.forward;
            float reach = Physics.Raycast(position, forward, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 3f;
            Vector3 pivot = position + forward * Mathf.Clamp(reach, 1f, 8f);
            Quaternion turn = Quaternion.AngleAxis(lookYaw, Vector3.up) * Quaternion.AngleAxis(lookPitch, rotation * Vector3.right);
            position = pivot + turn * (position - pivot);
            rotation = turn * rotation;
        }

        // the page comes on its screen as the camera gets near it (the TV last, it has to warm up); the drawer opens on the way
        void TickStation(float now)
        {
            float k = rig.Progress(now);
            if (page == Page.Settings && garage.OpenDrawer != settingsDrawer && k >= 0.3f) garage.SetDrawer(settingsDrawer);
            if (deviceOn != null && !devicePowered && k >= (deviceOn == GarageDisplay.Online ? 0.62f : 0.4f))
            {
                devicePowered = true;
                garage.ShowOn(deviceOn, deviceTexture);
            }
            // the stats screen up close has its own back button, the hint would lie over it
            bool hints = page == Page.Stats && !StatsScreenFocused || ChestView;
            Show(garageHints, hints && quitStage == 0);
            Show(trophyHead, page == Page.Stats && !StatsScreenFocused && quitStage == 0);
            if (hints)
                SetText(garageHintText, Loc.T((page == Page.Stats ? "ui.trophy.hint" : "ui.chest.hint") + (PadActive() ? ".pad" : "")));
            if (page == Page.Stats) TickTrophies(now);
        }

        static bool PadActive() => Controls.PadInput.Active;

        void SetFade(float amount)
        {
            if (garageFade == null) return;
            garageFade.style.display = amount > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            garageFade.style.opacity = amount;
        }

        void SetWhite(float amount)
        {
            if (garageWhite == null) return;
            garageWhite.style.display = amount > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            garageWhite.style.opacity = amount;
        }

        void TickSolo(float now)
        {
            if (soloAt < 0f) return;
            if (garagePending != null)
            {
                SetFade(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(soloAt + SoloDarkFrom, soloAt + SoloDarkTo, now)));
                return;
            }
            // still here after the start: it did not go (port taken and so on), the room comes back
            float k = Mathf.Clamp01((now - soloAt - SoloStart) / 0.4f);
            SetFade(1f - k);
            if (k >= 1f) soloAt = -1f;
        }

        // the far-away garage's dip to black lifts off the chase camera after the cut
        void TickGarageFade()
        {
            if (fadeOutFrom < 0f || garageActive) return;
            float k = (UiClock.Now - fadeOutFrom) / 0.4f;
            SetFade(1f - Mathf.Clamp01(k));
            if (k >= 1f) fadeOutFrom = -1f;
        }

        void PlaceLabels()
        {
            float now = UiClock.Now;
            bool settled = !rig.Moving(now) || rig.Progress(now) >= 0.8f;
            bool up = page == Page.Title && settled && quitStage == 0 && driveStage == 0 && returnStage == 0 && arriveStage == 0
                      && garagePending == null && root.panel != null;
            // the question at the door stands alone
            if (dailyButton != null) dailyButton.style.visibility = quitStage == 0 ? Visibility.Visible : Visibility.Hidden;
            placed.Clear();
            foreach (var (spot, label) in spotLabels)
            {
                bool visible = up && garage.HasSpot(spot) && (spot != GarageSpot.FreeDrive || openMenuWithEscape);
                Vector3 at = default;
                if (visible)
                {
                    at = garageCam.WorldToScreenPoint(garage.LabelPoint(spot));
                    visible = at.z > 0.1f;
                }
                label.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;
                // the strip's width from its text: UI Toolkit measures these slanted buttons at their padding alone
                float em = label.resolvedStyle.fontSize > 1f ? label.resolvedStyle.fontSize : 30f;
                float wide = label.text.Length * em * 0.46f + 56f;
                label.style.width = wide;
                label.style.minWidth = wide;
                var panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(at.x, garageCam.pixelHeight - at.y));
                var local = garageLabels.WorldToLocal(panelPoint);
                // a station at the picture's edge keeps its whole name on screen (4:3)
                float half = wide * 0.5f + 16f, across = garageLabels.layout.width;
                if (across > wide + 32f) local.x = Mathf.Clamp(local.x, half, across - half);
                placed.Add((label.parent, local, wide));
            }
            // two stations close together from this camera: the lower strip steps down clear of the upper one
            placed.Sort((a, b) => a.at.y.CompareTo(b.at.y));
            for (int i = 0; i < placed.Count; i++)
            {
                var (anchor, at, wide) = placed[i];
                for (int j = 0; j < i; j++)
                {
                    var other = placed[j];
                    bool across = Mathf.Abs(at.x - other.at.x) < (wide + other.wide) * 0.5f + 6f;
                    if (across && at.y - other.at.y < LabelGap) at.y = other.at.y + LabelGap;
                }
                placed[i] = (anchor, at, wide);
                anchor.style.left = at.x - AnchorWidth * 0.5f;
                anchor.style.top = at.y - AnchorHeight;
            }
            if (quitStage == 1 && quitPlate.style.display == DisplayStyle.Flex)
            {
                var at = garageCam.WorldToScreenPoint(garage.LabelPoint(GarageSpot.Quit));
                PlaceNear(quitPlate, at, 0f);
            }
        }

        // a plate beside a point of the picture, kept on screen
        void PlaceNear(VisualElement plate, Vector3 screenPoint, float right)
        {
            var panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPoint.x, garageCam.pixelHeight - screenPoint.y));
            var local = root.WorldToLocal(panelPoint);
            float w = plate.resolvedStyle.width, h = plate.resolvedStyle.height;
            if (float.IsNaN(w)) w = 0f;
            if (float.IsNaN(h)) h = 0f;
            var size = root.layout.size;
            float x = right > 0f ? local.x + right : local.x - w * 0.5f;
            plate.style.left = Mathf.Clamp(x, 24f, Mathf.Max(24f, size.x - w - 24f));
            plate.style.top = Mathf.Clamp(local.y - h * 0.5f, 24f, Mathf.Max(24f, size.y - h - 24f));
        }

        bool GarageBusy => garagePending != null || driveStage != 0 || returnStage != 0 || arriveStage != 0 || quitStage == 2;

        void GarageInput()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 4f || mouse.leftButton.wasPressedThisFrame)) menuKeys = false;
            if (IntroPlaying || GarageBusy) return;
            bool overUi = mouse != null && PointerOverOverlay(mouse.position.ReadValue());
            bool back = pad != null && pad.buttonEast.wasPressedThisFrame;
            if (back && page != Page.Title) PlayBackSound();

            if (page != Page.Title)
            {
                bool typing = deviceRoot?.panel?.focusController?.focusedElement is TextField || root.panel?.focusController?.focusedElement is TextField;
                if (page == Page.Stats)
                {
                    StatsInput(keys, mouse, pad, overUi, typing);
                    if (back) GarageBackStep();
                    return;
                }
                if (page == Page.Garage)
                {
                    EditorInput(keys, pad, typing);
                    if (back) GarageBackStep();
                    return;
                }
                if (ChestView)
                {
                    ChestInput(keys, mouse, pad, overUi);
                    return;
                }
                if (page == Page.Settings && mouse != null && mouse.leftButton.wasPressedThisFrame && !overUi && garageCam)
                {
                    // a drawer front under the pointer (not the open tray's page): open that one
                    var ray = garageCam.ScreenPointToRay(mouse.position.ReadValue());
                    int drawer = garage.DrawerAt(ray);
                    if (drawer >= 0 && drawer != settingsDrawer && !garage.DisplayUv(SettingsDisplay, ray, out _)) OpenDrawer(drawer);
                }
                // arrows drive the screen page like a pad's d-pad (not while typing in one of its fields)
                if (!typing && keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame
                                                || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame))
                    menuKeys = true;
                return;
            }

            if (quitStage == 1)
            {
                if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) ConfirmQuit();
                return;
            }

            if (mouse != null && garageCam)
            {
                bool moved = mouse.delta.ReadValue().sqrMagnitude > 0.25f;
                bool click = mouse.leftButton.wasPressedThisFrame;
                if ((moved || click) && !overUi)
                {
                    var spot = garage.SpotAt(garageCam.ScreenPointToRay(mouse.position.ReadValue()));
                    if (spot != null && moved) FocusSpot(spot.Value);
                    if (spot != null && click)
                    {
                        FocusSpot(spot.Value);
                        SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
                        GarageSelect(spot.Value);
                        return;
                    }
                }
            }

            Vector2 dir = Vector2.zero;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) dir = Vector2.left;
                else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) dir = Vector2.right;
                else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) dir = Vector2.up;
                else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) dir = Vector2.down;
            }
            if (dir == Vector2.zero && pad != null) dir = PadDirection(pad);
            if (dir != Vector2.zero) StepFocus(dir);

            bool submit = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame)
                          || pad != null && pad.buttonSouth.wasPressedThisFrame;
            if (submit && spotLabels[focusSpot].style.display == DisplayStyle.Flex)
            {
                SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
                GarageSelect(focusSpot);
            }
        }

        bool PointerOverOverlay(Vector2 screen)
        {
            if (root.panel == null) return false;
            var panelPoint = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return root.panel.Pick(panelPoint) != null;
        }

        void StepFocus(Vector2 dir)
        {
            var shown = spotLabels.Where(p => p.Value.style.display == DisplayStyle.Flex).Select(p => (VisualElement)p.Value).ToList();
            if (shown.Count == 0) return;
            var from = spotLabels[focusSpot];
            VisualElement next = shown.Contains(from) ? NearestPadTarget(shown, from, dir) : shown[0];
            // off the end of the row: round to the other end
            if (next == null && dir.x != 0f)
                next = dir.x > 0f ? shown.OrderBy(e => e.worldBound.center.x).First() : shown.OrderBy(e => e.worldBound.center.x).Last();
            if (next == null || next == from) return;
            foreach (var (spot, label) in spotLabels)
                if (label == next) FocusSpot(spot);
        }

        void FocusSpot(GarageSpot spot)
        {
            if (focusSpot == spot) return;
            focusSpot = spot;
            MarkFocus();
            if (garage) garage.SetFocus(spot);
            SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
        }

        void MarkFocus()
        {
            foreach (var (spot, label) in spotLabels) label.EnableInClassList("garage-label--focus", spot == focusSpot);
        }

        void GarageSelect(GarageSpot spot)
        {
            if (!garageActive || GarageBusy || page != Page.Title || quitStage != 0) return;
            if (focusSpot != spot)
            {
                focusSpot = spot;
                MarkFocus();
                garage.SetFocus(spot);
            }
            switch (spot)
            {
                case GarageSpot.Solo:
                    if (!SessionManager.Instance) return;
                    soloFrom = rig.Position;
                    Go(SoloShot, 1.15f, arc: false);
                    soloAt = UiClock.Now;
                    garagePending = () =>
                    {
                        // the dark holds a moment past the cut, under the loading panel, then lifts
                        fadeOutFrom = UiClock.Now + 0.35f;
                        SessionManager.Instance?.StartSolo();
                    };
                    garagePendingAt = soloAt + SoloStart;
                    break;
                case GarageSpot.Online: ShowPage(Page.Online); break;
                case GarageSpot.Garage: ShowPage(Page.Garage); break;
                case GarageSpot.Stats: ShowPage(Page.Stats); break;
                case GarageSpot.Settings:
                    // the chest first, every drawer shut
                    settingsDrawer = -1;
                    ShowPage(Page.Settings);
                    break;
                case GarageSpot.FreeDrive:
                    if (!openMenuWithEscape) return;
                    StartDrive();
                    break;
                case GarageSpot.Quit:
                    quitStage = 1;
                    quitAt = UiClock.Now;
                    Go(ExitShot);
                    break;
            }
        }

        // ---- quit: the exit door ----

        void TickQuit(float now)
        {
            if (quitStage == 1)
            {
                // the door comes ajar as the camera nears it, then the question
                float k = rig.Progress(now);
                if (k >= 0.55f) garage.SetExitDoor(0.22f);
                if (k >= 0.7f && quitPlate.style.display == DisplayStyle.None) Show(quitPlate, true);
            }
            else if (quitStage == 2)
            {
                float t = now - quitAt;
                // out into the light: the picture blows out to white over the walk
                SetWhite(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.65f, t)));
                if (t >= 1.8f)
                {
                    quitStage = 3;
                    Quit();
                }
            }
        }

        void ConfirmQuit()
        {
            if (!garageActive)
            {
                Quit();
                return;
            }
            if (quitStage != 1) return;
            quitStage = 2;
            quitAt = UiClock.Now;
            Show(quitPlate, false);
            garage.SetExitDoor(1f);
            Go(ExitThroughShot, 1.65f, vias: garage.ExitVias());
        }

        void CancelQuit()
        {
            if (quitStage != 1) return;
            quitStage = 0;
            Show(quitPlate, false);
            garage.SetExitDoor(0f);
            Go(TitleShot);
        }

        // Escape and the pad's back: one step back in the garage first
        bool GarageBack()
        {
            if (!garageActive) return false;
            if (GarageBusy) return true;
            if (quitStage == 1)
            {
                CancelQuit();
                return true;
            }
            if (page == Page.Stats && trophyFocus != -1)
            {
                FocusTrophy(-1);
                return true;
            }
            // Escape on the title goes to the exit door (quit confirmation)
            if (page == Page.Title && garage.HasSpot(GarageSpot.Quit))
            {
                GarageSelect(GarageSpot.Quit);
                return true;
            }
            return false;
        }

        void GarageBackStep()
        {
            if (GarageBack()) return;
            if (page != Page.Title) ShowPage(Page.Title);
        }

        // ---- free drive: out through the roller door ----

        void StartDrive()
        {
            var car = offlineCar;
            var driver = car ? car.GetComponent<LocalCarDriver>() : null;
            if (!garage.OnFreeRoam || !driver || !car.isActiveAndEnabled || !garage.IsParked(car))
            {
                // nowhere to drive out to (the far-away set): the old way, a dip to black and the car back on the map
                garage.SetDoor(true);
                soloFrom = rig.Position;
                Go(DoorPushShot, 0.9f, arc: false);
                garagePending = () =>
                {
                    fadeOutFrom = UiClock.Now;
                    menuOpen = false;
                    LeaveGarage();
                };
                garagePendingAt = UiClock.Now + 0.9f;
                return;
            }
            driving = driver;
            driveStage = 1;
            driveAt = UiClock.Now;
            garage.SetDoor(true);
            garage.SetInterior(0f);
            garage.SetFocus(null);
            Go(DriveInsideShot, 1.5f);
        }

        void DoorPushShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = TitleFov + 6f;
            var doorAt = garage.DoorCentre;
            position = Vector3.Lerp(soloFrom, new Vector3(doorAt.x, garage.CarFocus.y + 0.9f, doorAt.z), 0.7f);
            rotation = Quaternion.LookRotation(doorAt + garage.Outward * 6f - position);
        }

        // inside, low behind and beside the car as it rolls to the door
        void DriveInsideShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = 58f;
            var car = offlineCar.transform;
            Vector3 fwd = garage.Outward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 focus = car.position + Vector3.up * 0.8f;
            position = focus - fwd * 4.6f + right * 1.6f + Vector3.up * 1.1f;
            // not through the back wall
            var room = garage.RoomBounds;
            position = room.ClosestPoint(position);
            rotation = Quaternion.LookRotation(focus + fwd * 3f - position);
        }

        // where the chase camera will put itself, read off it without letting it move the camera
        void ChaseShot(out Vector3 position, out Quaternion rotation, out float fov)
        {
            fov = garageCam.fieldOfView;
            if (!chaseCamera)
            {
                DriveInsideShot(out position, out rotation, out fov);
                return;
            }
            var cam = garageCam.transform;
            var (keepP, keepR) = (cam.position, cam.rotation);
            chaseCamera.Target = offlineCar.transform;
            position = cam.position;
            rotation = cam.rotation;
            fov = chaseFov > 1f ? chaseFov : 60f;
            cam.SetPositionAndRotation(keepP, keepR);
        }

        float chaseFov;

        void TickDrive(float now)
        {
            if (driveStage == 0) return;
            if (!driving || !offlineCar)
            {
                driveStage = 0;
                return;
            }
            float t = now - driveAt;
            // rolls once the door is half up
            if (driving.Autopilot == null && t >= 0.7f) driving.Autopilot = DriveOut;
            Vector3 fromDoor = offlineCar.transform.position - garage.DoorCentre;
            float past = Vector3.Dot(fromDoor, garage.Outward);
            if (driveStage == 1 && (past > 4.5f || t > 6f))
            {
                // out through the opening (not the wall over it) to where the chase camera sits behind the car
                driveStage = 2;
                driveAt = now;
                Vector3 door = garage.DoorCentre;
                Vector3 through = new Vector3(door.x, garage.CarLift.position.y + 2f, door.z) + garage.Outward * 1.2f;
                Go(ChaseShot, 1.8f, vias: new[] { through });
            }
            else if (driveStage == 2 && !rig.Moving(now) && (past > 12f || now - driveAt > 5f))
            {
                // the camera is where the chase camera wants it: hand over, the player drives
                driveStage = 0;
                driving.Autopilot = null;
                driving = null;
                menuOpen = false;
                garage.CloseDoorWhenClear(offlineCar);
                LeaveGarage(handOff: true);
            }
        }

        CarInputState DriveOut()
        {
            var car = offlineCar;
            if (!car) return default;
            Vector3 aim = garage.DoorCentre + garage.Outward * 30f;
            Vector3 to = Vector3.ProjectOnPlane(aim - car.transform.position, Vector3.up);
            float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up), to, Vector3.up);
            float speed = Vector3.Dot(car.Velocity, car.transform.forward);
            float throttle = speed < 7f ? 0.55f : 0.1f;
            return new CarInputState(throttle, Mathf.Clamp(angle / 25f, -1f, 1f), false, false);
        }

        // ---- back from free roam ----

        void TickReturn(float now)
        {
            if (returnStage == 0) return;
            float t = now - returnAt;
            if (returnStage == 1)
            {
                SetFade(Mathf.SmoothStep(0f, 1f, t / 0.25f));
                if (t < 0.27f) return;
                returnStage = 2;
                returnAt = now;
                if (offlineCar) garage.Park(offlineCar);
                garage.SetDoor(true, snap: true);
                // outside the door looking in, then in through it to the title shot
                Vector3 door = garage.DoorCentre, out_ = garage.Outward;
                Vector3 from = new(door.x, garage.CarLift.position.y + 1.9f, door.z);
                from += out_ * 7.5f;
                rig.From(from, Quaternion.LookRotation(door - out_ * 3f - from), TitleFov);
                Vector3 inside = new Vector3(door.x, garage.CarLift.position.y + 2.1f, door.z) - out_ * 1.5f;
                TitleShot(out var titleAt, out _, out _);
                var vias = new List<Vector3> { inside };
                vias.AddRange(garage.PathVias(inside, titleAt));
                Go(TitleShot, 2.0f, vias: vias);
                return;
            }
            SetFade(1f - Mathf.SmoothStep(0f, 1f, t / 0.4f));
            if (rig.Progress(now) >= 0.6f && garage.DoorOpen > 0.99f) garage.SetDoor(false);
            if (!rig.Moving(now))
            {
                returnStage = 0;
                SetFade(0f);
            }
        }
    }
}
