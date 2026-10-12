using System;
using System.Collections.Generic;
using System.Linq;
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
    /// main menu (create / browse / code / garage / local test), connecting overlay, room panel (players, mode,
    /// garage, ready, start, invite, leave), pause menu, and the HUD (timer, mode status, scoreboard, countdown,
    /// round and match results, speedometer). Esc toggles whichever menu belongs to the current screen.
    /// All game logic lives in <see cref="SessionManager"/> and <see cref="GameManager"/>.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameUI : MonoBehaviour
    {
        enum View { Main, Connecting, Syncing, Room, Match }

        enum Tab { Create, Browse, Code, Garage, Local }

        static readonly string[] TabNames = { "Oda Kur", "Odalar", "Kodla", "Garaj", "Yerel" };

        [Tooltip("Free-roam scenes: the main menu stays closed until Esc, so you can drive offline first.")]
        [SerializeField] bool openMenuWithEscape;
        [SerializeField] StyleSheet styleSheet;

        View view = View.Main;
        bool menuOpen;
        bool roomGarageOpen;
        Tab tab;
        string roomName;
        bool roomIsPublic = true;
        string joinCode = string.Empty;
        string localAddress = "127.0.0.1";

        VisualElement root;

        // Menus
        VisualElement mainMenu, tabBar, tabPage, connecting, roomPanel, roomHint, pausePanel, resultsPanel;
        Label connectingText, errorText, steamText, roomTitle, roomCode, roomVisibility, roomPlayersHeader, roomInfo;
        Label roomHintCode, roomModeLabel;
        VisualElement errorBox, roomPlayers, roomModes, roomGarage, roomHostButtons, resultsRows;
        Button readyButton, startButton, inviteButton, leaveButton, closeMenuButton;
        Label resultsTitle, resultsFooter;
        ScrollView roomList;
        Label roomListHeader;
        IReadOnlyList<RoomInfo> shownRooms;

        // HUD
        VisualElement hud, scoreboard, hudTop, hudCenter, speedo, boostFill;
        Label hudTitle, hudStatus, countdown, announce, subAnnounce, personal, hint, speed;
        string playersSignature, scoreboardSignature, modesSignature, resultsSignature;

        CarController offlineCar;

        // ================= Lifecycle =================

        void Awake()
        {
            menuOpen = OpensByDefault(view);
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
            BuildMainMenu();
            BuildConnecting();
            BuildRoom();
            BuildPause();
            BuildResults();
            ApplyOfflineLook();
        }

        void OnDisable() => CarInput.Blocked = false;

        void Update()
        {
            var current = CurrentView();
            if (current != view)
            {
                view = current;
                menuOpen = OpensByDefault(view);
                roomGarageOpen = false;
            }

            bool toggleable = view is View.Room or View.Match || (view == View.Main && openMenuWithEscape);
            if (toggleable && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                menuOpen = !menuOpen;

            // Text fields and the pause menu take the keyboard; the room panel lets you keep driving.
            CarInput.Blocked = menuOpen && (view is View.Main or View.Match);

            if (root == null) return;
            RefreshMenus();
            RefreshHud();
        }

        bool OpensByDefault(View v) => v switch
        {
            View.Main => !openMenuWithEscape || !string.IsNullOrEmpty(SessionManager.LastError),
            View.Room => true,
            _ => false,
        };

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
        public bool IsMenuOpen => menuOpen;

        // ================= Element helpers =================

        static T With<T>(T element, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) element.AddToClassList(c);
            return element;
        }

        static Label Text(string text, params string[] classes) => With(new Label(text), classes.Prepend("label").ToArray());

        static Button Btn(string text, Action onClick, params string[] classes) =>
            With(new Button(onClick) { text = text }, classes.Prepend("btn").ToArray());

        static VisualElement Row(params VisualElement[] children)
        {
            var row = With(new VisualElement(), "row");
            foreach (var c in children) row.Add(c);
            return row;
        }

        static VisualElement Spacer() => With(new VisualElement(), "spacer");

        static void Show(VisualElement e, bool visible) => e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }

        // ================= Main menu =================

        void BuildMainMenu()
        {
            mainMenu = With(new VisualElement(), "panel", "main-panel");
            mainMenu.Add(Text("CAR PARTY", "title"));
            steamText = Text("", "muted");
            steamText.style.unityTextAlign = TextAnchor.MiddleCenter;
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

            tabPage = new VisualElement();
            tabPage.style.flexGrow = 1;
            tabPage.style.marginTop = 18;
            mainMenu.Add(tabPage);

            closeMenuButton = Btn("Kapat ve Sür (Esc)", () => menuOpen = false);
            mainMenu.Add(closeMenuButton);
            root.Add(mainMenu);
            SelectTab(Tab.Create);
        }

        void SelectTab(Tab value)
        {
            tab = value;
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
                case Tab.Garage: tabPage.Add(BuildGarage()); break;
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
            tabPage.Add(Text($"En fazla {(session ? session.MaxPlayers : 4)} oyuncu. Mini oyunu odada seçersin.", "muted"));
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
                info.Add(Text($"Host: {room.HostName}   ·   {room.Players}/{room.MaxPlayers}{(room.InGame ? "   ·   maçta" : "")}", "muted"));
                var lobbyId = room.LobbyId;
                var join = Btn(room.IsFull ? "Dolu" : "Katıl", () => SessionManager.Instance.JoinRoom(lobbyId), "btn-primary");
                join.SetEnabled(!room.IsFull && !room.InGame);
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

            garage.Add(Text("ARABA", "section"));
            var modelName = Text("", "picker-name");
            var modelSummary = Text("", "muted");
            var modelStats = Text("", "muted");
            garage.Add(Row(Btn("◀", () => ChangeModel(-1), "btn-small"), modelName, Btn("▶", () => ChangeModel(1), "btn-small")));
            garage.Add(modelSummary);
            garage.Add(modelStats);

            garage.Add(Text("RENK", "section"));
            var swatches = With(new VisualElement(), "chips");
            auto = Btn("Otomatik", () => ApplyLook(CurrentModel(), PlayerProfile.AutoColor), "swatch", "swatch-auto");
            swatches.Add(auto);
            for (int i = 0; i < NetworkPlayer.SlotColors.Length; i++)
            {
                int index = i;
                var swatch = Btn("", () => ApplyLook(CurrentModel(), index), "swatch");
                swatch.style.backgroundColor = NetworkPlayer.SlotColors[i];
                swatch.tooltip = PlayerProfile.ColorNames[i];
                swatches.Add(swatch);
                buttons.Add(swatch);
            }
            garage.Add(swatches);

            void Refresh()
            {
                int model = CurrentModel();
                modelName.text = library ? library[model].displayName : "—";
                var tuning = library ? library[model].tuning : null;
                modelSummary.text = tuning != null ? tuning.summary : "";
                modelStats.text = tuning != null
                    ? $"Hız {Dots(tuning.SpeedRating)}   Hızlanma {Dots(tuning.AccelerationRating)}   " +
                      $"Yol tutuş {Dots(tuning.HandlingRating)}   Ağırlık {Dots(tuning.WeightRating)}"
                    : "";
                int color = CurrentColor();
                auto.EnableInClassList("swatch--active", color == PlayerProfile.AutoColor);
                for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("swatch--active", i == color);
            }

            void ChangeModel(int step) => ApplyLook((CurrentModel() + step + modelCount) % modelCount, CurrentColor());

            void ApplyLook(int model, int color)
            {
                var local = NetworkPlayer.Local;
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

        static string Dots(int rating) => new string('●', rating) + new string('○', 5 - rating);

        static int CurrentModel() => NetworkPlayer.Local ? NetworkPlayer.Local.CarModel : PlayerProfile.CarModel;
        static int CurrentColor() => NetworkPlayer.Local ? NetworkPlayer.Local.ColorChoice : PlayerProfile.ColorIndex;

        /// <summary>Offline: show the saved look on the drivable car (OfflineOnly) right away.</summary>
        static void ApplyOfflineLook()
        {
            var offline = FindAnyObjectByType<OfflineOnly>();
            if (!offline || !offline.TryGetComponent(out CarVisuals visuals)) return;
            visuals.SetModel(PlayerProfile.CarModel);
            int color = PlayerProfile.ColorIndex;
            visuals.SetColor(color >= 0 ? NetworkPlayer.SlotColors[color] : NetworkPlayer.SlotColors[0]);
        }

        // ================= Connecting =================

        void BuildConnecting()
        {
            connecting = With(new VisualElement(), "panel", "center-panel");
            connectingText = Text("Bağlanılıyor...", "header");
            connectingText.style.unityTextAlign = TextAnchor.MiddleCenter;
            connecting.Add(connectingText);
            connecting.Add(With(new VisualElement(), "gap"));
            connecting.Add(Btn("İptal", () => SessionManager.Instance.LeaveRoom()));
            root.Add(connecting);
        }

        // ================= Room =================

        void BuildRoom()
        {
            roomPanel = With(new VisualElement(), "panel", "room-panel");
            roomTitle = Text("", "header");
            roomPanel.Add(roomTitle);
            roomCode = Text("", "grow");
            roomPanel.Add(Row(roomCode, Btn("Kopyala", () => GUIUtility.systemCopyBuffer = SessionManager.Instance.RoomCode, "btn-small")));
            roomVisibility = Text("", "muted");
            roomPanel.Add(roomVisibility);

            roomPlayersHeader = Text("", "section");
            roomPanel.Add(roomPlayersHeader);
            roomPlayers = new VisualElement();
            roomPanel.Add(roomPlayers);

            roomPanel.Add(Text("MİNİ OYUN", "section"));
            roomModeLabel = Text("", "muted");
            roomPanel.Add(roomModeLabel);
            roomModes = With(new VisualElement(), "chips");
            roomPanel.Add(roomModes);

            roomGarage = new VisualElement();
            roomPanel.Add(roomGarage);

            roomPanel.Add(Spacer());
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

            var garageButton = Btn("Arabanı Seç", ToggleRoomGarage);
            garageButton.style.flexGrow = 1;
            inviteButton = Btn("Davet Et", () => SessionManager.Instance.InviteFriends());
            inviteButton.style.flexGrow = 1;
            leaveButton = Btn("Odadan Ayrıl", () => SessionManager.Instance.LeaveRoom(), "btn-danger");
            leaveButton.style.flexGrow = 1;
            roomPanel.Add(Row(garageButton, inviteButton, leaveButton));
            roomPanel.Add(Btn("Paneli Gizle (Esc)", () => menuOpen = false, "btn-small"));
            root.Add(roomPanel);

            roomHint = With(new VisualElement(), "room-hint");
            roomHintCode = Text("", "hud-text");
            roomHintCode.style.fontSize = 24;
            roomHint.Add(roomHintCode);
            var hintKeys = Text("Esc: Oda menüsü   ·   R: Hazır", "hud-text", "muted");
            hintKeys.style.fontSize = 20;
            roomHint.Add(hintKeys);
            root.Add(roomHint);
        }

        void ToggleRoomGarage()
        {
            roomGarageOpen = !roomGarageOpen;
            roomGarage.Clear();
            if (roomGarageOpen) roomGarage.Add(BuildGarage());
        }

        void RefreshRoom(SessionManager session, GameManager gm)
        {
            SetText(roomTitle, session.RoomName ?? "Oda");
            SetText(roomCode, $"Oda kodu: <color=#FFD24D>{session.RoomCode}</color>");
            SetText(roomVisibility, session.Mode == SessionMode.LocalTest ? "Yerel oda (IP ile katılım)"
                : session.RoomIsPublic ? "Herkese açık oda" : "Gizli oda (kodla katılım)");
            SetText(roomPlayersHeader, $"OYUNCULAR {gm.Players.Count}/{session.MaxPlayers}");

            string signature = string.Join("|", gm.Players.Select(p => $"{p.OwnerClientId}:{p.DisplayName}:{p.IsReady}:{p.Color}"))
                               + session.IsHost;
            if (signature != playersSignature)
            {
                playersSignature = signature;
                roomPlayers.Clear();
                foreach (var player in gm.Players) roomPlayers.Add(PlayerRow(session, player));
                for (int i = gm.Players.Count; i < session.MaxPlayers; i++)
                    roomPlayers.Add(With(Row(Text("— boş —", "muted")), "list-row"));
            }

            string modes = $"{gm.ModeChoice}:{session.IsHost}:{gm.Modes.Count}";
            if (modes != modesSignature)
            {
                modesSignature = modes;
                roomModes.Clear();
                string current = gm.ModeChoice == GameManager.RandomMode ? "Karışık (her tur rastgele)" : gm.Modes[gm.ModeChoice].DisplayName;
                roomModeLabel.text = session.IsHost ? $"Seçili: {current}" : $"Host'un seçimi: {current}";
                if (session.IsHost)
                {
                    for (int i = 0; i < gm.Modes.Count; i++)
                    {
                        int index = i;
                        var chip = Btn(gm.Modes[i].DisplayName, () => GameManager.Instance.SelectMode(index), "chip");
                        chip.EnableInClassList("chip--active", gm.ModeChoice == i);
                        chip.tooltip = gm.Modes[i].Instructions;
                        roomModes.Add(chip);
                    }
                    var random = Btn("KARIŞIK", () => GameManager.Instance.SelectMode(GameManager.RandomMode), "chip");
                    random.EnableInClassList("chip--active", gm.ModeChoice == GameManager.RandomMode);
                    roomModes.Add(random);
                }
            }

            var local = NetworkPlayer.Local;
            readyButton.SetEnabled(local);
            readyButton.text = local && local.IsReady ? "Hazır değilim (R)" : "Hazırım! (R)";
            Show(startButton, session.IsHost);
            startButton.SetEnabled(gm.CanStartMatch);
            SetText(roomInfo, session.IsHost
                ? gm.CanStartMatch ? "Herkes hazır, başlatabilirsin!"
                : gm.Players.Count < gm.MinPlayersToStart ? $"En az {gm.MinPlayersToStart} oyuncu gerekli." : "Herkes hazır olunca başlatabilirsin."
                : "Host'un maçı başlatması bekleniyor...");
            Show(inviteButton, session.Mode == SessionMode.Steam);
            leaveButton.text = session.IsHost ? "Odayı Kapat" : "Odadan Ayrıl";

            int ready = gm.Players.Count(p => p.IsReady);
            SetText(roomHintCode, $"Oda kodu: <color=#FFD24D>{session.RoomCode}</color>   ·   {gm.Players.Count}/{session.MaxPlayers} oyuncu, {ready} hazır");
        }

        VisualElement PlayerRow(SessionManager session, NetworkPlayer player)
        {
            var dot = With(new VisualElement(), "dot");
            dot.style.backgroundColor = player.Color;
            var name = Text(player.DisplayName, "grow", "ellipsis");
            name.style.color = player.Color;
            var row = With(Row(dot, name), "list-row");
            if (player.IsHostPlayer) row.Add(Text("HOST", "tag"));
            if (player.IsOwner) row.Add(Text("SEN", "tag"));
            row.Add(Text(player.IsReady ? "HAZIR" : "bekliyor", "tag", player.IsReady ? "tag-ready" : "muted"));
            if (session.IsHost && !player.IsHostPlayer)
            {
                ulong id = player.OwnerClientId;
                row.Add(Btn("At", () => SessionManager.Instance.Kick(id), "btn-small", "btn-danger"));
            }
            return row;
        }

        // ================= Pause =================

        void BuildPause()
        {
            pausePanel = With(new VisualElement(), "panel", "center-panel");
            var title = Text("Duraklatıldı", "header");
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            pausePanel.Add(title);
            pausePanel.Add(Text("Maç devam ediyor, araban duruyor.", "muted"));
            pausePanel.Add(With(new VisualElement(), "gap"));
            pausePanel.Add(Btn("Devam (Esc)", () => menuOpen = false, "btn-primary"));
            pausePanel.Add(Btn("Odadan Ayrıl", () => SessionManager.Instance.LeaveRoom(), "btn-danger"));
            root.Add(pausePanel);
        }

        // ================= Results (match end) =================

        void BuildResults()
        {
            resultsPanel = With(new VisualElement(), "panel", "results-panel");
            resultsTitle = Text("", "title");
            resultsPanel.Add(resultsTitle);
            resultsRows = new VisualElement();
            resultsPanel.Add(resultsRows);
            resultsFooter = Text("", "muted");
            resultsFooter.style.unityTextAlign = TextAnchor.MiddleCenter;
            resultsFooter.style.marginTop = 12;
            resultsPanel.Add(resultsFooter);
            root.Add(resultsPanel);
        }

        void RefreshResults(GameManager gm)
        {
            var champion = gm.MatchWinner;
            SetText(resultsTitle, champion ? $"{champion.DisplayName} ŞAMPİYON!" : "MAÇ BİTTİ");
            if (champion) resultsTitle.style.color = champion.Color;
            SetText(resultsFooter, $"Odaya dönülüyor... {Mathf.CeilToInt(gm.StateTimeRemaining)}");

            var ranked = gm.Players.OrderByDescending(p => p.Score).ToList();
            string signature = string.Join("|", ranked.Select(p => $"{p.DisplayName}:{p.Score}"));
            if (signature == resultsSignature) return;
            resultsSignature = signature;
            resultsRows.Clear();
            for (int i = 0; i < ranked.Count; i++)
            {
                var p = ranked[i];
                var dot = With(new VisualElement(), "dot");
                dot.style.backgroundColor = p.Color;
                var name = With(new Label(p.DisplayName), "result-name");
                name.style.color = p.Color;
                resultsRows.Add(With(Row(With(new Label($"{i + 1}."), "result-rank"), dot, name,
                    With(new Label($"{p.Score} puan"), "result-score")), "result-row"));
            }
        }

        // ================= HUD =================

        void BuildHud()
        {
            hud = With(new VisualElement(), "cp-layer");
            hud.pickingMode = PickingMode.Ignore;

            scoreboard = With(new VisualElement(), "scoreboard");
            hud.Add(scoreboard);

            hudTop = With(new VisualElement(), "hud-top");
            hudTitle = Text("", "hud-text", "hud-title");
            hudStatus = Text("", "hud-text", "hud-status");
            hudTop.Add(hudTitle);
            hudTop.Add(hudStatus);
            hud.Add(hudTop);

            hudCenter = With(new VisualElement(), "hud-center");
            countdown = Text("", "hud-text", "countdown");
            announce = Text("", "hud-text", "announce");
            subAnnounce = Text("", "hud-text", "sub-announce");
            hudCenter.Add(countdown);
            hudCenter.Add(announce);
            hudCenter.Add(subAnnounce);
            hud.Add(hudCenter);

            var bottom = With(new VisualElement(), "hud-bottom");
            personal = Text("", "hud-text", "hud-personal");
            hint = Text("", "hud-text", "hud-hint");
            bottom.Add(personal);
            bottom.Add(hint);
            hud.Add(bottom);

            speedo = With(new VisualElement(), "speedo");
            speed = Text("0", "hud-text", "speed");
            speedo.Add(Row(speed, Text(" km/s", "hud-text", "speed-unit")));
            var bar = With(new VisualElement(), "bar");
            boostFill = With(new VisualElement(), "bar-fill");
            bar.Add(boostFill);
            speedo.Add(bar);
            hud.Add(speedo);

            foreach (var e in hud.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            root.Add(hud);
        }

        void RefreshHud()
        {
            var gm = GameManager.Instance;
            bool inMatch = view == View.Match && gm;
            var state = inMatch ? gm.State : GameState.Lobby;

            // Speedometer and boost of the car this machine drives.
            if (!offlineCar && view == View.Main)
            {
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            CarController myCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car
                : offlineCar && offlineCar.isActiveAndEnabled ? offlineCar : null;
            Show(speedo, myCar && view != View.Connecting && !(view == View.Room && menuOpen));
            if (myCar)
            {
                SetText(speed, $"{Mathf.Abs(myCar.ForwardSpeed) * 3.6f:0}");
                float boost = NetworkPlayer.Local ? NetworkPlayer.Local.BoostNormalized : myCar.BoostNormalized;
                boostFill.style.width = Length.Percent(boost * 100f);
            }

            Show(scoreboard, inMatch);
            if (inMatch) RefreshScoreboard(gm);

            Show(hudTop, inMatch && state is GameState.Playing or GameState.Countdown);
            if (inMatch)
            {
                int t = Mathf.CeilToInt(state == GameState.Playing ? gm.RoundTimeRemaining : gm.Mode.TimeRemaining);
                SetText(hudTitle, state == GameState.Playing ? $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}" : gm.Mode.DisplayName);
                SetText(hudStatus, state == GameState.Countdown ? gm.Mode.Instructions : gm.ModeStatus);
                Show(hudStatus, !string.IsNullOrEmpty(hudStatus.text));
            }

            Show(countdown, inMatch && state == GameState.Countdown);
            if (inMatch && state == GameState.Countdown) SetText(countdown, Mathf.CeilToInt(gm.StateTimeRemaining).ToString());

            bool roundEnd = inMatch && state == GameState.RoundEnd;
            Show(announce, roundEnd);
            Show(subAnnounce, roundEnd);
            if (roundEnd)
            {
                var winners = gm.RoundWinners.ToList();
                SetText(announce, winners.Count == 0 ? "BERABERE!" : string.Join(" & ", winners.Select(p => p.DisplayName)) + " turu kazandı!");
                announce.style.color = winners.Count > 0 ? winners[0].Color : Color.white;
                SetText(subAnnounce, gm.ModeStatus);
            }

            Show(resultsPanel, inMatch && state == GameState.MatchEnd);
            if (inMatch && state == GameState.MatchEnd) RefreshResults(gm);

            var local = NetworkPlayer.Local;
            string mine = inMatch && state == GameState.Playing && local ? gm.Mode.DescribeForPlayer(local) : string.Empty;
            SetText(personal, mine);
            Show(personal, !string.IsNullOrEmpty(mine));

            string help = view switch
            {
                View.Main when !menuOpen => "WASD / Oklar: Sür   ·   Space: El freni   ·   Shift: Boost   ·   Backspace: Başa dön   ·   Esc: Online oyna",
                View.Room when !menuOpen => "Odada serbest sür   ·   R: Hazır   ·   Backspace: Başa dön",
                _ => string.Empty,
            };
            SetText(hint, help);
            Show(hint, help.Length > 0);
        }

        void RefreshScoreboard(GameManager gm)
        {
            string signature = string.Join("|", gm.Players.Select(p => $"{p.DisplayName}:{p.Score}:{p.IsInWorld}:{p.Color}")) + gm.PointsToWin;
            if (signature != scoreboardSignature)
            {
                scoreboardSignature = signature;
                scoreboard.Clear();
                foreach (var p in gm.Players)
                {
                    var dot = With(new VisualElement(), "dot");
                    dot.style.backgroundColor = p.Color;
                    var name = With(new Label(p.DisplayName), "score-name", "hud-text", "ellipsis");
                    name.style.color = p.Color;
                    name.style.unityTextAlign = TextAnchor.MiddleLeft;
                    var bar = With(new VisualElement(), "bar", "bar-small");
                    var fill = With(new VisualElement(), "bar-fill");
                    fill.name = "boost";
                    bar.Add(fill);
                    var row = With(Row(dot, name, With(new Label($"{p.Score}/{gm.PointsToWin}"), "score-value", "hud-text"), bar), "score-row");
                    row.EnableInClassList("score-out", !p.IsInWorld);
                    row.userData = p;
                    scoreboard.Add(row);
                }
            }
            foreach (var row in scoreboard.Children())
                if (row.userData is NetworkPlayer p && p)
                    row.Q("boost").style.width = Length.Percent(p.BoostNormalized * 100f);
        }

        // ================= Menu visibility =================

        void RefreshMenus()
        {
            var session = SessionManager.Instance;
            var gm = GameManager.Instance;

            Show(mainMenu, view == View.Main && menuOpen && session);
            Show(connecting, view is View.Connecting or View.Syncing);
            Show(roomPanel, view == View.Room && menuOpen);
            Show(roomHint, view == View.Room && !menuOpen);
            Show(pausePanel, view == View.Match && menuOpen && gm && gm.State != GameState.MatchEnd);

            if (!session) return;
            if (view == View.Main && menuOpen)
            {
                SetText(steamText, session.SteamAvailable
                    ? $"Steam: {SteamBootstrap.LocalName}  (App {SteamBootstrap.AppId})"
                    : $"Steam kapalı: {SteamBootstrap.InitError}");
                steamText.EnableInClassList("error", !session.SteamAvailable);
                string error = SessionManager.LastError;
                Show(errorBox, !string.IsNullOrEmpty(error));
                SetText(errorText, error ?? string.Empty);
                Show(closeMenuButton, openMenuWithEscape);
                if (tab == Tab.Browse) RefreshRoomList(session);
                var create = tabPage.Q<Button>("create-room");
                create?.SetEnabled(session.SteamAvailable);
            }
            if (view is View.Connecting or View.Syncing)
                SetText(connectingText, view == View.Syncing ? "Oda senkronize ediliyor..." : session.StatusMessage ?? "Bağlanılıyor...");
            if (view == View.Room && gm) RefreshRoom(session, gm);
        }
    }
}
