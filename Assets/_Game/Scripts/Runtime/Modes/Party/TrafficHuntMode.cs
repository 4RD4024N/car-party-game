using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;
using CarParty.Localization;

namespace CarParty.Modes
{
    /// <summary>Prop hunt where everyone is a car: hiders melt into street traffic (<see cref="TrafficSim"/>, host's, shown everywhere), police (<see cref="MatchRules.Chasers"/>) catch them by touch; a hider too slow or in one spot for too long is shown to the police (<see cref="NetworkPlayer.RevealedFor"/>). The city (<see cref="TrafficCity"/>) is built on every machine.</summary>
    public class TrafficHuntMode : GameMode
    {
        public const string HunterBadge = CopsAndRobbersMode.CopBadge;
        public const string HiderBadge = "KAÇAK";

        // street cars have dark windows and nobody inside
        public override bool ShowDrivers => false;

        [Header("City")]
        [SerializeField] Vector3 center = new(0f, 300f, -2000f);
        [SerializeField] int citySeed = 5150;

        [Header("Rules")]
        [Tooltip("Seconds the hiders get to melt into the traffic before the police leave the station.")]
        [SerializeField] float headStart = 15f;
        [Tooltip("How close (m) a police car's hull must come to a hider's to catch it: a touch.")]
        [SerializeField] float catchReach = 0.45f;
        [Tooltip("Seconds a police car stands still after touching an innocent street car.")]
        [SerializeField] float wrongCarPenalty = 4f;
        [Tooltip("Slower than this (km/h)...")]
        [SerializeField] float slowKmh = 10f;
        [Tooltip("...for this long (s), or this long in the same spot, gives a hider away.")]
        [SerializeField] float slowSeconds = 5f;
        [Tooltip("The same spot: all the last slowSeconds within this distance (m).")]
        [SerializeField] float sameSpot = 12f;
        [Tooltip("Seconds a hider stays shown once it moves on.")]
        [SerializeField] float revealHold = 2.5f;
        [SerializeField] float respawnCooldown = 5f;
        [Tooltip("Seconds after a wrong-car stop in which touching street cars costs nothing (to drive clear of the one hit).")]
        [SerializeField] float penaltyGrace = 3f;
        [Tooltip("A hider can't use the reset key with a police car this close (m): no escaping a catch that way.")]
        [SerializeField] float resetHunterReach = 25f;
        [Tooltip("Seconds left at which the police radio shows every hider for a moment (the end can't be sat out).")]
        [SerializeField] float[] radioPings = { 30f, 20f, 10f };
        [Tooltip("How long (s) each radio ping shows them.")]
        [SerializeField] float radioPingHold = 1.8f;

        readonly HashSet<NetworkPlayer> hunters = new();
        readonly List<NetworkPlayer> hiding = new();
        readonly List<NetworkPlayer> caught = new();
        readonly Dictionary<NetworkPlayer, float> lastRespawn = new();
        readonly Dictionary<NetworkPlayer, Stillness> stillness = new();
        readonly Dictionary<NetworkPlayer, float> penaltyUntil = new();
        readonly Dictionary<NetworkPlayer, float> nextReveal = new();
        readonly Dictionary<NetworkPlayer, float> graceUntil = new();
        readonly Dictionary<NetworkPlayer, int> botLane = new();
        int roundNumber, nextPing;
        float releaseAt, pingedAt = -100f;
        bool playing, released, hadHunters;

        TrafficCity city;
        TrafficSim traffic;
        int trafficSeed;
        readonly Stillness localStillness = new();
        readonly Dictionary<NetworkPlayer, ((List<GameObject>, Material) outline, Transform beacon, Material beaconMaterial)> marks = new();
        bool tailLightsOff;

        public override string DisplayName => Loc.T("mode.traffic.name");

        const int BuiltInArenas = 4;
        const int IstanbulArena = 1, SuburbArena = 2, TokyoArena = 3;
        static readonly string[] ArenaNames = { "Merkez Şehir", "İstanbul Mahallesi", TrafficSubArena.DisplayName, "Neon Tokyo" };
        [Tooltip("Cities from the city map generator (Car Party/Map Generator), played after the four built-in maps (4, 5, ...).")]
        [SerializeField] CityGen.CityMapDefinition[] generatedCities = System.Array.Empty<CityGen.CityMapDefinition>();
        int Arenas => BuiltInArenas + generatedCities.Length;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.traffic." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this map (0 Merkez Şehir, 1 İstanbul Mahallesi, 2 Banliyö, 3 Neon Tokyo, 4+ the generated cities), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another map than last time</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        public override bool PlaysInTeams => true;

