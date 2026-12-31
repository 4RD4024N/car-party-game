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
        Label titleOnlineTag;
        Button dailyButton;
        Label dailyTag;
        VisualElement titlePlayer;

        void BuildTitle()
        {
            titleScreen = With(new VisualElement(), "title-screen", "anim-in", "anim-swoosh", "slide-left");
            // wordmark from Textures/logo.png (ArtSource/UI/logo.py)
            var mark = With(new VisualElement(), "logo-mark");
            mark.pickingMode = PickingMode.Ignore;
            titleScreen.Add(mark);
            titleScreen.Add(Loc.Bind(Text("", "tagline"), () => Tagline));

            titleError = Text("", "error");
            titleError.style.marginBottom = 12;
            titleScreen.Add(titleError);
            titleRejoin = Loc.Bind(Btn("", () => SessionManager.Instance?.Rejoin(), "btn-small"), "ui.rejoin");
            titleRejoin.style.marginBottom = 12;
            titleScreen.Add(titleRejoin);

            titleScreen.Add(Loc.Bind(Btn("", () =>
            {
                Core.DailyChallenge.End();
                SessionManager.Instance.StartSolo();
            }, "menu-btn", "btn-primary", "anim-stagger"), "ui.title.solo"));
            dailyButton = Loc.Bind(Btn("", Core.DailyChallenge.Begin, "menu-btn", "menu-btn--daily", "anim-stagger"), "ui.title.daily");
            dailyTag = Text("", "menu-btn-tag", "menu-btn-tag--daily");
            dailyTag.pickingMode = PickingMode.Ignore;
            dailyButton.Add(dailyTag);
            titleScreen.Add(dailyButton);
            // tag shown when Steam is off
            var online = Loc.Bind(Btn("", () => ShowPage(Page.Online), "menu-btn", "anim-stagger"), "ui.title.online");
            titleOnlineTag = Loc.Bind(Text("", "menu-btn-tag"), "menu.online.off");
            titleOnlineTag.pickingMode = PickingMode.Ignore;
            online.Add(titleOnlineTag);
            titleScreen.Add(online);
            freeDriveButton = Loc.Bind(Btn("", () => menuOpen = false, "menu-btn", "anim-stagger"), "ui.title.freedrive");
            titleScreen.Add(freeDriveButton);
            titleScreen.Add(Loc.Bind(Btn("", () => ShowPage(Page.Garage), "menu-btn", "anim-stagger"), "ui.title.garage"));
            titleScreen.Add(Loc.Bind(Btn("", () => ShowPage(Page.Stats), "menu-btn", "anim-stagger"), "ui.title.stats"));
            titleScreen.Add(Loc.Bind(Btn("", () =>
            {
                // in the garage: the chest first
                if (garageActive) settingsDrawer = -1;
                ShowPage(Page.Settings);
            }, "menu-btn", "anim-stagger"), "ui.title.settings"));
            titleScreen.Add(Loc.Bind(Btn("", Quit, "menu-btn", "anim-stagger"), "ui.title.quit"));

            titleSteam = Text("", "muted", "title-footer");
            titleSteam.style.marginTop = 22;
            titleScreen.Add(titleSteam);
            root.Add(titleScreen);

            titlePlayer = With(new VisualElement(), "title-player", "anim-in", "slide-right");
            titlePlayer.pickingMode = PickingMode.Ignore;
            titlePlayer.style.display = DisplayStyle.None;
            root.Add(titlePlayer);
            BuildGarageTitle();
        }

        // rebuilt each time the title comes up, the level may have changed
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
            RefreshDaily();
            foreach (var e in titlePlayer.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
        }

        // the daily run's button: what it is today, the player's best of the day and the streak
        void RefreshDaily()
        {
            if (dailyButton == null) return;
            var plan = Core.DailyChallenge.Current;
            Show(dailyButton, plan.Valid);
            if (!plan.Valid) return;
            string text = Core.DailyChallenge.Describe(plan);
            int best = Core.DailyChallenge.Best(plan.Day);
            var friends = SteamLeaderboards.FriendsBest(plan.BoardKey, plan.LowerIsBetter);
            var more = new List<string>();
            if (best > 0) more.Add(Loc.T("ui.daily.best", ("a", plan.Format(best))));
            if (friends.HasValue) more.Add(Loc.T("ui.card.record.friends", ("player", friends.Value.Name), ("a", plan.Format(friends.Value.Value))));
            int streak = Core.DailyChallenge.LiveStreak;
            if (streak > 0) more.Add(Loc.Plural("ui.daily.streak", streak));
            if (more.Count > 0) text += "\n" + string.Join("   ·   ", more);
            dailyTag.text = text;
            dailyButton.EnableInClassList("menu-btn--daily-record", more.Count > 0);
        }

        VisualElement BuildStats()
        {
            var list = With(new VisualElement(), "settings");
            list.Add(LevelBlock());
            // test only: max level, everything unlocked. remove before release
            list.Add(Btn(Loc.T("ui.garage.devmax"), () =>
            {
                Progression.SetMaxLevel();
                browsing.Clear();
                list.RemoveAt(0);
                list.Insert(0, LevelBlock());
            }, "btn-small", "dev-level"));
            list.Add(DevReset(() =>
            {
                browsing.Clear();
                list.RemoveAt(0);
                list.Insert(0, LevelBlock());
            }));
            list.Add(Text(Loc.T("ui.stats.matches"), "section"));
            int matches = PlayerStats.MatchesPlayed, won = PlayerStats.MatchesWon;
            list.Add(StatRow(Loc.T("ui.stats.played"), matches.ToString()));
            list.Add(StatRow(Loc.T("ui.stats.won"), matches > 0 ? Loc.T("ui.stats.share", ("a", won), ("b", Mathf.RoundToInt(won * 100f / matches))) : won.ToString()));
            int rounds = PlayerStats.RoundsPlayed, roundWins = PlayerStats.RoundsWon;
            list.Add(StatRow(Loc.T("ui.stats.rounds"), rounds.ToString()));
            list.Add(StatRow(Loc.T("ui.stats.roundwins"), rounds > 0 ? Loc.T("ui.stats.share", ("a", roundWins), ("b", Mathf.RoundToInt(roundWins * 100f / rounds))) : roundWins.ToString()));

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
                    card.style.borderLeftColor = accent; // never as text colour
                    var head = With(new VisualElement(), "stat-card-head");
                    head.Add(logo);
                    head.Add(title);
                    card.Add(head);
                    card.Add(Text(Loc.T("stats.mode.rounds", ("a", played), ("b", wonHere)), "stat-card-line"));
                    if (!string.IsNullOrEmpty(mode.RecordKey))
                    {
                        int best = PlayerStats.Best(mode.RecordKey);
                        card.Add(Text(best > 0 ? Loc.T("stats.mode.best", ("a", mode.FormatRecord(best)))
                            : Loc.T("stats.mode.nobest"), "stat-card-line", "stat-card-best"));
                    }
                    cards.Add(card);
                }
            list.Add(cards);

            list.Add(Text(Loc.T("stats.drive"), "section"));
            list.Add(StatRow(Loc.T("stats.drive.distance"), Loc.T("stats.unit.km", ("a", Loc.Number(PlayerStats.DistanceKm, 1)))));
            list.Add(StatRow(Loc.T("stats.drive.top"), Loc.T("stats.unit.kmh", ("a", PlayerStats.TopSpeedKmh))));
            list.Add(StatRow(Loc.T("stats.drive.air"), PlayerStats.LongestAirSeconds > 0f
                ? Loc.T("stats.drive.air.value", ("a", Loc.Seconds(PlayerStats.LongestAirSeconds, 1)), ("b", Loc.Number(PlayerStats.LongestJumpMetres, 1)))
                : "—"));
            list.Add(StatRow(Loc.T("stats.drive.landings"), PlayerStats.CleanLandings.ToString()));
            list.Add(StatRow(Loc.T("stats.drive.crashes"), PlayerStats.Crashes.ToString()));
            list.Add(StatRow(Loc.T("stats.drive.lost"), Loc.T("stats.drive.lost.value", ("a", PlayerStats.PanelsLost), ("b", PlayerStats.WheelsLost))));
            list.Add(StatRow(Loc.T("stats.drive.smashed"), PlayerStats.DecorSmashed.ToString()));
            list.Add(StatRow(Loc.T("stats.drive.time"), Loc.T("stats.unit.hours", ("a", Loc.Number(PlayerStats.PlayHours, 1)))));

            list.Add(Text(Loc.T("stats.daily"), "section"));
            list.Add(StatRow(Loc.T("stats.daily.streak"), Loc.Plural("stats.daily.days", DailyChallenge.LiveStreak)));
            list.Add(StatRow(Loc.T("stats.daily.beststreak"), Loc.Plural("stats.daily.days", DailyChallenge.BestStreak)));
            list.Add(StatRow(Loc.T("stats.daily.played"), DailyChallenge.DaysPlayed.ToString()));

            if (gm && SteamLeaderboards.Available) list.Add(BuildBoards(gm));
            list.Add(Text(Loc.T("ui.stats.note"), "muted"));
            return list;
        }

        // the friends' tables (Steam) of every record, and the player's place among everyone
        static VisualElement BuildBoards(GameManager gm)
        {
            const int Shown = 5;
            var box = new VisualElement();
            box.Add(Text(Loc.T("stats.boards"), "section"));
            var boards = new List<(string key, string name, Modes.GameMode mode)>();
            var daily = DailyChallenge.Current;
            if (daily.Valid) boards.Add((daily.BoardKey, Loc.T("stats.boards.daily"), daily.Mode));
            foreach (var mode in gm.Modes)
                if (mode)
                    for (int i = 0; i < mode.RecordCount; i++)
                    {
                        string key = mode.RecordKeyFor(i);
                        if (!string.IsNullOrEmpty(key)) boards.Add((key, mode.RecordNameFor(i), mode));
                    }
            bool any = false;
            foreach (var (key, name, mode) in boards)
            {
                var rows = SteamLeaderboards.FriendRows(key, mode.RecordLowerIsBetter);
                var (rank, of) = SteamLeaderboards.GlobalPlace(key, mode.RecordLowerIsBetter);
                if (rows.Count == 0 && rank <= 0) continue;
                any = true;
                var card = With(new VisualElement(), "board-card");
                var head = With(new VisualElement(), "rule-row");
                head.Add(Text(name, "rule-title", "board-name"));
                if (rank > 0) head.Add(Text(Loc.T("stats.boards.world", ("a", rank), ("b", of)), "rule-value"));
                card.Add(head);
                int shown = 0;
                foreach (var row in rows)
                {
                    // the player's own row stays in even past the first few
                    if (shown >= Shown && !row.Me) continue;
                    var line = StatRow($"{row.Rank}.  {row.Name}", mode.FormatRecord(row.Value));
                    line.EnableInClassList("board-row--me", row.Me);
                    card.Add(line);
                    shown++;
                }
                box.Add(card);
            }
            if (!any) box.Add(Text(Loc.T("stats.boards.none"), "muted"));
            return box;
        }

        // test only: back to level 1; the first press asks, a second one soon after does it. remove before release
        static Button DevReset(Action done)
        {
            Button reset = null;
            bool asked = false;
            void Ask(bool on)
            {
                asked = on;
                reset.text = Loc.T(on ? "ui.garage.devreset.sure" : "ui.garage.devreset");
            }
            var calm = default(IVisualElementScheduledItem);
            reset = Btn("", () =>
            {
                calm?.Pause();
                if (!asked)
                {
                    Ask(true);
                    calm = reset.schedule.Execute(() => Ask(false));
                    calm.ExecuteLater(3000);
                    return;
                }
                Ask(false);
                Progression.ResetLevel();
                var local = NetworkPlayer.Local;
                if (local) local.ChangeLook(PlayerProfile.CarModel, PlayerProfile.ColorIndex, PlayerProfile.Finish);
                else ApplyOfflineLook();
                done();
            }, "btn-small", "dev-level");
            Ask(false);
            return reset;
        }

        static VisualElement LevelBlock()
        {
            int xp = Progression.Xp, level = Progression.LevelAt(xp);
            var block = With(new VisualElement(), "level-block");
            var head = With(new VisualElement(), "level-head");
            head.Add(Text(Loc.T("results.level", ("a", level)), "level-number"));
            string into = level >= Progression.MaxLevel ? Loc.T("ui.level.max")
                : Loc.T("ui.level.progress", ("a", xp - Progression.XpAtLevel(level)), ("b", Progression.XpToNext(level)));
            head.Add(Text(into, "level-xp"));
            block.Add(head);
            var bar = With(new VisualElement(), "level-bar");
            var fill = With(new VisualElement(), "level-fill");
            fill.style.width = Length.Percent(Progression.LevelProgress(xp) * 100f);
            bar.Add(fill);
            block.Add(bar);
            var (next, opens) = Progression.NextUnlock();
            if (next > 0)
                block.Add(Text(Loc.T("ui.level.next", ("a", next), ("b", string.Join(", ", opens.Select(u => u.Name)))), "level-next"));
            return block;
        }

        static VisualElement StatRow(string name, string value)
        {
            var row = With(new VisualElement(), "rule-row", "stats-row");
            row.Add(Text(name, "rule-title"));
            row.Add(Text(value, "rule-value"));
            return row;
        }

        public const string Logo = "CAR <color=#FFC72C>PARTY</color>";

        public static string Tagline
        {
            get
            {
                var session = SessionManager.Instance;
                var gm = GameManager.Instance ? GameManager.Instance : FindAnyObjectByType<GameManager>();
                int players = session ? session.MaxPlayers : 8;
                int games = gm ? gm.Modes.Count : 0;
                return games > 0 ? Loc.T("ui.title.tagline.modes", ("a", players), ("b", games)) : Loc.T("ui.title.tagline", ("a", players));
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

        // orbits the car behind the menu, closer in the garage
        void UpdateMenuCamera()
        {
            if (!chaseCamera) chaseCamera = FindAnyObjectByType<Cameras.ChaseCamera>();
            if (chaseCamera) chaseCamera.InputBlocked = menuOpen || IntroPlaying || view is View.Connecting or View.Syncing;
            if (IntroPlaying) return;
            WatchGarageArrival();
            bool showcase = view == View.Main && menuOpen;
            if (showcase && UseGarage())
            {
                UpdateGarage();
                if (garageActive) return;
            }
            else LeaveGarage();
            if (UpdateShowroomCamera()) return;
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
            // car sits right of the menu on the title
            Vector3 offset = Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, close ? 2.2f : 4.5f, -distance);
            var cam = chaseCamera.transform;
            cam.position = focus + offset;
            cam.LookAt(focus);
            if (!close) cam.position -= cam.right * 4f;
            Fx.ModeGrading.FocusOn(focus);
        }

        void BuildMainMenu()
        {
            mainMenu = With(new VisualElement(), "panel", "main-panel", "anim-in", "anim-swoosh", "slide-left");
            var header = With(new VisualElement(), "page-header");
            header.Add(Loc.Bind(Btn("", () =>
            {
                if (garageActive) GarageBackStep();
                else ShowPage(Page.Title);
            }, "btn-small", "sound-back"), "ui.back"));
            pageTitle = Text("", "page-title");
            header.Add(pageTitle);
            mainMenu.Add(header);
            steamText = Text("", "muted");
            mainMenu.Add(steamText);

            errorText = Text("", "error", "grow");
            menuRejoin = Loc.Bind(Btn("", () => SessionManager.Instance?.Rejoin(), "btn-small"), "ui.rejoin");
            errorBox = Row(errorText, menuRejoin, Loc.Bind(Btn("", () => SessionManager.LastError = null, "btn-small"), "ui.ok"));
            mainMenu.Add(errorBox);

            tabBar = With(new VisualElement(), "segments", "page-tabs");
            tabBar.style.marginTop = 14;
            tabBar.Add(BarKey(-1));
            for (int i = 0; i < TabNames.Length; i++)
            {
                var index = (Tab)i;
                pageTabs.Add(Loc.Bind(Btn("", () => SelectTab(index), "tab"), TabNames[i]));
                tabBar.Add(pageTabs[i]);
            }
            tabBar.Add(BarKey(1));
            mainMenu.Add(tabBar);

            BuildSettingsTabs();

            tabPage = With(new VisualElement(), "page-body");
            tabPage.style.flexGrow = 1;
            tabPage.style.marginTop = 18;
            mainMenu.Add(tabPage);
            pageContent = tabPage;

            closeMenuButton = Loc.Bind(Btn("", () => menuOpen = false), "ui.closedrive");
            mainMenu.Add(closeMenuButton);
            root.Add(mainMenu);
            SelectTab(Tab.Create);
        }

        readonly List<Button> pageTabs = new();

        void SelectTab(Tab value)
        {
            tab = value;
            PlayIn(tabPage);
            for (int i = 0; i < pageTabs.Count; i++)
                pageTabs[i].EnableInClassList("tab--active", i == (int)tab);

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
            roomName ??= Loc.T("ui.create.defaultname", ("player", SessionManager.LocalPlayerName));
            tabPage.Add(Text(Loc.T("ui.create.name"), "muted"));
            var nameField = With(new TextField { value = roomName, maxLength = 32 }, "field");
            nameField.RegisterValueChangedCallback(e => roomName = e.newValue);
            tabPage.Add(nameField);

            var publicToggle = With(new Toggle(Loc.T("ui.create.public")) { value = roomIsPublic }, "toggle");
            var visibility = Text("", "muted");
            void UpdateVisibility() => visibility.text = roomIsPublic
                ? Loc.T("ui.create.public.on")
                : Loc.T("ui.create.public.off");
            publicToggle.RegisterValueChangedCallback(e =>
            {
                roomIsPublic = e.newValue;
                UpdateVisibility();
            });
            UpdateVisibility();
            tabPage.Add(publicToggle);
            tabPage.Add(visibility);
            var session = SessionManager.Instance;
            tabPage.Add(Text(Loc.T("ui.create.note", ("a", session ? session.MaxPlayers : 8)), "muted"));
            tabPage.Add(Spacer());
            var create = Btn(Loc.T("ui.create.button"), () => SessionManager.Instance.CreateRoom(roomName, roomIsPublic), "btn-primary");
            create.name = "create-room";
            tabPage.Add(create);
        }

        void BuildBrowseTab()
        {
            roomListHeader = Text("", "muted", "grow");
            tabPage.Add(Row(roomListHeader, Btn(Loc.T("ui.browse.refresh"), () => SessionManager.Instance.RefreshRoomList(), "btn-small")));
            roomList = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            roomList.style.flexGrow = 1;
            tabPage.Add(roomList);
        }

        void RefreshRoomList(SessionManager session)
        {
            SetText(roomListHeader, session.IsRefreshingRooms ? Loc.T("ui.browse.searching") : Loc.Plural("ui.browse.found", session.RoomList.Count));
            if (ReferenceEquals(shownRooms, session.RoomList)) return;
            shownRooms = session.RoomList;
            roomList.Clear();
            foreach (var room in session.RoomList)
            {
                var info = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexBasis = 0 } };
                info.Add(Text(room.Name));
                info.Add(Text(Loc.T(room.InGame ? "ui.browse.row.ingame" : "ui.browse.row", ("player", room.HostName), ("a", room.Players), ("b", room.MaxPlayers)), "muted"));
                var lobbyId = room.LobbyId;
                var join = Btn(Loc.T(room.IsFull ? "ui.browse.full" : "ui.join"),
                    () => SessionManager.Instance.JoinRoom(lobbyId), "btn-primary");
                join.SetEnabled(!room.IsFull);
                // in as a spectator: watches and films the match, mid-match too
                var watch = Btn(Loc.T("ui.browse.watch"), () => SessionManager.Instance.JoinRoom(lobbyId, true), "btn-small");
                watch.SetEnabled(!room.IsFull);
                var row = With(Row(info, watch, join), "list-row");
                BroadcastMotion.SlideIn(row, roomList.childCount);
                roomList.Add(row);
            }
            if (session.RoomList.Count == 0) roomList.Add(Text(Loc.T("ui.browse.empty"), "muted"));
        }

        void BuildCodeTab()
        {
            tabPage.Add(Text(Loc.T("ui.code.label", ("a", SteamLobbyService.CodeLength)), "muted"));
            var codeField = With(new TextField { value = joinCode, maxLength = SteamLobbyService.CodeLength }, "field");
            var join = Btn(Loc.T("ui.join"), () => SessionManager.Instance.JoinByCode(joinCode), "btn-primary");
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
            var watch = Btn(Loc.T("ui.code.watch"), () => SessionManager.Instance.JoinByCode(joinCode, spectate: true));
            watch.SetEnabled(false);
            codeField.RegisterValueChangedCallback(_ => watch.SetEnabled(SessionManager.Instance.SteamAvailable && joinCode.Trim().Length == SteamLobbyService.CodeLength));
            tabPage.Add(watch);
        }

        void BuildLocalTab()
        {
            tabPage.Add(Text(Loc.T("ui.local.note"), "muted"));
            tabPage.Add(Btn(Loc.T("ui.local.host"), () => SessionManager.Instance.HostLocal(), "btn-primary"));
            tabPage.Add(With(new VisualElement(), "gap"));
            tabPage.Add(Text(Loc.T("ui.local.address"), "muted"));
            var addressField = With(new TextField { value = localAddress, maxLength = 64 }, "field");
            addressField.RegisterValueChangedCallback(e => localAddress = e.newValue);
            tabPage.Add(addressField);
            tabPage.Add(Btn(Loc.T("ui.local.join"), () => SessionManager.Instance.JoinLocal(localAddress)));
        }

        void BuildPause()
        {
            pausePanel = With(new VisualElement(), "panel", "center-panel", "anim-in", "anim-swoosh", "pop");
            var title = Loc.Bind(Text("", "title"), "pause.title");
            pausePanel.Add(title);
            pauseLive = Loc.Bind(Text("", "pause-live"), "pause.live");
            pausePanel.Add(pauseLive);
            pausePanel.Add(Loc.Bind(Text("", "muted"), "pause.sub"));
            pausePanel.Add(With(new VisualElement(), "gap"));
            pauseButtons = new VisualElement();
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => menuOpen = false, "btn-primary"), "pause.resume"));
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () =>
            {
                menuOpen = false;
                if (Cameras.Studio.StudioCam.Instance) Cameras.Studio.StudioCam.Instance.Open();
            }), "pause.studio"));
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => ShowPauseSettings(true)), "pause.settings"));
            pauseButtons.Add(Loc.Bind(Btn(string.Empty, () => ShowPauseSettings(true, controls: true)), "pause.controls"));
            pauseLeaveButton = Btn(string.Empty, null, "btn-danger");
            pauseLeave = new AskTwice(pauseLeaveButton, "pause.leave", "ui.sure", () =>
            {
                var session = SessionManager.Instance;
                var gm = GameManager.Instance;
                if (session && session.IsHost && gm && gm.IsSpawned) gm.RequestEndMatch();
                else if (session) session.LeaveRoom();
            });
            pauseButtons.Add(pauseLeaveButton);
            pausePanel.Add(pauseButtons);

            var settings = new VisualElement();
            var scroll = With(new ScrollView(ScrollViewMode.Vertical), "pause-settings");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            settings.Add(scroll);
            settings.Add(Loc.Bind(Btn("", () => ShowPauseSettings(false), "btn-small", "sound-back"), "ui.back"));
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
            if (open && controls)
            {
                pauseSettingsScroll.Add(Loc.Bind(Text("", "section"), "ui.controls"));
                BuildControls(pauseSettingsScroll);
            }
            else if (open) BuildSettings(pauseSettingsScroll);
            Show(pauseButtons, !open);
            Show(pauseSettings, open);
        }

        void RefreshMenus()
        {
            var session = SessionManager.Instance;
            var gm = GameManager.Instance;

            bool title = view == View.Main && menuOpen && !IntroPlaying;
            Show(titleScreen, title && page == Page.Title);
            // not while the garage is driving the car out or walking out of the door
            bool card = title && page == Page.Title && !(garageActive && (driveStage != 0 || returnStage != 0 || arriveStage != 0 || quitStage != 0));
            if (card && titlePlayer.style.display == DisplayStyle.None) BuildTitlePlayer();
            Show(titlePlayer, card);
            // the garage's editor is the car on the lift itself, no page
            Show(mainMenu, title && page != Page.Title && (session || page != Page.Online) && !(garageActive && page == Page.Garage) && !ChestView);
            // the main menu's cars stand switched off; the engine is heard from the drive out of the garage and in free drive
            Audio.CarAudio.EnginesOff = view == View.Main && (menuOpen || garageActive) && driveStage == 0;
            bool roomShown = view == View.Room && menuOpen;
            if (roomShown && !roomPanelShown) RebuildRoomCar();
            roomPanelShown = roomShown;
            Show(roomPanel, roomShown);
            if (!(view == View.Room && menuOpen)) Show(modeTip, false);
            Show(roomHint, view == View.Room && !menuOpen);
            Show(pausePanel, view == View.Match && menuOpen && gm && gm.State != GameState.MatchEnd);
            // a question nobody answered is not still up the next time the menu opens
            if (!menuOpen || view != View.Match) pauseLeave.Calm();
            if (!roomShown) roomLeave.Calm();
            bool hosting = session && session.IsHost;
            pauseLeave.Say(hosting ? "pause.end" : "pause.leave", hosting && !session.IsPractice ? "ui.sure.match" : "ui.sure");
            if (pauseLive != null) Show(pauseLive, session && session.Mode != SessionMode.Solo);
            if (!menuOpen && pauseSettingsOpen) ShowPauseSettings(false);
            using (ChatMarker.Auto()) RefreshChat();

            Show(freeDriveButton, openMenuWithEscape && !garageActive);
            // in the garage, leaving to drive goes out through the door
            if (garageActive && closeMenuButton != null) Show(closeMenuButton, false);
            if (title && page == Page.Title)
            {
                bool steamOff = session && !session.SteamAvailable;
                SetText(titleSteam, session && session.SteamAvailable ? Loc.T("menu.steam", ("a", SteamBootstrap.LocalName)) : steamOff ? Loc.T("menu.steam.off") : "");
                titleSteam.EnableInClassList("title-footer--off", steamOff);
                Show(titleOnlineTag, steamOff);
                Show(spotOnlineTag, steamOff);
                string titleMessage = SessionManager.LastError;
                Show(titleError, !string.IsNullOrEmpty(titleMessage));
                SetText(titleError, titleMessage ?? string.Empty);
                Show(titleRejoin, session && SessionManager.CanRejoin && session.Status == SessionStatus.Offline);
            }

            if (errorBox != null && page != Page.Online) Show(errorBox, false);
            if (!session) return;
            if (view == View.Main && menuOpen && page == Page.Online)
            {
                SetText(steamText, session.SteamAvailable
                    ? Loc.T("menu.steam", ("a", SteamBootstrap.LocalName))
                    : Loc.T("ui.steam.failed"));
                steamText.EnableInClassList("error", !session.SteamAvailable);
                string error = SessionManager.LastError;
                Show(errorBox, !string.IsNullOrEmpty(error));
                SetText(errorText, error ?? string.Empty);
                Show(menuRejoin, SessionManager.CanRejoin && session.Status == SessionStatus.Offline);
                Show(closeMenuButton, false);
                if (tab == Tab.Browse) RefreshRoomList(session);
                var create = tabPage.Q<Button>("create-room");
                create?.SetEnabled(session.SteamAvailable);
            }
            if (view == View.Room && gm)
                using (RoomMarker.Auto()) RefreshRoom(session, gm);
        }

        static readonly Unity.Profiling.ProfilerMarker ChatMarker = new("GameUI.RefreshChat"), RoomMarker = new("GameUI.RefreshRoom"),
            RoomModesMarker = new("GameUI.RefreshRoomModes"), RoomRulesMarker = new("GameUI.RefreshRoomRules");
    }
}
