using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Base class for a party mini-game; rules run on the host only, the HUD gets data (HudLayout, FillHud*), not text</summary>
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

        // map choice this round (every machine) and the host's last
        int mapChoice, lastMapChoice = -1;

        /// <summary>The scene holding this mode's map (this round's, of several), or empty (see <see cref="MapKey"/>).</summary>
        public string MapScene => SceneFor(mapChoice);

        /// <summary>The map's key: its scene name (shared by modes on the same scene), "code:Type" for an arena built in code, empty for none</summary>
        public string MapKey => MapKeyFor(mapChoice);

        /// <summary>The <see cref="MapKey"/> this mode would have on its map number <paramref name="choice"/>.</summary>
        public string MapKeyFor(int choice)
        {
            string scene = SceneFor(choice);
            if (!string.IsNullOrEmpty(scene)) return scene;
            if (!BuildsMap) return string.Empty;
            // several code-built arenas: each its own key, so another is built in turn
            int layout = CodeMapCount > 1 ? Mathf.Abs(choice) % CodeMapCount : 0;
            return "code:" + GetType().Name + (layout > 0 ? "#" + layout : string.Empty) + CodeMapVariant(choice);
        }

        /// <summary>Added to a code-built arena's key where one layout comes out differently by its number (a generated track's seed), so it is built anew.</summary>
        protected virtual string CodeMapVariant(int choice) => string.Empty;

        /// <summary>How many arenas this mode builds in code; MapChoice picks one</summary>
        protected virtual int CodeMapCount => 1;

        // a mode building its own arena loads no scene (whatever an older Playground build left in its fields) unless it builds onto one
        string SceneFor(int choice) => BuildsMap && !BuildsOverSceneFor(choice) ? string.Empty
            : mapScenes.Length > 0 ? mapScenes[Mathf.Clamp(SceneIndexFor(choice), 0, mapScenes.Length - 1)] : mapScene;

        /// <summary>Which of mapScenes a map choice is on: the choice itself unless a mode packs more into its number (the hour)</summary>
        protected virtual int SceneIndexFor(int choice) => TossesHour ? choice % Mathf.Max(1, mapScenes.Length) : choice;

        /// <summary>Its maps come up at a sunny, a sunset or an evening hour, tossed with the map; the hour rides in the choice, above the map's number.</summary>
        protected virtual bool TossesHour => false;

        int lastHour = -1;

        /// <summary>Host: the choice of map <paramref name="option"/> at an hour tossed now, another than last time's.</summary>
        protected int AtAnyHour(int option)
        {
            int hours = (int)Fx.MapHour.Evening;
            int hour = UnityEngine.Random.Range(0, hours - (lastHour >= 0 ? 1 : 0));
            if (lastHour >= 0 && hour >= lastHour) hour++;
            lastHour = hour;
            return option + hour * Mathf.Max(1, mapScenes.Length);
        }

        /// <summary>Every machine: the hour a map choice is played at.</summary>
        public Fx.MapHour HourOf(int choice) =>
            TossesHour ? (Fx.MapHour)Mathf.Clamp(choice / Mathf.Max(1, mapScenes.Length) + 1, 1, (int)Fx.MapHour.Evening) : Fx.MapHour.Own;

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
            if (skipLast && pick >= lastMapChoice) pick++;
            lastMapChoice = pick;
            return pick;
        }

        /// <summary>How many maps the host may pick among in the room (1: nothing to pick).</summary>
        public virtual int MapOptionCount => CodeMapCount > 1 ? CodeMapCount : Mathf.Max(1, mapScenes.Length);

        /// <summary>The name key of map number <paramref name="option"/> ("map." + its scene; arenas built in code give their own).</summary>
        public virtual string MapOptionKey(int option) => "map." + MapSceneAt(option);

        public string MapOptionName(int option)
        {
            string key = MapOptionKey(option);
            return Localization.Loc.Has(key) ? Localization.Loc.T(key) : "#" + (option + 1);
        }

        /// <summary>Every machine: this round's map by its name key (<see cref="MapOptionKey"/>), whatever else its choice holds.</summary>
        public string MapNameKey => MapOptionKey(Mathf.Abs(mapChoice) % Mathf.Max(1, MapOptionCount));

        /// <summary>Host: the map choice that plays map number <paramref name="option"/>, where a mode packs more into its number.</summary>
        public virtual int MapChoiceForOption(int option) => TossesHour ? AtAnyHour(option) : option;

        /// <summary>Every machine: this round is on map number <paramref name="choice"/> (see <see cref="PickMapChoice"/>).</summary>
        public void SetMapChoice(int choice) => mapChoice = choice;

        /// <summary>Every machine: the map number this round is on, as the host picked it.</summary>
        protected int MapChoice => mapChoice;

        /// <summary>This mode builds its own arena in code when its map is shown (<see cref="BuildMap"/>).</summary>
        protected virtual bool BuildsMap => false;

        /// <summary>BuildMap's arena goes into the mode's map scene (loaded first), not instead of it</summary>
        protected virtual bool BuildsOverScene => false;

        /// <summary>BuildsOverScene for a map choice; asked before the round's choice is set, so it goes by the number given</summary>
        protected virtual bool BuildsOverSceneFor(int choice) => BuildsOverScene;

        /// <summary>A map scene is set in the fields whatever BuildsMap says (asking MapScene from BuildsMap would loop forever)</summary>
        protected bool HasMapSceneSet => !string.IsNullOrEmpty(mapScene) || mapScenes.Length > 0;

        /// <summary>Any machine: the arena built in code is up now.</summary>
        public bool MapShown { get; private set; }

        /// <summary>Any machine, when this mode's map is to be played on: builds an arena made in code.</summary>
        public void ShowMap()
        {
            if (!BuildsMap) return;
            // same arena stays; another map choice is built in its place
            if (MapShown && shownKey == MapKey) return;
            if (MapShown) HideMap();
            MapShown = true;
            shownKey = MapKey;
            var before = new HashSet<MeshRenderer>(FindObjectsByType<MeshRenderer>());
            BuildMap();
            Fx.MapCulling.Add(this, FindObjectsByType<MeshRenderer>().Where(r => !before.Contains(r)));
        }

        string shownKey;

        /// <summary>Any machine, when another map (or the room) takes over: takes the arena down again.</summary>
        public void HideMap()
        {
            if (!MapShown) return;
            MapShown = false;
            Fx.MapCulling.Remove(this);
            ClearMap();
        }

        /// <summary>Builds the arena (every machine alike; nothing of it networked).</summary>
        protected virtual void BuildMap() { }

        protected virtual void ClearMap() { }

        public abstract string DisplayName { get; }
        public virtual string Instructions => string.Empty;
        /// <summary>The loading screen's short lines: this key + ".goal", ".how" and ".watch"; what a mode lacks is taken from <see cref="Instructions"/>.</summary>
        public virtual string BriefKey => "brief." + GetType().Name.Replace("Mode", string.Empty).ToLowerInvariant();
        /// <summary>Something to know about this very map, in place of the brief's "watch" line; null for none.</summary>
        public virtual string MapTipKey => null;
        /// <summary>No time limit worth showing: the clock counts up.</summary>
        public virtual bool Endless => false;

        public float TimeRemaining { get; protected set; }

        /// <summary>What the round's clock started at.</summary>
        public virtual float FullTime => roundTimeLimit;
        public abstract bool IsRoundOver { get; }

        /// <summary>Host: one line of live round info for everyone's HUD (leader, timer, score...).</summary>
        [Obsolete("Host text in the host's language: give the HUD data instead (FillHudObjective, HudRank; UI_HUD_PLAN 10). Kept for modes not moved yet.")]
        public virtual string Status => string.Empty;

        // the list itself: over an interface every foreach makes garbage, and some modes go over it for each of their boxes each frame
        protected List<NetworkPlayer> Players { get; private set; }

        public virtual Pose GetSpawnPose(int slot)
        {
            if (spawnPoints.Length == 0) return new Pose(transform.position + Vector3.up * 2f, Quaternion.identity);
            if (Mathf.Abs(slot) >= spawnPoints.Length) return SpawnSpots.Among(spawnPoints, slot, 0f, SpawnCenter);
            var spawn = spawnPoints[Mathf.Abs(slot)];
            return new Pose(spawn.position, spawn.rotation);
        }

        /// <summary>Host: the round is about to start, before anyone is placed (pick this round's arena here).</summary>
        public virtual void PrepareRound() { }

        /// <summary>Host, behind the loading screen, once everyone is placed: sides, cars and paint are given out here so the bodies are built
        /// before the countdown. BeginRound follows with the same players, less those who left meanwhile.</summary>
        public virtual void StagePlayers(IReadOnlyList<NetworkPlayer> players) { }

        /// <summary>Puts players in cars and paint not their own. They keep them past the round's end, until the next round is laid out or the podium.</summary>
        public virtual bool DressesPlayers => false;

        /// <summary>The cars this mode may put players in when its round begins (car library indices): got ready behind the loading screen.</summary>
        public virtual IEnumerable<int> RoundCars => System.Array.Empty<int>();

        public virtual void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            Players = players as List<NetworkPlayer> ?? players?.ToList();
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

        /// <summary>Host: played in two teams, so winners reaching the match target together are one team's shared win</summary>
        public virtual bool PlaysInTeams => false;

        /// <summary>Any machine: key and name of the best score kept for the player between sessions, or null; RecordValue reads it at round end</summary>
        public virtual string RecordKey => null;

        /// <summary>The record kept on map number <paramref name="option"/> (a race's lap is per track), and its name; the same for every map elsewhere.</summary>
        public virtual string RecordKeyFor(int option) => RecordKey;
        public virtual string RecordNameFor(int option) => RecordName;
        /// <summary>How many separate records the mode keeps (one a map for the race).</summary>
        public virtual int RecordCount => string.IsNullOrEmpty(RecordKey) ? 0 : 1;
        public virtual string RecordName => null;
        public virtual string RecordUnit => string.Empty;

        /// <summary>Every machine, at the round's end: <paramref name="player"/>'s score for the record (replicated state).</summary>
        public virtual int RecordValue(NetworkPlayer player) => player ? player.ModeValue : 0;

        /// <summary>The record is a time: the lower the better.</summary>
        public virtual bool RecordLowerIsBetter => false;

        /// <summary>A record value as shown (number and unit, or a time).</summary>
        public virtual string FormatRecord(int value) => $"{value} {RecordUnit}";

        /// <summary>Host, after EndRound: what each player did that counts toward a match-end title ("most knock-offs")</summary>
        public virtual IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats() { yield break; }

        /// <summary>Host: a round twist (<see cref="Core.RoundMutator"/>) may be played on this mode.</summary>
        public virtual bool AllowsMutators => true;

        /// <summary>What the eliminated drop from their drones; none where nobody is out for long</summary>
        public virtual ChaosKind Chaos => ChaosKind.None;

        /// <summary>Any machine: a drone may drop kind here (the mode's own, or another it allows)</summary>
        public virtual bool ChaosAllows(ChaosKind kind) => kind != ChaosKind.None && kind == Chaos;

        /// <summary>Any machine: the drone rides along with the watched car and drops just ahead of it (the race, whose cars outrun any drone)</summary>
        public virtual bool ChaosFollowsTarget => false;

        /// <summary>Every machine: seconds between one drone's drops.</summary>
        public virtual float ChaosCooldown => Core.GameManager.ChaosCooldown;
        /// <summary>The drops' reach in this mode, times their usual one (GameManager.ChaosRadius).</summary>
        public virtual float ChaosRadiusScale => 1f;

        /// <summary>Host: a car a drone hit leaving the round soon after is the drone's point, unless leaving is the goal (race finishers)</summary>
        public virtual bool ChaosScores => true;

        /// <summary>Host: a drone's charge lands at <paramref name="at"/> (<see cref="ChaosKind.Crack"/>): the floor there goes.</summary>
        public virtual void ChaosCrack(Vector3 at) { }

        /// <summary>Height a drone aims at whatever is under it (floor cells still up, not those below), or false to aim at the ground</summary>
        public virtual bool ChaosAimHeight(out float y)
        {
            y = 0f;
            return false;
        }

        public virtual void OnPlayerLeft(NetworkPlayer player) { }

        /// <summary>Host: which of two teams has left the game to the last player (0: the first, 1: the other), -1 while both have someone
        /// or one never had. <paramref name="started"/>: everyone the round began with, those who left too.</summary>
        protected static int TeamGone(IReadOnlyList<NetworkPlayer> started, System.Func<NetworkPlayer, bool> first)
        {
            if (started == null) return -1;
            bool hadFirst = false, hadOther = false, anyFirst = false, anyOther = false;
            foreach (var p in started)
            {
                // a player who left is still in the list, destroyed
                if (p is null) continue;
                if (first(p))
                {
                    hadFirst = true;
                    anyFirst |= p;
                }
                else
                {
                    hadOther = true;
                    anyOther |= p;
                }
            }
            if (!hadFirst || !hadOther || anyFirst == anyOther) return -1;
            return anyFirst ? 1 : 0;
        }

        /// <summary>Host: the player asked to be put back on track (reset key). Ignored by default.</summary>
        public virtual void OnRespawnRequested(NetworkPlayer player) { }

        /// <summary>Returns the players who win this round (may be empty for a draw).</summary>
        public abstract List<NetworkPlayer> EndRound();

        readonly Dictionary<NetworkPlayer, float> outAt = new();
        float roundClock;

        public bool PlayedRound(NetworkPlayer player)
        {
            if (Players == null || !player) return false;
            foreach (var p in Players) if (p == player) return true;
            return false;
        }

        public void ResetPlacings()
        {
            outAt.Clear();
            roundClock = 0f;
        }

        /// <summary>Host, every frame and once more before EndRound: who is out of the world and since when</summary>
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

        /// <summary>Host, after EndRound: how far the player got, higher better, for second and third place points (0 or less: none); default is time lasted</summary>
        public virtual float Placing(NetworkPlayer player) => Lasted(player);

        /// <summary>Host: seconds <paramref name="player"/> stayed in this round (in to its end: a little more than all of it).</summary>
        protected float Lasted(NetworkPlayer player) => player && outAt.TryGetValue(player, out float at) ? at : roundClock + 1f;

        /// <summary>Host: where a bot should drive now and how (see <see cref="BotGoal"/>); none = sit still.</summary>
        public virtual BotGoal GetBotGoal(NetworkPlayer bot) => BotGoal.None;

        /// <summary>Host: road graph for bots in an arena with buildings in the way; null = drive straight at targets.</summary>
        public virtual BotNavGraph Navigation => null;

        /// <summary>Host, for bots: route over a map of the arena made by looking at it (BotGrid); false on changing floors, race tracks, or where Navigation is given</summary>
        public virtual bool BotsUseGrid => true;

        /// <summary>Host, for bots: the area BotGrid maps, centred at the arena floor height; default round the starts with room</summary>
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

        /// <summary>Host, for bots: the arena has drops a bot must not drive off, so BotDriver looks ahead; false where gaps are jumped (stunt race)</summary>
        public virtual bool BotsMindTheEdge => true;

        /// <summary>Host, for bots: holes narrower than the look-ahead with floor past them, or ledges with a drop on three sides; BotDriver looks all the way. False by default</summary>
        public virtual bool BotsMindGaps => false;

        /// <summary>Host, for bots: where to drive to meet target, ahead of it by its speed (at most maxLead seconds)</summary>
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

        /// <summary>Any machine: a car's badge id ("KIRMIZI", "BOMBA", ...) as this machine's language shows it; unknown badges show as they are</summary>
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

        /// <summary>Any machine: the look this mode's rounds are graded to (Fx.ModeGrading); neutral by default</summary>
        public virtual ScreenGrade Grade => ScreenGrade.Neutral;

        /// <summary>Any machine: names (and badges) float over the other cars during this mode's rounds.</summary>
        public virtual bool ShowNameTags => true;
        /// <summary>Whether drivers are seen at the wheel (off where a car with somebody in it would give a player away).</summary>
        public virtual bool ShowDrivers => true;

        /// <summary>Any machine, while playing: big text in the middle of the screen and a smaller line under it; empty leaves it clear</summary>
        [Obsolete("Use HudCenter (keys, rendered in each machine's language; UI_HUD_PLAN 10). Kept for modes not moved yet.")]
        public virtual (string main, string sub) CenterText(NetworkPlayer local) => (string.Empty, string.Empty);

        // HUD data members run on every machine and may read only replicated state, never the host's rule state;
        // the HUD asks about ten times a second, containers come in cleared

        /// <summary>Which layout the HUD draws this mode with; <see cref="HudArchetype.Legacy"/>: the text members.</summary>
        public virtual HudArchetype HudLayout => HudArchetype.Legacy;

        /// <summary>The pared-down HUD (docs/HUD_SIMPLIFY.md): signs round the car instead of words, short standings, nothing said twice. Every mode; false brings back the full one.</summary>
        public virtual bool PlainHud => true;

        /// <summary>The plain HUD's standings are a row of coloured squares (who is in, on which side, who holds what), not three rows with values.</summary>
        public virtual bool HudPips => HudLayout is HudArchetype.Elimination or HudArchetype.Team or HudArchetype.Asymmetric;

        /// <summary>Column header of the tower number (a key like "hud.metric.knocks"); null: named by its kind</summary>
        public virtual string HudMetricKey => null;

        /// <summary>Any machine: the player's row in the tower, its place among players by this round's measure</summary>
        public virtual HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            entry.State = player && player.IsInWorld ? HudRankState.Playing : HudRankState.Out;
            return entry;
        }

        /// <summary>Any machine: the tower, top to bottom: playing by place, then finished, then out; a mode may fill it in one pass</summary>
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
                HudRankState.Finished => 0,
                HudRankState.Out => 1,
                _ => 2,
            };
        }

        /// <summary>Any machine: the header's goal line (counters and chips; never the clock, the header has it).</summary>
        public virtual void FillHudObjective(HudObjective into) { }

        /// <summary>Any machine: <paramref name="local"/>'s own plate.</summary>
        public virtual void FillHudPersonal(NetworkPlayer local, HudPersonal into) { }

        /// <summary>Any machine: <paramref name="local"/>'s lap times and the gaps to the cars around it; off, no plate.</summary>
        public virtual void FillHudLaps(NetworkPlayer local, HudLaps into) { }

        /// <summary>Any machine: <paramref name="local"/>'s items and abilities (zone F); none, no plate.</summary>
        public virtual void FillHudSlots(NetworkPlayer local, List<HudSlot> into) { }

        /// <summary>Any machine: where <paramref name="local"/> should look (edge arrows, markers).</summary>
        public virtual void FillHudArrows(NetworkPlayer local, List<HudArrow> into) { }

        /// <summary>Any machine, every frame: what is coming for <paramref name="local"/> (the arcs round the car); plain HUD only.</summary>
        public virtual void FillHudThreats(NetworkPlayer local, List<HudThreat> into) { }

        /// <summary>Any machine, every frame: the rings that fill where something is being done (<see cref="HudSign"/>); plain HUD only.</summary>
        public virtual void FillHudSigns(NetworkPlayer local, List<HudSign> into) { }

        /// <summary>Any machine, every frame: how far <paramref name="local"/>'s own car is heard, 0..1; plain HUD only.</summary>
        public virtual float HudNoise(NetworkPlayer local) => 0f;

        /// <summary>Any machine: the speed <paramref name="local"/> should have now, with what it has; plain HUD only.</summary>
        public virtual bool HudAimSpeed(NetworkPlayer local, out HudAim aim)
        {
            aim = default;
            return false;
        }

        /// <summary>The same beat for all of a mode's own threats.</summary>
        protected static void Beat(List<HudThreat> threats, int from, float beat)
        {
            for (int i = from; i < threats.Count; i++)
            {
                var t = threats[i];
                t.Beat = beat;
                threats[i] = t;
            }
        }

        /// <summary>Any machine: <paramref name="local"/> is driving against the road (the turn-back arrow); plain HUD only.</summary>
        public virtual bool HudTurnBack(NetworkPlayer local) => false;

        /// <summary>Any machine: the minimap's marks, seen by <paramref name="local"/>'s side; false: this mode has no minimap.</summary>
        public virtual bool FillHudMap(NetworkPlayer local, HudMap into) => false;

        /// <summary>Any machine: an arrest or loading gauge to show <paramref name="local"/> (0..1), its caption and whose it is; false: none.</summary>
        public virtual bool HudBust(NetworkPlayer local, out float gauge, out HudText caption, out HudGaugeLook look)
        {
            gauge = 0f;
            caption = default;
            look = HudGaugeLook.Theirs;
            return false;
        }

        /// <summary>Any machine, while playing: the middle's big text and the line under it; empty leaves it clear.</summary>
        public virtual (HudText main, HudText sub) HudCenter(NetworkPlayer local) => default;

        /// <summary>Any machine: the mode's own camera for the followed car (the labyrinth's top-down view); false keeps the player's camera</summary>
        public virtual bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            position = default;
            rotation = Quaternion.identity;
            fieldOfView = 60f;
            return false;
        }

        /// <summary>Any machine, the camera key while <see cref="CameraPose"/> holds the camera: on to the mode's next view; false: it has one only</summary>
        public virtual bool NextCameraView() => false;
        /// <summary>Whether the mode's own view now turns with the mouse and the pad's stick: <see cref="CameraPose"/> then reads <see cref="CameraLook"/></summary>
        public virtual bool CameraTurns => false;
        /// <summary>How far the player has turned the view (degrees: x up over the car, y round it), set by the camera before <see cref="CameraPose"/></summary>
        public Vector2 CameraLook { get; set; }
        /// <summary>The view's name for the key hints; null: the mode has one only</summary>
        public virtual string CameraViewName => null;

        /// <summary>Any machine: the player may shut the exhaust in this mode (Muffle key: quiet, held to 40 km/h)</summary>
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