        // a catch is counted on the police car (ModeValue, zeroed at every round's start)
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in hunters)
                if (p && p.ModeValue > 0) yield return ("feat.traffic.catches", "featunit.traffic.catches", p, p.ModeValue);
        }
        public override string Instructions =>
            Loc.T("mode.traffic.rules");
        public override bool ShowNameTags => false;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (hiding.Count == 0 || (hadHunters && hunters.Count(h => h) == 0)));

        public override BotNavGraph Navigation => city?.Navigation;

        readonly Dictionary<NetworkPlayer, (Vector3 where, float at)> lastSeen = new();

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            city = new TrafficCity(center, citySeed, Library, Arena == IstanbulArena);
            if (Arena >= BuiltInArenas && generatedCities[Arena - BuiltInArenas])
                CityGen.CityGenTraffic.Build(city, generatedCities[Arena - BuiltInArenas], Library);
            else if (Arena == SuburbArena) city.BuildWith((c, root, addNav) => TrafficSubArena.Build(c, root, addNav, Library));
            else if (Arena == TokyoArena)
            {
                var tokyo = TrafficTokyo.Build(city, citySeed, Library);
                city.AdoptPreset(tokyo.Root, tokyo.Station, tokyo.NavPoints, tokyo.LaneFilter);
            }
            else city.Build();
            if (PartyModeNet.Instance)
            {
                PartyModeNet.Instance.TrafficReceived -= OnTraffic;
                PartyModeNet.Instance.TrafficReceived += OnTraffic;
            }
        }

        protected override void ClearMap()
        {
            StopTraffic();
            ClearMarks();
            SetTailLights(true);
            if (PartyModeNet.Instance) PartyModeNet.Instance.TrafficReceived -= OnTraffic;
            city?.Destroy();
            city = null;
        }

        static CarModelLibrary Library
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals ? visuals.Library : null;
            }
        }

        /// <summary>Any machine: police this round (from the badge the host gave)</summary>
        public static bool IsHunter(NetworkPlayer p) => p && p.Badge == HunterBadge;

        /// <summary>Any machine: a hider still free this round</summary>
        public static bool IsHider(NetworkPlayer p) => p && p.Badge == HiderBadge && p.IsInWorld;

        // host, before anyone is placed: who is police (the turns go round the room)
        public override void PrepareRound()
        {
            hunters.Clear();
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = players.Count < 2 ? 0 : GameManager.Instance ? GameManager.Instance.Rules.ChaserCount(players.Count) : 1;
            for (int i = 0; i < players.Count; i++)
                if ((i + roundNumber) % players.Count < count) hunters.Add(players[i]);
            roundNumber++;
        }

        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            bool hunter = player && hunters.Contains(player);
            var spots = city == null ? null : hunter ? city.HunterSpawns : city.HiderSpawns;
            if (spots == null || spots.Count == 0) return new Pose(center + Vector3.up * 0.6f, Quaternion.identity);
            var team = NetworkPlayer.All.Where(p => p && hunters.Contains(p) == hunter);
            int index = player ? Teams.IndexInTeam(team, player) : Mathf.Abs(slot);
            var spot = spots[index % spots.Count];
            Vector3 position = spot.position + Vector3.up * 0.6f;
            if (index >= spots.Count) position -= spot.rotation * Vector3.forward * 7f * (index / spots.Count);
            return new Pose(position, spot.rotation);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            hiding.Clear();
            caught.Clear();
            lastRespawn.Clear();
            stillness.Clear();
            penaltyUntil.Clear();
            nextReveal.Clear();
            graceUntil.Clear();
            botLane.Clear();
            lastSeen.Clear();
            pingedAt = -100f;
            // pings before the police are out are skipped
            nextPing = 0;
            while (nextPing < radioPings.Length && radioPings[nextPing] > roundTimeLimit - headStart - 5f) nextPing++;
            playing = released = false;
            hadHunters = hunters.Count > 0;
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(0, 0f);
            foreach (var p in players)
            {
                p.SetBadge(hunters.Contains(p) ? HunterBadge : HiderBadge);
                if (!hunters.Contains(p)) hiding.Add(p);
            }

            if (traffic == null || traffic.Placed) NewTraffic();
            traffic?.Place(players.Select(p => GetSpawnPose(p.Slot).position).ToList());
        }

        public override bool DressesPlayers => true;

        public override void StagePlayers(IReadOnlyList<NetworkPlayer> players)
        {
            int police = PoliceModel();
            var streetCars = StreetCars();
            foreach (var p in players)
            {
                if (hunters.Contains(p))
                {
                    p.SetTeamColor(CopsAndRobbersMode.PoliceBlue);
                    if (police >= 0) p.SetModelOverride(police);
                    continue;
                }
                // a paint the street cars wear too, and a street car's body: the others know a player's own
                p.SetTeamColor(TrafficSim.Palette[Random.Range(0, TrafficSim.Palette.Length)]);
                if (streetCars.Count == 0) continue;
                int pick = Random.Range(0, streetCars.Count);
                p.SetModelOverride(streetCars[pick]);
                if (streetCars.Count > 1) streetCars.RemoveAt(pick);
            }
            NewTraffic();
        }

        // host: this round's street cars, made a few a frame from here on (Update) and put on the lanes when the round begins
        void NewTraffic()
        {
            StopTraffic();
            if (city == null || !PartyModeNet.Instance) return;
            int seed = TrafficSim.NewSeed(GameManager.Instance ? GameManager.Instance.Rules.TrafficCars : 60);
            PartyModeNet.Instance.SetTrafficSeed(seed);
            StartTraffic(seed);
        }

        // the bodies the traffic is made of (TrafficSim)
        static List<int> StreetCars()
        {
            var library = Library;
            return library ? Enumerable.Range(0, library.Count).Where(library.IsSelectable).ToList() : new List<int>();
        }

        public override IEnumerable<int> RoundCars
        {
            get
            {
                int police = PoliceModel();
                if (police >= 0) yield return police;
            }
        }

        static int PoliceModel()
        {
            var cops = FindAnyObjectByType<CopsAndRobbersMode>();
            return cops ? cops.PoliceCarModel : -1;
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            releaseAt = Time.time + headStart;
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(ReleasePhase, headStart);
            foreach (var h in hunters) if (h) h.SetInputEnabled(false);
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable()
        {
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            if (PartyModeNet.Instance) PartyModeNet.Instance.TrafficReceived -= OnTraffic;
            SetTailLights(true);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            hiding.RemoveAll(p => !p);
            hunters.RemoveWhere(p => !p);
            if (!playing) return;
            float now = Time.time;

            if (!released && now >= releaseAt)
            {
                released = true;
                foreach (var h in hunters) if (h) h.SetInputEnabled(true);
                // everyone counts from here: standing still while police waited gives nothing away
                foreach (var s in stillness.Values) s.Reset();
            }
            foreach (var h in hunters)
                if (h && penaltyUntil.TryGetValue(h, out float until) && now >= until)
                {
                    penaltyUntil.Remove(h);
                    h.SetInputEnabled(true);
                    // time to back off the street car it hit, so it is not stopped again at once
                    graceUntil[h] = now + penaltyGrace;
                }

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (city != null && p.transform.position.y < center.y - 10f) Respawn(p);
            }
            if (!released) return;

            if (nextPing < radioPings.Length && TimeRemaining <= radioPings[nextPing])
            {
                nextPing++;
                pingedAt = now;
                if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(RadioPhase, radioPingHold);
                foreach (var hider in hiding) if (hider && hider.IsInWorld) hider.Reveal(radioPingHold);
            }

            foreach (var hider in hiding)
            {
                if (!hider || !hider.IsInWorld) continue;
                if (!stillness.TryGetValue(hider, out var still)) stillness[hider] = still = new Stillness();
                // queued behind street cars at a crossing like the traffic: gives nothing away
                if (InJam(hider))
                {
                    still.Reset();
                    continue;
                }
                still.Sample(hider.transform.position, now, slowKmh / 3.6f, sameSpot, slowSeconds);
                if (!still.GivenAway(slowSeconds)) continue;
                if (nextReveal.TryGetValue(hider, out float at) && now < at) continue;
                nextReveal[hider] = now + 0.5f;
                hider.Reveal(revealHold);
            }

            foreach (var hunter in hunters)
            {
                if (!hunter || !hunter.IsInWorld || penaltyUntil.ContainsKey(hunter)) continue;
                Touching(hunter, out var touchedHiders, out bool touchedTraffic);
                foreach (var hider in touchedHiders) Catch(hider, hunter);
                bool grace = graceUntil.TryGetValue(hunter, out float graceEnd) && now < graceEnd;
                if (touchedHiders.Count == 0 && touchedTraffic && !grace) Penalize(hunter, now);
            }
        }

        /// <summary>Host: seconds until the next radio ping (a large number when none is left)</summary>
        float NextPingIn() => nextPing < radioPings.Length ? Mathf.Max(0f, TimeRemaining - radioPings[nextPing]) : float.MaxValue;

        static readonly Collider[] JamNear = new Collider[16];

        /// <summary>Any machine: a crawling or stopped street car just ahead of p, i.e. a queue, not loitering.</summary>
        static bool InJam(NetworkPlayer p)
        {
            Transform t = p.transform;
            Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) return false;
            forward.Normalize();
            int count = Physics.OverlapSphereNonAlloc(t.position + forward * 5f, 5f, JamNear, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var car = TrafficCar.Of(JamNear[i]);
                // same heading (a queue, not a car held nose to nose)
                if (!car || car.Speed > 3f || Vector3.Dot(car.transform.forward, forward) < 0.6f) continue;
                Vector3 to = car.transform.position - t.position;
                to.y = 0f;
                if (Vector3.Dot(to, forward) > 1f && Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, forward))) < 3f) return true;
            }
            return false;
        }

        static readonly Collider[] Near = new Collider[32];

        void Touching(NetworkPlayer hunter, out List<NetworkPlayer> hiders, out bool traffic)
        {
            hiders = new List<NetworkPlayer>();
            traffic = false;
            if (!hunter.Car) return;
            var (middle, extents, rotation) = hunter.Car.BodyBox(catchReach);
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (TrafficCar.Of(Near[i])) traffic = true;
                var body = Near[i].attachedRigidbody;
                var p = body ? body.GetComponent<NetworkPlayer>() : null;
                if (p && p != hunter && hiding.Contains(p) && p.IsInWorld && !hiders.Contains(p)) hiders.Add(p);
            }
        }

        // a reported crash between police car and hider is a catch, however soft
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !released || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (hunters.Contains(by) && hiding.Contains(victim) && !penaltyUntil.ContainsKey(by)) Catch(victim, by);
            else if (hunters.Contains(victim) && hiding.Contains(by) && !penaltyUntil.ContainsKey(victim)) Catch(by, victim);
        }

        void Catch(NetworkPlayer hider, NetworkPlayer hunter)
        {
            if (!hiding.Remove(hider)) return;
            caught.Add(hider);
            hider.SetInWorld(false);
            hunter.SetModeValue(hunter.ModeValue + 1);
        }

        void Penalize(NetworkPlayer hunter, float now)
        {
            penaltyUntil[hunter] = now + wrongCarPenalty;
            hunter.SetInputEnabled(false);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player.IsInWorld) return;
            if (lastRespawn.TryGetValue(player, out float last) && Time.time - last < respawnCooldown) return;
            // reset is no way out of a police car's reach
            if (hiding.Contains(player) && released && HunterNear(player.transform.position, resetHunterReach)) return;
            lastRespawn[player] = Time.time;
            Respawn(player);
        }

        bool HunterNear(Vector3 position, float reach) =>
            hunters.Any(h => h && h.IsInWorld && Vector3.Distance(h.transform.position, position) < reach);

        void Respawn(NetworkPlayer player)
        {
            if (city == null)
            {
                PlaceAtSpawn(player);
                return;
            }
            var pose = city.NearestLanePose(player.transform.position, out _, out _);
            player.Teleport(pose.position + Vector3.up * 0.6f, pose.rotation);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            hunters.Remove(player);
            hiding.Remove(player);
            caught.Remove(player);
            stillness.Remove(player);
            penaltyUntil.Remove(player);
            graceUntil.Remove(player);
            nextReveal.Remove(player);
            botLane.Remove(player);
            lastSeen.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // free hiders score; with none left, police do if they caught any
            var winners = hiding.Count > 0 ? hiding.Where(p => p).ToList()
                : caught.Count > 0 ? hunters.Where(p => p).ToList() : new List<NetworkPlayer>();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                p.SetBadge(string.Empty);
                if (!p.IsInWorld) p.SetInWorld(true);
            }
            hiding.Clear();
            caught.Clear();
            penaltyUntil.Clear();
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetTrafficSeed(0);
            StopTraffic();
            return winners;
        }

        // a hiding bot drives lanes at street-car speed, speeding off once given away or chased; a police bot goes for a visible given-away hider, steers round street cars, else patrols
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || city == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            var nodes = city.Nodes;
            if (hunters.Contains(bot))
            {
                if (!released) return BotGoal.None;
                NetworkPlayer target = null;
                float best = float.MaxValue;
                foreach (var h in hiding)
                {
                    if (!h || !h.IsInWorld) continue;
                    float d = Vector3.Distance(h.transform.position, position);
                    bool seen = h.RevealedFor > 0f || (d < 20f && Vector3.Dot(bot.transform.forward, (h.transform.position - position).normalized) > 0.3f);
                    if (!seen) continue;
                    bool taken = hunters.Any(o => o && o != bot && o.IsInWorld && Vector3.Distance(o.transform.position, h.transform.position) < d);
                    float score = d + (taken ? 60f : 0f);
                    if (score >= best) continue;
                    best = score;
                    target = h;
                }
                if (target)
                {
                    lastSeen[bot] = (target.transform.position, Time.time);
                    float d = Vector3.Distance(target.transform.position, position);
                    return BotGoal.DriveTo(AroundTraffic(bot, Intercept(bot, target, 1.5f), target), 25f, boost: d < 40f);
                }
                if (lastSeen.TryGetValue(bot, out var last) && Time.time - last.at < 7f && Vector3.Distance(last.where, position) > 8f)
                    return BotGoal.DriveTo(AroundTraffic(bot, last.where, null), 24f);
                return BotGoal.DriveTo(AroundTraffic(bot, nodes[(bot.Slot * 11 + (int)(Time.time / 10f) * 7) % nodes.Count], null), 18f);
            }
            if (!IsHider(bot)) return BotGoal.None;
            var near = hunters.Where(h => h && h.IsInWorld && h.InputEnabled)
                .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
            float danger = near ? Vector3.Distance(near.transform.position, position) : float.MaxValue;
            // racing off gives a car away: only once the game is up anyway
            bool flee = danger < 12f || (bot.RevealedFor > 0f && danger < 60f);
            // police car about: turns lead away from it, at traffic pace
            Vector3? wary = flee || danger < 50f ? near.transform.position : (Vector3?)null;
            return DriveLanes(bot, wary, flee ? 26f : 11f, flee);
        }

        // along its lane a little ahead; at the lane end on to the next out of the crossing (never back), leading away from <paramref name="threat"/> if any
        BotGoal DriveLanes(NetworkPlayer bot, Vector3? threat, float speed, bool boost)
        {
            Vector3 position = bot.transform.position;
            var lanes = city.Lanes;
            if (lanes.Count == 0) return BotGoal.None;
            bool known = botLane.TryGetValue(bot, out int index) && index >= 0 && index < lanes.Count;
            var lane = known ? lanes[index] : null;
            float along = lane != null ? Vector3.Dot(position - lane.start, lane.dir) : 0f;
            // off its lane (fled, pushed, put back): the nearest one; still in the crossing before it, maybe further
            if (lane == null || Vector3.Distance(position, lane.start + lane.dir * Mathf.Clamp(along, 0f, lane.length)) > (along < 0f ? 35f : 14f))
            {
                city.NearestLanePose(position, out lane, out along);
                if (lane == null) return BotGoal.None;
            }
            if (along > lane.length - 5f)
            {
                var from = lane;
                var next = city.Out[from.to].Select(l => lanes[l]).Where(l => l.to != from.from).ToList();
                if (next.Count == 0) next = city.Out[from.to].Select(l => lanes[l]).ToList();
                if (next.Count > 0)
                {
                    if (threat is Vector3 t)
                    {
                        Vector3 away = position - t;
                        away.y = 0f;
                        lane = next.OrderByDescending(l => Vector3.Dot(l.dir, away.normalized)).First();
                    }
                    else lane = next[Random.Range(0, next.Count)];
                    along = Vector3.Dot(position - lane.start, lane.dir);
                }
            }
            botLane[bot] = lane.index;
            Vector3 aim = along < 0f ? lane.start + lane.dir * 4f : lane.start + lane.dir * Mathf.Min(lane.length, along + 22f);
            return BotGoal.DriveTo(aim, speed, boost: boost);
        }

        static readonly RaycastHit[] AheadHits = new RaycastHit[8];

        /// <summary>Host, for police bots: target, or a point beside the street car in the way (a touch on an innocent car stops police); never hider itself</summary>
        static Vector3 AroundTraffic(NetworkPlayer bot, Vector3 target, NetworkPlayer hider)
        {
            Vector3 position = bot.transform.position + Vector3.up * 0.8f;
            Vector3 to = target - bot.transform.position;
            to.y = 0f;
            float distance = Mathf.Min(16f, to.magnitude);
            if (distance < 2f) return target;
            Vector3 dir = to.normalized;
            int count = Physics.SphereCastNonAlloc(position, 1.3f, dir, AheadHits, distance, ~0, QueryTriggerInteraction.Ignore);
            TrafficCar nearest = null;
            float nearestAt = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var car = TrafficCar.Of(AheadHits[i].collider);
                if (!car || AheadHits[i].distance >= nearestAt) continue;
                if (hider && Vector3.Distance(car.transform.position, hider.transform.position) < 2f) continue;
                nearest = car;
                nearestAt = AheadHits[i].distance;
            }
            if (!nearest) return target;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 off = nearest.transform.position - bot.transform.position;
            // past it on the side with more room (the side the bot is already on)
            float sign = Vector3.Dot(off, side) > 0f ? -1f : 1f;
            return nearest.transform.position + side * sign * 4.5f + dir * 3f;
        }

        const int CarsAFrame = 4;

        void StartTraffic(int seed)
        {
            StopTraffic();
            if (city == null || seed == 0) return;
            bool host = GameManager.Instance && GameManager.Instance.IsServer;
            traffic = new TrafficSim(city, seed, host, Library);
            trafficSeed = seed;
        }

        void StopTraffic()
        {
            traffic?.Destroy();
            traffic = null;
            trafficSeed = 0;
        }

        void OnTraffic(double time, byte[] cars) => traffic?.Receive(time, cars);

        void FixedUpdate()
        {
            if (city == null) return;
            var gm = GameManager.Instance;
            bool host = gm && gm.IsServer;
            if (host)
            {
                traffic?.HostStep(Time.fixedDeltaTime, NetworkPlayer.All);
                return;
            }
            // clients: the host's traffic from its seed (a new round's, or none after it)
            int seed = PartyModeNet.Instance ? PartyModeNet.Instance.TrafficSeed : 0;
            if (seed != trafficSeed)
            {
                if (seed == 0) StopTraffic();
                else StartTraffic(seed);
            }
            traffic?.ClientStep();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool round = city != null && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            SetTailLights(!round);
            traffic?.Build(CarsAFrame);
            var local = NetworkPlayer.Local;
            if (round && IsHider(local) && gm.State == GameState.Playing && !PoliceWaiting && !InJam(local))
                localStillness.Sample(local.transform.position, Time.time, slowKmh / 3.6f, sameSpot, slowSeconds);
            else localStillness.Reset();
            UpdateMarks(round && IsHunter(local));
        }

        void SetTailLights(bool on)
        {
            if (tailLightsOff == !on) return;
            tailLightsOff = !on;
            CarLights.TailLights = on;
        }

        void UpdateMarks(bool hunterView)
        {
            float pulse = 0.45f + 0.25f * Mathf.Sin(Time.time * 9f);
            foreach (var p in NetworkPlayer.All)
            {
                bool want = hunterView && IsHider(p) && p.RevealedFor > 0f;
                bool has = marks.TryGetValue(p, out var mark);
                if (want && !has)
                {
                    var outline = RevealShells.Build(p.transform, new Color(1f, 0.12f, 0.08f, 0.55f));
                    var beaconMaterial = RevealShells.Material(new Color(1f, 0.15f, 0.1f, 0.25f), 0f);
                    Transform beacon = null;
                    if (beaconMaterial)
                    {
                        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        DestroyImmediate(go.GetComponent<Collider>());
                        go.name = "RevealBeacon";
                        go.transform.SetParent(p.transform, false);
                        go.transform.localPosition = Vector3.up * 21f;
                        go.transform.localScale = new Vector3(1.2f, 20f, 1.2f);
                        var renderer = go.GetComponent<MeshRenderer>();
                        renderer.sharedMaterial = beaconMaterial;
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        beacon = go.transform;
                    }
                    marks[p] = mark = (outline, beacon, beaconMaterial);
                }
                else if (!want && has)
                {
                    DropMark(mark);
                    marks.Remove(p);
                    continue;
                }
                if (want)
                {
                    RevealShells.SetColor(mark.outline.Item2, new Color(1f, 0.12f, 0.08f, pulse));
                    RevealShells.SetColor(mark.beaconMaterial, new Color(1f, 0.15f, 0.1f, pulse * 0.4f));
                }
            }
            foreach (var gone in marks.Keys.Where(k => !k).ToList())
            {
                DropMark(marks[gone]);
                marks.Remove(gone);
            }
        }

        static void DropMark(((List<GameObject>, Material) outline, Transform beacon, Material beaconMaterial) mark)
        {
            RevealShells.Destroy(mark.outline);
            if (mark.beacon) Destroy(mark.beacon.gameObject);
            if (mark.beaconMaterial) Destroy(mark.beaconMaterial);
        }

        void ClearMarks()
        {
            foreach (var mark in marks.Values) DropMark(mark);
            marks.Clear();
        }

        // roles are badges, a caught hider is out of the world, catches are the police car's ModeValue; wait and radio are the party net's phase; names stay hidden

        /// <summary><see cref="PartyModeNet.Phase"/>: the police still wait at the station; the radio has just shown every hider.</summary>
        const int ReleasePhase = 1, RadioPhase = 2;

        readonly RaceHudKit hud = new();
        bool hudWaiting, hudWasCaught, hudWasHeld;
        float hudHeldAt = -1f;

        public override HudArchetype HudLayout => HudArchetype.Asymmetric;
        public override string HudMetricKey => "hud.metric.score";

        static bool HiderBadged(NetworkPlayer p) => p && p.Badge == HiderBadge;

        static bool PoliceWaiting => PhaseOn(ReleasePhase);
        static bool RadioPinged => PhaseOn(RadioPhase);

        static bool PhaseOn(int phase)
        {
            var gm = GameManager.Instance;
            var net = PartyModeNet.Instance;
            return gm && net && gm.State == GameState.Playing && net.Phase == phase && net.PhaseRemaining > 0f;
        }

        float NextPingAnyMachine()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return float.MaxValue;
            float left = gm.RoundTimeRemaining, best = float.MaxValue;
            foreach (float ping in radioPings)
                if (ping <= roundTimeLimit - headStart - 5f && ping < left) best = Mathf.Min(best, left - ping);
            return best;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            bool waiting = PoliceWaiting;
            if (!waiting && hudWaiting && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.traffic.released"), new HudText("hud.traffic.released.sub")));
            hudWaiting = waiting;
            bool caughtNow = HiderBadged(local) && !local.IsInWorld;
            if (caughtNow && !hudWasCaught && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.traffic.caughtyou")));
            hudWasCaught = caughtNow;
            bool held = IsHunter(local) && !waiting && !local.InputEnabled;
            if (held && !hudWasHeld)
            {
                hudHeldAt = Time.time;
                if (!quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.traffic.wrongcar"), new HudText("hud.traffic.wrongcar.sub")));
            }
            hudWasHeld = held;
        }

        public override void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            var local = NetworkPlayer.Local;
            bool hunter = IsHunter(local), hider = HiderBadged(local);
            if (!hunter && !hider || players == null) return;
            foreach (var p in players)
                if (p && (hunter ? IsHunter(p) : HiderBadged(p))) into.Add(HudRank(p, players));
            into.Sort(CompareRows);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            if (IsHunter(player))
            {
                entry.Badge = HudIcon.Police;
                if (player.ModeValue > 0)
                {
                    entry.Kind = HudValueKind.Count;
                    entry.Value = player.ModeValue;
                }
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Out;
                entry.ValueKey = "hud.traffic.caught";
                return entry;
            }
            entry.ValueKey = "hud.traffic.free";
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.traffic." + Arena;
            int free = NetworkPlayer.All.Count(IsHider), all = NetworkPlayer.All.Count(HiderBadged);
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.traffic.hiding", Value = free, Max = all, Team = -1 });
            var net = PartyModeNet.Instance;
            if (PoliceWaiting) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.traffic.release", net.PhaseRemaining));
            else if (RadioPinged) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.traffic.radio"));
            else if (NextPingAnyMachine() < 6f) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.traffic.radiosoon", NextPingAnyMachine()));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (IsHunter(local))
            {
                into.Main = new HudText("hud.traffic.role.police");
                into.Sub = PoliceWaiting ? new HudText("hud.traffic.wait") : new HudText("hud.traffic.catches", local.ModeValue);
                return;
            }
            if (!HiderBadged(local)) return;
            if (!local.IsInWorld)
            {
                into.Main = new HudText("hud.traffic.caughtyou");
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.traffic.role.hider");
            into.Sub = new HudText("hud.traffic.rule", slowKmh, slowSeconds);
        }

        /// <summary>The hider's own car only: the eye fills while it is too slow or in one spot; full, it is shown.</summary>
        public override void FillHudSigns(NetworkPlayer local, List<HudSign> into)
        {
            if (!IsHider(local) || !local.IsInWorld || PoliceWaiting) return;
            float still = local.RevealedFor > 0f ? 1f : Mathf.Min(0.99f, localStillness.Longest(slowSeconds) / Mathf.Max(0.1f, slowSeconds));
            if (still > 0.15f) into.Add(new HudSign { Icon = HudIcon.Seen, Own = true, Look = HudSignLook.Seen, Share = still, Words = still < 1f ? "hud.sign.drive" : null });
        }

        // hider: ring filling while too slow or in one spot (full: shown); police: the stop after hitting a street car, running down
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (IsHider(local) && !PoliceWaiting)
            {
                if (PlainHud) return; // the eye by the car
                float still = localStillness.Longest(slowSeconds) / Mathf.Max(0.1f, slowSeconds);
                if (still <= 0.05f && local.RevealedFor <= 0f) return;
                var slot = HudSlot.Make(HudIcon.Eye, null, local.RevealedFor > 0f ? "hud.traffic.seen.short" : "hud.traffic.still");
                slot.Cooldown = local.RevealedFor > 0f ? 1f : Mathf.Clamp01(still);
                slot.Lit = local.RevealedFor > 0f;
                into.Add(slot);
                return;
            }
            if (!IsHunter(local) || local.InputEnabled || PoliceWaiting || hudHeldAt < 0f) return;
            float left = 1f - (Time.time - hudHeldAt) / Mathf.Max(0.1f, wrongCarPenalty);
            if (left <= 0f) return;
            var penalty = HudSlot.Make(HudIcon.Police, null, "hud.traffic.wrongcar");
            penalty.Cooldown = Mathf.Clamp01(left);
            into.Add(penalty);
        }

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local) return default;
            if (PoliceWaiting)
            {
                if (IsHunter(local)) return (new HudText("hud.traffic.wait.big"), new HudText("hud.traffic.wait.sub"));
                if (IsHider(local)) return (new HudText("hud.traffic.blend"), new HudText("hud.traffic.blend.sub"));
                return default;
            }
            if (!IsHider(local)) return default;
            if (local.RevealedFor > 0f)
                return (new HudText("hud.traffic.seen"), new HudText(RadioPinged ? "hud.traffic.seen.radio" : "hud.traffic.seen.sub"));
            float left = slowSeconds - localStillness.Longest(slowSeconds);
            if (left < slowSeconds - 1.5f)
                return (new HudText("hud.traffic.count", Mathf.Ceil(Mathf.Max(0f, left))),
                    new HudText(localStillness.SameSpotLonger ? "hud.traffic.samespot" : "hud.traffic.tooslow"));
            return default;
        }

        /// <summary>How long a car has been too slow (under a speed over the last second) and in one spot, from sampled positions</summary>
        sealed class Stillness
        {
            readonly List<(float time, Vector3 position)> samples = new();
            float slowSince = -1f, spotSince = -1f;
            float now;

            public void Reset()
            {
                samples.Clear();
                slowSince = spotSince = -1f;
            }

            public void Sample(Vector3 position, float time, float slowSpeed, float spotRadius, float window)
            {
                now = time;
                if (samples.Count == 0 || time - samples[samples.Count - 1].time >= 0.1f) samples.Add((time, position));
                while (samples.Count > 2 && time - samples[1].time > window + 1f) samples.RemoveAt(0);

                var second = samples.FindLast(s => time - s.time >= 1f);
                bool known = time - samples[0].time >= 1f;
                float speed = known ? Vector3.Distance(position, second.position) / Mathf.Max(0.1f, time - second.time) : float.MaxValue;
                if (known && speed < slowSpeed) { if (slowSince < 0f) slowSince = time; }
                else slowSince = -1f;

                // same spot: how far back every position stays within the distance of the one now
                float since = time;
                for (int i = samples.Count - 1; i >= 0; i--)
                {
                    if ((samples[i].position - position).sqrMagnitude > spotRadius * spotRadius) break;
                    since = samples[i].time;
                }
                spotSince = since;
            }

            float Slow => slowSince < 0f ? 0f : now - slowSince;
            float Spot => spotSince < 0f ? 0f : now - spotSince;

            /// <summary>The longer of the two (capped at window)</summary>
            public float Longest(float window) => Mathf.Min(window, Mathf.Max(Slow, Spot));

            public bool SameSpotLonger => Spot > Slow;

            public bool GivenAway(float window) => Slow >= window || Spot >= window;
        }
    }
}
