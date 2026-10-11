using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Thin wrapper over Steam matchmaking lobbies: create, browse, find by code, join, leave, invite.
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
        const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        public const int CodeLength = 6;

        CallResult<LobbyCreated_t> lobbyCreated;
        CallResult<LobbyEnter_t> lobbyEntered;
        CallResult<LobbyMatchList_t> lobbyList;
        Callback<GameLobbyJoinRequested_t> joinRequested;

        Action<CSteamID, string> pendingCreate;
        Action<CSteamID, string> pendingJoin;
        Action<List<RoomInfo>> pendingList;
        (string name, bool isPublic, int protocolVersion) createSettings;

        public CSteamID CurrentLobby { get; private set; } = CSteamID.Nil;
        public bool InLobby => CurrentLobby != CSteamID.Nil;
        public bool IsBusy => pendingCreate != null || pendingJoin != null;

        /// <summary>Raised when the player accepts an invite / "Join game" from the Steam overlay.</summary>
        public event Action<CSteamID> JoinRequested;

        void Start()
        {
            if (!SteamBootstrap.IsReady) return;
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);
            lobbyList = CallResult<LobbyMatchList_t>.Create(OnLobbyList);
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => JoinRequested?.Invoke(r.m_steamIDLobby));
        }

        void OnDestroy()
        {
            LeaveLobby();
            joinRequested?.Dispose();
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
                callback?.Invoke(CSteamID.Nil, $"Oda oluşturulamadı ({result.m_eResult}).");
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
            pendingList = rooms => onDone?.Invoke(rooms.Count > 0 ? rooms[0] : null);
            lobbyList.Set(SteamMatchmaking.RequestLobbyList());
        }

        public static string NormalizeCode(string code) => (code ?? string.Empty).Trim().ToUpperInvariant();

        static void AddBaseFilters(int protocolVersion)
        {
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyGame, GameTag, ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListStringFilter(KeyVersion, protocolVersion.ToString(), ELobbyComparison.k_ELobbyComparisonEqual);
        }

        void OnLobbyList(LobbyMatchList_t result, bool ioFailure)
        {
            var callback = pendingList;
            pendingList = null;
            var rooms = new List<RoomInfo>();
            if (!ioFailure)
            {
                for (int i = 0; i < result.m_nLobbiesMatching; i++)
                    rooms.Add(ReadRoom(SteamMatchmaking.GetLobbyByIndex(i)));
            }
            callback?.Invoke(rooms);
        }

        public RoomInfo ReadRoom(CSteamID lobby) => new()
        {
            LobbyId = lobby.m_SteamID,
            Name = SteamMatchmaking.GetLobbyData(lobby, KeyName),
            Code = SteamMatchmaking.GetLobbyData(lobby, KeyCode),
            HostName = SteamMatchmaking.GetLobbyData(lobby, KeyHost),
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
                callback?.Invoke(CSteamID.Nil, ioFailure ? "Steam'e ulaşılamadı." : DescribeEnterFailure(response));
                return;
            }
            if (SteamMatchmaking.GetLobbyData(lobby, KeyGame) != GameTag)
            {
                SteamMatchmaking.LeaveLobby(lobby);
                callback?.Invoke(CSteamID.Nil, "Bu oda Car Party'ye ait değil.");
                return;
            }

            CurrentLobby = lobby;
            callback?.Invoke(SteamMatchmaking.GetLobbyOwner(lobby), null);
        }

        static string DescribeEnterFailure(EChatRoomEnterResponse response) => response switch
        {
            EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => "Oda artık mevcut değil.",
            EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => "Oda dolu.",
            EChatRoomEnterResponse.k_EChatRoomEnterResponseNotAllowed => "Odaya katılmaya izin verilmedi.",
            EChatRoomEnterResponse.k_EChatRoomEnterResponseBanned => "Bu odadan yasaklandın.",
            EChatRoomEnterResponse.k_EChatRoomEnterResponseLimited => "Sınırlı Steam hesapları odaya katılamaz.",
            _ => $"Odaya katılınamadı ({response}).",
        };

        public void LeaveLobby()
        {
            if (!InLobby) return;
            if (SteamBootstrap.IsReady) SteamMatchmaking.LeaveLobby(CurrentLobby);
            CurrentLobby = CSteamID.Nil;
        }

        // ---------- Room state ----------

        /// <summary>Host only: hides the room from the browser/joins while a match is running.</summary>
        public void SetInGame(bool inGame)
        {
            if (!InLobby || SteamMatchmaking.GetLobbyOwner(CurrentLobby) != SteamBootstrap.LocalSteamId) return;
            SteamMatchmaking.SetLobbyData(CurrentLobby, KeyState, inGame ? StatePlaying : StateLobby);
            SteamMatchmaking.SetLobbyJoinable(CurrentLobby, !inGame);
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
                onDone?.Invoke(CSteamID.Nil, "Steam çalışmıyor: " + SteamBootstrap.InitError);
                return false;
            }
            if (IsBusy)
            {
                onDone?.Invoke(CSteamID.Nil, "Başka bir işlem sürüyor.");
                return false;
            }
            return true;
        }
    }
}
