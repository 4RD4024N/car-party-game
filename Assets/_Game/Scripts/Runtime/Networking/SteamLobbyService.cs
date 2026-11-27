using System;
using System.Collections.Generic;
using CarParty.Localization;
using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Thin wrapper over Steam matchmaking lobbies: create, browse, find by code, join, leave, invite.
    /// While in a joinable room it publishes the "connect" rich presence, so friends get "Join Game"
    /// in their Steam friends list.
    /// App 480 is shared with every Steamworks developer, so all our lobbies are tagged and filtered
    /// by <see cref="GameTag"/> and protocol version.
    /// </summary>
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

        const string GameTag = "carparty";
        const string VisibilityPublic = "public";
        const string VisibilityPrivate = "private";
        const string StatePlaying = "playing";
        const string StateLobby = "lobby";
        public const string ConnectLobbyArg = "+connect_lobby";
        const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const int CodeLength = 6;
        public const int MaxNameLength = 40;

        /// <summary>
        /// Text from another player for a label: no markup (the labels read "&lt;size=...&gt;" as formatting), no control or
        /// invisible characters, at most <paramref name="max"/> characters.
        /// </summary>
        public static string PlainText(string text, int max)
        {
            string clean = Players.RoomChat.Clean((text ?? string.Empty).Replace('<', ' ').Replace('>', ' '));
            if (clean.Length > max) clean = clean.Substring(0, char.IsHighSurrogate(clean[max - 1]) ? max - 1 : max);
            return clean.Trim();
        }

        /// <summary>A room code as it can only be: <see cref="CodeLength"/> characters of the code alphabet, else empty.</summary>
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
        // Browsing and looking a code up are separate calls with their own results: one must not cancel the other
        // (a code looked up while the list loads used to swallow the list, leaving it "loading" for good).
        CallResult<LobbyMatchList_t> lobbyList;
        CallResult<LobbyMatchList_t> codeSearch;
        Callback<GameLobbyJoinRequested_t> joinRequested;
        Callback<GameRichPresenceJoinRequested_t> presenceJoinRequested;

        Action<CSteamID, string> pendingCreate;
        Action<CSteamID, string> pendingJoin;
        Action<List<RoomInfo>> pendingList, pendingCode;
        (string name, bool isPublic, int protocolVersion) createSettings;

        public CSteamID CurrentLobby { get; private set; } = CSteamID.Nil;
        public bool InLobby => CurrentLobby != CSteamID.Nil;
        public bool IsBusy => pendingCreate != null || pendingJoin != null;

        /// <summary>Raised when the player accepts an invite / "Join Game" from the Steam overlay or friends list.</summary>
        public event Action<CSteamID> JoinRequested;

        void Start()
        {
            if (!SteamBootstrap.IsReady) return;
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            lobbyList = CallResult<LobbyMatchList_t>.Create((result, failed) => Finish(ref pendingList, result, failed));
            codeSearch = CallResult<LobbyMatchList_t>.Create((result, failed) => Finish(ref pendingCode, result, failed));
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => JoinRequested?.Invoke(r.m_steamIDLobby));
            presenceJoinRequested = Callback<GameRichPresenceJoinRequested_t>.Create(OnPresenceJoinRequested);
        }

        void OnDestroy()
        {
            LeaveLobby();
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

        // ---------- Create ----------

        public void CreateLobby(string roomName, bool isPublic, int maxPlayers, int protocolVersion,
            Action<CSteamID, string> onDone)
        {
            if (!Ready(onDone)) return;
            pendingCreate = onDone;
            createSettings = (roomName, isPublic, protocolVersion);
            // Always a "public" Steam lobby so it can be found by code; our own visibility tag hides
            // private rooms from the browser.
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

        // ---------- Browse ----------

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
            Finish(ref pendingList, default, true); // a browse still waiting ends (empty) rather than never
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

        /// <summary>Hands a list result (empty on failure) to whoever asked for it, once.</summary>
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

        // Lobby data is written by whoever made the lobby - anyone on app 480 - so it is cleaned before it is shown.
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

        // ---------- Join / leave ----------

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
        }

        // ---------- Room state ----------

        /// <summary>
        /// Host only: marks the room as in a match (the browser says so). It stays open: a player who joins mid-match
        /// watches until the next round, then plays.
        /// </summary>
        public void SetInGame(bool inGame)
        {
            if (!InLobby || SteamMatchmaking.GetLobbyOwner(CurrentLobby) != SteamBootstrap.LocalSteamId) return;
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyState, inGame ? StatePlaying : StateLobby);
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, true);
            UpdatePresence(inGame);
        }

        /// <summary>"Join Game" for friends (in the room or mid-match: they watch until the next round); the friends list's status.</summary>
        void UpdatePresence(bool inGame)
        {
            if (!InLobby) return;
            SteamFriends.SetRichPresence("connect", $"{ConnectLobbyArg} {CurrentLobby.m_SteamID}");
            // Friends read it in this player's language (Steam's localized rich presence tokens are not set up).
            SteamFriends.SetRichPresence("status", Loc.T(inGame ? "steam.presence.match" : "steam.presence.room"));
        }

        public RoomInfo CurrentRoom => InLobby ? ReadRoom(CurrentLobby) : null;

        public void OpenInviteOverlay()
        {
            if (InLobby) SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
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
