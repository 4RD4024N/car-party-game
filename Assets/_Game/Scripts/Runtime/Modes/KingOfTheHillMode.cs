using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Hold the ring in the middle of the platform: time only counts while you are the only car inside.
    /// First to <see cref="targetSeconds"/> (or the most time when the clock runs out) scores.
    /// Cars pushed off the platform come back after a short delay.
    /// <para>
    /// Every so often the arena's hazards (<see cref="HazardClock"/>) strike the ring: a gust across it or a boulder
    /// rolling through it, so a king sitting still in the middle is not safe for long. The king's time floats over
    /// its car for everyone. The clock running out while someone other than the leader is in the ring is overtime
    /// (up to <see cref="OvertimeMax"/> seconds): the round goes on until the ring is empty or the leader's alone.
    /// </para><para>
    /// With the host's team crown (<see cref="MatchRules.HillTeams"/>) it is Kırmızı against Mavi: the ring counts for
    /// a team while only its cars are in it (any number of them), and the first team to the target wins, every player.
    /// </para>
    /// </summary>
    public class KingOfTheHillMode : GameMode
    {
        [SerializeField] Transform hill;
        [SerializeField] float hillRadius = 4.5f;
        [SerializeField] float targetSeconds = 15f;
        [SerializeField] float fallHeight = -3f;
        [SerializeField] float respawnDelay = 1.5f;
        [Tooltip("Played on the arenas of this set that have a ring (overrides hill / hillRadius / fallHeight).")]
        [SerializeField] SumoArenaSet arenas;
        [SerializeField] float spawnLift = 0.3f;
        [Tooltip("Always this map (its scene's name, e.g. Map_Hill_03), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;

        SumoArenaSet.Arena arena;

        /// <summary>The longest overtime (s) the round plays on past its clock while the ring is fought over.</summary>
        public const float OvertimeMax = 20f;
        // A king this close to the target (s) is about to win: everyone is told, every bot goes for it.
        const float ClosingIn = 4f;
        const string KingBadge = "KRAL";

        /// <summary>This round's ring.</summary>
        public Transform Hill => hill;

        // ================= The maps =================

        // Each map scene's name on screen (an unknown scene - an old sumo island: no name).
        static readonly Dictionary<string, string> MapNames = new()
        {
            { "Map_Hill_01", "Sirk Çadırı" },
            { "Map_Hill_02", "Dev Doğum Günü Pastası" },
            { "Map_Hill_03", "Dev Satranç Parkı" },
            { "Map_Hill_04", "Deniz Feneri Kayası" },
        };

        /// <summary>This round's map's name (empty for an unknown one).</summary>
        public string MapName => MapNames.TryGetValue(MapScene ?? string.Empty, out var name) ? name : string.Empty;

        string MapPrefix => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + ": ";
        string MapTag => string.IsNullOrEmpty(MapName) ? string.Empty : MapName + "   ·   ";

        /// <summary>Host, before a round: the map set in <see cref="onlyMap"/>, or another than last time.</summary>
        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        // The map's own hazards stand in for the gust and the boulder: the big top's cannon and trapeze, the islet's
        // wave and buoys.
        static bool MapOwnsHazards => HillCircusRig.OwnsHazards || HillLighthouseTide.OwnsArenaHazards;

        public override void PrepareRound()
        {
            var gm = GameManager.Instance;
            var players = NetworkPlayer.All;
            red = gm && gm.Rules.HillTeams && !gm.IsFinalRound && players.Count >= 2
                ? Teams.FirstTeam(players, gm.Rules.HillRedCount(players.Count)) : null;
            if (!arenas) return;
            arena = arenas.Pick(needHill: true);
            if (arena == null) return;
            hill = arena.hill;
            hillRadius = arena.hillRadius;
            fallHeight = arena.FloorY - 3f;
        }

        public override Pose GetSpawnPose(int slot) => arena != null ? arena.SpawnPose(slot, spawnLift) : base.GetSpawnPose(slot);

        readonly Dictionary<NetworkPlayer, float> held = new();
        readonly Dictionary<NetworkPlayer, float> respawnAt = new();
        NetworkPlayer king;
        bool contested;
        // Host: someone other than the sole leader is in the ring (what keeps overtime going), and overtime so far.
        bool challenged;
        float overtime;
        int shownSeconds = -1;
        bool playing;
        // Host, in the team crown: this round's Kırmızı (null: everyone for themselves), the ring time of each team
        // (0 Kırmızı, 1 Mavi), and everyone who started.
        HashSet<NetworkPlayer> red;
        readonly float[] teamHeld = new float[2];
        readonly List<NetworkPlayer> everyone = new();
        static readonly Color32 RedPaint = new(230, 60, 50, 255);
        static readonly Color32 BluePaint = new(40, 120, 240, 255);

        bool TeamPlay => red != null;
        bool IsRed(NetworkPlayer p) => red != null && red.Contains(p);
        int TeamOf(NetworkPlayer p) => IsRed(p) ? 0 : 1;
        bool Opponents(NetworkPlayer a, NetworkPlayer b) => a != b && (!TeamPlay || IsRed(a) != IsRed(b));
        public override bool PlaysInTeams => TeamPlay;

        // Each one's time in the ring (its own: not in the team crown).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, seconds) in held)
                if (p && seconds > 0f) yield return ("Halka Bekçisi", "sn halkada", p, seconds);
        }

        bool InOvertime => TimeRemaining <= 0f && challenged && overtime < OvertimeMax;

        public override string DisplayName => "TAÇ KAPMA";

        // Bots head for the ring, shove whoever else is in it, and otherwise sit in the middle - meeting a car about to
        // come in nose first at the ring's edge. A king about to win draws every bot, from wherever it is.
        // On a map with a raised ring the way up is routed: the big top's ramps, the islet's causeways.
        // The raised rings reached by narrow ramps (big top, cake spiral, islet causeways): the bots follow the map's
        // own route there - the arena grid's cells are too coarse for those ramps and would stop them at the foot.
        public override bool BotsUseGrid => !(HillCircusRig.OwnsHazards || HillLighthouseTide.OwnsArenaHazards || HillCakeShow.Active);

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = HillCircusRig.RouteGoal(bot, HillBotGoal(bot));
            if (!goal.Active || !bot || !hill) return goal;
            // Still on the way up: the route's point, at the speed its bends take (no boost on a narrow ramp).
            if (HillLighthouseTide.Route(bot.transform.position, goal.Target, out Vector3 target, out float speed)
                || HillCakeShow.Route(bot.transform.position, hill.position, goal.Target, out target, out speed))
            {
                goal.Target = target;
                goal.Speed = speed;
                goal.Boost = false;
            }
            return goal;
        }

        BotGoal HillBotGoal(NetworkPlayer bot)
        {
            if (!hill) return BotGoal.None;
            Vector3 center = hill.position;
            Vector3 offset = bot.transform.position - center;
            offset.y = 0f;
            float distance = offset.magnitude;
            // A rival in the ring: hit it where it is heading, from the middle's side (out of the ring with it), on the
            // way in too; alone in the ring, sit on the middle.
            var rival = NearestOpponent(bot, p => InHill(p) && Opponents(bot, p));
            bool urgent = king && king != bot && king.IsInWorld && held.GetValueOrDefault(king) >= targetSeconds - ClosingIn;
            if (urgent) rival = king;
            if (rival && (distance < 60f || urgent))
            {
                Vector3 meet = Intercept(bot, rival, 1f);
                Vector3 outward = meet - center;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 0.5f ? outward.normalized : bot.transform.forward;
                return BotGoal.DriveTo(meet + outward * 1.5f, distance > hillRadius ? 26f : 18f, boost: true);
            }
            if (distance <= hillRadius)
            {
                // Holding it: a car closing in from outside is met at the edge, nose to it, not taken on the door.
                var comer = NearestOpponent(bot, p => !InHill(p) && Opponents(bot, p));
                if (comer)
                {
                    Vector3 from = comer.transform.position - center;
                    from.y = 0f;
                    // The bold ones don't wait for it: one rushing in gets rammed on its way in.
                    Vector3 closing = comer.Car ? comer.Car.Velocity : Vector3.zero;
                    closing.y = 0f;
                    bool rushing = from.sqrMagnitude > 0.25f && Vector3.Dot(closing, -from.normalized) > 3f;
                    if (rushing && from.magnitude < hillRadius + 6f && Aggression(bot) > 0.35f)
                        return BotGoal.DriveTo(Intercept(bot, comer, 0.6f) + from.normalized * 2f, 14f);
                    if (from.magnitude < hillRadius + 10f && from.sqrMagnitude > 0.25f)
                        return BotGoal.DriveTo(center + from.normalized * hillRadius * 0.45f, 0f);
                }
            }
            if (distance > hillRadius * 0.7f) return BotGoal.DriveTo(center, distance > 15f ? 22f : 16f, boost: distance > hillRadius);
            return BotGoal.DriveTo(center, 0f);
        }
        public override string Instructions => MapPrefix + (GameManager.Instance && GameManager.Instance.Rules.HillTeams && !GameManager.Instance.IsFinalRound
            ? "Takım taç: halkada sadece senin takımın varken süre işler! Süresi dolan ilk takım kazanır."
            : "Ortadaki halkada tek başına kal! Süresi dolan ilk kral kazanır.");

        public override bool IsRoundOver =>
            (TimeRemaining <= 0f && !InOvertime) || held.Values.Any(t => t >= targetSeconds)
            || (TeamPlay && (teamHeld[0] >= targetSeconds || teamHeld[1] >= targetSeconds)) || (Players != null && Players.Count == 0);

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            held.Clear();
            respawnAt.Clear();
            foreach (var p in players) held[p] = 0f;
            king = null;
            contested = challenged = playing = false;
            overtime = 0f;
            shownSeconds = -1;
            teamHeld[0] = teamHeld[1] = 0f;
            holder = -1;
            everyone.Clear();
            everyone.AddRange(players.Where(p => p));
            if (!TeamPlay) return;
            foreach (var p in everyone)
            {
                p.SetTeamColor(IsRed(p) ? RedPaint : BluePaint);
                p.SetBadge(IsRed(p) ? SumoMode.RedTeam : SumoMode.BlueTeam);
            }
        }

        // Host, in the team crown: which team holds the ring now (-1: nobody, or both in it).
        int holder = -1;

        void TickTeams(List<NetworkPlayer> inside, float deltaTime)
        {
            bool anyRed = inside.Any(IsRed), anyBlue = inside.Any(p => !IsRed(p));
            contested = anyRed && anyBlue;
            holder = contested || inside.Count == 0 ? -1 : anyRed ? 0 : 1;
            if (holder >= 0) teamHeld[holder] += deltaTime;
            // Overtime goes on while a car of the team behind (or of either, level) is in the ring.
            int lead = teamHeld[0] > teamHeld[1] ? 0 : teamHeld[1] > teamHeld[0] ? 1 : -1;
            challenged = inside.Any(p => lead < 0 || TeamOf(p) != lead);
            foreach (var p in everyone)
                if (p) p.SetModeValue(Mathf.FloorToInt(teamHeld[TeamOf(p)]));
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            hazards.Reset(first: 15f);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            HandleFalls(); // even without a ring: nobody falls forever
            if (!hill) return;

            var inside = Players.Where(p => p && p.IsInWorld && InHill(p)).ToList();
            if (TeamPlay)
            {
                TickTeams(inside, deltaTime);
                if (TimeRemaining <= 0f) overtime += deltaTime;
                TickHazards();
                return;
            }
            contested = inside.Count > 1;
            var newKing = inside.Count == 1 ? inside[0] : null;
            if (newKing != king)
            {
                if (king) king.SetBadge(string.Empty);
                king = newKing;
                shownSeconds = -1;
            }

            if (king)
            {
                held[king] = held.GetValueOrDefault(king) + deltaTime;
                int seconds = Mathf.FloorToInt(held[king]);
                king.SetModeValue(seconds);
                // The king's time over its car for everyone, a second at a time.
                if (seconds != shownSeconds)
                {
                    shownSeconds = seconds;
                    king.SetBadge($"{KingBadge} {seconds}/{targetSeconds:0}");
                }
            }

            // Who keeps overtime going: anyone in the ring but the leader alone at the top.
            float best = held.Count > 0 ? held.Values.Max() : 0f;
            int leaders = held.Count(h => h.Key && Mathf.Approximately(h.Value, best));
            challenged = inside.Any(p => leaders > 1 || !Mathf.Approximately(held.GetValueOrDefault(p), best));
            if (TimeRemaining <= 0f) overtime += deltaTime;
            TickHazards();
        }

        bool InHill(NetworkPlayer p)
        {
            if (!hill) return false;
            Vector3 offset = p.transform.position - hill.position;
            return new Vector2(offset.x, offset.z).magnitude <= hillRadius && Mathf.Abs(offset.y) < 2.5f;
        }

        void HandleFalls()
        {
            foreach (var p in Players)
            {
                if (!p) continue;
                if (respawnAt.TryGetValue(p, out float time))
                {
                    if (Time.time < time) continue;
                    respawnAt.Remove(p);
                    PlaceAtSpawn(p);
                    p.SetInWorld(true);
                }
                else if (p.IsInWorld && p.transform.position.y < fallHeight && !p.TeleportPending)
                {
                    p.SetInWorld(false);
                    respawnAt[p] = Time.time + respawnDelay;
                }
            }
        }

        // Stuck or wedged (the reset key, a bot getting nowhere): out and back at a start after the fall's delay, as
        // if pushed off - never a way to keep a place in the ring.
        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player || !player.IsInWorld || respawnAt.ContainsKey(player)) return;
            player.SetInWorld(false);
            respawnAt[player] = Time.time + respawnDelay;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            held.Remove(player);
            respawnAt.Remove(player);
            if (king == player) king = null;
        }

        public override List<NetworkPlayer> EndRound()
        {
            HazardClock.Stop();
            playing = false;
            if (king) king.SetBadge(string.Empty);
            king = null;
            if (TeamPlay)
            {
                // The team with more ring time, every player of it (none held it a second, or level: a draw).
                int won = teamHeld[0] > teamHeld[1] ? 0 : teamHeld[1] > teamHeld[0] ? 1 : -1;
                var teamWinners = won < 0 || teamHeld[won] < 1f ? new List<NetworkPlayer>()
                    : everyone.Where(p => p && TeamOf(p) == won).ToList();
                foreach (var p in everyone.Where(p => p))
                {
                    p.SetBadge(string.Empty);
                    p.SetTeamColor();
                }
                red = null;
                return teamWinners;
            }
            float best = held.Count > 0 ? held.Values.Max() : 0f;
            if (best < 1f) return new List<NetworkPlayer>();
            return held.Where(h => h.Key && Mathf.Approximately(h.Value, best)).Select(h => h.Key).ToList();
        }

        // The places behind the winner: the time each held the ring.
        public override float Placing(NetworkPlayer player) => player ? held.GetValueOrDefault(player) : 0f;

        // ================= The arena's hazards (host) =================

        // Every 12-18 s, two seconds' warning first: a gust across the ring that pushes every car the same way, or -
        // where the floor runs level through it - a boulder rolling across the arena straight through the ring.
        readonly HazardClock hazards = new(new Vector2(12f, 18f));
        const float GustPush = 6f;        // m/s² at full blow
        const float BoulderSize = 3.4f;   // m across
        const float BoulderSpeed = 13f;   // m/s

        void TickHazards()
        {
            if (!playing || !hazards.Due || IsRoundOver) return;
            if (MapOwnsHazards) return;
            Vector3 middle = hill.position;
            float reach = ArenaReach(middle);
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            // Through the ring, a little off its middle: from one side of the arena to the other.
            Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-0.4f, 0.4f) * hillRadius;
            Vector3 from = middle - dir * reach + side, to = middle + dir * reach + side;
            float floor = middle.y;
            from.y = to.y = floor;
            if (Random.value < 0.5f && SumoMode.FlatAcross(from, to, floor))
            {
                hazards.Start(new ArenaHazard
                {
                    Kind = ArenaHazard.Boulder, Warn = 2.5f, Duration = Vector3.Distance(from, to) / BoulderSpeed,
                    A = from, B = to, Size = BoulderSize,
                });
                return;
            }
            hazards.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Gust, Warn = 2f, Duration = Random.Range(2.5f, 4f),
                A = new Vector3(middle.x, arena != null ? arena.FloorY : floor, middle.z), B = dir * GustPush, Size = reach + 8f,
            });
        }

        // How far the arena reaches from the ring: its furthest start and a little more.
        float ArenaReach(Vector3 middle)
        {
            var spots = arena != null ? arena.spawns : spawnPoints;
            float far = 0f;
            foreach (var s in spots)
            {
                if (!s) continue;
                Vector3 off = s.position - middle;
                off.y = 0f;
                far = Mathf.Max(far, off.magnitude);
            }
            return Mathf.Max(hillRadius + 8f, far + 4f);
        }

        // ================= HUD (every machine, from replicated state) =================

        static bool IsKing(NetworkPlayer p) => p && p.Badge.StartsWith(KingBadge);

        // ================= The HUD as data (every machine, replicated state only; task M-08) =================
        // Each car's time in the ring is its ModeValue (the team's in the team crown); the king's badge says who holds
        // it; who is in the ring now every machine sees from the cars' places (the ring itself: the host's pick, found
        // on a client as the arena's ring nearest its own car).

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1, hudHillRound = -1;
        Transform hudHill;
        float hudRadius;
        bool hudWasKing;

        public override HudArchetype HudLayout => HudArchetype.Points;
        public override string HudMetricKey => "hud.metric.hill";

        static int TeamOfHud(NetworkPlayer p) => !p ? -1 : p.TeamColorIs(RedPaint) ? 0 : p.TeamColorIs(BluePaint) ? 1 : -1;

        // This round's ring on this machine: the host's own; a client's, the arena ring nearest its car.
        Transform HudHill
        {
            get
            {
                var gm = GameManager.Instance;
                if (!gm || gm.IsServer || !arenas)
                {
                    hudRadius = hillRadius;
                    return hill;
                }
                if (hudHillRound == gm.RoundNumber && hudHill) return hudHill;
                var local = NetworkPlayer.Local;
                if (!local) return hill;
                hudHill = hill;
                hudRadius = hillRadius;
                float best = float.MaxValue;
                foreach (var a in arenas.Arenas)
                {
                    if (a == null || !a.hill) continue;
                    float d = (a.hill.position - local.transform.position).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    hudHill = a.hill;
                    hudRadius = a.hillRadius;
                }
                hudHillRound = gm.RoundNumber;
                return hudHill;
            }
        }

        bool InRing(NetworkPlayer p)
        {
            var ring = HudHill;
            if (!ring || !p || !p.IsInWorld) return false;
            Vector3 offset = p.transform.position - ring.position;
            return new Vector2(offset.x, offset.z).magnitude <= hudRadius && Mathf.Abs(offset.y) < 2.5f;
        }

        /// <summary>The ring now: 0 empty, 1 held (by <paramref name="holder"/>, or its team), 2 fought over.</summary>
        int RingState(out NetworkPlayer holder)
        {
            holder = null;
            int count = 0, team = -2;
            bool mixed = false;
            foreach (var p in NetworkPlayer.All)
            {
                if (!InRing(p)) continue;
                count++;
                holder ??= p;
                int t = TeamOfHud(p);
                if (team == -2) team = t;
                else if (t < 0 || t != team) mixed = true;
            }
            if (count == 0) return 0;
            return count == 1 || !mixed ? 1 : 2;
        }

        static bool Overtime
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.RoundTimeRemaining <= 0f;
            }
        }

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p).OrderByDescending(p => p.ModeValue));
            return hudOrder;
        }

        int PlaceOf(NetworkPlayer p)
        {
            var order = HudOrder();
            int i = order.IndexOf(p);
            while (i > 0 && order[i - 1].ModeValue == p.ModeValue) i--;
            return i + 1;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            bool king = IsKing(local);
            if (king && !hudWasKing && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.hill.yours")));
            hudWasKing = king;
            var order = HudOrder();
            var leader = order.Count > 0 && order[0].ModeValue > 0 && (order.Count == 1 || order[1].ModeValue < order[0].ModeValue) ? order[0] : null;
            if (hud.LeaderChanged(leader) && !quiet && TeamOfHud(leader) < 0) HudEvents.Raise(HudEvent.Feed(HudIcon.Crown, leader));
            hud.TrackLocal(local);
        }

        // The tower: each one's time in the ring as a bar to the target, the king crowned.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Rank = PlaceOf(player);
            entry.Team = TeamOfHud(player);
            entry.Kind = HudValueKind.Seconds;
            entry.Value = player.ModeValue;
            entry.Max = targetSeconds;
            if (IsKing(player)) entry.Badge = HudIcon.Crown;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapNames.ContainsKey(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            // The team crown: each team's time; alone: the leader's.
            var redCar = NetworkPlayer.All.FirstOrDefault(p => TeamOfHud(p) == 0);
            var blueCar = NetworkPlayer.All.FirstOrDefault(p => TeamOfHud(p) == 1);
            if (redCar || blueCar)
            {
                into.Counters.Add(new HudCounter { Icon = HudIcon.Ring, Key = "hud.team.held.red", Value = redCar ? redCar.ModeValue : 0, Max = targetSeconds, Team = 0 });
                into.Counters.Add(new HudCounter { Icon = HudIcon.Ring, Key = "hud.team.held.blue", Value = blueCar ? blueCar.ModeValue : 0, Max = targetSeconds, Team = 1 });
            }
            else
            {
                var order = HudOrder();
                into.Counters.Add(new HudCounter { Icon = HudIcon.Crown, Key = "hud.hill.lead", Value = order.Count > 0 ? order[0].ModeValue : 0, Max = targetSeconds, Team = -1 });
            }
            int ring = RingState(out var holder);
            var local = NetworkPlayer.Local;
            bool mine = holder && (holder == local || (TeamOfHud(holder) >= 0 && TeamOfHud(holder) == TeamOfHud(local)));
            into.Chips.Add(ring == 0 ? new HudChip(HudChipKind.Event, "hud.hill.ring.empty")
                : ring == 2 ? new HudChip(HudChipKind.Warning, "hud.hill.ring.contested")
                : mine ? new HudChip(HudChipKind.Mutator, "hud.hill.ring.yours")
                : new HudChip(HudChipKind.Event, "hud.hill.ring.taken"));
            if (Overtime) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.hill.overtime"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            into.Main = new HudText("hud.hill.held", local.ModeValue, targetSeconds);
            bool inside = InRing(local);
            int ring = RingState(out _);
            into.Sub = new HudText(!inside ? "hud.hill.you.out" : ring == 2 ? "hud.hill.you.contested" : "hud.hill.you.in");
            into.Trend = hud.Trend(PlaceOf(local));
        }

        // The ring, while the local car is not in it.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            var ring = HudHill;
            if (!local || !local.IsInWorld || !ring || InRing(local)) return;
            into.Add(new HudArrow { Icon = HudIcon.Ring, Position = ring.position, Team = -1, Primary = true, OnScreen = true });
        }

        // A king about to win: for the king a short line, for everyone else the call to stop it; overtime.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            var closing = NetworkPlayer.All.FirstOrDefault(p => IsKing(p) && p.IsInWorld && p.ModeValue >= targetSeconds - ClosingIn);
            if (closing && closing == local) return (default, new HudText("hud.hill.hold"));
            if (closing) return (new HudText("hud.hill.closing", player: closing), new HudText("hud.hill.closing.sub"));
            if (Overtime) return (new HudText("hud.hill.overtime.big"), new HudText("hud.hill.overtime.sub"));
            return default;
        }
    }
}
