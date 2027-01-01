using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Modes.Hud;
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
        // the room in two columns round your own car: on the left the room's name and who is in it, on the right what will be
        // played with the match buttons under it. Modes, rules and settings open as pages over the whole screen; the garage
        // stays a drawer on the right, the car it changes is behind it
        enum RoomTab { Garage, Players, Modes, Rules, Settings }
        static readonly string[] RoomTabKeys = { "ui.room.garage", "room.tab.players", "room.tab.modes", "room.tab.rules", "ui.room.settings" };
        // all, then by HUD archetype
        static readonly string[] ModeFilterKeys = { "room.filter.all", "room.filter.race", "room.filter.elim", "room.filter.team", "room.filter.hunt", "room.filter.points" };
        const int RandomModeCount = 8;

        RoomTab roomTab = RoomTab.Garage;
        bool roomDrawerOpen;
        int roomModeFilter;
        TextField modeSearch;
        Button modeSearchClear;
        // as compared (Folded); empty: every mode
        string modeQuery = "";
        readonly Button[] roomTabButtons = new Button[5];
        readonly ScrollView[] roomDrawerPages = new ScrollView[5];
        Label roomPageTitle, roomPageHint, roomPresetNote;
        VisualElement roomPageHead, roomPresets;
        Button roomDoneButton, mapsButton;
        bool mapsOpen;
        string modesHint = "";
        ScrollView roomCarColumn;
        VisualElement roomDrawer, roomLeft, roomRoster;
        bool roomPanelShown;
        readonly List<Button> modeFilterChips = new();
        VisualElement roomTabs, roomTabPlayers, roomTabModes, roomTabRules, roomMaps;
        GlyphText roomHintKeys, roomHintMain, roomPadKeys;
        Button roomHomeTab;
        VisualElement roomHintPlayers;
        Label roomHintReady, roomHintStatus;

        // built fresh each time it opens: level, unlocks and the car may have changed since
        void RebuildRoomCar()
        {
            roomCarColumn.Clear();
            if (roomDrawerOpen && roomTab == RoomTab.Garage) OpenRoomEditor();
        }

        /// <summary>Opens that drawer; the open one's own button closes it.</summary>
        void OpenRoomTab(RoomTab tab)
        {
            bool close = roomDrawerOpen && roomTab == tab;
            ClearModeSearch();
            roomTab = tab;
            roomDrawerOpen = !close;
            roomShot = null;
            roomGarageOpen = roomDrawerOpen && tab == RoomTab.Garage;
            roomSettingsOpen = roomDrawerOpen && tab == RoomTab.Settings;
            RebuildRoomCar();
            roomSettings.Clear();
            if (roomSettingsOpen) BuildRoomSettings();
            if (roomDrawerOpen) PlayIn(roomDrawer);
        }

        /// <summary>Modes, rules and settings take the whole screen; only the garage needs the car in sight.</summary>
        bool RoomPageOpen => roomDrawerOpen && roomTab != RoomTab.Garage;

        // two columns side by side, all of it in sight at once on a wide screen
        void BuildRoomSettings()
        {
            roomSettings.Clear();
            for (int column = 0; column < 2; column++)
            {
                var list = With(new VisualElement(), "settings", "settings-column");
                BuildSettingsPart(list, column * 2);
                BuildSettingsPart(list, column * 2 + 1);
                roomSettings.Add(list);
            }
        }

        VisualElement ModeSearchRow()
        {
            modeSearch = With(new TextField { maxLength = 32 }, "field", "grow");
            modeSearch.textEdition.placeholder = Loc.T("room.modes.search");
            modeSearch.RegisterValueChangedCallback(e =>
            {
                modeQuery = Folded(e.newValue);
                // looks through all of them; a group's button narrows it again
                if (modeQuery.Length > 0) roomModeFilter = 0;
                Show(modeSearchClear, e.newValue.Length > 0);
                modesSignature = null;
            });
            modeSearch.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter)) return;
                CloseModeSearch();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            modeSearchClear = Loc.Bind(Btn("", ClearModeSearch, "btn-small"), "room.modes.search.clear");
            Show(modeSearchClear, false);
            return With(Row(modeSearch, modeSearchClear), "mode-search");
        }

        bool ModeSearchFocused
        {
            get
            {
                var focused = modeSearch?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == modeSearch || modeSearch.Contains(focused));
            }
        }

        // leaves the box, keeps what is written; the same Enter must not open the chat
        void CloseModeSearch()
        {
            modeSearch.Blur();
            chatClosedFrame = Time.frameCount;
        }

        void ClearModeSearch()
        {
            if (modeSearch == null) return;
            if (ModeSearchFocused) modeSearch.Blur();
            modeSearch.value = "";
        }

        // small letters without accents, both Turkish i's as one: "yaris" finds YARIŞ
        static string Folded(string text)
        {
            var folded = new System.Text.StringBuilder();
            foreach (char c in (text ?? "").Normalize(System.Text.NormalizationForm.FormD))
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                    folded.Append(c == 'ı' ? 'i' : char.ToLowerInvariant(c));
            return folded.ToString().Trim();
        }

        bool ModeListed(Modes.GameMode mode) =>
            mode && InModeFilter(mode, roomModeFilter) && (modeQuery.Length == 0 || Folded(mode.DisplayName).Contains(modeQuery));

        void CloseRoomDrawer()
        {
            if (roomDrawerOpen) OpenRoomTab(roomTab);
        }

        void BuildRoom()
        {
            // an overlay over the lobby: only its plates take clicks
            roomPanel = With(new VisualElement(), "room-panel", "room-overlay");
            roomPanel.pickingMode = PickingMode.Ignore;

            roomTitle = Text("", "header");
            roomCode = Text("", "room-code");
            var copy = Loc.Bind(Btn("", null, "btn-small"), "ui.room.copy");
            copy.clicked += () =>
            {
                GUIUtility.systemCopyBuffer = SessionManager.Instance.RoomCode;
                copy.text = Loc.T("ui.room.copied");
                copy.schedule.Execute(() => copy.text = Loc.T("ui.room.copy")).ExecuteLater(1200);
            };
            roomCodeRow = With(Row(Loc.Bind(Text("", "room-code-caption"), "ui.room.code"), roomCode, copy), "room-code-row");
            roomVisibility = Text("", "muted");
            var titlePlate = With(new VisualElement(), "room-plate", "room-title-plate", "anim-in", "slide-left");
            titlePlate.Add(roomTitle);
            titlePlate.Add(roomVisibility);
            titlePlate.Add(roomCodeRow);
            var left = With(new VisualElement(), "room-left");
            left.pickingMode = PickingMode.Ignore;
            left.Add(titlePlate);
            roomPanel.Add(left);
            roomLeft = left;

            // invite, leave and hide sit under the room's name
            inviteButton = Loc.Bind(Btn(string.Empty, () => SessionManager.Instance.InviteFriends(), "btn-small"), "ui.room.invite");
            leaveButton = Btn(string.Empty, null, "btn-small", "btn-danger");
            roomLeave = new AskTwice(leaveButton, "pause.leave", "ui.sure", () => SessionManager.Instance.LeaveRoom());
            var hide = Loc.Bind(Btn(string.Empty, () => menuOpen = false, "btn-small"), "ui.room.hide");
            // watch and film the matches instead of driving in them (and back)
            spectateButton = Btn(string.Empty, () =>
            {
                var me = NetworkPlayer.Local;
                if (me) me.RequestSpectator(!me.IsSpectator);
            }, "btn-small");
            roomCodeRow.Add(inviteButton);
            titlePlate.Add(With(Row(hide, spectateButton, leaveButton), "room-corner"));
            // test only: a level up, and with it a turn at the prize wheel. remove before release
            var devLevel = Loc.Bind(Btn(string.Empty, null, "btn-small", "dev-level"), "ui.room.devlevel");
            devLevel.clicked += () =>
            {
                if (Progression.AddLevel())
                {
                    if (RoomEditorOpen) RefreshEditor();
                    return;
                }
                devLevel.text = Loc.T("ui.level.max");
                devLevel.schedule.Execute(() => devLevel.text = Loc.T("ui.room.devlevel")).ExecuteLater(1200);
            };
            titlePlate.Add(devLevel);

            // who is in the room, under its name: a row a player, ready or not, and the free places after them
            var roster = With(new VisualElement(), "room-plate", "room-roster", "anim-in", "slide-left");
            roomRosterHead = Text("", "section", "roster-head");
            roomRosterReady = Text("", "roster-ready");
            roster.Add(With(Row(roomRosterHead, Spacer(), roomRosterReady), "roster-head-row"));
            var rosterList = With(new ScrollView(ScrollViewMode.Vertical), "roster-list");
            rosterList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            roomPlayers = rosterList;
            roster.Add(rosterList);
            roomSpectators = Text("", "muted", "roster-spectators");
            roster.Add(roomSpectators);
            left.Add(roster);
            roomRoster = roster;

            // what will be played, while no drawer is out: the picked modes and the rules in short, each opening its drawer
            roomSummary = With(new VisualElement(), "room-plate", "room-drawer", "room-summary", "anim-in", "slide-right");
            summaryModesHead = Text("", "section");
            summaryModesOpen = Btn(string.Empty, () => OpenRoomTab(RoomTab.Modes), "btn-small");
            roomSummary.Add(With(Row(summaryModesHead, Spacer(), summaryModesOpen), "summary-head"));
            summaryModes = With(new VisualElement(), "summary-modes");
            roomSummary.Add(summaryModes);
            summaryModesNote = Text("", "muted", "summary-note");
            roomSummary.Add(summaryModesNote);
            summaryRulesHead = Text("", "section");
            summaryRulesOpen = Btn(string.Empty, () => OpenRoomTab(RoomTab.Rules), "btn-small");
            roomSummary.Add(With(Row(summaryRulesHead, Spacer(), summaryRulesOpen), "summary-head"));
            summaryRules = With(new VisualElement(), "summary-rules");
            roomSummary.Add(summaryRules);
            roomPanel.Add(roomSummary);

            roomDrawer = With(new VisualElement(), "room-plate", "room-drawer", "anim-in", "slide-right");
            roomPanel.Add(roomDrawer);
            ScrollView Page(RoomTab tab)
            {
                var page = With(new ScrollView(ScrollViewMode.Vertical), "room-drawer-page");
                page.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                roomDrawer.Add(page);
                roomDrawerPages[(int)tab] = page;
                return page;
            }
            roomCarColumn = Page(RoomTab.Garage);
            var playersPage = Page(RoomTab.Players);
            var modesPage = Page(RoomTab.Modes);
            var rulesPage = Page(RoomTab.Rules);
            var settingsPage = Page(RoomTab.Settings);
            roomLobby = roomDrawer;

            roomTabPlayers = With(new VisualElement(), "room-tab-page");
            playersPage.Add(roomTabPlayers);
            roomPlayersHeader = Text("", "section", "room-column-head");
            roomTabPlayers.Add(roomPlayersHeader);
            addBotButton = Btn(string.Empty, () => SessionManager.Instance.AddBot(), "btn-small");
            removeBotButton = Btn(string.Empty, () => SessionManager.Instance.RemoveBot(), "btn-small");
            Loc.Bind(addBotButton, "room.bot.add");
            Loc.Bind(removeBotButton, "room.bot.remove");
            roomBots = Row(addBotButton, removeBotButton);
            roomTabPlayers.Add(roomBots);

            roomTabModes = With(new VisualElement(), "room-tab-page");
            modesPage.Add(roomTabModes);
            roomModeLabel = Text("", "room-mode-count");
            var all = Loc.Bind(Btn(string.Empty, () => GameManager.Instance.SetAllModes(true), "btn-small"), "room.modes.all");
            var none = Loc.Bind(Btn(string.Empty, () => GameManager.Instance.SetAllModes(false), "btn-small"), "room.modes.none");
            var random = Btn(string.Empty, () => GameManager.Instance.SetRandomModes(RandomModeCount), "btn-small");
            Loc.Bind(random, () => Loc.T("room.modes.random", ("a", RandomModeCount)));
            roomModeButtons = Row(all, none, random);
            var filters = With(new VisualElement(), "segments", "room-mode-filters");
            for (int i = 0; i < ModeFilterKeys.Length; i++)
            {
                int filter = i;
                var chip = Loc.Bind(Btn(string.Empty, () =>
                {
                    roomModeFilter = filter;
                    modesSignature = null;
                }, "chip"), ModeFilterKeys[i]);
                modeFilterChips.Add(chip);
                filters.Add(chip);
            }
            // one row over the cards: how many are in, the groups, the search, all / none / random
            roomTabModes.Add(With(Row(roomModeLabel, filters, ModeSearchRow(), Spacer(), roomModeButtons), "room-mode-head"));
            roomModes = With(new VisualElement(), "mode-cards");
            roomTabModes.Add(roomModes);
            // the maps are chance unless the host cares: out of the way until asked for
            mapsButton = Btn(string.Empty, () =>
            {
                mapsOpen = !mapsOpen;
                modesSignature = null;
                if (mapsOpen) modesPage.schedule.Execute(() => modesPage.ScrollTo(roomMaps)).ExecuteLater(60);
            }, "btn-small");
            roomModeButtons.Insert(0, mapsButton);
            roomMaps = With(new VisualElement(), "rule-grid");
            roomTabModes.Add(roomMaps);

            roomTabRules = With(new VisualElement(), "room-tab-page");
            rulesPage.Add(roomTabRules);
            roomRulesSection = new VisualElement();
            roomPresets = With(new VisualElement(), "preset-cards");
            roomRulesSection.Add(roomPresets);
            roomPresetNote = Text("", "muted", "preset-note");
            roomRulesSection.Add(roomPresetNote);
            roomRules = With(new VisualElement(), "rule-grid");
            roomRulesSection.Add(roomRules);
            roomTabRules.Add(roomRulesSection);

            roomSettings = With(new VisualElement(), "page-body", "settings-columns");
            settingsPage.Add(roomSettings);
            // the garage builds straight into its page
            roomGarage = roomCarColumn;

            // the room's sections in one bar that never moves: the room itself first, then its pages (players have none, their
            // boards are always out)
            roomTabs = With(new VisualElement(), "segments", "room-tabstrip", "anim-in", "slide-right");
            roomHomeTab = Loc.Bind(Btn(string.Empty, CloseRoomDrawer, "tab"), "room.tab.home");
            roomTabs.Add(BarKey(-1));
            roomTabs.Add(roomHomeTab);
            for (int i = 0; i < roomTabButtons.Length; i++)
            {
                var tab = (RoomTab)i;
                roomTabButtons[i] = Btn(string.Empty, () =>
                {
                    if (!roomDrawerOpen || roomTab != tab) OpenRoomTab(tab);
                }, "tab");
                roomTabs.Add(roomTabButtons[i]);
            }
            Show(roomTabButtons[(int)RoomTab.Players], false);
            roomGarageButton = roomTabButtons[(int)RoomTab.Garage];
            // last on the bar (RoomPages)
            roomTabs.Add(roomGarageButton);
            roomTabs.Add(BarKey(1));
            roomSettingsButton = roomTabButtons[(int)RoomTab.Settings];
            roomPanel.Add(roomTabs);

            // a page's name and what to do on it, where the room's name stands otherwise
            roomPageHead = With(new VisualElement(), "room-page-head", "anim-in", "slide-left");
            roomPageHead.pickingMode = PickingMode.Ignore;
            roomPageTitle = Text("", "header");
            roomPageHint = Text("", "room-page-hint");
            roomPageHead.Add(roomPageTitle);
            roomPageHead.Add(roomPageHint);
            roomPanel.Add(roomPageHead);

            readyButton = Btn(string.Empty, () =>
            {
                if (NetworkPlayer.Local) NetworkPlayer.Local.ToggleReady();
            }, "btn-good");
            startButton = Btn(string.Empty, () => GameManager.Instance.HostStart(), "btn-primary");
            // out of a page or the garage, back to the room
            roomDoneButton = Loc.Bind(Btn(string.Empty, CloseRoomDrawer, "btn-primary", "sound-back"), "room.page.done");
            // bottom right: what the room waits for, and under it the one button to press (the host starts, a guest gets
            // ready, a page is closed)
            roomHostButtons = With(new VisualElement(), "room-main-buttons", "anim-in", "slide-up");
            roomHostButtons.pickingMode = PickingMode.Ignore;
            roomInfo = Text("", "summary-status");
            roomHostButtons.Add(roomInfo);
            roomHostButtons.Add(readyButton);
            roomHostButtons.Add(startButton);
            roomHostButtons.Add(roomDoneButton);
            roomPanel.Add(roomHostButtons);
            roomPadKeys = With(new GlyphText(), "room-pad-keys");
            roomPanel.Add(roomPadKeys);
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

            // driving about in the lobby: who is ready, what the room waits for and the key that answers it
            roomHint = With(new VisualElement(), "lobby-card", "anim-in", "slide-left");
            roomHint.pickingMode = PickingMode.Ignore;
            roomHintReady = Text("", "lobby-card-ready");
            roomHintCode = Text("", "lobby-card-code");
            roomHint.Add(With(Row(roomHintReady, Spacer(), roomHintCode), "lobby-card-head"));
            roomHintPlayers = With(new VisualElement(), "lobby-card-players");
            roomHint.Add(roomHintPlayers);
            roomHintStatus = Text("", "lobby-card-status");
            roomHintStatus.enableRichText = false;
            roomHint.Add(roomHintStatus);
            roomHintMain = With(new GlyphText(), "lobby-card-main");
            roomHint.Add(roomHintMain);
            roomHintKeys = With(GlyphText.FromKey("room.bar.keys"), "lobby-card-keys");
            roomHint.Add(roomHintKeys);
            foreach (var e in roomHint.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            root.Add(roomHint);
        }

        Button spectateButton;

        void ToggleRoomGarage() => OpenRoomTab(RoomTab.Garage);

        void ToggleRoomSettings() => OpenRoomTab(RoomTab.Settings);

        void ShowRoomPage()
        {
            // your car is being changed: the editor has the screen, nothing of the room over it
            bool car = roomGarageOpen;
            Show(roomDrawer, roomDrawerOpen && !car);
            Show(roomSummary, !roomDrawerOpen);
            bool page = RoomPageOpen;
            roomDrawer.EnableInClassList("room-drawer--page", page);
            Show(roomLeft, !page && !car);
            Show(roomTabs, !car);
            // the chat takes the same place while it is out
            Show(roomPadKeys, PadActive() && !car && chatPanel.style.display == DisplayStyle.None);
            roomPadKeys.EnableInClassList("room-pad-keys--page", page);
            roomPadKeys.Key = page && roomTab == RoomTab.Modes ? "room.pad.modes" : page ? "room.pad.page" : "room.pad.home";
            Show(roomPageHead, page);
            Show(roomInfo, !roomDrawerOpen);
            Show(roomDoneButton, roomDrawerOpen && !car);
            roomHomeTab.EnableInClassList("tab--active", !roomDrawerOpen);
            for (int i = 0; i < roomTabButtons.Length; i++)
            {
                Show(roomDrawerPages[i], (int)roomTab == i);
                roomTabButtons[i].EnableInClassList("tab--active", roomDrawerOpen && (int)roomTab == i);
            }
        }

        const float RoomCheckEvery = 0.25f;
        int roomShownKey;
        float roomCheckAt;
        ulong hornsFor;
        float hornsFrom;

        // everything the room screen shows that should show at once; the rest (names, Steam's room) waits for the next check
        int RoomKey(SessionManager session, GameManager gm)
        {
            var key = new HashCode();
            key.Add((int)session.Mode);
            key.Add(session.IsHost);
            key.Add(session.BotCount);
            key.Add(session.CanAddBot);
            key.Add(session.MaxPlayers);
            key.Add((int)gm.State);
            key.Add(gm.Rules.GetHashCode());
            for (int i = 0; i < gm.Modes.Count; i++) key.Add(gm.IsModeEnabled(i) ? gm.MapPickMask(i) : -1);
            foreach (var p in gm.Players)
            {
                if (!p) continue;
                key.Add(p.NetworkObjectId);
                key.Add(p.NameKey);
                key.Add(p.IsReady);
                key.Add(p.IsBot);
                key.Add(p.Color);
                key.Add(p.Ping / 20);
            }
            foreach (var p in NetworkPlayer.Spectators)
                if (p) key.Add(p.NetworkObjectId);
            key.Add(NetworkPlayer.Local ? NetworkPlayer.Local.NetworkObjectId + 1 : 0);
            key.Add(NetworkPlayer.Local && NetworkPlayer.Local.IsSpectator);
            key.Add((int)roomTab);
            key.Add(roomDrawerOpen);
            key.Add(roomModeFilter);
            key.Add(modeQuery);
            key.Add(rulesAdvanced);
            key.Add(Loc.Language);
            key.Add(Controls.PadInput.Active);
            return key.ToHashCode();
        }

        void RefreshRoom(SessionManager session, GameManager gm)
        {
            // built again only when something in it changed: every frame it made the texts of the whole screen anew
            int key = RoomKey(session, gm);
            bool asked = playersSignature == null || modesSignature == null || rulesSignature == null;
            if (key == roomShownKey && !asked && UiClock.Now < roomCheckAt) return;
            roomShownKey = key;
            roomCheckAt = UiClock.Now + RoomCheckEvery;

            ShowRoomPage();
            SetText(roomTitle, session.RoomName ?? Loc.T("ui.room.untitled"));
            SetText(roomCode, session.RoomCode);
            bool solo = session.Mode == SessionMode.Solo;
            Show(roomCodeRow, !solo);
            SetText(roomVisibility, Loc.T(solo ? "ui.room.vis.solo"
                : session.Mode == SessionMode.LocalTest ? "ui.room.vis.local"
                : session.RoomIsPublic ? "ui.room.vis.public" : "ui.room.vis.private"));
            string titleKey = roomTab switch
            {
                RoomTab.Modes => session.IsHost ? "room.page.modes" : "room.page.modes.guest",
                RoomTab.Rules => "room.tab.rules",
                RoomTab.Players => "room.page.players",
                _ => "ui.room.settings",
            };
            SetText(roomPageTitle, Loc.T(titleKey));
            Show(roomBots, session.IsHost && !session.IsPractice);
            addBotButton.SetEnabled(session.CanAddBot);
            removeBotButton.SetEnabled(session.BotCount > 0);
            SetText(roomPlayersHeader, Loc.T("room.players.header", ("a", gm.Players.Count), ("b", session.MaxPlayers)));
            SetTabText(RoomTab.Players, Loc.T(RoomTabKeys[1], ("a", gm.Players.Count), ("b", session.MaxPlayers)));
            SetTabText(RoomTab.Modes, Loc.T(RoomTabKeys[2], ("a", gm.EnabledModeCount), ("b", gm.Modes.Count)));
            SetTabText(RoomTab.Rules, Loc.T(RoomTabKeys[3]));
            SetTabText(RoomTab.Garage, Loc.T(RoomTabKeys[0]));
            SetTabText(RoomTab.Settings, Loc.T(RoomTabKeys[4]));

            // ping in 20 ms steps, so the list isn't rebuilt every millisecond
            string signature = string.Join("|", gm.Players.Select(p => $"{p.NetworkObjectId}:{p.DisplayName}:{p.IsReady}:{p.Color}:{p.IsBot}:{p.Ping / 20}"))
                               + "#" + string.Join("|", NetworkPlayer.Spectators.Where(p => p).Select(p => p.DisplayName))
                               + session.IsHost + session.MaxPlayers + session.CanAddBot + session.IsPractice + Loc.Language;
            if (signature != playersSignature)
            {
                // newly ready players light up with a chime, not on first join
                bool known = playersSignature != null;
                playersSignature = signature;
                bool newlyReady = false;
                roomPlayers.Clear();
                roomHintPlayers.Clear();
                foreach (var player in gm.Players) roomHintPlayers.Add(LobbyRow(session, player));
                int joined = 0;
                NetworkPlayer honker = null;
                // the room you walk into is not news: horns only for those who come after you, a moment in
                var me = NetworkPlayer.Local;
                ulong meId = me ? me.NetworkObjectId + 1 : 0;
                if (meId != hornsFor)
                {
                    hornsFor = meId;
                    hornsFrom = Time.unscaledTime + 2f;
                }
                bool hornsOn = known && meId != 0 && Time.unscaledTime >= hornsFrom;
                foreach (var player in gm.Players)
                {
                    var board = RosterRow(session, player);
                    // a player new to the wall rises in, the rest stay put when the wall is rebuilt
                    if (roomRowsShown.Add(player.NetworkObjectId))
                    {
                        BroadcastMotion.SlideIn(board, joined++, -40f);
                        // someone walking in says hello with their own horn; not you, not a bot, not the whole room on arrival
                        if (hornsOn && !honker && player != me && !player.IsBot) honker = player;
                    }
                    if (player.IsReady && known && !readyShown.Contains(player.NetworkObjectId))
                    {
                        Flash(board, "roster-row--flash", 260);
                        newlyReady = true;
                        if (player != NetworkPlayer.Local) feed.Push(player.DisplayName, Loc.T("ui.feed.ready"), player.Color);
                    }
                    roomPlayers.Add(board);
                }
                readyShown.Clear();
                foreach (var player in gm.Players)
                    if (player.IsReady) readyShown.Add(player.NetworkObjectId);
                if (newlyReady) SoundBank.PlayUi(SoundBank.UiReady, 0.55f);
                if (honker)
                {
                    var car = honker.Car;
                    SoundBank.PlayUi(SoundBank.HornOf(honker.Horn, car ? car.BodyBounds.size.z : 4.5f), 0.45f);
                }
                int free = session.MaxPlayers - gm.Players.Count - NetworkPlayer.Spectators.Count;
                if (free > 0) roomPlayers.Add(FreeRow(session, free));
                // spectators: in the room, never in a round
                var watching = NetworkPlayer.Spectators.Where(p => p).Select(p => p.DisplayName).ToList();
                roomSpectators.text = watching.Count > 0 ? Loc.T("ui.room.spectators", ("a", string.Join(", ", watching))) : "";
                roomSpectators.enableRichText = false;
                Show(roomSpectators, watching.Count > 0);
            }
            RefreshRosterHead(session, gm);
            RefreshRoomSummary(session, gm);

            using (RoomModesMarker.Auto()) RefreshRoomModes(session, gm);
            using (RoomRulesMarker.Auto()) RefreshRoomRules(session, gm);
            SetText(roomPageHint, roomTab switch
            {
                RoomTab.Modes => modesHint,
                RoomTab.Rules => Loc.T(session.IsHost ? "room.page.rules.hint" : "room.page.rules.hint.guest"),
                _ => "",
            });

            var local = NetworkPlayer.Local;
            bool spectator = local && local.IsSpectator;
            bool imReady = local && local.IsReady;
            Show(readyButton, !session.IsHost && !spectator && !roomDrawerOpen);
            readyButton.SetEnabled(local);
            readyButton.EnableInClassList("btn-good", !imReady);
            Show(spectateButton, !solo && local);
            string watchText = Loc.T(spectator ? "ui.room.play" : "ui.room.spectate");
            if (spectateButton.text != watchText) spectateButton.text = watchText;
            readyButton.text = Loc.T(imReady ? "ui.room.unready" : "ui.room.ready");
            bool canStart = gm.HostCanStart;
            Show(startButton, session.IsHost && !roomDrawerOpen);
            startButton.SetEnabled(canStart);
            startButton.EnableInClassList("btn-waiting", !canStart);
            if (startButton.text != Loc.T("room.start")) startButton.text = Loc.T("room.start");
            // the button always says what it does; this line says why it cannot be pressed yet, or what comes next
            var waited = gm.Players.Where(p => p && !p.IsBot && !p.IsReady && !p.IsHostPlayer).Select(p => p.DisplayName).ToList();
            roomInfo.enableRichText = false;
            roomInfo.EnableInClassList("summary-status--go", session.IsHost ? canStart : imReady);
            SetText(roomInfo, gm.EnabledModeCount == 0 ? Loc.T(session.IsHost ? "ui.room.info.pickmode" : "ui.room.info.waitmode")
                : solo ? Loc.T("ui.room.info.solo.press")
                : spectator && !session.IsHost ? Loc.T("ui.room.info.waithost")
                : !session.IsHost ? Loc.T(imReady ? "ui.room.info.youready" : "ui.room.info.pressready")
                : canStart ? Loc.T("ui.room.info.allready")
                : gm.Players.Count < gm.MinPlayersToStart ? Loc.T("ui.room.info.few", ("a", gm.MinPlayersToStart))
                : Loc.T("ui.room.info.waitnames", ("a", string.Join(", ", waited))));
            Show(inviteButton, session.Mode == SessionMode.Steam);
            roomLeave.Say(solo ? "ui.room.leave.solo" : session.IsHost ? "ui.room.leave.host" : "pause.leave", "ui.sure", ask: !solo);

            // the host and bots never wait
            int set = gm.Players.Count(p => p && (p.IsReady || p.IsBot || p.IsHostPlayer));
            SetText(roomHintReady, solo ? Loc.T("room.bar.solo", ("a", session.BotCount)) : Loc.T("room.bar.ready", ("a", set), ("b", gm.Players.Count)));
            roomHintReady.EnableInClassList("lobby-card-ready--go", solo || canStart);
            Show(roomHintCode, !solo);
            SetText(roomHintCode, session.RoomCode);
            SetText(roomHintStatus, roomInfo.text);
            Show(roomHintMain, !spectator || session.IsHost);
            roomHintMain.Key = session.IsHost ? "room.bar.main.start" : imReady ? "room.bar.main.unready" : "room.bar.main.ready";
            roomHintMain.EnableInClassList("lobby-card-main--start", session.IsHost && canStart);
            roomHintMain.EnableInClassList("lobby-card-main--ready", !session.IsHost && !imReady);
            roomHintKeys.Key = Controls.PadInput.Active ? "room.bar.keys.pad" : solo ? "room.bar.keys.solo" : "room.bar.keys";
        }

        void RefreshRoomModes(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            string modes = string.Concat(Enumerable.Range(0, gm.Modes.Count).Select(i => gm.IsModeEnabled(i) ? "1" : "0")) + host + roomModeFilter + mapsOpen + Loc.Language + modeQuery + "|"
                           + string.Join(",", Enumerable.Range(0, gm.Modes.Count).Select(gm.MapPickMask));
            if (modes == modesSignature) return;
            modesSignature = modes;
            int chosen = gm.EnabledModeCount, total = gm.Modes.Count;
            Show(roomModeButtons, host);
            roomModeLabel.text = Loc.T("room.modes.count", ("a", chosen), ("b", total));
            for (int i = 0; i < modeFilterChips.Count; i++) modeFilterChips[i].EnableInClassList("chip--active", i == roomModeFilter);
            modesHint = chosen == 0
                ? Loc.T(host ? "room.modes.empty.host" : "room.modes.empty")
                : chosen == 1 ? gm.Modes[Enumerable.Range(0, total).First(gm.IsModeEnabled)].Instructions
                : Loc.T(host ? "room.modes.info.host" : "room.modes.info");
            roomModes.Clear();
            Show(modeTip, false);
            for (int i = 0; i < total; i++)
                if (ModeListed(gm.Modes[i])) roomModes.Add(ModeChip(gm, i, host));
            if (roomModes.childCount == 0) roomModes.Add(Text(Loc.T("room.modes.search.none"), "muted", "mode-search-none"));

            // the host's map picks, a row for each picked mode with more than one map
            roomMaps.Clear();
            bool HasMaps(int i) => ModeListed(gm.Modes[i]) && gm.IsModeEnabled(i) && gm.Modes[i].MapOptionCount > 1;
            Show(mapsButton, host && Enumerable.Range(0, total).Any(HasMaps));
            mapsButton.text = Loc.T(mapsOpen ? "room.maps.hide" : "room.maps.show");
            if (!host || !mapsOpen) return;
            for (int i = 0; i < total; i++)
            {
                if (!HasMaps(i)) continue;
                roomMaps.Add(MapPickRow(gm, i));
            }
        }

        static VisualElement MapPickRow(GameManager gm, int index)
        {
            var mode = gm.Modes[index];
            int mask = gm.MapPickMask(index);
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(mode.DisplayName, "rule-title"));
            var chips = With(new VisualElement(), "chips");
            var any = Btn(Loc.T("room.maps.any"), () => GameManager.Instance.ToggleMapPick(index, -1), "chip");
            any.EnableInClassList("chip--active", mask == 0);
            chips.Add(any);
            for (int i = 0; i < Mathf.Min(mode.MapOptionCount, 31); i++)
            {
                int option = i;
                var chip = Btn(mode.MapOptionName(i), () => GameManager.Instance.ToggleMapPick(index, option), "chip");
                chip.EnableInClassList("chip--active", (mask & (1 << i)) != 0);
                chips.Add(chip);
            }
            row.Add(chips);
            return row;
        }

        static bool InModeFilter(Modes.GameMode mode, int filter) => filter switch
        {
            1 => mode.HudLayout == HudArchetype.Race,
            2 => mode.HudLayout == HudArchetype.Elimination,
            3 => mode.HudLayout == HudArchetype.Team,
            4 => mode.HudLayout == HudArchetype.Asymmetric,
            5 => mode.HudLayout is HudArchetype.Points or HudArchetype.Special,
            _ => true,
        };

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

            // a cartridge: the mode's own colour on its label, the icon on it, a lamp in the corner lit while it is in
            var (_, accent) = ModeCard.LookOf(mode);
            var label = With(new VisualElement(), "mode-cart-label");
            label.style.backgroundColor = on ? accent : Color.Lerp(accent, new Color(0.09f, 0.12f, 0.18f), 0.7f);
            var logo = With(new VisualElement(), "mode-logo");
            var icon = ModeIcon(mode);
            if (icon) logo.style.backgroundImage = icon;
            else logo.Add(With(new Label(mode.DisplayName.Substring(0, 1)), "mode-logo-letter"));
            label.Add(logo);
            card.Add(label);
            card.Add(With(new Label(mode.DisplayName), "mode-name"));
            bool teams = mode.HudLayout is HudArchetype.Team or HudArchetype.Asymmetric;
            card.Add(With(new Label(Loc.T(teams ? "room.mode.teams" : "room.mode.solo")), "mode-meta"));
            // in: a green tick; out: an empty box
            var box = With(new VisualElement(), "mode-check");
            if (on) box.Add(Tick());
            card.Add(box);
            foreach (var child in card.Query<VisualElement>().ToList())
                if (child != card) child.pickingMode = PickingMode.Ignore;
            return card;
        }

        static readonly Dictionary<Type, Texture2D> ModeIcons = new();

        // Resources/ModeIcons/{class}, drawn by ArtSource/UI/mode_icons.py
        static Texture2D ModeIcon(Modes.GameMode mode)
        {
            var type = mode.GetType();
            if (!ModeIcons.TryGetValue(type, out var icon))
                ModeIcons[type] = icon = Resources.Load<Texture2D>($"ModeIcons/{type.Name}");
            return icon;
        }

        void ShowModeTip(VisualElement card, Modes.GameMode mode)
        {
            modeTipTitle.text = mode.DisplayName;
            modeTipText.text = mode.Instructions;
            var (_, accent) = ModeCard.LookOf(mode);
            modeTip.style.borderTopColor = accent;
            var at = root.WorldToLocal(card.worldBound.position);
            modeTip.style.width = ModeTipWidth;
            // beside it, on the side with room
            modeTip.style.left = at.x > ModeTipWidth + 32f ? at.x - ModeTipWidth - 16f : at.x + card.layout.width + 16f;
            // anchor to the card's bottom when low on screen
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

        // two bars instead of a glyph the font may lack
        static VisualElement Tick()
        {
            var tick = With(new VisualElement(), "tick");
            tick.Add(With(new VisualElement(), "tick-bar", "tick-bar--short"));
            tick.Add(With(new VisualElement(), "tick-bar", "tick-bar--long"));
            return tick;
        }

        void RefreshRoomRules(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            int players = gm.Players.Count;
            var rules = gm.Rules;
            bool cops = Enabled<Modes.CopsAndRobbersMode>(gm), football = Enabled<Modes.FootballMode>(gm),
                flags = Enabled<Modes.CaptureTheFlagMode>(gm), sumo = Enabled<Modes.SumoMode>(gm),
                hunt = Enabled<Modes.NightHuntMode>(gm), traffic = Enabled<Modes.TrafficHuntMode>(gm), kings = Enabled<Modes.KingCarMode>(gm),
                paint = Enabled<Modes.PaintMode>(gm), derby = Enabled<Modes.DerbyMode>(gm), hill = Enabled<Modes.KingOfTheHillMode>(gm),
                race = EnabledExactly<Modes.RaceMode>(gm), combat = Enabled<Modes.CombatRaceMode>(gm);
            bool bots = session.BotCount > 0 || session.Mode == SessionMode.Solo;
            bool anyMode = gm.EnabledModeCount > 0;
            // no mode picked: every mode plays, the races too, so their laps can be set
            if (!anyMode)
            {
                race = gm.Modes.Any(m => m && m.GetType() == typeof(Modes.RaceMode));
                combat = gm.Modes.Any(m => m is Modes.CombatRaceMode);
            }
            bool twistsMatter = !anyMode || AnyEnabled(gm, m => m.AllowsMutators);
            bool dronesMatter = !anyMode || AnyEnabled(gm, m => m.Chaos != Modes.ChaosKind.None);
            string signature = $"{host}:{players}:{rules.Cops}:{rules.FootballRed}:{rules.FlagRed}:{rules.SumoTeams}:{rules.SumoRed}:" +
                               $"{rules.BoostPower}:{rules.BoostDelay}:{rules.BoostRefill}:{rules.Creatures}:{rules.MuffleSeconds}:" +
                               $"{rules.MuffleRefill}:{rules.Chasers}:{rules.Traffic}:{rules.KingRed}:{cops}{football}{flags}{sumo}{hunt}{traffic}{kings}" +
                               $"{paint}{derby}{hill}{race}{combat}{bots}:{rules.GetHashCode()}:{Loc.Language}:{rulesAdvanced}:{twistsMatter}{dronesMatter}";
            if (signature == rulesSignature) return;
            rulesSignature = signature;
            roomRules.Clear();
            Show(roomRulesSection, true);

            var preset = MatchRules.Presets.Cast<MatchRules.Preset?>().FirstOrDefault(p => rules.Matches(p.Value));
            roomPresets.Clear();
            foreach (var choice in MatchRules.Presets) roomPresets.Add(PresetCard(choice, preset == choice, host));
            SetText(roomPresetNote, preset.HasValue ? "" : Loc.T("ui.rules.preset.custom.desc"));
            Show(roomPresetNote, !preset.HasValue);

            int points = gm.PointsToWin;
            roomRules.Add(StepRow(Loc.T("ui.rules.points"), Loc.T("ui.rules.points.value", ("a", points)), host,
                points > MatchRules.MinPoints, points < MatchRules.MaxPoints,
                step => EditRules((ref MatchRules r) => r.Points = (byte)Mathf.Clamp(points + step * MatchRules.PointsStep, MatchRules.MinPoints, MatchRules.MaxPoints)),
                rules.Points == 0, () => EditRules((ref MatchRules r) => r.Points = 0)));
            int length = rules.RoundTimePercent;
            roomRules.Add(StepRow(Loc.T("ui.rules.roundtime"), length == MatchRules.DefaultRoundTime ? Loc.T("ui.rules.normal") : Loc.T("unit.percent", ("v", length)), host,
                length > MatchRules.MinRoundTime, length < MatchRules.MaxRoundTime,
                step => EditRules((ref MatchRules r) => r.RoundTime = (byte)Mathf.Clamp(length + step * MatchRules.RoundTimeStep, MatchRules.MinRoundTime, MatchRules.MaxRoundTime)),
                length == MatchRules.DefaultRoundTime, () => EditRules((ref MatchRules r) => r.RoundTime = 0)));
            if (race)
                roomRules.Add(LapsRow(Loc.T("ui.rules.racelaps"), gm.Modes.OfType<Modes.RaceMode>().FirstOrDefault(m => m.GetType() == typeof(Modes.RaceMode)),
                    rules.RaceLaps, host, v => EditRules((ref MatchRules r) => r.RaceLaps = v)));
            if (race)
                roomRules.Add(GateRow(Loc.T("ui.rules.racegate"), gm.Modes.OfType<Modes.RaceMode>().FirstOrDefault(m => m.GetType() == typeof(Modes.RaceMode)),
                    rules.RaceGate, host, v => EditRules((ref MatchRules r) => r.RaceGate = v)));
            if (combat)
                roomRules.Add(LapsRow(Loc.T("ui.rules.combatlaps"), gm.Modes.OfType<Modes.CombatRaceMode>().FirstOrDefault(),
                    rules.CombatLaps, host, v => EditRules((ref MatchRules r) => r.CombatLaps = v)));
            if (combat)
                roomRules.Add(GateRow(Loc.T("ui.rules.combatgate"), gm.Modes.OfType<Modes.CombatRaceMode>().FirstOrDefault(),
                    rules.CombatGate, host, v => EditRules((ref MatchRules r) => r.CombatGate = v)));

            var advanced = Loc.Bind(Btn("", () =>
            {
                rulesAdvanced = !rulesAdvanced;
                rulesSignature = null;
            }, "btn-small", "room-more"), rulesAdvanced ? "ui.rules.advanced.hide" : "ui.rules.advanced.show");
            roomRules.Add(With(Row(advanced), "rule-grid-break"));
            if (!rulesAdvanced) return;

            roomRules.Add(ChoiceRow(Loc.T("ui.rules.tie"), new[] { Loc.T("ui.rules.tie.final"), Loc.T("ui.rules.tie.all") }, rules.NoFinal ? 1 : 0, host,
                i => EditRules((ref MatchRules r) => r.NoFinal = i == 1)));
            if (twistsMatter)
                roomRules.Add(ChoiceRow(Loc.T("ui.rules.twists"), new[] { Loc.T("ui.off"), Loc.T("ui.rules.twists.some"), Loc.T("ui.rules.twists.all") }, (int)rules.MutatorRate, host,
                    i => EditRules((ref MatchRules r) => r.Mutators = (byte)i)));
            roomRules.Add(ChoiceRow(Loc.T("ui.rules.catchup"), new[] { Loc.T("ui.off"), Loc.T("ui.on") }, rules.CatchUp ? 1 : 0, host,
                i => EditRules((ref MatchRules r) => r.CatchUp = i == 1)));
            if (dronesMatter)
                roomRules.Add(ChoiceRow(Loc.T("ui.rules.drone"), new[] { Loc.T("ui.off"), Loc.T("ui.on") }, rules.NoChaos ? 0 : 1, host,
                    i => EditRules((ref MatchRules r) => r.NoChaos = i == 0)));
            roomRules.Add(ChoiceRow(Loc.T("ui.rules.vote"), new[] { Loc.T("ui.off"), Loc.T("ui.rules.vote.modes"), Loc.T("ui.rules.vote.revenge") },
                rules.Votes switch { MatchRules.RoundVoteRule.Off => 0, MatchRules.RoundVoteRule.ModesOnly => 1, _ => 2 }, host,
                i => EditRules((ref MatchRules r) => r.VoteRule = (byte)(i == 0 ? MatchRules.RoundVoteRule.Off : i == 1 ? MatchRules.RoundVoteRule.ModesOnly : MatchRules.RoundVoteRule.ModesAndRevenge))));
            roomRules.Add(ChoiceRow(Loc.T("ui.rules.wreck"),
                new[] { Loc.T("ui.off"), Loc.T("ui.rules.wreck.nowheels"), Loc.T("ui.rules.normal"), Loc.T("ui.rules.wreck.glass") },
                rules.Wrecking switch { MatchRules.WreckLevel.Off => 0, MatchRules.WreckLevel.NoWheels => 1, MatchRules.WreckLevel.Glass => 3, _ => 2 }, host,
                i => EditRules((ref MatchRules r) => r.Wreck = (byte)(i switch
                {
                    0 => MatchRules.WreckLevel.Off, 1 => MatchRules.WreckLevel.NoWheels, 3 => MatchRules.WreckLevel.Glass, _ => MatchRules.WreckLevel.Full,
                }))));
            if (bots)
                roomRules.Add(ChoiceRow(Loc.T("ui.rules.bots"), new[] { Loc.T("ui.rules.bots.easy"), Loc.T("ui.rules.normal"), Loc.T("ui.rules.bots.hard") },
                    rules.Bots switch { MatchRules.BotDifficulty.Easy => 0, MatchRules.BotDifficulty.Hard => 2, _ => 1 }, host,
                    i => EditRules((ref MatchRules r) => r.BotLevel = (byte)(i == 0 ? MatchRules.BotDifficulty.Easy : i == 2 ? MatchRules.BotDifficulty.Hard : MatchRules.BotDifficulty.Normal))));

            roomRules.Add(StepRow(Loc.T("ui.rules.boostpower"), Loc.T("unit.percent", ("v", rules.BoostPowerPercent)), host,
                rules.BoostPowerPercent > MatchRules.MinBoostPower, rules.BoostPowerPercent < MatchRules.MaxBoostPower,
                step => EditRules((ref MatchRules r) => r.SetBoostPower(r.BoostPowerPercent + step * MatchRules.BoostPowerStep)),
                rules.BoostPowerPercent == MatchRules.DefaultBoostPower, () => EditRules((ref MatchRules r) => r.BoostPower = 0)));
            int wait = rules.BoostDelaySeconds;
            roomRules.Add(StepRow(Loc.T("ui.rules.boostdelay"), wait == 0 ? Loc.T("ui.rules.boostdelay.none") : Loc.T("ui.rules.boostdelay.value", ("a", wait)), host,
                wait > 0, wait < MatchRules.MaxBoostDelay,
                step => EditRules((ref MatchRules r) => r.SetBoostDelay(r.BoostDelaySeconds + step)),
                wait == MatchRules.DefaultBoostDelay, () => EditRules((ref MatchRules r) => r.BoostDelay = 0)));
            var refill = With(new VisualElement(), "rule-row");
            refill.Add(Text(Loc.T("ui.rules.boostrefill"), "rule-title"));
            var speeds = new[] { (MatchRules.BoostRefillSpeed.Slow, Loc.T("ui.rules.slow")), (MatchRules.BoostRefillSpeed.Medium, Loc.T("ui.rules.medium")), (MatchRules.BoostRefillSpeed.Fast, Loc.T("ui.rules.fast")) };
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
                roomRules.Add(TeamRow(Loc.T("mode.night.name"), Loc.T("ui.rules.team.creature"), Loc.T("ui.rules.team.hider"), rules.Creatures, rules.CreatureCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.Creatures = v)));
                int shut = rules.MuffleSecondsValue, fill = rules.MuffleRefillValue;
                roomRules.Add(StepRow(Loc.T("ui.rules.muffle"), Loc.T("ui.rules.muffle.value", ("a", shut)), host,
                    shut > MatchRules.MinMuffleSeconds, shut < MatchRules.MaxMuffleSeconds,
                    step => EditRules((ref MatchRules r) => r.MuffleSeconds = (byte)Mathf.Clamp(r.MuffleSecondsValue + step, MatchRules.MinMuffleSeconds, MatchRules.MaxMuffleSeconds)),
                    shut == MatchRules.DefaultMuffleSeconds, () => EditRules((ref MatchRules r) => r.MuffleSeconds = 0)));
                roomRules.Add(StepRow(Loc.T("ui.rules.mufflerefill"), Loc.T("ui.rules.mufflerefill.value", ("a", fill)), host,
                    fill > MatchRules.MinMuffleRefill, fill < MatchRules.MaxMuffleRefill,
                    step => EditRules((ref MatchRules r) => r.MuffleRefill = (byte)Mathf.Clamp(r.MuffleRefillValue + step * MatchRules.MuffleRefillStep, MatchRules.MinMuffleRefill, MatchRules.MaxMuffleRefill)),
                    fill == MatchRules.DefaultMuffleRefill, () => EditRules((ref MatchRules r) => r.MuffleRefill = 0)));
            }
            if (traffic)
            {
                roomRules.Add(TeamRow(Loc.T("mode.traffic.name"), Loc.T("ui.rules.team.police"), Loc.T("ui.rules.team.runner"), rules.Chasers, rules.ChaserCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.Chasers = v)));
                var density = With(new VisualElement(), "rule-row");
                density.Add(Text(Loc.T("ui.rules.traffic"), "rule-title"));
                var levels = new[] { (MatchRules.TrafficLevel.Light, Loc.T("ui.rules.traffic.light")), (MatchRules.TrafficLevel.Medium, Loc.T("ui.rules.medium")), (MatchRules.TrafficLevel.Heavy, Loc.T("ui.rules.traffic.heavy")) };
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
                roomRules.Add(TeamRow(Loc.T("mode.cops.name"), Loc.T("ui.rules.team.police"), Loc.T("ui.rules.team.robber"), rules.Cops, rules.CopCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.Cops = v; GameManager.Instance.SetRules(r); }, Modes.CopsRules.FewestCops(players)));
            if (football)
            {
                roomRules.Add(TeamRow(Loc.T("mode.football.name"), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.FootballRed, rules.FootballRedCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.FootballRed = v; GameManager.Instance.SetRules(r); }));
                int goals = rules.GoalsValue(gm.Modes.OfType<Modes.FootballMode>().Select(f => f.OwnGoalsToWin).DefaultIfEmpty(2).First());
                roomRules.Add(StepRow(Loc.T("ui.rules.goals"), goals == 1 ? Loc.T("ui.rules.goals.first") : Loc.Plural("ui.rules.goals.value", goals), host,
                    goals > MatchRules.MinGoals, goals < MatchRules.MaxGoals,
                    step => EditRules((ref MatchRules r) => r.Goals = (byte)Mathf.Clamp(goals + step, MatchRules.MinGoals, MatchRules.MaxGoals)),
                    rules.Goals == 0, () => EditRules((ref MatchRules r) => r.Goals = 0)));
            }
            if (kings)
                roomRules.Add(TeamRow(Loc.T("mode.king.name"), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.KingRed, rules.KingRedCount(players), players, host,
                    v => EditRules((ref MatchRules r) => r.KingRed = v)));
            if (flags)
                roomRules.Add(TeamRow(Loc.T("mode.ctf.name"), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.FlagRed, rules.FlagRedCount(players), players, host,
                    v => { var r = GameManager.Instance.Rules; r.FlagRed = v; GameManager.Instance.SetRules(r); }));
            if (sumo)
            {
                var row = With(new VisualElement(), "rule-row");
                row.Add(Text(Loc.T("mode.sumo.name"), "rule-title"));
                if (host)
                {
                    var solo = Btn(Loc.T("ui.rules.solo"), () => SetSumoTeams(false), "chip");
                    var teams = Btn(Loc.T("ui.rules.teams"), () => SetSumoTeams(true), "chip");
                    solo.EnableInClassList("chip--active", !rules.SumoTeams);
                    teams.EnableInClassList("chip--active", rules.SumoTeams);
                    row.Add(With(Row(solo, teams), "chips"));
                }
                else row.Add(Text(Loc.T(rules.SumoTeams ? "ui.rules.teams" : "ui.rules.solo"), "rule-value"));
                roomRules.Add(row);
                if (rules.SumoTeams)
                    roomRules.Add(TeamRow(Loc.T("ui.rules.teamsize", ("a", Loc.T("mode.sumo.name"))), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.SumoRed, rules.SumoRedCount(players), players, host,
                        v => { var r = GameManager.Instance.Rules; r.SumoRed = v; GameManager.Instance.SetRules(r); }));
            }
            if (paint)
            {
                roomRules.Add(ChoiceRow(Loc.T("mode.paint.name"), new[] { Loc.T("ui.rules.solo"), Loc.T("ui.rules.teams") }, rules.PaintTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.PaintTeams = i == 1)));
                if (rules.PaintTeams)
                    roomRules.Add(TeamRow(Loc.T("ui.rules.teamsize", ("a", Loc.T("mode.paint.name"))), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.PaintRed, rules.PaintRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.PaintRed = v)));
            }
            if (derby)
            {
                roomRules.Add(ChoiceRow(Loc.T("mode.derby.name"), new[] { Loc.T("ui.rules.solo"), Loc.T("ui.rules.teams") }, rules.DerbyTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.DerbyTeams = i == 1)));
                if (rules.DerbyTeams)
                    roomRules.Add(TeamRow(Loc.T("ui.rules.teamsize", ("a", Loc.T("mode.derby.name"))), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.DerbyRed, rules.DerbyRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.DerbyRed = v)));
            }
            if (hill)
            {
                roomRules.Add(ChoiceRow(Loc.T("mode.hill.name"), new[] { Loc.T("ui.rules.solo"), Loc.T("ui.rules.teams") }, rules.HillTeams ? 1 : 0, host,
                    i => EditRules((ref MatchRules r) => r.HillTeams = i == 1)));
                if (rules.HillTeams)
                    roomRules.Add(TeamRow(Loc.T("ui.rules.teamsize", ("a", Loc.T("mode.hill.name"))), Loc.T("ui.rules.team.red"), Loc.T("ui.rules.team.blue"), rules.HillRed, rules.HillRedCount(players), players, host,
                        v => EditRules((ref MatchRules r) => r.HillRed = v)));
            }
        }

        // a ready-made set of rules: its name and what it does, the one in use ticked
        static VisualElement PresetCard(MatchRules.Preset preset, bool on, bool host)
        {
            var card = With(new Button(host ? () => EditRules((ref MatchRules r) => r.ApplyPreset(preset)) : null) { focusable = false }, "preset-card");
            card.EnableInClassList("preset-card--on", on);
            card.EnableInClassList("preset-card--readonly", !host);
            var box = With(new VisualElement(), "mode-check");
            if (on) box.Add(Tick());
            card.Add(With(Row(With(new Label(Loc.T(MatchRules.PresetKey(preset))), "preset-card-name"), Spacer(), box), "preset-card-head"));
            card.Add(With(new Label(Loc.T(MatchRules.PresetKey(preset) + ".desc")), "preset-card-text"));
            foreach (var child in card.Query<VisualElement>().ToList())
                if (child != card) child.pickingMode = PickingMode.Ignore;
            return card;
        }

        // chips for the host, plain text for a guest; none is shown when active is -1
        static VisualElement ChoiceRow(string title, string[] labels, int active, bool host, Action<int> pick, string none = null)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(title, "rule-title"));
            if (!host)
            {
                row.Add(Text(active < 0 && none != null ? none : labels[Mathf.Clamp(active, 0, labels.Length - 1)], "rule-value"));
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

        delegate void RulesEdit(ref MatchRules rules);

        static void EditRules(RulesEdit edit)
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            var r = gm.Rules;
            edit(ref r);
            gm.SetRules(r);
        }

        // - and + steps, with a way back to the default once it is changed; a guest sees the value only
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
            less.SetEnabled(canLess);
            more.SetEnabled(canMore);
            row.Add(Row(less, shown, more));
            if (!isDefault) row[row.childCount - 1].Add(Btn(Loc.T("ui.rules.default"), reset, "chip"));
            return row;
        }

        static void SetSumoTeams(bool teams)
        {
            var r = GameManager.Instance.Rules;
            r.SumoTeams = teams;
            GameManager.Instance.SetRules(r);
        }

        static bool AnyEnabled(GameManager gm, Func<Modes.GameMode, bool> like)
        {
            for (int i = 0; i < gm.Modes.Count; i++)
                if (gm.Modes[i] && gm.IsModeEnabled(i) && like(gm.Modes[i])) return true;
            return false;
        }

        static bool Enabled<T>(GameManager gm) where T : Modes.GameMode
        {
            for (int i = 0; i < gm.Modes.Count; i++)
                if (gm.Modes[i] is T) return gm.IsModeEnabled(i);
            return false;
        }

        // exact type, so the race doesn't match the combat race
        static bool EnabledExactly<T>(GameManager gm) where T : Modes.GameMode
        {
            for (int i = 0; i < gm.Modes.Count; i++)
                if (gm.Modes[i] && gm.Modes[i].GetType() == typeof(T)) return gm.IsModeEnabled(i);
            return false;
        }

        // how near a checkpoint has to be passed
        static VisualElement GateRow(string title, Modes.RaceMode mode, byte setting, bool host, Action<byte> set)
        {
            int reach = MatchRules.GateReach(setting, mode ? mode.OwnGateReach : 0);
            return StepRow(title, reach == 0 ? Loc.T("ui.rules.gate.through") : Loc.T("ui.rules.gate.by", ("a", reach)), host,
                reach > 0, reach < MatchRules.GateReaches[^1],
                step => set(MatchRules.GateSetting(MatchRules.NextGateReach(reach, step))),
                setting == 0, () => set(0));
        }

        static VisualElement LapsRow(string title, Modes.RaceMode mode, byte setting, bool host, Action<byte> set)
        {
            int own = mode ? mode.OwnLaps : 1;
            int laps = setting == 0 ? own : Mathf.Clamp(setting, MatchRules.MinLaps, MatchRules.MaxLaps);
            return StepRow(title, Loc.Plural("ui.rules.laps", laps), host,
                laps > MatchRules.MinLaps, laps < MatchRules.MaxLaps,
                step => set((byte)Mathf.Clamp(laps + step, MatchRules.MinLaps, MatchRules.MaxLaps)),
                setting == 0, () => set(0));
        }

        static VisualElement TeamRow(string title, string first, string second, byte setting, int count, int players, bool host, Action<byte> set, int fewest = 1)
        {
            var row = With(new VisualElement(), "rule-row");
            row.Add(Text(title, "rule-title"));
            string split = players < 2 ? Loc.T("ui.room.info.few", ("a", 2)) : $"{first} {count}  –  {players - count} {second}";
            var value = Text(split + (setting == 0 && players >= 2 ? "   " + Loc.T("ui.rules.auto.tag") : ""), "rule-value", "grow");
            if (!host)
            {
                row.Add(value);
                return row;
            }
            var less = Btn("−", () => set((byte)Mathf.Max(fewest, count - 1)), "btn-small", "stepper");
            var more = Btn("+", () => set((byte)Mathf.Min(players - 1, count + 1)), "btn-small", "stepper");
            less.SetEnabled(players >= 2 && count > fewest);
            more.SetEnabled(players >= 2 && count < players - 1);
            row.Add(Row(less, value, more));
            if (setting != 0) row[row.childCount - 1].Add(Btn(Loc.T("ui.rules.auto"), () => set(0), "chip"));
            return row;
        }

        void SetTabText(RoomTab tab, string text)
        {
            var button = roomTabButtons[(int)tab];
            if (button.text != text) button.text = text;
        }

        VisualElement roomSummary, summaryModes, summaryRules;
        Label roomRosterHead, roomRosterReady, roomSpectators, summaryModesHead, summaryModesNote, summaryRulesHead;
        Button summaryModesOpen, summaryRulesOpen;
        string rosterHeadSignature, summarySignature;
        // the picked modes shown in the short list before it says how many more
        const int SummaryModes = 8;

        // players and places, and how many are ready (bots and the host always are); green once the match can start
        void RefreshRosterHead(SessionManager session, GameManager gm)
        {
            bool solo = session.Mode == SessionMode.Solo;
            int total = gm.Players.Count(p => p);
            int ready = gm.Players.Count(p => p && (solo || p.IsReady || p.IsBot || p.IsHostPlayer));
            bool go = gm.HostCanStart;
            string signature = $"{total}:{session.MaxPlayers}:{ready}:{go}:{Loc.Language}";
            if (signature == rosterHeadSignature) return;
            bool wentGreen = go && rosterHeadSignature != null && !rosterHeadSignature.EndsWith($":{true}:{Loc.Language}");
            rosterHeadSignature = signature;
            roomRosterHead.text = Loc.T("room.players.header", ("a", total), ("b", session.MaxPlayers));
            roomRosterReady.text = Loc.T("room.lights", ("a", ready), ("b", total));
            roomRosterReady.EnableInClassList("roster-ready--go", go);
            if (wentGreen) Flash(roomRosterReady, "roster-ready--flash", 320);
        }

        // the right column while no drawer is out: the picked modes by name and icon, the rules that matter most
        void RefreshRoomSummary(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            var rules = gm.Rules;
            string signature = string.Concat(Enumerable.Range(0, gm.Modes.Count).Select(i => gm.IsModeEnabled(i) ? "1" : "0"))
                               + host + rules.GetHashCode() + gm.PointsToWin + Loc.Language;
            if (signature == summarySignature) return;
            summarySignature = signature;

            int chosen = gm.EnabledModeCount, total = gm.Modes.Count;
            summaryModesHead.text = Loc.T("room.summary.modes", ("a", chosen), ("b", total));
            summaryModesOpen.text = Loc.T(host ? "room.summary.edit" : "room.summary.view");
            summaryModes.Clear();
            int shown = 0;
            for (int i = 0; i < total && shown < SummaryModes; i++)
            {
                var mode = gm.Modes[i];
                if (!mode || !gm.IsModeEnabled(i)) continue;
                summaryModes.Add(SummaryMode(mode));
                shown++;
            }
            if (chosen > shown) summaryModes.Add(With(new Label(Loc.T("room.summary.more", ("a", chosen - shown))), "summary-more"));
            summaryModesNote.text = chosen == 0 ? Loc.T(host ? "room.modes.empty.host" : "room.modes.empty")
                : Loc.T("room.summary.note");

            summaryRulesHead.text = Loc.T(RoomTabKeys[3]);
            summaryRulesOpen.text = Loc.T(host ? "room.summary.edit" : "room.summary.view");
            summaryRules.Clear();
            var preset = MatchRules.Presets.Cast<MatchRules.Preset?>().FirstOrDefault(p => rules.Matches(p.Value));
            summaryRules.Add(SummaryLine(Loc.T("ui.rules.preset"), preset.HasValue ? Loc.T(MatchRules.PresetKey(preset.Value)) : Loc.T("ui.rules.preset.custom")));
            summaryRules.Add(SummaryLine(Loc.T("ui.rules.points"), Loc.T("ui.rules.points.value", ("a", gm.PointsToWin))));
            int length = rules.RoundTimePercent;
            summaryRules.Add(SummaryLine(Loc.T("ui.rules.roundtime"),
                length == MatchRules.DefaultRoundTime ? Loc.T("ui.rules.normal") : Loc.T("unit.percent", ("v", length))));
        }

        // a picked mode in the short list: its icon on its colour, its name; the rules come up on pointing at it
        VisualElement SummaryMode(Modes.GameMode mode)
        {
            var item = With(new VisualElement(), "summary-mode");
            var (_, accent) = ModeCard.LookOf(mode);
            var logo = With(new VisualElement(), "summary-mode-icon");
            logo.style.backgroundColor = accent;
            var icon = ModeIcon(mode);
            if (icon) logo.style.backgroundImage = icon;
            item.Add(logo);
            item.Add(With(new Label(mode.DisplayName), "summary-mode-name", "ellipsis"));
            item.RegisterCallback<PointerEnterEvent>(_ => ShowModeTip(item, mode));
            item.RegisterCallback<PointerLeaveEvent>(_ => Show(modeTip, false));
            foreach (var child in item.Query<VisualElement>().ToList())
                if (child != item) child.pickingMode = PickingMode.Ignore;
            return item;
        }

        static VisualElement SummaryLine(string title, string value)
        {
            var line = With(new VisualElement(), "summary-line");
            line.Add(Text(title, "summary-line-title"));
            line.Add(Text(value, "summary-line-value"));
            return line;
        }

        // a player's row: their number on their colour, name, tags, ready or not on the right (yours ringed in yellow)
        VisualElement RosterRow(SessionManager session, NetworkPlayer player)
        {
            bool solo = session.Mode == SessionMode.Solo;
            // the host and bots never wait: their rows read ready from the start
            bool waits = !solo && !player.IsBot && !player.IsHostPlayer;
            bool ready = player.IsReady || !waits;
            var row = With(new VisualElement(), "roster-row");
            row.EnableInClassList("roster-row--ready", ready);
            row.EnableInClassList("roster-row--you", player == NetworkPlayer.Local);
            var number = With(new Label((player.Slot + 1).ToString()), "roster-number");
            number.style.backgroundColor = player.Color;
            number.style.color = InkOn(player.Color);
            row.Add(number);
            var name = Text(player.DisplayName, "roster-name", "ellipsis");
            name.enableRichText = false;
            row.Add(name);

            if (player.IsHostPlayer && !solo) row.Add(Text(Loc.T("room.tag.host"), "tag", "tag-host"));
            if (player == NetworkPlayer.Local) row.Add(Text(Loc.T("room.tag.you"), "tag", "tag-you"));
            if (player.IsBot) row.Add(Text(Loc.T("room.tag.bot"), "tag"));
            else if (!solo && !player.IsHostPlayer && player.Ping > 0)
                row.Add(Text($"{player.Ping} ms", "tag", player.Ping > 150 ? "tag-bad" : "tag-quiet"));

            if (session.IsHost && player.IsBot)
            {
                var bot = player;
                row.Add(Btn(Loc.T("room.bot.kick"), () => SessionManager.Instance.RemoveBot(bot), "btn-small", "btn-danger", "player-kick"));
            }
            else if (session.IsHost && !player.IsHostPlayer)
            {
                ulong id = player.OwnerClientId;
                row.Add(Btn(Loc.T("room.kick"), () => SessionManager.Instance.Kick(id), "btn-small", "btn-danger", "player-kick"));
            }

            var status = Text(Loc.T(ready ? "room.tag.ready" : "room.tag.waiting"), "roster-status");
            status.EnableInClassList("roster-status--ready", ready);
            row.Add(status);
            return row;
        }

        // the same player on the card shown while driving about: colour, name, a tick or what is waited for
        VisualElement LobbyRow(SessionManager session, NetworkPlayer player)
        {
            bool ready = session.Mode == SessionMode.Solo || player.IsReady || player.IsBot || player.IsHostPlayer;
            var row = With(new VisualElement(), "lobby-row");
            var colour = With(new VisualElement(), "lobby-row-colour");
            colour.style.backgroundColor = player.Color;
            row.Add(colour);
            var name = Text(player.DisplayName, "lobby-row-name", "ellipsis");
            name.enableRichText = false;
            name.EnableInClassList("lobby-row-name--you", player == NetworkPlayer.Local);
            row.Add(name);
            var status = Text(Loc.T(ready ? "room.tag.ready" : "room.tag.waiting"), "lobby-row-status");
            status.EnableInClassList("lobby-row-status--ready", ready);
            row.Add(status);
            foreach (var e in row.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            return row;
        }

        // black or white, whichever reads on that colour
        static Color InkOn(Color c) =>
            0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b > 0.45f ? new Color(0.05f, 0.07f, 0.12f) : Color.white;

        // the row after the players: the host adds a bot with it, everyone else sees how many places are left
        VisualElement FreeRow(SessionManager session, int free)
        {
            bool addsBot = session.IsHost && !session.IsPractice && session.CanAddBot;
            VisualElement row = addsBot
                ? With(new Button(() => SessionManager.Instance.AddBot()) { focusable = false }, "roster-row", "roster-row--free", "roster-row--add")
                : With(new VisualElement(), "roster-row", "roster-row--free");
            row.Add(With(new Label("+"), "roster-number"));
            row.Add(Text(addsBot ? Loc.T("room.bot.add") : Loc.Plural("ui.room.free", free), "roster-name"));
            foreach (var child in row.Query<VisualElement>().ToList())
                if (child != row) child.pickingMode = PickingMode.Ignore;
            return row;
        }
    }
}
