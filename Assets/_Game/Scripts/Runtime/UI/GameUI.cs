using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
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
    /// invite, leave), pause menu, and the HUD (timer, mode status, scoreboard, countdown, round and match results,
    /// speedometer). Esc goes back a page on the title's pages and toggles the menu of the current screen.
    /// All game logic lives in <see cref="SessionManager"/> and <see cref="GameManager"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameUI : MonoBehaviour
    {
        enum View { Main, Connecting, Syncing, Room, Match }

        enum Tab { Create, Browse, Code, Local }

        /// <summary>The title screen and the pages it opens (all in the Main view).</summary>
        enum Page { Title, Online, Garage, Settings, Stats }

        static readonly string[] TabNames = { "Oda Kur", "Odalar", "Kodla", "Yerel" };

        [Tooltip("Free-roam scenes: the title screen can be closed to drive offline (Serbest Sürüş); Esc brings it back.")]
        [SerializeField] bool openMenuWithEscape;
        [SerializeField] StyleSheet styleSheet;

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
        VisualElement hud, scoreboard, hudTop, hudCenter, speedo, boostFill, loadingPanel, loadingLogo;
        Label loadingTitle, loadingMode;
        LoadingTrack loadingTrack;
        LoadingRace loadingRace;
        readonly List<LoadingRace.Racer> racers = new();
        int raceToken = -1;
        Button loadingCancel;
        Label hudTitle, hudStatus, countdown, announce, subAnnounce, personal, hint, speed, boostText, muffleText;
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
        readonly Dictionary<ulong, int> scoresShown = new();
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
        string helpMarked = string.Empty;
        float nextModeLines;
        int scoreboardHash;
        readonly List<(VisualElement fill, NetworkPlayer player)> scoreFills = new();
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
            root = GetComponent<UIDocument>().rootVisualElement;
            if (styleSheet) root.styleSheets.Add(styleSheet);
            root.AddToClassList("cp-root");
            root.pickingMode = PickingMode.Ignore;
            BuildHud();
            BuildTitle();
            BuildMainMenu();
            BuildRoom();
            BuildPause();
            BuildChat();
            BuildResults();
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
            // Enter opens the chat in the room (not the frame a line was just sent with it).
            if (!typing && view == View.Room && Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame
                && Time.frameCount - chatClosedFrame > 1 && chatInput != null)
                chatInput.Focus();

            // Text fields and the pause menu take the keyboard; the room panel lets you keep driving.
            CarInput.Blocked = menuOpen && (view is View.Main or View.Match) || ChatFocused;

            if (root == null) return;
            RefreshMenus();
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
                    tabPage.Add(BuildGarage());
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

        // ================= Title screen =================

        void BuildTitle()
        {
            titleScreen = With(new VisualElement(), "title-screen", "anim-in", "anim-swoosh", "slide-left");
            titleScreen.Add(Text(Logo, "logo"));
            titleScreen.Add(With(new VisualElement(), "checker-band"));
            titleScreen.Add(Text(Tagline, "tagline"));

            titleError = Text("", "error");
            titleError.style.marginBottom = 12;
            titleScreen.Add(titleError);

            titleScreen.Add(Btn("TEK OYUNCU", () => SessionManager.Instance.StartSolo(), "menu-btn", "btn-primary", "anim-stagger"));
            titleScreen.Add(Btn("ONLINE OYNA", () => ShowPage(Page.Online), "menu-btn", "anim-stagger"));
            freeDriveButton = Btn("SERBEST SÜRÜŞ", () => menuOpen = false, "menu-btn", "anim-stagger");
            titleScreen.Add(freeDriveButton);
            titleScreen.Add(Btn("GARAJ", () => ShowPage(Page.Garage), "menu-btn", "anim-stagger"));
            titleScreen.Add(Btn("İSTATİSTİKLER", () => ShowPage(Page.Stats), "menu-btn", "anim-stagger"));
            titleScreen.Add(Btn("AYARLAR", () => ShowPage(Page.Settings), "menu-btn", "anim-stagger"));
            titleScreen.Add(Btn("ÇIKIŞ", Quit, "menu-btn", "anim-stagger"));

            titleSteam = Text("", "muted", "title-footer");
            titleSteam.style.marginTop = 22;
            titleScreen.Add(titleSteam);
            root.Add(titleScreen);
        }

        /// <summary>This machine's player's record (<see cref="PlayerStats"/>): matches, rounds and the modes' bests.</summary>
        VisualElement BuildStats()
        {
            var list = With(new VisualElement(), "settings");
            list.Add(LevelBlock());
            list.Add(Text("MAÇLAR", "section"));
            int matches = PlayerStats.MatchesPlayed, won = PlayerStats.MatchesWon;
            list.Add(StatRow("Oynanan maç", matches.ToString()));
            list.Add(StatRow("Kazanılan maç (şampiyonluk)", matches > 0 ? $"{won}   (%{Mathf.RoundToInt(won * 100f / matches)})" : won.ToString()));
            int rounds = PlayerStats.RoundsPlayed, roundWins = PlayerStats.RoundsWon;
            list.Add(StatRow("Oynanan tur", rounds.ToString()));
            list.Add(StatRow("Kazanılan tur", rounds > 0 ? $"{roundWins}   (%{Mathf.RoundToInt(roundWins * 100f / rounds)})" : roundWins.ToString()));

            list.Add(Text("REKORLAR", "section"));
            bool any = false;
            var gm = GameManager.Instance ? GameManager.Instance : FindAnyObjectByType<GameManager>();
            if (gm)
                foreach (var mode in gm.Modes)
                {
                    if (!mode || string.IsNullOrEmpty(mode.RecordKey)) continue;
                    int best = PlayerStats.Best(mode.RecordKey);
                    list.Add(StatRow($"{mode.DisplayName}: {mode.RecordName}", best > 0 ? $"{best} {mode.RecordUnit}" : "henüz yok"));
                    any = true;
                }
            if (!any) list.Add(Text("Rekor tutulan bir oyun yok.", "muted"));
            list.Add(Text("Sadece bu bilgisayarda, senin oyunların. Botlara karşı oynadıkların da sayılır.", "muted"));
            return list;
        }

        /// <summary>
        /// This machine's player's level (<see cref="Progression"/>): the number, the bar to the next, and what the next
        /// level that opens anything opens.
        /// </summary>
        static VisualElement LevelBlock()
        {
            int xp = Progression.Xp, level = Progression.LevelAt(xp);
            var block = With(new VisualElement(), "level-block");
            var head = With(new VisualElement(), "level-head");
            head.Add(Text($"SEVİYE {level}", "level-number"));
            string into = level >= Progression.MaxLevel ? "en üst seviye"
                : $"{xp - Progression.XpAtLevel(level)} / {Progression.XpToNext(level)} XP";
            head.Add(Text(into, "level-xp"));
            block.Add(head);
            var bar = With(new VisualElement(), "level-bar");
            var fill = With(new VisualElement(), "level-fill");
            fill.style.width = Length.Percent(Progression.LevelProgress(xp) * 100f);
            bar.Add(fill);
            block.Add(bar);
            var (next, opens) = Progression.NextUnlock();
            if (next > 0)
                block.Add(Text($"Seviye {next}: {string.Join(", ", opens.Select(u => u.Name))}", "level-next"));
            return block;
        }

        static VisualElement StatRow(string name, string value)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(name, "rule-title"));
            row.Add(Text(value, "rule-value"));
            return row;
        }

        /// <summary>The logo's text: CAR in white, PARTY in the game's yellow.</summary>
        public const string Logo = "CAR <color=#FFC72C>PARTY</color>";

        /// <summary>The title's line under the logo: how many play and how many mini games there are.</summary>
        public static string Tagline
        {
            get
            {
                var session = SessionManager.Instance;
                var gm = GameManager.Instance ? GameManager.Instance : FindAnyObjectByType<GameManager>();
                int players = session ? session.MaxPlayers : 8;
                int games = gm ? gm.Modes.Count : 0;
                return games > 0 ? $"{players} kişilik araba partisi · {games} mini oyun" : $"{players} kişilik araba partisi";
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// The settings (this machine's only, see <see cref="GameSettings"/>): the volumes, each player's car on its own,
        /// how a car on the rev limiter sounds, the screen; the controls on the title screen's page.
        /// </summary>
        void BuildSettings(VisualElement into, bool withControls)
        {
            // One column whose rows keep their height (see .settings in the style sheet): squeezed into a short panel
            // they would otherwise shrink and run into each other.
            var list = With(new VisualElement(), "settings");
            into.Add(list);
            into = list;
            into.Add(Text("DRİFT MODU SÜRÜŞÜ", "section"));
            into.Add(Text("Yalnızca Drift modunda uygulanır; diğer modlar ve serbest sürüş orijinal sürüşü kullanır. Seçim bu oturum boyunca geçerli. " +
                          "Online oyunda yalnızca bu cihazın simüle ettiği araçları etkiler.", "muted"));
            var drivingV1 = Btn("V1 · Orijinal", () => { }, "chip");
            var drivingV2 = Btn("V2 · chillDrift", () => { }, "chip");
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
            into.Add(Text("SES", "section"));
            into.Add(VolumeSlider("Ana ses", GameSettings.MasterVolume, v => GameSettings.MasterVolume = v));
            into.Add(VolumeSlider("Araba sesleri", GameSettings.CarVolume, v => GameSettings.CarVolume = v));
            into.Add(VolumeSlider("Ses efektleri", GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v));
            into.Add(VolumeSlider("Müzik", GameSettings.MusicVolume, v => GameSettings.MusicVolume = v));

            into.Add(Text("OYUNCULARIN ARABA SESİ", "section"));
            var players = NetworkPlayer.All.Where(p => p).ToList();
            if (players.Count == 0)
                into.Add(Text("Bir odadayken buradan her oyuncunun araba sesini ayrı ayarlayabilirsin. Ayar sadece senin oyununda geçerli.", "muted"));
            foreach (var p in players)
            {
                string key = p.SettingsKey;
                string name = p == NetworkPlayer.Local ? $"{p.DisplayName} (sen)" : p.DisplayName;
                var row = VolumeSlider(name, GameSettings.PlayerCarVolume(key), v => GameSettings.SetPlayerCarVolume(key, v));
                row.Q<Label>().style.color = p.TextColor;
                into.Add(row);
            }

            into.Add(Text("DEVİR SINIRI SESİ", "section"));
            into.Add(Text("Araçlar son viteste devir sınırına gelince ne duyulsun? Senin ve çevrendeki bütün araçlar için, sadece senin oyununda.", "muted"));
            var endless = Btn("Sonsuz vites", () => { }, "chip");
            var limiter = Btn("Kesici", () => { }, "chip");
            void Mark()
            {
                endless.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.EndlessShift);
                limiter.EnableInClassList("chip--active", GameSettings.Limiter == LimiterSound.Limiter);
            }
            endless.clicked += () => { GameSettings.Limiter = LimiterSound.EndlessShift; Mark(); };
            limiter.clicked += () => { GameSettings.Limiter = LimiterSound.Limiter; Mark(); };
            Mark();
            into.Add(With(Row(endless, limiter), "chips"));

            into.Add(Text("GÖRÜNTÜ", "section"));
            var fullscreen = With(new Toggle("Tam ekran") { value = Screen.fullScreen, focusable = false }, "toggle");
            fullscreen.RegisterValueChangedCallback(e => Screen.fullScreen = e.newValue);
            into.Add(fullscreen);

            into.Add(Text("GRAFİK", "section"));
            into.Add(Text("Sadece senin oyununda. FPS düşükse önce çözünürlük ölçeğini, gölgeleri ve kenar yumuşatmayı azalt. " +
                          "Dikey senkron açıkken kare hızı ekranın yenileme hızına kilitlenir, sınır kullanılmaz.", "muted"));
            foreach (var setting in GraphicsOptions.All) into.Add(GraphicsRow(setting));

            into.Add(Text("KAMERA", "section"));
            into.Add(Text("Sadece senin oyununda. Ekran sarsıntısı başını döndürüyorsa azalt ya da kapat.", "muted"));
            foreach (var setting in GraphicsOptions.Camera) into.Add(GraphicsRow(setting));

            if (!withControls) return;
            into.Add(Text("KONTROLLER", "section"));
            into.Add(Text(KeyHints("W/S ya da oklar: Gaz / Fren-Geri   ·   A/D: Direksiyon   ·   Space: El freni   ·   Shift: Boost"), "muted", "key-hints"));
            into.Add(Text(KeyHints("C: Kamera değiştir (Takip / Uzak takip / Kaput / Arena)   ·   Mouse: Etrafa bak (1,5 sn sonra öne döner)   ·   B basılı: Arkaya bak   ·   Q/E: İzlenen oyuncu"), "muted", "key-hints"));
            into.Add(Text(KeyHints("Backspace: Başa dön   ·   R: Hazır   ·   F1: Maçı başlat (host)   ·   Enter: Oda sohbeti   ·   Esc: Menü"), "muted", "key-hints"));
            into.Add(Text(KeyHints("Gece Avı   ·   Alt basılı: Egzozu kapat (sessiz, en fazla 40 km/s, sınırlı süre)   ·   N: Far   ·   H: Korna"), "muted", "key-hints"));
        }

        /// <summary>One graphics setting: its name, then a chip for each choice (the picked one lit).</summary>
        static VisualElement GraphicsRow(GraphicsOptions.Setting setting)
        {
            var row = With(new VisualElement(), "graphics-row");
            row.Add(Text(setting.Name, "graphics-name"));
            var chips = With(new VisualElement(), "chips");
            var buttons = new List<Button>();
            void Mark()
            {
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("chip--active", i == setting.Index);
            }
            for (int i = 0; i < setting.Options.Length; i++)
            {
                int index = i;
                var chip = Btn(setting.Options[i].Label, () =>
                {
                    setting.Index = index;
                    Mark();
                }, "chip");
                buttons.Add(chip);
                chips.Add(chip);
            }
            Mark();
            row.Add(chips);
            return row;
        }

        /// <summary>A 0-100% slider with its value beside it.</summary>
        static VisualElement VolumeSlider(string label, float value, Action<float> set)
        {
            var slider = With(new Slider(label, 0f, 1f) { value = value, focusable = false }, "slider");
            var shown = Text($"%{value * 100f:0}", "muted", "slider-value");
            slider.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                shown.text = $"%{e.newValue * 100f:0}";
            });
            slider.style.flexGrow = 1;
            return Row(slider, shown);
        }

        // The camera circles your car behind the title screen (closer in the garage); the chase camera takes over again
        // when the menu closes.
        void UpdateMenuCamera()
        {
            if (!chaseCamera) chaseCamera = FindAnyObjectByType<Cameras.ChaseCamera>();
            if (chaseCamera) chaseCamera.InputBlocked = menuOpen || IntroPlaying || view is View.Connecting or View.Syncing;
            if (IntroPlaying) return;
            bool showcase = view == View.Main && menuOpen;
            if (!chaseCamera) return;
            if (!showcase)
            {
                if (!chaseCamera.enabled) chaseCamera.enabled = true;
                return;
            }
            if (!offlineCar)
            {
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            if (!offlineCar) return;

            chaseCamera.enabled = false;
            orbitAngle += Time.unscaledDeltaTime * (page == Page.Garage ? 14f : 7f);
            bool close = page == Page.Garage;
            float distance = close ? 7.5f : 13f;
            Vector3 focus = offlineCar.transform.position + Vector3.up * (close ? 0.7f : 1.2f);
            // On the title the car sits right of the menu: aim a little left of it.
            Vector3 offset = Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, close ? 2.2f : 4.5f, -distance);
            var cam = chaseCamera.transform;
            cam.position = focus + offset;
            cam.LookAt(focus);
            if (!close) cam.position -= cam.right * 4f;
        }

        // ================= Online page =================

        void BuildMainMenu()
        {
            mainMenu = With(new VisualElement(), "panel", "main-panel", "anim-in", "anim-swoosh", "slide-left");
            var header = With(new VisualElement(), "page-header");
            header.Add(Btn("◀  Geri", () => ShowPage(Page.Title), "btn-small"));
            pageTitle = Text("", "page-title");
            header.Add(pageTitle);
            mainMenu.Add(header);
            steamText = Text("", "muted");
            mainMenu.Add(steamText);

            errorText = Text("", "error", "grow");
            errorBox = Row(errorText, Btn("Tamam", () => SessionManager.LastError = null, "btn-small"));
            mainMenu.Add(errorBox);

            tabBar = With(new VisualElement(), "row");
            tabBar.style.marginTop = 14;
            for (int i = 0; i < TabNames.Length; i++)
            {
                var index = (Tab)i;
                tabBar.Add(Btn(TabNames[i], () => SelectTab(index), "tab"));
            }
            mainMenu.Add(tabBar);

            tabPage = With(new VisualElement(), "page-body");
            tabPage.style.flexGrow = 1;
            tabPage.style.marginTop = 18;
            mainMenu.Add(tabPage);
            pageContent = tabPage;

            closeMenuButton = Btn("Kapat ve Sür", () => menuOpen = false);
            mainMenu.Add(closeMenuButton);
            root.Add(mainMenu);
            SelectTab(Tab.Create);
        }

        void SelectTab(Tab value)
        {
            tab = value;
            PlayIn(tabPage);
            for (int i = 0; i < tabBar.childCount; i++)
                tabBar[i].EnableInClassList("tab--active", i == (int)tab);

            tabPage.Clear();
            shownRooms = null;
            var session = SessionManager.Instance;
            switch (tab)
            {
                case Tab.Create: BuildCreateTab(); break;
                case Tab.Browse:
                    BuildBrowseTab();
                    if (session) session.RefreshRoomList();
                    break;
                case Tab.Code: BuildCodeTab(); break;
                case Tab.Local: BuildLocalTab(); break;
            }
        }

        void BuildCreateTab()
        {
            roomName ??= $"{SessionManager.LocalPlayerName}'in odası";
            tabPage.Add(Text("Oda adı", "muted"));
            var nameField = With(new TextField { value = roomName, maxLength = 32 }, "field");
            nameField.RegisterValueChangedCallback(e => roomName = e.newValue);
            tabPage.Add(nameField);

            var publicToggle = With(new Toggle("Herkese açık (oda listesinde görünsün)") { value = roomIsPublic }, "toggle");
            var visibility = Text("", "muted");
            void UpdateVisibility() => visibility.text = roomIsPublic
                ? "Herkes listeden, arkadaşların davetle veya kodla katılabilir."
                : "Gizli oda: sadece kodla veya Steam daveti ile katılınır.";
            publicToggle.RegisterValueChangedCallback(e =>
            {
                roomIsPublic = e.newValue;
                UpdateVisibility();
            });
            UpdateVisibility();
            tabPage.Add(publicToggle);
            tabPage.Add(visibility);
            var session = SessionManager.Instance;
            tabPage.Add(Text($"En fazla {(session ? session.MaxPlayers : 8)} oyuncu. Oynanacak mini oyunları ve takımları odada seçersin.", "muted"));
            tabPage.Add(Spacer());
            var create = Btn("Oda Kur", () => SessionManager.Instance.CreateRoom(roomName, roomIsPublic), "btn-primary");
            create.name = "create-room";
            tabPage.Add(create);
        }

        void BuildBrowseTab()
        {
            roomListHeader = Text("", "muted", "grow");
            tabPage.Add(Row(roomListHeader, Btn("Yenile", () => SessionManager.Instance.RefreshRoomList(), "btn-small")));
            roomList = new ScrollView();
            roomList.style.flexGrow = 1;
            tabPage.Add(roomList);
        }

        void RefreshRoomList(SessionManager session)
        {
            SetText(roomListHeader, session.IsRefreshingRooms ? "Odalar aranıyor..." : $"{session.RoomList.Count} açık oda bulundu");
            if (ReferenceEquals(shownRooms, session.RoomList)) return;
            shownRooms = session.RoomList;
            roomList.Clear();
            foreach (var room in session.RoomList)
            {
                var info = new VisualElement { style = { flexGrow = 1 } };
                info.Add(Text(room.Name));
                info.Add(Text($"Host: {room.HostName}   ·   {room.Players}/{room.MaxPlayers}{(room.InGame ? "   ·   maçta (sonraki turda girersin)" : "")}", "muted"));
                var lobbyId = room.LobbyId;
                var join = Btn(room.IsFull ? "Dolu" : "Katıl", () => SessionManager.Instance.JoinRoom(lobbyId), "btn-primary");
                join.SetEnabled(!room.IsFull);
                roomList.Add(With(Row(info, join), "list-row"));
            }
            if (session.RoomList.Count == 0) roomList.Add(Text("Henüz açık oda yok. İlk odayı sen kur!", "muted"));
        }

        void BuildCodeTab()
        {
            tabPage.Add(Text("Arkadaşının paylaştığı 6 haneli oda kodu", "muted"));
            var codeField = With(new TextField { value = joinCode, maxLength = SteamLobbyService.CodeLength }, "field");
            var join = Btn("Katıl", () => SessionManager.Instance.JoinByCode(joinCode), "btn-primary");
            codeField.RegisterValueChangedCallback(e =>
            {
                joinCode = e.newValue.ToUpperInvariant();
                if (codeField.value != joinCode) codeField.SetValueWithoutNotify(joinCode);
                join.SetEnabled(SessionManager.Instance.SteamAvailable && joinCode.Trim().Length == SteamLobbyService.CodeLength);
            });
            join.SetEnabled(false);
            tabPage.Add(codeField);
            tabPage.Add(With(new VisualElement(), "gap"));
            tabPage.Add(join);
        }

        void BuildLocalTab()
        {
            tabPage.Add(Text("Steam olmadan doğrudan IP ile bağlanır. Aynı ağdaki arkadaşınla veya geliştirme testleri için.", "muted"));
            tabPage.Add(Btn("Yerel Oda Aç (Host)", () => SessionManager.Instance.HostLocal(), "btn-primary"));
            tabPage.Add(With(new VisualElement(), "gap"));
            tabPage.Add(Text("Host IP adresi", "muted"));
            var addressField = With(new TextField { value = localAddress, maxLength = 64 }, "field");
            addressField.RegisterValueChangedCallback(e => localAddress = e.newValue);
            tabPage.Add(addressField);
            tabPage.Add(Btn("Yerel Odaya Katıl", () => SessionManager.Instance.JoinLocal(localAddress)));
        }

        // ================= Garage (car model + paint) =================

        static CarModelLibrary Library
        {
            get
            {
                var local = NetworkPlayer.Local;
                if (local && local.TryGetComponent(out CarVisuals v) && v.Library) return v.Library;
                var any = FindAnyObjectByType<CarVisuals>();
                return any ? any.Library : null;
            }
        }

        VisualElement BuildGarage()
        {
            var garage = new VisualElement();
            var library = Library;
            int modelCount = library ? library.Count : 1;
            var buttons = new List<Button>();
            Button auto = null;
            // A locked car being looked at (-1: none, the car driven is shown): its name and stats, not driven.
            int browsed = -1;

            garage.Add(LevelBlock());
            garage.Add(Text("ARABA", "section"));
            var modelName = Text("", "picker-name");
            var modelSummary = Text("", "muted");
            var modelLock = Text("", "garage-lock");
            // Speed, acceleration, grip and weight as bars of five, each in its own colour.
            var modelStats = With(new VisualElement(), "stat-grid");
            var statPips = new List<VisualElement[]>();
            foreach (var (statName, kind) in new[] { ("HIZ", "stat--speed"), ("HIZLANMA", "stat--accel"), ("YOL TUTUŞ", "stat--grip"), ("AĞIRLIK", "stat--weight") })
            {
                var cell = With(new VisualElement(), "stat", kind);
                cell.Add(Text(statName, "stat-name"));
                var pips = With(new VisualElement(), "stat-pips");
                var five = new VisualElement[5];
                for (int i = 0; i < five.Length; i++) pips.Add(five[i] = With(new VisualElement(), "stat-pip"));
                cell.Add(pips);
                modelStats.Add(cell);
                statPips.Add(five);
            }
            garage.Add(Row(Btn("◀", () => ChangeModel(-1), "btn-small"), modelName, Btn("▶", () => ChangeModel(1), "btn-small")));
            garage.Add(modelLock);
            garage.Add(modelSummary);
            garage.Add(modelStats);

            garage.Add(Text("RENK", "section"));
            var swatches = With(new VisualElement(), "chips");
            auto = Btn("Otomatik", () => ApplyLook(CurrentModel(), PlayerProfile.AutoColor), "swatch", "swatch-auto");
            swatches.Add(auto);
            for (int i = 0; i < NetworkPlayer.PaintColors.Length; i++)
            {
                int index = i;
                var swatch = Btn("", () =>
                {
                    if (Progression.IsPaintOpen(index)) ApplyLook(CurrentModel(), index);
                }, "swatch");
                swatch.style.backgroundColor = NetworkPlayer.PaintColors[i];
                swatches.Add(swatch);
                buttons.Add(swatch);
            }
            garage.Add(swatches);

            void Refresh()
            {
                int model = browsed >= 0 ? browsed : CurrentModel();
                bool locked = browsed >= 0;
                modelName.text = library ? library[model].displayName : "—";
                modelName.EnableInClassList("picker-name--locked", locked);
                modelLock.text = locked && library ? $"KİLİTLİ  ·  Seviye {Progression.CarLevel(library[model].displayName)}'te açılır" : "";
                Show(modelLock, locked);
                var tuning = library ? library[model].tuning : null;
                modelSummary.text = tuning != null ? tuning.summary : "";
                Show(modelStats, tuning != null);
                if (tuning != null)
                {
                    int[] ratings = { tuning.SpeedRating, tuning.AccelerationRating, tuning.HandlingRating, tuning.WeightRating };
                    for (int s = 0; s < ratings.Length; s++)
                        for (int i = 0; i < 5; i++) statPips[s][i].EnableInClassList("stat-pip--on", i < ratings[s]);
                }
                int color = CurrentColor();
                auto.EnableInClassList("swatch--active", color == PlayerProfile.AutoColor);
                for (int i = 0; i < buttons.Count; i++)
                {
                    bool open = Progression.IsPaintOpen(i);
                    buttons[i].EnableInClassList("swatch--active", i == color);
                    buttons[i].EnableInClassList("swatch--locked", !open);
                    buttons[i].text = open ? "" : Progression.PaintLevel(i).ToString();
                    buttons[i].tooltip = open ? PlayerProfile.ColorNames[i] : $"{PlayerProfile.ColorNames[i]}: Seviye {Progression.PaintLevel(i)}'te açılır";
                }
            }

            // Every car is shown, the locked ones too (what a level will open), but only an open one is driven.
            void ChangeModel(int step)
            {
                int from = browsed >= 0 ? browsed : CurrentModel();
                int next = library ? library.Step(from, step) : (from + step + modelCount) % modelCount;
                if (Progression.IsCarOpen(library, next))
                {
                    browsed = -1;
                    ApplyLook(next, CurrentColor());
                    return;
                }
                browsed = next == CurrentModel() ? -1 : next;
                Refresh();
            }

            void ApplyLook(int model, int color)
            {
                var local = NetworkPlayer.Local;
                browsed = -1;
                if (local) local.ChangeLook(model, color);
                else
                {
                    PlayerProfile.CarModel = model;
                    PlayerProfile.ColorIndex = color;
                    ApplyOfflineLook();
                }
                garage.schedule.Execute(Refresh).ExecuteLater(150); // the networked look arrives a moment later
                Refresh();
            }

            Refresh();
            return garage;
        }

        static int CurrentModel() => NetworkPlayer.Local ? NetworkPlayer.Local.CarModel : PlayerProfile.CarModel;
        static int CurrentColor() => NetworkPlayer.Local ? NetworkPlayer.Local.ColorChoice : PlayerProfile.ColorIndex;

        /// <summary>Offline: show the saved look on the drivable car (OfflineOnly) right away.</summary>
        static void ApplyOfflineLook()
        {
            var offline = FindAnyObjectByType<OfflineOnly>();
            if (!offline || !offline.TryGetComponent(out CarVisuals visuals)) return;
            visuals.SetModel(Progression.OpenModel(visuals.Library, PlayerProfile.CarModel));
            int color = Progression.OpenPaint(PlayerProfile.ColorIndex);
            visuals.SetColor(color >= 0 && color < NetworkPlayer.PaintColors.Length ? NetworkPlayer.PaintColors[color] : NetworkPlayer.SlotColors[0]);
        }

        // ================= Room =================

        void BuildRoom()
        {
            roomPanel = With(new VisualElement(), "panel", "room-panel", "anim-in", "anim-swoosh", "slide-right");
            roomTitle = Text("", "header");
            roomPanel.Add(roomTitle);
            // The code on a plate, to read out to friends; the button says when it's on the clipboard.
            roomCode = Text("", "room-code");
            var copy = Btn("Kopyala", null, "btn-small");
            copy.clicked += () =>
            {
                GUIUtility.systemCopyBuffer = SessionManager.Instance.RoomCode;
                copy.text = "Kopyalandı!";
                copy.schedule.Execute(() => copy.text = "Kopyala").ExecuteLater(1200);
            };
            roomCodeRow = With(Row(Text("ODA KODU", "room-code-caption"), roomCode, Spacer(), copy), "room-code-row");
            roomPanel.Add(roomCodeRow);
            roomVisibility = Text("", "muted");
            roomPanel.Add(roomVisibility);

            // The middle scrolls (four players, the modes and their rules, or the garage don't always fit).
            var body = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            roomPanel.Add(body);

            roomLobby = With(new VisualElement(), "page-body");
            body.Add(roomLobby);
            roomPlayersHeader = Text("", "section");
            roomLobby.Add(roomPlayersHeader);
            roomPlayers = new VisualElement();
            roomLobby.Add(roomPlayers);
            addBotButton = Btn("+ Bot Ekle", () => SessionManager.Instance.AddBot(), "btn-small");
            removeBotButton = Btn("− Bot Çıkar", () => SessionManager.Instance.RemoveBot(), "btn-small");
            roomBots = Row(addBotButton, removeBotButton);
            roomLobby.Add(roomBots);

            roomLobby.Add(Text("MİNİ OYUNLAR", "section"));
            roomModeLabel = Text("", "muted");
            roomLobby.Add(roomModeLabel);
            roomModeButtons = Row(Btn("Hepsini Ekle", () => GameManager.Instance.SetAllModes(true), "btn-small"),
                Btn("Hepsini Çıkar", () => GameManager.Instance.SetAllModes(false), "btn-small"));
            roomLobby.Add(roomModeButtons);
            roomModes = With(new VisualElement(), "mode-cards");
            roomLobby.Add(roomModes);
            roomModeInfo = Text("", "muted", "mode-info");
            roomLobby.Add(roomModeInfo);

            // The team modes' sizes, set before the match (cops against robbers 2-5, football 3-4...).
            roomRulesSection = new VisualElement();
            roomRulesSection.Add(Text("OYUN AYARLARI", "section"));
            roomRules = new VisualElement();
            roomRulesSection.Add(roomRules);
            roomLobby.Add(roomRulesSection);

            roomGarage = With(new VisualElement(), "page-body");
            body.Add(roomGarage);
            roomSettings = With(new VisualElement(), "page-body");
            body.Add(roomSettings);

            roomInfo = Text("", "muted");
            roomInfo.style.unityTextAlign = TextAnchor.MiddleCenter;
            roomPanel.Add(roomInfo);

            readyButton = Btn("Hazırım! (R)", () =>
            {
                if (NetworkPlayer.Local) NetworkPlayer.Local.ToggleReady();
            }, "btn-good");
            startButton = Btn("Maçı Başlat (F1)", () => GameManager.Instance.RequestStartMatch(), "btn-primary");
            roomHostButtons = Row(readyButton, startButton);
            readyButton.style.flexGrow = 1;
            startButton.style.flexGrow = 1;
            roomPanel.Add(roomHostButtons);

            roomGarageButton = Btn("Arabanı Seç", ToggleRoomGarage);
            var garageButton = roomGarageButton;
            garageButton.style.flexGrow = 1;
            inviteButton = Btn("Davet Et", () => SessionManager.Instance.InviteFriends());
            inviteButton.style.flexGrow = 1;
            leaveButton = Btn("Odadan Ayrıl", () => SessionManager.Instance.LeaveRoom(), "btn-danger");
            leaveButton.style.flexGrow = 1;
            roomPanel.Add(Row(garageButton, inviteButton, leaveButton));
            roomSettingsButton = Btn("Ayarlar", ToggleRoomSettings, "btn-small");
            roomPanel.Add(Row(roomSettingsButton, Btn("Paneli Gizle (Esc)", () => menuOpen = false, "btn-small")));
            root.Add(roomPanel);

            modeTip = With(new VisualElement(), "mode-tip", "anim-in", "pop");
            modeTip.pickingMode = PickingMode.Ignore;
            modeTipTitle = Text("", "mode-tip-title");
            modeTipText = Text("", "mode-tip-text");
            modeTip.Add(modeTipTitle);
            modeTip.Add(modeTipText);
            foreach (var e in modeTip.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            Show(modeTip, false);
            root.Add(modeTip);

            roomHint = With(new VisualElement(), "room-hint", "anim-in", "slide-right");
            roomHintCode = Text("", "hud-text");
            roomHintCode.style.fontSize = 24;
            roomHint.Add(roomHintCode);
            var hintKeys = Text(KeyHints("Esc: Oda menüsü   ·   R: Hazır   ·   Enter: Sohbet"), "hud-text", "muted");
            hintKeys.style.fontSize = 20;
            roomHint.Add(hintKeys);
            root.Add(roomHint);
        }

        // The garage takes the place of the players and modes (and back), so the panel never has to hold both.
        void ToggleRoomGarage()
        {
            roomGarageOpen = !roomGarageOpen;
            roomSettingsOpen = false;
            roomGarage.Clear();
            if (roomGarageOpen) roomGarage.Add(BuildGarage());
            PlayIn(roomGarageOpen ? roomGarage : roomLobby);
        }

        /// <summary>The settings in place of the players and modes (each player's car volume is handy here).</summary>
        void ToggleRoomSettings()
        {
            roomSettingsOpen = !roomSettingsOpen;
            roomGarageOpen = false;
            roomSettings.Clear();
            if (roomSettingsOpen) BuildSettings(roomSettings, withControls: false);
            PlayIn(roomSettingsOpen ? roomSettings : roomLobby);
        }

        void ShowRoomPage()
        {
            Show(roomLobby, !roomGarageOpen && !roomSettingsOpen);
            Show(roomGarage, roomGarageOpen);
            Show(roomSettings, roomSettingsOpen);
            roomGarageButton.text = roomGarageOpen ? "Odaya Dön" : "Arabanı Seç";
            roomSettingsButton.text = roomSettingsOpen ? "Odaya Dön" : "Ayarlar";
        }

        void RefreshRoom(SessionManager session, GameManager gm)
        {
            ShowRoomPage();
            SetText(roomTitle, session.RoomName ?? "Oda");
            SetText(roomCode, session.RoomCode);
            bool solo = session.Mode == SessionMode.Solo;
            Show(roomCodeRow, !solo);
            SetText(roomVisibility, solo ? "Botlara karşı oynuyorsun. Modu seç ve başlat!"
                : session.Mode == SessionMode.LocalTest ? "Yerel oda (IP ile katılım)"
                : session.RoomIsPublic ? "Herkese açık oda" : "Gizli oda (kodla katılım)");
            Show(roomBots, session.IsHost);
            addBotButton.SetEnabled(session.CanAddBot);
            removeBotButton.SetEnabled(session.BotCount > 0);
            SetText(roomPlayersHeader, $"OYUNCULAR {gm.Players.Count}/{session.MaxPlayers}");

            // The ping in steps of 20 ms, so the list is not rebuilt for every millisecond.
            string signature = string.Join("|", gm.Players.Select(p => $"{p.NetworkObjectId}:{p.DisplayName}:{p.IsReady}:{p.Color}:{p.IsBot}:{p.Ping / 20}"))
                               + session.IsHost + session.MaxPlayers;
            if (signature != playersSignature)
            {
                // Someone just got ready (not the rows of a room just joined): their row lights up green, with a chime.
                bool known = playersSignature != null;
                playersSignature = signature;
                bool newlyReady = false;
                roomPlayers.Clear();
                // Eight rows fit when each is a little slimmer; the free places are one line, not a row each.
                bool crowded = gm.Players.Count > 4;
                foreach (var player in gm.Players)
                {
                    var row = With(PlayerRow(session, player), "list-row");
                    row.EnableInClassList("list-row--compact", crowded);
                    row.EnableInClassList("list-row--ready", player.IsReady);
                    if (player.IsReady && known && !readyShown.Contains(player.NetworkObjectId))
                    {
                        Flash(row, "list-row--flash", 220);
                        newlyReady = true;
                        if (player != NetworkPlayer.Local) feed.Push(player.DisplayName, "hazır!", player.Color);
                    }
                    roomPlayers.Add(row);
                }
                readyShown.Clear();
                foreach (var player in gm.Players)
                    if (player.IsReady) readyShown.Add(player.NetworkObjectId);
                if (newlyReady) SoundBank.Play2D(SoundBank.UiReady, 0.55f);
                int free = session.MaxPlayers - gm.Players.Count;
                if (free > 0) roomPlayers.Add(Text(free == 1 ? "1 boş yer" : $"{free} boş yer", "muted", "free-slots"));
            }

            RefreshRoomModes(session, gm);
            RefreshRoomRules(session, gm);

            var local = NetworkPlayer.Local;
            Show(readyButton, !solo);
            readyButton.SetEnabled(local);
            readyButton.text = local && local.IsReady ? "Hazır değilim (R)" : "Hazırım! (R)";
            Show(startButton, session.IsHost);
            startButton.SetEnabled(gm.CanStartMatch);
            SetText(roomInfo, gm.EnabledModeCount == 0 ? session.IsHost ? "Oynanacak en az bir oyun seç." : "Host'un oyun seçmesi bekleniyor..."
                : solo ? "Maçı Başlat'a bas (ya da F1)."
                : session.IsHost
                ? gm.CanStartMatch ? "Herkes hazır, başlatabilirsin!"
                : gm.Players.Count < gm.MinPlayersToStart ? $"En az {gm.MinPlayersToStart} oyuncu gerekli." : "Herkes hazır olunca başlatabilirsin."
                : "Host'un maçı başlatması bekleniyor...");
            Show(inviteButton, session.Mode == SessionMode.Steam);
            leaveButton.text = solo ? "Ana Menü" : session.IsHost ? "Odayı Kapat" : "Odadan Ayrıl";

            int ready = gm.Players.Count(p => p.IsReady);
            SetText(roomHintCode, solo ? $"Tek oyuncu   ·   {session.BotCount} bot"
                : $"Oda kodu: <color=#FFD24D>{session.RoomCode}</color>   ·   {gm.Players.Count}/{session.MaxPlayers} oyuncu, {ready} hazır");
        }

        // ---------- The match's mini games: every mode in or out (a red cross), all or none ----------

        void RefreshRoomModes(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            string modes = string.Concat(Enumerable.Range(0, gm.Modes.Count).Select(i => gm.IsModeEnabled(i) ? "1" : "0")) + host;
            if (modes == modesSignature) return;
            modesSignature = modes;
            int chosen = gm.EnabledModeCount, total = gm.Modes.Count;
            Show(roomModeButtons, host);
            roomModeLabel.text = chosen == 0
                ? host ? "Hiç oyun seçili değil: oynamak istediklerine tıkla." : "Host henüz oyun seçmedi."
                : host ? $"{chosen}/{total} oyun seçili   ·   çıkarmak ya da geri eklemek için oyuna tıkla"
                : $"Host'un seçtiği oyunlar: {chosen}/{total}";
            roomModeInfo.text = chosen == 1
                ? gm.Modes[Enumerable.Range(0, total).First(gm.IsModeEnabled)].Instructions
                : "Seçili oyunlar karışık sırayla oynanır: hepsi birer kez gelmeden hiçbiri tekrar gelmez, aynı oyun üst üste gelmez.";
            roomModes.Clear();
            Show(modeTip, false); // its card is gone
            for (int i = 0; i < total; i++) roomModes.Add(ModeChip(gm, i, host));
        }

        /// <summary>
        /// One mini game in the list: its logo over its name, a card of fixed size (the name wraps inside it instead of
        /// spilling out). Left out, it stays where it is, dimmed, with a red cross over the logo.
        /// </summary>
        Button ModeChip(GameManager gm, int index, bool host)
        {
            var mode = gm.Modes[index];
            bool on = gm.IsModeEnabled(index);
            var card = With(new Button(host ? () => GameManager.Instance.ToggleMode(index) : null) { focusable = false }, "mode-card");
            card.EnableInClassList("mode-card--on", on);
            card.EnableInClassList("mode-card--off", !on);
            card.EnableInClassList("mode-card--readonly", !host);
            card.RegisterCallback<PointerEnterEvent>(_ => ShowModeTip(card, mode));
            card.RegisterCallback<PointerLeaveEvent>(_ => Show(modeTip, false));

            var logo = With(new VisualElement(), "mode-logo");
            var icon = ModeIcon(mode);
            if (icon) logo.style.backgroundImage = icon;
            else logo.Add(With(new Label(mode.DisplayName.Substring(0, 1)), "mode-logo-letter"));
            if (!on) logo.Add(Cross());
            card.Add(logo);
            card.Add(With(new Label(mode.DisplayName), "mode-name"));
            foreach (var child in card.Query<VisualElement>().ToList())
                if (child != card) child.pickingMode = PickingMode.Ignore;
            return card;
        }

        static readonly Dictionary<Type, Texture2D> ModeIcons = new();

        /// <summary>A mode's logo (Resources/ModeIcons/{its class}, drawn by ArtSource/UI/mode_icons.py), or null.</summary>
        static Texture2D ModeIcon(Modes.GameMode mode)
        {
            var type = mode.GetType();
            if (!ModeIcons.TryGetValue(type, out var icon))
                ModeIcons[type] = icon = Resources.Load<Texture2D>($"ModeIcons/{type.Name}");
            return icon;
        }

        /// <summary>The box beside a mode's card: its name in its colour and its rules, left of the room panel's cards.</summary>
        void ShowModeTip(VisualElement card, Modes.GameMode mode)
        {
            modeTipTitle.text = mode.DisplayName;
            modeTipText.text = mode.Instructions;
            var (_, accent) = ModeCard.LookOf(mode);
            modeTipTitle.style.color = accent;
            modeTip.style.borderTopColor = accent;
            var at = root.WorldToLocal(card.worldBound.position);
            modeTip.style.width = ModeTipWidth;
            modeTip.style.left = at.x - ModeTipWidth - 16f;
            // Low on the screen it hangs up from the card's bottom instead, so it never runs off the edge.
            if (at.y > root.layout.height * 0.55f)
            {
                modeTip.style.top = StyleKeyword.Auto;
                modeTip.style.bottom = root.layout.height - (at.y + card.layout.height);
            }
            else
            {
                modeTip.style.top = at.y;
                modeTip.style.bottom = StyleKeyword.Auto;
            }
            Show(modeTip, true);
        }

        /// <summary>A red cross over a left-out mode, drawn (two bars) rather than a glyph the font may lack.</summary>
        static VisualElement Cross()
        {
            var cross = With(new VisualElement(), "cross");
            cross.pickingMode = PickingMode.Ignore;
            foreach (float angle in new[] { 32f, -32f })
            {
                var bar = With(new VisualElement(), "cross-bar");
                bar.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
                bar.pickingMode = PickingMode.Ignore;
                cross.Add(bar);
            }
            return cross;
        }

        // ---------- Game settings: every car's boost, the team modes' sizes ----------

        void RefreshRoomRules(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            int players = gm.Players.Count;
            var rules = gm.Rules;
            bool cops = Enabled<Modes.CopsAndRobbersMode>(gm), football = Enabled<Modes.FootballMode>(gm),
                flags = Enabled<Modes.CaptureTheFlagMode>(gm), sumo = Enabled<Modes.SumoMode>(gm),
                hunt = Enabled<Modes.NightHuntMode>(gm), traffic = Enabled<Modes.TrafficHuntMode>(gm), kings = Enabled<Modes.KingCarMode>(gm),
                paint = Enabled<Modes.PaintMode>(gm), derby = Enabled<Modes.DerbyMode>(gm), hill = Enabled<Modes.KingOfTheHillMode>(gm);
            bool bots = session.BotCount > 0 || session.Mode == SessionMode.Solo;
            string signature = $"{host}:{players}:{rules.Cops}:{rules.FootballRed}:{rules.FlagRed}:{rules.SumoTeams}:{rules.SumoRed}:" +
                               $"{rules.BoostPower}:{rules.BoostDelay}:{rules.BoostRefill}:{rules.Creatures}:{rules.MuffleSeconds}:" +
                               $"{rules.MuffleRefill}:{rules.Chasers}:{rules.Traffic}:{rules.KingRed}:{cops}{football}{flags}{sumo}{hunt}{traffic}{kings}" +
                               $"{paint}{derby}{hill}{bots}:{rules.GetHashCode()}";
            if (signature == rulesSignature) return;
            rulesSignature = signature;
            roomRules.Clear();
            Show(roomRulesSection, true); // the boost is in every game

            // The match: how many points it takes, how long a round runs, the tie-break final and the twists.
            int points = gm.PointsToWin;
            roomRules.Add(StepRow("ŞAMPİYONLUK PUANI", $"{points} puana ulaşan şampiyon", host,
                points > MatchRules.MinPoints, points < MatchRules.MaxPoints,
                step => EditRules((ref MatchRules r) => r.Points = (byte)Mathf.Clamp(points + step * MatchRules.PointsStep, MatchRules.MinPoints, MatchRules.MaxPoints)),
                rules.Points == 0, () => EditRules((ref MatchRules r) => r.Points = 0)));
            int length = rules.RoundTimePercent;
            roomRules.Add(StepRow("TUR SÜRESİ", length == MatchRules.DefaultRoundTime ? "Normal" : $"%{length}", host,
                length > MatchRules.MinRoundTime, length < MatchRules.MaxRoundTime,
                step => EditRules((ref MatchRules r) => r.RoundTime = (byte)Mathf.Clamp(length + step * MatchRules.RoundTimeStep, MatchRules.MinRoundTime, MatchRules.MaxRoundTime)),
                length == MatchRules.DefaultRoundTime, () => EditRules((ref MatchRules r) => r.RoundTime = 0)));
            roomRules.Add(ChoiceRow("EŞİTLİKTE FİNAL", new[] { "Final turu", "Hepsi şampiyon" }, rules.NoFinal ? 1 : 0, host,
                i => EditRules((ref MatchRules r) => r.NoFinal = i == 1)));
            roomRules.Add(ChoiceRow("MUTATÖR TURLARI", new[] { "Kapalı", "Ara sıra", "Her tur" }, (int)rules.MutatorRate, host,
                i => EditRules((ref MatchRules r) => r.Mutators = (byte)i)));
            roomRules.Add(ChoiceRow("GERİDE KALANA YARDIM", new[] { "Kapalı", "Açık" }, rules.CatchUp ? 1 : 0, host,
                i => EditRules((ref MatchRules r) => r.CatchUp = i == 1)));
            roomRules.Add(ChoiceRow("ELENENLERİN DRONE'U", new[] { "Kapalı", "Açık" }, rules.NoChaos ? 0 : 1, host,
                i => EditRules((ref MatchRules r) => r.NoChaos = i == 0)));
            roomRules.Add(ChoiceRow("TUR ARASI OYLAMA", new[] { "Kapalı", "Sadece mod", "Mod + intikam" },
                rules.Votes switch { MatchRules.RoundVoteRule.Off => 0, MatchRules.RoundVoteRule.ModesOnly => 1, _ => 2 }, host,
                i => EditRules((ref MatchRules r) => r.VoteRule = (byte)(i == 0 ? MatchRules.RoundVoteRule.Off : i == 1 ? MatchRules.RoundVoteRule.ModesOnly : MatchRules.RoundVoteRule.ModesAndRevenge))));
            if (bots)
                roomRules.Add(ChoiceRow("BOT ZORLUĞU", new[] { "Kolay", "Normal", "Zor" },
                    rules.Bots switch { MatchRules.BotDifficulty.Easy => 0, MatchRules.BotDifficulty.Hard => 2, _ => 1 }, host,
                    i => EditRules((ref MatchRules r) => r.BotLevel = (byte)(i == 0 ? MatchRules.BotDifficulty.Easy : i == 2 ? MatchRules.BotDifficulty.Hard : MatchRules.BotDifficulty.Normal))));

            // The boost, for every car in every game.
            roomRules.Add(StepRow("BOOST GÜCÜ", $"%{rules.BoostPowerPercent}", host,
                rules.BoostPowerPercent > MatchRules.MinBoostPower, rules.BoostPowerPercent < MatchRules.MaxBoostPower,
                step => EditRules((ref MatchRules r) => r.SetBoostPower(r.BoostPowerPercent + step * MatchRules.BoostPowerStep)),
                rules.BoostPowerPercent == MatchRules.DefaultBoostPower, () => EditRules((ref MatchRules r) => r.BoostPower = 0)));
            int wait = rules.BoostDelaySeconds;
            roomRules.Add(StepRow("BOOST SONRASI BEKLEME", wait == 0 ? "Beklemeden dolar" : $"Son kullanımdan {wait} sn sonra dolar", host,
                wait > 0, wait < MatchRules.MaxBoostDelay,
                step => EditRules((ref MatchRules r) => r.SetBoostDelay(r.BoostDelaySeconds + step)),
                wait == MatchRules.DefaultBoostDelay, () => EditRules((ref MatchRules r) => r.BoostDelay = 0)));
            var refill = With(new VisualElement(), "rule-row");
            refill.Add(Text("BOOST DOLUM HIZI", "rule-title"));
            var speeds = new[] { (MatchRules.BoostRefillSpeed.Slow, "Yavaş"), (MatchRules.BoostRefillSpeed.Medium, "Orta"), (MatchRules.BoostRefillSpeed.Fast, "Hızlı") };
            if (host)
            {
                var chips = With(new VisualElement(), "chips");
                foreach (var (speed, label) in speeds)
                {
                    var chip = Btn(label, () => EditRules((ref MatchRules r) => r.BoostRefill = (byte)speed), "chip");
                    chip.EnableInClassList("chip--active", rules.Refill == speed);
                    chips.Add(chip);
                }
                refill.Add(chips);
            }
            else refill.Add(Text(speeds.First(sp => sp.Item1 == rules.Refill).Item2, "rule-value"));
            roomRules.Add(refill);

            if (hunt)
            {
                roomRules.Add(TeamRow("GECE AVI", "Yaratık", "Saklanan", rules.Creatures, rules.CreatureCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.Creatures = v)));
                int shut = rules.MuffleSecondsValue, fill = rules.MuffleRefillValue;
                roomRules.Add(StepRow("EGZOZ KAPALI KALABİLME", $"En fazla {shut} sn", host,
                    shut > MatchRules.MinMuffleSeconds, shut < MatchRules.MaxMuffleSeconds,
                    step => EditRules((ref MatchRules r) => r.MuffleSeconds = (byte)Mathf.Clamp(r.MuffleSecondsValue + step, MatchRules.MinMuffleSeconds, MatchRules.MaxMuffleSeconds)),
                    shut == MatchRules.DefaultMuffleSeconds, () => EditRules((ref MatchRules r) => r.MuffleSeconds = 0)));
                roomRules.Add(StepRow("EGZOZ HAKKININ DOLMASI", $"Boştan {fill} sn'de dolar", host,
                    fill > MatchRules.MinMuffleRefill, fill < MatchRules.MaxMuffleRefill,
                    step => EditRules((ref MatchRules r) => r.MuffleRefill = (byte)Mathf.Clamp(r.MuffleRefillValue + step * MatchRules.MuffleRefillStep, MatchRules.MinMuffleRefill, MatchRules.MaxMuffleRefill)),
                    fill == MatchRules.DefaultMuffleRefill, () => EditRules((ref MatchRules r) => r.MuffleRefill = 0)));
            }
            if (traffic)
            {
                roomRules.Add(TeamRow("TRAFİKTE SAKLAMBAÇ", "Polis", "Kaçak", rules.Chasers, rules.ChaserCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.Chasers = v)));
                var density = With(new VisualElement(), "rule-row");
                density.Add(Text("TRAFİK YOĞUNLUĞU", "rule-title"));
                var levels = new[] { (MatchRules.TrafficLevel.Light, "Az"), (MatchRules.TrafficLevel.Medium, "Orta"), (MatchRules.TrafficLevel.Heavy, "Yoğun") };
                if (host)
                {
                    var chips = With(new VisualElement(), "chips");
                    foreach (var (level, label) in levels)
                    {
                        var chip = Btn(label, () => EditRules((ref MatchRules r) => r.Traffic = (byte)level), "chip");
                        chip.EnableInClassList("chip--active", rules.TrafficDensity == level);
                        chips.Add(chip);
                    }
                    density.Add(chips);
                }
                else density.Add(Text(levels.First(l => l.Item1 == rules.TrafficDensity).Item2, "rule-value"));
                roomRules.Add(density);
            }
            if (cops)
                roomRules.Add(TeamRow("HIRSIZ POLİS", "Polis", "Hırsız", rules.Cops, rules.CopCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.Cops = v; GameManager.Instance.SetRules(r); }));
            if (football)
            {
                roomRules.Add(TeamRow("FUTBOL", "Kırmızı", "Mavi", rules.FootballRed, rules.FootballRedCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.FootballRed = v; GameManager.Instance.SetRules(r); }));
                int goals = rules.GoalsValue(gm.Modes.OfType<Modes.FootballMode>().Select(f => f.OwnGoalsToWin).DefaultIfEmpty(2).First());
                roomRules.Add(StepRow("FUTBOL: TURU KAZANDIRAN GOL", goals == 1 ? "İlk gol kazanır" : $"{goals} gol", host,
                    goals > MatchRules.MinGoals, goals < MatchRules.MaxGoals,
                    step => EditRules((ref MatchRules r) => r.Goals = (byte)Mathf.Clamp(goals + step, MatchRules.MinGoals, MatchRules.MaxGoals)),
                    rules.Goals == 0, () => EditRules((ref MatchRules r) => r.Goals = 0)));
            }
            if (kings)
                roomRules.Add(TeamRow("KRAL ARABASI", "Kırmızı", "Mavi", rules.KingRed, rules.KingRedCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.KingRed = v)));
            if (flags)
                roomRules.Add(TeamRow("BAYRAK KAPMA", "Kırmızı", "Mavi", rules.FlagRed, rules.FlagRedCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.FlagRed = v; GameManager.Instance.SetRules(r); }));
            if (sumo)
            {
                var row = With(new VisualElement(), "rule-row");
                row.Add(Text("SUMO", "rule-title"));
                if (host)
                {
                    var solo = Btn("Herkes tek", () => SetSumoTeams(false), "chip");
                    var teams = Btn("Takımlı", () => SetSumoTeams(true), "chip");
                    solo.EnableInClassList("chip--active", !rules.SumoTeams);
                    teams.EnableInClassList("chip--active", rules.SumoTeams);
                    row.Add(With(Row(solo, teams), "chips"));
                }
                else row.Add(Text(rules.SumoTeams ? "Takımlı" : "Herkes tek başına", "rule-value"));
                roomRules.Add(row);
                if (rules.SumoTeams)
                    roomRules.Add(TeamRow("TAKIM SUMO", "Kırmızı", "Mavi", rules.SumoRed, rules.SumoRedCount(players), players, host,
                        v => { var r = GameManager.Instance.Rules; r.SumoRed = v; GameManager.Instance.SetRules(r); }));
            }
            if (paint)
            {
                roomRules.Add(ChoiceRow("BOYA SAVAŞI", new[] { "Herkes tek", "Takımlı" }, rules.PaintTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.PaintTeams = i == 1)));
                if (rules.PaintTeams)
                    roomRules.Add(TeamRow("TAKIM BOYA", "Kırmızı", "Mavi", rules.PaintRed, rules.PaintRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.PaintRed = v)));
            }
            if (derby)
            {
                roomRules.Add(ChoiceRow("DEMOLITION DERBY", new[] { "Herkes tek", "Takımlı" }, rules.DerbyTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.DerbyTeams = i == 1)));
                if (rules.DerbyTeams)
                    roomRules.Add(TeamRow("TAKIM DERBY", "Kırmızı", "Mavi", rules.DerbyRed, rules.DerbyRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.DerbyRed = v)));
            }
            if (hill)
            {
                roomRules.Add(ChoiceRow("TAÇ KAPMA", new[] { "Herkes tek", "Takımlı" }, rules.HillTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.HillTeams = i == 1)));
                if (rules.HillTeams)
                    roomRules.Add(TeamRow("TAKIM TAÇ", "Kırmızı", "Mavi", rules.HillRed, rules.HillRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.HillRed = v)));
            }
        }

        /// <summary>A setting with a few named choices: chips for the host (the one in use lit), its name for a guest.</summary>
        static VisualElement ChoiceRow(string title, string[] labels, int active, bool host, Action<int> pick)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(title, "rule-title"));
            if (!host)
            {
                row.Add(Text(labels[Mathf.Clamp(active, 0, labels.Length - 1)], "rule-value"));
                return row;
            }
            var chips = With(new VisualElement(), "chips");
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var chip = Btn(labels[i], () => pick(index), "chip");
                chip.EnableInClassList("chip--active", i == active);
                chips.Add(chip);
            }
            row.Add(chips);
            return row;
        }

        /// <summary>Host: one change to the game settings.</summary>
        delegate void RulesEdit(ref MatchRules rules);

        static void EditRules(RulesEdit edit)
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            var r = gm.Rules;
            edit(ref r);
            gm.SetRules(r);
        }

        /// <summary>
        /// A setting stepped with − and +: its value in the middle; "Varsayılan" puts back the game's own (lit while it
        /// is in use). A guest sees the value alone.
        /// </summary>
        static VisualElement StepRow(string title, string value, bool host, bool canLess, bool canMore, Action<int> step,
            bool isDefault, Action reset)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(title, "rule-title"));
            var shown = Text(value, "rule-value", "grow");
            if (!host)
            {
                row.Add(shown);
                return row;
            }
            var less = Btn("−", () => step(-1), "btn-small", "stepper");
            var more = Btn("+", () => step(1), "btn-small", "stepper");
            var standard = Btn("Varsayılan", reset, "chip");
            less.SetEnabled(canLess);
            more.SetEnabled(canMore);
            standard.EnableInClassList("chip--active", isDefault);
            row.Add(Row(less, shown, more, standard));
            return row;
        }

        static void SetSumoTeams(bool teams)
        {
            var r = GameManager.Instance.Rules;
            r.SumoTeams = teams;
            GameManager.Instance.SetRules(r);
        }

        static bool Enabled<T>(GameManager gm) where T : Modes.GameMode
        {
            for (int i = 0; i < gm.Modes.Count; i++)
                if (gm.Modes[i] is T) return gm.IsModeEnabled(i);
            return false;
        }

        /// <summary>
        /// One team mode's split: "Polis 2 - 5 Hırsız"; the host steps the first team's size (the second is the rest)
        /// or leaves it to the game (half each). The size counts the room as it is now and follows it as players come
        /// and go.
        /// </summary>
        static VisualElement TeamRow(string title, string first, string second, byte setting, int count, int players, bool host, Action<byte> set)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(title, "rule-title"));
            string split = players < 2 ? "En az 2 oyuncu gerekli" : $"{first} {count}  –  {players - count} {second}";
            var value = Text(split + (setting == 0 && players >= 2 ? "   (otomatik)" : ""), "rule-value", "grow");
            if (!host)
            {
                row.Add(value);
                return row;
            }
            var less = Btn("−", () => set((byte)Mathf.Max(1, count - 1)), "btn-small", "stepper");
            var more = Btn("+", () => set((byte)Mathf.Min(players - 1, count + 1)), "btn-small", "stepper");
            var auto = Btn("Otomatik", () => set(0), "chip");
            less.SetEnabled(players >= 2 && count > 1);
            more.SetEnabled(players >= 2 && count < players - 1);
            auto.EnableInClassList("chip--active", setting == 0);
            row.Add(Row(less, value, more, auto));
            return row;
        }

        VisualElement PlayerRow(SessionManager session, NetworkPlayer player)
        {
            var dot = With(new VisualElement(), "dot");
            dot.style.backgroundColor = player.Color;
            var name = Text(player.DisplayName, "grow", "ellipsis");
            name.style.color = player.TextColor;
            var row = With(Row(dot, name), "player-row");
            row.style.borderLeftColor = player.Color;
            if (player.IsHostPlayer && session.Mode != SessionMode.Solo) row.Add(Text("HOST", "tag", "tag-host"));
            if (player == NetworkPlayer.Local) row.Add(Text("SEN", "tag", "tag-you"));
            if (player.IsBot) row.Add(Text("BOT", "tag"));
            else if (session.Mode != SessionMode.Solo)
            {
                // Its connection to the host (the host's own player has none).
                if (!player.IsHostPlayer && player.Ping > 0)
                    row.Add(Text($"{player.Ping} ms", "tag", player.Ping > 150 ? "tag-bad" : "muted"));
                row.Add(Text(player.IsReady ? "HAZIR" : "bekliyor", "tag", player.IsReady ? "tag-ready" : "muted"));
            }
            if (session.IsHost && player.IsBot)
            {
                var bot = player;
                row.Add(Btn("Çıkar", () => SessionManager.Instance.RemoveBot(bot), "btn-small", "btn-danger"));
            }
            else if (session.IsHost && !player.IsHostPlayer)
            {
                ulong id = player.OwnerClientId;
                row.Add(Btn("At", () => SessionManager.Instance.Kick(id), "btn-small", "btn-danger"));
            }
            return row;
        }

        // ================= Pause =================

        void BuildPause()
        {
            pausePanel = With(new VisualElement(), "panel", "center-panel", "anim-in", "anim-swoosh", "pop");
            var title = Text("DURAKLATILDI", "title");
            pausePanel.Add(title);
            pausePanel.Add(Text("Maç devam ediyor, araban duruyor.", "muted"));
            pausePanel.Add(With(new VisualElement(), "gap"));
            pauseButtons = new VisualElement();
            pauseButtons.Add(Btn("Devam (Esc)", () => menuOpen = false, "btn-primary"));
            pauseButtons.Add(Btn("Ayarlar", () => ShowPauseSettings(true)));
            // The host ends the match for everyone (back to the room); a guest can only leave.
            pauseLeaveButton = Btn("Odadan Ayrıl", () =>
            {
                var session = SessionManager.Instance;
                var gm = GameManager.Instance;
                if (session && session.IsHost && gm && gm.IsSpawned) gm.RequestEndMatch();
                else if (session) session.LeaveRoom();
            }, "btn-danger");
            pauseButtons.Add(pauseLeaveButton);
            pausePanel.Add(pauseButtons);

            // The settings tab: the volumes (each player's car too) and the limiter's sound, mid-match.
            var settings = new VisualElement();
            var scroll = With(new ScrollView(ScrollViewMode.Vertical), "pause-settings");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            settings.Add(scroll);
            settings.Add(Btn("◀  Geri", () => ShowPauseSettings(false), "btn-small"));
            pausePanel.Add(settings);
            pauseSettings = settings;
            pauseSettingsScroll = scroll;
            Show(pauseSettings, false);
            root.Add(pausePanel);
        }

        ScrollView pauseSettingsScroll;

        void ShowPauseSettings(bool open)
        {
            pauseSettingsOpen = open;
            pauseSettingsScroll.Clear();
            if (open) BuildSettings(pauseSettingsScroll, withControls: false);
            Show(pauseButtons, !open);
            Show(pauseSettings, open);
        }

        // ================= Room chat =================

        /// <summary>The room's chat, bottom left: the last lines said and a line to type in (Enter to open and send).</summary>
        void BuildChat()
        {
            chatPanel = With(new VisualElement(), "chat-panel");
            chatList = With(new ScrollView(ScrollViewMode.Vertical), "chat-list");
            chatList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            chatPanel.Add(chatList);
            chatInput = With(new TextField { maxLength = RoomChat.MaxLength }, "chat-input");
            chatInput.textEdition.placeholder = "Sohbet... (Enter)";
            chatInput.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter)) return;
                if (NetworkPlayer.Local) NetworkPlayer.Local.SendChat(chatInput.value);
                chatInput.value = string.Empty;
                CloseChat();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            chatPanel.Add(chatInput);
            root.Add(chatPanel);
        }

        bool ChatFocused
        {
            get
            {
                var focused = chatInput?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == chatInput || chatInput.Contains(focused));
            }
        }

        void CloseChat()
        {
            chatInput.Blur();
            chatClosedFrame = Time.frameCount;
        }

        void RefreshChat()
        {
            Show(chatPanel, view == View.Room);
            if (!chatDirty || view != View.Room) return;
            chatDirty = false;
            chatList.Clear();
            foreach (var line in RoomChat.Lines)
            {
                if (line.IsNotice)
                {
                    var notice = Text(line.Text, "chat-text", "chat-notice");
                    notice.style.color = line.Color;
                    chatList.Add(With(Row(notice), "chat-line"));
                    continue;
                }
                var name = Text(line.Name + ":", "chat-name");
                name.style.color = line.Color;
                name.enableRichText = false; // player names too
                var said = Text(line.Text, "chat-text");
                said.enableRichText = false; // what players type is shown as typed
                chatList.Add(With(Row(name, said), "chat-line"));
            }
            chatList.schedule.Execute(() => chatList.scrollOffset = new Vector2(0f, float.MaxValue));
        }

        // ================= Results (match end) =================

        void BuildResults()
        {
            resultsPanel = With(new VisualElement(), "panel", "results-panel", "anim-in", "anim-swoosh", "pop");
            resultsTitle = Text("", "title");
            resultsPanel.Add(resultsTitle);
            resultsRows = new VisualElement();
            resultsPanel.Add(resultsRows);

            resultsXp = With(new VisualElement(), "level-block", "results-xp");
            var head = With(new VisualElement(), "level-head");
            resultsLevel = Text("", "level-number");
            resultsXpNote = Text("", "level-xp");
            head.Add(resultsLevel);
            head.Add(resultsXpNote);
            resultsXp.Add(head);
            var bar = With(new VisualElement(), "level-bar");
            resultsXpFill = With(new VisualElement(), "level-fill");
            bar.Add(resultsXpFill);
            resultsXp.Add(bar);
            resultsGains = With(new VisualElement(), "xp-gains");
            resultsXp.Add(resultsGains);
            resultsUnlocked = Text("", "level-up");
            resultsXp.Add(resultsUnlocked);
            resultsPanel.Add(resultsXp);

            resultsSummary = new VisualElement();
            resultsPanel.Add(resultsSummary);
            resultsFooter = Text("", "muted");
            resultsFooter.style.unityTextAlign = TextAnchor.MiddleCenter;
            resultsFooter.style.marginTop = 12;
            resultsPanel.Add(resultsFooter);
            root.Add(resultsPanel);
        }

        // The round's twist where nobody misses it: a banner under 3-2-1 that throbs with every number and stays a
        // moment into the round, then a chip under the clock for the rest of it.
        void RefreshTwist(GameManager gm, bool inMatch, GameState state, bool card)
        {
            bool playing = inMatch && state == GameState.Playing;
            if (playing && !wasPlaying) twistSince = Time.unscaledTime;
            wasPlaying = playing;
            var twist = inMatch && gm ? gm.Mutator : RoundMutator.None;
            bool twisted = twist != RoundMutator.None && inMatch && state is GameState.Countdown or GameState.Playing;
            float intoRound = playing ? Time.unscaledTime - twistSince : 0f;
            bool banner = twisted && !card && (state == GameState.Countdown || intoRound < TwistBannerAfterStart);
            Show(twistBanner, banner);
            Show(twistChip, twisted && playing && !banner);
            if (!twisted) return;

            string name = GameManager.MutatorTitle(twist);
            SetText(twistName, name);
            SetText(twistHint, GameManager.MutatorHint(twist));
            SetText(twistChip, $"MUTATÖR: {name}");
            if (!banner) return;
            float pulse;
            if (state == GameState.Countdown)
            {
                // With every number of 3-2-1, a beat.
                float left = gm.StateTimeRemaining;
                float beat = Mathf.Clamp01((left - Mathf.Floor(left) - 0.75f) / 0.25f);
                pulse = 1f + 0.12f * beat * beat;
                twistBanner.style.opacity = 1f;
            }
            else
            {
                pulse = 1f + 0.03f * Mathf.Sin(intoRound * 10f);
                twistBanner.style.opacity = Mathf.Clamp01((TwistBannerAfterStart - intoRound) / 0.5f);
            }
            twistBanner.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
        }

        // The match's XP (Progression): the bar fills from where the match began to now, a level at a time, and every
        // level it passes says so - with a fanfare and what it opened.
        void RefreshResultsXp()
        {
            int start = Progression.MatchStartXp, now = Progression.Xp;
            var local = NetworkPlayer.Local;
            bool earned = local && !local.IsBot && now > start && Progression.MatchGains.Count > 0;
            Show(resultsXp, earned);
            if (!earned) return;
            if (resultsXpSince < 0f)
            {
                resultsXpSince = Time.unscaledTime;
                resultsShownLevel = Progression.LevelAt(start);
                resultsUnlocked.text = string.Empty;
                Show(resultsUnlocked, false);
                resultsGainsSignature = null;
            }

            string gainsSignature = string.Join("|", Progression.MatchGains.Select(g => $"{g.reason}:{g.xp}"));
            if (gainsSignature != resultsGainsSignature)
            {
                resultsGainsSignature = gainsSignature;
                resultsGains.Clear();
                foreach (var (reason, xp) in Progression.MatchGains)
                {
                    var row = With(new VisualElement(), "xp-gain");
                    row.Add(Text(reason, "xp-gain-name"));
                    row.Add(Text($"+{xp}", "xp-gain-value"));
                    resultsGains.Add(row);
                }
            }

            // A moment for the panel to come in (and the match's own XP to be counted), then the bar runs.
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - resultsXpSince - 0.8f) / 2.4f));
            int shown = Mathf.RoundToInt(Mathf.Lerp(start, now, t));
            int level = Progression.LevelAt(shown);
            if (level > resultsShownLevel)
            {
                var opened = new List<string>();
                for (int l = Progression.LevelAt(start) + 1; l <= level; l++)
                    opened.AddRange(Progression.OpenedAt(l).Select(u => u.Name));
                resultsShownLevel = level;
                resultsUnlocked.text = opened.Count > 0 ? $"SEVİYE ATLADIN!  Açıldı: {string.Join(", ", opened)}" : "SEVİYE ATLADIN!";
                Show(resultsUnlocked, true);
                resultsXp.AddToClassList("results-xp--up");
                resultsXp.schedule.Execute(() => resultsXp.RemoveFromClassList("results-xp--up")).ExecuteLater(400);
                SoundBank.Play2D(SoundBank.Fanfare, 0.55f);
            }
            SetText(resultsLevel, $"SEVİYE {level}");
            SetText(resultsXpNote, $"+{shown - start} XP");
            resultsXpFill.style.width = Length.Percent(Progression.LevelProgress(shown) * 100f);
        }

        void RefreshResults(GameManager gm)
        {
            RefreshResultsXp();
            var champions = gm.MatchChampions;
            SetText(resultsTitle, champions.Count > 0
                ? $"{string.Join(" & ", champions.Select(c => c.DisplayName))} ŞAMPİYON!" : "MAÇ BİTTİ");
            if (champions.Count > 0) resultsTitle.style.color = champions[0].Color;
            SetText(resultsFooter, $"Odaya dönülüyor... {Mathf.CeilToInt(gm.StateTimeRemaining)}");

            var ranked = gm.Players.OrderByDescending(p => p.Score).ToList();
            var awards = gm.Awards.ToList();
            var rounds = gm.RoundLog.ToList();
            string signature = string.Join("|", ranked.Select(p => $"{p.DisplayName}:{p.Score}")) + $"#{awards.Count}:{rounds.Count}";
            if (signature == resultsSignature) return;
            resultsSignature = signature;
            resultsRows.Clear();
            for (int i = 0; i < ranked.Count; i++)
            {
                var p = ranked[i];
                var dot = With(new VisualElement(), "dot");
                dot.style.backgroundColor = p.Color;
                var name = With(new Label(p.DisplayName), "result-name");
                name.style.color = p.TextColor;
                var row = With(Row(With(new Label($"{i + 1}."), "result-rank"), dot, name,
                    With(new Label($"{p.Score} puan"), "result-score")), "result-row");
                if (i < 3) row.AddToClassList($"result-row--{i + 1}"); // gold, silver, bronze
                resultsRows.Add(row);
            }

            // The titles of the match, then how it went round by round.
            resultsSummary.Clear();
            if (awards.Count > 0)
            {
                resultsSummary.Add(Text("ÜNVANLAR", "section"));
                foreach (var (title, who, what) in awards)
                {
                    var award = Text($"{title}:  {who}   ({what})", "muted");
                    award.enableRichText = false; // player names as typed
                    resultsSummary.Add(award);
                }
            }
            if (rounds.Count > 0)
            {
                resultsSummary.Add(Text("TURLAR", "section"));
                foreach (var line in rounds.TakeLast(10))
                {
                    var round = Text(line, "muted");
                    round.enableRichText = false;
                    resultsSummary.Add(round);
                }
            }
        }

        // ================= HUD =================

        void BuildHud()
        {
            hud = With(new VisualElement(), "cp-layer");
            hud.pickingMode = PickingMode.Ignore;
            speedLines = new SpeedLines();
            hud.Add(speedLines);
            impactFlash = With(new VisualElement(), "cp-layer", "impact-flash");
            impactFlash.style.opacity = 0f;
            hud.Add(impactFlash);
            worldLabels = new WorldLabels();
            hud.Add(worldLabels);

            scoreboard = With(new VisualElement(), "scoreboard");
            hud.Add(scoreboard);

            hudTop = With(new VisualElement(), "hud-top");
            hudTitle = Text("", "hud-text", "hud-title");
            hudStatus = Text("", "hud-text", "hud-status");
            hudTop.Add(hudTitle);
            hudTop.Add(hudStatus);
            twistChip = Text("", "twist-chip");
            hudTop.Add(twistChip);
            hud.Add(hudTop);

            hudCenter = With(new VisualElement(), "hud-center");
            countdown = Text("", "hud-text", "countdown");
            announce = Text("", "hud-text", "announce");
            subAnnounce = Text("", "hud-text", "sub-announce");
            hudCenter.Add(countdown);
            twistBanner = With(new VisualElement(), "twist-banner");
            twistBanner.pickingMode = PickingMode.Ignore;
            twistBanner.Add(Text("MUTATÖR", "twist-banner-tag"));
            twistName = Text("", "twist-banner-name");
            twistHint = Text("", "twist-banner-hint");
            twistBanner.Add(twistName);
            twistBanner.Add(twistHint);
            hudCenter.Add(twistBanner);
            hudCenter.Add(announce);
            hudCenter.Add(subAnnounce);
            hud.Add(hudCenter);
            modeCard = new ModeCard();
            hud.Add(modeCard);
            roundShow = new RoundShow();
            hud.Add(roundShow);
            votePanel = new VotePanel();
            hud.Add(votePanel);
            feed = new MatchFeed();
            hud.Add(feed);

            // A mini game played for the first time: its full rules through the start of its first round.
            howTo = With(new VisualElement(), "how-to", "anim-in", "pop");
            howToTitle = Text("", "how-to-title");
            howToText = Text("", "how-to-text");
            var howToHead = With(Row(Text("NASIL OYNANIR", "how-to-caption"), howToTitle), "how-to-head");
            howTo.Add(howToHead);
            howTo.Add(howToText);
            Show(howTo, false);
            hud.Add(howTo);

            var bottom = With(new VisualElement(), "hud-bottom");
            personal = Text("", "hud-text", "hud-personal");
            hint = Text("", "hud-text", "hud-hint");
            bottom.Add(personal);
            bottom.Add(hint);
            hud.Add(bottom);

            speedo = With(new VisualElement(), "speedo");
            speed = Text("0", "hud-text", "speed");
            speedo.Add(Row(speed, Text(" km/s", "hud-text", "speed-unit")));
            var bar = boostBar = With(new VisualElement(), "bar");
            boostFill = With(new VisualElement(), "bar-fill");
            bar.Add(boostFill);
            speedo.Add(bar);
            boostText = Text("", "hud-text", "boost-text");
            speedo.Add(boostText);

            // The shut exhaust's tank (the night hunt's hiders, Alt): like the boost's, under it.
            muffleRow = With(new VisualElement(), "muffle-row");
            muffleText = Text("EGZOZ (Alt)", "hud-text", "muffle-text");
            var muffleBar = With(new VisualElement(), "bar", "muffle-bar");
            muffleFill = With(new VisualElement(), "bar-fill", "bar-fill--muffle");
            muffleBar.Add(muffleFill);
            muffleRow.Add(muffleText);
            muffleRow.Add(muffleBar);
            speedo.Add(muffleRow);
            hud.Add(speedo);

            foreach (var e in hud.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            root.Add(hud);

            // The loading screen, for every wait: the next game's map loading (its logo on the grass, its name), and
            // joining or setting up a room (what is going on, and a way out). Cars running round a dirt track instead
            // of a spinning ring.
            loadingPanel = With(new VisualElement(), "loading-panel");
            loadingTrack = With(new LoadingTrack(), "loading-track");
            loadingLogo = With(new VisualElement(), "loading-logo");
            loadingLogo.pickingMode = PickingMode.Ignore;
            loadingTrack.Add(loadingLogo);
            // The logo fills most of the grass, whatever size the track comes out.
            loadingTrack.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var box = loadingTrack.contentRect;
                float side = Mathf.Min(box.width, box.height) * 0.36f;
                loadingLogo.style.width = side;
                loadingLogo.style.height = side;
                loadingLogo.style.left = box.center.x - side * 0.5f;
                loadingLogo.style.top = box.center.y - side * 0.5f;
            });
            loadingMode = Text("", "loading-mode");
            loadingTitle = Text("HARİTA YÜKLENİYOR", "loading-title");
            loadingCancel = Btn("İptal", () => SessionManager.Instance.LeaveRoom(), "loading-cancel");
            loadingPanel.Add(loadingTrack);
            // A map change instead: every player's car on a road, as far along as their machine has loaded.
            loadingRace = With(new LoadingRace(), "loading-race");
            loadingPanel.Add(loadingRace);
            loadingPanel.Add(loadingMode);
            loadingPanel.Add(loadingTitle);
            loadingPanel.Add(loadingCancel);
            Show(loadingPanel, false);
            root.Add(loadingPanel);
        }

        // Every player (bots too, who load with the host), in their slots' order: their own car and their machine's progress.
        void RefreshLoadingRace(GameManager gm)
        {
            int token = gm.MapToken;
            if (token != raceToken)
            {
                raceToken = token;
                loadingRace.Restart();
            }
            var library = Progression.FindLibrary();
            racers.Clear();
            foreach (var p in NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot))
                racers.Add(new LoadingRace.Racer
                {
                    name = p.DisplayName, color = p.Color, car = LoadingCarPortraits.Get(library, p.CarModel, p.Color),
                    progress = p.LoadProgress(token), local = p == NetworkPlayer.Local,
                });
            loadingRace.Refresh(racers);
        }

        void RefreshHud()
        {
            var gm = GameManager.Instance;
            bool inMatch = view == View.Match && gm;
            var state = inMatch ? gm.State : GameState.Lobby;

            RefreshShow(gm, inMatch, state);

            // Speedometer and boost of the car this machine drives.
            if (!offlineCar && view == View.Main && Time.unscaledTime >= nextOfflineCarLook)
            {
                nextOfflineCarLook = Time.unscaledTime + 0.5f;
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            CarController myCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car
                : offlineCar && offlineCar.isActiveAndEnabled ? offlineCar : null;
            Show(speedo, myCar && myCar.IsInWorld && view != View.Connecting && !(view is View.Room or View.Main && menuOpen));
            if (myCar)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(myCar.ForwardSpeed) * 3.6f);
                if (kmh != shownSpeed)
                {
                    shownSpeed = kmh;
                    SetText(speed, kmh.ToString());
                }
                float boost = NetworkPlayer.Local ? NetworkPlayer.Local.BoostNormalized : myCar.BoostNormalized;
                boostFill.style.width = Length.Percent(boost * 100f);
                if (boost < 0.95f) boostFlashArmed = true;
                else if (boost >= 0.999f && boostFlashArmed)
                {
                    boostFlashArmed = false;
                    Flash(boostBar, "bar--flash", 160);
                    SoundBank.Play2D(SoundBank.UiBoostReady, 0.45f);
                }
                // Run dry: the tank waits before it fills again; how long, under the bar.
                bool muffle = myCar.MuffleAllowed;
                Show(muffleRow, muffle);
                if (muffle)
                {
                    float tank = myCar.MuffleNormalized;
                    muffleFill.style.width = Length.Percent(tank * 100f);
                    muffleFill.EnableInClassList("bar-fill--muffle-on", myCar.IsMuffled);
                    muffleText.EnableInClassList("muffle-text--empty", tank <= 0.01f);
                    SetText(muffleText, myCar.IsMuffled ? "EGZOZ KAPALI · max 40 km/s" : tank <= 0.01f ? "EGZOZ BOŞ" : "EGZOZ (Alt)");
                }
                // Waiting since the last boost: grey once run dry, the seconds to the refill under the bar either way.
                float wait = myCar.BoostEmptyFor;
                boostFill.EnableInClassList("bar-fill--empty", wait > 0f && boost <= 0.001f);
                int refill = wait > 0f ? Mathf.CeilToInt(wait) : 0;
                if (refill != shownRefill)
                {
                    shownRefill = refill;
                    SetText(boostText, refill > 0 ? $"DOLUM {refill} sn" : string.Empty);
                }
                Show(boostText, wait > 0f);
            }

            bool loading = inMatch && state == GameState.Loading;
            bool joining = view is View.Connecting or View.Syncing;
            // In the room with its park not here yet (opening the room, back from a match).
            bool park = view == View.Room && gm && gm.LobbyLoading;
            Show(loadingPanel, loading || joining || park);
            int dot = (int)(Time.unscaledTime * 2f) % 3;
            if (loading)
            {
                var mode = gm.Mode;
                var icon = mode ? ModeIcon(mode) : null;
                loadingLogo.style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, mode ? mode.DisplayName : string.Empty);
                SetText(loadingTitle, LoadingMapTitles[dot]);
            }
            else if (joining)
            {
                var session = SessionManager.Instance;
                string status = view == View.Syncing ? "Oda senkronize ediliyor" : session && !string.IsNullOrEmpty(session.StatusMessage)
                    ? session.StatusMessage.TrimEnd('.') : "Bağlanılıyor";
                loadingLogo.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, string.Empty);
                SetText(loadingTitle, status + Dots[dot]);
            }
            else if (park)
            {
                loadingLogo.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, string.Empty);
                SetText(loadingTitle, LoadingLobbyTitles[dot]);
            }
            Show(loadingMode, loading);
            Show(loadingCancel, joining);
            bool race = (loading || park) && gm;
            Show(loadingRace, race);
            Show(loadingTrack, !race);
            if (race) RefreshLoadingRace(gm);

            Show(scoreboard, inMatch && !loading);
            if (inMatch && !loading) RefreshScoreboard(gm);

            // The mode's card first in the countdown, then 3-2-1 with the mode's line up top.
            bool card = inMatch && state == GameState.Countdown && gm.StateTimeRemaining > gm.CountdownSeconds;
            modeCard.Refresh(gm, inMatch);
            Show(hudTop, inMatch && !card && state is GameState.Playing or GameState.Countdown);
            if (inMatch)
            {
                int t = Mathf.CeilToInt(state == GameState.Playing ? gm.RoundTimeRemaining : gm.Mode.TimeRemaining);
                int clock = state == GameState.Playing ? t : -1;
                if (clock != shownClock || gm.Mode != shownClockMode)
                {
                    shownClock = clock;
                    shownClockMode = gm.Mode;
                    SetText(hudTitle, clock >= 0 ? $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}" : gm.Mode.DisplayName);
                }
                // The last ten seconds: the clock goes red and ticks, a beat on every second.
                bool hurry = state == GameState.Playing && t <= 10 && t > 0;
                hudTitle.EnableInClassList("hud-title--hurry", hurry);
                if (hurry && t != lastTimerSecond)
                {
                    Flash(hudTitle, "hud-title--beat", 110);
                    SoundBank.Play2D(SoundBank.BombTick, t <= 3 ? 0.7f : 0.45f);
                }
                lastTimerSecond = hurry ? t : -1;
                if (Time.unscaledTime >= nextModeLines || state != GameState.Playing)
                    SetText(hudStatus, state == GameState.Countdown ? gm.Mode.Instructions : gm.ModeStatus);
                Show(hudStatus, !string.IsNullOrEmpty(hudStatus.text));
            }

            Show(countdown, inMatch && state == GameState.Countdown && !card);
            if (inMatch && state == GameState.Countdown)
            {
                float left = gm.StateTimeRemaining;
                int number = Mathf.CeilToInt(left);
                if (number != shownCountdown)
                {
                    shownCountdown = number;
                    SetText(countdown, number.ToString());
                }
                // Each number punches in big and settles in its first quarter second.
                float punch = Mathf.Clamp01((left - Mathf.Floor(left) - 0.75f) / 0.25f);
                float scale = 1f + 0.45f * punch * punch;
                countdown.style.scale = new Scale(new Vector3(scale, scale, 1f));
                countdown.style.opacity = 1f - punch * 0.6f;
            }
            RefreshTwist(gm, inMatch, state, card);

            // The round's end is the RoundShow's (the banner, the standings).
            bool roundEnd = inMatch && state == GameState.RoundEnd;
            if (roundEnd || !(inMatch && state == GameState.Playing))
            {
                Show(announce, false);
                Show(subAnnounce, false);
            }
            else if (NetworkPlayer.Local && Time.unscaledTime >= nextModeLines)
            {
                // The mode's big middle text: the number to stand on, the key to press...
                var (main, sub) = gm.Mode.CenterText(NetworkPlayer.Local);
                bool any = !string.IsNullOrEmpty(main) || !string.IsNullOrEmpty(sub);
                Show(announce, !string.IsNullOrEmpty(main));
                Show(subAnnounce, !string.IsNullOrEmpty(sub));
                if (any)
                {
                    SetText(announce, main ?? string.Empty);
                    announce.style.color = Color.white;
                    SetText(subAnnounce, sub ?? string.Empty);
                }
            }

            Show(resultsPanel, inMatch && state == GameState.MatchEnd);
            if (inMatch && state == GameState.MatchEnd) RefreshResults(gm);
            else resultsXpSince = -1f;

            // The mode's lines (its status, the middle text, this player's) a few times a second: they are new strings
            // every time they are asked for.
            if (Time.unscaledTime >= nextModeLines)
            {
                nextModeLines = Time.unscaledTime + 0.1f;
                var local = NetworkPlayer.Local;
                string mine = inMatch && state == GameState.Playing && local ? gm.Mode.DescribeForPlayer(local) : string.Empty;
                if (chaseCamera && chaseCamera.IsSpectating)
                    mine = chaseCamera.SpectatedPlayer ? $"İZLEYİCİ · {chaseCamera.SpectatedPlayer.DisplayName}" : "İZLEYİCİ · Turun bitmesi bekleniyor";
                var drone = Modes.ChaosDrone.Instance;
                if (drone && drone.Flying && inMatch)
                {
                    string what = Modes.ChaosDrone.KindName(gm.Mode.Chaos);
                    mine = drone.ReadyIn > 0f ? $"DRONE · {what} {Mathf.CeilToInt(drone.ReadyIn)} sn" : $"DRONE · {what} HAZIR";
                }
                SetText(personal, mine);
                Show(personal, !string.IsNullOrEmpty(mine));
            }

            // The key hints, marked up again only when what they list changes.
            bool flying = Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying;
            var inputs = (view, menuOpen, inMatch, chaseCamera ? chaseCamera.ModeName : null, chaseCamera && chaseCamera.IsSpectating, flying);
            if (inputs == helpInputs && hint.text == helpMarked) return;
            helpInputs = inputs;
            string help = view switch
            {
                View.Main when !menuOpen => "WASD / Oklar: Sür   ·   Space: El freni   ·   Shift: Boost   ·   Backspace: Başa dön   ·   Esc: Menü\nH: Korna   ·   N: Far   ·   J/L: Sinyal   ·   K: Dörtlü   ·   1-4: Emote",
                View.Room when !menuOpen => "Odada serbest sür   ·   R: Hazır   ·   Enter: Sohbet   ·   Backspace: Başa dön\nH: Korna   ·   N: Far   ·   J/L: Sinyal   ·   K: Dörtlü   ·   1-4: Emote",
                _ => string.Empty,
            };
            if (!menuOpen && chaseCamera && (inMatch || help.Length > 0))
                help += (help.Length > 0 ? "\n" : "") + $"C: Kamera ({chaseCamera.ModeName})   ·   Mouse: Etrafa bak" + (inMatch ? "   ·   1-4: Emote" : "")
                    + (chaseCamera.IsSpectating ? "   ·   Q/E: Oyuncu değiştir" : "");
            if (!menuOpen && flying) help = "WASD: Uç   ·   Mouse: Dön   ·   Tekerlek: Yakınlaş / uzaklaş   ·   F / Sol tık: Bırak   ·   Q/E: Oyuncuya atla   ·   1-4: Emote";
            helpMarked = KeyHints(help);
            SetText(hint, helpMarked);
            Show(hint, help.Length > 0);
        }

        // ================= The show =================

        void RefreshShow(GameManager gm, bool inMatch, GameState state)
        {
            bool loadingScreen = view is View.Connecting or View.Syncing || inMatch && state == GameState.Loading;
            // Plates in the room and in a match (not on the title, nor under a loading screen); the room shows who is ready.
            worldLabels.Refresh(!loadingScreen && (view == View.Room || inMatch && state != GameState.MatchEnd) && !(view == View.Main), view == View.Room);
            roundShow.Refresh(gm, inMatch);
            votePanel.Refresh(gm, inMatch);
            feed.Tick();
            Show(feed, view == View.Room || inMatch);
            feed.EnableInClassList("match-feed--room", view == View.Room && menuOpen); // beside the room panel, not over it

            // A player out of the round for a moment (not a reset's blink): in the feed once.
            if (inMatch && state == GameState.Playing)
            {
                foreach (var p in gm.Players)
                {
                    if (!p) continue;
                    ulong id = p.NetworkObjectId;
                    if (p.IsInWorld)
                    {
                        outSince.Remove(id);
                        outReported.Remove(id);
                        continue;
                    }
                    if (!outSince.TryGetValue(id, out float since)) outSince[id] = since = Time.unscaledTime;
                    if (Time.unscaledTime - since > 0.8f && outReported.Add(id))
                        feed.Push(p.DisplayName, p == NetworkPlayer.Local ? "oyun dışı! (sen)" : "oyun dışı!", p.Color);
                }
            }
            else
            {
                outSince.Clear();
                outReported.Clear();
            }
            if (!inMatch)
            {
                scoresShown.Clear();
                if (view != View.Room) feed.Clear();
            }

            // A new mini game's rules, through the first 14 s of its first round here.
            bool playing = inMatch && state == GameState.Playing && gm.Mode;
            if (playing && playingSince < 0f) playingSince = Time.unscaledTime;
            if (!playing) playingSince = -1f;
            bool teach = playing && ModeIntro.IsNew(gm.Mode) && Time.unscaledTime - playingSince < 14f;
            if (teach)
            {
                SetText(howToTitle, gm.Mode.DisplayName);
                SetText(howToText, gm.Mode.Instructions);
            }
            else if (playing && ModeIntro.IsNew(gm.Mode)) ModeIntro.MarkSeen(gm.Mode);
            if (inMatch && state == GameState.RoundEnd && gm.Mode) ModeIntro.MarkSeen(gm.Mode);
            Show(howTo, teach && !menuOpen);

            // The car this machine drives: its hits flash the screen's edges, its boost streams lines past.
            var car = NetworkPlayer.Local ? NetworkPlayer.Local.Car : offlineCar;
            if (car != bumpedCar)
            {
                if (bumpedCar) bumpedCar.Bumped -= OnLocalBumped;
                bumpedCar = car;
                if (bumpedCar) bumpedCar.Bumped += OnLocalBumped;
            }
            impact = Mathf.MoveTowards(impact, 0f, Time.unscaledDeltaTime * 2.5f);
            impactFlash.style.opacity = impact;
            float boosting = car && car.IsBoosting && car.IsInWorld && !(menuOpen && view is View.Main or View.Match)
                ? Mathf.InverseLerp(8f, 40f, Mathf.Abs(car.ForwardSpeed)) : 0f;
            speedLines.Tick(boosting);
        }

        // A hit on this machine's car: the harder, the brighter the edges (a nudge shows nothing).
        void OnLocalBumped(CarController other, float strength)
        {
            if (strength < 7f) return;
            impact = Mathf.Max(impact, Mathf.Clamp(strength / 28f, 0.25f, 0.85f));
        }

        void RefreshScoreboard(GameManager gm)
        {
            // What the rows show, as a number (a string of it every frame was garbage every frame).
            int hash = gm.PointsToWin * 31 + gm.Players.Count;
            foreach (var p in gm.Players)
                if (p) hash = HashCode.Combine(hash, p.DisplayName, p.Score, p.IsInWorld, p.Color);
            if (hash != scoreboardHash)
            {
                scoreboardHash = hash;
                scoreboard.Clear();
                scoreFills.Clear();
                // Eight players in slimmer rows: the board stays out of the way of the road.
                scoreboard.EnableInClassList("scoreboard--compact", gm.Players.Count > 4);
                foreach (var p in gm.Players)
                {
                    var dot = With(new VisualElement(), "dot");
                    dot.style.backgroundColor = p.Color;
                    var name = With(new Label(p.DisplayName), "score-name", "hud-text", "ellipsis");
                    name.style.color = p.TextColor;
                    name.style.unityTextAlign = TextAnchor.MiddleLeft;
                    var bar = With(new VisualElement(), "bar", "bar-small");
                    var fill = With(new VisualElement(), "bar-fill");
                    bar.Add(fill);
                    scoreFills.Add((fill, p));
                    var row = With(Row(dot, name, With(new Label($"{p.Score}/{gm.PointsToWin}"), "score-value", "hud-text"), bar), "score-row");
                    row.style.borderLeftColor = p.Color;
                    row.EnableInClassList("score-out", !p.IsInWorld);
                    row.userData = p;
                    scoreboard.Add(row);
                    if (scoresShown.TryGetValue(p.NetworkObjectId, out int had) && p.Score > had)
                    {
                        Flash(row, "score-row--pulse", 260);
                        var plus = With(new Label($"+{p.Score - had}"), "score-plus", "hud-text");
                        row.Add(plus);
                        plus.schedule.Execute(() => plus.AddToClassList("score-plus--gone")).ExecuteLater(40);
                        plus.schedule.Execute(() => plus.RemoveFromHierarchy()).ExecuteLater(1400);
                    }
                    scoresShown[p.NetworkObjectId] = p.Score;
                }
            }
            foreach (var (fill, p) in scoreFills)
                if (p) fill.style.width = Length.Percent(p.BoostNormalized * 100f);
        }

        // ================= Menu visibility =================

        void RefreshMenus()
        {
            var session = SessionManager.Instance;
            var gm = GameManager.Instance;

            bool title = view == View.Main && menuOpen && !IntroPlaying;
            Show(titleScreen, title && page == Page.Title);
            Show(mainMenu, title && page != Page.Title && (session || page != Page.Online));
            Show(roomPanel, view == View.Room && menuOpen);
            if (!(view == View.Room && menuOpen)) Show(modeTip, false);
            Show(roomHint, view == View.Room && !menuOpen);
            Show(pausePanel, view == View.Match && menuOpen && gm && gm.State != GameState.MatchEnd);
            if (pauseLeaveButton != null)
                pauseLeaveButton.text = session && session.IsHost ? "Oyunu Sonlandır ve Lobiye Dön" : "Odadan Ayrıl";
            if (!menuOpen && pauseSettingsOpen) ShowPauseSettings(false);
            RefreshChat();

            Show(freeDriveButton, openMenuWithEscape);
            if (title && page == Page.Title)
            {
                SetText(titleSteam, session && session.SteamAvailable ? $"Steam: {SteamBootstrap.LocalName}" : session ? "Steam kapalı: online oda kurulamaz (Yerel ile IP üzerinden oynanabilir)" : "");
                string titleMessage = SessionManager.LastError;
                Show(titleError, !string.IsNullOrEmpty(titleMessage));
                SetText(titleError, titleMessage ?? string.Empty);
            }

            if (!session) return;
            if (view == View.Main && menuOpen && page == Page.Online)
            {
                SetText(steamText, session.SteamAvailable
                    ? $"Steam: {SteamBootstrap.LocalName}  (App {SteamBootstrap.AppId})"
                    : $"Steam kapalı: {SteamBootstrap.InitError}");
                steamText.EnableInClassList("error", !session.SteamAvailable);
                string error = SessionManager.LastError;
                Show(errorBox, !string.IsNullOrEmpty(error));
                SetText(errorText, error ?? string.Empty);
                Show(closeMenuButton, false);
                if (tab == Tab.Browse) RefreshRoomList(session);
                var create = tabPage.Q<Button>("create-room");
                create?.SetEnabled(session.SteamAvailable);
            }
            if (view == View.Room && gm) RefreshRoom(session, gm);
        }
    }
}
