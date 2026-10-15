using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Core
{
    public enum GameState { Lobby, Countdown, Playing, RoundEnd, MatchEnd }

    /// <summary>
    /// Server-authoritative match loop, replicated to clients:
    /// Lobby (room, free roam, ready up, host picks a mode) -> (Countdown -> Playing -> RoundEnd)* -> MatchEnd -> Lobby.
    /// Each round is played in one of the scene's <see cref="GameMode"/>s: the host's choice, or a random one
    /// per round ("Karışık").
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public const ulong NoPlayer = ulong.MaxValue;
        public const int RandomMode = -1;

        public static GameManager Instance { get; private set; }

        [SerializeField] GameMode[] modes = Array.Empty<GameMode>();
        [Tooltip("Where cars wait and free-roam between matches. Empty = the first mode's spawns.")]
        [SerializeField] Transform[] lobbySpawnPoints = Array.Empty<Transform>();

        [Header("Rules")]
        [SerializeField, Min(1)] int pointsToWin = 3;
        [Tooltip("Set to 2+ for real matches; 1 lets a host test alone.")]
        [SerializeField, Min(1)] int minPlayersToStart = 1;
        [SerializeField] float lobbyRespawnHeight = -10f;

        [Header("Timing")]
        [SerializeField] float countdownDuration = 3f;
        [SerializeField] float roundEndDuration = 3.5f;
        [SerializeField] float matchEndDuration = 8f;

        readonly NetworkVariable<GameState> state = new(GameState.Lobby);
        readonly NetworkVariable<double> stateEndsAt = new();
        readonly NetworkVariable<double> roundEndsAt = new();
        readonly NetworkVariable<ulong> matchWinnerId = new(NoPlayer);
        readonly NetworkVariable<int> modeChoice = new(0);
        readonly NetworkVariable<int> currentMode = new(0);
        readonly NetworkVariable<FixedString128Bytes> modeStatus = new();
        NetworkList<ulong> roundWinnerIds;
        float statusRefreshTimer;

        public GameState State => state.Value;
        public IReadOnlyList<GameMode> Modes => modes;
        public GameMode Mode => modes.Length > 0 ? modes[Mathf.Clamp(currentMode.Value, 0, modes.Length - 1)] : null;
        /// <summary>The host's pick: an index into <see cref="Modes"/>, or <see cref="RandomMode"/>.</summary>
        public int ModeChoice => modeChoice.Value;
        /// <summary>Live round info from the host's mode (leader, timer, score...).</summary>
        public string ModeStatus => modeStatus.Value.ToString();
        public int PointsToWin => pointsToWin;
        public int MinPlayersToStart => minPlayersToStart;
        public IReadOnlyList<NetworkPlayer> Players => NetworkPlayer.All;

        public float StateTimeRemaining => RemainingUntil(stateEndsAt.Value);
        public float RoundTimeRemaining => RemainingUntil(roundEndsAt.Value);

        /// <summary>Everyone but the bots has readied up (in single player nobody needs to).</summary>
        public bool AllPlayersReady => Players.Count > 0 &&
            (SessionManager.Instance && SessionManager.Instance.Mode == SessionMode.Solo || Players.All(p => p.IsReady || p.IsBot));
        public bool CanStartMatch => State == GameState.Lobby && Players.Count >= minPlayersToStart && AllPlayersReady && modes.Length > 0;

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
                    RefreshStatus();
                    if (StateTimeRemaining <= 0f) BeginPlaying();
                    break;

                case GameState.Playing:
                    Mode.Tick(Time.deltaTime);
                    RefreshStatus();
                    if (Mode.IsRoundOver) EndRound();
                    break;

                case GameState.RoundEnd:
                    if (StateTimeRemaining > 0f) break;
                    // By id, not by the player: a winner who left during the round's end still won the match.
                    if (matchWinnerId.Value != NoPlayer) SetState(GameState.MatchEnd, matchEndDuration);
                    else StartRound();
                    break;

                case GameState.MatchEnd:
                    if (StateTimeRemaining <= 0f) ReturnToLobby();
                    break;
            }
        }

        static bool StartKeyPressed()
        {
            if (CarParty.Cars.CarInput.Blocked) return false; // typing in the chat, or a menu has the keys
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        void RefreshStatus(bool force = false)
        {
            statusRefreshTimer -= Time.deltaTime;
            if (statusRefreshTimer > 0f && !force) return;
            statusRefreshTimer = 0.1f;
            string status = Mode.Status ?? string.Empty;
            if (status.Length > 100) status = status.Substring(0, 100);
            var value = new FixedString128Bytes(status);
            if (!value.Equals(modeStatus.Value)) modeStatus.Value = value;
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

        /// <summary>Host only, in the room: the mode for the next match (<see cref="RandomMode"/> = a random one each round).</summary>
        public void SelectMode(int index)
        {
            if (!IsServer || State != GameState.Lobby) return;
            if (index != RandomMode && (index < 0 || index >= modes.Length)) return;
            modeChoice.Value = index;
        }

        /// <summary>Server: horn and a jolt for everyone (goals and other big moments).</summary>
        public void Celebrate(Vector3 position)
        {
            if (IsServer) CelebrateRpc(position);
        }

[Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void CelebrateRpc(Vector3 position)
        {
            Audio.SoundBank.Play2D(Audio.SoundBank.Horn, 0.8f);
            var local = NetworkPlayer.Local;
            if (local && Vector3.Distance(local.transform.position, position) < 40f) Cameras.CameraShake.Add(0.4f);
        }

        /// <summary>Where a player waits in the room.</summary>
        public Pose GetSpawnPose(int slot)
        {
            if (lobbySpawnPoints.Length > 0)
            {
                var spawn = lobbySpawnPoints[Mathf.Abs(slot) % lobbySpawnPoints.Length];
                return new Pose(spawn.position, spawn.rotation);
            }
            return modes.Length > 0 ? modes[0].GetSpawnPose(slot) : new Pose(Vector3.up * 2f, Quaternion.identity);
        }

        /// <summary>Where a player starts a round of the current mode.</summary>
        public Pose GetArenaSpawnPose(int slot) => Mode ? Mode.GetSpawnPose(slot) : GetSpawnPose(slot);

        /// <summary>Server: called by a NetworkPlayer when it spawns (joins the room).</summary>
        public void OnPlayerSpawned(NetworkPlayer player)
        {
            player.SetInWorld(true);
            player.SetReady(false);
            PlaceAtSpawn(player, arena: State != GameState.Lobby);
            player.SetInputEnabled(State == GameState.Lobby);
        }

        /// <summary>Server: the player pressed the reset key.</summary>
        public void OnRespawnRequested(NetworkPlayer player)
        {
            if (State == GameState.Lobby) PlaceAtSpawn(player, arena: false);
            else if (State == GameState.Playing) Mode.OnRespawnRequested(player);
        }

        // ================= Match flow (server) =================

        void StartRound()
        {
            currentMode.Value = PickMode();
            Mode.PrepareRound();
            foreach (var p in Players)
            {
                p.SetInWorld(true);
                p.SetBadge(string.Empty);
                p.SetModeValue(0);
                p.SetTeamColor();
                p.SetModelOverride();
                p.SetHandlingBoost(false);
                PlaceAtSpawn(p, arena: true);
                p.SetInputEnabled(false);
            }
            Mode.BeginRound(Players.ToList());
            RefreshStatus(force: true);
            SetState(GameState.Countdown, countdownDuration);
        }

        int PickMode()
        {
            if (modeChoice.Value != RandomMode) return Mathf.Clamp(modeChoice.Value, 0, modes.Length - 1);
            if (modes.Length < 2) return 0;
            // Random, but never the same mode twice in a row.
            int pick = UnityEngine.Random.Range(0, modes.Length - 1);
            return pick >= currentMode.Value ? pick + 1 : pick;
        }

        void BeginPlaying()
        {
            SetInputEnabled(true);
            roundEndsAt.Value = ServerNow + Mode.TimeRemaining;
            SetState(GameState.Playing, 0f);
            Mode.OnPlayingStarted();
        }

        void EndRound()
        {
            var winners = Mode.EndRound();
            RefreshStatus(force: true);
            roundWinnerIds.Clear();
            foreach (var winner in winners)
            {
                winner.SetScore(winner.Score + 1);
                roundWinnerIds.Add(winner.NetworkObjectId);
            }
            SetInputEnabled(false);

            // Score NetworkVariables were just written; compare with the new values.
            var standings = Players.Select(p => (player: p, score: p.Score)).ToList();
            int best = standings.Count > 0 ? standings.Max(s => s.score) : 0;
            var leaders = standings.Where(s => s.score == best).ToList();
            matchWinnerId.Value = best >= pointsToWin && leaders.Count == 1 ? leaders[0].player.NetworkObjectId : NoPlayer;

            SetState(GameState.RoundEnd, roundEndDuration);
        }

        void ReturnToLobby()
        {
            // Abandoned mid-round: let the mode clear what it put in the world (pickups, mines, the ball...).
            if (State == GameState.Countdown || State == GameState.Playing) Mode.EndRound();
            matchWinnerId.Value = NoPlayer;
            roundWinnerIds.Clear();
            modeStatus.Value = default;
            foreach (var p in Players)
            {
                p.SetScore(0);
                p.SetReady(false);
                p.SetInWorld(true);
                p.SetBadge(string.Empty);
                p.SetModeValue(0);
                p.SetTeamColor();
                p.SetModelOverride();
                p.SetHandlingBoost(false);
                PlaceAtSpawn(p, arena: false);
            }
            SetInputEnabled(true);
            SetState(GameState.Lobby, 0f);
        }

        void OnPlayerDespawned(NetworkPlayer player)
        {
            if (!IsServer || State == GameState.Lobby) return;
            Mode.OnPlayerLeft(player);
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

        /// <summary>A player by its NetworkObjectId (bots share the host's client id, so ids are per car).</summary>
        public static NetworkPlayer FindPlayer(ulong objectId)
        {
            if (objectId == NoPlayer) return null;
            foreach (var p in NetworkPlayer.All)
                if (p.NetworkObjectId == objectId) return p;
            return null;
        }
    }
}
