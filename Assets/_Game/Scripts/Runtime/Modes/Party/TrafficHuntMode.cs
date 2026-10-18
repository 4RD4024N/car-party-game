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

        // ---------------------------------------------------------------- state (host)

        readonly HashSet<NetworkPlayer> hunters = new();
        readonly List<NetworkPlayer> hiding = new();
        readonly List<NetworkPlayer> caught = new();
        readonly Dictionary<NetworkPlayer, float> lastRespawn = new();
        readonly Dictionary<NetworkPlayer, Stillness> stillness = new();
        readonly Dictionary<NetworkPlayer, float> penaltyUntil = new();
        readonly Dictionary<NetworkPlayer, float> nextReveal = new();
        int roundNumber;
        float releaseAt;
        bool playing, released, hadHunters;

        // ---------------------------------------------------------------- every machine

        TrafficCity city;
        TrafficSim traffic;
        int trafficSeed;
        readonly Stillness localStillness = new();
        readonly Dictionary<NetworkPlayer, ((List<GameObject>, Material) outline, Transform beacon, Material beaconMaterial)> marks = new();
        bool tailLightsOff;

        public override string DisplayName => "TRAFİKTE SAKLAMBAÇ";
        public override string Instructions =>
            "Kaçaklar: trafiğe karış, polise yakalanmadan süreyi doldur! 10 km/s altında ya da aynı yerde 5 sn kalırsan yerin görünür. " +
            "Polis: kaçakları bul ve dokun; masum arabaya çarparsan ceza yersin.";
        public override bool ShowNameTags => false;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (hiding.Count == 0 || (hadHunters && hunters.Count(h => h) == 0)));

        public override string Status
        {
            get
            {
                float wait = releaseAt - Time.time;
                string release = playing && wait > 0f ? $"Polis {Mathf.CeilToInt(wait)} sn sonra çıkıyor   ·   " : string.Empty;
                return $"{release}Kaçak {hiding.Count}/{hiding.Count + caught.Count}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        public override BotNavGraph Navigation => city?.Navigation;

        readonly Dictionary<NetworkPlayer, (Vector3 where, float at)> lastSeen = new(); // a police bot's last sight of a hider

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            city = new TrafficCity(center, citySeed, Library);
            city.Build();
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
                }

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (city != null && p.transform.position.y < center.y - 10f) Respawn(p);
            }
            if (!released) return;

            // Too slow, or in the same spot, too long: shown to the police.
            foreach (var hider in hiding)
            {
                if (!hider || !hider.IsInWorld) continue;
                if (!stillness.TryGetValue(hider, out var still)) stillness[hider] = still = new Stillness();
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
                if (touchedHiders.Count == 0 && touchedTraffic) Penalize(hunter, now);
            }
        }

        static readonly Collider[] Near = new Collider[32];

        void Touching(NetworkPlayer hunter, out List<NetworkPlayer> hiders, out bool traffic)
        {
            hiders = new List<NetworkPlayer>();
            traffic = false;
            var hull = hunter.GetComponent<BoxCollider>();
            if (!hull) return;
            var t = hull.transform;
            Vector3 middle = t.TransformPoint(hull.center);
            Vector3 extents = Vector3.Scale(hull.size * 0.5f, t.lossyScale) + Vector3.one * catchReach;
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, t.rotation, ~0, QueryTriggerInteraction.Ignore);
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
            lastRespawn[player] = Time.time;
            Respawn(player);
        }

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
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // Free hiders at the end score; with none left, the police do.
            var winners = hiding.Count > 0 ? hiding.Where(p => p).ToList() : hunters.Where(p => p).ToList();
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

        // A hiding bot drives the streets like the traffic does, from crossing to crossing, and makes off for the far side
        // of town when the police come close. A police bot goes for a hider it can see given away and patrols otherwise.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || city == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            var nodes = city.Nodes;
            if (hunters.Contains(bot))
            {
                if (!released) return BotGoal.None;
                var target = hiding.Where(h => h && h.IsInWorld && h.RevealedFor > 0f)
                    .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
                if (target)
                {
                    lastSeen[bot] = (target.transform.position, Time.time);
                    return BotGoal.DriveTo(Intercept(bot, target, 1.5f), 25f, boost: Vector3.Distance(target.transform.position, position) < 40f);
                }
                // Where the last one showed up, for a while: it cannot have gone far.
                if (lastSeen.TryGetValue(bot, out var seen) && Time.time - seen.at < 7f && Vector3.Distance(seen.where, position) > 8f)
                    return BotGoal.DriveTo(seen.where, 18f);
                return BotGoal.DriveTo(nodes[(bot.Slot * 11 + (int)(Time.time / 10f) * 7) % nodes.Count], 12f);
            }
            if (!IsHider(bot)) return BotGoal.None;
            var near = hunters.Where(h => h && h.IsInWorld && h.InputEnabled)
                .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
            if (near && Vector3.Distance(near.transform.position, position) < 25f)
                return BotGoal.DriveTo(nodes.OrderByDescending(n => Vector3.Distance(n, near.transform.position)).First(), 20f);
            return BotGoal.DriveTo(nodes[Mathf.Abs(bot.Slot * 13 + (int)(Time.time / 12f) * 5) % nodes.Count], 11f);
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
            if (round && IsHider(local) && gm.State == GameState.Playing && !PoliceWaiting)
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

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (IsHunter(player))
            {
                if (PoliceWaiting) return "Karakoldasın. Kaçaklar trafiğe karışıyor...";
                bool given = NetworkPlayer.All.Any(p => IsHider(p) && p.RevealedFor > 0f);
                return given ? "Bir kaçak durdu: kırmızı işaretli arabaya git ve dokun!"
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
            if (local.RevealedFor > 0f) return ("YERİN GÖRÜNÜYOR!", "Hızlan ve trafiğe karış");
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
