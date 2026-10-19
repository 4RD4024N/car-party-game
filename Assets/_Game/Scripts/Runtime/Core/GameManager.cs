using System;
using System.Collections;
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
    /// <summary>The match's states. Loading came last, so the others keep the numbers they were sent as.</summary>
    public enum GameState { Lobby, Countdown, Playing, RoundEnd, MatchEnd, Loading }

    /// <summary>
    /// The map every machine shows: the mode whose map it is (-1: none, the room's park), which of the mode's maps
    /// (<see cref="GameMode.SetMapChoice"/>: a sumo island, a race track) and a number per change.
    /// </summary>
    public struct MapState : INetworkSerializeByMemcpy, IEquatable<MapState>
    {
        public int Mode;
        public int Choice;
        public int Token;

        public bool Equals(MapState other) => Mode == other.Mode && Choice == other.Choice && Token == other.Token;
        public override bool Equals(object obj) => obj is MapState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Mode, Choice, Token);
    }

    /// <summary>
    /// Server-authoritative match loop, replicated to clients:
    /// Lobby (room, free roam, ready up, host picks the modes and the rules) -> ([Loading] -> Countdown -> Playing ->
    /// RoundEnd)* -> MatchEnd -> Lobby.
    /// <para>
    /// A map is there only while it is played on. A round on another map than the last one loads it first (Loading,
    /// behind a loading screen, every car parked out of the world): its scene (<see cref="GameMode.MapScene"/>, loaded
    /// additively through NGO, so every machine loads it and late joiners get it) or its arena built in code
    /// (<see cref="GameMode.ShowMap"/> on every machine). A mode with several maps (sumo's islands, the race tracks)
    /// has the host pick this round's first, and only that one loads. The old map goes first. The round starts once
    /// every machine says its map is ready (<see cref="MapReadyRpc"/>), or after <see cref="mapLoadTimeout"/>.
    /// </para><para>
    /// The room's park (<see cref="lobbyScene"/>) is a map too: loaded while everyone is in the room, gone during a
    /// match. Cars wait out of the world until every machine has it, then go to their room spawns.
    /// </para> Each round is played in one of the scene's <see cref="GameMode"/>s the host left in the
    /// match's list (<see cref="IsModeEnabled"/>): all of them in a shuffled order, then a new shuffle, never the same
    /// mode twice in a row while there are two or more. The team modes split the room by <see cref="Rules"/>.
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public const ulong NoPlayer = ulong.MaxValue;

        public static GameManager Instance { get; private set; }

        [SerializeField] GameMode[] modes = Array.Empty<GameMode>();
        [Tooltip("Where cars wait and free-roam between matches. Empty = the first mode's spawns.")]
        [SerializeField] Transform[] lobbySpawnPoints = Array.Empty<Transform>();
        [Tooltip("The room's park (Scenes/Maps), loaded while everyone is in the room and unloaded for the match. " +
                 "Empty: the room is always there.")]
        [SerializeField] string lobbyScene = string.Empty;

        [Header("Rules")]
        [SerializeField, Min(1)] int pointsToWin = 3;
        [Tooltip("Set to 2+ for real matches; 1 lets a host test alone.")]
        [SerializeField, Min(1)] int minPlayersToStart = 1;
        [SerializeField] float lobbyRespawnHeight = -10f;

        [Header("Timing")]
        [SerializeField] float countdownDuration = 3f;
        [SerializeField] float roundEndDuration = 3.5f;
        [SerializeField] float matchEndDuration = 8f;
        [Tooltip("Seconds to wait for every machine to load a map before the round starts anyway.")]
        [SerializeField] float mapLoadTimeout = 30f;

        readonly NetworkVariable<GameState> state = new(GameState.Lobby);
        readonly NetworkVariable<double> stateEndsAt = new();
        readonly NetworkVariable<double> roundEndsAt = new();
        readonly NetworkVariable<ulong> matchWinnerId = new(NoPlayer);
        // Bit i: mode i is in the match's list. Every mode until the host changes it.
        readonly NetworkVariable<int> modeMask = new(~0);
        readonly NetworkVariable<MatchRules> rules = new();
        readonly NetworkVariable<int> currentMode = new(0);
        readonly NetworkVariable<MapState> map = new(new MapState { Mode = -1 });
        readonly NetworkVariable<FixedString128Bytes> modeStatus = new();
        NetworkList<ulong> roundWinnerIds;
        float statusRefreshTimer;
        // Server: the modes still to come before the list is shuffled again.
        readonly List<int> playlist = new();
        // Server: the map scene loaded now, the load or unload under way, who has the map being loaded ready.
        string loadedScene;
        Coroutine sceneSwap;
        readonly HashSet<ulong> mapReady = new();
        float loadingSince;
        // Every machine: the map change still to report ready (-1: none).
        int reportToken = -1;
        // Server: the room's park is (re)loading; everyone waits out of the world until all have it.
        bool lobbyPending;

        public GameState State => state.Value;
        public IReadOnlyList<GameMode> Modes => modes;
        public GameMode Mode => modes.Length > 0 ? modes[Mathf.Clamp(currentMode.Value, 0, modes.Length - 1)] : null;
        /// <summary>Mode <paramref name="index"/> is in the match's list (the host's choice in the room).</summary>
        public bool IsModeEnabled(int index) => index >= 0 && index < modes.Length && index < 31 && (modeMask.Value & (1 << index)) != 0;
        /// <summary>How many modes the match will be played in.</summary>
        public int EnabledModeCount => Enumerable.Range(0, modes.Length).Count(IsModeEnabled);
        /// <summary>The host's game settings for the match: the teams' sizes (see <see cref="MatchRules"/>).</summary>
        public MatchRules Rules => rules.Value;
        /// <summary>Live round info from the host's mode (leader, timer, score...).</summary>
        public string ModeStatus => modeStatus.Value.ToString();
        public int PointsToWin => pointsToWin;
        public int MinPlayersToStart => minPlayersToStart;
        public IReadOnlyList<NetworkPlayer> Players => NetworkPlayer.All;

        /// <summary>In the room, with its park not loaded here yet (the loading screen is up).</summary>
        public bool LobbyLoading => State == GameState.Lobby && !string.IsNullOrEmpty(lobbyScene) && !MapLinks.IsReady(lobbyScene);

        public float StateTimeRemaining => RemainingUntil(stateEndsAt.Value);
        public float RoundTimeRemaining => RemainingUntil(roundEndsAt.Value);

        /// <summary>Everyone but the bots has readied up (in single player nobody needs to).</summary>
        public bool AllPlayersReady => Players.Count > 0 &&
            (SessionManager.Instance && SessionManager.Instance.Mode == SessionMode.Solo || Players.All(p => p.IsReady || p.IsBot));
        public bool CanStartMatch => State == GameState.Lobby && Players.Count >= minPlayersToStart && AllPlayersReady && EnabledModeCount > 0;

        public NetworkPlayer MatchWinner => FindPlayer(matchWinnerId.Value);
        /// <summary>At the match's end: everyone on the top score (one player, or a whole team that won together).</summary>
        public List<NetworkPlayer> MatchChampions
        {
            get
            {
                if (matchWinnerId.Value == NoPlayer || Players.Count == 0) return new List<NetworkPlayer>();
                int best = Players.Max(p => p.Score);
                return Players.Where(p => p && p.Score == best).ToList();
            }
        }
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
            map.OnValueChanged += OnMapChanged;
            if (IsServer) NetworkPlayer.Despawned += OnPlayerDespawned;
            ShowMapHere(map.Value); // joined mid-match: the map being played on
            if (IsServer && State == GameState.Lobby) BeginLobby(); // the room opens: its park first
        }

        public override void OnNetworkDespawn()
        {
            state.OnValueChanged -= OnStateChanged;
            map.OnValueChanged -= OnMapChanged;
            NetworkPlayer.Despawned -= OnPlayerDespawned;
            foreach (var m in modes) if (m) m.HideMap();
        }

        void OnStateChanged(GameState previous, GameState current)
        {
            if (IsServer && SessionManager.Instance) SessionManager.Instance.NotifyGameState(current);
            StateChanged?.Invoke(current);
        }

        void Update()
        {
            if (!IsSpawned) return;
            ReportMapReady();
            if (!IsServer) return;

            switch (State)
            {
                case GameState.Loading:
                    if (sceneSwap == null && (EveryoneHasTheMap || Time.time - loadingSince > mapLoadTimeout)) BeginRound(currentMode.Value);
                    break;

                case GameState.Lobby:
                    if (lobbyPending)
                    {
                        if (sceneSwap == null && MapLinks.IsReady(lobbyScene)
                            && (EveryoneHasTheMap || Time.time - loadingSince > mapLoadTimeout)) PlaceInLobby();
                        break;
                    }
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
            playlist.Clear();
            StartRound();
        }

        /// <summary>Host only, mid-match (the pause menu): the match is over, everyone back to the room.</summary>
        public void RequestEndMatch()
        {
            if (!IsServer || State == GameState.Lobby) return;
            ReturnToLobby();
        }

        /// <summary>Host only, in the room: mode <paramref name="index"/> in or out of the match's list.</summary>
        public void ToggleMode(int index)
        {
            if (!IsServer || State != GameState.Lobby || index < 0 || index >= modes.Length || index >= 31) return;
            modeMask.Value ^= 1 << index;
        }

        /// <summary>Host only, in the room: every mode in the match's list, or none.</summary>
        public void SetAllModes(bool enabled)
        {
            if (IsServer && State == GameState.Lobby) modeMask.Value = enabled ? ~0 : 0;
        }

        /// <summary>Host only, in the room: the match is played in this mode alone.</summary>
        public void SelectMode(int index)
        {
            if (!IsServer || State != GameState.Lobby || index < 0 || index >= modes.Length || index >= 31) return;
            modeMask.Value = 1 << index;
        }

        /// <summary>Host only, in the room: the game settings for the match.</summary>
        public void SetRules(MatchRules value)
        {
            if (IsServer && State == GameState.Lobby && !value.Equals(rules.Value)) rules.Value = value;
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
            // While a map (or the room's park) loads everyone is parked out of the world; the round (or the park) puts
            // them in.
            player.SetInWorld(State != GameState.Loading && !(State == GameState.Lobby && lobbyPending));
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
            int pick = PickMode();
            int choice = modes[pick].PickMapChoice();
            // Another map than the one up now (or the room's park still): load it first (the round begins when
            // everyone has it).
            bool inPark = !string.IsNullOrEmpty(lobbyScene) && loadedScene == lobbyScene;
            if (modes[pick].MapKeyFor(choice) != ShownMapKey || inPark)
            {
                BeginLoading(pick, choice);
                return;
            }
            modes[pick].SetMapChoice(choice);
            BeginRound(pick);
        }

        void BeginRound(int pick)
        {
            currentMode.Value = pick;
            Mode.PrepareRound();
            foreach (var p in Players)
            {
                p.SetInWorld(true);
                p.SetBadge(string.Empty);
                p.SetModeValue(0);
                p.SetTeamColor();
                p.SetModelOverride();
                p.SetHandlingBoost(false);
                PlaceAtSpawn(p, arena: true, freshStart: true);
                p.SetInputEnabled(false);
            }
            Mode.BeginRound(Players.ToList());
            RefreshStatus(force: true);
            SetState(GameState.Countdown, countdownDuration);
        }

        // The next mode from the host's list: every chosen mode once in a shuffled order, then a new shuffle that does
        // not start with the mode just played.
        int PickMode()
        {
            var enabled = Enumerable.Range(0, modes.Length).Where(IsModeEnabled).ToList();
            if (enabled.Count == 0) return Mathf.Clamp(currentMode.Value, 0, Mathf.Max(0, modes.Length - 1));
            playlist.RemoveAll(i => !IsModeEnabled(i));
            if (playlist.Count == 0)
            {
                playlist.AddRange(enabled.OrderBy(_ => UnityEngine.Random.value));
                if (playlist.Count > 1 && playlist[0] == currentMode.Value)
                    (playlist[0], playlist[playlist.Count - 1]) = (playlist[playlist.Count - 1], playlist[0]);
            }
            int pick = playlist[0];
            playlist.RemoveAt(0);
            return pick;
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
            // A team's round win scores for all of its players, so they reach the target together: then they are all
            // champions (MatchChampions), not a tie to play on from.
            matchWinnerId.Value = best >= pointsToWin && leaders.Count > 0 ? leaders[0].player.NetworkObjectId : NoPlayer;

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
            }
            SetInputEnabled(true);
            SetState(GameState.Lobby, 0f);
            // Everyone is back in the room: the match's map goes, the park comes back (the cars wait for it).
            BeginLobby();
        }

        // Server: the room's park (again): everyone out of the world until every machine has it (PlaceInLobby).
        void BeginLobby()
        {
            if (string.IsNullOrEmpty(lobbyScene))
            {
                if (map.Value.Mode >= 0)
                {
                    map.Value = new MapState { Mode = -1, Token = map.Value.Token + 1 };
                    SwapMapScene(string.Empty);
                }
                PlaceInLobby();
                return;
            }
            foreach (var p in Players) p.SetInWorld(false);
            mapReady.Clear();
            loadingSince = Time.time;
            lobbyPending = true;
            map.Value = new MapState { Mode = -1, Token = map.Value.Token + 1 };
            SwapMapScene(lobbyScene);
        }

        // Server: the park is up everywhere (or waited long enough): everyone to their room spawn.
        void PlaceInLobby()
        {
            lobbyPending = false;
            foreach (var p in Players)
            {
                p.SetInWorld(true);
                PlaceAtSpawn(p, arena: false, freshStart: true);
            }
        }

        // ================= Maps (loaded only while played on) =================

        /// <summary>The map up now (its mode's <see cref="GameMode.MapKey"/>), empty for none.</summary>
        string ShownMapKey => map.Value.Mode >= 0 && map.Value.Mode < modes.Length ? modes[map.Value.Mode].MapKeyFor(map.Value.Choice) : string.Empty;

        // Server: everyone off the old map and behind the loading screen, then the new map.
        void BeginLoading(int pick, int choice)
        {
            currentMode.Value = pick; // the loading screen names the game coming
            lobbyPending = false;
            modes[pick].SetMapChoice(choice);
            foreach (var p in Players)
            {
                p.SetInputEnabled(false);
                p.SetInWorld(false); // nothing falls while the ground under it goes
            }
            mapReady.Clear();
            loadingSince = Time.time;
            map.Value = new MapState { Mode = pick, Choice = choice, Token = map.Value.Token + 1 };
            SetState(GameState.Loading, 0f);
            SwapMapScene(modes[pick].MapScene);
        }

        bool EveryoneHasTheMap => NetworkManager.ConnectedClientsIds.All(mapReady.Contains);

        // Server: the map scene loaded now becomes <paramref name="scene"/> (empty: none).
        void SwapMapScene(string scene)
        {
            if (sceneSwap != null) StopCoroutine(sceneSwap);
            sceneSwap = null;
            if (SessionEnding) return;
            sceneSwap = StartCoroutine(SwapMapSceneRoutine(scene));
        }

        // The session is closing: no scene event may start then (Unity hands NGO no AsyncOperation while Play is being
        // left, and NGO's SceneEventProgress.SetAsyncOperation throws on it).
        bool SessionEnding => !NetworkManager || NetworkManager.ShutdownInProgress || !NetworkManager.IsListening;

        IEnumerator SwapMapSceneRoutine(string scene)
        {
            var scenes = NetworkManager.SceneManager;
            if (scenes != null && !string.IsNullOrEmpty(loadedScene) && loadedScene != scene)
            {
                var old = UnityEngine.SceneManagement.SceneManager.GetSceneByName(loadedScene);
                float until = Time.time + 15f;
                // One scene event at a time: wait for a turn, then for the scene to be gone.
                while (!SessionEnding && old.isLoaded && scenes.UnloadScene(old) != SceneEventProgressStatus.Started && Time.time < until)
                    yield return null;
                while (!SessionEnding && old.isLoaded && Time.time < until) yield return null;
                loadedScene = null;
            }
            if (scenes != null && !string.IsNullOrEmpty(scene) && loadedScene != scene)
            {
                float until = Time.time + 15f;
                while (!SessionEnding && scenes.LoadScene(scene, UnityEngine.SceneManagement.LoadSceneMode.Additive) != SceneEventProgressStatus.Started
                       && Time.time < until) yield return null;
                if (!SessionEnding) loadedScene = scene;
            }
            sceneSwap = null;
        }

        // Every machine: shows the map of the mode now played on (an arena built in code goes up here; a scene comes
        // through NGO), takes down the arenas of other maps, and owes the host a "ready" for it.
        void OnMapChanged(MapState previous, MapState current) => ShowMapHere(current);

        void ShowMapHere(MapState state)
        {
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            if (mode) mode.SetMapChoice(state.Choice);
            string key = mode ? mode.MapKey : string.Empty;
            foreach (var m in modes) if (m && m.MapShown && m.MapKey != key) m.HideMap();
            if (mode) mode.ShowMap();
            reportToken = state.Token;
        }

        // Every machine: tells the host when the map it was told to show is ready (its scene loaded and linked).
        void ReportMapReady()
        {
            var state = map.Value;
            if (reportToken < 0 || reportToken != state.Token) return;
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            // No mode's map: the room's park.
            string scene = mode ? mode.MapScene : lobbyScene;
            if (!string.IsNullOrEmpty(scene) && !MapLinks.IsReady(scene)) return;
            reportToken = -1;
            MapReadyRpc(state.Token);
        }

        [Rpc(SendTo.Server)]
        void MapReadyRpc(int token, RpcParams rpcParams = default)
        {
            if (token == map.Value.Token) mapReady.Add(rpcParams.Receive.SenderClientId);
        }

        void OnPlayerDespawned(NetworkPlayer player)
        {
            // The session closing (leaving the room, quitting, leaving Play) despawns every car: nobody left the match.
            if (!IsServer || State == GameState.Lobby || SessionEnding) return;
            if (State != GameState.Loading) Mode.OnPlayerLeft(player);
            // Fewer players than needed mid-match: abandon back to the room.
            if (Players.Count(p => p != player) < minPlayersToStart) ReturnToLobby();
        }

        void RespawnFallenCars()
        {
            foreach (var p in Players)
                if (p.IsInWorld && p.transform.position.y < lobbyRespawnHeight && !p.TeleportPending)
                    PlaceAtSpawn(p, arena: false);
        }

        // A fresh start (a round, back in the room) also fills the boost tank, even one waiting out its empty time.
        void PlaceAtSpawn(NetworkPlayer player, bool arena, bool freshStart = false)
        {
            var pose = arena ? GetArenaSpawnPose(player.Slot) : GetSpawnPose(player.Slot);
            player.Teleport(pose.position, pose.rotation, freshStart);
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
