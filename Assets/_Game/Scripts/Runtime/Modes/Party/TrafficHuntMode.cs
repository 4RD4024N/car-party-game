using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The traffic hunt - a prop hunt where everyone is a car: the hiders melt into a big city's street traffic, the
    /// police (the host's number of them, <see cref="MatchRules.Chasers"/>) hunt them among dozens of computer-driven
    /// cars that look just like theirs (the same models, the same paints, no names over anyone). A police car touching a
    /// hider catches it; touching an innocent street car costs the police a few seconds standing still. Hiders who are
    /// still free when the time is up score; if every hider is caught, the police do.
    /// <para>
    /// Traffic never stands still for long, and neither may a hider: one that stays slower than
    /// <see cref="slowKmh"/> km/h for <see cref="slowSeconds"/> seconds, or keeps to the same spot that long, is shown
    /// to the police through every wall until it moves on (<see cref="NetworkPlayer.RevealedFor"/>).
    /// </para>
    /// The city (<see cref="TrafficCity"/>) is built in code on every machine; the street traffic
    /// (<see cref="TrafficSim"/>) is the host's, shown everywhere.
    /// </summary>
    public class TrafficHuntMode : GameMode
    {
        public const string HunterBadge = CopsAndRobbersMode.CopBadge; // the police car's light bar and siren come with it
        public const string HiderBadge = "KAÇAK";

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

        // ---------------------------------------------------------------- state (host)

        readonly HashSet<NetworkPlayer> hunters = new();
        readonly List<NetworkPlayer> hiding = new();
        readonly List<NetworkPlayer> caught = new();
        readonly Dictionary<NetworkPlayer, float> lastRespawn = new();
        readonly Dictionary<NetworkPlayer, Stillness> stillness = new();
        readonly Dictionary<NetworkPlayer, float> penaltyUntil = new();
        readonly Dictionary<NetworkPlayer, float> nextReveal = new();
        readonly Dictionary<NetworkPlayer, float> graceUntil = new();
        readonly Dictionary<NetworkPlayer, int> botLane = new(); // the lane a hiding bot drives, as the traffic does
        int roundNumber, nextPing;
        float releaseAt, pingedAt = -100f;
        bool playing, released, hadHunters;

        // ---------------------------------------------------------------- every machine

        TrafficCity city;
        TrafficSim traffic;
        int trafficSeed;
        readonly Stillness localStillness = new();
        readonly Dictionary<NetworkPlayer, ((List<GameObject>, Material) outline, Transform beacon, Material beaconMaterial)> marks = new();
        bool tailLightsOff;

        public override string DisplayName => "TRAFİKTE SAKLAMBAÇ";

        // The maps: all built in code, on one TrafficCity (the grid, or a preset of it).
        const int Arenas = 4;
        const int IstanbulArena = 1, SuburbArena = 2, TokyoArena = 3;
        static readonly string[] ArenaNames = { "Merkez Şehir", "İstanbul Mahallesi", TrafficSubArena.DisplayName, "Neon Tokyo" };
        // One short line for the instructions: what is different here.
        static readonly string[] ArenaHints =
        {
            string.Empty,
            "Tramvay yakalanmaz, ceza da yazmaz: gölgesine saklan, önünde durma! ",
            "Çıkmaz sokakların tek çıkışı var: girerken iki kere düşün! ",
            "Yollar iki katlı: rampalardan otoyola çık, polisi aşağıda bırak! ",
        };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        int lastArena = -1;
        [Tooltip("Always this map (0 Merkez Şehir, 1 İstanbul Mahallesi, 2 Banliyö, 3 Neon Tokyo), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another map than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        public override bool PlaysInTeams => true;

        // A catch is counted on the police car (its ModeValue, zeroed by the GameManager at every round's start).
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in hunters)
                if (p && p.ModeValue > 0) yield return ("Sivil Polis", "yakalama", p, p.ModeValue);
        }
        public override string Instructions =>
            ArenaNames[Arena] + ": " + ArenaHints[Arena] +
            "Kaçaklar: trafiğe karış, polise yakalanmadan süreyi doldur! 10 km/s altında ya da aynı yerde 5 sn kalırsan yerin görünür. " +
            "Polis: kaçakları bul ve dokun; masum arabaya çarparsan ceza yersin. Son 30 sn'de telsiz tüm kaçakları kısa süre gösterir.";
        public override bool ShowNameTags => false;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (hiding.Count == 0 || (hadHunters && hunters.Count(h => h) == 0)));

        public override string Status
        {
            get
            {
                float wait = releaseAt - Time.time;
                string release = playing && wait > 0f ? $"Polis {Mathf.CeilToInt(wait)} sn sonra çıkıyor   ·   " : string.Empty;
                // The radio (never first in the line: PoliceWaiting reads its start).
                float next = NextPingIn();
                string radio = playing && Time.time - pingedAt < radioPingHold + 0.5f ? "   ·   TELSİZ: kaçaklar göründü!"
                    : playing && released && next < 6f ? $"   ·   Telsiz {Mathf.CeilToInt(next)} sn sonra" : string.Empty;
                return $"{release}Kaçak {hiding.Count}/{hiding.Count + caught.Count}   ·   {Seconds(TimeRemaining)} sn{radio}";
            }
        }

        public override BotNavGraph Navigation => city?.Navigation;

        readonly Dictionary<NetworkPlayer, (Vector3 where, float at)> lastSeen = new(); // a police bot's last sight of a hider

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            city = new TrafficCity(center, citySeed, Library, Arena == IstanbulArena);
            if (Arena == SuburbArena) city.BuildWith((c, root, addNav) => TrafficSubArena.Build(c, root, addNav, Library));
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

        // ================= Roles =================

        /// <summary>Any machine: police this round (from the badge the host gave).</summary>
        public static bool IsHunter(NetworkPlayer p) => p && p.Badge == HunterBadge;

        /// <summary>Any machine: a hider still free this round.</summary>
        public static bool IsHider(NetworkPlayer p) => p && p.Badge == HiderBadge && p.IsInWorld;

        // Host, before anyone is placed: who is police this round (the host's number, the turns going round the room).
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
            // Pings before the police are out (a short round) are skipped.
            nextPing = 0;
            while (nextPing < radioPings.Length && radioPings[nextPing] > roundTimeLimit - headStart - 5f) nextPing++;
            playing = released = false;
            hadHunters = hunters.Count > 0;
            int police = PoliceModel();
            foreach (var p in players)
            {
                if (hunters.Contains(p))
                {
                    p.SetBadge(HunterBadge);
                    p.SetTeamColor(CopsAndRobbersMode.PoliceBlue);
                    if (police >= 0) p.SetModelOverride(police);
                }
                else
                {
                    // A paint the street cars wear too: a colour gives nobody away.
                    p.SetBadge(HiderBadge);
                    p.SetTeamColor(TrafficSim.Palette[Random.Range(0, TrafficSim.Palette.Length)]);
                    hiding.Add(p);
                }
            }

            // The street traffic, away from where the players start.
            StopTraffic();
            if (city != null && PartyModeNet.Instance)
            {
                int count = GameManager.Instance ? GameManager.Instance.Rules.TrafficCars : 60;
                int seed = TrafficSim.NewSeed(count);
                PartyModeNet.Instance.SetTrafficSeed(seed);
                StartTraffic(seed);
                var keepClear = players.Select(p => GetSpawnPose(p.Slot).position).ToList();
                traffic.Place(keepClear);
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
            // The hiders are off into the traffic; the police wait at the station a little.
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
                // Everyone starts counting from here: standing still while the police waited gives nothing away.
                foreach (var s in stillness.Values) s.Reset();
            }
            foreach (var h in hunters)
                if (h && penaltyUntil.TryGetValue(h, out float until) && now >= until)
                {
                    penaltyUntil.Remove(h);
                    h.SetInputEnabled(true);
                    // A moment to back off the street car it hit: one still touching it must not stop it again at once.
                    graceUntil[h] = now + penaltyGrace;
                }

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (city != null && p.transform.position.y < center.y - 10f) Respawn(p);
            }
            if (!released) return;

            // The police radio near the end: every hider shown for a moment, wherever it keeps.
            if (nextPing < radioPings.Length && TimeRemaining <= radioPings[nextPing])
            {
                nextPing++;
                pingedAt = now;
                foreach (var hider in hiding) if (hider && hider.IsInWorld) hider.Reveal(radioPingHold);
            }

            // Too slow, or in the same spot, too long: shown to the police.
            foreach (var hider in hiding)
            {
                if (!hider || !hider.IsInWorld) continue;
                if (!stillness.TryGetValue(hider, out var still)) stillness[hider] = still = new Stillness();
                // Queued behind street cars at a crossing, as the traffic is: that gives nothing away.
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

            // A touch catches a hider; a touch on an innocent street car stops the police car for a while.
            foreach (var hunter in hunters)
            {
                if (!hunter || !hunter.IsInWorld || penaltyUntil.ContainsKey(hunter)) continue;
                Touching(hunter, out var touchedHiders, out bool touchedTraffic);
                foreach (var hider in touchedHiders) Catch(hider, hunter);
                bool grace = graceUntil.TryGetValue(hunter, out float graceEnd) && now < graceEnd;
                if (touchedHiders.Count == 0 && touchedTraffic && !grace) Penalize(hunter, now);
            }
        }

        /// <summary>Host: seconds until the next radio ping (a large number when none is left).</summary>
        float NextPingIn() => nextPing < radioPings.Length ? Mathf.Max(0f, TimeRemaining - radioPings[nextPing]) : float.MaxValue;

        static readonly Collider[] JamNear = new Collider[16];

        /// <summary>
        /// Any machine: a street car that is crawling or stopped stands just ahead of <paramref name="p"/> - it is
        /// waiting in a queue the way the traffic does, not hanging about.
        /// </summary>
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
                // Facing the same way (in the queue, not a car the hider holds up nose to nose).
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
            // The hunter's whole body (roof and all), a little grown.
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

        // A crash reported between a police car and a hider is a catch too, however soft.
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
            // The reset key is no way out of a police car's reach.
            if (hiding.Contains(player) && released && HunterNear(player.transform.position, resetHunterReach)) return;
            lastRespawn[player] = Time.time;
            Respawn(player);
        }

        bool HunterNear(Vector3 position, float reach) =>
            hunters.Any(h => h && h.IsInWorld && Vector3.Distance(h.transform.position, position) < reach);

        // Back onto the nearest lane, facing the way it drives (a stuck or fallen car).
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
            // Free hiders at the end score; with none left, the police do - if they caught any (hiders who all left
            // the game are no win for them).
            var winners = hiding.Count > 0 ? hiding.Where(p => p).ToList()
                : caught.Count > 0 ? hunters.Where(p => p).ToList() : new List<NetworkPlayer>();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
                p.SetModelOverride();
                if (!p.IsInWorld) p.SetInWorld(true);
            }
            hiding.Clear();
            caught.Clear();
            penaltyUntil.Clear();
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetTrafficSeed(0);
            StopTraffic();
            return winners;
        }

        // ================= Bots =================

        // A hiding bot drives the lanes like the traffic does, crossing to crossing at a street car's speed, and only
        // speeds off - by the turn leading away - once it is given away or a police car is right on it. A police bot goes
        // for a hider it can see given away (or one acting oddly right beside it), leaving one another police bot already
        // has to that one, steers round street cars in its way, and patrols otherwise.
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
                // Where the last one showed up, for a while: it cannot have gone far.
                if (lastSeen.TryGetValue(bot, out var last) && Time.time - last.at < 7f && Vector3.Distance(last.where, position) > 8f)
                    return BotGoal.DriveTo(AroundTraffic(bot, last.where, null), 24f);
                return BotGoal.DriveTo(AroundTraffic(bot, nodes[(bot.Slot * 11 + (int)(Time.time / 10f) * 7) % nodes.Count], null), 18f);
            }
            if (!IsHider(bot)) return BotGoal.None;
            var near = hunters.Where(h => h && h.IsInWorld && h.InputEnabled)
                .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
            float danger = near ? Vector3.Distance(near.transform.position, position) : float.MaxValue;
            // Racing off gives a car away: only once the game is up anyway.
            bool flee = danger < 12f || (bot.RevealedFor > 0f && danger < 60f);
            // Not running yet, but a police car about: the turns it takes lead away from it, at traffic's pace.
            Vector3? wary = flee || danger < 50f ? near.transform.position : (Vector3?)null;
            return DriveLanes(bot, wary, flee ? 26f : 11f, flee);
        }

        // A hiding bot along its lane, a little ahead of itself; at the lane's end on to the next one out of the crossing
        // (never straight back), the one leading away from <paramref name="threat"/> when there is one.
        BotGoal DriveLanes(NetworkPlayer bot, Vector3? threat, float speed, bool boost)
        {
            Vector3 position = bot.transform.position;
            var lanes = city.Lanes;
            if (lanes.Count == 0) return BotGoal.None;
            bool known = botLane.TryGetValue(bot, out int index) && index >= 0 && index < lanes.Count;
            var lane = known ? lanes[index] : null;
            float along = lane != null ? Vector3.Dot(position - lane.start, lane.dir) : 0f;
            // Off its lane (fled, pushed, put back): the nearest one. Still in the crossing before it, it may be further.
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
            // Through the crossing to the lane's start, then down it.
            Vector3 aim = along < 0f ? lane.start + lane.dir * 4f : lane.start + lane.dir * Mathf.Min(lane.length, along + 22f);
            return BotGoal.DriveTo(aim, speed, boost: boost);
        }

        static readonly RaycastHit[] AheadHits = new RaycastHit[8];

        /// <summary>
        /// Host, for police bots: <paramref name="target"/>, or a point beside the street car in the way to it (a touch on
        /// an innocent car stops the police car); <paramref name="hider"/> itself is never in the way.
        /// </summary>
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
            // Past it on the side it leaves more room (the side the bot already is of its middle).
            float sign = Vector3.Dot(off, side) > 0f ? -1f : 1f;
            return nearest.transform.position + side * sign * 4.5f + dir * 3f;
        }

        // ================= The street traffic (every machine) =================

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
            // Clients: the host's traffic, from the seed it set (a new round's, or none after it).
            int seed = PartyModeNet.Instance ? PartyModeNet.Instance.TrafficSeed : 0;
            if (seed != trafficSeed)
            {
                if (seed == 0) StopTraffic();
                else StartTraffic(seed);
            }
            traffic?.ClientStep();
        }

        // ================= What each machine shows =================

        void Update()
        {
            var gm = GameManager.Instance;
            bool round = city != null && gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            SetTailLights(!round);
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

        // A hider given away: its car through every wall and a red beam over it, on the police's screens.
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

        // ================= HUD =================

        // Any machine (clients have no releaseAt): the police's wait is in the replicated status line.
        static bool PoliceWaiting
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.ModeStatus.StartsWith("Polis");
            }
        }

        // Any machine: the police radio has just shown every hider (from the replicated status line).
        static bool RadioPinged
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.ModeStatus.Contains("TELSİZ:");
            }
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (IsHunter(player))
            {
                if (PoliceWaiting) return "Karakoldasın. Kaçaklar trafiğe karışıyor...";
                bool given = NetworkPlayer.All.Any(p => IsHider(p) && p.RevealedFor > 0f);
                return given ? "Kaçak görüldü: kırmızı işaretli arabaya git ve dokun!"
                    : "Trafikte tuhaf süren arabayı bul ve dokun   ·   Masum arabaya çarpma: ceza!";
            }
            if (player.Badge != HiderBadge) return string.Empty;
            if (!player.IsInWorld) return "Yakalandın! Kalanları izliyorsun.";
            float kmh = player.Car ? Mathf.Abs(player.Car.ForwardSpeed) * 3.6f : 0f;
            return $"Hızın {Mathf.RoundToInt(kmh)} km/s   ·   {Mathf.RoundToInt(slowKmh)} km/s altında ya da aynı yerde {Mathf.RoundToInt(slowSeconds)} sn kalma";
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            if (!local) return (string.Empty, string.Empty);
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return (string.Empty, string.Empty);
            if (PoliceWaiting)
            {
                if (IsHunter(local)) return ("BEKLE...", "Kaçaklar trafiğe karışıyor");
                if (IsHider(local)) return ("TRAFİĞE KARIŞ!", "Polis birazdan karakoldan çıkıyor");
                return (string.Empty, string.Empty);
            }
            if (IsHunter(local) && !local.InputEnabled) return ("YANLIŞ ARABA!", "Masum bir sürücüye çarptın: biraz bekle");
            if (!IsHider(local)) return (string.Empty, string.Empty);
            if (local.RevealedFor > 0f)
                return ("YERİN GÖRÜNÜYOR!", RadioPinged ? "Polis telsizi herkesi gösterdi: yön değiştir!" : "Hızlan ve trafiğe karış");
            float left = slowSeconds - localStillness.Longest(slowSeconds);
            if (left < slowSeconds - 1.5f) return ($"{Mathf.CeilToInt(Mathf.Max(0f, left))}", localStillness.SameSpotLonger ? "Aynı yerde dolanıyorsun!" : "Çok yavaşsın: hızlan!");
            return (string.Empty, string.Empty);
        }

        // ================= Too slow, too long =================

        /// <summary>
        /// How long a car has been too slow (under a speed, over the last second), and how long it has stayed in one
        /// spot (everything since then within a distance), from its positions sampled as it goes.
        /// </summary>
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

                // Speed over the last second.
                var second = samples.FindLast(s => time - s.time >= 1f);
                bool known = time - samples[0].time >= 1f;
                float speed = known ? Vector3.Distance(position, second.position) / Mathf.Max(0.1f, time - second.time) : float.MaxValue;
                if (known && speed < slowSpeed) { if (slowSince < 0f) slowSince = time; }
                else slowSince = -1f;

                // The same spot: how far back every position stays within the distance of the one now.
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

            /// <summary>The longer of the two (capped at <paramref name="window"/>).</summary>
            public float Longest(float window) => Mathf.Min(window, Mathf.Max(Slow, Spot));

            public bool SameSpotLonger => Spot > Slow;

            public bool GivenAway(float window) => Slow >= window || Spot >= window;
        }
    }
}
