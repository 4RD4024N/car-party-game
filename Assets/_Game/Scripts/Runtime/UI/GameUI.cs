using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>The whole game UI in UI Toolkit, built in code and styled by CarParty.uss; split by screen (partial class).</summary>
    [RequireComponent(typeof(UIDocument))]
    public partial class GameUI : MonoBehaviour
    {
        enum View { Main, Connecting, Syncing, Room, Match }

        enum Tab { Create, Browse, Code, Local }

        enum Page { Title, Online, Garage, Settings, Stats }

        static readonly string[] TabNames = { "ui.online.tab.create", "ui.online.tab.browse", "ui.online.tab.code", "ui.online.tab.local" };

        [Tooltip("Free-roam scenes: the title screen can be closed to drive offline (Serbest Sürüş); Esc brings it back.")]
        [SerializeField] bool openMenuWithEscape;
        [SerializeField] StyleSheet styleSheet;

        public static StyleSheet SharedStyle { get; private set; }
        public static PanelSettings SharedPanel { get; private set; }

        View view = View.Main;
        Page page = Page.Title;
        bool menuOpen;
        bool roomGarageOpen, roomSettingsOpen, pauseSettingsOpen;
        Tab tab;
        string roomName;
        bool roomIsPublic = true;
        string joinCode = string.Empty;
        string localAddress = "127.0.0.1";

        VisualElement root;

        VisualElement titleScreen, freeDriveButton, mainMenu, pageContent, tabBar, tabPage, roomPanel, roomHint, pausePanel, resultsPanel;
        Label pageTitle, titleSteam, titleError, errorText, steamText, roomTitle, roomCode, roomVisibility, roomPlayersHeader, roomInfo;
        Label roomHintCode, roomModeLabel;
        VisualElement resultsSummary;
        Button titleRejoin, menuRejoin;
        VisualElement errorBox, roomPlayers, roomModes, roomModeButtons, roomRules, roomRulesSection, roomGarage, roomHostButtons, resultsRows, roomCodeRow, roomBots, roomLobby;
        Button roomGarageButton;
        Button readyButton, startButton, inviteButton, leaveButton, closeMenuButton, addBotButton, removeBotButton;
        Label resultsTitle, resultsFooter;
        Button resultsBack, resultsLeave;
        bool resultsAskedBack;
        VisualElement resultsXp, resultsXpFill, resultsGains;
        Label resultsLevel, resultsXpNote, resultsUnlocked;
        float resultsXpSince = -1f;
        int resultsShownLevel;
        string resultsGainsSignature;
        ScrollView roomList;
        Label roomListHeader;
        IReadOnlyList<RoomInfo> shownRooms;

        VisualElement pauseButtons, pauseSettings, roomSettings;
        Button pauseLeaveButton;
        AskTwice pauseLeave, roomLeave, resultsLeaving;
        Button roomSettingsButton;

        VisualElement chatPanel;
        ScrollView chatList;
        TextField chatInput;
        bool chatDirty = true;
        int chatClosedFrame = -10;

        VisualElement hud, hudTop, hudCenter, speedo, loadingPanel;
        Hud.HudGauge gauge;
        Hud.HudNitroBottle nitroBottle;
        Hud.HudStartShow startShow;
        // zones from UI_HUD_PLAN: A standings, B under the clock, C match points, G personal plate
        HudTower tower;
        HudLapTimes lapTimes;
        HudHeader header;
        HudMatchStrip matchStrip;
        HudPersonalPlate personalPlate;
        HudScoreTable scoreTable;
        // shared pieces: F slots, edge arrows, E events one at a time
        HudSlots slots;
        HudArrows arrows;
        HudCenter centerEvents;
        readonly List<Modes.Hud.HudSlot> slotData = new();
        readonly List<Modes.Hud.HudArrow> arrowTargets = new();
        Label loadingTitle;
        LoadingTrack loadingTrack;
        LoadingRace loadingRace;
        readonly List<LoadingRace.Racer> racers = new();
        int raceToken = -1;
        Button loadingCancel;
        Label hudTitle, hudStatus, countdown, announce, subAnnounce, personal, speed, boostText, muffleText;
        GlyphText hint;
        ModeCard modeCard;
        VisualElement twistBanner;
        Label twistName, twistHint, twistChip;
        float twistSince = float.NegativeInfinity;
        bool wasPlaying;
        const float TwistBannerAfterStart = 2.5f;
        VisualElement muffleRow, muffleFill;
        string playersSignature, modesSignature, rulesSignature, resultsSignature;
        bool rulesAdvanced;
        readonly HashSet<ulong> readyShown = new();

        const float ModeTipWidth = 420f;
        VisualElement modeTip;
        Label modeTipTitle, modeTipText;

        WorldLabels worldLabels;
        MatchFeed feed;
        RoundShow roundShow;
        VotePanel votePanel;
        SpeedLines speedLines;
        VisualElement impactFlash, howTo;
        Label howToTitle, howToText;
        GlyphText howToKeys;
        bool resultsRowsRolled;
        readonly HashSet<ulong> roomRowsShown = new();
        float impact;
        CarController bumpedCar;
        float playingSince = -1f;
        int lastTimerSecond = -1;
        readonly Dictionary<ulong, float> outSince = new();
        readonly HashSet<ulong> outReported = new();

        bool boostFlashArmed;

        CarController offlineCar;
        float nextOfflineCarLook;

        // HUD texts are rebuilt only when what they show changes (every-frame builds were most of the UI garbage)
        int shownSpeed = int.MinValue, shownRefill = int.MinValue, shownClock = int.MinValue, shownCountdown = int.MinValue;
        CarParty.Modes.GameMode shownClockMode;
        (View view, bool menu, bool match, string camera, bool spectating, bool flying, bool riding, bool quiet, string watch, bool droneKeys) helpInputs;
        float nextModeLines;
        static readonly string[] Dots = { ".", "..", "..." };
        Cameras.ChaseCamera chaseCamera;
        float orbitAngle;
        IntroSequence intro;

        OpeningCard opening;
        bool IntroPlaying => (intro && intro.IsPlaying) || (opening && opening.IsPlaying);

        void Awake()
        {
            menuOpen = OpensByDefault(view);
            GameSettings.Apply();
            RoomChat.Changed += MarkChatDirty;
            if (!EventSystem.current)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }
        }

        void Start()
        {
            var document = GetComponent<UIDocument>();
            root = document.rootVisualElement;
            if (styleSheet) root.styleSheets.Add(styleSheet);
            SharedStyle = styleSheet;
            UiIconFont.Attach(document.panelSettings);
            SharedPanel = document.panelSettings;
            root.AddToClassList("cp-root");
            root.pickingMode = PickingMode.Ignore;
            BuildHud();
            BuildTitle();
            BuildMainMenu();
            BuildRoom();
            BuildPause();
            BuildChat();
            BuildResults();
            BuildPad();
            BuildStudio();
            BuildStage();
            RegisterMenuSounds(root);
            loadingPanel.BringToFront();
            if (!GetComponent<PodiumStage>()) gameObject.AddComponent<PodiumStage>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // warns in the console when buttons pile on each other or leave the screen
            UiOverlapGuard.Ensure(gameObject);
#endif
            ApplyOfflineLook();
            Progression.LeveledUp += OnLeveledUp;
            Modes.PrizeWheel.Won += OnWheelWon;
            Modes.PrizeWheel.Refused += OnWheelRefused;
            GameManager.ChaosScored += OnChaosScored;
            GameManager.BountyScored += OnBountyScored;
            GameManager.BetPlaced += OnBetPlaced;
            GameManager.BetWon += OnBetWon;
            GameManager.BetLost += OnBetLost;
            HookShowroom();
            // the name and makers' card first, the cars' intro out of its navy
            opening = OpeningCard.TryShow(gameObject, root, () => intro = IntroSequence.TryPlay(gameObject, root));
            if (!opening) intro = IntroSequence.TryPlay(gameObject, root);
        }

        void OnDisable() => CarInput.Blocked = false;

        void OnDestroy()
        {
            Achievements.Earned -= OnAchievement;
            roundShow?.Release();
            raceHud?.Release();
            Loc.Changed -= OnPlaceholderLanguage;
            readyKey?.Dispose();
            if (garage) Destroy(garage.gameObject);
            if (deviceDoc) Destroy(deviceDoc.gameObject);
            if (deviceTexture) deviceTexture.Release();
            if (DeviceRoot == deviceRoot) DeviceRoot = null;
            RoomChat.Changed -= MarkChatDirty;
            Progression.LeveledUp -= OnLeveledUp;
            Modes.PrizeWheel.Won -= OnWheelWon;
            Modes.PrizeWheel.Refused -= OnWheelRefused;
            GameManager.ChaosScored -= OnChaosScored;
            GameManager.BountyScored -= OnBountyScored;
            GameManager.BetPlaced -= OnBetPlaced;
            GameManager.BetWon -= OnBetWon;
            GameManager.BetLost -= OnBetLost;
            UnhookShowroom();
            ListenTo(null);
            Modes.Hud.HudEvents.Raised -= OnHudEvent;
        }

        // at the match's end the results' XP bar shows it instead
        void OnLeveledUp(int level, List<Progression.Unlock> opened)
        {
            var gm = GameManager.Instance;
            if (feed == null || (gm && gm.State == GameState.MatchEnd)) return;
            string what = opened.Count > 0 ? Loc.T("ui.feed.unlocked", ("a", string.Join(", ", opened.Select(u => u.Name))))
                : Loc.T("ui.feed.levelup");
            if (WheelTickets.Pool().Count > 0) what += " · " + Loc.Plural("ui.feed.wheel.turn", 1);
            feed.Push(Loc.T("ui.feed.level", ("a", level)), what, new Color(1f, 0.78f, 0.17f));
            SoundBank.Play2D(SoundBank.LevelUp, 0.7f);
        }

        void OnWheelWon(string name, Color colour, string car, bool mine)
        {
            if (feed == null) return;
            feed.Push(name, Loc.T(mine ? "ui.feed.wheel.won.you" : "ui.feed.wheel.won", ("a", CarModelLibrary.ShownName(car))), colour);
            if (mine) SoundBank.Play2D(SoundBank.LevelUp, 0.7f);
        }

        void OnWheelRefused(Modes.PrizeWheel.Refusal why)
        {
            if (feed != null) feed.Push(Loc.T("ui.feed.wheel"), Loc.T(why == Modes.PrizeWheel.Refusal.AllOwned ? "ui.feed.wheel.all" : "ui.feed.wheel.none"), new Color(1f, 0.78f, 0.17f));
        }

        void OnChaosScored(NetworkPlayer by)
        {
            if (feed != null && by) feed.Push(by.DisplayName, Loc.T("ui.feed.drone"), by.Color);
        }

        void OnBetPlaced(NetworkPlayer by, NetworkPlayer on, int stake, float odds)
        {
            if (feed != null && by && on) feed.Push(by.DisplayName, Loc.T("ui.feed.bet", ("a", on.DisplayName), ("s", stake), ("o", Loc.Number(odds, 1))), by.Color);
        }

        void OnBetWon(NetworkPlayer by, int xp)
        {
            if (feed != null && by) feed.Push(by.DisplayName, Loc.T("ui.feed.betwon", ("a", xp)), by.Color);
        }

        void OnBetLost(NetworkPlayer by, int xp)
        {
            if (feed != null && by && xp > 0) feed.Push(by.DisplayName, Loc.T("ui.feed.betlost", ("a", xp)), by.Color);
        }

        void OnBountyScored(NetworkPlayer by, NetworkPlayer leader)
        {
            if (feed != null && by) feed.Push(by.DisplayName, Loc.T("ui.feed.bounty", ("a", leader ? leader.DisplayName : "?")), by.Color);
        }

        void MarkChatDirty() => chatDirty = true;

        // the panel is 1080 high whatever the screen: narrower than 16:10 (4:3, 5:4, a thin window) the side plates must shrink
        const float NarrowWidth = 1700f;

        void Update()
        {
            SmoothBar.Tick();
            TickNudge();
            GameSettings.SaveWhenSettled();
            DisplayOptions.Tick();
            if (root != null && root.layout.width > 0f) root.EnableInClassList("cp-narrow", root.layout.width < NarrowWidth);
            var current = CurrentView();
            if (current != view)
            {
                view = current;
                menuOpen = OpensByDefault(view);
                if (pauseSettingsOpen) ShowPauseSettings(false);
                roomGarageOpen = roomSettingsOpen = false;
                // the room opens with no drawer out: its two columns and the car between them
                if (view == View.Room) CloseRoomDrawer();
                chatDirty = true;
                if (view == View.Main) ShowPage(Page.Title);
            }

            ListenTo(Keyboard.current);
            bool plateTyping = PlateFocused, searching = ModeSearchFocused, typing = ChatFocused || plateTyping || searching;
            // the studio has the number keys for its shots
            if (!typing && !IntroPlaying && !(view == View.Main && menuOpen) && NetworkPlayer.Local && Keyboard.current != null
                && !Cameras.Studio.StudioCam.Active)
            {
                var keys = Keyboard.current;
                var manager = GameManager.Instance;
                bool voting = manager && manager.VoteOpen;
                for (int i = 0; i < 4 && !voting; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) NetworkPlayer.Local.SendEmote(i);
            }
            // Esc cancels a rebind, not the menu
            bool rebinding = Controls.KeyBindings.Busy;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !IntroPlaying && !rebinding)
            {
                if (plateTyping) ClosePlateField();
                else if (searching) CloseModeSearch();
                else if (typing) CloseChat();
                else OnEscape();
            }
            if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame && !IntroPlaying && !typing && !rebinding) OnEscape();
            // not on the frame a line was just sent with Enter
            if (!typing && !rebinding && view == View.Room && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame
                && Time.frameCount - Mathf.Max(chatClosedFrame, plateClosedFrame) > 1 && chatInput != null
                && !(RoomEditorOpen && editorPart is EditorPart.Plate or EditorPart.Saved)) // Enter works those two
                OpenChat();

            // text fields and menus take the keyboard, the room panel lets you keep driving; a pad drives the panel too
            // filming with the studio camera: the keys fly the lens, the car stands
            CarInput.Blocked = menuOpen && (view is View.Main or View.Match || Controls.PadInput.Active) || ChatFocused || PlateFocused || ModeSearchFocused || RoomEditorOpen
                               || Cameras.Studio.StudioCam.Active;

            if (root == null) return;
            // each part under its own marker: the dev build's PerfLog names whichever one costs the frame
            using (MenusMarker.Auto()) RefreshMenus();
            using (PadMarker.Auto()) RefreshPad();
            using (HudMarker.Auto()) RefreshHud();
            using (StudioMarker.Auto()) RefreshStudio();
            using (GarageMarker.Auto())
            {
                TickGarageSite();
                UpdateMenuCamera();
                TickRoomEditor();
                TickGarageFade();
            }
        }

        static readonly Unity.Profiling.ProfilerMarker MenusMarker = new("GameUI.RefreshMenus"), PadMarker = new("GameUI.RefreshPad"),
            HudMarker = new("GameUI.RefreshHud"), StudioMarker = new("GameUI.RefreshStudio"), GarageMarker = new("GameUI.Garage");

        static bool OpensByDefault(View v) => v is View.Main or View.Room;

        // a back button, Esc and the pad's B can all land on the same step in one frame: heard once
        float lastBackSound = -1f;

        void PlayBackSound()
        {
            if (Time.unscaledTime - lastBackSound < 0.12f) return;
            lastBackSound = Time.unscaledTime;
            SoundBank.PlayUi(SoundBank.UiBack, 0.6f);
        }

        void OnEscape()
        {
            bool busy = garageActive && GarageBusy;
            if (GarageBack())
            {
                if (!busy) PlayBackSound();
                return;
            }
            switch (view)
            {
                case View.Main when menuOpen && page != Page.Title:
                    PlayBackSound();
                    ShowPage(Page.Title);
                    break;
                case View.Main:
                    if (!menuOpen) ShowPage(Page.Title);
                    break;
                // the stage's panel goes first, the menu on the next press
                case View.Room or View.Match when !menuOpen && Cameras.Studio.StageDirector.HasMouse:
                    PlayBackSound();
                    Cameras.Studio.StageDirector.Instance.ClosePanel();
                    break;
                // a page of the room goes before the room itself
                case View.Room when menuOpen && roomDrawerOpen:
                    PlayBackSound();
                    CloseRoomDrawer();
                    break;
                case View.Room or View.Match:
                    if (menuOpen) PlayBackSound();
                    menuOpen = !menuOpen;
                    break;
            }
        }

        static View CurrentView()
        {
            var session = SessionManager.Instance;
            if (!session || session.Status == SessionStatus.Offline) return View.Main;
            if (session.Status == SessionStatus.Connecting) return View.Connecting;
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned) return View.Syncing;
            return gm.State == GameState.Lobby ? View.Room : View.Match;
        }

        public void OpenMenu() => menuOpen = true;

        public void CloseMenu() => menuOpen = false;

        void ShowPage(Page value)
        {
            page = value;
            menuOpen = true;
            if (pageContent == null) return;
            PlayIn(tabPage);
            switch (page)
            {
                case Page.Online:
                    Loc.Bind(pageTitle, "ui.page.online");
                    Show(tabBar, true);
                    SelectTab(tab);
                    break;
                case Page.Garage:
                    Loc.Bind(pageTitle, "ui.page.garage");
                    Show(tabBar, false);
                    tabPage.Clear();
                    // scrolls, taller than the panel on a small screen
                    var garageScroll = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
                    garageScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    garageScroll.Add(BuildGarage());
                    tabPage.Add(garageScroll);
                    break;
                case Page.Settings:
                    Loc.Bind(pageTitle, "ui.page.settings");
                    Show(tabBar, false);
                    tabPage.Clear();
                    // scrolls, taller than the panel on a small screen
                    var settingsScroll = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
                    settingsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    tabPage.Add(settingsScroll);
                    if (settingsDrawer < 0 && !garageActive) settingsDrawer = 0;
                    // the chest seen from in front has no page; a drawer's tray does
                    if (settingsDrawer >= 0) BuildSettingsDrawer(settingsScroll);
                    break;
                case Page.Stats:
                    Loc.Bind(pageTitle, "ui.page.stats");
                    Show(tabBar, false);
                    tabPage.Clear();
                    // scrolls, the shelf's screen is shorter than the cards
                    var statsScroll = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
                    statsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    statsScroll.Add(BuildStats());
                    tabPage.Add(statsScroll);
                    break;
            }
            MarkSettingsTabs();
            ApplyGaragePage();
        }
        public bool IsMenuOpen => menuOpen;

        static T With<T>(T element, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        static Label Text(string text, params string[] classes) => With(new Label(text), classes.Prepend("label").ToArray());

        // buttons never take focus: Space (handbrake) and arrows would press and move them
        static Button Btn(string text, Action onClick, params string[] classes)
        {
            var button = With(new Button(onClick) { text = text, focusable = false }, classes.Prepend("btn").ToArray());
            // big buttons only get the light band on hover (USS moves it); small ones in rows stay still
            foreach (string c in classes)
                if (c is "btn-small" or "chip" or "stepper" or "swatch" or "swatch-auto" or "tab" or "player-kick") return button;
            button.AddToClassList("btn--lively");
            var sheen = With(new VisualElement(), "btn-sheen");
            sheen.pickingMode = PickingMode.Ignore;
            button.Add(sheen);
            return button;
        }

        static VisualElement Row(params VisualElement[] children)
        {
            var row = With(new VisualElement(), "row");
            foreach (var c in children) row.Add(c);
            return row;
        }

        static VisualElement Spacer() => With(new VisualElement(), "spacer");

        static void Show(VisualElement e, bool visible)
        {
            if (visible && e.style.display == DisplayStyle.None && e.ClassListContains("anim-in"))
            {
                PlayIn(e);
                int order = 0;
                foreach (var child in e.Children())
                    if (child.ClassListContains("anim-stagger")) PlayIn(child, 60 + 45 * order++);
                if (e.ClassListContains("anim-swoosh")) SoundBank.PlayUi(SoundBank.UiSwoosh, 0.5f);
            }
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void PlayIn(VisualElement e, long delayMs = 0)
        {
            e.AddToClassList("anim-start");
            e.schedule.Execute(() => e.RemoveFromClassList("anim-start")).ExecuteLater(30 + delayMs);
        }

        static void Flash(VisualElement e, string className, long holdMs)
        {
            e.AddToClassList(className);
            e.schedule.Execute(() => e.RemoveFromClassList(className)).ExecuteLater(holdMs);
        }

        Button hovered;
        float lastSliderTick;

        void RegisterMenuSounds(VisualElement on)
        {
            on.RegisterCallback<PointerOverEvent>(e =>
            {
                var button = PressableAt(e.target as VisualElement);
                if (button == hovered) return;
                hovered = button;
                if (button != null) SoundBank.PlayUi(SoundBank.UiHover, 0.35f);
            });
            on.RegisterCallback<ClickEvent>(e =>
            {
                var pressed = PressableAt(e.target as VisualElement);
                if (pressed == null) return;
                if (pressed.ClassListContains("sound-back")) PlayBackSound();
                else SoundBank.PlayUi(SoundBank.UiClick, 0.6f);
            });
            on.RegisterCallback<ChangeEvent<float>>(e =>
            {
                // sliders only (a scroll view's bar is a slider too)
                if (e.target is not VisualElement slider || !slider.ClassListContains("slider") || slider == nudged) return;
                if (Time.unscaledTime - lastSliderTick < 0.06f) return;
                lastSliderTick = Time.unscaledTime;
                SoundBank.PlayUi(SoundBank.UiTick, 0.4f);
            });
            on.RegisterCallback<ChangeEvent<bool>>(_ => SoundBank.PlayUi(SoundBank.UiClick, 0.6f));
        }

        static Button PressableAt(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is Button button)
                    return button.enabledInHierarchy && !button.ClassListContains("mode-card--readonly") ? button : null;
            return null;
        }

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
