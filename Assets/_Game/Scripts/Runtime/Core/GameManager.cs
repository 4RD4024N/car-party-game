using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Core
{
    public enum GameState { Lobby, Countdown, Playing, RoundEnd, MatchEnd }

    /// <summary>
    /// Match loop: Lobby -> (Countdown -> Playing -> RoundEnd)* -> MatchEnd -> Lobby.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] PlayerJoinManager joinManager;
        [SerializeField] GameMode gameMode;
        [SerializeField] Transform[] spawnPoints = Array.Empty<Transform>();

        [Header("Rules")]
        [SerializeField, Min(1)] int pointsToWin = 3;
        [SerializeField, Min(1)] int minPlayersToStart = 1;
        [SerializeField] float lobbyRespawnHeight = -10f;

        [Header("Timing")]
        [SerializeField] float countdownDuration = 3f;
        [SerializeField] float roundEndDuration = 3.5f;
        [SerializeField] float matchEndDuration = 6f;

        readonly List<PlayerSlot> roundWinners = new();

        public GameState State { get; private set; } = GameState.Lobby;
        public float StateTimeRemaining { get; private set; }
        public GameMode Mode => gameMode;
        public IReadOnlyList<PlayerSlot> Players => joinManager.Players;
        public IReadOnlyList<PlayerSlot> RoundWinners => roundWinners;
        public PlayerSlot MatchWinner { get; private set; }
        public int PointsToWin => pointsToWin;
        public bool CanStartMatch => Players.Count >= minPlayersToStart;

        public event Action<GameState> StateChanged;

        void Awake()
        {
            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            joinManager.CanJoin = () => State == GameState.Lobby;
            joinManager.PlayerJoined += OnPlayerJoined;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (joinManager) joinManager.PlayerJoined -= OnPlayerJoined;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (State)
            {
                case GameState.Lobby:
                    RespawnFallenCars();
                    if (CanStartMatch && StartPressed()) StartMatch();
                    break;

                case GameState.Countdown:
                    if (TickTimer(dt)) BeginPlaying();
                    break;

                case GameState.Playing:
                    gameMode.Tick(dt);
                    if (gameMode.IsRoundOver) EndRound();
                    break;

                case GameState.RoundEnd:
                    if (!TickTimer(dt)) break;
                    if (MatchWinner != null) SetState(GameState.MatchEnd, matchEndDuration);
                    else StartRound();
                    break;

                case GameState.MatchEnd:
                    if (TickTimer(dt)) ReturnToLobby();
                    break;
            }
        }

        static bool StartPressed()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        void OnPlayerJoined(PlayerSlot player)
        {
            PlaceAtSpawn(player);
            player.Car.InputEnabled = true;
        }

        void StartMatch()
        {
            foreach (var p in Players) p.Score = 0;
            MatchWinner = null;
            StartRound();
        }

        void StartRound()
        {
            foreach (var p in Players)
            {
                p.Car.SetInWorld(true);
                PlaceAtSpawn(p);
                p.Car.InputEnabled = false;
            }
            gameMode.BeginRound(Players);
            SetState(GameState.Countdown, countdownDuration);
        }

        void BeginPlaying()
        {
            SetInputEnabled(true);
            SetState(GameState.Playing, 0f);
        }

        void EndRound()
        {
            roundWinners.Clear();
            roundWinners.AddRange(gameMode.EndRound());
            foreach (var winner in roundWinners) winner.Score++;
            SetInputEnabled(false);

            int best = Players.Max(p => p.Score);
            var leaders = Players.Where(p => p.Score == best).ToList();
            MatchWinner = best >= pointsToWin && leaders.Count == 1 ? leaders[0] : null;

            SetState(GameState.RoundEnd, roundEndDuration);
        }

        void ReturnToLobby()
        {
            MatchWinner = null;
            roundWinners.Clear();
            foreach (var p in Players)
            {
                p.Score = 0;
                p.Car.SetInWorld(true);
                PlaceAtSpawn(p);
            }
            SetInputEnabled(true);
            SetState(GameState.Lobby, 0f);
        }

        void RespawnFallenCars()
        {
            foreach (var p in Players)
                if (p.Car.transform.position.y < lobbyRespawnHeight)
                    PlaceAtSpawn(p);
        }

        void PlaceAtSpawn(PlayerSlot player)
        {
            if (spawnPoints.Length == 0)
            {
                player.Car.Teleport(Vector3.up * 2f, Quaternion.identity);
                return;
            }
            var spawn = spawnPoints[player.Index % spawnPoints.Length];
            player.Car.Teleport(spawn.position, spawn.rotation);
        }

        void SetInputEnabled(bool enabled)
        {
            foreach (var p in Players) p.Car.InputEnabled = enabled;
        }

        bool TickTimer(float dt)
        {
            StateTimeRemaining -= dt;
            return StateTimeRemaining <= 0f;
        }

        void SetState(GameState state, float duration)
        {
            State = state;
            StateTimeRemaining = duration;
            StateChanged?.Invoke(state);
        }
    }
}
