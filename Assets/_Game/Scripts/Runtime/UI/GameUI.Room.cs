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
        // ================= Room =================

        // The room panel's three tabs (A-03; UI_HUD_PLAN 9): only the open one scrolls.
        enum RoomTab { Players, Modes, Rules }
        static readonly string[] RoomTabKeys = { "room.tab.players", "room.tab.modes", "room.tab.rules" };
        // The mode list's filters: every mode, then by the HUD archetype (race, elimination, team, hunt, points).
        static readonly string[] ModeFilterKeys = { "room.filter.all", "room.filter.race", "room.filter.elim", "room.filter.team", "room.filter.hunt", "room.filter.points" };
        const int RandomModeCount = 8;

        RoomTab roomTab = RoomTab.Players;
        int roomModeFilter;
        readonly Button[] roomTabButtons = new Button[3];
        readonly List<Button> modeFilterChips = new();
        VisualElement roomTabs, roomTabPlayers, roomTabModes, roomTabRules;
        GlyphText roomHintKeys;

        void OpenRoomTab(RoomTab tab)
        {
            roomTab = tab;
            roomGarageOpen = roomSettingsOpen = false;
            roomGarage.Clear();
            roomSettings.Clear();
            PlayIn(tab == RoomTab.Players ? roomTabPlayers : tab == RoomTab.Modes ? roomTabModes : roomTabRules);
        }

        void BuildRoom()
        {
            roomPanel = With(new VisualElement(), "panel", "room-panel", "anim-in", "anim-swoosh", "slide-right");
            roomTitle = Text("", "header");
            roomPanel.Add(roomTitle);
            // The code on a plate, to read out to friends; the button says when it's on the clipboard.
            roomCode = Text("", "room-code");
            var copy = Loc.Bind(Btn("", null, "btn-small"), "ui.room.copy");
            copy.clicked += () =>
            {
                GUIUtility.systemCopyBuffer = SessionManager.Instance.RoomCode;
                copy.text = Loc.T("ui.room.copied");
                copy.schedule.Execute(() => copy.text = Loc.T("ui.room.copy")).ExecuteLater(1200);
            };
            roomCodeRow = With(Row(Loc.Bind(Text("", "room-code-caption"), "ui.room.code"), roomCode, Spacer(), copy), "room-code-row");
            roomPanel.Add(roomCodeRow);
            roomVisibility = Text("", "muted");
            roomPanel.Add(roomVisibility);

            roomTabs = With(new VisualElement(), "row", "room-tabs");
            for (int i = 0; i < roomTabButtons.Length; i++)
            {
                var tab = (RoomTab)i;
                roomTabButtons[i] = Btn(string.Empty, () => OpenRoomTab(tab), "tab");
                roomTabs.Add(roomTabButtons[i]);
            }
            roomPanel.Add(roomTabs);

            // The middle scrolls (four players, the modes and their rules, or the garage don't always fit).
            var body = With(new ScrollView(ScrollViewMode.Vertical), "room-body");
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            roomPanel.Add(body);

            roomLobby = With(new VisualElement(), "page-body");
            body.Add(roomLobby);

            // Players: a row each, the bots' buttons for the host.
            roomTabPlayers = With(new VisualElement(), "room-tab-page");
            roomLobby.Add(roomTabPlayers);
            roomPlayersHeader = Text("", "section");
            roomTabPlayers.Add(roomPlayersHeader);
            roomPlayers = new VisualElement();
            roomTabPlayers.Add(roomPlayers);
            addBotButton = Btn(string.Empty, () => SessionManager.Instance.AddBot(), "btn-small");
            removeBotButton = Btn(string.Empty, () => SessionManager.Instance.RemoveBot(), "btn-small");
            Loc.Bind(addBotButton, "room.bot.add");
            Loc.Bind(removeBotButton, "room.bot.remove");
            roomBots = Row(addBotButton, removeBotButton);
            roomTabPlayers.Add(roomBots);

            // Modes: how many are in, all / none / eight at random, the filters, a grid of four across.
            roomTabModes = With(new VisualElement(), "room-tab-page");
            roomLobby.Add(roomTabModes);
            roomModeLabel = Text("", "room-mode-count");
            var all = Loc.Bind(Btn(string.Empty, () => GameManager.Instance.SetAllModes(true), "btn-small"), "room.modes.all");
            var none = Loc.Bind(Btn(string.Empty, () => GameManager.Instance.SetAllModes(false), "btn-small"), "room.modes.none");
            var random = Btn(string.Empty, () => GameManager.Instance.SetRandomModes(RandomModeCount), "btn-small");
            Loc.Bind(random, () => Loc.T("room.modes.random", ("a", RandomModeCount)));
            roomModeButtons = Row(all, none, random);
            roomTabModes.Add(With(Row(roomModeLabel, Spacer(), roomModeButtons), "room-mode-head"));
            var filters = With(new VisualElement(), "row", "chips", "room-mode-filters");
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
            roomTabModes.Add(filters);
            roomModes = With(new VisualElement(), "mode-cards");
            roomTabModes.Add(roomModes);
            roomModeInfo = Text("", "muted", "mode-info");
            roomTabModes.Add(roomModeInfo);

            // Rules: the team modes' sizes, set before the match (cops against robbers 2-5, football 3-4...).
            roomTabRules = With(new VisualElement(), "room-tab-page");
            roomLobby.Add(roomTabRules);
            roomRulesSection = new VisualElement();
            roomRules = new VisualElement();
            roomRulesSection.Add(roomRules);
            roomTabRules.Add(roomRulesSection);

            roomGarage = With(new VisualElement(), "page-body");
            body.Add(roomGarage);
            roomSettings = With(new VisualElement(), "page-body");
            body.Add(roomSettings);

            roomInfo = Text("", "muted");
            roomInfo.style.unityTextAlign = TextAnchor.MiddleCenter;
            roomPanel.Add(roomInfo);

            readyButton = Btn(string.Empty, () =>
            {
                if (NetworkPlayer.Local) NetworkPlayer.Local.ToggleReady();
            }, "btn-good");
            startButton = Btn(string.Empty, () => GameManager.Instance.RequestStartMatch(), "btn-primary");
            roomHostButtons = Row(readyButton, startButton);
            readyButton.style.flexGrow = 1;
            startButton.style.flexGrow = 1;
            roomPanel.Add(roomHostButtons);

            roomGarageButton = Btn(string.Empty, ToggleRoomGarage);
            var garageButton = roomGarageButton;
            garageButton.style.flexGrow = 1;
            inviteButton = Loc.Bind(Btn(string.Empty, () => SessionManager.Instance.InviteFriends()), "ui.room.invite");
            inviteButton.style.flexGrow = 1;
            leaveButton = Btn(string.Empty, () => SessionManager.Instance.LeaveRoom(), "btn-danger");
            leaveButton.style.flexGrow = 1;
            roomPanel.Add(Row(garageButton, inviteButton, leaveButton));
            roomSettingsButton = Btn(string.Empty, ToggleRoomSettings, "btn-small");
            roomPanel.Add(Row(roomSettingsButton, Loc.Bind(Btn(string.Empty, () => menuOpen = false, "btn-small"), "ui.room.hide")));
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
            roomHintKeys = With(GlyphText.FromKey("room.bar.keys"), "hud-text", "muted");
            roomHintKeys.style.fontSize = 20;
            roomHint.Add(roomHintKeys);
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
            bool tabs = !roomGarageOpen && !roomSettingsOpen;
            Show(roomLobby, tabs);
            Show(roomTabPlayers, roomTab == RoomTab.Players);
            Show(roomTabModes, roomTab == RoomTab.Modes);
            Show(roomTabRules, roomTab == RoomTab.Rules);
            for (int i = 0; i < roomTabButtons.Length; i++)
                roomTabButtons[i].EnableInClassList("tab--active", tabs && (int)roomTab == i);
            Show(roomGarage, roomGarageOpen);
            Show(roomSettings, roomSettingsOpen);
            roomGarageButton.text = Loc.T(roomGarageOpen ? "ui.room.backtoroom" : "ui.room.garage");
            roomSettingsButton.text = Loc.T(roomSettingsOpen ? "ui.room.backtoroom" : "ui.room.settings");
        }

        void RefreshRoom(SessionManager session, GameManager gm)
        {
            ShowRoomPage();
            SetText(roomTitle, session.RoomName ?? Loc.T("ui.room.untitled"));
            SetText(roomCode, session.RoomCode);
            bool solo = session.Mode == SessionMode.Solo;
            Show(roomCodeRow, !solo);
            SetText(roomVisibility, Loc.T(solo ? "ui.room.vis.solo"
                : session.Mode == SessionMode.LocalTest ? "ui.room.vis.local"
                : session.RoomIsPublic ? "ui.room.vis.public" : "ui.room.vis.private"));
            Show(roomBots, session.IsHost);
            addBotButton.SetEnabled(session.CanAddBot);
            removeBotButton.SetEnabled(session.BotCount > 0);
            SetText(roomPlayersHeader, Loc.T("room.players.header", ("a", gm.Players.Count), ("b", session.MaxPlayers)));
            SetTabText(RoomTab.Players, Loc.T(RoomTabKeys[0], ("a", gm.Players.Count), ("b", session.MaxPlayers)));
            SetTabText(RoomTab.Modes, Loc.T(RoomTabKeys[1], ("a", gm.EnabledModeCount), ("b", gm.Modes.Count)));
            SetTabText(RoomTab.Rules, Loc.T(RoomTabKeys[2]));

            // The ping in steps of 20 ms, so the list is not rebuilt for every millisecond.
            string signature = string.Join("|", gm.Players.Select(p => $"{p.NetworkObjectId}:{p.DisplayName}:{p.IsReady}:{p.Color}:{p.IsBot}:{p.Ping / 20}"))
                               + session.IsHost + session.MaxPlayers + Loc.Language;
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
                        if (player != NetworkPlayer.Local) feed.Push(player.DisplayName, Loc.T("ui.feed.ready"), player.Color);
                    }
                    roomPlayers.Add(row);
                }
                readyShown.Clear();
                foreach (var player in gm.Players)
                    if (player.IsReady) readyShown.Add(player.NetworkObjectId);
                if (newlyReady) SoundBank.Play2D(SoundBank.UiReady, 0.55f);
                int free = session.MaxPlayers - gm.Players.Count;
                if (free > 0) roomPlayers.Add(Text(Loc.Plural("ui.room.free", free), "muted", "free-slots"));
            }

            RefreshRoomModes(session, gm);
            RefreshRoomRules(session, gm);

            var local = NetworkPlayer.Local;
            Show(readyButton, !solo);
            readyButton.SetEnabled(local);
            readyButton.text = Loc.T(local && local.IsReady ? "ui.room.unready" : "ui.room.ready");
            Show(startButton, session.IsHost);
            startButton.SetEnabled(gm.CanStartMatch);
            // The host's button says what it waits for (grey) until everyone is ready (yellow, START THE MATCH).
            int waiting = gm.Players.Count(p => p && !p.IsBot && !p.IsReady && !p.IsHostPlayer);
            string start = gm.CanStartMatch ? Loc.T("room.start")
                : gm.EnabledModeCount == 0 ? Loc.T("room.start.nomode")
                : gm.Players.Count < gm.MinPlayersToStart ? Loc.T("room.start.few", ("a", gm.MinPlayersToStart))
                : Loc.T("room.start.waiting", ("a", Mathf.Max(1, waiting)));
            if (startButton.text != start) startButton.text = start;
            startButton.EnableInClassList("btn-waiting", !gm.CanStartMatch);
            SetText(roomInfo, gm.EnabledModeCount == 0 ? Loc.T(session.IsHost ? "ui.room.info.pickmode" : "ui.room.info.waitmode")
                : solo ? Loc.T("ui.room.info.solo")
                : session.IsHost
                ? gm.CanStartMatch ? Loc.T("ui.room.info.allready")
                : gm.Players.Count < gm.MinPlayersToStart ? Loc.T("ui.room.info.few", ("a", gm.MinPlayersToStart)) : Loc.T("ui.room.info.waitready")
                : Loc.T("ui.room.info.waithost"));
            Show(inviteButton, session.Mode == SessionMode.Steam);
            leaveButton.text = Loc.T(solo ? "ui.room.leave.solo" : session.IsHost ? "ui.room.leave.host" : "pause.leave");

            // The mini lobby bar while the panel is closed: the code, players, how many ready, the keys.
            int ready = gm.Players.Count(p => p.IsReady);
            SetText(roomHintCode, solo ? Loc.T("room.bar.solo", ("a", session.BotCount))
                : Loc.T("room.bar", ("code", $"<color=#FFD24D>{session.RoomCode}</color>"), ("a", gm.Players.Count), ("b", session.MaxPlayers), ("c", ready)));
            // On the pad the panel (Start) holds the start button: no start key to name.
            roomHintKeys.Key = Controls.PadInput.Active ? "room.bar.keys.pad" : solo ? "room.bar.keys.solo" : session.IsHost ? "room.bar.keys.host" : "room.bar.keys";
        }

        // ---------- The match's mini games: every mode in or out (a red cross), all or none ----------

        void RefreshRoomModes(SessionManager session, GameManager gm)
        {
            bool host = session.IsHost;
            string modes = string.Concat(Enumerable.Range(0, gm.Modes.Count).Select(i => gm.IsModeEnabled(i) ? "1" : "0")) + host + roomModeFilter + Loc.Language;
            if (modes == modesSignature) return;
            modesSignature = modes;
            int chosen = gm.EnabledModeCount, total = gm.Modes.Count;
            Show(roomModeButtons, host);
            roomModeLabel.text = Loc.T("room.modes.count", ("a", chosen), ("b", total));
            for (int i = 0; i < modeFilterChips.Count; i++) modeFilterChips[i].EnableInClassList("chip--active", i == roomModeFilter);
            roomModeInfo.text = chosen == 0
                ? Loc.T(host ? "room.modes.empty.host" : "room.modes.empty")
                : chosen == 1 ? gm.Modes[Enumerable.Range(0, total).First(gm.IsModeEnabled)].Instructions
                : Loc.T(host ? "room.modes.info.host" : "room.modes.info");
            roomModes.Clear();
            Show(modeTip, false); // its card is gone
            for (int i = 0; i < total; i++)
                if (InModeFilter(gm.Modes[i], roomModeFilter)) roomModes.Add(ModeChip(gm, i, host));
        }

        /// <summary>The filter's category for a mode: by its HUD archetype (0: every mode).</summary>
        static bool InModeFilter(Modes.GameMode mode, int filter) => filter switch
        {
            1 => mode.HudLayout == HudArchetype.Race,
            2 => mode.HudLayout == HudArchetype.Elimination,
            3 => mode.HudLayout == HudArchetype.Team,
            4 => mode.HudLayout == HudArchetype.Asymmetric,
            5 => mode.HudLayout is HudArchetype.Points or HudArchetype.Special,
            _ => true,
        };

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
            // Who it is played by: everyone for themselves, or in teams (the hunts are teams too).
            bool teams = mode.HudLayout is HudArchetype.Team or HudArchetype.Asymmetric;
            card.Add(With(new Label(Loc.T(teams ? "room.mode.teams" : "room.mode.solo")), "mode-meta"));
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
                paint = Enabled<Modes.PaintMode>(gm), derby = Enabled<Modes.DerbyMode>(gm), hill = Enabled<Modes.KingOfTheHillMode>(gm),
                race = EnabledExactly<Modes.RaceMode>(gm), combat = Enabled<Modes.CombatRaceMode>(gm);
            bool bots = session.BotCount > 0 || session.Mode == SessionMode.Solo;
            // Twists and drones only where a chosen mode has them (none chosen yet: every setting shows).
            bool anyMode = gm.EnabledModeCount > 0;
            bool twistsMatter = !anyMode || AnyEnabled(gm, m => m.AllowsMutators);
            bool dronesMatter = !anyMode || AnyEnabled(gm, m => m.Chaos != Modes.ChaosKind.None);
            string signature = $"{host}:{players}:{rules.Cops}:{rules.FootballRed}:{rules.FlagRed}:{rules.SumoTeams}:{rules.SumoRed}:" +
                               $"{rules.BoostPower}:{rules.BoostDelay}:{rules.BoostRefill}:{rules.Creatures}:{rules.MuffleSeconds}:" +
                               $"{rules.MuffleRefill}:{rules.Chasers}:{rules.Traffic}:{rules.KingRed}:{cops}{football}{flags}{sumo}{hunt}{traffic}{kings}" +
                               $"{paint}{derby}{hill}{race}{combat}{bots}:{rules.GetHashCode()}:{Loc.Language}:{rulesAdvanced}:{twistsMatter}{dronesMatter}";
            if (signature == rulesSignature) return;
            rulesSignature = signature;
            roomRules.Clear();
            Show(roomRulesSection, true); // the boost is in every game

            // The preset: the whole match's feel in one click; the one the settings match lit (none: set by hand).
            var preset = MatchRules.Presets.Cast<MatchRules.Preset?>().FirstOrDefault(p => rules.Matches(p.Value));
            roomRules.Add(ChoiceRow(Loc.T("ui.rules.preset"),
                MatchRules.Presets.Select(p => Loc.T(MatchRules.PresetKey(p))).ToArray(),
                preset.HasValue ? Array.IndexOf(MatchRules.Presets, preset.Value) : -1, host,
                i => EditRules((ref MatchRules r) => r.ApplyPreset(MatchRules.Presets[i])), Loc.T("ui.rules.preset.custom")));
            roomRules.Add(Text(preset.HasValue ? Loc.T(MatchRules.PresetKey(preset.Value) + ".desc") : Loc.T("ui.rules.preset.custom.desc"), "muted"));

            // The basics: how many points it takes, how long a round runs, a race's laps.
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
            if (combat)
                roomRules.Add(LapsRow(Loc.T("ui.rules.combatlaps"), gm.Modes.OfType<Modes.CombatRaceMode>().FirstOrDefault(),
                    rules.CombatLaps, host, v => EditRules((ref MatchRules r) => r.CombatLaps = v)));

            // The rest folds away: the preset has set it, and most rooms never need to look.
            var advanced = Loc.Bind(Btn("", () =>
            {
                rulesAdvanced = !rulesAdvanced;
                rulesSignature = null; // drawn again with the rest shown or hidden
            }, "btn-small"), rulesAdvanced ? "ui.rules.advanced.hide" : "ui.rules.advanced.show");
            roomRules.Add(Row(advanced));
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
            if (bots)
                roomRules.Add(ChoiceRow(Loc.T("ui.rules.bots"), new[] { Loc.T("ui.rules.bots.easy"), Loc.T("ui.rules.normal"), Loc.T("ui.rules.bots.hard") },
                    rules.Bots switch { MatchRules.BotDifficulty.Easy => 0, MatchRules.BotDifficulty.Hard => 2, _ => 1 }, host,
                    i => EditRules((ref MatchRules r) => r.BotLevel = (byte)(i == 0 ? MatchRules.BotDifficulty.Easy : i == 2 ? MatchRules.BotDifficulty.Hard : MatchRules.BotDifficulty.Normal))));

            // The boost, for every car in every game.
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
                    v => { var r = GameManager.Instance.Rules; r.Cops = v; GameManager.Instance.SetRules(r); }));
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

        /// <summary>
        /// A setting with a few named choices: chips for the host (the one in use lit), its name for a guest
        /// (<paramref name="none"/> when no choice is in use, <paramref name="active"/> -1).
        /// </summary>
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
            var standard = Btn(Loc.T("ui.rules.default"), reset, "chip");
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

        /// <summary>Some chosen mode is <paramref name="like"/> (has twists, has drones).</summary>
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

        /// <summary>As <see cref="Enabled{T}"/>, but not a mode built on it (the race, not the combat race).</summary>
        static bool EnabledExactly<T>(GameManager gm) where T : Modes.GameMode
        {
            for (int i = 0; i < gm.Modes.Count; i++)
                if (gm.Modes[i] && gm.Modes[i].GetType() == typeof(T)) return gm.IsModeEnabled(i);
            return false;
        }

        /// <summary>
        /// A race's laps: the host steps them (1..5) or leaves them to the mode; the round's clock grows with them
        /// (<see cref="Modes.RaceMode.BeginRound"/>).
        /// </summary>
        static VisualElement LapsRow(string title, Modes.RaceMode mode, byte setting, bool host, Action<byte> set)
        {
            int own = mode ? mode.OwnLaps : 1;
            int laps = setting == 0 ? own : Mathf.Clamp(setting, MatchRules.MinLaps, MatchRules.MaxLaps);
            return StepRow(title, Loc.Plural("ui.rules.laps", laps), host,
                laps > MatchRules.MinLaps, laps < MatchRules.MaxLaps,
                step => set((byte)Mathf.Clamp(laps + step, MatchRules.MinLaps, MatchRules.MaxLaps)),
                setting == 0, () => set(0));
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
            string split = players < 2 ? Loc.T("ui.room.info.few", ("a", 2)) : $"{first} {count}  –  {players - count} {second}";
            var value = Text(split + (setting == 0 && players >= 2 ? "   " + Loc.T("ui.rules.auto.tag") : ""), "rule-value", "grow");
            if (!host)
            {
                row.Add(value);
                return row;
            }
            var less = Btn("−", () => set((byte)Mathf.Max(1, count - 1)), "btn-small", "stepper");
            var more = Btn("+", () => set((byte)Mathf.Min(players - 1, count + 1)), "btn-small", "stepper");
            var auto = Btn(Loc.T("ui.rules.auto"), () => set(0), "chip");
            less.SetEnabled(players >= 2 && count > 1);
            more.SetEnabled(players >= 2 && count < players - 1);
            auto.EnableInClassList("chip--active", setting == 0);
            row.Add(Row(less, value, more, auto));
            return row;
        }

        void SetTabText(RoomTab tab, string text)
        {
            var button = roomTabButtons[(int)tab];
            if (button.text != text) button.text = text;
        }

        VisualElement PlayerRow(SessionManager session, NetworkPlayer player)
        {
            // The slot: its colour with its number on it (the number reads without the colour).
            var slot = With(new Label((player.Slot + 1).ToString()), "player-slot");
            slot.style.backgroundColor = player.Color;
            slot.style.color = player.Color.grayscale > 0.45f ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
            var name = Text(player.DisplayName, "grow", "ellipsis");
            name.style.color = player.TextColor;
            name.enableRichText = false;
            var row = With(Row(slot, name), "player-row");
            row.style.borderLeftColor = player.Color;
            if (player.IsHostPlayer && session.Mode != SessionMode.Solo) row.Add(Text(Loc.T("room.tag.host"), "tag", "tag-host"));
            if (player == NetworkPlayer.Local) row.Add(Text(Loc.T("room.tag.you"), "tag", "tag-you"));
            if (player.IsBot) row.Add(Text(Loc.T("room.tag.bot"), "tag"));
            else if (session.Mode != SessionMode.Solo)
            {
                // Its connection to the host (the host's own player has none).
                if (!player.IsHostPlayer && player.Ping > 0)
                    row.Add(Text($"{player.Ping} ms", "tag", player.Ping > 150 ? "tag-bad" : "muted"));
                row.Add(Text(Loc.T(player.IsReady ? "room.tag.ready" : "room.tag.waiting"), "tag", player.IsReady ? "tag-ready" : "muted"));
            }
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
            return row;
        }
    }
}
