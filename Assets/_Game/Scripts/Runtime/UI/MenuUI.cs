using CarParty.Cars;
using CarParty.Core;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.UI
{
    /// <summary>
    /// Temporary IMGUI front-end for the room system: main menu (create / browse / code / local test),
    /// connecting overlay, the room panel (players, ready, kick, start, invite, leave) and the pause menu.
    /// Esc toggles whichever of them belongs to the current screen.
    /// All logic lives in <see cref="SessionManager"/> and <see cref="GameManager"/>.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        enum Tab { Create, Browse, Code, Local }

        enum View { Main, Connecting, Syncing, Room, Match }

        static readonly string[] TabNames = { "Oda Kur", "Odalar", "Kodla Katıl", "Yerel Test" };

        [Tooltip("Free-roam scenes: the main menu stays closed until Esc, so you can drive offline first.")]
        [SerializeField] bool openMenuWithEscape;

        Tab tab;
        string roomName;
        bool roomIsPublic = true;
        string joinCode = string.Empty;
        string localAddress = "127.0.0.1";
        Vector2 roomListScroll;
        View view = View.Main;
        bool menuOpen;

        static readonly Color Muted = new(0.75f, 0.78f, 0.85f);
        static readonly Color Accent = new(1f, 0.82f, 0.3f);
        static readonly Color ErrorColor = new(1f, 0.45f, 0.4f);

        void Awake() => menuOpen = OpensByDefault(view);

        void OnDisable() => CarInput.Blocked = false;

        void Update()
        {
            var current = CurrentView();
            if (current != view)
            {
                view = current;
                menuOpen = OpensByDefault(view);
            }

            bool toggleable = view is View.Room or View.Match || (view == View.Main && openMenuWithEscape);
            if (toggleable && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                menuOpen = !menuOpen;

            // The main menu has text fields and the pause menu means "hands off"; the room panel lets you drive.
            CarInput.Blocked = menuOpen && (view is View.Main or View.Match);
        }

        /// <summary>Main menu: as configured (always when there is an error to show); room panel: on entering; pause: closed.</summary>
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

        void OnGUI()
        {
            var session = SessionManager.Instance;
            if (!session) return;
            float width = UiStyles.Begin();

            switch (view)
            {
                case View.Main:
                    if (menuOpen) DrawMainMenu(session, width);
                    else UiStyles.Centered(width, 20, "Esc: Online oyna (oda kur / katıl)", UiStyles.Body, Color.white);
                    break;
                case View.Connecting:
                    DrawConnecting(session, width);
                    break;
                case View.Syncing:
                    UiStyles.Centered(width, 60, "Oda senkronize ediliyor...", UiStyles.Body, Color.white);
                    break;
                case View.Room:
                    if (menuOpen) DrawRoom(session, GameManager.Instance, width);
                    else DrawRoomHint(session, width);
                    break;
                case View.Match:
                    if (menuOpen) DrawPause(session, width);
                    break;
            }
        }

        // ================= Main menu =================

        void DrawMainMenu(SessionManager session, float width)
        {
            var panel = new Rect(60f, 60f, 760f, 960f);
            UiStyles.Panel(panel);
            GUILayout.BeginArea(new Rect(panel.x + 30f, panel.y + 24f, panel.width - 60f, panel.height - 48f));

            UiStyles.Header.normal.textColor = Color.white;
            GUILayout.Label("CAR PARTY", UiStyles.Title);
            Line(session.SteamAvailable
                    ? $"Steam: {SteamBootstrap.LocalName}  (App {SteamBootstrap.AppId})"
                    : $"Steam kapalı: {SteamBootstrap.InitError}",
                session.SteamAvailable ? Muted : ErrorColor);

            if (!string.IsNullOrEmpty(SessionManager.LastError))
            {
                GUILayout.Space(8f);
                GUILayout.BeginHorizontal();
                Line("⚠ " + SessionManager.LastError, ErrorColor);
                if (GUILayout.Button("Tamam", UiStyles.Button, GUILayout.Width(120f))) SessionManager.LastError = null;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(16f);
            var newTab = (Tab)GUILayout.Toolbar((int)tab, TabNames, UiStyles.Button, GUILayout.Height(52f));
            if (newTab != tab)
            {
                tab = newTab;
                if (tab == Tab.Browse) session.RefreshRoomList();
            }
            GUILayout.Space(20f);

            switch (tab)
            {
                case Tab.Create: DrawCreateTab(session); break;
                case Tab.Browse: DrawBrowseTab(session); break;
                case Tab.Code: DrawCodeTab(session); break;
                case Tab.Local: DrawLocalTab(session); break;
            }

            if (openMenuWithEscape)
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Kapat ve Sür (Esc)", UiStyles.Button, GUILayout.Height(56f))) menuOpen = false;
            }
            GUILayout.EndArea();
        }

        void DrawCreateTab(SessionManager session)
        {
            roomName ??= $"{SessionManager.LocalPlayerName}'in odası";
            Line("Oda adı", Muted);
            roomName = GUILayout.TextField(roomName, 32, UiStyles.TextField, GUILayout.Height(48f));
            GUILayout.Space(10f);
            roomIsPublic = GUILayout.Toggle(roomIsPublic, "  Herkese açık (oda listesinde görünsün)", UiStyles.Toggle);
            Line(roomIsPublic
                ? "Herkes listeden, arkadaşların davetle veya kodla katılabilir."
                : "Gizli oda: sadece kodla veya Steam daveti ile katılınır.", Muted);
            Line($"En fazla {session.MaxPlayers} oyuncu.", Muted);
            GUILayout.Space(20f);

            GUI.enabled = session.SteamAvailable;
            if (GUILayout.Button("Oda Kur", UiStyles.Button, GUILayout.Height(64f)))
                session.CreateRoom(roomName, roomIsPublic);
            GUI.enabled = true;
        }

        void DrawBrowseTab(SessionManager session)
        {
            GUILayout.BeginHorizontal();
            Line(session.IsRefreshingRooms ? "Odalar aranıyor..." : $"{session.RoomList.Count} açık oda bulundu", Muted);
            GUI.enabled = session.SteamAvailable && !session.IsRefreshingRooms;
            if (GUILayout.Button("Yenile", UiStyles.Button, GUILayout.Width(160f), GUILayout.Height(44f)))
                session.RefreshRoomList();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);

            roomListScroll = GUILayout.BeginScrollView(roomListScroll, GUILayout.Height(560f));
            foreach (var room in session.RoomList)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.BeginVertical();
                GUILayout.Label(room.Name, UiStyles.BodyLeft);
                Line($"Host: {room.HostName}   ·   {room.Players}/{room.MaxPlayers}{(room.InGame ? "   ·   maçta" : "")}", Muted);
                GUILayout.EndVertical();
                GUI.enabled = !room.IsFull && !room.InGame;
                if (GUILayout.Button(room.IsFull ? "Dolu" : "Katıl", UiStyles.Button, GUILayout.Width(150f), GUILayout.Height(64f)))
                    session.JoinRoom(room.LobbyId);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
            if (session.RoomList.Count == 0 && !session.IsRefreshingRooms)
                Line("Henüz açık oda yok. İlk odayı sen kur!", Muted);
            GUILayout.EndScrollView();
        }

        void DrawCodeTab(SessionManager session)
        {
            Line("Arkadaşının paylaştığı 6 haneli oda kodu", Muted);
            joinCode = GUILayout.TextField(joinCode, SteamLobbyService.CodeLength, UiStyles.TextField, GUILayout.Height(56f))
                .ToUpperInvariant();
            GUILayout.Space(16f);
            GUI.enabled = session.SteamAvailable && joinCode.Trim().Length == SteamLobbyService.CodeLength;
            if (GUILayout.Button("Katıl", UiStyles.Button, GUILayout.Height(64f))) session.JoinByCode(joinCode);
            GUI.enabled = true;
        }

        void DrawLocalTab(SessionManager session)
        {
            Line("Steam olmadan doğrudan IP ile bağlanır. Geliştirme testleri için:", Muted);
            Line("Window → Multiplayer → Multiplayer Play Mode ile sanal oyuncu aç.", Muted);
            GUILayout.Space(16f);
            if (GUILayout.Button("Yerel Oda Aç (Host)", UiStyles.Button, GUILayout.Height(64f))) session.HostLocal();
            GUILayout.Space(24f);
            Line("Host IP adresi", Muted);
            localAddress = GUILayout.TextField(localAddress, 64, UiStyles.TextField, GUILayout.Height(48f));
            GUILayout.Space(10f);
            if (GUILayout.Button("Yerel Odaya Katıl", UiStyles.Button, GUILayout.Height(64f))) session.JoinLocal(localAddress);
        }

        // ================= Connecting =================

        static void DrawConnecting(SessionManager session, float width)
        {
            var panel = new Rect(width * 0.5f - 320f, 380f, 640f, 260f);
            UiStyles.Panel(panel);
            GUILayout.BeginArea(new Rect(panel.x + 30f, panel.y + 30f, panel.width - 60f, panel.height - 60f));
            GUILayout.Label(session.StatusMessage ?? "Bağlanılıyor...", UiStyles.Body);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("İptal", UiStyles.Button, GUILayout.Height(60f))) session.LeaveRoom();
            GUILayout.EndArea();
        }

        // ================= Room =================

        void DrawRoom(SessionManager session, GameManager gm, float width)
        {
            var panel = new Rect(width - 700f, 40f, 660f, 1000f);
            UiStyles.Panel(panel);
            GUILayout.BeginArea(new Rect(panel.x + 30f, panel.y + 24f, panel.width - 60f, panel.height - 48f));

            UiStyles.Header.normal.textColor = Color.white;
            GUILayout.Label(session.RoomName ?? "Oda", UiStyles.Header);
            GUILayout.BeginHorizontal();
            Line($"Oda kodu: <color=#FFD24D>{session.RoomCode}</color>", Color.white);
            if (GUILayout.Button("Kopyala", UiStyles.Button, GUILayout.Width(140f)))
                GUIUtility.systemCopyBuffer = session.RoomCode;
            GUILayout.EndHorizontal();
            Line(session.Mode == SessionMode.LocalTest ? "Yerel test odası"
                : session.RoomIsPublic ? "Herkese açık oda" : "Gizli oda (kodla katılım)", Muted);

            GUILayout.Space(16f);
            Line($"Oyuncular {gm.Players.Count}/{session.MaxPlayers}", Accent);
            foreach (var player in gm.Players) DrawPlayerRow(session, player);
            for (int i = gm.Players.Count; i < session.MaxPlayers; i++) Line("  — boş —", new Color(1f, 1f, 1f, 0.3f));

            GUILayout.Space(12f);
            DrawModePicker(session, gm);
            GUILayout.FlexibleSpace();

            var local = NetworkPlayer.Local;
            if (local)
            {
                bool isReady = local.IsReady;
                if (GUILayout.Button(isReady ? "Hazır değilim (R)" : "Hazırım! (R)", UiStyles.Button, GUILayout.Height(60f)))
                    local.ToggleReady();
            }

            if (session.IsHost)
            {
                GUI.enabled = gm.CanStartMatch;
                if (GUILayout.Button("Maçı Başlat (F1)", UiStyles.Button, GUILayout.Height(60f))) gm.RequestStartMatch();
                GUI.enabled = true;
                if (!gm.CanStartMatch)
                    Line(gm.Players.Count < gm.MinPlayersToStart
                        ? $"En az {gm.MinPlayersToStart} oyuncu gerekli."
                        : "Herkes hazır olunca başlatabilirsin.", Muted);
            }
            else
            {
                Line("Host'un maçı başlatması bekleniyor...", Muted);
            }

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (session.Mode == SessionMode.Steam &&
                GUILayout.Button("Arkadaş Davet Et", UiStyles.Button, GUILayout.Height(54f)))
                session.InviteFriends();
            if (GUILayout.Button(session.IsHost ? "Odayı Kapat" : "Odadan Ayrıl", UiStyles.Button, GUILayout.Height(54f)))
                session.LeaveRoom();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Paneli Gizle (Esc)", UiStyles.Button, GUILayout.Height(48f))) menuOpen = false;
            GUILayout.EndArea();

            UiStyles.Centered(width - 700f, UiStyles.ReferenceHeight - 50f,
                "Sür: WASD / Ok tuşları / Gamepad   ·   El freni: Space   ·   Boost: Shift / A", UiStyles.Small, Color.white);
        }

        static void DrawModePicker(SessionManager session, GameManager gm)
        {
            string current = gm.ModeChoice == GameManager.RandomMode ? "Karışık" : gm.Modes[gm.ModeChoice].DisplayName;
            Line($"Mod: <color=#FFD24D>{current}</color>", Color.white);
            if (!session.IsHost) return;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < gm.Modes.Count; i++)
                if (GUILayout.Button(gm.Modes[i].DisplayName, UiStyles.Button, GUILayout.Height(44f))) gm.SelectMode(i);
            if (GUILayout.Button("Karışık", UiStyles.Button, GUILayout.Height(44f))) gm.SelectMode(GameManager.RandomMode);
            GUILayout.EndHorizontal();
        }

        static void DrawRoomHint(SessionManager session, float width)
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            int ready = 0;
            foreach (var p in gm.Players) if (p.IsReady) ready++;
            UiStyles.Shadowed(new Rect(width - 640f, 20f, 620f, 40f),
                $"Oda kodu: <color=#FFD24D>{session.RoomCode}</color>   ·   {gm.Players.Count}/{session.MaxPlayers} oyuncu, {ready} hazır",
                UiStyles.BodyLeft, Color.white);
            UiStyles.Shadowed(new Rect(width - 640f, 58f, 620f, 34f), "Esc: Oda menüsü   ·   R: Hazır",
                UiStyles.BodyLeft, Muted);
        }

        static void DrawPlayerRow(SessionManager session, NetworkPlayer player)
        {
            GUILayout.BeginHorizontal(GUI.skin.box, GUILayout.Height(52f));
            string tags = (player.IsHostPlayer ? "  [HOST]" : "") + (player.IsOwner ? "  (sen)" : "");
            UiStyles.BodyLeft.normal.textColor = player.Color;
            GUILayout.Label(player.DisplayName + tags, UiStyles.BodyLeft);
            GUILayout.FlexibleSpace();
            UiStyles.BodyLeft.normal.textColor = player.IsReady ? new Color(0.4f, 1f, 0.5f) : Muted;
            GUILayout.Label(player.IsReady ? "HAZIR" : "bekliyor", UiStyles.BodyLeft, GUILayout.Width(130f));
            if (session.IsHost && !player.IsHostPlayer &&
                GUILayout.Button("At", UiStyles.Button, GUILayout.Width(70f)))
                session.Kick(player.OwnerClientId);
            GUILayout.EndHorizontal();
        }

        // ================= Pause =================

        void DrawPause(SessionManager session, float width)
        {
            var panel = new Rect(width * 0.5f - 300f, 380f, 600f, 300f);
            UiStyles.Panel(panel);
            GUILayout.BeginArea(new Rect(panel.x + 30f, panel.y + 30f, panel.width - 60f, panel.height - 60f));
            GUILayout.Label("Duraklatıldı (maç devam ediyor)", UiStyles.Body);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Devam (Esc)", UiStyles.Button, GUILayout.Height(60f))) menuOpen = false;
            if (GUILayout.Button(session.IsHost ? "Odayı Kapat" : "Odadan Ayrıl", UiStyles.Button, GUILayout.Height(60f)))
                session.LeaveRoom();
            GUILayout.EndArea();
        }

        static void Line(string text, Color color)
        {
            UiStyles.BodyLeft.normal.textColor = color;
            GUILayout.Label(text, UiStyles.BodyLeft);
        }
    }
}
