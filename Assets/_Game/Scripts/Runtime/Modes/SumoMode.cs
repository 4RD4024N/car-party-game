using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Push everyone off the arena; the last car standing scores. Each round is played on one of the
    /// <see cref="SumoArenaSet"/>'s arenas (shapes, holes, levels, obstacles); falling below its floor eliminates.
    /// With the host's team sumo (<see cref="MatchRules.SumoTeams"/>) it is Kırmızı against Mavi, in the sizes the
    /// host set: the last team with a car standing scores, every one of its players.
    /// <para>
    /// A car that falls is a knock-off for whoever shoved it last (a crash in the last few seconds, or leaning on it
    /// toward the drop), shown in everyone's HUD. When the clock runs out with several still standing, knock-offs
    /// decide: the survivors with the most (in teams: the team with more cars standing, then more knock-offs). From the
    /// start the floor itself moves now and then (a patch heaving up, a bar sweeping round); the last
    /// <see cref="SuddenDeath"/> seconds are sudden death: those, the wind and the boulders come one after the other.
    /// </para>
    /// </summary>
    public class SumoMode : GameMode
    {
        [Tooltip("Without an arena set: eliminated below this height.")]
        [SerializeField] float eliminationHeight = -3f;
        [SerializeField] SumoArenaSet arenas;
        [Tooltip("Eliminated this far below the arena's floor.")]
        [SerializeField] float eliminationDepth = 3f;
        [SerializeField] float spawnLift = 0.3f;
        [Tooltip("Always this map (its scene's name, e.g. Map_Sumo_Pinball), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        SumoArenaSet.Arena arena;

        // ================= The maps =================

        // The map scenes whose names the tables have ("map." + scene; an unknown scene - an old island: no name). The
        // editor's upkeep lists them (PrototypeBuilder.SumoMaps).
        static readonly HashSet<string> MapScenes = new()
        {
            "Map_Sumo_01_dohyo", "Map_Sumo_Pinball", "Map_Sumo_Roof", "Map_Sumo_Station", "Map_Sumo_05_tiers", "Map_Sumo_06_market",
        };

        /// <summary>This round's map's name in this machine's language (empty for an unknown one).</summary>
        public string MapName => MapScenes.Contains(MapScene ?? string.Empty) ? Loc.T("map." + MapScene) : string.Empty;

        // A word, after the mode's own rule, on a map's twist a player would not guess before it takes the floor away
        // (a key: "mode.sumo.tip." + scene).
        static readonly HashSet<string> MapTips = new() { "Map_Sumo_01_dohyo", "Map_Sumo_Pinball", "Map_Sumo_Station" };

        string MapTip => MapTips.Contains(MapScene ?? string.Empty) ? " " + Loc.T("mode.sumo.tip." + MapScene) : string.Empty;

        /// <summary>Host, before a round: the map set in <see cref="onlyMap"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        public const string RedTeam = "KIRMIZI";
        public const string BlueTeam = "MAVİ";
        static readonly Color32 Red = new(230, 60, 50, 255);
        static readonly Color32 Blue = new(40, 120, 240, 255);

        readonly List<NetworkPlayer> alive = new();
        int startingPlayers;
        // Host, in team sumo: this round's Kırmızı and everyone in it (null: everyone for themselves).
        HashSet<NetworkPlayer> red;
        List<NetworkPlayer> everyone = new();

        bool TeamPlay => red != null;
        bool IsRed(NetworkPlayer p) => red != null && red.Contains(p);
        int RedAlive => alive.Count(IsRed);
        int BlueAlive => alive.Count - RedAlive;
        bool Opponents(NetworkPlayer a, NetworkPlayer b) => a != b && (!TeamPlay || IsRed(a) != IsRed(b));

        /// <summary>Seconds at the end of the round that are sudden death (the hazards one after the other).</summary>
        public const float SuddenDeath = 20f;
        // A fall counts for the last car that shoved it this recently; leaning on it this close counts as a shove.
        const float CreditWindow = 5f;
        const float LeanReach = 4.5f;

        // Host: knock-offs this round, and who last shoved each car (and when).
        readonly Dictionary<NetworkPlayer, int> knockOffs = new();
        readonly Dictionary<NetworkPlayer, (NetworkPlayer by, float at)> lastShove = new();
        bool playing;

        int KnockOffs(NetworkPlayer p) => p ? knockOffs.GetValueOrDefault(p) : 0;
        int TeamKnockOffs(bool redTeam) => everyone.Where(p => p && IsRed(p) == redTeam).Sum(KnockOffs);

        public override string DisplayName => Loc.T("mode.sumo.name");
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override bool PlaysInTeams => TeamPlay;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in knockOffs)
                if (p) yield return ("feat.sumo.knocks", "featunit.sumo.knocks", p, count);
        }
        public override string Instructions => Loc.T(GameManager.Instance && GameManager.Instance.Rules.SumoTeams && !GameManager.Instance.IsFinalRound
            ? "mode.sumo.rules.teams" : "mode.sumo.rules") + MapTip;
        public IReadOnlyList<NetworkPlayer> Alive => alive;

        /// <summary>This round's arena (null without an arena set).</summary>
        public SumoArenaSet.Arena Arena => arena;

        float EliminationHeight => arena != null ? arena.FloorY - eliminationDepth : eliminationHeight;

        public override void PrepareRound()
        {
            if (arenas) arena = arenas.Pick(needHill: false);
            var gm = GameManager.Instance;
            var players = NetworkPlayer.All;
            // A tie-break final is everyone for themselves, whatever the room's sumo.
            red = gm && gm.Rules.SumoTeams && !gm.IsFinalRound && players.Count >= 2 ? Teams.FirstTeam(players, gm.Rules.SumoRedCount(players.Count)) : null;
        }

        public override Pose GetSpawnPose(int slot) => arena != null ? arena.SpawnPose(slot, spawnLift) : base.GetSpawnPose(slot);

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (TeamPlay ? RedAlive == 0 || BlueAlive == 0
                : startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            everyone = new List<NetworkPlayer>(players);
            knockOffs.Clear();
            lastShove.Clear();
            playing = sudden = false;
            if (!TeamPlay) return;
            foreach (var p in players)
            {
                p.SetTeamColor(IsRed(p) ? Red : Blue);
                p.SetBadge(IsRed(p) ? RedTeam : BlueTeam);
            }
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            NoteLeaning();
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                var player = alive[i];
                if (!player)
                {
                    alive.RemoveAt(i);
                    continue;
                }
                if (player.transform.position.y >= EliminationHeight) continue;
                player.SetInWorld(false);
                alive.RemoveAt(i);
                CreditFall(player);
            }
            TickHazards();
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            lastShove.Remove(player);
        }

        // ================= Knock-offs (host) =================

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        // A crash between two cars on opposite sides: the one hit was last shoved by the other (each car's own machine
        // reports its own side of it, so both cars get the other noted).
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (!victim || !by || !alive.Contains(victim) || !Opponents(victim, by)) return;
            lastShove[victim] = (by, Time.time);
        }

        // A slow shove sends no crash: an opponent close against a car and driving into it counts as shoving it too.
        void NoteLeaning()
        {
            if (!playing) return;
            foreach (var victim in alive)
            {
                if (!victim) continue;
                foreach (var other in alive)
                {
                    if (!other || !other.Car || !Opponents(victim, other)) continue;
                    Vector3 off = Flat(victim.transform.position - other.transform.position);
                    if (off.sqrMagnitude > LeanReach * LeanReach || off.sqrMagnitude < 0.01f) continue;
                    if (Vector3.Dot(Flat(other.Car.Velocity), off.normalized) > 1f) lastShove[victim] = (other, Time.time);
                }
            }
        }

        // The car just fell: a knock-off for whoever shoved it last, if that was recent; else it fell on its own.
        void CreditFall(NetworkPlayer fallen)
        {
            if (!lastShove.TryGetValue(fallen, out var shove) || !shove.by || Time.time - shove.at > CreditWindow) return;
            lastShove.Remove(fallen);
            int count = KnockOffs(shove.by) + 1;
            knockOffs[shove.by] = count;
            shove.by.SetModeValue(count);
        }

        // ================= The arena's hazards (host) =================

        // Every 10-16 s something happens on the platform, two seconds' warning first. Before sudden death it is the
        // floor itself, in small doses: a round patch of it heaving up somewhere (cars on it lifted and slid off), or a
        // bar coming up at the middle and sweeping round. In sudden death those take their turn with a gust sweeping
        // across that pushes every car the same way (into the drop, unless you fight it) and - where the floor runs
        // flat across - a boulder dropping in at one edge and rolling over to the other. Never the same twice running.
        readonly HazardClock hazards = new(new Vector2(10f, 16f));
        const float GustPush = 6.5f;      // m/s² at full blow
        const float BoulderSize = 3.4f;   // m across
        const float BoulderSpeed = 13f;   // m/s
        const float RiserSize = 4.6f;     // m across
        const float RiserHeight = 1.2f;   // m it comes up
        const float RiserWarn = 2f;       // s, rising all the while
        const float RiserStay = 5f;       // s up before it is gone (sinking over the last ArenaHazardView.RiserSink of them)
        const int RiserTries = 8;         // random spots tried for level floor under it
        const float BarWidthShare = 0.7f; // of the platform's width, its length
        const float BarHeight = 0.6f;     // m tall
        const float BarWarn = 2f;         // s, rising all the while
        const float BarTurns = 1f;        // full turns before it sinks (ArenaHazardView.BarTurnSeconds each)
        byte lastKind;                    // the last one started: not again right after

        // Sudden death: the next one a couple of seconds after the last, a little stronger (this clock, not the round's).
        const float SuddenGustScale = 1.3f;
        static readonly Vector2 SuddenGap = new(1.5f, 3f);
        static readonly byte[] SuddenKinds = { ArenaHazard.Gust, ArenaHazard.Boulder, ArenaHazard.Riser, ArenaHazard.Bar };
        bool sudden;
        double suddenNextAt;

        public override void OnPlayingStarted()
        {
            playing = true;
            lastKind = ArenaHazard.None;
            hazards.Reset(first: 12f);
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void TickHazards()
        {
            var net = PartyModeNet.Instance;
            if (!net || IsRoundOver) return;
            if (!sudden && TimeRemaining <= SuddenDeath)
            {
                // Into sudden death: the one blowing now plays out, the next comes right after it.
                sudden = true;
                var now = net.Hazard;
                suddenNextAt = (now.Kind != ArenaHazard.None ? System.Math.Max(net.ServerNow, now.StartsAt + now.Duration) : net.ServerNow) + 1.0;
            }
            if (sudden ? !net.IsSpawned || net.ServerNow < suddenNextAt : !hazards.Due) return;
            var started = StartHazard();
            if (sudden) suddenNextAt = started.StartsAt + started.Duration + Random.Range(SuddenGap.x, SuddenGap.y);
        }

        ArenaHazard StartHazard()
        {
            Vector3 middle = ArenaMiddle;
            float radius = ArenaRadius(middle);
            float floor = arena != null ? arena.FloorY : middle.y;
            byte kind = NextKind();
            ArenaHazard? hazard = kind switch
            {
                ArenaHazard.Riser => Riser(middle, radius, floor) ?? Bar(middle, radius, floor),
                ArenaHazard.Bar => Bar(middle, radius, floor),
                ArenaHazard.Boulder => Boulder(middle, radius, floor),
                _ => null,
            };
            // The floor not level where the boulder would roll: the gust instead (it blows anywhere).
            var started = hazards.Start(hazard ?? Gust(middle, radius, floor));
            lastKind = started.Kind;
            Debug.Log($"[CarParty] Sumo hazard: kind {started.Kind} at {started.A} for {started.Duration:0.0} s{(sudden ? " (sudden death)" : string.Empty)}");
            return started;
        }

        // Before sudden death only the floor moves, riser and bar by turns; in it any of the four but the one just
        // played.
        byte NextKind()
        {
            if (!sudden)
            {
                if (lastKind == ArenaHazard.Riser) return ArenaHazard.Bar;
                if (lastKind == ArenaHazard.Bar) return ArenaHazard.Riser;
                return Random.value < 0.5f ? ArenaHazard.Riser : ArenaHazard.Bar;
            }
            byte kind;
            do
            {
                kind = SuddenKinds[Random.Range(0, SuddenKinds.Length)];
            } while (kind == lastKind);
            return kind;
        }

        // Across the arena, a little off its middle: from one edge to the other - where the floor runs level all the way.
        ArenaHazard? Boulder(Vector3 middle, float radius, float floor)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-0.35f, 0.35f) * radius;
            Vector3 from = middle - dir * radius + side, to = middle + dir * radius + side;
            from.y = to.y = floor;
            if (!FlatAcross(from, to, floor)) return null;
            return new ArenaHazard
            {
                Kind = ArenaHazard.Boulder, Warn = 2.5f, Duration = Vector3.Distance(from, to) / BoulderSpeed,
                A = from, B = to, Size = BoulderSize,
            };
        }

        ArenaHazard Gust(Vector3 middle, float radius, float floor)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            return new ArenaHazard
            {
                Kind = ArenaHazard.Gust, Warn = 2f, Duration = Random.Range(3f, 4.5f),
                A = new Vector3(middle.x, floor, middle.z), B = dir * (GustPush * (sudden ? SuddenGustScale : 1f)), Size = radius + 8f,
            };
        }

        // A patch of the floor somewhere between the middle and the edge, level under the whole of it (no hole, step or
        // gap); none found in a few tries: none (B.y is how high it comes up).
        ArenaHazard? Riser(Vector3 middle, float radius, float floor)
        {
            for (int i = 0; i < RiserTries; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 spot = middle + dir * (Random.Range(0.15f, 0.65f) * radius);
                spot.y = floor;
                Vector3 along = dir * (RiserSize * 0.6f);
                Vector3 across = Vector3.Cross(Vector3.up, dir) * (RiserSize * 0.6f);
                if (!FlatAcross(spot - along, spot + along, floor) || !FlatAcross(spot - across, spot + across, floor)) continue;
                return new ArenaHazard
                {
                    Kind = ArenaHazard.Riser, Warn = RiserWarn, Duration = RiserStay,
                    A = spot, B = Vector3.up * RiserHeight, Size = RiserSize,
                };
            }
            return null;
        }

        // At the island's middle, heading any way, most of the platform's width long (B.y is how tall it stands).
        ArenaHazard Bar(Vector3 middle, float radius, float floor) => new()
        {
            Kind = ArenaHazard.Bar, Warn = BarWarn, Duration = BarTurns * ArenaHazardView.BarTurnSeconds + ArenaHazardView.BarSink,
            A = new Vector3(middle.x, floor, middle.z), B = Vector3.up * BarHeight, Size = BarWidthShare * 2f * radius,
            Yaw = Random.Range(0f, 360f),
        };

        // How far the arena reaches from its middle: its furthest start and a little more.
        float ArenaRadius(Vector3 middle)
        {
            var spots = arena != null ? arena.spawns : spawnPoints;
            float far = 0f;
            foreach (var s in spots)
                if (s) far = Mathf.Max(far, Flat(s.position - middle).magnitude);
            return Mathf.Max(12f, far + 4f);
        }

        // The floor runs level along the line (no hole, gap or step a ball would float over or roll through).
        internal static bool FlatAcross(Vector3 from, Vector3 to, float floor)
        {
            int steps = Mathf.Max(4, Mathf.CeilToInt(Vector3.Distance(from, to) / 2f));
            for (int i = 1; i < steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)steps);
                if (!Physics.Raycast(new Vector3(p.x, floor + 6f, p.z), Vector3.down, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore))
                    return false;
                if (hit.rigidbody || Mathf.Abs(hit.point.y - floor) > 0.6f) return false;
            }
            return true;
        }

        public override List<NetworkPlayer> EndRound()
        {
            HazardClock.Stop();
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            alive.RemoveAll(p => !p);
            if (!TeamPlay)
            {
                // The last one standing; at the whistle, of those still standing, the ones with the most knock-offs
                // (none for anyone: all of them, as before).
                if (alive.Count <= 1) return new List<NetworkPlayer>(alive);
                int most = alive.Max(KnockOffs);
                return alive.Where(p => KnockOffs(p) == most).ToList();
            }
            // The team with more cars standing - the only one left, or the stronger at the whistle - wins, every
            // player of it; as many each goes to the team with more knock-offs; that too level is a draw.
            int redLeft = RedAlive, blueLeft = BlueAlive;
            bool? redWins = redLeft > blueLeft ? true : blueLeft > redLeft ? false : null;
            if (redWins == null && redLeft > 0)
            {
                int redKnocks = TeamKnockOffs(true), blueKnocks = TeamKnockOffs(false);
                redWins = redKnocks > blueKnocks ? true : blueKnocks > redKnocks ? false : null;
            }
            var winners = redWins == null ? new List<NetworkPlayer>()
                : everyone.Where(p => p && IsRed(p) == redWins.Value).ToList();
            foreach (var p in everyone.Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
            }
            red = null;
            return winners;
        }

        // Bots ram the car easiest to knock off (near, and out by its edge), but never drive at an edge: when there's
        // no floor ahead (an edge, the donut's hole, a gap between islands) they head back to the nearest start spot,
        // which is always on solid ground. Out by the edge themselves with a car charging at them, they step aside
        // inward rather than wait to be shoved off. The floor's own hazards (the riser, the bar) they keep off too; the
        // driver dodges the rest (BotDriver). On the station they also leave a gangway whose lights turn red, and take a
        // red-lit one for no floor (SumoStationRig). On the turntable they get out from between the tonearm and the
        // edge while the needle is down, take that stretch and the ledges round the platter for no floor, and drive
        // round the arm's head when it lies across their way (SumoPikapRig). On the pinball table they leave a
        // flipper's sweep when its lights turn red, and take that sweep, where a flipper lies and the outlane for no
        // floor (SumoPinballRig).

        // Sumo's floors have holes with floor past them (the station's pits, the market's canals, a ring's middle) and
        // ledges with a drop on three sides (the turntable's deck round its platter): a bot looks at the ground all the
        // way ahead, and backs out of a dead end.
        public override bool BotsMindGaps => true;

        // The maps too narrow for a ram at full boost, and the bots' top speed there (m/s; no boost): the roof's arms
        // with next to no rim, the station's decks between a pit and the drop with its square turns onto the gangways.
        static readonly Dictionary<string, float> NarrowMapRam = new()
        {
            { "Map_Sumo_Roof", 15f },
            { "Map_Sumo_Station", 17f },
        };

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = Plan(bot);
            // Rams at full boost took both cars off inside seconds there.
            if (NarrowMapRam.TryGetValue(MapScene ?? string.Empty, out float ram))
            {
                goal.Speed = Mathf.Min(goal.Speed, ram);
                goal.Boost = false;
            }
            KeepOffFloorHazard(bot, ref goal);
            // The station's gangways: off one whose lights have turned red, before its leaves drop.
            var station = SumoStationRig.Instance;
            if (station && station.LeavingSoon(bot.transform.position, out Vector3 deck)) goal = BotGoal.DriveTo(deck, 22f, boost: true);
            // The turntable's tonearm: out from between it and the edge while the needle is down, before it sweeps
            // back; round its head while it lies across the way to wherever the bot is going.
            var pikap = SumoPikapRig.Instance;
            if (pikap)
            {
                Vector3 at = bot.transform.position;
                // (No ram's speed and no boost: where it gets clear of the arm the deck's edge is not far.)
                if (pikap.SweptSoon(at, out Vector3 clear)) goal = BotGoal.DriveTo(clear, 11f);
                else if (goal.Active && pikap.Detour(at, goal.Target, out Vector3 round)) goal.Target = round;
            }
            // The pinball table's flippers: out of the sweep of one whose lights have turned red, up the table, before
            // it bats what is on it or - coming down - sweeps what is under it into the drain.
            var pinball = SumoPinballRig.Instance;
            if (pinball && pinball.LeaveSoon(bot.transform.position, out Vector3 upTable)) goal = BotGoal.DriveTo(upTable, 18f, boost: true);
            return goal;
        }

        // Clear of the riser before it lifts the car, and out of the bar's reach as it comes round (within a part turn
        // of either arm): outward where there is floor, else inward (riser) or on round ahead of it (bar).
        const float HazardMargin = 2.5f;  // m kept clear of the riser's edge and the bar's tips
        const float BarDodgeLead = 75f;   // degrees of turn left before the bar reaches the car: time to get clear
        void KeepOffFloorHazard(NetworkPlayer bot, ref BotGoal goal)
        {
            var net = PartyModeNet.Instance;
            if (!net || !net.IsSpawned) return;
            var hazard = net.Hazard;
            if (hazard.Kind != ArenaHazard.Riser && hazard.Kind != ArenaHazard.Bar) return;
            float t = (float)(net.ServerNow - hazard.StartsAt);
            if (t < -hazard.Warn || t > hazard.Duration) return;
            Vector3 position = bot.transform.position;
            Vector3 off = Flat(position - hazard.A);
            float clear = hazard.Size * 0.5f + HazardMargin;
            if (off.magnitude > clear) return;
            Vector3 away = off.sqrMagnitude > 0.25f ? off.normalized : Flat(bot.transform.forward).normalized;
            if (hazard.Kind == ArenaHazard.Bar)
            {
                // The turn the bar has left before an arm reaches the car (it turns the way yaw grows: clockwise from
                // above; its two arms are alike, so a half turn at most).
                Vector3 arm = Quaternion.Euler(0f, ArenaHazardView.BarYaw(hazard, t), 0f) * Vector3.forward;
                float lead = Mathf.Repeat(Vector3.SignedAngle(arm, away, Vector3.up), 180f);
                if (lead > BarDodgeLead) return;
                Vector3 outward = hazard.A + away * (clear + 2f);
                if (FloorAt(outward))
                {
                    goal = BotGoal.DriveTo(outward, 16f, boost: lead < 30f);
                    return;
                }
                // No floor out there: on round the way it turns, keeping ahead of it.
                Vector3 ahead = Vector3.Cross(Vector3.up, away);
                goal = BotGoal.DriveTo(hazard.A + (away * 0.7f + ahead).normalized * Mathf.Max(off.magnitude, 4f), 16f, boost: true);
                return;
            }
            Vector3 spot = hazard.A + away * (clear + 3f);
            if (!FloorAt(spot)) spot = position + Flat(ArenaMiddle - position).normalized * 8f;
            goal = BotGoal.DriveTo(spot, 14f);
        }

        BotGoal Plan(NetworkPlayer bot)
        {
            Vector3 position = bot.transform.position;
            Vector3 forward = Flat(bot.transform.forward).normalized;
            Vector3 middle = ArenaMiddle;
            float reach = ArenaRadius(middle);
            var target = EasiestTarget(bot, position, middle, reach);
            // No floor ahead: back to solid ground - unless the car to push is right there in front, by the edge
            // (going for it is the point; the driver still brakes once it is gone over).
            Vector3 toTarget = target ? Flat(target.transform.position - position) : Vector3.zero;
            bool pushing = target && toTarget.magnitude < 9f && Vector3.Dot(forward, toTarget.normalized) > 0.8f;
            if (!pushing && !FloorAt(position + forward * 6f)) return BotGoal.DriveTo(SafeSpot(position), 10f);
            if (Dodge(bot, position, middle, reach, out Vector3 dodge)) return BotGoal.DriveTo(dodge, 18f, boost: true);
            if (!target) return BotGoal.DriveTo(SafeSpot(position), 0f);
            // Where it will be, and the way out from the middle through it: hit it from the middle's side so the shove
            // drives it toward the drop, not along the edge or back into the middle.
            Vector3 meet = Intercept(bot, target, 1.2f);
            Vector3 outward = Flat(meet - ArenaMiddle);
            Vector3 toMeet = Flat(meet - position);
            float distance = toMeet.magnitude;
            outward = outward.sqrMagnitude > 1f ? outward.normalized : toMeet.normalized;
            // On the wrong side of it (between it and the drop, or level with it): round to its inside first - but
            // the reckless ones ram straight in.
            if (distance > 6f && Aggression(bot) < 0.75f && Vector3.Dot(-toMeet.normalized, -outward) < 0.2f)
            {
                Vector3 inside = meet - outward * 9f;
                if (FloorAt(inside)) return BotGoal.DriveTo(inside, 22f);
            }
            if (distance > 8f && !FloorAt(position + toMeet.normalized * 7f)) return BotGoal.DriveTo(SafeSpot(position), 12f);
            return BotGoal.DriveTo(meet + outward * 2f, 28f, boost: distance < 30f || Aggression(bot) > 0.6f);
        }

        // How far out from the middle a point is, 0 the middle .. 1 the arena's reach.
        static float OutBy(Vector3 point, Vector3 middle, float reach) => Mathf.Clamp01(Flat(point - middle).magnitude / reach);

        // The opponent to go for: the nearest, but one out by the drop is worth a detour of up to ~14 m (the reckless
        // ones care less for the detour); one in the middle is not.
        NetworkPlayer EasiestTarget(NetworkPlayer bot, Vector3 position, Vector3 middle, float reach)
        {
            NetworkPlayer best = null;
            float bestScore = float.MaxValue;
            float detour = Mathf.Lerp(10f, 16f, Aggression(bot));
            foreach (var p in alive)
            {
                if (!p || !p.IsInWorld || !Opponents(bot, p)) continue;
                // Gone over already (no floor under it, or dropping below it): nothing left to push.
                if (!BotDriver.FixedGroundUnder(p.transform.position) || p.transform.position.y < position.y - 1.2f) continue;
                float edge = OutBy(p.transform.position, middle, reach);
                float score = Flat(p.transform.position - position).magnitude - edge * edge * detour;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        // Out by the edge with an opponent charging straight at it: a point to the side of its path and inward, on
        // solid ground (the bold ones stand their ground more often).
        bool Dodge(NetworkPlayer bot, Vector3 position, Vector3 middle, float reach, out Vector3 dodge)
        {
            dodge = position;
            if (OutBy(position, middle, reach) < 0.62f || Aggression(bot) > 0.85f) return false;
            foreach (var p in alive)
            {
                if (!p || !p.Car || !p.IsInWorld || !Opponents(bot, p)) continue;
                Vector3 toBot = Flat(position - p.transform.position);
                float distance = toBot.magnitude;
                if (distance > 14f || distance < 1f) continue;
                Vector3 velocity = Flat(p.Car.Velocity);
                float closing = Vector3.Dot(velocity, toBot / distance);
                if (closing < 6f || closing < velocity.magnitude * 0.85f) continue; // not coming straight at it
                Vector3 side = Vector3.Cross(Vector3.up, velocity.normalized);
                Vector3 inward = Flat(middle - position).normalized;
                if (Vector3.Dot(side, inward) < 0f) side = -side;
                dodge = position + (side + inward * 0.6f).normalized * 9f;
                return FloorAt(dodge);
            }
            return false;
        }

        Vector3 ArenaMiddle => arena != null && arena.center ? arena.center.position : SpawnCenter;

        // Solid, fixed ground under a point (props and cars don't count).
        bool FloorAt(Vector3 point)
        {
            // A gangway of the station with its lights red is no floor to count on, level as it may still be.
            var station = SumoStationRig.Instance;
            if (station && station.Unsafe(point)) return false;
            // Nor are the turntable's ledges round its platter, or its deck between the tonearm and the edge the arm
            // is about to sweep back to.
            var pikap = SumoPikapRig.Instance;
            if (pikap && pikap.Unsafe(point)) return false;
            // Nor the pinball table's outlane, where its flippers lie, or a flipper's sweep while its lights are red.
            var pinball = SumoPinballRig.Instance;
            if (pinball && pinball.Unsafe(point)) return false;
            float floor = arena != null ? arena.FloorY : EliminationHeight + 3f;
            var origin = new Vector3(point.x, Mathf.Max(point.y, floor) + 4f, point.z);
            return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 7f + Mathf.Max(0f, point.y - floor), ~0,
                       QueryTriggerInteraction.Ignore)
                   && !hit.rigidbody && hit.point.y > floor - 0.5f;
        }

        Vector3 SafeSpot(Vector3 from)
        {
            var spots = arena != null ? arena.spawns : spawnPoints;
            Vector3 best = arena != null && arena.center ? arena.center.position : SpawnCenter;
            float bestDistance = float.MaxValue;
            foreach (var s in spots)
            {
                if (!s) continue;
                float d = Flat(s.position - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = s.position;
                }
            }
            return best;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        // ================= HUD (every machine, from replicated state) =================

        // ================= The HUD as data (every machine, replicated state only; task M-03) =================
        // Standing is being in the world; a car's knock-offs are its ModeValue; the teams are the badges. When each car
        // fell is noted here as this machine sees it (the order of the fallen on the tower).

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        bool hudSudden;

        public override HudArchetype HudLayout => HudArchetype.Elimination;
        public override string HudMetricKey => "hud.metric.knocks";

        static int HudTeam(NetworkPlayer p) => !p ? -1 : p.Badge == RedTeam ? 0 : p.Badge == BlueTeam ? 1 : -1;

        static bool InSuddenDeath
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= SuddenDeath;
            }
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            if (!quiet)
            {
                // A fall with a knock-off counted in the same look: who shoved whom, in the feed.
                NetworkPlayer by = null;
                foreach (var p in NetworkPlayer.All)
                    if (p && hud.Changed(p, p.ModeValue, out int was) && p.ModeValue > was) by = p;
                var local = NetworkPlayer.Local;
                foreach (var fallen in hudFell)
                {
                    if (fallen == local) HudEvents.Raise(HudEvent.Center(new HudText("hud.elim.you")));
                    else HudEvents.Raise(by ? HudEvent.Feed(HudIcon.Explosion, by, fallen) : HudEvent.Feed(HudIcon.Skull, fallen));
                    // The sound of it: air rushing past the one going over (all around you when it is you), and a hit
                    // with a little sting for whoever shoved them off.
                    if (fallen == local) Audio.SoundBank.Play2D(Audio.SoundBank.FallWhoosh, 0.8f);
                    else if (fallen) Audio.SoundBank.PlayAt(Audio.SoundBank.FallWhoosh, fallen.transform.position, 1f);
                    if (by && by == local && fallen != local) Audio.SoundBank.Play2D(Audio.SoundBank.KnockOff, 0.8f);
                }
            }
            else
                foreach (var p in NetworkPlayer.All)
                    if (p) hud.Changed(p, p.ModeValue, out _);
            bool sudden = InSuddenDeath;
            if (sudden && !hudSudden && !quiet)
            {
                HudEvents.Raise(HudEvent.Center(new HudText("hud.elim.sudden"), new HudText("hud.sumo.sudden.sub")));
                Audio.SoundBank.Play2D(Audio.SoundBank.SuddenDeath, 0.8f);
            }
            hudSudden = sudden;
        }

        // The tower: standing first, the fallen under them by when they fell; each one's knock-offs.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            hud.EliminationRow(ref entry);
            entry.Team = HudTeam(player);
            if (player.ModeValue > 0)
            {
                entry.Kind = HudValueKind.Count;
                entry.Value = player.ModeValue;
                entry.Badge = HudIcon.Explosion;
            }
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapScenes.Contains(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            int red = 0, blue = 0;
            bool teams = false;
            foreach (var p in NetworkPlayer.All)
            {
                int team = HudTeam(p);
                teams |= team >= 0;
                if (!p || !p.IsInWorld) continue;
                if (team == 0) red++;
                else if (team == 1) blue++;
            }
            if (teams)
            {
                into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.team.left.red", Value = red, Team = 0 });
                into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.team.left.blue", Value = blue, Team = 1 });
            }
            else into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            if (InSuddenDeath) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.elim.sudden.chip", GameManager.Instance.RoundTimeRemaining));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            hud.EliminationPlate(local, into);
            if (local && local.IsInWorld) into.Sub = new HudText("hud.sumo.knocks", local.ModeValue);
        }
    }
}
