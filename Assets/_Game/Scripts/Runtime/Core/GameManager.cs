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
    /// <summary>A round's twist, the same for every car in it. New ones go last so sent numbers stay valid.</summary>
    public enum RoundMutator : byte
    {
        None, SameCar, DriftPhysics, EndlessBoost,
        LowGravity,
        Ice,
        Turbo,
        /// <summary>players' cars only, not the bots'</summary>
        MirrorSteer,
        BumperCars,
    }

    /// <summary>Loading came last so the other states keep the numbers they were sent as.</summary>
    public enum GameState { Lobby, Countdown, Playing, RoundEnd, MatchEnd, Loading }

    /// <summary>The map every machine shows: mode (-1: the room's park), its map choice, a change counter.</summary>
    public struct MapState : INetworkSerializeByMemcpy, IEquatable<MapState>
    {
        public int Mode;
        public int Choice;
        public int Token;

        public bool Equals(MapState other) => Mode == other.Mode && Choice == other.Choice && Token == other.Token;
        public override bool Equals(object obj) => obj is MapState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Mode, Choice, Token);
    }

    /// <summary>Server-authoritative match loop: Lobby, ([Loading], Countdown, Playing, RoundEnd)*, MatchEnd, Lobby.</summary>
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
        /// <summary>A round's end lasts at least this long so the round's show plays out before the vote opens.</summary>
        public const float RoundShowSeconds = 9f;
        float RoundEndSeconds => Mathf.Max(roundEndDuration, RoundShowSeconds);
        /// <summary>Minimum match end length; everyone pressing BACK TO THE ROOM ends it sooner.</summary>
        public const float MatchEndMinSeconds = 15f;
        float MatchEndSeconds => Mathf.Max(matchEndDuration, MatchEndMinSeconds);
        [SerializeField] float matchEndDuration = 8f;
        [Tooltip("Seconds the others get to load a map once the host has it; the round then starts without those still loading.")]
        [SerializeField] float mapLoadTimeout = 30f;

        readonly NetworkVariable<GameState> state = new(GameState.Lobby);
        readonly NetworkVariable<double> stateEndsAt = new();
        readonly NetworkVariable<double> roundEndsAt = new();
        readonly NetworkVariable<ulong> matchWinnerId = new(NoPlayer);
        // bit i: mode i is in the match's list
        readonly NetworkVariable<int> modeMask = new(~0);
        readonly NetworkVariable<MatchRules> rules = new();
        readonly NetworkVariable<int> currentMode = new(0);
        readonly NetworkVariable<int> roundNumber = new(0);
        readonly NetworkVariable<MapState> map = new(new MapState { Mode = -1 });
        readonly NetworkVariable<FixedString128Bytes> modeStatus = new();
        readonly NetworkVariable<RoundMutator> mutator = new();
        readonly NetworkVariable<bool> finalRound = new();
        // server: who plays the coming final, and how many finals ran in a row
        readonly List<ulong> finalists = new();
        int finalsPlayed;
        const int MaxFinals = 3;
        NetworkList<ulong> roundWinnerIds;
        // matchLog: a line a round ("R" + text), at the end the titles ("A" + title \t who \t what)
        NetworkList<FixedString128Bytes> matchLog;
        // server: each title's running total per player (by id, names kept for those who left)
        readonly Dictionary<string, (string unit, Dictionary<ulong, (string name, float value)> totals)> feats = new();
        // the round (and match end) already counted into this machine's stats
        int countedRound = -1, playedRound = -1;
        bool countedMatch;
        // player's points when the round began, and whether the match's XP counts yet
        int scoreBeforeRound;
        bool matchBegun;
        float statusRefreshTimer;
        readonly List<int> playlist = new();
        // server: the map scene that is up, the one asked for last, and whether the first is still on its way to the second
        string loadedScene, wantedScene;
        bool swappingScene, sceneSwapFailed;
        readonly HashSet<ulong> mapReady = new();
        float loadingSince;
        // server: when every machine had the map (-1: not yet), then the loading screen stays this long
        float everyoneLoadedAt = -1f;
        const float ShowLoadedFor = 0.7f;
        bool roundStaged;
        readonly List<NetworkPlayer> stagedPlayers = new();
        // map change still to report ready (-1: none)
        int reportToken = -1;
        // which map's assets memory holds, and the freeing of the previous map's (see FreeUnusedAssets)
        const float OldMapLeaveTimeout = 3f;
        string assetsMapKey;
        bool freeAssetsDue;
        Coroutine freeingAssets;
        bool lobbyPending;
        // server: still loading the park when the others were put in it
        readonly List<NetworkPlayer> lateForLobby = new();
        // too few have the map after this (s): back to the room
        const float MapLoadGiveUp = 120f;

        public GameState State => state.Value;
        public IReadOnlyList<GameMode> Modes => modes;
        public GameMode Mode => modes.Length > 0 ? modes[Mathf.Clamp(currentMode.Value, 0, modes.Length - 1)] : null;
        public bool IsModeEnabled(int index) => index >= 0 && index < modes.Length && index < 31 && (modeMask.Value & (1 << index)) != 0;
        public int EnabledModeCount => Enumerable.Range(0, modes.Length).Count(IsModeEnabled);
        public MatchRules Rules => rules.Value;
        public string ModeStatus => modeStatus.Value.ToString();
        public int PointsToWin => Rules.PointsValue(targetPoints);

        /// <summary>Match points for a round win (each member of the winning team).</summary>
        public const int WinPoints = 3;
        /// <summary>Points for second and third in a free-for-all round, never for last, so two players play for the win only.</summary>
        public static readonly int[] PlacePoints = { 2, 1 };
        public RoundMutator Mutator => mutator.Value;
        public bool IsFinalRound => finalRound.Value;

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

        public static string MutatorName(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".name") : string.Empty;

        public static string MutatorTitle(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".title") : string.Empty;

        public static readonly int MutatorCount = Enum.GetValues(typeof(RoundMutator)).Length - 1;

        public static string MutatorHint(RoundMutator value) =>
            MutatorKey(value) is { } key ? Loc.T(key + ".hint") : string.Empty;

        /// <summary>Catch-up is on and this player is two round wins or more behind the leader (stronger boost).</summary>
        public bool IsTrailing(NetworkPlayer player)
        {
            if (!player || !Rules.CatchUp || IsFinalRound || Players.Count < 2) return false;
            int best = 0;
            foreach (var p in Players) if (p && p.Score > best) best = p.Score;
            return best - player.Score >= 2 * WinPoints;
        }
        /// <summary>The 3-2-1 seconds; the mode's card is up before them.</summary>
        public float CountdownSeconds => countdownDuration;
        public float IntroSeconds => introDuration;
        public int RoundNumber => roundNumber.Value;
        public int MinPlayersToStart => minPlayersToStart;
        public Cars.ReadOnlyItems<NetworkPlayer> Players => NetworkPlayer.All;

        public bool LobbyLoading => State == GameState.Lobby && !string.IsNullOrEmpty(lobbyScene) && !MapLinks.IsReady(lobbyScene);

        public float StateTimeRemaining => RemainingUntil(stateEndsAt.Value);
        public float RoundTimeRemaining => RemainingUntil(roundEndsAt.Value);

        /// <summary>Seconds since this round's play began (0 outside it), on the server's clock so maps can run a timetable unsynced.</summary>
        public float RoundElapsed => IsSpawned && State == GameState.Playing
            ? Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - stateEndsAt.Value)) : 0f;

        public bool AllPlayersReady => Players.Count > 0 &&
            (SessionManager.Instance && SessionManager.Instance.Mode == SessionMode.Solo || Players.All(p => p.IsReady || p.IsBot));
        public bool CanStartMatch => State == GameState.Lobby && Players.Count >= minPlayersToStart && AllPlayersReady && EnabledModeCount > 0;

        /// <summary>The host's start button: everyone else is ready. Pressing it is the host's own ready.</summary>
        public bool HostCanStart => State == GameState.Lobby && Players.Count >= minPlayersToStart && EnabledModeCount > 0
            && (SessionManager.Instance && SessionManager.Instance.Mode == SessionMode.Solo || Players.All(p => p.IsReady || p.IsBot || p.IsHostPlayer));

        public NetworkPlayer MatchWinner => FindPlayer(matchWinnerId.Value);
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

        // server: who pressed BACK TO THE ROOM (the host's press ends the results at once)
        readonly HashSet<ulong> backToRoom = new();
        readonly NetworkVariable<int> backToRoomVotes = new();

        public int BackToRoomVotes => backToRoomVotes.Value;
        public int BackToRoomNeeded => Players.Count(p => p && !p.IsBot);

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
            // a spectator is not among those waited for
            if (!HumanOf(sender)) return;
            backToRoom.Add(sender);
            backToRoomVotes.Value = backToRoom.Count;
            if (backToRoom.Count >= BackToRoomNeeded) ReturnToLobby();
        }

        // who leaves takes their press along, and is waited for no longer
        void ForgetBackToRoom(NetworkPlayer gone)
        {
            if (State != GameState.MatchEnd || gone.IsBot) return;
            backToRoom.Remove(gone.OwnerClientId);
            backToRoomVotes.Value = backToRoom.Count;
            if (backToRoom.Count > 0 && backToRoom.Count >= Players.Count(p => p && p != gone && !p.IsBot)) ReturnToLobby();
        }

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

        public string LocalRecord { get; private set; } = string.Empty;
        /// <summary>This machine, a round with a record played: the mode and the local player's value (the leaderboards keep the best).</summary>
        public static event Action<GameMode, int> RecordPlayed;
        public int LocalRecordRound { get; private set; } = -1;

        /// <summary>At the match's end: its titles (what, who, how much).</summary>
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

        static string FeatTitle(string title) => Loc.Has(title) ? Loc.T(title) : title;

        // "7 featunit.sumo.knocks": amount plus unit, pluralised by the language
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
            MapPrep.Release();
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            state.OnValueChanged += OnStateChanged;
            map.OnValueChanged += OnMapChanged;
            if (IsServer) NetworkPlayer.Despawned += OnPlayerDespawned;
            if (NetworkManager.SceneManager != null) NetworkManager.SceneManager.OnSceneEvent += OnLoadSceneEvent;
            if (!GetComponent<ChaosDrone>()) gameObject.AddComponent<ChaosDrone>();
            if (!GetComponent<LeaderCrown>()) gameObject.AddComponent<LeaderCrown>();
            freeingAssets = null;
            ShowMapHere(map.Value);
            if (IsServer && State == GameState.Lobby)
            {
                RecallRoom();
                BeginLobby();
            }
        }

        public override void OnNetworkDespawn()
        {
            DailyChallenge.End();
            MapPrep.Release();
            state.OnValueChanged -= OnStateChanged;
            map.OnValueChanged -= OnMapChanged;
            NetworkPlayer.Despawned -= OnPlayerDespawned;
            NetworkPlayer.CarsCollided -= OnBountyCollision;
            bountyHooked = false;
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
            MapPrep.Tick();
            WarmRoundCars();
            WarmScuffs();
            ReportMapReady();
            TrackLoadProgress();
            CountForStats();
            ForgetLocalBet();
            ShareLocalRecord();
            CarParty.Cars.CarController.BouncyCrashes = Mutator == RoundMutator.BumperCars && State is GameState.Countdown or GameState.Playing;
            // keep the loading screen smooth (60 fps) by capping per-frame async upload time while a scene loads
            bool loadingNow = State == GameState.Loading || (State == GameState.Lobby && lobbyPending) || swappingScene || freeingAssets != null;
            var wantPriority = loadingNow ? ThreadPriority.Low : ThreadPriority.Normal;
            if (Application.backgroundLoadingPriority != wantPriority) Application.backgroundLoadingPriority = wantPriority;
            if (!IsServer) return;

            switch (State)
            {
                case GameState.Loading:
                    if (swappingScene) break;
                    if (sceneSwapFailed)
                    {
                        ReturnToLobby();
                        break;
                    }
                    if (EveryoneHasTheMap)
                    {
                        if (everyoneLoadedAt < 0f)
                        {
                            everyoneLoadedAt = Time.time;
                            // spawn and place every car behind the loading screen so everyone is already on the grid when 3-2-1 starts
                            StageRound(currentMode.Value);
                            playReadyDeadline.Value = ServerNow + ReadyWait;
                        }
                        // then wait for everyone's ENTER (the rules read), or start without the last ones after a while
                        float waited = Time.time - everyoneLoadedAt;
                        if (waited >= ShowLoadedFor && (EveryoneReadyToPlay || waited >= ReadyWait)) BeginRound(currentMode.Value);
                    }
                    else
                    {
                        if (everyoneLoadedAt >= 0f) playReadyDeadline.Value = -1.0;
                        everyoneLoadedAt = -1f;
                        float loadingFor = Time.time - loadingSince;
                        if (loadingFor > mapLoadTimeout && EnoughHaveTheMap)
                        {
                            Debug.LogWarning($"[CarParty] Round starts without {MissingTheMap()}: map not loaded after {loadingFor:0} s");
                            BeginRound(currentMode.Value);
                        }
                        else if (loadingFor > MapLoadGiveUp)
                        {
                            Debug.LogWarning($"[CarParty] Back to the room, map not loaded after {loadingFor:0} s by {MissingTheMap()}");
                            ReturnToLobby();
                        }
                    }
                    break;

                case GameState.Lobby:
                    if (lobbyPending)
                    {
                        if (!swappingScene && MapLinks.IsReady(lobbyScene)
                            && (EveryoneHasTheMap || Time.time - loadingSince > mapLoadTimeout)) PlaceInLobby();
                        break;
                    }
                    PlaceLateInLobby();
                    RespawnFallenCars();
                    if (IsPractice && DailyChallenge.Pending) DailyChallenge.SetUpRoom(this);
                    if (IsHost && StartKeyPressed()) HostStart();
                    break;

                case GameState.Countdown:
                    RefreshStatus();
                    if (StateTimeRemaining <= 0f) BeginPlaying();
                    break;

                case GameState.Playing:
                    Mode.TrackPlacings(Time.deltaTime);
                    Mode.Tick(Time.deltaTime);
                    TickChaos();
                    TickBounty();
                    // a mode that cut its clock short: the shown clock follows it
                    if (RoundTimeRemaining - Mode.TimeRemaining > 0.5f) roundEndsAt.Value = ServerNow + Mode.TimeRemaining;
                    RefreshStatus();
                    if (Mode.IsRoundOver) EndRound();
                    break;

                case GameState.RoundEnd:
                    if (vote.Value.Active) TickVote();
                    if (StateTimeRemaining > 0f) break;
                    if (matchWinnerId.Value != NoPlayer)
                    {
                        LogAwards();
                        OwnCarsBack();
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
            if (CarParty.Cars.CarInput.Blocked) return false;
            // Start key is rebindable; the pad's Start belongs to the menu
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

        /// <summary>Start from the host's own button or key: no separate ready press first.</summary>
        public void HostStart()
        {
            if (!IsServer || !HostCanStart) return;
            foreach (var p in Players)
                if (p.IsHostPlayer) p.SetReady(true);
            RequestStartMatch();
        }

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

        public void RequestEndMatch()
        {
            if (!IsServer || State == GameState.Lobby) return;
            ReturnToLobby();
        }

        public void ToggleMode(int index)
        {
            if (!IsServer || State != GameState.Lobby || index < 0 || index >= modes.Length || index >= 31) return;
            modeMask.Value ^= 1 << index;
            RememberRoom();
        }

        public void SetAllModes(bool enabled)
        {
            if (!IsServer || State != GameState.Lobby) return;
            modeMask.Value = enabled ? ~0 : 0;
            RememberRoom();
        }

        public void SetRandomModes(int count)
        {
            if (!IsServer || State != GameState.Lobby) return;
            int total = Mathf.Min(modes.Length, 31);
            int mask = 0;
            foreach (int i in Enumerable.Range(0, total).OrderBy(_ => UnityEngine.Random.value).Take(Mathf.Clamp(count, 1, total)))
                mask |= 1 << i;
            modeMask.Value = mask;
            RememberRoom();
        }

        // the daily run sets its own room up, and leaves the player's as it was
        static bool KeepsRoom => !RoomSetup.Off && !Application.isBatchMode && !DailyChallenge.Active;

        RoomSetup.ModeInfo[] ModeInfos() => modes.Take(31).Select(m => new RoomSetup.ModeInfo(m ? m.GetType().Name : string.Empty,
            Enumerable.Range(0, MapOptions(m)).Select(i => m.MapOptionKey(i)).ToArray())).ToArray();

        void RememberRoom()
        {
            if (KeepsRoom) RoomSetup.Store(IsPractice, RoomSetup.Write(ModeInfos(), modeMask.Value, mapPicks, rules.Value));
        }

        // server: the modes, maps and rules of the host's last room
        void RecallRoom()
        {
            if (!KeepsRoom || !RoomSetup.Read(RoomSetup.Stored(IsPractice), ModeInfos(), out int mask, out var picks, out var saved)) return;
            modeMask.Value = mask;
            rules.Value = saved;
            MakeMapPicks();
            Array.Copy(picks, mapPicks, picks.Length);
        }

        static bool IsPractice => SessionManager.Instance && SessionManager.Instance.IsPractice;

        public void SelectMode(int index)
        {
            if (!IsServer || State != GameState.Lobby || index < 0 || index >= modes.Length || index >= 31) return;
            modeMask.Value = 1 << index;
        }

        // host: bit i of mapPicks[mode]: only these maps of the mode come up (0: any), and the one it had last
        int[] mapPicks = Array.Empty<int>(), lastMapPick = Array.Empty<int>();

        static int MapOptions(GameMode mode) => mode ? Mathf.Min(mode.MapOptionCount, 31) : 0;

        /// <summary>Host: the maps picked for mode <paramref name="mode"/> in the room, a bit each (0: any of them).</summary>
        public int MapPickMask(int mode) => mode >= 0 && mode < mapPicks.Length ? mapPicks[mode] : 0;

        /// <summary>Host, in the room: map <paramref name="option"/> of the mode in or out of its picks (below 0: any map again).</summary>
        public void ToggleMapPick(int mode, int option)
        {
            if (!IsServer || State != GameState.Lobby || mode < 0 || mode >= modes.Length) return;
            int count = MapOptions(modes[mode]);
            if (option >= count) return;
            MakeMapPicks();
            int all = (1 << count) - 1;
            int mask = option < 0 ? 0 : (mapPicks[mode] ^ (1 << option)) & all;
            mapPicks[mode] = mask == all ? 0 : mask;
            RememberRoom();
        }

        void MakeMapPicks()
        {
            if (mapPicks.Length == modes.Length) return;
            mapPicks = new int[modes.Length];
            lastMapPick = Enumerable.Repeat(-1, modes.Length).ToArray();
        }

        int PickMapChoice(int pick)
        {
            var mode = modes[pick];
            int count = MapOptions(mode);
            int mask = MapPickMask(pick) & ((1 << count) - 1);
            if (mask == 0) return mode.PickMapChoice();
            var allowed = Enumerable.Range(0, count).Where(i => (mask & (1 << i)) != 0).ToList();
            if (allowed.Count > 1) allowed.Remove(lastMapPick[pick]);
            int option = allowed[UnityEngine.Random.Range(0, allowed.Count)];
            lastMapPick[pick] = option;
            return mode.MapChoiceForOption(option);
        }

        public void SetRules(MatchRules value)
        {
            if (!IsServer || State != GameState.Lobby || value.Equals(rules.Value)) return;
            rules.Value = value;
            RememberRoom();
        }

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
            // a burst of confetti over the spot: a win was only heard before, now it is seen too
            for (int i = 0; i < CelebrationScraps; i++)
            {
                var up = Vector3.up * UnityEngine.Random.Range(7f, 11f) + UnityEngine.Random.insideUnitSphere * 4f;
                if (!Fx.FxBursts.Confetti(position + Vector3.up * 1.5f, up, 0.8f, CelebrationColours[i % CelebrationColours.Length])) break;
            }
        }

        const int CelebrationScraps = 70;
        static readonly Color[] CelebrationColours =
        {
            new(1f, 0.82f, 0.1f), new(0.95f, 0.2f, 0.25f), new(0.2f, 0.6f, 1f), new(0.3f, 0.85f, 0.35f), Color.white,
        };

        public Pose GetSpawnPose(int slot)
        {
            if (lobbySpawnPoints.Length > 0)
            {
                var spawn = lobbySpawnPoints[Mathf.Abs(slot) % lobbySpawnPoints.Length];
                return new Pose(spawn.position, spawn.rotation);
            }
            return modes.Length > 0 ? modes[0].GetSpawnPose(slot) : new Pose(Vector3.up * 2f, Quaternion.identity);
        }

        public Pose GetArenaSpawnPose(int slot) => Mode ? Mode.GetSpawnPose(slot) : GetSpawnPose(slot);

        // server: points of players who left mid-match, by NetworkPlayer.SettingsKey, for a rejoin
        readonly Dictionary<string, int> leftScores = new();

        public void OnPlayerSpawned(NetworkPlayer player)
        {
            // a spectator has no car in the world; it films with the studio camera
            if (player.IsSpectator)
            {
                player.SetReady(false);
                player.SetInWorld(false);
                player.SetInputEnabled(false);
                return;
            }
            // while a map or the park loads everyone is parked out of the world; joined mid-match: spectate until the next round, on 0 points
            bool midMatch = State != GameState.Lobby;
            player.SetInWorld(!midMatch && !(State == GameState.Lobby && lobbyPending));
            player.SetReady(false);
            PlaceAtSpawn(player, arena: midMatch);
            player.SetInputEnabled(State == GameState.Lobby);
            if (midMatch && player.IsSpawned) JoinedMidMatchRpc(player.DisplayName);
            if (midMatch && !player.IsBot && leftScores.Remove(player.SettingsKey, out int kept)) player.SetScore(kept);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void JoinedMidMatchRpc(FixedString64Bytes name)
        {
            RoomChat.AddNotice(Loc.T("gm.joined", ("player", name.ToString())));
        }

        public void OnRespawnRequested(NetworkPlayer player)
        {
            if (!player) return;
            if (State == GameState.Lobby) PlaceAtSpawn(player, arena: false);
            else if (State == GameState.Playing) Mode.OnRespawnRequested(player);
            else return;
            player.StartRespawnGhost();
        }

        void StartRound()
        {
            // a tie at the target: the tied play it off; a finalist who left is out, one left alone wins unplayed
            finalists.RemoveAll(id => !FindPlayer(id));
            if (finalists.Count == 1)
            {
                var alone = FindPlayer(finalists[0]);
                finalists.Clear();
                alone.SetScore(alone.Score + 1);
                matchWinnerId.Value = alone.NetworkObjectId;
                LogAwards();
                OwnCarsBack();
                SetState(GameState.MatchEnd, MatchEndSeconds);
                return;
            }
            int final = finalists.Count > 0 ? FinalModeIndex() : -1;
            finalRound.Value = final >= 0;
            int voted = final >= 0 ? -1 : TakeVotedMode();
            int pick = final >= 0 ? final : voted >= 0 ? voted : PickMode();
            int choice = PickMapChoice(pick);
            bool inPark = !string.IsNullOrEmpty(lobbyScene) && loadedScene == lobbyScene;
            if (modes[pick].MapKeyFor(choice) != ShownMapKey || inPark)
            {
                BeginLoading(pick, choice);
                return;
            }
            // the map stays up: so does its hour, which the others already show
            if (map.Value.Mode == pick && modes[pick].HourOf(choice) != Fx.MapHour.Own) choice = map.Value.Choice;
            modes[pick].SetMapChoice(choice);
            BeginRound(pick);
        }

        void StageRound(int pick)
        {
            if (roundStaged) return;
            roundStaged = true;
            currentMode.Value = pick;
            mutator.Value = PickMutator();
            ClearBounty();
            bets.Clear();
            Mode.PrepareRound();
            int sameCar = IsPractice && DailyChallenge.Applies(Mode) ? DailyChallenge.Running.Car
                : mutator.Value == RoundMutator.SameCar ? RandomCarModel() : -1;
            stagedPlayers.Clear();
            foreach (var p in Players)
            {
                // still loading the map: no ground under it yet, so it sits this round out
                bool plays = HasTheMap(p) && (!finalRound.Value || finalists.Contains(p.NetworkObjectId));
                p.SetInWorld(plays);
                p.SetBadge(string.Empty);
                p.SetModeValue(0);
                p.ClearLaps();
                p.SetTeamColor();
                p.SetModelOverride(sameCar);
                p.SetHandlingBoost(false);
                p.SetWear();
                p.SetSpeedHelp();
                p.SetBurning(false);
                PlaceAtSpawn(p, arena: true, freshStart: true);
                p.SetInputEnabled(false);
                if (plays) stagedPlayers.Add(p);
            }
            Mode.StagePlayers(stagedPlayers);
        }

        // the podium shows everyone in the car they chose
        void OwnCarsBack()
        {
            if (!Mode || !Mode.DressesPlayers) return;
            foreach (var p in Players)
            {
                p.SetTeamColor();
                p.SetModelOverride();
            }
        }

        void BeginRound(int pick)
        {
            if (!roundStaged) StageRound(pick);
            roundStaged = false;
            stagedPlayers.RemoveAll(p => !p);
            Mode.BeginRound(stagedPlayers);
            Mode.ResetPlacings();
            Mode.ScaleRoundTime(Rules.RoundTimeScale);
            RefreshStatus(force: true);
            roundNumber.Value++;
            SetState(GameState.Countdown, introDuration + countdownDuration);
        }

        void NoteRound(List<NetworkPlayer> winners)
        {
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
                if (roundFeatsLogged++ < MaxRoundFeats)
                    AddLog("F" + $"{roundNumber.Value}\t{title}\t{player.DisplayName}\t{value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} {unit}");
            }
        }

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
            // a fixed string holds 125 bytes of UTF-8: longer lines are cut, never thrown
            while (System.Text.Encoding.UTF8.GetByteCount(line) > FixedString128Bytes.UTF8MaxLengthInBytes) line = line.Substring(0, line.Length - 1);
            matchLog.Add(new FixedString128Bytes(line));
        }

        // half a second into a round's (or the match's) end the results are in: add them to this machine's stats and XP
        void CountForStats()
        {
            var local = NetworkPlayer.Local;
            if (!local || local.IsBot) return;
            if (State != GameState.Lobby && !matchBegun)
            {
                matchBegun = true;
                Progression.BeginMatch();
            }
            if (State == GameState.Playing && local.IsInWorld)
            {
                playedRound = roundNumber.Value;
                scoreBeforeRound = local.Score;
            }
            if (State == GameState.RoundEnd && countedRound != roundNumber.Value && StateTimeRemaining < RoundEndSeconds - 0.5f)
            {
                countedRound = roundNumber.Value;
                if (playedRound == roundNumber.Value)
                {
                    PlayerStats.AddRound(RoundWinners.Contains(local));
                    if (Mode) PlayerStats.AddModeRound(Mode.GetType().Name, RoundWinners.Contains(local));
                    Progression.Add("progress.reason.rounds", Progression.RoundXp);
                    int points = local.Score - scoreBeforeRound;
                    if (points > 0) Progression.Add("progress.reason.points", points * Progression.PointXp);
                    bool daily = IsPractice && DailyChallenge.Applies(Mode);
                    if (daily)
                    {
                        int run = Mode.RecordValue(local);
                        if (DailyChallenge.Offer(run))
                            RoomChat.AddNotice(Loc.T("gm.daily.best", ("value", Mode.FormatRecord(run))));
                    }
                    // a daily run's twist would make the lasting record unfair
                    if (Mode && !string.IsNullOrEmpty(Mode.RecordKey) && !(daily && Mutator != RoundMutator.None))
                    {
                        int value = Mode.RecordValue(local);
                        string shown = Mode.FormatRecord(value);
                        RecordPlayed?.Invoke(Mode, value);
                        if (PlayerStats.OfferRecord(Mode.RecordKey, $"{Mode.RecordName}: {shown}", value, Mode.RecordLowerIsBetter))
                        {
                            LocalRecord = $"{Mode.RecordName}: {shown}";
                            LocalRecordRound = roundNumber.Value;
                            RoomChat.AddNotice(Loc.T("gm.record", ("record", Mode.RecordName), ("value", shown), ("unit", string.Empty)));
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
                PlayerStats.AddTitles(titles);
                if (titles > 0) Progression.Add("progress.reason.titles", titles * Progression.TitleXp);
            }
            if (State == GameState.Lobby)
            {
                countedMatch = false;
                matchBegun = false;
                countedRound = playedRound = -1;
            }
        }

        // twist from the host's setting, never in a final nor in a mode it would spoil (dyno rollers, drift king setup)
        RoundMutator lastMutator;

        RoundMutator PickMutator()
        {
            twistBy.Value = default;
            // the daily run has its own twist, practice or not
            if (IsPractice && DailyChallenge.Applies(Mode)) return DailyChallenge.Running.Twist;
            if (finalRound.Value || !Mode || !Mode.AllowsMutators || IsPractice) return RoundMutator.None;
            // the revenge picked in the last vote comes first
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
            bool skipLast = lastMutator != RoundMutator.None && MutatorCount > 1;
            var pick = (RoundMutator)UnityEngine.Random.Range(1, MutatorCount + (skipLast ? 0 : 1));
            if (skipLast && pick >= lastMutator) pick++;
            lastMutator = pick;
            return pick;
        }

        static int RandomCarModel()
        {
            var visuals = FindAnyObjectByType<CarParty.Cars.CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (!library) return -1;
            var choices = Enumerable.Range(0, library.Count).Where(library.IsSelectable).ToList();
            return choices.Count > 0 ? choices[UnityEngine.Random.Range(0, choices.Count)] : -1;
        }

        int FinalModeIndex()
        {
            foreach (var type in new[] { typeof(SumoMode), typeof(TronMode), typeof(DerbyMode) })
                for (int i = 0; i < modes.Length; i++)
                    if (modes[i] && modes[i].GetType() == type) return i;
            return -1;
        }

        int PickMode()
        {
            var enabled = Enumerable.Range(0, modes.Length).Where(IsModeEnabled).ToList();
            if (enabled.Count == 0) return Mathf.Clamp(currentMode.Value, 0, Mathf.Max(0, modes.Length - 1));
            RefillPlaylist(enabled);
            int pick = playlist[0];
            playlist.RemoveAt(0);
            return pick;
        }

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
            bool teams = Mode.PlaysInTeams;
            Mode.TrackPlacings(0f);
            ClearChaos();
            var winners = Mode.EndRound();
            NoteRound(winners);
            PayBets(winners);
            RefreshStatus(force: true);
            roundWinnerIds.Clear();
            foreach (var winner in winners)
            {
                winner.SetScore(winner.Score + WinPoints);
                roundWinnerIds.Add(winner.NetworkObjectId);
            }
            if (winners.Count > 0) AddLog("W" + string.Join(",", winners.Where(w => w).Select(w => w.NetworkObjectId)));
            ScorePlaces(winners, teams);
            SetInputEnabled(false);

            foreach (var p in Players)
            {
                if (!p || !p.IsBot) continue;
                if (winners.Contains(p)) p.SendEmote(UnityEngine.Random.value < 0.5f ? 0 : 3);
                else if (UnityEngine.Random.value < 0.3f) p.SendEmote(2);
            }

            var standings = Players.Select(p => (player: p, score: p.Score)).ToList();
            int best = standings.Count > 0 ? standings.Max(s => s.score) : 0;
            var leaders = standings.Where(s => s.score == best).ToList();
            bool reached = best >= PointsToWin && leaders.Count > 0;
            // several at the target at once: a final between them (repeats if level, a few times) unless finals are off
            bool teamWin = teams && leaders.All(l => winners.Contains(l.player));
            finalists.Clear();
            if (reached && leaders.Count > 1 && !teamWin && !Rules.NoFinal && finalsPlayed < MaxFinals && FinalModeIndex() >= 0)
            {
                finalists.AddRange(leaders.Select(l => l.player.NetworkObjectId));
                finalsPlayed++;
                reached = false;
            }
            // practice has no match to win: rounds go on until the room is left
            if (IsPractice) reached = false;
            // a team's round win scores for all its players, so they reach the target together and are all champions
            matchWinnerId.Value = reached ? leaders[0].player.NetworkObjectId : NoPlayer;

            SetState(GameState.RoundEnd, RoundEndSeconds);
        }

        // second and third place's points in a free-for-all with a winner; a tie shares the place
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
                int place = winners.Count + 1 + ahead;
                // the last place and a tie reaching down to it score nothing
                if (ahead >= PlacePoints.Length || place + level - 1 >= played.Count) continue;
                player.SetScore(player.Score + PlacePoints[ahead]);
            }
        }

        void ReturnToLobby()
        {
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
                p.ClearLaps();
                p.SetTeamColor();
                p.SetModelOverride();
                p.SetHandlingBoost(false);
                p.SetWear();
                p.SetSpeedHelp();
                p.SetBurning(false);
            }
            SetInputEnabled(true);
            SetState(GameState.Lobby, 0f);
            BeginLobby();
        }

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

        void PlaceInLobby()
        {
            lobbyPending = false;
            lateForLobby.Clear();
            foreach (var p in Players)
            {
                if (string.IsNullOrEmpty(lobbyScene) || HasTheMap(p)) PutInLobby(p);
                else lateForLobby.Add(p);
            }
        }

        void PutInLobby(NetworkPlayer player)
        {
            player.SetInWorld(true);
            PlaceAtSpawn(player, arena: false, freshStart: true);
        }

        void PlaceLateInLobby()
        {
            for (int i = lateForLobby.Count - 1; i >= 0; i--)
            {
                var p = lateForLobby[i];
                if (p && !HasTheMap(p)) continue;
                lateForLobby.RemoveAt(i);
                if (p && !p.IsSpectator) PutInLobby(p);
            }
        }

        string ShownMapKey => map.Value.Mode >= 0 && map.Value.Mode < modes.Length ? modes[map.Value.Mode].MapKeyFor(map.Value.Choice) : string.Empty;

        void BeginLoading(int pick, int choice)
        {
            currentMode.Value = pick;
            lobbyPending = false;
            modes[pick].SetMapChoice(choice);
            foreach (var p in Players)
            {
                p.SetInputEnabled(false);
                p.SetInWorld(false);
            }
            mapReady.Clear();
            ResetPlayReady();
            loadingSince = Time.time;
            everyoneLoadedAt = -1f;
            roundStaged = false;
            map.Value = new MapState { Mode = pick, Choice = choice, Token = map.Value.Token + 1 };
            SetState(GameState.Loading, 0f);
            SwapMapScene(modes[pick].MapScene);
        }

        bool EveryoneHasTheMap => NetworkManager.ConnectedClientsIds.All(mapReady.Contains);

        // a bot's car is the host's
        bool HasTheMap(NetworkPlayer player) => mapReady.Contains(player.OwnerClientId);

        // the host, and somebody to play against (unless there is only one player)
        bool EnoughHaveTheMap => mapReady.Contains(NetworkManager.ServerClientId)
            && Players.Count(p => p && HasTheMap(p) && (!finalRound.Value || finalists.Contains(p.NetworkObjectId))) >= Mathf.Min(2, Players.Count);

        string MissingTheMap() => string.Join(", ", NetworkManager.ConnectedClientsIds.Where(id => !mapReady.Contains(id)).Select(id => "client " + id));

        void SwapMapScene(string scene)
        {
            wantedScene = scene;
            sceneSwapFailed = false;
            // one under way finishes its step, then goes for the new scene: cut short, it lost track of what was loaded
            if (swappingScene || SessionEnding) return;
            swappingScene = true;
            StartCoroutine(SwapMapSceneRoutine());
        }

        // no scene event may start while the session closes (NGO throws on a missing AsyncOperation then)
        bool SessionEnding => !NetworkManager || NetworkManager.ShutdownInProgress || !NetworkManager.IsListening;

        IEnumerator SwapMapSceneRoutine()
        {
            var scenes = NetworkManager.SceneManager;
            string unloaded = null;
            float slowAt = Time.realtimeSinceStartup + SlowSwap;
            while (!SessionEnding && scenes != null && (loadedScene ?? string.Empty) != (wantedScene ?? string.Empty))
            {
                bool leaving = !string.IsNullOrEmpty(loadedScene);
                string scene = leaving ? loadedScene : wantedScene;
                var old = leaving ? UnityEngine.SceneManagement.SceneManager.GetSceneByName(scene) : default;
                var status = !leaving ? scenes.LoadScene(scene, UnityEngine.SceneManagement.LoadSceneMode.Additive)
                    : old.isLoaded ? scenes.UnloadScene(old) : SceneEventProgressStatus.SceneNotLoaded;

                // somebody is still at the last scene: Netcode takes the next one only when all are done (or after its own timeout)
                if (status == SceneEventProgressStatus.SceneEventInProgress)
                {
                    if (Time.realtimeSinceStartup > slowAt)
                    {
                        slowAt = float.PositiveInfinity;
                        Debug.LogWarning($"[CarParty] Map {wantedScene} waits: a player is still loading or leaving the last one");
                    }
                    yield return null;
                    continue;
                }
                if (status != SceneEventProgressStatus.Started) Debug.LogWarning($"[CarParty] Map {scene} not {(leaving ? "unloaded" : "loaded")}: {status}");

                if (leaving)
                {
                    while (!SessionEnding && old.isLoaded && status == SceneEventProgressStatus.Started) yield return null;
                    loadedScene = null;
                    unloaded = scene;
                    continue;
                }
                if (status != SceneEventProgressStatus.Started)
                {
                    sceneSwapFailed = true;
                    break;
                }
                loadedScene = scene;
                // left and wanted again: some may have reported the old copy as ready, so everyone is asked anew
                if (unloaded == scene && wantedScene == scene)
                {
                    mapReady.Clear();
                    var again = map.Value;
                    again.Token++;
                    map.Value = again;
                }
                while (!SessionEnding && !MapLinks.IsReady(scene)) yield return null;
            }
            // the others' time to load counts from here
            loadingSince = Time.time;
            swappingScene = false;
        }

        const float SlowSwap = 15f;

        // shows the map of the mode now played on, takes down other maps' arenas, owes the host a ready
        void OnMapChanged(MapState previous, MapState current) => ShowMapHere(current);

        void ShowMapHere(MapState state)
        {
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            if (mode) mode.SetMapChoice(state.Choice);
            Fx.MapHours.Shown = mode ? mode.HourOf(state.Choice) : Fx.MapHour.Own;
            string key = mode ? mode.MapKey : string.Empty;
            foreach (var m in modes) if (m && m.MapShown && m.MapKey != key) m.HideMap();
            if (key != assetsMapKey)
            {
                assetsMapKey = key;
                if (PartyArt.Instance) PartyArt.Instance.ReleaseModels();
                Cars.CarLodTable.Release();
                Cars.CarVisuals.ForgetWheels();
                freeAssetsDue = true;
            }
            if (mode) mode.ShowMap();
            MapPrep.Begin(mode ? mode.MapScene : lobbyScene);
            reportToken = state.Token;
        }

        // frees the old map's assets behind the loading screen; unloading an additive scene does not
        IEnumerator FreeUnusedAssets(string scene)
        {
            int scenesLeft = string.IsNullOrEmpty(scene) ? 1 : 2;
            float until = Time.realtimeSinceStartup + OldMapLeaveTimeout;
            while (UnityEngine.SceneManagement.SceneManager.sceneCount > scenesLeft && Time.realtimeSinceStartup < until)
                yield return null;
            yield return null;
            Cars.CarDamage.ForgetGoneMeshes();
            freeAssetsOp = Resources.UnloadUnusedAssets();
            yield return freeAssetsOp;
            freeAssetsOp = null;
            freeingAssets = null;
        }

        void ReportMapReady()
        {
            var state = map.Value;
            if (reportToken < 0 || reportToken != state.Token) return;
            var mode = state.Mode >= 0 && state.Mode < modes.Length ? modes[state.Mode] : null;
            string scene = mode ? mode.MapScene : lobbyScene;
            if (!string.IsNullOrEmpty(scene) && !MapLinks.IsReady(scene)) return;
            // ready only once the old map left memory, so its hitch stays behind the loading screen
            if (freeAssetsDue)
            {
                freeAssetsDue = false;
                freeingAssets = StartCoroutine(FreeUnusedAssets(scene));
            }
            if (freeingAssets != null) return;
            reportToken = -1;
            MapReadyRpc(state.Token);
        }

        int[] roundCars;
        int roundCarsToken = -1;

        // the wheels of the cars the round will put players in, while the loading screen is still up
        void WarmRoundCars()
        {
            if (State != GameState.Loading || reportToken >= 0) return;
            if (roundCarsToken != map.Value.Token)
            {
                roundCarsToken = map.Value.Token;
                roundCars = Mode ? Mode.RoundCars.ToArray() : Array.Empty<int>();
            }
            if (roundCars.Length == 0) return;
            foreach (var p in Players)
                foreach (int car in roundCars)
                    if (p && !p.WarmModel(car)) return;
            roundCars = Array.Empty<int>();
        }

        // each paint's scuff picture is coloured in here, one a frame, not in the frame of its first scrape
        void WarmScuffs()
        {
            if (State != GameState.Loading) return;
            foreach (var p in Players)
                if (p && Impact.ScuffDecals.Warm(p.Color)) return;
        }

        [Rpc(SendTo.Server)]
        void MapReadyRpc(int token, RpcParams rpcParams = default)
        {
            if (token == map.Value.Token) mapReady.Add(rpcParams.Receive.SenderClientId);
        }

        void OnPlayerDespawned(NetworkPlayer player)
        {
            if (!IsServer || State == GameState.Lobby || SessionEnding) return;
            if (State != GameState.Loading) Mode.OnPlayerLeft(player);
            if (!player.IsBot && player.Score > 0) leftScores[player.SettingsKey] = player.Score;
            if (Players.Count(p => p != player) < minPlayersToStart) ReturnToLobby();
            else ForgetBackToRoom(player);
        }

        void RespawnFallenCars()
        {
            foreach (var p in Players)
                if (p.IsInWorld && p.transform.position.y < lobbyRespawnHeight && !p.TeleportPending)
                    PlaceAtSpawn(p, arena: false);
        }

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

        public static NetworkPlayer FindPlayer(ulong objectId)
        {
            if (objectId == NoPlayer) return null;
            foreach (var p in NetworkPlayer.All)
                if (p.NetworkObjectId == objectId) return p;
            return null;
        }
    }
}
