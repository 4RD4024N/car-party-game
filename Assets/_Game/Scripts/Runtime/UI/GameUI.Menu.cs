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
        // ================= Title screen =================

        Label titleOnlineTag;
        VisualElement titlePlayer;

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
            // ONLINE: a small tag on it when Steam is off (online rooms need it; Local still works).
            var online = Btn("ONLINE OYNA", () => ShowPage(Page.Online), "menu-btn", "anim-stagger");
            titleOnlineTag = Loc.Bind(Text("", "menu-btn-tag"), "menu.online.off");
            titleOnlineTag.pickingMode = PickingMode.Ignore;
            online.Add(titleOnlineTag);
            titleScreen.Add(online);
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

            // Bottom right: who you are and how far along (the level and its bar), from the first screen on.
            titlePlayer = With(new VisualElement(), "title-player", "anim-in", "slide-right");
            titlePlayer.pickingMode = PickingMode.Ignore;
            titlePlayer.style.display = DisplayStyle.None;
            root.Add(titlePlayer);
        }

        // The player card's contents, built again whenever the title comes up (the level may have moved meanwhile).
        void BuildTitlePlayer()
        {
            titlePlayer.Clear();
            var session = SessionManager.Instance;
            string name = session && session.SteamAvailable && !string.IsNullOrEmpty(SteamBootstrap.LocalName)
                ? SteamBootstrap.LocalName : Loc.T("menu.player.local");
            var who = Text(name, "title-player-name");
            who.enableRichText = false;
            titlePlayer.Add(who);
            titlePlayer.Add(LevelBlock());
            foreach (var e in titlePlayer.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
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

            // A card a mode: its logo and name, rounds played and won in it, its best where it keeps one.
            list.Add(Loc.Bind(Text("", "section"), "stats.modes"));
            var gm = GameManager.Instance ? GameManager.Instance : FindAnyObjectByType<GameManager>();
            var cards = With(new VisualElement(), "stat-cards");
            if (gm)
                foreach (var mode in gm.Modes)
                {
                    if (!mode) continue;
                    string key = mode.GetType().Name;
                    int played = PlayerStats.ModeRounds(key), wonHere = PlayerStats.ModeWins(key);
                    var card = With(new VisualElement(), "stat-card");
                    card.EnableInClassList("stat-card--unplayed", played == 0);
                    var logo = With(new VisualElement(), "stat-card-logo");
                    var icon = ModeIcon(mode);
                    if (icon) logo.style.backgroundImage = icon;
                    var (_, accent) = ModeCard.LookOf(mode);
                    var title = Text(mode.DisplayName, "stat-card-name");
                    title.style.color = accent;
                    var head = With(new VisualElement(), "stat-card-head");
                    head.Add(logo);
                    head.Add(title);
                    card.Add(head);
                    card.Add(Text(Loc.T("stats.mode.rounds", ("a", played), ("b", wonHere)), "stat-card-line"));
                    if (!string.IsNullOrEmpty(mode.RecordKey))
                    {
                        int best = PlayerStats.Best(mode.RecordKey);
                        card.Add(Text(best > 0 ? Loc.T("stats.mode.best", ("a", $"{best} {mode.RecordUnit}"))
                            : Loc.T("stats.mode.nobest"), "stat-card-line", "stat-card-best"));
                    }
                    cards.Add(card);
                }
            list.Add(cards);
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

        // ================= Pause =================

        void BuildPause()
        {
            pausePanel = With(new VisualElement(), "panel", "center-panel", "anim-in", "anim-swoosh", "pop");
            var title = Loc.Bind(Text("", "title"), "pause.title");
            pausePanel.Add(title);
            // Online the match does not stop for anyone: said up top, plainly.
            pauseLive = Loc.Bind(Text("", "pause-live"), "pause.live");
            pausePanel.Add(pauseLive);
            pausePanel.Add(Loc.Bind(Text("", "muted"), "pause.sub"));
            pausePanel.Add(With(new VisualElement(), "gap"));
            pauseButtons = new VisualElement();
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => menuOpen = false, "btn-primary"), "pause.resume"));
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => ShowPauseSettings(true)), "pause.settings"));
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => ShowPauseSettings(true, controls: true)), "pause.controls"));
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
        Label pauseLive;

        void ShowPauseSettings(bool open, bool controls = false)
        {
            pauseSettingsOpen = open;
            pauseSettingsScroll.Clear();
            if (open && controls) BuildControls(pauseSettingsScroll);
            else if (open) BuildSettings(pauseSettingsScroll, withControls: false);
            Show(pauseButtons, !open);
            Show(pauseSettings, open);
        }

        // ================= Menu visibility =================

        void RefreshMenus()
        {
            var session = SessionManager.Instance;
            var gm = GameManager.Instance;

            bool title = view == View.Main && menuOpen && !IntroPlaying;
            Show(titleScreen, title && page == Page.Title);
            bool card = title && page == Page.Title;
            if (card && titlePlayer.style.display == DisplayStyle.None) BuildTitlePlayer();
            Show(titlePlayer, card);
            Show(mainMenu, title && page != Page.Title && (session || page != Page.Online));
            Show(roomPanel, view == View.Room && menuOpen);
            if (!(view == View.Room && menuOpen)) Show(modeTip, false);
            Show(roomHint, view == View.Room && !menuOpen);
            Show(pausePanel, view == View.Match && menuOpen && gm && gm.State != GameState.MatchEnd);
            if (pauseLeaveButton != null)
                pauseLeaveButton.text = Loc.T(session && session.IsHost ? "pause.end" : "pause.leave");
            if (pauseLive != null) Show(pauseLive, session && session.Mode != SessionMode.Solo);
            if (!menuOpen && pauseSettingsOpen) ShowPauseSettings(false);
            RefreshChat();

            Show(freeDriveButton, openMenuWithEscape);
            if (title && page == Page.Title)
            {
                bool steamOff = session && !session.SteamAvailable;
                SetText(titleSteam, session && session.SteamAvailable ? Loc.T("menu.steam", ("a", SteamBootstrap.LocalName)) : steamOff ? Loc.T("menu.steam.off") : "");
                titleSteam.EnableInClassList("title-footer--off", steamOff);
                Show(titleOnlineTag, steamOff);
                string titleMessage = SessionManager.LastError;
                Show(titleError, !string.IsNullOrEmpty(titleMessage));
                SetText(titleError, titleMessage ?? string.Empty);
            }

            // The connection error belongs to the online page: not left over on the garage or the settings.
            if (errorBox != null && page != Page.Online) Show(errorBox, false);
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
