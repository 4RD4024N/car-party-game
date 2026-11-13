using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Capture the flag on a walled field (four of them, see the Arenas file): two teams of the host's chosen sizes (<see cref="MatchRules.FlagRed"/>),
    /// a flag at each base.
    /// Drive over the other team's flag to take it, bring it to your base while your own flag is home to score.
    /// A carrier rammed by an opponent (or falling off) drops the flag where it is; the owners drive over their dropped
    /// flag to send it home, and a flag left lying goes home by itself after a while. The reset key puts a car back on
    /// its wheels where it is, now and then (a carrier drops the flag there): no free ride home. A carrier has no
    /// boost (the host keeps its tank empty) but can pass the flag to a teammate by touching it. First to
    /// <see cref="capturesToWin"/> captures, or the most when time runs out, takes the round.
    /// The host runs it and replicates the flags through <see cref="PartyModeNet"/>; every machine draws them.
    /// </summary>
    public partial class CaptureTheFlagMode : GameMode
    {
        public const string RedTeam = "KIRMIZI";
        public const string BlueTeam = "MAVİ";
        public const string CarrierBadge = "BAYRAK";
        static readonly Color32 Red = new(230, 60, 50, 255);
        static readonly Color32 Blue = new(40, 120, 240, 255);
        // Seconds after a pass before the same flag can be passed again: two cars scraping along each other (and
        // the second report of one touch, from the other car's machine) must not hand it back and forth.
        const float PassCooldown = 1.5f;
        // The share of a full tank taken from the carrier every tick its tank holds anything: all of it.
        const float CarrierBoostDrain = 1f;

        [Header("Arena")]
        [SerializeField] Vector3 center = new(0f, 300f, 1000f);
        [SerializeField] Vector2 size = new(140f, 76f);
        [Tooltip("Distance from the centre to each base along X.")]
        [SerializeField] float baseDistance = 56f;

        [Header("Rules")]
        [SerializeField] int capturesToWin = 3;
        [SerializeField] float grabRadius = 4.5f;
        [SerializeField] float captureRadius = 8f;
        [Tooltip("How fast (m/s) an opponent must drive into the carrier to knock the flag loose.")]
        [SerializeField] float dropRamSpeed = 5f;
        [SerializeField] float dropReturnTime = 12f;
        [Tooltip("The carrier who just dropped it can't grab it straight back.")]
        [SerializeField] float regrabDelay = 1.5f;
        [Tooltip("Seconds between two uses of the reset key, per car.")]
        [SerializeField] float resetCooldown = 6f;

        class Flag
        {
            public string team;
            public Vector3 home;
            public Vector3 position;
            public NetworkPlayer carrier;
            public bool atHome = true;
            public float droppedAt;
            public NetworkPlayer lastCarrier;
            public float lastDropTime = -10f;
            public float lastPassTime = -10f;
        }

        Flag redFlag, blueFlag;
        // Host: this round's Kırmızı (everyone else plays for Mavi).
        HashSet<NetworkPlayer> red = new();
        int redCaptures, blueCaptures;
        bool playing;
        readonly Dictionary<NetworkPlayer, float> lastReset = new();
        // Host, for the match's titles: captures, carriers knocked loose and flags passed on, per player this round.
        readonly Dictionary<NetworkPlayer, int> captures = new(), tackles = new(), passes = new();


        Transform root;
        Transform redVisual, blueVisual;

        public override string DisplayName => "BAYRAK KAPMA";
        public override bool PlaysInTeams => true;
        public override string Instructions => ArenaName + ": " +
            "Rakibin bayrağını kap ve kendi üssüne getir! Taşıyana çarparak bayrağı düşür. " +
            "Taşıyan boost kullanamaz; takım arkadaşına dokunarak pas verir.";

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in captures)
                if (p && count > 0) yield return ("Bayrakçı", "bayrak", p, count);
            foreach (var (p, count) in tackles)
                if (p && count > 0) yield return ("Bayrak Düşüren", "düşürme", p, count);
            foreach (var (p, count) in passes)
                if (p && count > 0) yield return ("Paslaşan", "pas", p, count);
        }
        public override bool IsRoundOver =>
            TimeRemaining <= 0f || redCaptures >= capturesToWin || blueCaptures >= capturesToWin;

        /// <summary>Host: the player's team this round; any machine during a round, from the badge.</summary>
        public string TeamOf(NetworkPlayer player)
        {
            if (red.Count > 0) return red.Contains(player) ? RedTeam : BlueTeam;
            if (player.Badge == BlueTeam) return BlueTeam;
            if (player.Badge == RedTeam) return RedTeam;
            return player.TeamColorIs(Blue) ? BlueTeam : player.TeamColorIs(Red) ? RedTeam : player.Slot % 2 == 0 ? RedTeam : BlueTeam;
        }

        // Host, before anyone is placed: the teams, by the host's settings.
        public override void PrepareRound()
        {
            var players = NetworkPlayer.All;
            var gm = GameManager.Instance;
            int size = gm ? gm.Rules.FlagRedCount(players.Count) : (players.Count + 1) / 2;
            red = Teams.FirstTeam(players, size);
        }

        public Vector3 BaseOf(string team) => center + Vector3.right * (team == RedTeam ? -baseDistance : baseDistance) + Vector3.up * CtfMarsMesaBaseLift;

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            if (root) Destroy(root.gameObject);
            root = null;
            redVisual = blueVisual = null;
        }

        // ================= Arena (every machine) =================

        Transform FlagVisual(Color color, string art)
        {
            var flag = new GameObject("Flag").transform;
            flag.SetParent(root, false);
            flag.position = center;
            // The modelled flag (origin at the foot of its pole), or a pole and a cloth.
            if (ArenaKit.Model(flag, art)) return flag;
            var pole = ArenaKit.Cylinder(flag, "Pole", Vector3.zero, 0.15f, 4f, new Color(0.9f, 0.9f, 0.9f));
            pole.transform.localPosition = new Vector3(0f, 2f, 0f);
            var cloth = ArenaKit.Box(flag, "Cloth", Vector3.zero, new Vector3(0.08f, 1.1f, 1.7f), color, collider: false);
            cloth.transform.localPosition = new Vector3(0f, 3.4f, 0.85f);
            flag.position = center;
            return flag;
        }

        void Update()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool mine = net && gm && gm.IsSpawned && gm.Mode == this && gm.State != GameState.Lobby;
            Place(redVisual, mine ? net.RedFlag : FlagHomeOf(RedTeam), mine ? net.RedCarrier : PartyModeNet.Nobody);
            Place(blueVisual, mine ? net.BlueFlag : FlagHomeOf(BlueTeam), mine ? net.BlueCarrier : PartyModeNet.Nobody);
        }

        void Place(Transform visual, Vector3 position, ulong carrierId)
        {
            if (!visual) return;
            var carrier = carrierId != PartyModeNet.Nobody ? GameManager.FindPlayer(carrierId) : null;
            if (carrier)
            {
                visual.position = carrier.transform.position + Vector3.up * 1.2f - carrier.transform.forward * 1.2f;
                visual.rotation = carrier.transform.rotation;
                visual.localScale = Vector3.one * 0.75f;
            }
            else
            {
                if (position == Vector3.zero) position = visual.position;
                visual.position = position;
                visual.rotation = Quaternion.Euler(0f, Time.time * 40f, 0f);
                visual.localScale = Vector3.one;
            }
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == MarsArena) return CtfMarsMesaSpawn(slot);
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            string team = player ? TeamOf(player) : slot % 2 == 0 ? RedTeam : BlueTeam;
            int index = player ? Teams.IndexInTeam(NetworkPlayer.All.Where(p => TeamOf(p) == team), player) : slot / 2;
            if (Arena == ForestArena) return ForestRiverSpawn(team, index);
            if (OnPirate) return PirateSpawn(team, index);
            float lane = (index % 4 - 1.5f) * 9f;
            float back = index >= 4 ? 8f : 0f;
            Vector3 home = BaseOf(team);
            Vector3 toCenter = (center - home).normalized;
            Vector3 position = home + toCenter * (12f - back) + Vector3.forward * lane + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(toCenter));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            redCaptures = blueCaptures = 0;
            playing = false;
            lastReset.Clear();
            captures.Clear();
            tackles.Clear();
            passes.Clear();
            redFlag = new Flag { team = RedTeam, home = FlagHomeOf(RedTeam) };
            blueFlag = new Flag { team = BlueTeam, home = FlagHomeOf(BlueTeam) };
            redFlag.position = redFlag.home;
            blueFlag.position = blueFlag.home;
            foreach (var p in players)
            {
                p.SetTeamColor(TeamOf(p) == RedTeam ? Red : Blue);
                p.SetBadge(TeamOf(p));
            }
            Publish();
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (p.transform.position.y < center.y - 8f)
                {
                    foreach (var flag in Flags()) if (flag.carrier == p) ReturnHome(flag);
                    PlaceAtSpawn(p);
                }
            }

            foreach (var flag in Flags())
            {
                if (flag.carrier && (!flag.carrier.IsInWorld || !Players.Contains(flag.carrier))) Drop(flag, now);
                if (flag.carrier)
                {
                    flag.position = flag.carrier.transform.position;
                    // No boost with the flag: whatever the tank holds (it refills by itself) is taken each tick.
                    if (flag.carrier.BoostNormalized > 0f) flag.carrier.AddBoost(-CarrierBoostDrain);
                    continue;
                }
                if (!flag.atHome && now - flag.droppedAt > dropReturnTime)
                {
                    ReturnHome(flag);
                    continue;
                }
                foreach (var p in Players)
                {
                    // Its body reaching the flag (the nose of a long car, the side of a wide one), not its middle.
                    if (!p || !p.IsInWorld || Flat(Blasts.HullPoint(p, flag.position) - flag.position).magnitude > grabRadius - 1.5f) continue;
                    if (TeamOf(p) == flag.team)
                    {
                        if (!flag.atHome) ReturnHome(flag);
                        continue;
                    }
                    if (p == flag.lastCarrier && now - flag.lastDropTime < regrabDelay) continue;
                    if (Flags().Any(f => f.carrier == p)) continue;
                    GiveTo(flag, p);
                    break;
                }
            }

            // Captures: an enemy flag brought to your base while your own flag is home.
            foreach (var flag in Flags())
            {
                var carrier = flag.carrier;
                if (!carrier) continue;
                string team = TeamOf(carrier);
                var own = team == RedTeam ? redFlag : blueFlag;
                if (!own.atHome || Flat(carrier.transform.position - BaseOf(team)).magnitude > captureRadius) continue;
                if (OnPirate && !PirateCanCapture(carrier)) continue;
                if (team == RedTeam) redCaptures++;
                else blueCaptures++;
                carrier.SetModeValue(carrier.ModeValue + 1);
                captures[carrier] = captures.GetValueOrDefault(carrier) + 1;
                ReturnHome(flag);
                if (GameManager.Instance) GameManager.Instance.Celebrate(carrier.transform.position);
            }
            Publish();
        }

        IEnumerable<Flag> Flags()
        {
            yield return redFlag;
            yield return blueFlag;
        }

        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (TeamOf(victim) == TeamOf(by))
            {
                // Teammates touching, at any speed: the one carrying hands the flag to the other.
                foreach (var flag in Flags())
                {
                    if (flag.carrier == victim) Pass(flag, by);
                    else if (flag.carrier == by) Pass(flag, victim);
                }
                return;
            }
            // Whichever report this is, the one carrying is knocked loose by the other one driving into them.
            foreach (var flag in Flags())
            {
                if (flag.carrier == victim && byInto >= dropRamSpeed) Tackle(flag, by);
                else if (flag.carrier == by && victimInto >= dropRamSpeed) Tackle(flag, victim);
            }
        }

        // The flag changes hands within the team: as a pickup, the badges following it; at most once per PassCooldown
        // for this flag, and only to a teammate in play who carries nothing.
        void Pass(Flag flag, NetworkPlayer to)
        {
            var from = flag.carrier;
            if (!from || !to || to == from || !to.IsInWorld || to.TeleportPending) return;
            if (Time.time - flag.lastPassTime < PassCooldown) return;
            if (Flags().Any(f => f.carrier == to)) return;
            flag.lastPassTime = Time.time;
            GiveTo(flag, to);
            passes[from] = passes.GetValueOrDefault(from) + 1;
            Debug.Log($"[CarParty] CTF: {from.DisplayName} passed the {flag.team} flag to {to.DisplayName}.");
            Publish();
        }

        // The flag taken up by a player (off the ground, or from a teammate): the badges say who carries it; the
        // replicated carriers follow at the next Publish.
        void GiveTo(Flag flag, NetworkPlayer player)
        {
            var previous = flag.carrier;
            if (previous && previous != player && previous.IsSpawned) previous.SetBadge(TeamOf(previous));
            flag.carrier = player;
            flag.atHome = false;
            player.SetBadge(CarrierBadge);
        }

        // A carrier knocked loose by an opponent: the flag drops where it is, and the tackle counts toward a title.
        void Tackle(Flag flag, NetworkPlayer by)
        {
            Drop(flag, Time.time);
            if (by) tackles[by] = tackles.GetValueOrDefault(by) + 1;
        }

        void Drop(Flag flag, float now)
        {
            var carrier = flag.carrier;
            if (carrier)
            {
                flag.position = carrier.transform.position;
                if (carrier.IsSpawned) carrier.SetBadge(TeamOf(carrier));
            }
            // Dropped off the arena: straight home.
            if (flag.position.y < center.y - FlagLostBelow)
            {
                ReturnHome(flag);
                return;
            }
            flag.position.y = FlagDropY(flag.position);
            flag.lastCarrier = carrier;
            flag.lastDropTime = now;
            flag.carrier = null;
            flag.atHome = false;
            flag.droppedAt = now;
        }

        void ReturnHome(Flag flag)
        {
            if (flag.carrier && flag.carrier.IsSpawned) flag.carrier.SetBadge(TeamOf(flag.carrier));
            flag.carrier = null;
            flag.atHome = true;
            flag.position = flag.home;
        }

        void Publish()
        {
            var net = PartyModeNet.Instance;
            if (!net || redFlag == null) return;
            net.SetFlags(redFlag.position, redFlag.carrier ? redFlag.carrier.NetworkObjectId : PartyModeNet.Nobody,
                blueFlag.position, blueFlag.carrier ? blueFlag.carrier.NetworkObjectId : PartyModeNet.Nobody);
        }

        static readonly Collider[] ResetHits = new Collider[16];

        // The reset key: back on its wheels where it is (a carrier drops the flag there), at most every few seconds;
        // only a car wedged in the scenery goes back to its start.
        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player || !player.IsInWorld || player.TeleportPending) return;
            if (lastReset.TryGetValue(player, out float last) && Time.time - last < resetCooldown) return;
            lastReset[player] = Time.time;
            foreach (var flag in Flags()) if (flag.carrier == player) Drop(flag, Time.time);
            var t = player.transform;
            var facing = ArenaKit.Flat(Mathf.Abs(t.forward.y) < 0.9f ? t.forward : t.forward.y > 0f ? -t.up : t.up);
            Vector3 spot = ResetSpotAt(t.position);
            // Room for the whole body, roof included.
            Vector3 extents = player.Car ? player.Car.BodyBox().halfExtents : new Vector3(1f, 0.7f, 2.2f);
            int count = Physics.OverlapBoxNonAlloc(spot + Vector3.up * (extents.y + 0.2f), extents, ResetHits, facing, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!ResetHits[i].attachedRigidbody)
                {
                    PlaceAtSpawn(player);
                    return;
                }
            player.Teleport(spot, facing);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            if (redFlag == null) return;
            foreach (var flag in Flags()) if (flag.carrier == player) ReturnHome(flag);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            string winner = redCaptures > blueCaptures ? RedTeam : blueCaptures > redCaptures ? BlueTeam : null;
            var players = Players ?? new List<NetworkPlayer>();
            var winners = winner == null ? new List<NetworkPlayer>() : players.Where(p => p && TeamOf(p) == winner).ToList();
            foreach (var p in players.Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
            }
            if (redFlag != null)
            {
                ReturnHome(redFlag);
                ReturnHome(blueFlag);
                Publish();
            }
            red.Clear();
            return winners;
        }

        // Bots: a carrier heads home (and waits on its base while its own flag is away); if our flag is taken, the nearest
        // of us chases its carrier and the next cuts it off at its base; a dropped flag of ours is fetched by the two
        // nearest; with two or more of us one bot (always the same) stays back and guards ours; while one of us carries
        // theirs the rest ride with it, between it and its nearest chaser; everyone else goes for their flag.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = FlagBotGoal(bot);
            return OnPirate ? PirateRouted(bot, goal) : goal;
        }

        BotGoal FlagBotGoal(NetworkPlayer bot)
        {
            if (redFlag == null || !playing) return BotGoal.None;
            string team = TeamOf(bot);
            var own = team == RedTeam ? redFlag : blueFlag;
            var enemy = team == RedTeam ? blueFlag : redFlag;
            string enemyTeam = team == RedTeam ? BlueTeam : RedTeam;
            if (enemy.carrier == bot)
            {
                if (own.atHome) return BotGoal.DriveTo(BaseOf(team), 20f, boost: true);
                // Home but our flag is away: keep moving round inside the base (a parked car is easy to ram), and
                // away across it from anyone coming at it.
                Vector3 home = BaseOf(team);
                var threat = Players.Where(p => p && p.IsInWorld && TeamOf(p) == enemyTeam)
                    .OrderBy(p => Flat(p.transform.position - home).sqrMagnitude).FirstOrDefault();
                if (threat && Flat(threat.transform.position - bot.transform.position).magnitude < 15f)
                {
                    Vector3 away = Flat(home - threat.transform.position);
                    return BotGoal.DriveTo(home + (away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward) * captureRadius * 0.6f, 20f, boost: true);
                }
                float turn = Time.time * 0.8f + bot.Slot;
                return BotGoal.DriveTo(home + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * captureRadius * 0.6f, 10f);
            }
            var mates = Players.Where(p => p && p.IsInWorld && TeamOf(p) == team && p != enemy.carrier).ToList();
            if (own.carrier)
            {
                // The nearest runs the carrier down where it is going; the next cuts it off at its base.
                var chasers = mates.OrderBy(p => Vector3.Distance(p.transform.position, own.carrier.transform.position)).ToList();
                if (chasers.FirstOrDefault() == bot) return BotGoal.DriveTo(Intercept(bot, own.carrier, 1.5f), 30f, boost: true);
                // The second cuts it off: on its way home until it is nearly there, then at the base.
                if (chasers.Count > 1 && chasers[1] == bot)
                {
                    Vector3 carrierAt = own.carrier.transform.position;
                    bool nearlyHome = Flat(carrierAt - BaseOf(enemyTeam)).magnitude < 25f;
                    return BotGoal.DriveTo(nearlyHome ? BaseOf(enemyTeam) : Vector3.Lerp(carrierAt, BaseOf(enemyTeam), 0.5f), 24f, boost: true);
                }
            }
            if (!own.atHome && !own.carrier)
            {
                var fetchers = mates.OrderBy(p => Flat(p.transform.position - own.position).sqrMagnitude).Take(2);
                if (fetchers.Contains(bot)) return BotGoal.DriveTo(own.position, 26f, boost: true);
            }
            var enemies = Players.Where(p => p && p.IsInWorld && TeamOf(p) == enemyTeam).ToList();
            // The guard: the team's first bot by slot, with two or more of us in play.
            var guard = mates.Count >= 2 ? mates.Where(p => p.IsBot).OrderBy(p => p.Slot).FirstOrDefault() : null;
            if (enemy.carrier && guard != bot)
            {
                // Ride with our carrier: between it and the enemy nearest it, or just ahead of it with nobody near.
                Vector3 carrier = enemy.carrier.transform.position;
                var chaser = enemies.OrderBy(p => Flat(p.transform.position - carrier).sqrMagnitude).FirstOrDefault();
                if (chaser && Flat(chaser.transform.position - carrier).magnitude < 30f)
                    return BotGoal.DriveTo(Vector3.Lerp(carrier, Intercept(bot, chaser, 1f), 0.6f), 26f, boost: true);
                return BotGoal.DriveTo(carrier + Flat(BaseOf(team) - carrier).normalized * 8f, 20f);
            }
            if (guard == bot)
            {
                var raider = enemies.OrderBy(p => Flat(p.transform.position - own.position).sqrMagnitude).FirstOrDefault();
                if (raider && Flat(raider.transform.position - own.position).magnitude < 45f)
                    return BotGoal.DriveTo(Intercept(bot, raider, 1.2f), 26f, boost: true);
                return BotGoal.DriveTo(own.position + Flat(center - own.position).normalized * 10f, 0f);
            }
            // Attacking: the odd ones take out the guard by their flag first, so the rest don't queue up behind it.
            var enemyGuard = enemies.OrderBy(p => Flat(p.transform.position - enemy.position).sqrMagnitude).FirstOrDefault();
            if (bot.Slot % 2 == 1 && enemyGuard && Flat(enemyGuard.transform.position - enemy.position).magnitude < 20f)
                return BotGoal.DriveTo(Intercept(bot, enemyGuard, 1f), 26f, boost: true);
            return BotGoal.DriveTo(enemy.position, 24f, boost: true);
        }

        // ================= The HUD as data (every machine, replicated state only; task M-06) =================
        // The teams are the badges (TeamOf, every machine); each car's captures are its ModeValue, a team's the sum of
        // its cars'; the flags are the party net's (where each is, who carries it). How long a dropped flag has lain is
        // timed here, from when this machine saw it fall.

        enum FlagState { Home, Carried, Down }

        readonly RaceHudKit hud = new();
        readonly int[] hudCaptures = { -1, -1 };
        readonly FlagState[] hudFlag = { FlagState.Home, FlagState.Home };
        readonly float[] hudDownSince = new float[2];
        bool hudWasCarrier;

        public override HudArchetype HudLayout => HudArchetype.Team;
        public override string HudMetricKey => "hud.metric.flags";

        int HudTeam(NetworkPlayer p) => !p ? -1 : TeamOf(p) == RedTeam ? 0 : 1;
        static string TeamName(int team) => team == 0 ? RedTeam : BlueTeam;

        /// <summary>Any machine: a team's captures this round (0 Kırmızı, 1 Mavi).</summary>
        int TeamCaptures(int team)
        {
            int total = 0;
            foreach (var p in NetworkPlayer.All)
                if (p && HudTeam(p) == team) total += p.ModeValue;
            return total;
        }

        // Where a team's flag is now, who carries it.
        FlagState FlagOf(int team, out Vector3 position, out NetworkPlayer carrier)
        {
            var net = PartyModeNet.Instance;
            position = FlagHomeOf(TeamName(team));
            carrier = null;
            if (!net) return FlagState.Home;
            ulong id = team == 0 ? net.RedCarrier : net.BlueCarrier;
            if (id != PartyModeNet.Nobody)
            {
                carrier = GameManager.FindPlayer(id);
                if (carrier) position = carrier.transform.position;
                return FlagState.Carried;
            }
            Vector3 at = team == 0 ? net.RedFlag : net.BlueFlag;
            if (at == Vector3.zero) return FlagState.Home;
            position = at;
            return Flat(at - FlagHomeOf(TeamName(team))).sqrMagnitude < 4f ? FlagState.Home : FlagState.Down;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            int mine = HudTeam(local);
            for (int team = 0; team < 2; team++)
            {
                var state = FlagOf(team, out _, out var carrier);
                if (state != hudFlag[team])
                {
                    if (state == FlagState.Down) hudDownSince[team] = Time.time;
                    // Our flag just taken: everyone on the team is told.
                    if (!quiet && state == FlagState.Carried && team == mine && carrier != local)
                        HudEvents.Raise(HudEvent.Center(new HudText("hud.ctf.stolen"), new HudText("hud.ctf.stolen.sub")));
                    if (!quiet && state == FlagState.Carried && carrier) HudEvents.Raise(HudEvent.Feed(HudIcon.Flag, carrier));
                    hudFlag[team] = state;
                }
                int captured = TeamCaptures(team);
                if (!quiet && hudCaptures[team] >= 0 && captured > hudCaptures[team])
                {
                    NetworkPlayer scorer = null;
                    foreach (var p in NetworkPlayer.All)
                        if (p && HudTeam(p) == team && hud.Changed(p, p.ModeValue, out int was) && p.ModeValue > was) scorer = p;
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.ctf.capture"),
                        scorer ? new HudText("hud.ctf.capture.by", player: scorer) : new HudText(team == 0 ? "hud.team.red" : "hud.team.blue")));
                }
                hudCaptures[team] = captured;
            }
            foreach (var p in NetworkPlayer.All)
                if (p) hud.Changed(p, p.ModeValue, out _);
            bool carrying = local && local.Badge == CarrierBadge;
            if (carrying && !hudWasCarrier && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.ctf.yours"), new HudText("hud.ctf.yours.sub")));
            hudWasCarrier = carrying;
        }

        // The tower: by team; each car's captures, the flag on the carrier's row.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Team = HudTeam(player);
            if (player.ModeValue > 0)
            {
                entry.Kind = HudValueKind.Count;
                entry.Value = player.ModeValue;
            }
            if (player.Badge == CarrierBadge) entry.Badge = HudIcon.Flag;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.ctf." + Arena;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.team.score.red.of", Value = TeamCaptures(0), Max = capturesToWin, Team = 0 });
            into.Counters.Add(new HudCounter { Icon = HudIcon.Flag, Key = "hud.team.score.blue.of", Value = TeamCaptures(1), Max = capturesToWin, Team = 1 });
            // Each flag's state: at its base, carried, or lying where it fell (and back home when its time runs out).
            for (int team = 0; team < 2; team++)
            {
                var state = FlagOf(team, out _, out _);
                string side = team == 0 ? "red" : "blue";
                into.Chips.Add(state switch
                {
                    FlagState.Carried => new HudChip(HudChipKind.Warning, $"hud.ctf.{side}.carried"),
                    FlagState.Down => new HudChip(HudChipKind.Event, $"hud.ctf.{side}.down", Mathf.Max(0f, dropReturnTime - (Time.time - hudDownSince[team]))),
                    _ => new HudChip(HudChipKind.Event, $"hud.ctf.{side}.home"),
                });
            }
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            int team = HudTeam(local);
            if (local.Badge == CarrierBadge)
            {
                into.Main = new HudText("hud.ctf.yours");
                into.Sub = new HudText(FlagOf(team, out _, out _) == FlagState.Home ? "hud.ctf.yours.sub" : "hud.ctf.yours.wait");
                return;
            }
            into.Main = new HudText(team == 0 ? "hud.team.red" : "hud.team.blue");
            into.Sub = new HudText(FlagOf(team, out _, out _) != FlagState.Home ? "hud.ctf.role.recover" : "hud.ctf.role.attack");
        }

        // The enemy's flag to take; carrying it, your base; your own flag when it is away from home.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !local.IsInWorld) return;
            int team = HudTeam(local), enemy = 1 - team;
            bool carrying = local.Badge == CarrierBadge;
            var enemyState = FlagOf(enemy, out var enemyAt, out var enemyCarrier);
            if (!carrying && enemyCarrier != local)
                into.Add(new HudArrow { Icon = HudIcon.Flag, Position = enemyAt, Team = enemy, Primary = enemyState != FlagState.Carried, OnScreen = true });
            if (carrying)
                into.Add(new HudArrow { Icon = HudIcon.Flag, Position = BaseOf(TeamName(team)), Team = team, Primary = true, OnScreen = true });
            var ownState = FlagOf(team, out var ownAt, out _);
            if (ownState != FlagState.Home)
                into.Add(new HudArrow { Icon = HudIcon.Flag, Position = ownAt, Team = team, Primary = !carrying && enemyState == FlagState.Carried, OnScreen = true });
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }
}
