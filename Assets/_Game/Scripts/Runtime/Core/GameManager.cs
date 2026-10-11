using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Core
{
    public enum GameState { Lobby, Countdown, Playing, RoundEnd, MatchEnd }

    /// <summary>
    /// Server-authoritative match loop, replicated to clients:
    /// Lobby (room, free roam, ready up) -> (Countdown -> Playing -> RoundEnd)* -> MatchEnd -> Lobby.
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public const ulong NoPlayer = ulong.MaxValue;

        public static GameManager Instance { get; private set; }

        [SerializeField] GameMode gameMode;
        [SerializeField] Transform[] spawnPoints = Array.Empty<Transform>();
        [Tooltip("Optional: where cars wait and free-roam between matches. Empty = the arena spawns.")]
        [SerializeField] Transform[] lobbySpawnPoints = Array.Empty<Transform>();

        [Header("Rules")]
        [SerializeField, Min(1)] int pointsToWin = 3;
        [Tooltip("Set to 2+ for real matches; 1 lets a host test alone.")]
        [SerializeField, Min(1)] int minPlayersToStart = 1;
        [SerializeField] float lobbyRespawnHeight = -10f;

        [Header("Timing")]
        [SerializeField] float countdownDuration = 3f;
        [SerializeField] float roundEndDuration = 3.5f;
        [SerializeField] float matchEndDuration = 6f;

        readonly NetworkVariable<GameState> state = new(GameState.Lobby);
        readonly NetworkVariable<double> stateEndsAt = new();
        readonly NetworkVariable<double> roundEndsAt = new();
        readonly NetworkVariable<ulong> matchWinnerId = new(NoPlayer);
        NetworkList<ulong> roundWinnerIds;

        public GameState State => state.Value;
        public GameMode Mode => gameMode;
        public int PointsToWin => pointsToWin;
        public int MinPlayersToStart => minPlayersToStart;
        public IReadOnlyList<NetworkPlayer> Players => NetworkPlayer.All;

        public float StateTimeRemaining => RemainingUntil(stateEndsAt.Value);
        public float RoundTimeRemaining => RemainingUntil(roundEndsAt.Value);

        public bool AllPlayersReady => Players.Count > 0 && Players.All(p => p.IsReady);
        public bool CanStartMatch => State == GameState.Lobby && Players.Count >= minPlayersToStart && AllPlayersReady;

        public NetworkPlayer MatchWinner => FindPlayer(matchWinnerId.Value);
        public IEnumerable<NetworkPlayer> RoundWinners
        {
            get
            {
                foreach (ulong id in roundWinnerIds)
                {
                    var player = FindPlayer(id);
                    if (player) yield return player;
                }
            }
        }

        public event Action<GameState> StateChanged;

        void Awake()
        {
            Instance = this;
            roundWinnerIds = new NetworkList<ulong>();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            state.OnValueChanged += OnStateChanged;
            if (IsServer) NetworkPlayer.Despawned += OnPlayerDespawned;
        }

        public override void OnNetworkDespawn()
        {
            state.OnValueChanged -= OnStateChanged;
            NetworkPlayer.Despawned -= OnPlayerDespawned;
        }

        void OnStateChanged(GameState previous, GameState current)
        {
            if (IsServer && SessionManager.Instance) SessionManager.Instance.NotifyGameState(current);
            StateChanged?.Invoke(current);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;

            switch (State)
            {
                case GameState.Lobby:
                    RespawnFallenCars();
                    if (IsHost && StartKeyPressed()) RequestStartMatch();
                    break;

                case GameState.Countdown:
                    if (StateTimeRemaining <= 0f) BeginPlaying();
                    break;

                case GameState.Playing:
                    gameMode.Tick(Time.deltaTime);
                    if (gameMode.IsRoundOver) EndRound();
                    break;

                case GameState.RoundEnd:
                    if (StateTimeRemaining > 0f) break;
                    if (MatchWinner) SetState(GameState.MatchEnd, matchEndDuration);
                    else StartRound();
                    break;

                case GameState.MatchEnd:
                    if (StateTimeRemaining <= 0f) ReturnToLobby();
                    break;
            }
        }

        static bool StartKeyPressed()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        // ================= Public =================

        /// <summary>Host only: starts the match when everyone is ready.</summary>
        public void RequestStartMatch()
        {
            if (!IsServer || !CanStartMatch) return;
            foreach (var p in Players) p.SetScore(0);
            matchWinnerId.Value = NoPlayer;
            StartRound();
        }

        /// <summary>Where a player waits in the room (lobby spawns, falling back to the arena).</summary>
        public Pose GetSpawnPose(int slot) => PoseAt(lobbySpawnPoints.Length > 0 ? lobbySpawnPoints : spawnPoints, slot);

        /// <summary>Where a player starts each round.</summary>
        public Pose GetArenaSpawnPose(int slot) => PoseAt(spawnPoints, slot);

        static Pose PoseAt(Transform[] points, int slot)
        {
            if (points.Length == 0) return new Pose(Vector3.up * 2f, Quaternion.identity);
            var spawn = points[Mathf.Abs(slot) % points.Length];
            return new Pose(spawn.position, spawn.rotation);
        }

        /// <summary>Server: called by a NetworkPlayer when it spawns (joins the room).</summary>
        public void OnPlayerSpawned(NetworkPlayer player)
        {
            player.SetInWorld(true);
            player.SetReady(false);
            PlaceAtSpawn(player, arena: State != GameState.Lobby);
            player.SetInputEnabled(State == GameState.Lobby);
        }

        // ================= Match flow (server) =================

        void StartRound()
        {
            foreach (var p in Players)
            {
                p.SetInWorld(true);
                PlaceAtSpawn(p, arena: true);
                p.SetInputEnabled(false);
            }
            gameMode.BeginRound(Players.ToList());
            SetState(GameState.Countdown, countdownDuration);
        }

        void BeginPlaying()
        {
            SetInputEnabled(true);
            roundEndsAt.Value = ServerNow + gameMode.TimeRemaining;
            SetState(GameState.Playing, 0f);
        }

        void EndRound()
        {
            var winners = gameMode.EndRound();
            roundWinnerIds.Clear();
            foreach (var winner in winners)
            {
                winner.SetScore(winner.Score + 1);
                roundWinnerIds.Add(winner.OwnerClientId);
            }
            SetInputEnabled(false);

            // Score NetworkVariables were just written; compare with the new values.
            var standings = Players.Select(p => (player: p, score: p.Score)).ToList();
            int best = standings.Count > 0 ? standings.Max(s => s.score) : 0;
            var leaders = standings.Where(s => s.score == best).ToList();
            matchWinnerId.Value = best >= pointsToWin && leaders.Count == 1 ? leaders[0].player.OwnerClientId : NoPlayer;

            SetState(GameState.RoundEnd, roundEndDuration);
        }

        void ReturnToLobby()
        {
            matchWinnerId.Value = NoPlayer;
            roundWinnerIds.Clear();
            foreach (var p in Players)
            {
                p.SetScore(0);
                p.SetReady(false);
                p.SetInWorld(true);
                PlaceAtSpawn(p, arena: false);
            }
            SetInputEnabled(true);
            SetState(GameState.Lobby, 0f);
        }

        void OnPlayerDespawned(NetworkPlayer player)
        {
            if (!IsServer || State == GameState.Lobby) return;
            gameMode.OnPlayerLeft(player);
            // Fewer players than needed mid-match: abandon back to the room.
            if (Players.Count(p => p != player) < minPlayersToStart) ReturnToLobby();
        }

        void RespawnFallenCars()
        {
            foreach (var p in Players)
                if (p.transform.position.y < lobbyRespawnHeight && !p.TeleportPending)
                    PlaceAtSpawn(p, arena: false);
        }

        void PlaceAtSpawn(NetworkPlayer player, bool arena)
        {
            var pose = arena ? GetArenaSpawnPose(player.Slot) : GetSpawnPose(player.Slot);
            player.Teleport(pose.position, pose.rotation);
        }

        void SetInputEnabled(bool enabled)
        {
            foreach (var p in Players) p.SetInputEnabled(enabled);
        }

        void SetState(GameState newState, float duration)
        {
            stateEndsAt.Value = ServerNow + duration;
            state.Value = newState;
        }

        double ServerNow => NetworkManager.ServerTime.Time;

        float RemainingUntil(double time) =>
            IsSpawned ? Mathf.Max(0f, (float)(time - NetworkManager.ServerTime.Time)) : 0f;

        static NetworkPlayer FindPlayer(ulong clientId)
        {
            if (clientId == NoPlayer) return null;
            foreach (var p in NetworkPlayer.All)
                if (p.OwnerClientId == clientId) return p;
            return null;
        }
    }
}
