using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Networking
{
    public enum SessionStatus { Offline, Connecting, InRoom }

    public enum SessionMode { Steam, LocalTest }

    /// <summary>
    /// Owns the room lifecycle on top of Netcode for GameObjects:
    /// create / browse / join (Steam lobby + P2P transport, or direct IP for local testing),
    /// connection approval (capacity, version, match in progress), kicking and leaving.
    /// Lives on the persistent NetworkRoot prefab together with NetworkManager.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class SessionManager : MonoBehaviour
    {
        public const int ProtocolVersion = 1;

        [SerializeField, Range(2, 8)] int maxPlayers = 4;
        [SerializeField] SteamNetworkingTransport steamTransport;
        [SerializeField] UnityTransport localTransport;
        [SerializeField] SteamLobbyService lobbies;
        [SerializeField] ushort localPort = 7790;

        public static SessionManager Instance { get; private set; }

        /// <summary>Why the last session ended (shown on the main menu after a scene reload).</summary>
        public static string LastError { get; set; }

        static bool commandLineHandled;

        readonly Dictionary<ulong, PendingPlayer> approvedPlayers = new();
        NetworkManager network;
        int attempt; // bumped on cancel so late Steam callbacks are ignored
        bool leavingVoluntarily;

        public SessionStatus Status { get; private set; } = SessionStatus.Offline;
        public SessionMode Mode { get; private set; }
        public string StatusMessage { get; private set; }
        public int MaxPlayers => maxPlayers;
        public bool IsHost => network && network.IsHost;
        public bool SteamAvailable => SteamBootstrap.IsReady;
        public SteamLobbyService Lobbies => lobbies;

        public IReadOnlyList<RoomInfo> RoomList { get; private set; } = Array.Empty<RoomInfo>();
        public bool IsRefreshingRooms { get; private set; }

        public string RoomName => Mode == SessionMode.Steam ? lobbies.CurrentRoom?.Name : "Yerel Test Odası";
        public string RoomCode => Mode == SessionMode.Steam ? lobbies.CurrentRoom?.Code : $"127.0.0.1:{localPort}";
        public bool RoomIsPublic => Mode == SessionMode.Steam && (lobbies.CurrentRoom?.IsPublic ?? false);

        public event Action StatusChanged;

        public class PendingPlayer
        {
            public ConnectionPayload Payload;
            public int Slot;
        }

        void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            network = GetComponent<NetworkManager>();
            network.NetworkConfig.ConnectionApproval = true;
            network.ConnectionApprovalCallback = ApproveConnection;
            network.OnClientConnectedCallback += OnClientConnected;
            network.OnClientDisconnectCallback += OnClientDisconnected;
            network.OnClientStopped += OnSessionStopped;
            lobbies.JoinRequested += lobby => JoinRoom(lobby.m_SteamID);
        }

        void Start()
        {
            // Launched from a Steam invite while the game was closed: "+connect_lobby <id>".
            if (commandLineHandled) return;
            commandLineHandled = true;
            var lobby = SteamLobbyService.ParseConnectString(string.Join(" ", Environment.GetCommandLineArgs()));
            if (lobby != CSteamID.Nil) JoinRoom(lobby.m_SteamID);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================= Public API (used by the menu UI) =================

        public void CreateRoom(string roomName, bool isPublic)
        {
            if (!CanStartNewSession()) return;
            roomName = string.IsNullOrWhiteSpace(roomName) ? $"{LocalPlayerName}'in odası" : roomName.Trim();
            SetStatus(SessionStatus.Connecting, "Oda oluşturuluyor...");
            Mode = SessionMode.Steam;
            int token = attempt;

            lobbies.CreateLobby(roomName, isPublic, maxPlayers, ProtocolVersion, (lobby, error) =>
            {
                if (token != attempt)
                {
                    lobbies.LeaveLobby();
                    return;
                }
                if (error != null)
                {
                    Fail(error);
                    return;
                }
                UseTransport(steamTransport);
                if (!network.StartHost())
                {
                    lobbies.LeaveLobby();
                    Fail("Sunucu başlatılamadı.");
                }
            });
        }

        public void RefreshRoomList()
        {
            if (IsRefreshingRooms || !SteamAvailable) return;
            IsRefreshingRooms = true;
            lobbies.RequestRoomList(ProtocolVersion, rooms =>
            {
                IsRefreshingRooms = false;
                RoomList = rooms;
                StatusChanged?.Invoke();
            });
        }

        public void JoinRoom(ulong lobbyId)
        {
            if (!CanStartNewSession()) return;
            SetStatus(SessionStatus.Connecting, "Odaya katılınıyor...");
            Mode = SessionMode.Steam;
            int token = attempt;

            lobbies.JoinLobby(new CSteamID(lobbyId), (host, error) =>
            {
                if (token != attempt)
                {
                    lobbies.LeaveLobby();
                    return;
                }
                if (error != null)
                {
                    Fail(error);
                    return;
                }
                SetStatus(SessionStatus.Connecting, "Host'a bağlanılıyor...");
                steamTransport.TargetSteamId = host.m_SteamID;
                UseTransport(steamTransport);
                if (!network.StartClient())
                {
                    lobbies.LeaveLobby();
                    Fail("Bağlantı başlatılamadı.");
                }
            });
        }

        public void JoinByCode(string code)
        {
            code = SteamLobbyService.NormalizeCode(code);
            if (code.Length != SteamLobbyService.CodeLength)
            {
                Fail($"Oda kodu {SteamLobbyService.CodeLength} karakter olmalı.");
                return;
            }
            if (!CanStartNewSession()) return;
            SetStatus(SessionStatus.Connecting, $"'{code}' kodlu oda aranıyor...");
            int token = attempt;
            lobbies.FindRoomByCode(code, ProtocolVersion, room =>
            {
                if (token != attempt) return;
                Status = SessionStatus.Offline;
                if (room == null) Fail("Bu koda sahip oda bulunamadı.");
                else if (room.IsFull) Fail("Oda dolu.");
                else if (room.InGame) Fail("Bu odada maç devam ediyor, biraz sonra tekrar dene.");
                else JoinRoom(room.LobbyId);
            });
        }

        /// <summary>Direct-IP host without Steam (Multiplayer Play Mode / two builds on one PC).</summary>
        public void HostLocal()
        {
            if (!CanStartNewSession()) return;
            Mode = SessionMode.LocalTest;
            localTransport.SetConnectionData("127.0.0.1", localPort, "0.0.0.0");
            UseTransport(localTransport);
            SetStatus(SessionStatus.Connecting, "Yerel oda açılıyor...");
            if (!network.StartHost()) Fail($"Yerel sunucu başlatılamadı (port {localPort} kullanımda olabilir).");
        }

        public void JoinLocal(string address)
        {
            if (!CanStartNewSession()) return;
            Mode = SessionMode.LocalTest;
            localTransport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim(), localPort);
            UseTransport(localTransport);
            SetStatus(SessionStatus.Connecting, "Yerel odaya bağlanılıyor...");
            if (!network.StartClient()) Fail("Bağlantı başlatılamadı.");
        }

        /// <summary>Leaves the room (as host this closes it for everyone).</summary>
        public void LeaveRoom()
        {
            attempt++;
            if (network.IsListening || network.ShutdownInProgress)
            {
                leavingVoluntarily = true;
                network.Shutdown();
                return; // OnSessionStopped finishes the cleanup.
            }
            lobbies.LeaveLobby();
            SetStatus(SessionStatus.Offline, null);
        }

        public void Kick(ulong clientId)
        {
            if (!network.IsServer || clientId == NetworkManager.ServerClientId) return;
            network.DisconnectClient(clientId, "Host seni odadan çıkardı.");
        }

        public void InviteFriends()
        {
            if (Mode == SessionMode.Steam) lobbies.OpenInviteOverlay();
        }

        /// <summary>Host only: keeps the Steam lobby's joinable flag in sync with the match.</summary>
        public void NotifyGameState(GameState state)
        {
            if (Mode == SessionMode.Steam && IsHost) lobbies.SetInGame(state != GameState.Lobby);
        }

        /// <summary>Server only: payload and slot of an approved client.</summary>
        public PendingPlayer GetApprovedPlayer(ulong clientId) => approvedPlayers.GetValueOrDefault(clientId);

        public static string LocalPlayerName =>
            SteamBootstrap.LocalName ?? $"Oyuncu-{(SystemInfo.deviceUniqueIdentifier.GetHashCode() & 0xFFFF):X4}";

        // ================= Connection flow =================

        bool CanStartNewSession()
        {
            if (Status != SessionStatus.Offline || network.IsListening || network.ShutdownInProgress) return false;
            LastError = null;
            approvedPlayers.Clear();
            network.NetworkConfig.ConnectionData = new ConnectionPayload
            {
                protocolVersion = ProtocolVersion,
                playerName = LocalPlayerName,
                steamId = SteamBootstrap.LocalSteamId.m_SteamID,
                carModel = Players.PlayerProfile.CarModel,
                colorIndex = Players.PlayerProfile.ColorIndex,
            }.ToBytes();
            return true;
        }

        void UseTransport(NetworkTransport transport) => network.NetworkConfig.NetworkTransport = transport;

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var payload = ConnectionPayload.FromBytes(request.Payload);
            bool isHostItself = request.ClientNetworkId == NetworkManager.ServerClientId;
            string rejection = null;

            if (payload == null)
                rejection = "Geçersiz bağlantı verisi.";
            else if (payload.protocolVersion != ProtocolVersion)
                rejection = "Oyun sürümün host ile uyuşmuyor. Oyunu güncelle.";
            else if (!isHostItself && approvedPlayers.Count >= maxPlayers)
                rejection = "Oda dolu.";
            else if (!isHostItself && GameManager.Instance && GameManager.Instance.State != GameState.Lobby)
                rejection = "Maç devam ediyor, tur bitince tekrar dene.";

            if (rejection != null)
            {
                response.Approved = false;
                response.Reason = rejection;
                return;
            }

            int slot = Enumerable.Range(0, maxPlayers).First(s => approvedPlayers.Values.All(p => p.Slot != s));
            approvedPlayers[request.ClientNetworkId] = new PendingPlayer { Payload = payload, Slot = slot };

            var spawn = GameManager.Instance ? GameManager.Instance.GetSpawnPose(slot) : new Pose(Vector3.up, Quaternion.identity);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = spawn.position;
            response.Rotation = spawn.rotation;
        }

        void OnClientConnected(ulong clientId)
        {
            if (clientId == network.LocalClientId) SetStatus(SessionStatus.InRoom, null);
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (network.IsServer)
            {
                approvedPlayers.Remove(clientId);
                if (clientId != network.LocalClientId) return;
            }

            // Our own connection ended (rejected, kicked, host left or timed out).
            if (leavingVoluntarily) return;
            string reason = network.DisconnectReason;
            // Reasons we send (approval / kick) are player-facing; NGO's internal ones start with '['.
            if (string.IsNullOrEmpty(reason) || reason.StartsWith("["))
                reason = Status == SessionStatus.InRoom ? "Host ile bağlantı koptu (oda kapanmış olabilir)." : "Host'a bağlanılamadı.";
            LastError ??= reason;
        }

        void OnSessionStopped(bool wasHost)
        {
            leavingVoluntarily = false;
            lobbies.LeaveLobby();
            approvedPlayers.Clear();
            SetStatus(SessionStatus.Offline, null);
            // Reload so in-scene network objects and the arena start fresh.
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void Fail(string error)
        {
            LastError = error;
            SetStatus(SessionStatus.Offline, null);
        }

        void SetStatus(SessionStatus status, string message)
        {
            Status = status;
            StatusMessage = message;
            StatusChanged?.Invoke();
        }
    }
}
