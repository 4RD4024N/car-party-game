using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Players;
using Steamworks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.Networking
{
    public enum SessionStatus { Offline, Connecting, InRoom }

    public enum SessionMode { Steam, LocalTest, Solo }

    /// <summary>Room lifecycle on top of NGO: create, browse, join (Steam or direct IP), approval, kick, leave; single player and bots. Lives on the NetworkRoot prefab</summary>
    [RequireComponent(typeof(NetworkManager))]
    public class SessionManager : MonoBehaviour
    {
        const int GameProtocol = 16, DemoProtocol = 1010;
        /// <summary>The network demo's build (one scene, Car Party/Network Demo).</summary>
        public const string DemoScene = "NetDemo";
        /// <summary>The demo's rooms and the game's never see or join each other: their scenes differ.</summary>
        public static int ProtocolVersion => demo ? DemoProtocol : GameProtocol;
        static bool demo;

        [SerializeField, Range(2, 8)] int maxPlayers = 8;
        [SerializeField] SteamNetworkingTransport steamTransport;
        [SerializeField] UnityTransport localTransport;
        [SerializeField] SteamLobbyService lobbies;
        [SerializeField] ushort localPort = 7790;
        [Tooltip("Steam rooms: the host's UDP port for direct links (forwarded on its router by UPnP); Steam's relay when that can't be.")]
        [SerializeField] ushort directPort = 7791;
        [Tooltip("Single player runs a closed local host on its own port.")]
        [SerializeField] ushort soloPort = 7795;
        [Tooltip("The main menu's ground (Scenes/Maps), there only while offline: loaded here outside a session, " +
                 "unloaded before one starts (a mode playing on it loads it through the session).")]
        [SerializeField] string offlineScene = "Map_Ground";

        public static SessionManager Instance { get; private set; }

        /// <summary>Why the last session ended (shown on the main menu after a scene reload).</summary>
        public static string LastError { get; set; }

        static bool commandLineHandled;

        // the room last joined as a client, kept over the scene reload after a lost connection so the menu can offer it for a while; cleared on leaving, a kick or a refusal
        static ulong rejoinLobby;
        static string rejoinAddress;
        static float rejoinUntil;
        const float RejoinSeconds = 600f;

        public static bool CanRejoin => (rejoinLobby != 0 || !string.IsNullOrEmpty(rejoinAddress)) && Time.realtimeSinceStartup < rejoinUntil;

        public void Rejoin()
        {
            if (!CanRejoin) return;
            ulong lobby = rejoinLobby;
            string address = rejoinAddress;
            if (lobby != 0) JoinRoom(lobby);
            else JoinLocal(address);
        }

        static void ForgetRejoin()
        {
            rejoinLobby = 0;
            rejoinAddress = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRejoin()
        {
            ForgetRejoin();
            rejoinUntil = 0f;
        }

        // a Steam room whose link broke is kept, not left: its owner (the old host, or whoever Steam handed it to when the
        // host left) opens it again and the rest connect to that one; a dropped player comes back the same way
        ulong carryLobby, carryHost;
        float carryNext, carryUntil;
        string carryError;
        bool joinedRoom;
        const float CarrySeconds = 45f, CarryRetry = 2.5f, CarryFirstTry = 1.5f;

        /// <summary>Reconnecting after a lost link: to the same host, or to the room's next owner if the host left.</summary>
        public bool Carrying => carryLobby != 0;

        readonly Dictionary<ulong, PendingPlayer> approvedPlayers = new();
        readonly List<(NetworkPlayer player, int slot)> bots = new();
        int pendingBots;
        NetworkManager network;
        // bumped on cancel so late Steam callbacks are ignored
        int attempt;
        ulong joiningLobby;
        string joiningAddress;
        bool leavingVoluntarily;
        // host: the router's forward of directPort while the room is open
        Upnp.Mapping directMapping;

        HybridTransport Hybrid => HybridTransport.Around(steamTransport);

        /// <summary>Dev overlay: how direct UDP links stand on this host.</summary>
        public string DirectStatus { get; private set; }

        public SessionStatus Status
        {
            get => status;
            private set
            {
                // chat goes when leaving a room or starting another
                if (value != status && value is SessionStatus.Offline or SessionStatus.Connecting) RoomChat.Clear();
                status = value;
            }
        }
        SessionStatus status = SessionStatus.Offline;
        public SessionMode Mode { get; private set; }
        public string StatusMessage { get; private set; }
        public int MaxPlayers => maxPlayers;
        public bool IsHost => network && network.IsHost;
        public bool SteamAvailable => SteamBootstrap.IsReady;
        public SteamLobbyService Lobbies => lobbies;

        public IReadOnlyList<RoomInfo> RoomList { get; private set; } = Array.Empty<RoomInfo>();
        public bool IsRefreshingRooms { get; private set; }

        public string RoomName => Mode switch
        {
            SessionMode.Steam => lobbies.CurrentRoom?.Name,
            SessionMode.Solo => Loc.T("net.room.solo"),
            _ => Loc.T("net.room.local"),
        };
        public string RoomCode => Mode switch
        {
            SessionMode.Steam => lobbies.CurrentRoom?.Code,
            SessionMode.Solo => string.Empty,
            _ => $"127.0.0.1:{localPort}",
        };

        public int BotCount => bots.Count;
        public bool CanAddBot => network && network.IsServer && GameManager.Instance && GameManager.Instance.State == GameState.Lobby
                                 && approvedPlayers.Count + bots.Count < maxPlayers;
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
            demo = SceneManager.GetActiveScene().name == DemoScene;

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
            // launched from a Steam invite: "+connect_lobby <id>"
            if (commandLineHandled) return;
            commandLineHandled = true;
            var lobby = SteamLobbyService.ParseConnectString(string.Join(" ", Environment.GetCommandLineArgs()));
            if (lobby != CSteamID.Nil) JoinRoom(lobby.m_SteamID);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Carrying) UpdateCarry();
            UpdateOfflineScene();
            // solo: bots come in once the host's own car is there
            if (pendingBots > 0 && network.IsServer && GameManager.Instance && GameManager.Instance.IsSpawned && NetworkPlayer.Local)
            {
                pendingBots--;
                AddBot();
            }
        }

        public void CreateRoom(string roomName, bool isPublic)
        {
            joinAsSpectator = false;
            if (!CanStartNewSession()) return;
            roomName = SteamLobbyService.PlainText(roomName, 32);
            if (roomName.Length == 0) roomName = SteamLobbyService.PlainText(Loc.T("net.room.default", ("player", LocalPlayerName)), 32);
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.creating"));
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
                var hybrid = Hybrid;
                hybrid.Token = NewToken();
                hybrid.DirectPort = directPort;
                lobbies.SetDirect(hybrid.Token, null);
                UseTransport(hybrid);
                StartNetwork(network.StartHost, Loc.T("net.error.hoststart"), lobbies.LeaveLobby, OpenDirect);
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

        /// <summary>The next join comes in as a spectator (no car in the rounds: watches and films, see Cameras.Studio).</summary>
        bool joinAsSpectator;

        public void JoinRoom(ulong lobbyId) => JoinRoom(lobbyId, false);

        public void JoinRoom(ulong lobbyId, bool spectate)
        {
            joinAsSpectator = spectate;
            if (!CanStartNewSession()) return;
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.joining"));
            Mode = SessionMode.Steam;
            int token = attempt;
            joiningLobby = lobbyId;
            joiningAddress = null;

            lobbies.JoinLobby(new CSteamID(lobbyId), (host, error) =>
            {
                if (token != attempt)
                {
                    lobbies.LeaveLobby();
                    return;
                }
                if (error != null)
                {
                    if (lobbyId == rejoinLobby) ForgetRejoin();
                    Fail(error);
                    return;
                }
                SetStatus(SessionStatus.Connecting, Loc.T("net.status.connecting"));
                ConnectTo(host, lobbies.LeaveLobby);
            });
        }

        void ConnectTo(CSteamID host, Action onFailure)
        {
            steamTransport.TargetSteamId = host.m_SteamID;
            var hybrid = Hybrid;
            // the host's direct UDP address if its router forwards one; else (or if it doesn't answer) Steam
            if (lobbies.TryGetDirect(host, out string roomToken, out string ip, out ushort port))
            {
                hybrid.Token = roomToken;
                hybrid.SetDirectTarget(ip, port);
            }
            else hybrid.SetDirectTarget(null, 0);
            UseTransport(hybrid);
            StartNetwork(network.StartClient, Loc.T("net.error.clientstart"), onFailure);
        }

        void StartCarry(string error)
        {
            float now = Time.realtimeSinceStartup;
            carryLobby = lobbies.CurrentLobby.m_SteamID;
            carryHost = steamTransport.TargetSteamId;
            carryError = error;
            // Steam needs a moment to hand the room on when its owner leaves
            carryNext = now + CarryFirstTry;
            carryUntil = now + CarrySeconds;
        }

        void StopCarry()
        {
            carryLobby = 0;
            carryError = null;
        }

        void UpdateCarry()
        {
            float now = Time.realtimeSinceStartup;
            if (network.IsListening || network.ShutdownInProgress || now < carryNext) return;
            if (!SteamBootstrap.IsReady || !lobbies.InLobby || lobbies.CurrentLobby.m_SteamID != carryLobby || now > carryUntil)
            {
                GiveUpCarry();
                return;
            }
            carryNext = now + CarryRetry;
            var owner = lobbies.Owner;
            if (owner == CSteamID.Nil) return;

            Status = SessionStatus.Offline;
            if (!CanStartNewSession())
            {
                Status = SessionStatus.Connecting;
                return;
            }
            Mode = SessionMode.Steam;
            SetStatus(SessionStatus.Connecting, Loc.T(owner.m_SteamID == carryHost ? "net.status.reconnect" : "net.status.carry"));
            if (owner == SteamBootstrap.LocalSteamId)
            {
                // this machine owns the room now: it hosts, the others come to it
                lobbies.TakeOver();
                var hybrid = Hybrid;
                hybrid.Token = NewToken();
                hybrid.DirectPort = directPort;
                lobbies.SetDirect(hybrid.Token, null);
                UseTransport(hybrid);
                StartNetwork(network.StartHost, Loc.T("net.error.hoststart"), null, OpenDirect);
                return;
            }
            joiningLobby = carryLobby;
            joiningAddress = null;
            ConnectTo(owner, null);
        }

        void GiveUpCarry()
        {
            string error = carryError;
            StopCarry();
            lobbies.LeaveLobby();
            LastError = string.IsNullOrEmpty(error) ? Loc.T("net.error.lost.room") : error;
            SetStatus(SessionStatus.Offline, null);
        }

        public void JoinByCode(string code, bool spectate = false)
        {
            code = SteamLobbyService.NormalizeCode(code);
            if (code.Length != SteamLobbyService.CodeLength)
            {
                Fail(Loc.T("net.error.codelength", ("a", SteamLobbyService.CodeLength)));
                return;
            }
            if (!CanStartNewSession()) return;
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.finding", ("code", code)));
            int token = attempt;
            lobbies.FindRoomByCode(code, ProtocolVersion, room =>
            {
                if (token != attempt) return;
                Status = SessionStatus.Offline;
                if (room == null) Fail(Loc.T("net.error.nocode"));
                else if (room.IsFull) Fail(Loc.T("net.reject.full"));
                // a match on: spectators come in to watch, players wait for the room
                else if (room.InGame && !spectate) Fail(Loc.T("net.error.ingame"));
                else JoinRoom(room.LobbyId, spectate);
            });
        }

        /// <summary>Practice: a closed local host, alone, in any mode.</summary>
        public bool IsPractice => Mode == SessionMode.Solo;

        /// <summary>Practice (<see cref="IsPractice"/>): a closed local host; bots only when asked for.</summary>
        public void StartSolo(int botCount = 0)
        {
            joinAsSpectator = false;
            if (!CanStartNewSession()) return;
            Mode = SessionMode.Solo;
            localTransport.SetConnectionData("127.0.0.1", soloPort, "127.0.0.1");
            UseTransport(localTransport);
            pendingBots = Mathf.Clamp(botCount, 0, maxPlayers - 1);
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.solo"));
            StartNetwork(network.StartHost, Loc.T("net.error.port", ("a", soloPort.ToString())));
        }

        public void AddBot()
        {
            if (!CanAddBot) return;
            int slot = FreeSlot();
            var prefab = network.NetworkConfig.PlayerPrefab;
            var pose = GameManager.Instance.GetSpawnPose(slot);
            var go = Instantiate(prefab, pose.position, pose.rotation);
            var player = go.GetComponent<NetworkPlayer>();
            int number = 1;
            while (bots.Any(b => b.player && b.player.DisplayName == $"Bot {number}")) number++;
            string name = $"Bot {number}";
            player.PrepareBot(new NetworkPlayer.BotSetup
            {
                Slot = slot, Name = name, Model = UnityEngine.Random.Range(0, 8), Color = Players.PlayerProfile.AutoColor,
            });
            bots.Add((player, slot));
            go.GetComponent<NetworkObject>().Spawn(destroyWithScene: true);
        }

        /// <summary>Host, in the room: removes a bot (the given one, or the last added).</summary>
        public void RemoveBot(NetworkPlayer bot = null)
        {
            if (!network.IsServer || bots.Count == 0) return;
            if (GameManager.Instance && GameManager.Instance.State != GameState.Lobby) return;
            int index = bot ? bots.FindIndex(b => b.player == bot) : bots.Count - 1;
            if (index < 0) return;
            var removed = bots[index].player;
            bots.RemoveAt(index);
            if (removed && removed.IsSpawned) removed.NetworkObject.Despawn(destroy: true);
        }

        int FreeSlot() => Enumerable.Range(0, maxPlayers)
            .First(s => approvedPlayers.Values.All(p => p.Slot != s) && bots.All(b => b.slot != s));

        /// <summary>Direct-IP host without Steam (Multiplayer Play Mode / two builds on one PC).</summary>
        public void HostLocal()
        {
            joinAsSpectator = false;
            if (!CanStartNewSession()) return;
            Mode = SessionMode.LocalTest;
            localTransport.SetConnectionData("127.0.0.1", localPort, "0.0.0.0");
            UseTransport(localTransport);
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.localhost"));
            StartNetwork(network.StartHost, Loc.T("net.error.port", ("a", localPort.ToString())));
        }

        public void JoinLocal(string address, bool spectate = false)
        {
            joinAsSpectator = spectate;
            if (!CanStartNewSession()) return;
            Mode = SessionMode.LocalTest;
            joiningLobby = 0;
            joiningAddress = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            localTransport.SetConnectionData(joiningAddress, localPort);
            UseTransport(localTransport);
            SetStatus(SessionStatus.Connecting, Loc.T("net.status.localjoin"));
            StartNetwork(network.StartClient, Loc.T("net.error.clientstart"));
        }

        // offline, the ground under the main menu is there; a session takes it away first (StartNetwork), leaving reloads the scene and it returns here
        void UpdateOfflineScene()
        {
            if (string.IsNullOrEmpty(offlineScene) || Status != SessionStatus.Offline || Carrying || network.IsListening || network.ShutdownInProgress) return;
            if (Time.frameCount - offlineSceneAsked < 3) return;
            if (SceneManager.GetSceneByName(offlineScene).IsValid() || !Application.CanStreamedLevelBeLoaded(offlineScene)) return;
            // at once (next frame), not async: the menu's car stands on it
            SceneManager.LoadScene(offlineScene, LoadSceneMode.Additive);
            offlineSceneAsked = Time.frameCount;
        }

        int offlineSceneAsked = -10;

        /// <summary>Starts the session once the main menu's ground has gone (NGO would hand it to everyone joining; modes load their own). Not started if left meanwhile.</summary>
        void StartNetwork(Func<bool> start, string failure, Action onFailure = null, Action onStarted = null)
        {
            int token = attempt;
            StartCoroutine(StartWhenGroundGone());

            IEnumerator StartWhenGroundGone()
            {
                var ground = string.IsNullOrEmpty(offlineScene) ? default : SceneManager.GetSceneByName(offlineScene);
                if (ground.IsValid() && ground.isLoaded)
                {
                    var unload = SceneManager.UnloadSceneAsync(ground);
                    while (unload != null && !unload.isDone) yield return null;
                }
                if (token != attempt) yield break;
                if (start())
                {
                    onStarted?.Invoke();
                    yield break;
                }
                onFailure?.Invoke();
                Fail(failure);
            }
        }

        /// <summary>Leaves the room (as host this closes it for everyone).</summary>
        public void LeaveRoom()
        {
            attempt++;
            ForgetRejoin();
            StopCarry();
            if (network.IsListening || network.ShutdownInProgress)
            {
                leavingVoluntarily = true;
                network.Shutdown();
                // OnSessionStopped finishes the cleanup
                return;
            }
            lobbies.LeaveLobby();
            SetStatus(SessionStatus.Offline, null);
        }

        public void Kick(ulong clientId)
        {
            if (!network.IsServer || clientId == NetworkManager.ServerClientId) return;
            // a key: the player reads it in their own language
            network.DisconnectClient(clientId, "net.kicked");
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
                carModel = Players.Progression.OpenModel(Players.Progression.FindLibrary(), Players.PlayerProfile.CarModel),
                colorIndex = Players.Progression.OpenPaint(Players.PlayerProfile.ColorIndex),
                paintFinish = Players.Progression.OpenFinish(Players.PlayerProfile.Finish),
                rimColor = Players.PlayerProfile.RimColor,
                hat = Players.PlayerProfile.Hat,
                pearlColor = Players.PlayerProfile.PearlColor,
                horn = Players.PlayerProfile.Horn,
                plate = Players.PlayerProfile.Plate,
                kit = Players.PlayerProfile.Kit.Packed,
                parts = Players.PlayerProfile.PartsOf(Players.Progression.OpenModel(Players.Progression.FindLibrary(), Players.PlayerProfile.CarModel)).Text,
                spectator = joinAsSpectator,
            }.ToBytes();
            return true;
        }

        // editor and dev builds: local links go through LagTransport so the F4/F5 simulator (NetSim) works on them too
        void UseTransport(NetworkTransport transport) => network.NetworkConfig.NetworkTransport =
            Debug.isDebugBuild && transport is UnityTransport ? LagTransport.Around(transport) : transport;

        static string NewToken()
        {
            var bytes = new byte[16];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", string.Empty);
        }

        // host of a Steam room: asks the router to forward the UDP port, then tells the room where to find it
        async void OpenDirect()
        {
            var hybrid = Hybrid;
            if (!hybrid.DirectListening)
            {
                DirectStatus = $"off (UDP {directPort} could not be opened)";
                return;
            }
            DirectStatus = "asking the router (UPnP)...";
            int token = attempt;
            var mapping = await Upnp.Map(directPort);
            if (token != attempt || !network.IsListening || !hybrid.DirectListening)
            {
                _ = Upnp.Unmap(mapping);
                return;
            }
            if (mapping == null)
            {
                DirectStatus = "relay only: " + Upnp.LastProblem;
                return;
            }
            directMapping = mapping;
            lobbies.SetDirect(hybrid.Token, $"{mapping.ExternalIp}:{mapping.ExternalPort}");
            DirectStatus = $"open: outside UDP {mapping.ExternalPort} -> {directPort}";
        }

        void CloseDirect()
        {
            DirectStatus = null;
            if (directMapping == null) return;
            _ = Upnp.Unmap(directMapping);
            directMapping = null;
        }

        void OnApplicationQuit()
        {
            if (directMapping == null) return;
            // off Unity's thread so the wait can't block its own continuation
            var mapping = directMapping;
            directMapping = null;
            System.Threading.Tasks.Task.Run(() => Upnp.Unmap(mapping)).Wait(1000);
        }

        void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var payload = ConnectionPayload.FromBytes(request.Payload);
            bool isHostItself = request.ClientNetworkId == NetworkManager.ServerClientId;
            string rejection = null;

            if (payload == null)
                rejection = "net.reject.payload";
            else if (payload.protocolVersion != ProtocolVersion)
                rejection = "net.reject.version";
            else if (!isHostItself && Mode == SessionMode.Solo)
                rejection = "net.reject.solo";
            // mid-match a player still gets in (watching until the next round), but a bot in a round is not taken out to make room
            else if (!isHostItself && approvedPlayers.Count + bots.Count >= maxPlayers && (bots.Count == 0 || GameManager.Instance?.State != GameState.Lobby))
                rejection = GameManager.Instance && GameManager.Instance.State != GameState.Lobby
                    ? "net.reject.fullmatch" : "net.reject.full";

            if (rejection != null)
            {
                response.Approved = false;
                response.Reason = rejection;
                return;
            }

            // a bot makes way for the real player
            if (!isHostItself && approvedPlayers.Count + bots.Count >= maxPlayers) RemoveBot();
            int slot = FreeSlot();
            approvedPlayers[request.ClientNetworkId] = new PendingPlayer { Payload = payload, Slot = slot };

            var spawn = GameManager.Instance ? GameManager.Instance.GetSpawnPose(slot) : new Pose(Vector3.up, Quaternion.identity);
            response.Approved = true;
            response.CreatePlayerObject = true;
            response.Position = spawn.position;
            response.Rotation = spawn.rotation;
        }

        void OnClientConnected(ulong clientId)
        {
            if (clientId != network.LocalClientId) return;
            joinedRoom = true;
            StopCarry();
            SetStatus(SessionStatus.InRoom, null);
            // as a client, remember the room in case the connection drops
            if (!network.IsServer)
            {
                rejoinLobby = joiningLobby;
                rejoinAddress = joiningAddress;
                rejoinUntil = float.MaxValue;
            }
            else ForgetRejoin();
        }

        void OnClientDisconnected(ulong clientId)
        {
            if (network.IsServer)
            {
                approvedPlayers.Remove(clientId);
                if (clientId != network.LocalClientId) return;
            }

            // our own connection ended (rejected, kicked, host left or timed out)
            if (leavingVoluntarily) return;
            string reason = network.DisconnectReason;
            // reasons we send (approval, kick) are table keys; NGO's own start with '['
            bool refused = !string.IsNullOrEmpty(reason) && !reason.StartsWith("[");
            if (Carrying)
            {
                // a try that did not get in: the next one follows, unless the room turned us away
                if (!refused) return;
                StopCarry();
            }
            // lost in the room (no reason): can be rejoined for a while; kicked or refused: not
            bool lost = Status == SessionStatus.InRoom && !refused;
            if (lost && (rejoinLobby != 0 || !string.IsNullOrEmpty(rejoinAddress))) rejoinUntil = Time.realtimeSinceStartup + RejoinSeconds;
            else ForgetRejoin();
            // reasons we send (approval, kick) are table keys read in this player's language; NGO's own start with '['
            if (string.IsNullOrEmpty(reason) || reason.StartsWith("["))
                reason = Loc.T(Status == SessionStatus.InRoom ? "net.error.lost.room" : "net.error.noconnect");
            else if (reason.StartsWith("net.") && Loc.Has(reason)) reason = Loc.T(reason);
            // the host writes it: plain text, short
            reason = SteamLobbyService.PlainText(reason, 120);
            LastError ??= reason.Length > 0 ? reason : Loc.T("net.error.lost");
            if (lost && Mode == SessionMode.Steam && SteamBootstrap.IsReady && lobbies.InLobby) StartCarry(LastError);
        }

        void OnSessionStopped(bool wasHost)
        {
            leavingVoluntarily = false;
            CloseDirect();
            if (!Carrying) lobbies.LeaveLobby();
            approvedPlayers.Clear();
            bots.Clear();
            pendingBots = 0;
            bool joined = joinedRoom;
            joinedRoom = false;
            if (Carrying) SetStatus(SessionStatus.Connecting, Loc.T("net.status.reconnect"));
            else SetStatus(SessionStatus.Offline, null);
            // reload so in-scene network objects and the arena start fresh (a reconnect try that never got in left nothing behind)
            if (joined || !Carrying) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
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
