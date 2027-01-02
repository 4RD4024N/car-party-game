using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Cops and robbers in a city (docs/CopsAndRobbers.md): the robbers take the money bags one at a time, each back to where they started before the next, and win with the last; the cops, always more of them, box a robber
    /// in until its arrest gauge is full (<see cref="CopsRules"/>). Nobody has items: it is all driving.</summary>
    public partial class CopsAndRobbersMode : GameMode
    {
        public const string CopBadge = "POLİS";
        public const string RobberBadge = "HIRSIZ";
        public static readonly Color32 PoliceBlue = new(25, 55, 150, 255);
        static readonly Color32 RobberRed = new(215, 60, 35, 255);

        [Header("Map")]
        [Tooltip("Always this map (its scene's name, e.g. Map_Cops_Gen_Kiyi), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;
        [SerializeField] Transform[] copSpawns = System.Array.Empty<Transform>();
        [SerializeField] Transform[] robberSpawns = System.Array.Empty<Transform>();
        [SerializeField] Transform[] lootPoints = System.Array.Empty<Transform>();
        [Tooltip("Where the bags are delivered: the place the robbers start at, open all round; a zone's radius is half its marker's larger horizontal scale (or the default).")]
        [SerializeField] Transform[] dropZones = System.Array.Empty<Transform>();
        [SerializeField] Transform[] respawnPoints = System.Array.Empty<Transform>();
        [SerializeField] LootState lootState;
        [SerializeField] float fallHeight = -5f;
        [Tooltip("Height over a marker a car is put at.")]
        [SerializeField] float spawnLift = 0.4f;

        [Header("Police car")]
        [Tooltip("Police car of the other modes with police in them (index in the car library); here the cops get the two in PoliceCars.")]
        [SerializeField] int policeCarModel;

        /// <summary>The police car (its index in the car library), for other modes with police in them.</summary>
        public int PoliceCarModel => policeCarModel;

        /// <summary>The cops' cars, by model name: nobody can pick them, every cop gets one of them at random each round.</summary>
        public static readonly string[] PoliceCars = { "patrol-sedan", "interceptor" };

        int RandomPoliceCar(NetworkPlayer cop)
        {
            var library = cop.TryGetComponent(out CarVisuals visuals) ? visuals.Library : null;
            if (!library) return policeCarModel;
            var found = PoliceCarsIn(library);
            return found.Count > 0 ? found[Random.Range(0, found.Count)] : policeCarModel;
        }

        static List<int> PoliceCarsIn(CarModelLibrary library) =>
            Enumerable.Range(0, library.Count).Where(i => library[i].model && System.Array.IndexOf(PoliceCars, library[i].model.name) >= 0).ToList();

        public override IEnumerable<int> RoundCars
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals && visuals.Library ? PoliceCarsIn(visuals.Library) : base.RoundCars;
            }
        }

        [Header("Rules")]
        [SerializeField] float defaultDropRadius = 9f;
        [Tooltip("Seconds in the water before a car is put back on the street.")]
        [SerializeField] float waterRescueDelay = 0.4f;
        [Tooltip("Put back on the street, a robber can't be caught for this long.")]
        [SerializeField] float protectTime = 3f;
        [SerializeField] float respawnCooldown = 4f;
        [Tooltip("A robber can't use the reset key with a cop this close (m): no escaping an arrest that way.")]
        [SerializeField] float resetCopReach = 25f;

        [Header("Cops' tracker")]
        [Tooltip("Every this many seconds the cops see an arrow over their car pointing at each robber.")]
        [SerializeField] float trackerInterval = 10f;
        [Tooltip("How long the arrows stay up each time.")]
        [SerializeField] float trackerDuration = 3f;

        /// <summary>The cops' tracker is showing (server clock).</summary>
        public bool TrackerShowing => TrackerPhase < trackerDuration;

        /// <summary>Seconds until the tracker shows again (0 while it's showing).</summary>
        public float TrackerIn => TrackerShowing ? 0f : trackerInterval - TrackerPhase;

        float TrackerPhase
        {
            get
            {
                var network = Unity.Netcode.NetworkManager.Singleton;
                double time = network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
                return (float)(time % trackerInterval);
            }
        }

        class Robber
        {
            public NetworkPlayer player;
            /// <summary>Where the bag on board lay (a loot point; it goes back there when it is lost), or -1.</summary>
            public int bag = -1;
            public bool Carrying => bag >= 0;
            public int delivered;
            public CopsRules.Fate fate;
            public float bust;
            public bool Free => fate == CopsRules.Fate.Free;
            public float protectedUntil;
            public float lastRespawn = -100f;
        }

        readonly List<NetworkPlayer> cops = new();
        readonly List<Robber> robbers = new();
        readonly Dictionary<NetworkPlayer, float> copRespawns = new();
        readonly Dictionary<NetworkPlayer, float> wetSince = new();
        // a bit per loot point: those with a bag on the street now, and those that had one as the last round began
        ulong lootMask, lastLoot;
        int roundNumber;
        bool playing;
        int bagsOut, delivered;
        bool AllDelivered => CopsRules.AllDelivered(delivered, bagsOut);
        // what the cops know of the robbers, for the bots on that side
        readonly RivalSight copsSight = new();
        readonly List<NetworkPlayer> robberCars = new();
        List<Bounds> water;

        BotNavGraph navigation;
        // map the bots' graph was built for, kept when it comes round again
        string navigationMap;

        static readonly HashSet<string> MapScenes = new() { "Map_Cops_Gen_Kiyi" };

        // generated cities (Map_Cops_Gen_*) have their names written into the tables by the generator's tool
        public string MapName => MapScenes.Contains(MapScene ?? string.Empty) || (!string.IsNullOrEmpty(MapScene) && Loc.Has("map." + MapScene))
            ? Loc.T("map." + MapScene) : string.Empty;

        public override int PickMapChoice()
        {
            if (!string.IsNullOrEmpty(onlyMap))
                for (int i = 0; i < MapSceneCount; i++)
                    if (MapSceneAt(i) == onlyMap) return i;
            return base.PickMapChoice();
        }

        public override string DisplayName => Loc.T("mode.cops.name");
        public override bool PlaysInTeams => true;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var cop in cops)
                if (cop && cop.ModeValue > 0) yield return ("feat.cops.arrests", "featunit.cops.arrests", cop, cop.ModeValue);
            foreach (var robber in robbers)
                if (robber.player && robber.delivered > 0) yield return ("feat.cops.loot", "featunit.cops.loot", robber.player, robber.delivered);
        }

        public override BotNavGraph Navigation => navigation ??= new BotNavGraph(
            respawnPoints.Concat(lootPoints).Concat(dropZones).Concat(copSpawns).Concat(robberSpawns));

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing) return BotGoal.None;
            var robber = robbers.FirstOrDefault(r => r.player == bot);
            if (robber != null) return robber.Free ? RobberGoal(robber) : BotGoal.None;
            return cops.Contains(bot) ? CopGoal(bot) : BotGoal.None;
        }

        BotGoal RobberGoal(Robber robber)
        {
            var bot = robber.player;
            Vector3 position = bot.transform.position;
            var threat = cops.Where(c => c && c.IsInWorld).OrderBy(c => Horizontal(c.transform.position, position)).FirstOrDefault();
            float danger = threat ? Horizontal(threat.transform.position, position) : float.MaxValue;
            // held: out through the widest gap; the delivery point right ahead beats any trick
            if (danger < CopsRules.BustReach + 2f && GroundSpeed(bot) < CopsRules.BustSpeed && BreakOut(position, out var gap)) return gap;
            var nearest = robber.Carrying ? NearestZone(position) : null;
            bool nearlyThere = nearest && Horizontal(nearest.position, position) < 45f;
            if (threat && danger < 16f && !nearlyThere && Juke(bot, threat, out var juke)) return juke;
            if (nearlyThere) return BotGoal.DriveTo(nearest.position, 28f, boost: true);
            // weigh distance against the nearest cop, and leave a partner the bags it is nearer to
            float Cost(Vector3 at) => Horizontal(at, position) + (threat ? Mathf.Max(0f, 45f - Horizontal(at, threat.transform.position)) * 2.5f : 0f)
                + (robbers.Any(r => r != robber && r.Free && r.player && Horizontal(r.player.transform.position, at) < Horizontal(at, position)) ? 60f : 0f);
            if (robber.Carrying)
            {
                var zone = dropZones.Where(z => z).OrderBy(z => Cost(z.position)).FirstOrDefault();
                return zone ? BotGoal.DriveTo(zone.position, 28f, boost: true) : BotGoal.None;
            }
            if (lootMask != 0)
            {
                var bag = Enumerable.Range(0, lootPoints.Length).Where(i => (lootMask & (1UL << i)) != 0)
                    .OrderBy(i => Cost(lootPoints[i].position)).First();
                return BotGoal.DriveTo(lootPoints[bag].position, danger < 45f ? 26f : 20f, boost: true);
            }
            // a partner has the last ones: keep away from the cops
            var away = threat ? lootPoints.Where(p => p).OrderByDescending(p => Horizontal(p.position, threat.transform.position)).FirstOrDefault() : null;
            return away ? BotGoal.DriveTo(away.position, 20f, boost: true) : BotGoal.None;
        }

        // the clear way that ends furthest from every cop
        bool BreakOut(Vector3 position, out BotGoal goal)
        {
            goal = BotGoal.None;
            float best = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                float room = float.MaxValue;
                foreach (var cop in cops)
                    if (cop && cop.IsInWorld)
                    {
                        // how near the first metres of that way pass to it
                        Vector3 c = cop.transform.position;
                        room = Mathf.Min(room, SegmentDistance(c, position + way * 3f, position + way * 16f));
                    }
                if (room <= best || !BotNavGraph.Clear(position, position + way * 16f)) continue;
                best = room;
                goal = BotGoal.DriveTo(position + way * 16f, 24f, boost: true);
            }
            return best > 0f;
        }

        BotGoal CopGoal(NetworkPlayer bot)
        {
            Vector3 position = bot.transform.position;
            float now = Time.time;
            // bots go by what their side has seen, as the players do by the map
            Robber target = null;
            RivalSight.Seen seen = default;
            float best = float.MaxValue;
            int ahead = 0;
            foreach (var r in robbers)
            {
                if (!Catchable(r, now) || !copsSight.Knows(r.player, now, out var known)) continue;
                float d = Horizontal(known.Position, position);
                int nearer = cops.Count(c => c && c != bot && c.IsInWorld && Horizontal(c.transform.position, known.Position) < d);
                // two cars to a robber first, the rest where they are needed
                float score = d - (r.Carrying ? 25f : 0f) - r.bust * 40f + (nearer >= 2 ? 60f : nearer * 10f);
                if (score >= best) continue;
                best = score;
                target = r;
                seen = known;
                ahead = nearer;
            }
            if (target == null) return Patrol(bot);

            if (!seen.Now) return BotGoal.DriveTo(seen.Position, 24f, boost: true);
            float distance = Horizontal(seen.Position, position);
            if (distance < 16f && GroundSpeed(target.player) < CopsRules.BustSpeed + 2f) return BoxIn(bot, target.player);
            float lead = distance < 22f ? 0.8f : ahead == 0 ? 1.5f : 3f;
            return BotGoal.DriveTo(Intercept(bot, target.player, lead), 30f, boost: true);
        }

        // round a slow robber each cop takes a side of it, the nose and the tail first, and stays there
        BotGoal BoxIn(NetworkPlayer bot, NetworkPlayer robber)
        {
            Vector3 at = robber.transform.position, nose = Vector3.ProjectOnPlane(robber.transform.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, nose);
            var round = cops.Where(c => c && c.IsInWorld && Horizontal(c.transform.position, at) < 18f)
                .OrderBy(c => Horizontal(c.transform.position, at)).ToList();
            var places = new List<Vector3> { at + nose * 4.7f, at - nose * 4.7f };
            if (round.Count > 2) places.Add(at + side * 2.7f);
            if (round.Count > 3) places.Add(at - side * 2.7f);
            foreach (var cop in round)
            {
                if (places.Count == 0) break;
                Vector3 place = places.OrderBy(p => Horizontal(p, cop.transform.position)).First();
                if (cop != bot)
                {
                    places.Remove(place);
                    continue;
                }
                float moving = GroundSpeed(robber);
                return BotGoal.DriveTo(place, Horizontal(place, bot.transform.position) < 2.5f ? moving : moving + 4f);
            }
            return BotGoal.DriveTo(at, 6f);
        }

        bool Catchable(Robber r, float now) => r.Free && now >= r.protectedUntil && r.player && r.player.IsInWorld;

        // no robber known of: past the bags they must come for; while a bag is under way some pass its delivery point, never for long: it is the only one
        BotGoal Patrol(NetworkPlayer bot)
        {
            int index = Mathf.Max(0, cops.IndexOf(bot));
            var zones = dropZones.Where(z => z).ToArray();
            int turn = Mathf.FloorToInt(Time.time / 12f);
            bool guard = lootMask == 0 ? index % 2 == 0 : index % 3 == 2;
            if (zones.Length > 0 && guard && turn % 2 == 0 && robbers.Any(r => r.Free && r.Carrying))
                return BotGoal.DriveTo(zones[index % zones.Length].position, 16f);
            for (int i = 0; i < lootPoints.Length; i++)
            {
                int point = (i + index * 3) % lootPoints.Length;
                if ((lootMask & (1UL << point)) != 0) return BotGoal.DriveTo(lootPoints[point].position, 16f);
            }
            // the last bag is on board: round the town for it
            var places = lootPoints.Where(p => p).ToArray();
            return places.Length > 0 ? BotGoal.DriveTo(places[(index * 3 + turn) % places.Length].position, 16f) : BotGoal.None;
        }

        static float SegmentDistance(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector2 p = new(point.x, point.z), s = new(a.x, a.z), line = new Vector2(b.x, b.z) - s;
            float length = line.sqrMagnitude;
            float t = length > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - s, line) / length) : 0f;
            return Vector2.Distance(p, s + line * t);
        }

        static float GroundSpeed(NetworkPlayer player)
        {
            Vector3 velocity = player.Car ? player.Car.Velocity : Vector3.zero;
            velocity.y = 0f;
            return velocity.magnitude;
        }

        // robber bot with a cop closing fast: sharp turn to one side so the cop goes past; false if none closing or walled
        static bool Juke(NetworkPlayer bot, NetworkPlayer cop, out BotGoal goal)
        {
            goal = BotGoal.None;
            Vector3 position = bot.transform.position;
            Vector3 away = position - cop.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return false;
            away.Normalize();
            Vector3 copVelocity = cop.Car ? cop.Car.Velocity : Vector3.zero;
            Vector3 ownVelocity = bot.Car ? bot.Car.Velocity : Vector3.zero;
            if (Vector3.Dot(copVelocity - ownVelocity, away) < 4f) return false;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Vector3.Dot(ownVelocity, side) < 0f) side = -side;
            foreach (var s in new[] { side, -side })
            {
                Vector3 point = position + s * 18f + away * 10f;
                if (!BotNavGraph.Clear(position, point)) continue;
                goal = BotGoal.DriveTo(point, 22f, boost: true);
                return true;
            }
            return false;
        }
        public override string Instructions => Loc.T("mode.cops.rules");

        public override bool ShowNameTags => false;

        int RobbersFree
        {
            get
            {
                int free = 0;
                foreach (var r in robbers) if (r.player && r.Free) free++;
                return free;
            }
        }

        // The round began with both sides: a side that has all left loses (alone in the room the robber plays the clock).
        bool hadCops, hadRobbers;
        bool CopsGone => hadCops && cops.Count(c => c) == 0;
        bool RobbersGone => hadRobbers && robbers.Count(r => r.player) == 0;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (AllDelivered || CopsRules.Over(RobbersFree, TimeRemaining) || CopsGone || RobbersGone));

        bool sidesPicked;

        public override void PrepareRound()
        {
            base.PrepareRound();
            sidesPicked = false;
        }

        public override void StagePlayers(IReadOnlyList<NetworkPlayer> players)
        {
            var before = cops.ToList();
            cops.Clear();
            robbers.Clear();
            int count = players.Count;
            var gm = GameManager.Instance;
            int copCount = gm ? gm.Rules.CopCount(count) : CopsRules.Cops(count);
            for (int i = 0; i < count; i++)
            {
                var player = players[i];
                if ((i + roundNumber) % count < copCount)
                {
                    cops.Add(player);
                    if (!sidesPicked || !before.Contains(player)) player.SetModelOverride(RandomPoliceCar(player));
                    player.SetTeamColor(PoliceBlue);
                    continue;
                }
                robbers.Add(new Robber { player = player });
                if (sidesPicked && before.Contains(player)) player.SetModelOverride();
                player.SetTeamColor(RobberRed);
            }
            sidesPicked = true;
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            TimeRemaining = CopsRules.RoundSeconds;
            // not staged, or someone left since: the sides anew
            if (!sidesPicked || cops.Count(c => c && players.Contains(c)) + robbers.Count(r => r.player && players.Contains(r.player)) != players.Count
                || cops.Count + robbers.Count != players.Count) StagePlayers(players);
            sidesPicked = false;
            roundNumber++;
            copRespawns.Clear();
            wetSince.Clear();
            playing = false;
            delivered = 0;
            copsSight.Clear();
            localSight.Clear();
            water = FindWater();
            if (navigationMap != MapScene || navigation is { Count: 0 })
            {
                navigation = null;
                navigationMap = MapScene;
            }

            hadCops = cops.Count > 0;
            hadRobbers = robbers.Count > 0;
            if (PartyModeNet.Instance) PartyModeNet.Instance.ClearGauges();

            for (int i = 0; i < cops.Count; i++)
            {
                var cop = cops[i];
                cop.SetBadge(CopBadge);
                Place(cop, copSpawns, i);
            }
            for (int i = 0; i < robbers.Count; i++)
            {
                var robber = robbers[i];
                UpdateRobber(robber);
                Place(robber.player, robberSpawns, i);
            }

            // all the round's bags are out from the start: which one to go for next is the robbers' choice
            lootMask = 0;
            var places = Enumerable.Range(0, lootPoints.Length).Where(i => lootPoints[i]).ToList();
            int count = CopsRules.BagsOut(robbers.Count, places.Count);
            // none where the last round had one, as long as the map has other places enough
            var fresh = places.Where(i => (lastLoot & (1UL << i)) == 0).ToList();
            if (fresh.Count >= count) places = fresh;
            foreach (int i in CopsRules.SpreadBags(places.Select(p => lootPoints[p].position).ToList(), count, new System.Random()))
                lootMask |= 1UL << places[i];
            lastLoot = lootMask;
            bagsOut = BagsIn(lootMask);
            if (players.Any(p => p.IsBot)) _ = Navigation; // built now, not mid-chase
            if (lootState)
            {
                lootState.SetLoot(lootMask);
                lootState.SetCount(0, bagsOut);
            }
        }

        // no head start: the hunt is on from the first second
        public override void OnPlayingStarted() => playing = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            cops.RemoveAll(p => !p);
            foreach (var robber in robbers) if (!robber.player) PutBagBack(robber);
            robbers.RemoveAll(r => !r.player);

            float now = Time.time;
            robberCars.Clear();
            foreach (var robber in robbers) if (robber.Free) robberCars.Add(robber.player);
            copsSight.Look(cops, robberCars, now, TrackerPhase < trackerDuration);

            foreach (var robber in robbers) if (robber.Free) TickRobber(robber, now, deltaTime);
            foreach (var cop in cops)
            {
                if (!cop.IsInWorld || cop.TeleportPending) continue;
                if (cop.transform.position.y < fallHeight || Soaked(cop, now)) PutBack(cop, cop.transform.position);
            }

            if (!lootState) return;
            lootState.SetLoot(lootMask);
            lootState.SetCount(delivered, bagsOut);
        }

        void TickRobber(Robber robber, float now, float deltaTime)
        {
            var player = robber.player;
            Vector3 position = player.transform.position;
            if (player.TeleportPending) return;
            if (position.y < fallHeight || Soaked(player, now))
            {
                Drop(robber);
                PutBack(player, position);
                robber.protectedUntil = now + protectTime;
                return;
            }
            if (!playing || !player.IsInWorld) return;

            // both at any speed: nobody has to stop on a ring
            if (robber.Carrying) Deliver(robber, position);
            else TakeBag(robber, position);
            TickBust(robber, position, now, deltaTime);
        }

        // the bag whose ring the point is in, or -1
        int BagAt(Vector3 position, ulong mask)
        {
            int nearest = -1;
            float best = CopsRules.BagReach;
            for (int i = 0; i < lootPoints.Length; i++)
            {
                if ((mask & (1UL << i)) == 0 || !lootPoints[i] || Mathf.Abs(lootPoints[i].position.y - position.y) > 4f) continue;
                float d = Horizontal(position, lootPoints[i].position);
                if (d > best) continue;
                best = d;
                nearest = i;
            }
            return nearest;
        }

        void TakeBag(Robber robber, Vector3 position)
        {
            int bag = BagAt(position, lootMask);
            if (bag < 0) return;
            lootMask &= ~(1UL << bag);
            robber.bag = bag;
            UpdateRobber(robber);
        }

        void Deliver(Robber robber, Vector3 position)
        {
            var zone = NearestZone(position);
            if (!zone || Horizontal(position, zone.position) > DropRadius(zone)) return;
            robber.bag = -1;
            robber.delivered++;
            delivered++;
            UpdateRobber(robber);
            if (GameManager.Instance) GameManager.Instance.Celebrate(position);
        }

        readonly List<NetworkPlayer> holding = new();

        void TickBust(Robber robber, Vector3 position, float now, float deltaTime)
        {
            holding.Clear();
            float speed = GroundSpeed(robber.player);
            if (speed < CopsRules.BustSpeed && now >= robber.protectedUntil)
                foreach (var cop in cops)
                {
                    if (!cop || !cop.IsInWorld) continue;
                    Vector3 at = cop.transform.position;
                    // not from the bridge above, nor through a wall
                    if (Mathf.Abs(at.y - position.y) < 3f && Horizontal(at, position) <= CopsRules.BustReach && RivalSight.InView(at, position)) holding.Add(cop);
                }
            float before = robber.bust;
            robber.bust = CopsRules.Bust(before, speed, holding.Count, deltaTime);
            if (robber.bust != before) SendGauge(robber);
            if (robber.bust < 1f) return;

            foreach (var cop in holding) cop.SetModeValue(cop.ModeValue + 1);
            Debug.Log($"[CarParty] {robber.player.DisplayName} arrested by {string.Join(", ", holding.Select(c => c.DisplayName))}");
            // out of the round; what it had delivered stays, the bag on board is for those still free
            robber.fate = CopsRules.Fate.Busted;
            robber.bust = 0f;
            SendGauge(robber);
            Drop(robber);
            robber.player.SetInWorld(false);
            if (GameManager.Instance) GameManager.Instance.Celebrate(position);
        }

        static void SendGauge(Robber robber)
        {
            var net = PartyModeNet.Instance;
            if (net) net.SetGauge(robber.player.Slot, robber.bust);
        }

        /// <summary>This map's water (WATER_ meshes); the city's fountain is too shallow to matter</summary>
        static List<Bounds> FindWater()
        {
            var found = new List<Bounds>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.name.StartsWith("WATER_") && !r.name.Contains("fountain")) found.Add(r.bounds);
            return found;
        }

        static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        // below a water mesh's surface, but not on dry ground at or above it (bridge, road by the stream)
        bool Soaked(NetworkPlayer player, float now)
        {
            if (!InWater(player))
            {
                wetSince.Remove(player);
                return false;
            }
            if (!wetSince.TryGetValue(player, out float since))
            {
                wetSince[player] = now;
                return false;
            }
            if (now - since < waterRescueDelay) return false;
            wetSince.Remove(player);
            return true;
        }

        bool InWater(NetworkPlayer player)
        {
            if (water == null || water.Count == 0) return false;
            Vector3 p = player.transform.position;
            foreach (var b in water)
            {
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) continue;
                float surface = b.max.y;
                if (p.y > surface + 0.4f) continue;
                if (OnDryGround(player, p, surface)) continue;
                return true;
            }
            return false;
        }

        static bool OnDryGround(NetworkPlayer player, Vector3 p, float surface)
        {
            var body = player.Car ? player.Car.Body : null;
            int count = Physics.RaycastNonAlloc(p + Vector3.up * 0.6f, Vector3.down, GroundHits, 2f,
                ~(1 << Networking.NetworkProp.PropLayer), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (body && hit.collider.attachedRigidbody == body) continue;
                if (hit.point.y >= surface - 0.05f) return true;
            }
            return false;
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            var robber = robbers.FirstOrDefault(r => r.player == player);
            if (robber != null)
            {
                // a robber who resets loses its bag, and there is no reset with a cop on their bumper (reset is no escape)
                if (!robber.Free || Time.time - robber.lastRespawn < respawnCooldown) return;
                if (Time.time >= robber.protectedUntil && CopNear(player.transform.position, resetCopReach)) return;
                robber.lastRespawn = Time.time;
                Drop(robber);
                PutBack(player, player.transform.position);
                return;
            }
            if (!cops.Contains(player) || !playing) return;
            if (copRespawns.TryGetValue(player, out float last) && Time.time - last < respawnCooldown) return;
            copRespawns[player] = Time.time;
            PutBack(player, player.transform.position);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            // the bag stays in town
            foreach (var r in robbers) if (r.player == player) PutBagBack(r);
            cops.Remove(player);
            robbers.RemoveAll(r => r.player == player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            wetSince.Clear();
            // no cop left: it is won by those they had not caught, as with the last bag delivered
            var winners = CopsRules.CopsWin(cops.Count, AllDelivered) ? new List<NetworkPlayer>(cops)
                : AllDelivered || CopsGone ? robbers.Where(r => r.Free).Select(r => r.player).ToList() : new List<NetworkPlayer>();
            foreach (var robber in robbers)
            {
                if (!robber.player) continue;
                robber.player.SetBadge(string.Empty);
                if (!robber.Free) robber.player.SetInWorld(true);
            }
            if (PartyModeNet.Instance) PartyModeNet.Instance.ClearGauges();
            foreach (var cop in cops) if (cop) cop.SetBadge(string.Empty);
            lootMask = 0;
            bagsOut = delivered = 0;
            if (lootState)
            {
                lootState.SetCount(0, 0);
                lootState.SetLoot(0);
            }
            return winners.Where(p => p).ToList();
        }

        void UpdateRobber(Robber robber)
        {
            // the badge shows a bag on board; the value holds it, those delivered and the robber's fate (CopsRules.Pack)
            robber.player.SetBadge(robber.Carrying ? RobberBadge + " $" : RobberBadge);
            robber.player.SetModeValue(CopsRules.Pack(robber.delivered, robber.Carrying, robber.fate));
        }

        // the bag on board is lost: back where it lay
        void Drop(Robber robber)
        {
            PutBagBack(robber);
            UpdateRobber(robber);
        }

        void PutBagBack(Robber robber)
        {
            if (robber.Carrying) lootMask |= 1UL << robber.bag;
            robber.bag = -1;
        }

        Transform NearestZone(Vector3 at)
        {
            Transform nearest = null;
            foreach (var zone in dropZones)
                if (zone && (!nearest || Horizontal(zone.position, at) < Horizontal(nearest.position, at))) nearest = zone;
            return nearest;
        }

        static int BagsIn(ulong mask)
        {
            int bags = 0;
            for (; mask != 0; mask &= mask - 1) bags++;
            return bags;
        }

        bool CopNear(Vector3 position, float reach) =>
            cops.Any(c => c && c.IsInWorld && Horizontal(c.transform.position, position) < reach);

        float DropRadius(Transform zone)
        {
            float scale = Mathf.Max(zone.lossyScale.x, zone.lossyScale.z);
            return scale > 1.5f ? scale * 0.5f + 1f : defaultDropRadius;
        }

        void Place(NetworkPlayer player, Transform[] points, int index)
        {
            if (points.Length == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            var pose = SpawnSpots.Among(points, index, spawnLift);
            player.Teleport(pose.position, pose.rotation);
        }

        void PutBack(NetworkPlayer player, Vector3 from)
        {
            if (respawnPoints.Length == 0)
            {
                PlaceAtSpawn(player);
                return;
            }
            var nearest = respawnPoints.OrderBy(p => Horizontal(p.position, from)).First();
            player.Teleport(nearest.position + Vector3.up * spawnLift, Flat(nearest));
        }

        static Quaternion Flat(Transform t)
        {
            var forward = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            return forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity;
        }

        static float Horizontal(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
