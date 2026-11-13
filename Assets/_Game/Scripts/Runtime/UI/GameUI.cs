using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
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
    /// <summary>
    /// The whole game UI in UI Toolkit, built in code and styled by CarParty.uss:
    /// title screen (online, free drive, garage, settings, quit) with the camera circling your car, the online page
    /// (create / browse / code / local test), loading screen (joining a room, loading a map), room panel (players, mode, garage, ready, start,
    /// invite, leave), pause menu, and the HUD (timer, the round's standings, the match points, countdown, round and match results,
    /// speedometer). Esc goes back a page on the title's pages and toggles the menu of the current screen.
    /// All game logic lives in <see cref="SessionManager"/> and <see cref="GameManager"/>.
    /// Split by screen (partial class): this file holds the state, the lifecycle and the element helpers;
    /// GameUI.Menu (title, stats, online page, pause, which menu shows), GameUI.Settings, GameUI.Garage, GameUI.Room,
    /// GameUI.Chat, GameUI.Results (match end) and GameUI.Hud (HUD and its zones - UI/Hud/ -, loading screen, the round's twist).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public partial class GameUI : MonoBehaviour
    {
        enum View { Main, Connecting, Syncing, Room, Match }

        enum Tab { Create, Browse, Code, Local }

        /// <summary>The title screen and the pages it opens (all in the Main view).</summary>
        enum Page { Title, Online, Garage, Settings, Stats }

        static readonly string[] TabNames = { "Oda Kur", "Odalar", "Kodla", "Yerel" };

        [Tooltip("Free-roam scenes: the title screen can be closed to drive offline (Serbest Sürüş); Esc brings it back.")]
        [SerializeField] bool openMenuWithEscape;
        [SerializeField] StyleSheet styleSheet;

        /// <summary>The game's look (its style sheet and panel settings), for UI drawn elsewhere: the dyno hall's screen.</summary>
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

        // Menus
        VisualElement titleScreen, freeDriveButton, mainMenu, pageContent, tabBar, tabPage, roomPanel, roomHint, pausePanel, resultsPanel;
        Label pageTitle, titleSteam, titleError, errorText, steamText, roomTitle, roomCode, roomVisibility, roomPlayersHeader, roomInfo;
        Label roomHintCode, roomModeLabel, roomModeInfo;
        VisualElement resultsSummary;
        VisualElement errorBox, roomPlayers, roomModes, roomModeButtons, roomRules, roomRulesSection, roomGarage, roomHostButtons, resultsRows, roomCodeRow, roomBots, roomLobby;
        Button roomGarageButton;
        Button readyButton, startButton, inviteButton, leaveButton, closeMenuButton, addBotButton, removeBotButton;
        Label resultsTitle, resultsFooter;
        // The results' two buttons (A-02): back to the room (everyone's press, or the host's, ends the results), leave.
        Button resultsBack, resultsLeave;
        bool resultsAskedBack;
        // The results' XP: the bar filling from the match's start, the reasons, what a level reached opened.
        VisualElement resultsXp, resultsXpFill, resultsGains;
        Label resultsLevel, resultsXpNote, resultsUnlocked;
        float resultsXpSince = -1f;
        int resultsShownLevel;
        string resultsGainsSignature;
        ScrollView roomList;
        Label roomListHeader;
        IReadOnlyList<RoomInfo> shownRooms;

        // Settings in the pause menu and the room
        VisualElement pauseButtons, pauseSettings, roomSettings;
        Button pauseLeaveButton;
        Button roomSettingsButton;

        // Room chat
        VisualElement chatPanel;
        ScrollView chatList;
        TextField chatInput;
        bool chatDirty = true;
        int chatClosedFrame = -10;

        // HUD
        VisualElement hud, hudTop, hudCenter, speedo, boostFill, loadingPanel, loadingLogo;
        // The HUD's zones (UI_HUD_PLAN 5): A the round's standings, B under the clock, C the match points, G the
        // local player's plate; the full match table while Tab is held.
        HudTower tower;
        HudHeader header;
        HudMatchStrip matchStrip;
        HudPersonalPlate personalPlate;
        HudScoreTable scoreTable;
        // The shared pieces (H-03): F the slots, the edge arrows, the race's progress strip, E's events one at a time.
        HudSlots slots;
        HudArrows arrows;
        HudProgressStrip progressStrip;
        HudCenter centerEvents;
        readonly List<Modes.Hud.HudSlot> slotData = new();
        readonly List<Modes.Hud.HudArrow> arrowTargets = new();
        readonly List<HudProgressStrip.Dot> progressDots = new();
        Label loadingTitle, loadingMode;
        LoadingTrack loadingTrack;
        LoadingRace loadingRace;
        readonly List<LoadingRace.Racer> racers = new();
        int raceToken = -1;
        Button loadingCancel;
        Label hudTitle, hudStatus, countdown, announce, subAnnounce, personal, speed, boostText, muffleText;
        GlyphText hint; // the key hints: {Action}s drawn as the device in use has them (InputGlyphs)
        ModeCard modeCard;
        // The round's twist: a banner under 3-2-1 (and a little into the round), then a chip under the clock.
        VisualElement twistBanner;
        Label twistName, twistHint, twistChip;
        float twistSince = float.NegativeInfinity;
        bool wasPlaying;
        const float TwistBannerAfterStart = 2.5f;
        VisualElement muffleRow, muffleFill;
        string playersSignature, modesSignature, rulesSignature, resultsSignature;
        readonly HashSet<ulong> readyShown = new();

        // A mini game's card under the pointer in the room: its name and rules in a box beside it.
        const float ModeTipWidth = 420f;
        VisualElement modeTip;
        Label modeTipTitle, modeTipText;

        // What makes the match feel like a show: the plates over the cars, the feed, the round's end, the boost's
        // streaks, a hit's flash, the rules box of a new mini game.
        WorldLabels worldLabels;
        MatchFeed feed;
        RoundShow roundShow;
        VotePanel votePanel;
        SpeedLines speedLines;
        VisualElement impactFlash, howTo;
        Label howToTitle, howToText;
        float impact;
        CarController bumpedCar;
        float playingSince = -1f;
        int lastTimerSecond = -1;
        readonly Dictionary<ulong, float> outSince = new();
        readonly HashSet<ulong> outReported = new();

        // The boost bar flashes once when the tank is full again (armed once it has run down a little).
        VisualElement boostBar;
        bool boostFlashArmed;

        CarController offlineCar;
        float nextOfflineCarLook;

        // The HUD's texts are made again only when what they show changes (built every frame, they were most of the
        // UI's garbage): the numbers last shown, the help's inputs, the mode's lines a few times a second.
        int shownSpeed = int.MinValue, shownRefill = int.MinValue, shownClock = int.MinValue, shownCountdown = int.MinValue;
        CarParty.Modes.GameMode shownClockMode;
        (View view, bool menu, bool match, string camera, bool spectating, bool flying) helpInputs;
        float nextModeLines;
        static readonly string[] Dots = { ".", "..", "..." };
        static readonly string[] LoadingMapTitles = { "HARİTA YÜKLENİYOR.", "HARİTA YÜKLENİYOR..", "HARİTA YÜKLENİYOR..." };
        static readonly string[] LoadingLobbyTitles = { "LOBİ YÜKLENİYOR.", "LOBİ YÜKLENİYOR..", "LOBİ YÜKLENİYOR..." };
        Cameras.ChaseCamera chaseCamera;
        float orbitAngle;
        IntroSequence intro;

        /// <summary>The launch intro still has the screen: the title and its camera wait.</summary>
        bool IntroPlaying => intro && intro.IsPlaying;

        // ================= Lifecycle =================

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
            RegisterMenuSounds();
            loadingPanel.BringToFront(); // over every other panel while it is up
            if (!GetComponent<PodiumStage>()) gameObject.AddComponent<PodiumStage>();
            ApplyOfflineLook();
            Progression.LeveledUp += OnLeveledUp;
            GameManager.ChaosScored += OnChaosScored;
            intro = IntroSequence.TryPlay(gameObject, root);
        }

        void OnDisable() => CarInput.Blocked = false;

        void OnDestroy()
        {
            RoomChat.Changed -= MarkChatDirty;
            Progression.LeveledUp -= OnLeveledUp;
            GameManager.ChaosScored -= OnChaosScored;
            Modes.Hud.HudEvents.Raised -= OnHudEvent;
        }

        // A level reached mid-match: a line in the feed (at the match's end the results' XP bar shows it instead).
        void OnLeveledUp(int level, List<Progression.Unlock> opened)
        {
            var gm = GameManager.Instance;
            if (feed == null || (gm && gm.State == GameState.MatchEnd)) return;
            string what = opened.Count > 0 ? "Açıldı: " + string.Join(", ", opened.Select(u => u.Name)) : "seviye atladın";
            feed.Push($"SEVİYE {level}!", what, new Color(1f, 0.78f, 0.17f));
            SoundBank.Play2D(SoundBank.UiReady, 0.7f);
        }

        // A drone knocked someone out of the round: a line in the feed.
        void OnChaosScored(NetworkPlayer by)
        {
            if (feed != null && by) feed.Push(by.DisplayName, "drone ile birini düşürdü  +1", by.Color);
        }

        void MarkChatDirty() => chatDirty = true;

        void Update()
        {
            var current = CurrentView();
            if (current != view)
            {
                view = current;
                menuOpen = OpensByDefault(view);
                if (pauseSettingsOpen) ShowPauseSettings(false); // its buttons back for the next pause
                roomGarageOpen = roomSettingsOpen = false;
                chatDirty = true; // the session clears the chat when leaving a room (SessionManager.Status)
                if (view == View.Main) ShowPage(Page.Title); // back from a room: the title screen
            }

            bool typing = ChatFocused;
            if (!typing && !IntroPlaying && !(view == View.Main && menuOpen) && NetworkPlayer.Local && Keyboard.current != null)
            {
                var keys = Keyboard.current;
                var manager = GameManager.Instance;
                bool voting = manager && manager.VoteOpen; // 1-2-3 are the vote's then
                for (int i = 0; i < 4 && !voting; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) NetworkPlayer.Local.SendEmote(i);
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !IntroPlaying)
            {
                if (typing) CloseChat();
                else OnEscape();
            }
            // The pad's Start is Esc: the room's panel, the pause menu, back to the title (G-02).
            if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame && !IntroPlaying && !typing) OnEscape();
            // Enter opens the chat in the room (not the frame a line was just sent with it).
            if (!typing && view == View.Room && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame
                && Time.frameCount - chatClosedFrame > 1 && chatInput != null)
                chatInput.Focus();

            // Text fields and the pause menu take the keyboard; the room panel lets you keep driving.
            // With the pad in hand the room's panel takes it too (A, the d-pad and the sticks move through the panel).
            CarInput.Blocked = menuOpen && (view is View.Main or View.Match || Controls.PadInput.Active) || ChatFocused;

            if (root == null) return;
            RefreshMenus();
            RefreshPad();
            RefreshHud();
            UpdateMenuCamera();
        }

        static bool OpensByDefault(View v) => v is View.Main or View.Room;

        void OnEscape()
        {
            switch (view)
            {
                case View.Main when menuOpen && page != Page.Title:
                    ShowPage(Page.Title);
                    break;
                case View.Main:
                    // The title screen closes only where there's somewhere to drive.
                    if (menuOpen && openMenuWithEscape) menuOpen = false;
                    else if (!menuOpen) ShowPage(Page.Title);
                    break;
                case View.Room or View.Match:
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

        /// <summary>Opens the menu of the current screen (same as pressing Esc while it is closed).</summary>
        public void OpenMenu() => menuOpen = true;

        /// <summary>Closes the menu of the current screen so gameplay can resume.</summary>
        public void CloseMenu() => menuOpen = false;

        /// <summary>The title screen's page; opening one also opens the menu.</summary>
        void ShowPage(Page value)
        {
            page = value;
            menuOpen = true;
            if (pageContent == null) return;
            PlayIn(tabPage);
            switch (page)
            {
                case Page.Online:
                    SetText(pageTitle, "ONLINE");
                    Show(tabBar, true);
                    SelectTab(tab);
                    break;
                case Page.Garage:
                    SetText(pageTitle, "GARAJ");
                    Show(tabBar, false);
                    tabPage.Clear();
                    // Scrolls like the settings page: on a small screen the garage is taller than the panel.
                    var garageScroll = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
                    garageScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    garageScroll.Add(BuildGarage());
                    tabPage.Add(garageScroll);
                    break;
                case Page.Settings:
                    SetText(pageTitle, "AYARLAR");
                    Show(tabBar, false);
                    tabPage.Clear();
                    // Scrolls: all of it (the controls too) is taller than the panel on a small screen.
                    var settingsScroll = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
                    settingsScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                    tabPage.Add(settingsScroll);
                    BuildSettings(settingsScroll, withControls: true);
                    break;
                case Page.Stats:
                    SetText(pageTitle, "İSTATİSTİKLER");
                    Show(tabBar, false);
                    tabPage.Clear();
                    tabPage.Add(BuildStats());
                    break;
            }
        }
        public bool IsMenuOpen => menuOpen;

        // ================= Element helpers =================

        static T With<T>(T element, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        static Label Text(string text, params string[] classes) => With(new Label(text), classes.Prepend("label").ToArray());

        // Buttons never take the keyboard focus: the room panel stays open while you drive, and a focused button would
        // be pressed again by Space (the handbrake) and moved between by the arrow keys.
        static Button Btn(string text, Action onClick, params string[] classes) =>
            With(new Button(onClick) { text = text, focusable = false }, classes.Prepend("btn").ToArray());

        static VisualElement Row(params VisualElement[] children)
        {
            var row = With(new VisualElement(), "row");
            foreach (var c in children) row.Add(c);
            return row;
        }

        static VisualElement Spacer() => With(new VisualElement(), "spacer");

        /// <summary>Shows or hides; an "anim-in" element coming up plays its way in (and its "anim-stagger" children one by one).</summary>
        static void Show(VisualElement e, bool visible)
        {
            if (visible && e.style.display == DisplayStyle.None && e.ClassListContains("anim-in"))
            {
                PlayIn(e);
                int order = 0;
                foreach (var child in e.Children())
                    if (child.ClassListContains("anim-stagger")) PlayIn(child, 60 + 45 * order++);
                if (e.ClassListContains("anim-swoosh")) SoundBank.Play2D(SoundBank.UiSwoosh, 0.5f);
            }
            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>
        /// Brings an element in: it starts in its "anim-start" look (faded, a little off, see the style sheet) and its
        /// transition carries it home once the class comes off.
        /// </summary>
        static void PlayIn(VisualElement e, long delayMs = 0)
        {
            e.AddToClassList("anim-start");
            e.schedule.Execute(() => e.RemoveFromClassList("anim-start")).ExecuteLater(30 + delayMs);
        }

        /// <summary>A class on for a moment and off again, the style sheet's transition easing it back (a flash).</summary>
        static void Flash(VisualElement e, string className, long holdMs)
        {
            e.AddToClassList(className);
            e.schedule.Execute(() => e.RemoveFromClassList(className)).ExecuteLater(holdMs);
        }

        // ================= Menu sounds =================

        Button hovered;
        float lastSliderTick;

        /// <summary>One listener on the root for them all: a tick on a button under the pointer, a pop when pressed,
        /// clicks while a slider moves, a pop on a toggle.</summary>
        void RegisterMenuSounds()
        {
            root.RegisterCallback<PointerOverEvent>(e =>
            {
                var button = PressableAt(e.target as VisualElement);
                if (button == hovered) return;
                hovered = button;
                if (button != null) SoundBank.Play2D(SoundBank.UiHover, 0.35f);
            });
            root.RegisterCallback<ClickEvent>(e =>
            {
                if (PressableAt(e.target as VisualElement) != null) SoundBank.Play2D(SoundBank.UiClick, 0.6f);
            });
            root.RegisterCallback<ChangeEvent<float>>(e =>
            {
                // The settings' sliders only (a scroll view's bar is a slider too).
                if (e.target is not VisualElement slider || !slider.ClassListContains("slider")) return;
                if (Time.unscaledTime - lastSliderTick < 0.06f) return;
                lastSliderTick = Time.unscaledTime;
                SoundBank.Play2D(SoundBank.UiTick, 0.4f);
            });
            root.RegisterCallback<ChangeEvent<bool>>(_ => SoundBank.Play2D(SoundBank.UiClick, 0.6f));
        }

        /// <summary>The button an element is (or is in), if it can be pressed now.</summary>
        static Button PressableAt(VisualElement e)
        {
            for (; e != null; e = e.parent)
                if (e is Button button)
                    return button.enabledInHierarchy && !button.ClassListContains("mode-card--readonly") ? button : null;
            return null;
        }

        /// <summary>
        /// "Esc: Menü   ·   R: Hazır" with each key (the part before a colon) lit up like a key cap, the colon gone.
        /// Lines and the "·" between hints are kept.
        /// </summary>
        static string KeyHints(string text)
        {
            var lines = text.Split('\n');
            for (int l = 0; l < lines.Length; l++)
            {
                var parts = lines[l].Split('·');
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i];
                    int colon = part.IndexOf(':');
                    if (colon <= 0) continue;
                    string keys = part.Substring(0, colon);
                    string lead = keys.Substring(0, keys.Length - keys.TrimStart().Length);
                    parts[i] = $"{lead}<mark=#FFFFFF33><color=#FFFFFF> {keys.Trim()} </color></mark>{part.Substring(colon + 1)}";
                }
                lines[l] = string.Join("·", parts);
            }
            return string.Join("\n", lines);
        }

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
