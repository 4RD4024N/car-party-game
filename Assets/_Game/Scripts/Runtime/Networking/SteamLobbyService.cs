using System;
using System.Collections.Generic;
using CarParty.Localization;
using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Wrapper over Steam matchmaking lobbies. Publishes the "connect" rich presence so friends get "Join Game". App 480 is shared with every developer, so our lobbies are tagged and filtered by <see cref="GameTag"/> and protocol version.</summary>
    [DefaultExecutionOrder(-900)]
    public class SteamLobbyService : MonoBehaviour
    {
        const string KeyGame = "cp_game";
        const string KeyVersion = "cp_ver";
        const string KeyName = "cp_name";
        const string KeyCode = "cp_code";
        const string KeyHost = "cp_host";
        const string KeyVisibility = "cp_vis";
        const string KeyState = "cp_state";
        // host's member data, seen only by players in the room: its direct UDP address ("ip:port", once its router forwards it) and the room's token
        const string MemberDirect = "cp_direct";
        const string MemberToken = "cp_token";

        const string GameTag = "carparty";
        const string VisibilityPublic = "public";
        const string VisibilityPrivate = "private";
        const string StatePlaying = "playing";
        const string StateLobby = "lobby";
        public const string ConnectLobbyArg = "+connect_lobby";
        const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const int CodeLength = 6;
        public const int MaxNameLength = 40;

        /// <summary>Text from another player for a label: no markup (labels read "&lt;size=...&gt;" as formatting), no control or invisible characters, at most <paramref name="max"/> characters.</summary>
        public static string PlainText(string text, int max)
        {
            string clean = Players.RoomChat.Clean((text ?? string.Empty).Replace('<', ' ').Replace('>', ' '));
            if (clean.Length > max) clean = clean.Substring(0, char.IsHighSurrogate(clean[max - 1]) ? max - 1 : max);
            return clean.Trim();
        }

        /// <summary>The code if it is <see cref="CodeLength"/> characters of the code alphabet, else empty.</summary>
        public static string ValidCode(string code)
        {
            code = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length != CodeLength) return string.Empty;
            foreach (char c in code)
                if (CodeAlphabet.IndexOf(c) < 0) return string.Empty;
            return code;
        }

        CallResult<LobbyCreated_t> lobbyCreated;
        CallResult<LobbyEnter_t> lobbyEntered;
        // browsing and code lookup are separate calls: one must not cancel the other (a code lookup once swallowed the list, leaving it "loading")
        CallResult<LobbyMatchList_t> lobbyList;
        CallResult<LobbyMatchList_t> codeSearch;
        Callback<GameLobbyJoinRequested_t> joinRequested;
        Callback<GameRichPresenceJoinRequested_t> presenceJoinRequested;

        Action<CSteamID, string> pendingCreate;
        Action<CSteamID, string> pendingJoin;
        Action<List<RoomInfo>> pendingList, pendingCode;
        (string name, bool isPublic, int protocolVersion) createSettings;

        CSteamID currentLobby = CSteamID.Nil;
        public CSteamID CurrentLobby
        {
            get => currentLobby;
            private set
            {
                currentLobby = value;
                currentRoom = null;
            }
        }
        public bool InLobby => CurrentLobby != CSteamID.Nil;
        public bool IsBusy => pendingCreate != null || pendingJoin != null;

        public event Action<CSteamID> JoinRequested;

        void Start()
        {
            if (!SteamBootstrap.IsReady) return;
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            lobbyList = CallResult<LobbyMatchList_t>.Create((result, failed) => Finish(ref pendingList, result, failed));
            codeSearch = CallResult<LobbyMatchList_t>.Create((result, failed) => Finish(ref pendingCode, result, failed));
            lobbyDataUpdated = Callback<LobbyDataUpdate_t>.Create(u => ForgetRoom(u.m_ulSteamIDLobby));
            lobbyMembersChanged = Callback<LobbyChatUpdate_t>.Create(u => ForgetRoom(u.m_ulSteamIDLobby));
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => JoinRequested?.Invoke(r.m_steamIDLobby));
            presenceJoinRequested = Callback<GameRichPresenceJoinRequested_t>.Create(OnPresenceJoinRequested);
        }

        void OnDestroy()
        {
            LeaveLobby();
            lobbyDataUpdated?.Dispose();
            lobbyMembersChanged?.Dispose();
            joinRequested?.Dispose();
            presenceJoinRequested?.Dispose();
        }

        void OnPresenceJoinRequested(GameRichPresenceJoinRequested_t request)
        {
            var lobby = ParseConnectString(request.m_rgchConnect);
            if (lobby != CSteamID.Nil) JoinRequested?.Invoke(lobby);
        }

        /// <summary>Lobby id from a "+connect_lobby &lt;id&gt;" string (rich presence or command line).</summary>
        public static CSteamID ParseConnectString(string connect)
        {
            var parts = (connect ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int index = Array.IndexOf(parts, ConnectLobbyArg);
            return index >= 0 && index + 1 < parts.Length && ulong.TryParse(parts[index + 1], out ulong id)
                ? new CSteamID(id)
                : CSteamID.Nil;
        }

        public void CreateLobby(string roomName, bool isPublic, int maxPlayers, int protocolVersion,
            Action<CSteamID, string> onDone)
        {
            if (!Ready(onDone)) return;
            pendingCreate = onDone;
            createSettings = (roomName, isPublic, protocolVersion);
            // always a "public" Steam lobby so a code can find it; our visibility tag hides private rooms from the browser
            lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePublic, maxPlayers));
        }

        void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            var callback = pendingCreate;
            pendingCreate = null;
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Debug.LogWarning($"[Steam] Lobby not created: {result.m_eResult} (io failure: {ioFailure})");
                callback?.Invoke(CSteamID.Nil, Loc.T("steam.error.create"));
                return;
            }

            CurrentLobby = new CSteamID(result.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyGame, GameTag);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyVersion, createSettings.protocolVersion.ToString());
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyName, createSettings.name);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyCode, GenerateCode());
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyHost, SteamBootstrap.LocalName);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyVisibility,
                createSettings.isPublic ? VisibilityPublic : VisibilityPrivate);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyState, StateLobby);
            currentRoom = null;
            UpdatePresence(inGame: false);
            callback?.Invoke(CurrentLobby, null);
        }

        static string GenerateCode()
        {
            var random = new System.Random();
            var chars = new char[CodeLength];
            for (int i = 0; i < chars.Length; i++) chars[i] = CodeAlphabet[random.Next(CodeAlphabet.Length)];
            return new string(chars);
        }

        public void RequestRoomList(int protocolVersion, Action<List<RoomInfo>> onDone)
        {
            if (!SteamBootstrap.IsReady)
            {
                onDone?.Invoke(new List<RoomInfo>());
                return;
            }
            AddBaseFilters(protocolVersion);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyVisibility, VisibilityPublic, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListFilterSlotsAvailable(1);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            // a browse still waiting ends (empty) rather than never
            Finish(ref pendingList, default, true);
            pendingList = onDone;
            lobbyList.Set(SteamMatchmaking.RequestLobbyList());
        }

        public void FindRoomByCode(string code, int protocolVersion, Action<RoomInfo> onDone)
        {
            if (!SteamBootstrap.IsReady)
            {
                onDone?.Invoke(null);
                return;
            }
            AddBaseFilters(protocolVersion);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyCode, NormalizeCode(code), ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(1);
            Finish(ref pendingCode, default, true);
            pendingCode = rooms => onDone?.Invoke(rooms.Count > 0 ? rooms[0] : null);
            codeSearch.Set(SteamMatchmaking.RequestLobbyList());
        }

        public static string NormalizeCode(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();

        static void AddBaseFilters(int protocolVersion)
        {
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyGame, GameTag, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyVersion, protocolVersion.ToString(), ELobbyComparison.k_ELobbyComparisonEqual);
        }

        void Finish(ref Action<List<RoomInfo>> pending, LobbyMatchList_t result, bool ioFailure)
        {
            var callback = pending;
            pending = null;
            if (callback == null) return;
            var rooms = new List<RoomInfo>();
            if (!ioFailure)
            {
                for (int i = 0; i < result.m_nLobbiesMatching; i++)
                    rooms.Add(ReadRoom(SteamMatchmaking.GetLobbyByIndex(i)));
            }
            callback?.Invoke(rooms);
        }

        // anyone on app 480 can write lobby data: clean it before showing
        public RoomInfo ReadRoom(CSteamID lobby) => new()
        {
            LobbyId = lobby.m_SteamID,
            Name = PlainText(SteamMatchmaking.GetLobbyData(lobby, KeyName), MaxNameLength),
            Code = ValidCode(SteamMatchmaking.GetLobbyData(lobby, KeyCode)),
            HostName = PlainText(SteamMatchmaking.GetLobbyData(lobby, KeyHost), MaxNameLength),
            Players = SteamMatchmaking.GetNumLobbyMembers(lobby),
            MaxPlayers = SteamMatchmaking.GetLobbyMemberLimit(lobby),
            IsPublic = SteamMatchmaking.GetLobbyData(lobby, KeyVisibility) == VisibilityPublic,
            InGame = SteamMatchmaking.GetLobbyData(lobby, KeyState) == StatePlaying,
        };

        /// <summary>Joins the Steam lobby and returns the host's SteamID to connect the transport to.</summary>
        public void JoinLobby(CSteamID lobby, Action<CSteamID, string> onDone)
        {
            if (!Ready(onDone)) return;
            if (InLobby) LeaveLobby();
            pendingJoin = onDone;
            lobbyEntered.Set(SteamMatchmaking.JoinLobby(lobby));
        }

        void OnLobbyEntered(LobbyEnter_t result, bool ioFailure)
        {
            var callback = pendingJoin;
            pendingJoin = null;
            var lobby = new CSteamID(result.m_ulSteamIDLobby);
            var response = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;

            if (ioFailure || response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                callback?.Invoke(CSteamID.Nil, ioFailure ? Loc.T("steam.error.unavailable") : DescribeEnterFailure(response));
                return;
            }
            if (SteamMatchmaking.GetLobbyData(lobby, KeyGame) != GameTag)
            {
                SteamMatchmaking.LeaveLobby(lobby);
                callback?.Invoke(CSteamID.Nil, Loc.T("steam.error.foreign"));
                return;
            }

            CurrentLobby = lobby;
            UpdatePresence(SteamMatchmaking.GetLobbyData(lobby, KeyState) == StatePlaying);
            callback?.Invoke(SteamMatchmaking.GetLobbyOwner(lobby), null);
        }

        static string DescribeEnterFailure(EChatRoomEnterResponse response) => response switch
        {
            EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => Loc.T("steam.error.gone"),
            EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => Loc.T("net.reject.full"),
            EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed => Loc.T("steam.error.notallowed"),
            EChatRoomEnterResponse.k_EChatRoomEnterResponseBanned => Loc.T("steam.error.banned"),
            EChatRoomEnterResponse.k_EChatRoomEnterResponseLimited => Loc.T("steam.error.limited"),
            _ => Loc.T("steam.error.join"),
        };

        public void LeaveLobby()
        {
            if (!InLobby) return;
            if (SteamBootstrap.IsReady)
            {
                SteamMatchmaking.LeaveLobby(CurrentLobby);
                SteamFriends.ClearRichPresence();
            }
            CurrentLobby = CSteamID.Nil;
            shownStatus = shownGroup = null;
            presenceAt = 0f;
        }

        /// <summary>Host only: marks the room as in a match for the browser. It stays open: a player joining mid-match watches until the next round.</summary>
        public void SetInGame(bool inGame)
        {
            if (!InLobby || SteamMatchmaking.GetLobbyOwner(CurrentLobby) != SteamBootstrap.LocalSteamId) return;
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyState, inGame ? StatePlaying : StateLobby);
            currentRoom = null;
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, true);
            UpdatePresence(inGame);
        }

        const float PresenceEvery = 4f;
        float presenceAt;
        string shownStatus, shownGroup;

        void Update()
        {
            if (!SteamBootstrap.IsReady || Time.unscaledTime < presenceAt) return;
            presenceAt = Time.unscaledTime + PresenceEvery;
            RefreshPresence();
        }

        void UpdatePresence(bool inGame) => RefreshPresence();

        /// <summary>"Join Game" for friends, the friends list's status (mode, players) and the room as a group there; every member keeps its own</summary>
        void RefreshPresence()
        {
            if (!SteamBootstrap.IsReady) return;
            string status, group = null;
            if (InLobby)
            {
                int members = SteamMatchmaking.GetNumLobbyMembers(CurrentLobby);
                int max = SteamMatchmaking.GetLobbyMemberLimit(CurrentLobby);
                var game = Core.GameManager.Instance;
                var mode = game && game.State != Core.GameState.Lobby ? game.Mode : null;
                // in this player's language: Steam's localized rich presence tokens are not set up
                status = mode
                    ? Loc.T("steam.presence.mode", ("mode", mode.DisplayName), ("a", members), ("b", max))
                    : Loc.T("steam.presence.roomsize", ("a", members), ("b", max));
                group = CurrentLobby.m_SteamID.ToString();
                SteamFriends.SetRichPresence("connect", $"{ConnectLobbyArg} {CurrentLobby.m_SteamID}");
                SteamFriends.SetRichPresence("steam_player_group_size", members.ToString());
            }
            else
            {
                var session = SessionManager.Instance;
                bool solo = session && session.Mode == SessionMode.Solo && session.Status == SessionStatus.InRoom;
                status = Loc.T(solo ? "steam.presence.solo" : "steam.presence.menu");
            }
            if (group != shownGroup)
            {
                shownGroup = group;
                SteamFriends.SetRichPresence("steam_player_group", group ?? string.Empty);
                if (group == null) SteamFriends.SetRichPresence("connect", string.Empty);
            }
            if (status == shownStatus) return;
            shownStatus = status;
            SteamFriends.SetRichPresence("status", status);
        }

        /// <summary>This room as Steam has it, read again only when Steam says it changed: the room screen asks every frame, and a
        /// read now and then waits on the Steam client for a whole frame or two.</summary>
        public RoomInfo CurrentRoom
        {
            get
            {
                if (!InLobby) return null;
                // the name and code may come a moment after joining
                bool waiting = currentRoom != null && (string.IsNullOrEmpty(currentRoom.Code) || string.IsNullOrEmpty(currentRoom.Name))
                    && Time.unscaledTime >= roomRetryAt;
                if (currentRoom == null || waiting)
                {
                    currentRoom = ReadRoom(CurrentLobby);
                    roomRetryAt = Time.unscaledTime + 1f;
                }
                return currentRoom;
            }
        }

        RoomInfo currentRoom;
        float roomRetryAt;
        Callback<LobbyDataUpdate_t> lobbyDataUpdated;
        Callback<LobbyChatUpdate_t> lobbyMembersChanged;

        void ForgetRoom(ulong lobby)
        {
            if (lobby == CurrentLobby.m_SteamID) currentRoom = null;
        }

        /// <summary>Who owns the room now: Steam hands it to another member when its owner leaves.</summary>
        public CSteamID Owner => InLobby && SteamBootstrap.IsReady ? SteamMatchmaking.GetLobbyOwner(CurrentLobby) : CSteamID.Nil;

        public bool IsMember(CSteamID player)
        {
            if (!InLobby || !SteamBootstrap.IsReady) return false;
            int count = SteamMatchmaking.GetNumLobbyMembers(CurrentLobby);
            for (int i = 0; i < count; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(CurrentLobby, i) == player) return true;
            return false;
        }

        /// <summary>The room's new owner after its host left: puts its own name on it and opens it again as a room.</summary>
        public void TakeOver()
        {
            if (!InLobby || Owner != SteamBootstrap.LocalSteamId) return;
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyHost, SteamBootstrap.LocalName);
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyState, StateLobby);
            currentRoom = null;
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, true);
            UpdatePresence(inGame: false);
        }

        /// <summary>Host: the room's token for direct UDP links, and the address they go to (empty: none).</summary>
        public void SetDirect(string token, string address)
        {
            if (!InLobby) return;
            SteamMatchmaking.SetLobbyMemberData(CurrentLobby, MemberToken, token ?? string.Empty);
            SteamMatchmaking.SetLobbyMemberData(CurrentLobby, MemberDirect, address ?? string.Empty);
        }

        /// <summary>In a room: the host's token and direct UDP address, if it published them.</summary>
        public bool TryGetDirect(CSteamID host, out string token, out string ip, out ushort port)
        {
            token = ip = null;
            port = 0;
            if (!InLobby) return false;
            token = SteamMatchmaking.GetLobbyMemberData(CurrentLobby, host, MemberToken);
            string address = SteamMatchmaking.GetLobbyMemberData(CurrentLobby, host, MemberDirect);
            int colon = address?.LastIndexOf(':') ?? -1;
            if (string.IsNullOrEmpty(token) || colon <= 0 || !ushort.TryParse(address.Substring(colon + 1), out port) || port == 0) return false;
            ip = address.Substring(0, colon);
            return System.Net.IPAddress.TryParse(ip, out var parsed) && Upnp.IsPublic(parsed);
        }

        public void OpenInviteOverlay()
        {
            if (!InLobby) return;
            if (SteamUtils.IsOverlayEnabled())
            {
                SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
                return;
            }
            // no overlay in this process (see Tools/SteamEarlyOverlay): Steam's own friends window still has "Invite to game"
            Debug.LogWarning("[Steam] Overlay not available; opening the Steam friends list to invite from");
            Application.OpenURL("steam://open/friends");
        }

        bool Ready(Action<CSteamID, string> onDone)
        {
            if (!SteamBootstrap.IsReady)
            {
                onDone?.Invoke(CSteamID.Nil, Loc.T("steam.error.unavailable"));
                return false;
            }
            if (IsBusy)
            {
                onDone?.Invoke(CSteamID.Nil, Loc.T("steam.error.busy"));
                return false;
            }
            return true;
        }
    }
}
