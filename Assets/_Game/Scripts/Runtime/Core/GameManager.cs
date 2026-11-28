using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CarParty.Localization;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarParty.Core
{
    /// <summary>
    /// A round's twist (the host's <see cref="MatchRules.Mutators"/>): the same for every car in it. New ones go last,
    /// so the others keep the numbers they are sent as.
    /// </summary>
    public enum RoundMutator : byte
    {
        None, SameCar, DriftPhysics, EndlessBoost,
        /// <summary>The moon's gravity: long, floating jumps.</summary>
        LowGravity,
        /// <summary>Ice under every tyre.</summary>
        Ice,
        /// <summary>A much stronger engine and a higher top speed.</summary>
        Turbo,
        /// <summary>The steering the wrong way round (the players' cars, not the bots').</summary>
        MirrorSteer,
        /// <summary>Car-on-car crashes bounce like bumper cars.</summary>
        BumperCars,
    }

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
    public partial class GameManager : NetworkBehaviour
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
        [Tooltip("Match points that make the champion (see WinPoints / PlacePoints); the host may change it in the room.")]
        [SerializeField, Min(1)] int targetPoints = 12;
        [Tooltip("Set to 2+ for real matches; 1 lets a host test alone.")]
        [SerializeField, Min(1)] int minPlayersToStart = 1;
        [SerializeField] float lobbyRespawnHeight = -10f;

        [Header("Timing")]
        [SerializeField] float countdownDuration = 3f;
        [Tooltip("Seconds the mode's card (name, icon, rule) is up before the countdown, the cars already on the grid.")]
        [SerializeField] float introDuration = 3.5f;
        [SerializeField] float roundEndDuration = 3.5f;
        /// <summary>
        /// A round's end lasts at least this long: the round's sequence (UI_HUD_PLAN 8.2, the RoundShow) - banner, the
        /// round's standings, the points, the match table, the feats - plays out before the vote opens.
        /// </summary>
        public const float RoundShowSeconds = 9f;
        float RoundEndSeconds => Mathf.Max(roundEndDuration, RoundShowSeconds);
        /// <summary>The match's end lasts at least this long (the podium, the results, the XP); everyone pressing BACK TO THE ROOM ends it sooner.</summary>
        public const float MatchEndMinSeconds = 15f;
        float MatchEndSeconds => Mathf.Max(matchEndDuration, MatchEndMinSeconds);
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
        readonly NetworkVariable<int> roundNumber = new(0);
        readonly NetworkVariable<MapState> map = new(new MapState { Mode = -1 });
        readonly NetworkVariable<FixedString128Bytes> modeStatus = new();
        readonly NetworkVariable<RoundMutator> mutator = new();
        // This round is the final that breaks a tie at the target (only the tied play it).
        readonly NetworkVariable<bool> finalRound = new();
        // Server: who plays the coming final (empty: no final due), and how many finals have been played in a row.
        readonly List<ulong> finalists = new();
        int finalsPlayed;
        const int MaxFinals = 3;
        NetworkList<ulong> roundWinnerIds;
        // The match so far, for the results: a line a round ("R" + text) and, at the end, the titles ("A" + title, "\t",
        // who, "\t", what).
        NetworkList<FixedString128Bytes> matchLog;
        // Server: each title's running total for each player over the match (by id: names kept for those who left).
        readonly Dictionary<string, (string unit, Dictionary<ulong, (string name, float value)> totals)> feats = new();
        // Every machine: the round (and the match end) whose result this machine's stats already have.
        int countedRound = -1, playedRound = -1;
        bool countedMatch;
        // Every machine: this machine's player's match points as the round being played began, and whether this match's
        // XP is being counted yet (see Progression).
        int scoreBeforeRound;
        bool matchBegun;
        float statusRefreshTimer;
        // Server: the modes still to come before the list is shuffled again.
        readonly List<int> playlist = new();
        // Server: the map scene loaded now, the load or unload under way, who has the map being loaded ready.
        string loadedScene;
        Coroutine sceneSwap;
        readonly HashSet<ulong> mapReady = new();
        float loadingSince;
        // Server: when every machine had the map loading now (-1: not yet), and how long the loading screen stays after.
        float everyoneLoadedAt = -1f;
        const float ShowLoadedFor = 0.5f;
        // Every machine: the map change still to report ready (-1: none).
        int reportToken = -1;
        // Every machine: which map's assets the memory is for, and the freeing of the map before it (see FreeUnusedAssets).
        const float OldMapLeaveTimeout = 3f;
        string assetsMapKey;
        bool freeAssetsDue;
        Coroutine freeingAssets;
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
        public int PointsToWin => Rules.PointsValue(targetPoints);

        /// <summary>Match points for winning a round (the whole winning team, in a team mode).</summary>
        public const int WinPoints = 3;
        /// <summary>
        /// Match points for second and third place in a round played each for themselves (see <see cref="GameMode.Placing"/>):
        /// never for the last of the round, so two players alone play for the win only.
        /// </summary>
        public static readonly int[] PlacePoints = { 2, 1 };
        /// <summary>This round's twist (none on most rounds, see <see cref="MatchRules.Mutators"/>).</summary>
        public RoundMutator Mutator => mutator.Value;
        /// <summary>This round is the final between the players tied at the target.</summary>
        public bool IsFinalRound => finalRound.Value;

        // The twist's key in the tables (mutator.<name>.name / .title / .hint).
        static string MutatorKey(RoundMutator value) => value switch
        {
            RoundMutator.SameCar => "mutator.samecar",
            RoundMutator.DriftPhysics => "mutator.drift",
            RoundMutator.EndlessBoost => "mutator.endlessboost",
            RoundMutator.LowGravity => "mutator.lowgravity",
            RoundMutator.Ice => "mutator.ice",
            RoundMutator.Turbo => "mutator.turbo",
            RoundMutator.MirrorSteer => "mutator.mirror",
            RoundMutator.BumperCars => "mutator.bumper",
            _ => null,
        };

        /// <summary>The twist's name, for the mode's card.</summary>
        public static string MutatorName(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".name") : string.Empty;

        /// <summary>The twist's name in capitals (written so in the tables).</summary>
        public static string MutatorTitle(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".title") : string.Empty;

        /// <summary>How many twists there are (<see cref="RoundMutator.None"/> not counted).</summary>
        public static readonly int MutatorCount = Enum.GetValues(typeof(RoundMutator)).Length - 1;

        /// <summary>The twist's rule in a few words, for the mode's card.</summary>
        public static string MutatorHint(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".hint") : string.Empty;

        /// <summary>
        /// With the host's catch-up on: <paramref name="player"/> is two round wins (2 x WinPoints) or more behind the leader (it gets
        /// a stronger boost, see <see cref="NetworkPlayer"/>). Every machine works it out from the replicated scores.
        /// </summary>
        public bool IsTrailing(NetworkPlayer player)
        {
            if (!player || !Rules.CatchUp || IsFinalRound || Players.Count < 2) return false;
            int best = 0;
            foreach (var p in Players) if (p && p.Score > best) best = p.Score;
            return best - player.Score >= 2 * WinPoints;
        }
        /// <summary>The countdown's own seconds (3-2-1); the mode's card is up for the rest of the countdown state before it.</summary>
        public float CountdownSeconds => countdownDuration;
        /// <summary>How long the mode's card is up at the start of the countdown state.</summary>
        public float IntroSeconds => introDuration;
        /// <summary>Which round of the match this is (1 the first).</summary>
        public int RoundNumber => roundNumber.Value;
        public int MinPlayersToStart => minPlayersToStart;
        public IReadOnlyList<NetworkPlayer> Players => NetworkPlayer.All;

        /// <summary>In the room, with its park not loaded here yet (the loading screen is up).</summary>
        public bool LobbyLoading => State == GameState.Lobby && !string.IsNullOrEmpty(lobbyScene) && !MapLinks.IsReady(lobbyScene);

        public float StateTimeRemaining => RemainingUntil(stateEndsAt.Value);
        public float RoundTimeRemaining => RemainingUntil(roundEndsAt.Value);

        /// <summary>
        /// Seconds since this round's play began (0 outside it), on the server's clock: the same on every machine, so
        /// a map can run a timetable off it with nothing synced (the playing state begins as it is set: its "ends at"
        /// is its start).
        /// </summary>
        public float RoundElapsed => IsSpawned && State == GameState.Playing
            ? Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - stateEndsAt.Value)) : 0f;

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

        /// <summary>The match's rounds, one line each ("1. SUMO: Ali"), oldest first, in this machine's language.</summary>
        public IEnumerable<string> RoundLog
        {
            get
            {
                foreach (var line in matchLog)
                {
                    string s = line.ToString();
                    if (s.Length < 2 || s[0] != 'R') continue;
                    // round \t mode index \t final (0/1) \t winners (empty: a draw)
                    var parts = s.Substring(1).Split('\t');
                    if (parts.Length < 4 || !int.TryParse(parts[1], out int index)) continue;
                    string mode = index >= 0 && index < modes.Length && modes[index] ? modes[index].DisplayName : string.Empty;
                    string who = parts[3].Length > 0 ? parts[3] : Loc.T("gm.log.draw");
                    yield return Loc.T(parts[2] == "1" ? "gm.log.round.final" : "gm.log.round",
                        ("round", parts[0]), ("mode", mode), ("who", who));
                }
            }
        }

        const int MaxRoundFeats = 3;

        /// <summary>How many rounds of this match <paramref name="player"/> won (shared wins count for each).</summary>
        public int RoundWinsOf(NetworkPlayer player)
        {
            if (!player) return 0;
            string id = player.NetworkObjectId.ToString();
            int wins = 0;
            foreach (var line in matchLog)
            {
                string s = line.ToString();
                if (s.Length < 2 || s[0] != 'W') continue;
                foreach (var part in s.Substring(1).Split(','))
                    if (part == id) wins++;
            }
            return wins;
        }

        // ================= The match's end: back to the room (A-02) =================

        // Server: who pressed BACK TO THE ROOM on the results (the host pressing it ends the results at once).
        readonly HashSet<ulong> backToRoom = new();
        readonly NetworkVariable<int> backToRoomVotes = new();

        /// <summary>How many have pressed BACK TO THE ROOM on the results, of <see cref="BackToRoomNeeded"/>.</summary>
        public int BackToRoomVotes => backToRoomVotes.Value;
        public int BackToRoomNeeded => Players.Count(p => p && !p.IsBot);

        /// <summary>Any machine, on the results: this player is done with them. The host's press, or everyone's, ends them.</summary>
        public void RequestBackToRoom() => BackToRoomRpc();

        [Rpc(SendTo.Server)]
        void BackToRoomRpc(RpcParams rpcParams = default)
        {
            if (State != GameState.MatchEnd) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender == NetworkManager.ServerClientId)
            {
                ReturnToLobby();
                return;
            }
            backToRoom.Add(sender);
            backToRoomVotes.Value = backToRoom.Count;
            if (backToRoom.Count >= BackToRoomNeeded) ReturnToLobby();
        }

        /// <summary>What players did in round <paramref name="round"/> toward the titles (a few), for its sequence.</summary>
        public IEnumerable<(string title, string who, string what)> RoundFeatsOf(int round)
        {
            string prefix = round + "\t";
            foreach (var line in matchLog)
            {
                string s = line.ToString();
                if (s.Length < 2 || s[0] != 'F' || !s.Substring(1).StartsWith(prefix)) continue;
                var parts = s.Substring(1).Split('\t');
                if (parts.Length >= 4) yield return (FeatTitle(parts[1]), parts[2], FeatAmount(parts[3]));
            }
        }

        /// <summary>This machine's player's new best in the round just played (empty: none), and the round it was in.</summary>
        public string LocalRecord { get; private set; } = string.Empty;
        public int LocalRecordRound { get; private set; } = -1;

        /// <summary>At the match's end: its titles - what, who, and how much ("En Çok Düşüren", "Ali", "7 düşürme").</summary>
        public IEnumerable<(string title, string who, string what)> Awards
        {
            get
            {
                foreach (var line in matchLog)
                {
                    string s = line.ToString();
                    if (s.Length < 2 || s[0] != 'A') continue;
                    var parts = s.Substring(1).Split('\t');
                    if (parts.Length == 3) yield return (FeatTitle(parts[0]), parts[1], FeatAmount(parts[2]));
                }
            }
        }

        // A title in the log is a key of the tables (feat.sumo.knocks), shown in this machine's language.
        static string FeatTitle(string title) => Loc.Has(title) ? Loc.T(title) : title;

        // "7 featunit.sumo.knocks": the amount with its unit, counted as the language counts.
        static string FeatAmount(string what)
        {
            int space = what.IndexOf(' ');
            if (space <= 0) return what;
            string unit = what.Substring(space + 1);
            if (!Loc.Has(unit + ".other")
                || !float.TryParse(what.Substring(0, space), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float value)) return what;
            return Loc.Plural(unit, value);
        }

        public event Action<GameState> StateChanged;

        void Awake()
        {
            Instance = this;
            roundWinnerIds = new NetworkList<ulong>();
            matchLog = new NetworkList<FixedString128Bytes>();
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
            if (NetworkManager.SceneManager != null) NetworkManager.SceneManager.OnSceneEvent += OnLoadSceneEvent;
            if (!GetComponent<ChaosDrone>()) gameObject.AddComponent<ChaosDrone>();
            freeingAssets = null; // one cut off by the last session ending
            ShowMapHere(map.Value); // joined mid-match: the map being played on
            if (IsServer && State == GameState.Lobby) BeginLobby(); // the room opens: its park first
        }

        public override void OnNetworkDespawn()
        {
            state.OnValueChanged -= OnStateChanged;
            map.OnValueChanged -= OnMapChanged;
            NetworkPlayer.Despawned -= OnPlayerDespawned;
            if (NetworkManager && NetworkManager.SceneManager != null) NetworkManager.SceneManager.OnSceneEvent -= OnLoadSceneEvent;
            CarParty.Cars.CarController.BouncyCrashes = false;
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
            TrackLoadProgress();
            CountForStats();
            // The bumper cars' crashes, worked out alike on every machine (both cars of a crash need it).
            CarParty.Cars.CarController.BouncyCrashes = Mutator == RoundMutator.BumperCars && State is GameState.Countdown or GameState.Playing;
            if (!IsServer) return;

            switch (State)
            {
                case GameState.Loading:
                    if (sceneSwap != null) break;
                    if (Time.time - loadingSince > mapLoadTimeout) BeginRound(currentMode.Value);
                    else if (EveryoneHasTheMap)
                    {
                        // A moment more on the loading screen: everyone sees the last car get to the line.
                        if (everyoneLoadedAt < 0f) everyoneLoadedAt = Time.time;
                        if (Time.time - everyoneLoadedAt >= ShowLoadedFor) BeginRound(currentMode.Value);
                    }
                    else everyoneLoadedAt = -1f;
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
                    Mode.TrackPlacings(Time.deltaTime);
                    Mode.Tick(Time.deltaTime);
                    TickChaos();
                    // A mode that cut its clock short (the rest's last stretch once the first is in): the clock shown
                    // everywhere follows it.
                    if (RoundTimeRemaining - Mode.TimeRemaining > 0.5f) roundEndsAt.Value = ServerNow + Mode.TimeRemaining;
                    RefreshStatus();
                    if (Mode.IsRoundOver) EndRound();
                    break;

                case GameState.RoundEnd:
                    if (vote.Value.Active) TickVote();
                    if (StateTimeRemaining > 0f) break;
                    // By id, not by the player: a winner who left during the round's end still won the match.
                    if (matchWinnerId.Value != NoPlayer)
                    {
                        LogAwards();
                        SetState(GameState.MatchEnd, MatchEndSeconds);
                    }
                    else if (vote.Value.Active)
                    {
                        CloseVote();
                        StartRound();
                    }
                    else if (!TryBeginVote()) StartRound();
                    break;

                case GameState.MatchEnd:
                    if (StateTimeRemaining <= 0f) ReturnToLobby();
                    break;
            }
        }

        static bool StartKeyPressed()
        {
            if (CarParty.Cars.CarInput.Blocked) return false; // typing in the chat, or a menu has the keys
            // The Start key (T by default, rebindable: Controls.KeyBindings). The pad's Start is the menu's (G-02): the
            // host starts from the room panel's focused START button.
            return CarParty.Controls.KeyBindings.WasPressed("Start");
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
            leftScores.Clear();
            matchWinnerId.Value = NoPlayer;
            roundNumber.Value = 0;
            playlist.Clear();
            finalists.Clear();
            finalsPlayed = 0;
            matchLog.Clear();
            feats.Clear();
            ResetVote();
            ClearChaos();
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

        /// <summary>Host only, in the room: <paramref name="count"/> modes picked at random, the rest left out.</summary>
        public void SetRandomModes(int count)
        {
            if (!IsServer || State != GameState.Lobby) return;
            int total = Mathf.Min(modes.Length, 31);
            int mask = 0;
            foreach (int i in Enumerable.Range(0, total).OrderBy(_ => UnityEngine.Random.value).Take(Mathf.Clamp(count, 1, total)))
                mask |= 1 << i;
            modeMask.Value = mask;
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

        /// <summary>Server: a cheer and a jolt for everyone (goals and other big moments).</summary>
        public void Celebrate(Vector3 position)
        {
            if (IsServer) CelebrateRpc(position);
        }

[Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void CelebrateRpc(Vector3 position)
        {
            Audio.SoundBank.Play2D(Audio.SoundBank.Celebrate, 0.8f);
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

        // Server: the points of players who left mid-match, by NetworkPlayer.SettingsKey (their Steam id), for a rejoin.
        readonly Dictionary<string, int> leftScores = new();

        /// <summary>Server: called by a NetworkPlayer when it spawns (joins the room).</summary>
        public void OnPlayerSpawned(NetworkPlayer player)
        {
            // While a map (or the room's park) loads everyone is parked out of the world; the round (or the park) puts
            // them in. Joined mid-match: watching (the spectator camera) until the next round puts them in with the
            // rest, on 0 points.
            bool midMatch = State != GameState.Lobby;
            player.SetInWorld(!midMatch && !(State == GameState.Lobby && lobbyPending));
            player.SetReady(false);
            PlaceAtSpawn(player, arena: midMatch);
            player.SetInputEnabled(State == GameState.Lobby);
            if (midMatch && player.IsSpawned) JoinedMidMatchRpc(player.DisplayName);
            // Back after a dropped connection: the points it had this match.
            if (midMatch && !player.IsBot && leftScores.Remove(player.SettingsKey, out int kept)) player.SetScore(kept);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void JoinedMidMatchRpc(FixedString64Bytes name)
        {
            RoomChat.AddNotice(Loc.T("gm.joined", ("player", name.ToString())));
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
            // A tie at the target: the tied play it off in an elimination mode, everyone else watching. A finalist who
            // left is out of it; one left alone is the champion without playing.
            finalists.RemoveAll(id => !FindPlayer(id));
            if (finalists.Count == 1)
            {
                var alone = FindPlayer(finalists[0]);
                finalists.Clear();
                alone.SetScore(alone.Score + 1);
                matchWinnerId.Value = alone.NetworkObjectId;
                LogAwards();
                SetState(GameState.MatchEnd, MatchEndSeconds);
                return;
            }
            int final = finalists.Count > 0 ? FinalModeIndex() : -1;
            finalRound.Value = final >= 0;
            int voted = final >= 0 ? -1 : TakeVotedMode();
            int pick = final >= 0 ? final : voted >= 0 ? voted : PickMode();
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
            mutator.Value = PickMutator();
            Mode.PrepareRound();
            int sameCar = mutator.Value == RoundMutator.SameCar ? RandomCarModel() : -1;
            var playing = new List<NetworkPlayer>();
            foreach (var p in Players)
            {
                // In a final only the tied are in it; the rest watch (the spectator camera).
                bool plays = !finalRound.Value || finalists.Contains(p.NetworkObjectId);
                p.SetInWorld(plays);
                p.SetBadge(string.Empty);
                p.SetModeValue(0);
                p.SetTeamColor();
                p.SetModelOverride(sameCar);
                p.SetHandlingBoost(false); // the round's handling: normal, or the twist's drift physics
                p.SetWear(); // the derby's crash damage repaired
                PlaceAtSpawn(p, arena: true, freshStart: true);
                p.SetInputEnabled(false);
                if (plays) playing.Add(p);
            }
            Mode.BeginRound(playing);
            Mode.ResetPlacings();
            Mode.ScaleRoundTime(Rules.RoundTimeScale);
            RefreshStatus(force: true);
            roundNumber.Value++;
            // The mode's card first, then 3-2-1 (see CountdownSeconds).
            SetState(GameState.Countdown, introDuration + countdownDuration);
        }

        // ================= The match's log and titles (server) =================

        // The round in the log ("3. SUMO: Ali, Ayşe"), and what the mode says each player did toward the titles.
        void NoteRound(List<NetworkPlayer> winners)
        {
            // Data, not text: every machine writes the line in its own language (RoundLog).
            string who = string.Join(", ", winners.Where(w => w).Select(w => w.DisplayName));
            int modeIndex = Array.IndexOf(modes, Mode);
            AddLog("R" + $"{roundNumber.Value}\t{modeIndex}\t{(finalRound.Value ? 1 : 0)}\t{who}");
            int roundFeatsLogged = 0;
            foreach (var (title, unit, player, value) in Mode.RoundFeats())
            {
                if (!player || !float.IsFinite(value) || value <= 0f || string.IsNullOrEmpty(title)) continue;
                if (!feats.TryGetValue(title, out var feat)) feats[title] = feat = (unit, new Dictionary<ulong, (string, float)>());
                var totals = feat.totals;
                ulong id = player.NetworkObjectId;
                float before = totals.TryGetValue(id, out var t) ? t.value : 0f;
                totals[id] = (player.DisplayName, before + value);
                // The round's own (a few): for the round's sequence on every machine.
                if (roundFeatsLogged++ < MaxRoundFeats)
                    AddLog("F" + $"{roundNumber.Value}\t{title}\t{player.DisplayName}\t{value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} {unit}");
            }
        }

        // At the match's end: each title to whoever did the most of it (a few of them, the ones fought over most).
        void LogAwards()
        {
            foreach (var (title, (unit, totals)) in feats.OrderByDescending(f => f.Value.totals.Count).Take(4))
            {
                var best = totals.Values.OrderByDescending(v => v.value).FirstOrDefault();
                if (best.value <= 0f) continue;
                AddLog("A" + title + "\t" + best.name + "\t" + $"{best.value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} {unit}");
            }
        }

        void AddLog(string line)
        {
            // A fixed string holds 125 bytes of UTF-8: longer lines (many names) are cut, never thrown.
            while (System.Text.Encoding.UTF8.GetByteCount(line) > FixedString128Bytes.UTF8MaxLengthInBytes) line = line.Substring(0, line.Length - 1);
            matchLog.Add(new FixedString128Bytes(line));
        }

        // ================= This machine's stats (every machine) =================

        // Half a second into a round's end (its winners and scores are in by then): the round, and the best score in a
        // mode that keeps one, go to this machine's player's stats and XP (Progression); half a second into the match's
        // end, the match and its titles.
        void CountForStats()
        {
            var local = NetworkPlayer.Local;
            if (!local || local.IsBot) return;
            if (State != GameState.Lobby && !matchBegun)
            {
                matchBegun = true;
                Progression.BeginMatch();
            }
            // In the world while the round ran: it played it (not only watched it, joined mid-match or out of a final).
            if (State == GameState.Playing && local.IsInWorld)
            {
                playedRound = roundNumber.Value;
                scoreBeforeRound = local.Score;
            }
            if (State == GameState.RoundEnd && countedRound != roundNumber.Value && StateTimeRemaining < RoundEndSeconds - 0.5f)
            {
                countedRound = roundNumber.Value;
                // Only a round played (one joined mid-match, or out of a final, was only watched).
                if (playedRound == roundNumber.Value)
                {
                    PlayerStats.AddRound(RoundWinners.Contains(local));
                    if (Mode) PlayerStats.AddModeRound(Mode.GetType().Name, RoundWinners.Contains(local));
                    Progression.Add("progress.reason.rounds", Progression.RoundXp);
                    int points = local.Score - scoreBeforeRound;
                    if (points > 0) Progression.Add("progress.reason.points", points * Progression.PointXp);
                    if (Mode && !string.IsNullOrEmpty(Mode.RecordKey))
                    {
                        int value = Mode.RecordValue(local);
                        if (PlayerStats.OfferRecord(Mode.RecordKey, $"{Mode.RecordName}: {value} {Mode.RecordUnit}", value))
                        {
                            LocalRecord = $"{Mode.RecordName}: {value} {Mode.RecordUnit}";
                            LocalRecordRound = roundNumber.Value;
                            RoomChat.AddNotice(Loc.T("gm.record", ("record", Mode.RecordName), ("value", value), ("unit", Mode.RecordUnit)));
                            Progression.Add("progress.reason.record", Progression.RecordXp);
                        }
                    }
                }
            }
            if (State == GameState.MatchEnd && !countedMatch && StateTimeRemaining < MatchEndSeconds - 0.5f)
            {
                countedMatch = true;
                bool champion = MatchChampions.Contains(local);
                PlayerStats.AddMatch(champion);
                Progression.Add("progress.reason.match", Progression.MatchXp);
                if (champion) Progression.Add("progress.reason.champion", Progression.ChampionXp);
                int titles = Awards.Count(a => a.who == local.DisplayName);
                if (titles > 0) Progression.Add("progress.reason.titles", titles * Progression.TitleXp);
            }
            if (State == GameState.Lobby)
            {
                countedMatch = false;
                matchBegun = false;
                countedRound = playedRound = -1;
            }
        }

        // The round's twist from the host's setting: on some rounds (a third) or all, one of them at random - never
        // in a final, nor in a mode it would spoil (the dyno's rollers, the drift king's own setup).
        RoundMutator lastMutator;

        RoundMutator PickMutator()
        {
            twistBy.Value = default;
            if (finalRound.Value || !Mode || !Mode.AllowsMutators) return RoundMutator.None;
            // The revenge picked in the last vote comes first; it waits if this mode cannot take a twist.
            if (pendingTwist != RoundMutator.None)
            {
                var revenge = pendingTwist;
                pendingTwist = RoundMutator.None;
                twistBy.Value = new FixedString64Bytes(pendingTwistBy ?? string.Empty);
                lastMutator = revenge;
                return revenge;
            }
            var rate = Rules.MutatorRate;
            if (rate == MatchRules.MutatorChance.Off) return RoundMutator.None;
            if (rate == MatchRules.MutatorChance.Sometimes && UnityEngine.Random.value > 0.34f) return RoundMutator.None;
            // Not the same twist twice in a row where there is a choice.
            bool skipLast = lastMutator != RoundMutator.None && MutatorCount > 1;
            var pick = (RoundMutator)UnityEngine.Random.Range(1, MutatorCount + (skipLast ? 0 : 1));
            if (skipLast && pick >= lastMutator) pick++; // every one but the last, alike
            lastMutator = pick;
            return pick;
        }

        // One of the models a player can pick, for "everyone in the same car" (-1: none to be found).
        static int RandomCarModel()
        {
            var visuals = FindAnyObjectByType<CarParty.Cars.CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (!library) return -1;
            var choices = Enumerable.Range(0, library.Count).Where(library.IsSelectable).ToList();
            return choices.Count > 0 ? choices[UnityEngine.Random.Range(0, choices.Count)] : -1;
        }

        // The mode a final is played in: sumo, else the light cycles, else the derby - last one standing, quick.
        int FinalModeIndex()
        {
            foreach (var type in new[] { typeof(SumoMode), typeof(TronMode), typeof(DerbyMode) })
                for (int i = 0; i < modes.Length; i++)
                    if (modes[i] && modes[i].GetType() == type) return i;
            return -1;
        }

        // The next mode from the host's list: every chosen mode once in a shuffled order, then a new shuffle that does
        // not start with the mode just played.
        int PickMode()
        {
            var enabled = Enumerable.Range(0, modes.Length).Where(IsModeEnabled).ToList();
            if (enabled.Count == 0) return Mathf.Clamp(currentMode.Value, 0, Mathf.Max(0, modes.Length - 1));
            RefillPlaylist(enabled);
            int pick = playlist[0];
            playlist.RemoveAt(0);
            return pick;
        }

        // The list without any mode the host took out, shuffled anew if it has run out.
        void RefillPlaylist(List<int> enabled)
        {
            playlist.RemoveAll(i => !IsModeEnabled(i));
            if (playlist.Count > 0) return;
            playlist.AddRange(enabled.OrderBy(_ => UnityEngine.Random.value));
            if (playlist.Count > 1 && playlist[0] == currentMode.Value)
                (playlist[0], playlist[playlist.Count - 1]) = (playlist[playlist.Count - 1], playlist[0]);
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
            bool teams = Mode.PlaysInTeams; // asked first: a mode lets its teams go as the round ends
            Mode.TrackPlacings(0f); // who was still in at the very end
            ClearChaos();
            var winners = Mode.EndRound();
            NoteRound(winners);
            RefreshStatus(force: true);
            roundWinnerIds.Clear();
            foreach (var winner in winners)
            {
                winner.SetScore(winner.Score + WinPoints);
                roundWinnerIds.Add(winner.NetworkObjectId);
            }
            // Who won it, for the results' round count (A-02).
            if (winners.Count > 0) AddLog("W" + string.Join(",", winners.Where(w => w).Select(w => w.NetworkObjectId)));
            ScorePlaces(winners, teams);
            SetInputEnabled(false);

            // The bots react like players: the winners cheer, now and then a loser fumes.
            foreach (var p in Players)
            {
                if (!p || !p.IsBot) continue;
                if (winners.Contains(p)) p.SendEmote(UnityEngine.Random.value < 0.5f ? 0 : 3);
                else if (UnityEngine.Random.value < 0.3f) p.SendEmote(2);
            }

            // Score NetworkVariables were just written; compare with the new values.
            var standings = Players.Select(p => (player: p, score: p.Score)).ToList();
            int best = standings.Count > 0 ? standings.Max(s => s.score) : 0;
            var leaders = standings.Where(s => s.score == best).ToList();
            bool reached = best >= PointsToWin && leaders.Count > 0;
            // Several at the target at once, not as one team that won the round together: a final between them
            // (again if it ends level, up to a few times) - unless the host turned finals off.
            bool teamWin = teams && leaders.All(l => winners.Contains(l.player));
            finalists.Clear();
            if (reached && leaders.Count > 1 && !teamWin && !Rules.NoFinal && finalsPlayed < MaxFinals && FinalModeIndex() >= 0)
            {
                finalists.AddRange(leaders.Select(l => l.player.NetworkObjectId));
                finalsPlayed++;
                reached = false;
            }
            // A team's round win scores for all of its players, so they reach the target together: then they are all
            // champions (MatchChampions), not a tie to play on from.
            matchWinnerId.Value = reached ? leaders[0].player.NetworkObjectId : NoPlayer;

            SetState(GameState.RoundEnd, RoundEndSeconds);
        }

        // Second and third place's points, in a round played each for themselves that someone won (a draw scores
        // nobody, a team round only the team that won it, a final only its winner): by the mode's Placing, a tie sharing
        // the place, never the last of the round nor one that got nowhere.
        void ScorePlaces(List<NetworkPlayer> winners, bool teams)
        {
            if (winners.Count == 0 || teams || finalRound.Value) return;
            var played = Players.Where(p => p && Mode.PlayedRound(p)).ToList();
            var rest = played.Where(p => !winners.Contains(p)).Select(p => (player: p, placing: Mode.Placing(p)))
                .Where(r => float.IsFinite(r.placing) && r.placing > 0f).ToList();
            foreach (var (player, placing) in rest)
            {
                int ahead = rest.Count(r => r.placing > placing);
                int level = rest.Count(r => r.placing == placing);
                int place = winners.Count + 1 + ahead; // the winners share first place
                // The round's last scores nothing, nor a tie that reaches down to last place (all out at once).
                if (ahead >= PlacePoints.Length || place + level - 1 >= played.Count) continue;
                player.SetScore(player.Score + PlacePoints[ahead]);
            }
        }

        void ReturnToLobby()
        {
            // Abandoned mid-round: let the mode clear what it put in the world (pickups, mines, the ball...).
            if (State == GameState.Countdown || State == GameState.Playing) Mode.EndRound();
            matchWinnerId.Value = NoPlayer;
            roundWinnerIds.Clear();
            backToRoom.Clear();
            backToRoomVotes.Value = 0;
            modeStatus.Value = default;
            mutator.Value = RoundMutator.None;
            ResetVote();
            ClearChaos();
            finalRound.Value = false;
            finalists.Clear();
            finalsPlayed = 0;
            matchLog.Clear();
            feats.Clear();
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
                p.SetWear();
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
            everyoneLoadedAt = -1f;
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
            if (key != assetsMapKey)
            {
                assetsMapKey = key;
                if (PartyArt.Instance) PartyArt.Instance.ReleaseModels(); // before the new arena reads its own
                freeAssetsDue = true;
            }
            if (mode) mode.ShowMap();
            reportToken = state.Token;
        }

        // Every machine: the old map's textures and meshes out of memory, behind the loading screen. Taking an additive
        // scene down does not free its assets; only this does. Waits for the old scene, which on a client can still be
        // leaving when the new one has come, and for what the arena built in code destroyed (gone at the frame's end).
        IEnumerator FreeUnusedAssets(string scene)
        {
            int scenesLeft = string.IsNullOrEmpty(scene) ? 1 : 2; // the Playground, and the new map
            float until = Time.realtimeSinceStartup + OldMapLeaveTimeout;
            while (UnityEngine.SceneManagement.SceneManager.sceneCount > scenesLeft && Time.realtimeSinceStartup < until)
                yield return null;
            yield return null;
            freeAssetsOp = Resources.UnloadUnusedAssets();
            yield return freeAssetsOp;
            freeAssetsOp = null;
            freeingAssets = null;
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
            // Ready only once the old map has left the memory: its hitch stays behind the loading screen.
            if (freeAssetsDue)
            {
                freeAssetsDue = false;
                freeingAssets = StartCoroutine(FreeUnusedAssets(scene));
            }
            if (freeingAssets != null) return;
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
            // Its points kept for the match: back in (a dropped connection), it carries on from them.
            if (!player.IsBot && player.Score > 0) leftScores[player.SettingsKey] = player.Score;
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
