using System;
using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Base class for a party mini-game. Rules run on the host only: the GameManager calls BeginRound when
    /// the countdown starts, Tick every frame while playing, and EndRound once IsRoundOver is true.
    /// Change what clients see through NetworkPlayer's server API (SetInWorld, Teleport, SetBadge,
    /// SetModeValue, ...) and <see cref="Status"/>, which the GameManager replicates for the HUD.
    /// Client-side presentation can read <see cref="DescribeForPlayer"/> and the replicated player state.
    /// <para>The HUD (UI_HUD_PLAN 10, task H-01): a mode hands the HUD <b>data</b>, not text - <see cref="HudLayout"/>,
    /// <see cref="HudRank"/>, <see cref="FillHudObjective"/>, <see cref="FillHudPersonal"/>, <see cref="FillHudSlots"/>,
    /// <see cref="FillHudArrows"/>, <see cref="HudCenter"/> - worked out on every machine from replicated state, so each
    /// draws it in its own language and nothing of it is sent. The text members (Status, DescribeForPlayer,
    /// CenterText) stay as the fallback of modes not moved yet (<see cref="HudArchetype.Legacy"/>).</para>
    /// </summary>
    public abstract class GameMode : MonoBehaviour
    {
        [SerializeField] protected float roundTimeLimit = 90f;
        [Tooltip("Round start positions, indexed by player slot.")]
        [SerializeField] protected Transform[] spawnPoints = Array.Empty<Transform>();
        [Tooltip("The scene (Scenes/Maps) holding this mode's map, loaded with its round and unloaded after it; empty: " +
                 "the map is always there (the Playground's own) or built in code (BuildMap).")]
        [SerializeField] string mapScene = string.Empty;
        [Tooltip("The scenes (Scenes/Maps) this mode's map is one of - a sumo island, a race track each: the host picks " +
                 "one for every round before loading it, never the same twice in a row while there are others. " +
                 "Empty: mapScene.")]
        [SerializeField] string[] mapScenes = Array.Empty<string>();

        // Which of mapScenes this round is on (every machine, from the GameManager's map state), and the host's last.
        int mapChoice, lastMapChoice = -1;

        /// <summary>The scene holding this mode's map (this round's, of several), or empty (see <see cref="MapKey"/>).</summary>
        public string MapScene => SceneFor(mapChoice);

        /// <summary>
        /// Which map this mode plays on, for loading it only when needed: its scene's name (modes on the same scene
        /// share it: sumo and the crown on an island, the two races on a track), "code:Type" for an arena built in
        /// code, empty for none.
        /// </summary>
        public string MapKey => MapKeyFor(mapChoice);

        /// <summary>The <see cref="MapKey"/> this mode would have on its map number <paramref name="choice"/>.</summary>
        public string MapKeyFor(int choice)
        {
            string scene = SceneFor(choice);
            if (!string.IsNullOrEmpty(scene)) return scene;
            if (!BuildsMap) return string.Empty;
            // A mode with several arenas built in code: each its own key, so another one is loaded (built) in its turn.
            int layout = CodeMapCount > 1 ? Mathf.Abs(choice) % CodeMapCount : 0;
            return "code:" + GetType().Name + (layout > 0 ? "#" + layout : string.Empty);
        }

        /// <summary>
        /// How many arenas this mode builds in code (its <see cref="MapChoice"/> picks one, see the bomb's): 1 for one.
        /// </summary>
        protected virtual int CodeMapCount => 1;

        // A mode building its own arena loads no scene, whatever an older build of the Playground left in its fields -
        // unless it builds onto one (the dyno's stations in its baked workshop).
        string SceneFor(int choice) => BuildsMap && !BuildsOverSceneFor(choice) ? string.Empty
            : mapScenes.Length > 0 ? mapScenes[Mathf.Clamp(SceneIndexFor(choice), 0, mapScenes.Length - 1)] : mapScene;

        /// <summary>
        /// Which of mapScenes a map choice is on: the choice itself, unless a mode packs more into its number (the drift
        /// mode's night, see DriftMode.PickMapChoice).
        /// </summary>
        protected virtual int SceneIndexFor(int choice) => choice;

        /// <summary>How many scenes this mode's map is one of (mapScenes; 0 for a single mapScene).</summary>
        protected int MapSceneCount => mapScenes.Length;

        /// <summary>The scene of map number <paramref name="index"/> of mapScenes (the single mapScene when there are none).</summary>
        protected string MapSceneAt(int index) => mapScenes.Length > 0 ? mapScenes[Mathf.Clamp(index, 0, mapScenes.Length - 1)] : mapScene;

        /// <summary>Host, before a round: which of its maps it is played on (another than last time where it can).</summary>
        public virtual int PickMapChoice()
        {
            if (mapScenes.Length <= 1) return 0;
            bool skipLast = lastMapChoice >= 0 && lastMapChoice < mapScenes.Length;
            int pick = UnityEngine.Random.Range(0, mapScenes.Length - (skipLast ? 1 : 0));
            if (skipLast && pick >= lastMapChoice) pick++; // every one but the last, alike
            lastMapChoice = pick;
            return pick;
        }

        /// <summary>Every machine: this round is on map number <paramref name="choice"/> (see <see cref="PickMapChoice"/>).</summary>
        public void SetMapChoice(int choice) => mapChoice = choice;

        /// <summary>Every machine: the map number this round is on, as the host picked it.</summary>
        protected int MapChoice => mapChoice;

        /// <summary>This mode builds its own arena in code when its map is shown (<see cref="BuildMap"/>).</summary>
        protected virtual bool BuildsMap => false;

        /// <summary>
        /// What <see cref="BuildMap"/> builds goes into this mode's map scene (loaded first), not instead of it: the scene
        /// is still loaded although the mode builds in code.
        /// </summary>
        protected virtual bool BuildsOverScene => false;

        /// <summary>
        /// <see cref="BuildsOverScene"/> for map number <paramref name="choice"/>, for a mode where some of its maps have a
        /// scene and some do not (asked before the round's choice is set, so it must go by the number it is given).
        /// </summary>
        protected virtual bool BuildsOverSceneFor(int choice) => BuildsOverScene;

        /// <summary>
        /// A map scene is set in the fields (mapScene / mapScenes), whatever <see cref="BuildsMap"/> says - for a mode that
        /// builds its arena only when it has no scene (asking <see cref="MapScene"/> from BuildsMap would go round forever).
        /// </summary>
        protected bool HasMapSceneSet => !string.IsNullOrEmpty(mapScene) || mapScenes.Length > 0;

        /// <summary>Any machine: the arena built in code is up now.</summary>
        public bool MapShown { get; private set; }

        /// <summary>Any machine, when this mode's map is to be played on: builds an arena made in code.</summary>
        public void ShowMap()
        {
            if (!BuildsMap) return;
            // Up already: the same arena stays; another of this mode's arenas (a new map choice) is built in its place.
            if (MapShown && shownKey == MapKey) return;
            if (MapShown) HideMap();
            MapShown = true;
            shownKey = MapKey;
            BuildMap();
        }

        // The key of the arena built now (see ShowMap).
        string shownKey;

        /// <summary>Any machine, when another map (or the room) takes over: takes the arena down again.</summary>
        public void HideMap()
        {
            if (!MapShown) return;
            MapShown = false;
            ClearMap();
        }

        /// <summary>Builds the arena (every machine alike; nothing of it networked).</summary>
        protected virtual void BuildMap() { }

        /// <summary>Destroys what <see cref="BuildMap"/> built.</summary>
        protected virtual void ClearMap() { }

        public abstract string DisplayName { get; }
        public virtual string Instructions => string.Empty;
        public float TimeRemaining { get; protected set; }
        public abstract bool IsRoundOver { get; }

        /// <summary>Host: one line of live round info for everyone's HUD (leader, timer, score...).</summary>
        [Obsolete("Host text in the host's language: give the HUD data instead (FillHudObjective, HudRank; UI_HUD_PLAN 10). Kept for modes not moved yet.")]
        public virtual string Status => string.Empty;

        protected IReadOnlyList<NetworkPlayer> Players { get; private set; }

        public virtual Pose GetSpawnPose(int slot)
        {
            if (spawnPoints.Length == 0) return new Pose(transform.position + Vector3.up * 2f, Quaternion.identity);
            // More cars than start marks: the rest around the arena's middle between them (see SpawnSpots).
            if (Mathf.Abs(slot) >= spawnPoints.Length) return SpawnSpots.Among(spawnPoints, slot, 0f, SpawnCenter);
            var spawn = spawnPoints[Mathf.Abs(slot)];
            return new Pose(spawn.position, spawn.rotation);
        }

        /// <summary>Host: the round is about to start, before anyone is placed (pick this round's arena here).</summary>
        public virtual void PrepareRound() { }

        public virtual void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            Players = players;
            TimeRemaining = roundTimeLimit;
        }

        /// <summary>Host: the countdown is over and everyone's input was just enabled (hold some back here).</summary>
        public virtual void OnPlayingStarted() { }

        public virtual void Tick(float deltaTime)
        {
            TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        }

        /// <summary>Host: every machine's clock for the round, times <paramref name="scale"/> (the host's round length).</summary>
        public void ScaleRoundTime(float scale)
        {
            if (scale > 0f && float.IsFinite(scale)) TimeRemaining *= scale;
        }

        /// <summary>
        /// Host, during the round: it is played in two teams, so its winners reaching the match's target together are
        /// one team's shared win (no final between them).
        /// </summary>
        public virtual bool PlaysInTeams => false;

        /// <summary>
        /// Every machine: the best score this mode keeps for its player between sessions (<see cref="PlayerStats"/>):
        /// its key and name, or null for none; <see cref="RecordValue"/> reads it at the round's end.
        /// </summary>
        public virtual string RecordKey => null;
        public virtual string RecordName => null;
        public virtual string RecordUnit => string.Empty;

        /// <summary>Every machine, at the round's end: <paramref name="player"/>'s score for the record (replicated state).</summary>
        public virtual int RecordValue(NetworkPlayer player) => player ? player.ModeValue : 0;

        /// <summary>
        /// Host, just after <see cref="EndRound"/>: what each player did this round that counts toward a title at the
        /// match's end ("most knock-offs"); the GameManager adds them up over the match.
        /// </summary>
        public virtual IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats() { yield break; }

        /// <summary>Host: a round twist (<see cref="Core.RoundMutator"/>) may be played on this mode.</summary>
        public virtual bool AllowsMutators => true;

        /// <summary>
        /// What the eliminated drop on this mode's rounds from their drones (see <see cref="ChaosDrone"/>): none for a
        /// mode that nobody is out of for long.
        /// </summary>
        public virtual ChaosKind Chaos => ChaosKind.None;

        /// <summary>
        /// Every machine: a drone may drop <paramref name="kind"/> here - the mode's own (<see cref="Chaos"/>), or for a
        /// mode with a choice (the race's sabotages) another it allows.
        /// </summary>
        public virtual bool ChaosAllows(ChaosKind kind) => kind != ChaosKind.None && kind == Chaos;

        /// <summary>
        /// Every machine: the drone rides along with the car it watches (Q / E pick it) and drops just ahead of it,
        /// instead of flying free - the race, whose cars outrun any drone.
        /// </summary>
        public virtual bool ChaosFollowsTarget => false;

        /// <summary>Every machine: seconds between one drone's drops.</summary>
        public virtual float ChaosCooldown => Core.GameManager.ChaosCooldown;
        /// <summary>The drops' reach in this mode, times their usual one (GameManager.ChaosRadius).</summary>
        public virtual float ChaosRadiusScale => 1f;

        /// <summary>
        /// Host: a car a drone hit going out of the round soon after is the drone's point. Not where going out is the
        /// goal (a race's finishers leave the road).
        /// </summary>
        public virtual bool ChaosScores => true;

        /// <summary>Host: a drone's charge lands at <paramref name="at"/> (<see cref="ChaosKind.Crack"/>): the floor there goes.</summary>
        public virtual void ChaosCrack(Vector3 at) { }

        /// <summary>
        /// The height a drone aims at in this mode whatever is under it (a floor whose cells fall away: the cells still
        /// up, not the ones lying below), or false to aim at the ground.
        /// </summary>
        public virtual bool ChaosAimHeight(out float y)
        {
            y = 0f;
            return false;
        }

        /// <summary>A player disconnected mid-round.</summary>
        public virtual void OnPlayerLeft(NetworkPlayer player) { }

        /// <summary>Host: the player asked to be put back on track (reset key). Ignored by default.</summary>
        public virtual void OnRespawnRequested(NetworkPlayer player) { }

        /// <summary>Returns the players who win this round (may be empty for a draw).</summary>
        public abstract List<NetworkPlayer> EndRound();

        // Host: when each player of the round went out of the world (seconds into the round), while it is still out.
        readonly Dictionary<NetworkPlayer, float> outAt = new();
        float roundClock;

        /// <summary>Host: <paramref name="player"/> was put in this round (not one watching it, nor joined since).</summary>
        public bool PlayedRound(NetworkPlayer player)
        {
            if (Players == null || !player) return false;
            foreach (var p in Players) if (p == player) return true;
            return false;
        }

        /// <summary>Host, as a round begins (the GameManager): nobody out yet.</summary>
        public void ResetPlacings()
        {
            outAt.Clear();
            roundClock = 0f;
        }

        /// <summary>
        /// Host, every frame of the round and once more just before <see cref="EndRound"/> (the GameManager): who is out
        /// of the world and since when - one back in (the crown's respawn) is in again.
        /// </summary>
        public void TrackPlacings(float deltaTime)
        {
            roundClock += deltaTime;
            if (Players == null) return;
            foreach (var p in Players)
            {
                if (!p) continue;
                if (p.IsInWorld) outAt.Remove(p);
                else outAt.TryAdd(p, roundClock);
            }
        }

        /// <summary>
        /// Host, just after <see cref="EndRound"/>: how far <paramref name="player"/> got this round, higher better - for
        /// the match points of second and third place (a tie shares the place; 0 or less: got nowhere, no points). By
        /// default how long it lasted (<see cref="Lasted"/>): the last-one-standing modes. A mode that keeps a score, or
        /// a race, says so.
        /// </summary>
        public virtual float Placing(NetworkPlayer player) => Lasted(player);

        /// <summary>Host: seconds <paramref name="player"/> stayed in this round (in to its end: a little more than all of it).</summary>
        protected float Lasted(NetworkPlayer player) => player && outAt.TryGetValue(player, out float at) ? at : roundClock + 1f;

        /// <summary>Host: where a bot should drive now and how (see <see cref="BotGoal"/>); none = sit still.</summary>
        public virtual BotGoal GetBotGoal(NetworkPlayer bot) => BotGoal.None;

        /// <summary>Host: road graph for bots in an arena with buildings in the way; null = drive straight at targets.</summary>
        public virtual BotNavGraph Navigation => null;

        /// <summary>
        /// Host, for bots: they route over a map of the arena made by looking at it (<see cref="BotGrid"/>) - round the
        /// walls, buildings and holes to where the mode sends them. False where the floor changes during the round (it
        /// would go stale), on the race tracks (their centre line is the route) and where <see cref="Navigation"/> is
        /// given.
        /// </summary>
        public virtual bool BotsUseGrid => true;

        /// <summary>
        /// Host, for bots: the area <see cref="BotGrid"/> maps, its centre's height the arena's floor. By default round
        /// this round's starts, with room around them (a mode whose arena reaches further says so).
        /// </summary>
        public virtual Bounds BotArea
        {
            get
            {
                var first = GetSpawnPose(0).position;
                var bounds = new Bounds(first, Vector3.zero);
                float floor = 0f;
                for (int slot = 0; slot < 8; slot++)
                {
                    var p = GetSpawnPose(slot).position;
                    bounds.Encapsulate(p);
                    floor += p.y;
                }
                floor /= 8f;
                float half = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) + 70f, 80f, 230f);
                return new Bounds(new Vector3(bounds.center.x, floor, bounds.center.z), new Vector3(half * 2f, 24f, half * 2f));
            }
        }

        /// <summary>
        /// Host, for bots: the arena has drops a bot must not drive off (a floor in the sky, the holes in it), so
        /// <see cref="BotDriver"/> looks at the ground ahead; false where the gaps are there to be jumped (the stunt race).
        /// </summary>
        public virtual bool BotsMindTheEdge => true;

        /// <summary>
        /// Host, for bots: the arena has holes narrower than a bot looks ahead at speed, with more floor past them (the
        /// station's pits between its ring and its hub), so <see cref="BotDriver"/> looks at the ground all the way to
        /// where it looks, not only there - and ledges and corners with a drop on three sides (the turntable's deck
        /// round its platter), which it backs out of instead of creeping on round. False by default: a floor's far
        /// end is what counts.
        /// </summary>
        public virtual bool BotsMindGaps => false;

        /// <summary>
        /// Host, for bots: where to drive to meet <paramref name="target"/> - ahead of it by its speed and the time to
        /// get there (at most <paramref name="maxLead"/> seconds) - not where it is now, which it will have left.
        /// </summary>
        protected static Vector3 Intercept(NetworkPlayer bot, NetworkPlayer target, float maxLead = 1.6f)
        {
            Vector3 to = target.transform.position - bot.transform.position;
            to.y = 0f;
            Vector3 velocity = target.Car ? target.Car.Velocity : Vector3.zero;
            velocity.y = 0f;
            float own = bot.Car ? Mathf.Abs(bot.Car.ForwardSpeed) : 0f;
            float lead = Mathf.Clamp(to.magnitude / Mathf.Max(8f, own + 4f), 0f, maxLead);
            return target.transform.position + velocity * lead;
        }

        /// <summary>Host, for bots: this bot's temper, 0 careful .. 1 reckless (each bot its own, see <see cref="BotDriver"/>).</summary>
        protected static float Aggression(NetworkPlayer bot)
        {
            var driver = bot ? bot.GetComponent<BotDriver>() : null;
            return driver ? driver.Aggression : 0.5f;
        }

        /// <summary>Host, for bots: the closest other player still in play, or null.</summary>
        protected NetworkPlayer NearestOpponent(NetworkPlayer bot, System.Func<NetworkPlayer, bool> filter = null)
        {
            NetworkPlayer best = null;
            float bestDistance = float.MaxValue;
            if (Players == null) return null;
            foreach (var p in Players)
            {
                if (!p || p == bot || !p.IsInWorld || (filter != null && !filter(p))) continue;
                float d = (p.transform.position - bot.transform.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>The centre of the round's spawn points (the middle of an arena).</summary>
        protected Vector3 SpawnCenter
        {
            get
            {
                if (spawnPoints.Length == 0) return transform.position;
                Vector3 sum = Vector3.zero;
                foreach (var s in spawnPoints) sum += s.position;
                return sum / spawnPoints.Length;
            }
        }

        /// <summary>Any machine: personal progress line for the HUD (e.g. lap and checkpoint), from replicated state.</summary>
        [Obsolete("Use FillHudPersonal (data, rendered in each machine's language; UI_HUD_PLAN 10). Kept for modes not moved yet.")]
        public virtual string DescribeForPlayer(NetworkPlayer player) => string.Empty;

        /// <summary>
        /// Any machine: a car's badge (a mode's id on the wire: "KIRMIZI", "BOMBA", "KRAL 4/10", a power-up's name) as
        /// this machine's language shows it over the car. An unknown badge is shown as it is.
        /// </summary>
        public static string BadgeLabel(string badge)
        {
            if (string.IsNullOrEmpty(badge)) return string.Empty;
            if (badge == SumoMode.RedTeam) return Localization.Loc.T("badge.red");
            if (badge == SumoMode.BlueTeam) return Localization.Loc.T("badge.blue");
            if (badge == CopsAndRobbersMode.CopBadge) return Localization.Loc.T("hud.cops.role.cop");
            if (badge == BombMode.BadgeId) return Localization.Loc.T("badge.bomb");
            if (badge.StartsWith(CopsAndRobbersMode.RobberBadge))
                return Localization.Loc.T("hud.cops.role.robber") + badge.Substring(CopsAndRobbersMode.RobberBadge.Length);
            if (badge.StartsWith(KingOfTheHillMode.KingBadgeId + " "))
                return Localization.Loc.T("badge.king") + badge.Substring(KingOfTheHillMode.KingBadgeId.Length);
            // The party modes' badges (ids on the wire, compared by their modes).
            if (badge == CaptureTheFlagMode.CarrierBadge) return Localization.Loc.T("badge.flag");
            if (badge == NightHuntMode.HunterBadge) return Localization.Loc.T("hud.night.role.hunter");
            if (badge == NightHuntMode.HiderBadge) return Localization.Loc.T("hud.night.role.hider");
            if (badge == TrafficHuntMode.HiderBadge) return Localization.Loc.T("hud.traffic.role.hider");
            if (badge == TronMode.CutBadge) return Localization.Loc.T("badge.cut");
            if (badge == DerbyMode.WreckBadge) return Localization.Loc.T("hud.derby.wreck");
            if (badge.StartsWith(DerbyMode.HealthBadge))
            {
                string rest = badge.Substring(DerbyMode.HealthBadge.Length);
                bool hot = rest.EndsWith(DerbyMode.HotTag);
                if (hot) rest = rest.Substring(0, rest.Length - DerbyMode.HotTag.Length);
                return Localization.Loc.T(hot ? "badge.derby.hot" : "badge.derby", ("a", rest.Trim().TrimStart('%')));
            }
            foreach (string team in new[] { SumoMode.RedTeam, SumoMode.BlueTeam })
                if (badge == team + KingCarMode.KingSuffix)
                    return Localization.Loc.T(team == SumoMode.RedTeam ? "badge.red.king" : "badge.blue.king");
            var weapon = Weapons.FromName(badge);
            if (weapon != WeaponType.None) return Localization.Loc.T(Weapons.NameKey(weapon));
            return badge;
        }

        /// <summary>
        /// Any machine: the look this mode's rounds are graded to on top of the game's own (see Fx.ModeGrading) - the
        /// neon arena cold, the bomb factory warm, the night hunt dark. Neutral by default.
        /// </summary>
        public virtual ScreenGrade Grade => ScreenGrade.Neutral;

        /// <summary>Any machine: names (and badges) float over the other cars during this mode's rounds.</summary>
        public virtual bool ShowNameTags => true;

        /// <summary>
        /// Any machine, while playing: big text in the middle of the screen (a number to find, a key to press) and a
        /// smaller line under it; empty leaves the middle clear.
        /// </summary>
        [Obsolete("Use HudCenter (keys, rendered in each machine's language; UI_HUD_PLAN 10). Kept for modes not moved yet.")]
        public virtual (string main, string sub) CenterText(NetworkPlayer local) => (string.Empty, string.Empty);

        // ================= The HUD as data (H-01) =================
        // Every member below runs on EVERY machine and may read only what every machine has: the replicated player
        // state (ModeValue, IsInWorld, Badge, Slot...), the map, this machine's own presentation state. Never the host's
        // rule state (the Players list, a winner field, scores kept in a dictionary): a client has none of it. The HUD
        // asks about ten times a second; the containers come in cleared.

        /// <summary>Which layout the HUD draws this mode with; <see cref="HudArchetype.Legacy"/>: the text members.</summary>
        public virtual HudArchetype HudLayout => HudArchetype.Legacy;

        /// <summary>
        /// What the number on the tower is, as a column header in the tables (a key: "hud.metric.knocks"); null: named
        /// by its kind (points, time, gap, %...).
        /// </summary>
        public virtual string HudMetricKey => null;

        /// <summary>
        /// Any machine: <paramref name="player"/>'s row in the tower, its place among <paramref name="players"/> (the
        /// GameManager's list, the same on every machine) by this round's measure.
        /// </summary>
        public virtual HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            entry.State = player && player.IsInWorld ? HudRankState.Playing : HudRankState.Out;
            return entry;
        }

        /// <summary>
        /// Any machine: the tower, top to bottom - every player's <see cref="HudRank"/>, those still playing first by
        /// place, then the finished, then those out. A mode may fill it at once instead (one pass over the standings).
        /// </summary>
        public virtual void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            if (players == null) return;
            foreach (var p in players)
                if (p) into.Add(HudRank(p, players));
            into.Sort(CompareRows);
        }

        /// <summary>The tower's order: playing, finished, out, watching; then by place (0 = none, last); then slot.</summary>
        protected static int CompareRows(HudRankEntry a, HudRankEntry b)
        {
            int byState = Order(a.State).CompareTo(Order(b.State));
            if (byState != 0) return byState;
            int byRank = (a.Rank <= 0 ? int.MaxValue : a.Rank).CompareTo(b.Rank <= 0 ? int.MaxValue : b.Rank);
            if (byRank != 0) return byRank;
            return (a.Player ? a.Player.Slot : 99).CompareTo(b.Player ? b.Player.Slot : 99);

            static int Order(HudRankState s) => s switch
            {
                HudRankState.Playing => 0,
                HudRankState.Finished => 0, // a race's finishers keep their places above those still on the road
                HudRankState.Out => 1,
                _ => 2,
            };
        }

        /// <summary>Any machine: the header's goal line (counters and chips; never the clock, the header has it).</summary>
        public virtual void FillHudObjective(HudObjective into) { }

        /// <summary>Any machine: <paramref name="local"/>'s own plate.</summary>
        public virtual void FillHudPersonal(NetworkPlayer local, HudPersonal into) { }

        /// <summary>Any machine: <paramref name="local"/>'s items and abilities (zone F); none, no plate.</summary>
        public virtual void FillHudSlots(NetworkPlayer local, List<HudSlot> into) { }

        /// <summary>Any machine: where <paramref name="local"/> should look (edge arrows, markers).</summary>
        public virtual void FillHudArrows(NetworkPlayer local, List<HudArrow> into) { }

        /// <summary>Any machine, while playing: the middle's big text and the line under it; empty leaves it clear.</summary>
        public virtual (HudText main, HudText sub) HudCenter(NetworkPlayer local) => default;

        /// <summary>
        /// Any machine, in the countdown and while playing: the mode's own camera (the labyrinth's top-down view) for
        /// the car followed; false keeps the player's chosen camera.
        /// </summary>
        public virtual bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            position = default;
            rotation = Quaternion.identity;
            fieldOfView = 60f;
            return false;
        }

        /// <summary>
        /// Any machine, for the car it drives: the player may shut the exhaust (the Muffle key: quiet, held to 40 km/h, see
        /// <see cref="Cars.CarController.IsMuffled"/>) in this mode, from replicated state.
        /// </summary>
        public virtual bool AllowsMuffle(NetworkPlayer player) => false;

        /// <summary>Host: a report from a player's own machine (see <see cref="NetworkPlayer.ReportToMode"/>).</summary>
        public virtual void OnPlayerReport(NetworkPlayer player, int a, int b) { }

        /// <summary>Host, for bots: the arena's local floor height where everything falls out below.</summary>
        protected static bool Fell(NetworkPlayer p, float belowY) => p.transform.position.y < belowY && !p.TeleportPending;

        protected static string Seconds(float seconds) => Mathf.CeilToInt(seconds).ToString();

        protected void PlaceAtSpawn(NetworkPlayer player)
        {
            var pose = GetSpawnPose(player.Slot);
            player.Teleport(pose.position, pose.rotation);
        }
    }
}
