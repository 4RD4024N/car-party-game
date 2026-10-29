using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Cops and robbers in the city. The host sets how many are cops in police cars (<see cref="MatchRules.Cops"/>;
    /// half the players, rounded down, by default), the rest are robbers; who's who rotates each round. Everyone starts at their base (police station / hideout) and everyone goes when the
    /// countdown ends.
    /// Robbers pick up gold bags lying around the city (a few at a time; a new one turns up elsewhere when one is
    /// taken) and bank them at the hideout or an escape zone. A cop ramming a robber - a real hit, driven into them,
    /// not a brush or a car parked alongside - arrests them: the robber loses what they carry and sits out a few
    /// seconds before starting again at the hideout. A car that ends up in the stream, the canal or the sea is put
    /// back on the street. No names over the cars: the colours and the police cars tell the teams apart.
    /// Robbers win the round by banking enough; the cops win by enough arrests or when the time runs out.
    /// </summary>
    public class CopsAndRobbersMode : GameMode
    {
        public const string CopBadge = "POLİS";
        public const string RobberBadge = "HIRSIZ";
        public static readonly Color32 PoliceBlue = new(25, 55, 150, 255);
        static readonly Color32 RobberRed = new(215, 60, 35, 255);

        [Header("City")]
        [SerializeField] Transform[] copSpawns = System.Array.Empty<Transform>();
        [SerializeField] Transform[] robberSpawns = System.Array.Empty<Transform>();
        [SerializeField] Transform[] lootPoints = System.Array.Empty<Transform>();
        [Tooltip("Hideout and escape zones; a zone's radius is half its marker's larger horizontal scale (or the default).")]
        [SerializeField] Transform[] dropZones = System.Array.Empty<Transform>();
        [SerializeField] Transform[] respawnPoints = System.Array.Empty<Transform>();
        [SerializeField] LootState lootState;
        [SerializeField] float fallHeight = -5f;
        [Tooltip("Height over a marker a car is put at.")]
        [SerializeField] float spawnLift = 0.4f;

        [Header("Police car")]
        [Tooltip("Car model the cops drive (index in the car library).")]
        [SerializeField] int policeCarModel;

        /// <summary>The police car (its index in the car library), for other modes with police in them.</summary>
        public int PoliceCarModel => policeCarModel;

        [Header("Rules")]
        [SerializeField] int activeLoot = 4;
        [SerializeField] int maxCarried = 3;
        [SerializeField] float pickupRadius = 4f;
        [SerializeField] float defaultDropRadius = 9f;
        [SerializeField] float lootRespawnDelay = 2f;
        [Tooltip("Bags each robber is worth: the robbers win by banking robbers × this.")]
        [SerializeField] int lootPerRobber = 3;
        [Tooltip("Arrests each robber is worth: the cops win early with robbers × this.")]
        [SerializeField] int arrestsPerRobber = 2;
        [Tooltip("How fast (m/s) a cop must drive into a robber for the hit to be an arrest.")]
        [SerializeField] float arrestRamSpeed = 6f;
        [Tooltip("Seconds in the water before a car is put back on the street.")]
        [SerializeField] float waterRescueDelay = 0.4f;
        [SerializeField] float jailTime = 6f;
        [Tooltip("After starting again a robber can't be caught for this long.")]
        [SerializeField] float protectTime = 3f;
        [SerializeField] float respawnCooldown = 4f;
        [Tooltip("A robber can't use the reset key with a cop this close (m): no escaping an arrest that way.")]
        [SerializeField] float resetCopReach = 25f;

        [Header("Cops' tracker")]
        [Tooltip("Every this many seconds the cops see an arrow over their car pointing at each robber.")]
        [SerializeField] float trackerInterval = 10f;
        [Tooltip("How long the arrows stay up each time.")]
        [SerializeField] float trackerDuration = 3f;

        /// <summary>Any machine: the cops' tracker is showing now (on the server's clock, the same for every cop).</summary>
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
            public int carried;
            public int banked;
            public float jailedUntil = -1f;
            public float protectedUntil;
            public float lastRespawn = -100f;
        }

        readonly List<NetworkPlayer> cops = new();
        readonly List<Robber> robbers = new();
        readonly Dictionary<NetworkPlayer, float> copRespawns = new();
        readonly List<(int point, float at)> pendingLoot = new();
        readonly Dictionary<NetworkPlayer, float> wetSince = new();
        int lootMask;
        int roundNumber;
        bool playing;
        int banked, arrests;
        List<Bounds> water;

        BotNavGraph navigation;

        public override string DisplayName => "HIRSIZ POLİS";
        public override bool PlaysInTeams => true;

        // A cop's arrests (its replicated ModeValue, zeroed at the round's start) and a robber's bags banked.
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var cop in cops)
                if (cop && cop.ModeValue > 0) yield return ("Kelepçe", "tutuklama", cop, cop.ModeValue);
            foreach (var robber in robbers)
                if (robber.player && robber.banked > 0) yield return ("Soyguncu", "çanta", robber.player, robber.banked);
        }

        /// <summary>The streets for bots: the city's respawn, loot, drop-off and spawn markers, linked where clear.</summary>
        public override BotNavGraph Navigation => navigation ??= new BotNavGraph(
            respawnPoints.Concat(lootPoints).Concat(dropZones).Concat(copSpawns).Concat(robberSpawns));

        // Robber bots go for the cheapest bag until full (or none is left), then the cheapest drop-off, and jink aside
        // from a cop bearing down on them. Cop bots share the robbers out between them: the closest cop drives at its
        // robber, a second one on the same robber cuts it off at the drop-off it is heading for.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var robber = robbers.FirstOrDefault(r => r.player == bot);
            Vector3 position = bot.transform.position;
            if (robber != null)
            {
                if (robber.jailedUntil >= 0f) return BotGoal.None;
                // Every place is weighed by how close it is and how close the nearest cop is to it: a bag or a hideout
                // beside a cop is worth a detour. With bags on board and a cop close, home first.
                var threat = cops.Where(c => c && c.IsInWorld).OrderBy(c => Horizontal(c.transform.position, position)).FirstOrDefault();
                float danger = threat ? Horizontal(threat.transform.position, position) : float.MaxValue;
                if (threat && danger < 16f && !InHideout(position) && Juke(bot, threat, out var juke)) return juke;
                float Cost(Vector3 at) => Horizontal(at, position) + (threat ? Mathf.Max(0f, 45f - Horizontal(at, threat.transform.position)) * 2.5f : 0f);
                bool homeFirst = robber.carried > 0 && danger < 30f;
                if (robber.carried < maxCarried && lootMask != 0 && !homeFirst)
                {
                    var bag = Enumerable.Range(0, lootPoints.Length).Where(i => (lootMask & (1 << i)) != 0)
                        .OrderBy(i => Cost(lootPoints[i].position)).First();
                    return BotGoal.DriveTo(lootPoints[bag].position, danger < 45f ? 26f : 20f, boost: true);
                }
                if (robber.carried > 0 && dropZones.Length > 0)
                {
                    var zone = dropZones.OrderBy(z => Cost(z.position)).First();
                    return BotGoal.DriveTo(zone.position, danger < 45f ? 26f : 20f, boost: true);
                }
                if (threat && danger < 30f && dropZones.Length > 0)
                    return BotGoal.DriveTo(dropZones.OrderByDescending(z => Horizontal(z.position, threat.transform.position)).First().position, 20f, boost: true);
                // Nothing to pick up this moment: on to where a bag will turn up, not parked in the open.
                if (lootPoints.Length > 0)
                    return BotGoal.DriveTo(lootPoints[Mathf.Abs(bot.Slot * 5 + (int)(Time.time / 8f)) % lootPoints.Length].position, 18f);
                return BotGoal.None;
            }
            if (!cops.Contains(bot) || !playing) return BotGoal.None;
            float now = Time.time;
            var catchable = robbers.Where(r => Catchable(r, now)).ToList();
            if (catchable.Count == 0) return Guard(bot);

            // Each robber is worth chasing by how near it is and the loot on board, less where another cop is already
            // nearer to it (that one has it): the cops spread over the robbers instead of trailing each other.
            Robber target = null;
            float best = float.MaxValue;
            bool second = false;
            foreach (var r in catchable)
            {
                float d = Horizontal(r.player.transform.position, position);
                bool taken = cops.Any(c => c && c != bot && c.IsInWorld && Horizontal(c.transform.position, r.player.transform.position) < d);
                float score = d - r.carried * 12f + (taken ? 45f : 0f);
                if (score >= best) continue;
                best = score;
                target = r;
                second = taken;
            }
            Vector3 at = target.player.transform.position;
            float distance = Horizontal(at, position);
            // Close in: straight at it, fast enough for the hit to count.
            if (distance < 22f || !second) return BotGoal.DriveTo(Intercept(bot, target.player, distance < 22f ? 0.8f : 1.5f), 30f, boost: true);
            // The second cop on it: to the drop-off it is making for, on its side and outside the zone - while it can
            // still get there first; otherwise wide round it, well ahead of where it is going.
            if (target.carried > 0 && dropZones.Length > 0)
            {
                var zone = dropZones.OrderBy(z => Horizontal(z.position, at)).First();
                Vector3 toRobber = at - zone.position;
                toRobber.y = 0f;
                Vector3 cut = zone.position + (toRobber.sqrMagnitude > 1f ? toRobber.normalized : Vector3.forward) * (DropRadius(zone) + 6f);
                if (Horizontal(cut, position) < Horizontal(cut, at) * 1.3f) return BotGoal.DriveTo(cut, Horizontal(cut, position) < 6f ? 0f : 18f, boost: true);
            }
            return BotGoal.DriveTo(Intercept(bot, target.player, 3f), 30f, boost: true);
        }

        /// <summary>Host: a robber a cop can arrest now - free, not just out of jail, not in the hideout.</summary>
        bool Catchable(Robber r, float now) =>
            r.jailedUntil < 0f && now >= r.protectedUntil && r.player && r.player.IsInWorld && !InHideout(r.player.transform.position);

        // A cop bot with no robber to chase: it waits outside a drop-off where robbers will come (each cop its own),
        // on the side the bags lie; at a bag lying about where there are none.
        BotGoal Guard(NetworkPlayer bot)
        {
            int index = Mathf.Max(0, cops.IndexOf(bot));
            var hideout = Hideout;
            var zones = dropZones.Where(z => z && z != hideout).ToArray();
            if (zones.Length > 0)
            {
                var zone = zones[index % zones.Length];
                Vector3 toLoot = Middle(lootPoints, zone.position) - zone.position;
                toLoot.y = 0f;
                return BotGoal.DriveTo(zone.position + (toLoot.sqrMagnitude > 1f ? toLoot.normalized : Vector3.forward) * (DropRadius(zone) + 8f), 0f);
            }
            for (int i = 0; i < lootPoints.Length; i++)
            {
                int point = (i + index * 3) % lootPoints.Length;
                if ((lootMask & (1 << point)) != 0) return BotGoal.DriveTo(lootPoints[point].position, 0f);
            }
            return BotGoal.None;
        }

        // A robber bot with a cop coming at it fast and close: a sharp turn to one side (the side it is already moving
        // to, else the other where that is walled) and the cop goes past. False: no cop closing in, or no way out sideways.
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
        public override string Instructions =>
            "Hırsızlar: altın çantaları topla, sığınağa ya da yeşil kaçış noktalarına götür; sığınakta tutuklanmazsın. " +
            "Polisler: hırsızlara hızla vurup tutukla!";

        public override bool ShowNameTags => false;

        int LootTarget => Mathf.Max(1, robbers.Count) * lootPerRobber;
        int ArrestTarget => Mathf.Max(1, robbers.Count) * arrestsPerRobber;

        // The round began with both sides: a side that has all left loses (alone in the room the robbers play the clock).
        bool hadCops, hadRobbers;
        bool CopsGone => hadCops && cops.Count(c => c) == 0;
        bool RobbersGone => hadRobbers && robbers.Count(r => r.player) == 0;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || banked >= LootTarget || (cops.Count > 0 && arrests >= ArrestTarget)
            || (playing && (CopsGone || RobbersGone));

        public override string Status
        {
            get
            {
                string loot = $"Kasa {banked}/{LootTarget}";
                string arrested = cops.Count > 0 ? $"   ·   Tutuklama {arrests}/{ArrestTarget}" : string.Empty;
                return $"{loot}{arrested}   ·   {Seconds(TimeRemaining)} sn";
            }
        }

        // ================= Round =================

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            cops.Clear();
            robbers.Clear();
            copRespawns.Clear();
            pendingLoot.Clear();
            wetSince.Clear();
            playing = false;
            banked = arrests = 0;
            water ??= FindWater();

            // The host's number of cops (half by default), the rest robbers; who's who rotates every round.
            int count = players.Count;
            var gm = GameManager.Instance;
            int copCount = count < 2 ? 0 : gm ? gm.Rules.CopCount(count) : count / 2;
            for (int i = 0; i < count; i++)
            {
                var player = players[i];
                bool cop = (i + roundNumber) % count < copCount;
                if (cop) cops.Add(player);
                else robbers.Add(new Robber { player = player });
            }
            roundNumber++;
            hadCops = cops.Count > 0;
            hadRobbers = robbers.Count > 0;

            for (int i = 0; i < cops.Count; i++)
            {
                var cop = cops[i];
                cop.SetModelOverride(policeCarModel);
                cop.SetTeamColor(PoliceBlue);
                cop.SetBadge(CopBadge);
                Place(cop, copSpawns, i);
            }
            for (int i = 0; i < robbers.Count; i++)
            {
                var robber = robbers[i];
                robber.player.SetTeamColor(RobberRed);
                UpdateRobber(robber);
                Place(robber.player, robberSpawns, i);
            }

            lootMask = 0;
            for (int i = 0; i < Mathf.Min(activeLoot, lootPoints.Length); i++) SpawnLoot();
            if (players.Any(p => p.IsBot)) _ = Navigation; // built now, not mid-chase
            if (lootState)
            {
                lootState.SetLoot(lootMask);
                lootState.SetZonesLit(true);
            }
        }

        public override void OnPlayingStarted()
        {
            // No head start: cops and robbers go together. Arrests come from real hits from here on.
            playing = true;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            cops.RemoveAll(p => !p);
            robbers.RemoveAll(r => !r.player);

            float now = Time.time;
            for (int i = pendingLoot.Count - 1; i >= 0; i--)
            {
                if (now < pendingLoot[i].at) continue;
                pendingLoot.RemoveAt(i);
                SpawnLoot();
            }

            foreach (var robber in robbers) TickRobber(robber, now);
            foreach (var cop in cops)
            {
                if (!cop.IsInWorld || cop.TeleportPending) continue;
                if (cop.transform.position.y < fallHeight || Soaked(cop, now)) PutBack(cop, cop.transform.position);
            }

            if (lootState) lootState.SetLoot(lootMask);
        }

        void TickRobber(Robber robber, float now)
        {
            var player = robber.player;
            if (robber.jailedUntil >= 0f)
            {
                if (now < robber.jailedUntil) return;
                // Out of jail: back at the hideout, untouchable for a moment.
                robber.jailedUntil = -1f;
                robber.protectedUntil = now + protectTime;
                player.SetInWorld(true);
                Place(player, robberSpawns, Random.Range(0, Mathf.Max(1, robberSpawns.Length)));
                UpdateRobber(robber);
                return;
            }

            Vector3 position = player.transform.position;
            if (!player.TeleportPending && (position.y < fallHeight || Soaked(player, now)))
            {
                Drop(robber);
                PutBack(player, position);
                return;
            }

            // Picking up the bags it drives through.
            for (int i = 0; i < lootPoints.Length && robber.carried < maxCarried; i++)
            {
                if ((lootMask & (1 << i)) == 0) continue;
                if (Horizontal(position, lootPoints[i].position) > pickupRadius) continue;
                lootMask &= ~(1 << i);
                pendingLoot.Add((i, now + lootRespawnDelay));
                robber.carried++;
                UpdateRobber(robber);
            }

            // Banking them at the hideout or an escape zone.
            if (robber.carried > 0)
            {
                foreach (var zone in dropZones)
                {
                    if (Horizontal(position, zone.position) > DropRadius(zone)) continue;
                    banked += robber.carried;
                    robber.banked += robber.carried;
                    robber.carried = 0;
                    UpdateRobber(robber);
                    if (GameManager.Instance) GameManager.Instance.Celebrate(position);
                    break;
                }
            }
        }

        // Host: a crash between two cars, reported by one of them (usually both). An arrest when a cop drove into a
        // robber hard enough - the cop's own speed into the robber, so a robber reversing into a parked cop is no arrest.
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            NetworkPlayer cop;
            Robber robber;
            float copSpeed;
            if (cops.Contains(by) && (robber = robbers.FirstOrDefault(r => r.player == victim)) != null)
            {
                cop = by;
                copSpeed = byInto;
            }
            else if (cops.Contains(victim) && (robber = robbers.FirstOrDefault(r => r.player == by)) != null)
            {
                cop = victim;
                copSpeed = victimInto;
            }
            else return;

            float now = Time.time;
            if (copSpeed < arrestRamSpeed || !cop.IsInWorld) return;
            if (robber.jailedUntil >= 0f || now < robber.protectedUntil || !robber.player.IsInWorld) return;
            // The hideout is home ground: no camping the robbers' way out of jail.
            if (InHideout(robber.player.transform.position)) return;

            arrests++;
            cop.SetModeValue(cop.ModeValue + 1);
            Drop(robber);
            robber.jailedUntil = now + jailTime;
            robber.player.SetInWorld(false);
            UpdateRobber(robber);
            gm.Celebrate(robber.player.transform.position);
        }

        // ================= Water =================

        /// <summary>The city's water (WATER_ meshes: the stream, the canal, the pond, the sea); the fountain is too shallow to matter.</summary>
        static List<Bounds> FindWater()
        {
            var found = new List<Bounds>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.name.StartsWith("WATER_") && !r.name.Contains("fountain")) found.Add(r.bounds);
            return found;
        }

        static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        /// <summary>
        /// In the water for a moment now: inside a water mesh's area, below its surface, and not standing on dry
        /// ground at or above the surface (the road beside the stream, a bridge over it).
        /// </summary>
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
                // Not out of a corner for free: a robber who resets drops what they carry, and none with a cop on
                // their bumper (the reset key is no escape from an arrest).
                if (robber.jailedUntil >= 0f || Time.time - robber.lastRespawn < respawnCooldown) return;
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
            cops.Remove(player);
            robbers.RemoveAll(r => r.player == player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            wetSince.Clear();
            // The cops all gone with robbers still out: theirs; the robbers all gone: the cops'.
            bool robbersWin = banked >= LootTarget || (CopsGone && !RobbersGone);
            var winners = robbersWin ? robbers.Select(r => r.player).ToList()
                : cops.Count > 0 ? new List<NetworkPlayer>(cops) : new List<NetworkPlayer>();
            foreach (var robber in robbers)
            {
                robber.player.SetBadge(string.Empty);
                if (robber.jailedUntil >= 0f) robber.player.SetInWorld(true);
            }
            foreach (var cop in cops) cop.SetBadge(string.Empty);
            pendingLoot.Clear();
            lootMask = 0;
            if (lootState)
            {
                lootState.SetLoot(0);
                lootState.SetZonesLit(false);
            }
            return winners.Where(p => p).ToList();
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (player.Badge == CopBadge)
                return TrackerShowing ? "Oklar hırsızları gösteriyor!"
                    : $"Hırsızlara hızla vur ve tutukla!   ·   Hırsız konumu {Mathf.CeilToInt(TrackerIn)} sn sonra   ·   Sığınakta tutuklama yok";
            if (!player.Badge.StartsWith(RobberBadge)) return string.Empty;
            if (!player.IsInWorld) return "Tutuklandın! Birazdan sığınaktan yeniden çıkıyorsun.";
            if (InHideout(player.transform.position))
                return player.ModeValue > 0 ? "Sığınaktasın: çantalar kasada!" : "Sığınaktasın: burada polis seni tutuklayamaz.";
            return player.ModeValue > 0
                ? $"{player.ModeValue} çanta sende: sığınağa ya da yeşil kaçış noktasına götür!"
                : "Altın çantaları topla, polislere yakalanma!";
        }

        // ================= Helpers =================

        void UpdateRobber(Robber robber)
        {
            // The badge shows the loot carried (everyone sees whom to chase); the mode value is the same, for the HUD.
            robber.player.SetBadge(robber.carried > 0 ? $"{RobberBadge} ${robber.carried}" : RobberBadge);
            robber.player.SetModeValue(robber.carried);
        }

        // An arrested or resetting robber loses the bags; they turn up again somewhere in the city.
        void Drop(Robber robber)
        {
            for (int i = 0; i < robber.carried; i++) pendingLoot.Add((-1, Time.time + lootRespawnDelay));
            robber.carried = 0;
            UpdateRobber(robber);
        }

        void SpawnLoot()
        {
            int shown = 0;
            for (int i = 0; i < lootPoints.Length; i++) if ((lootMask & (1 << i)) != 0) shown++;
            if (shown >= activeLoot) return;
            var free = Enumerable.Range(0, lootPoints.Length).Where(i => (lootMask & (1 << i)) == 0).ToList();
            if (free.Count == 0) return;
            lootMask |= 1 << free[Random.Range(0, free.Count)];
        }

        Transform hideout;
        bool hideoutKnown;

        /// <summary>
        /// Any machine: the hideout - the drop-off at the robbers' base (where they start and come out of jail), or
        /// null where none stands there.
        /// </summary>
        Transform Hideout
        {
            get
            {
                if (hideoutKnown) return hideout;
                hideoutKnown = true;
                if (robberSpawns.Length == 0) return hideout = null;
                Vector3 bases = Middle(robberSpawns, transform.position);
                hideout = dropZones.Where(z => z && Horizontal(z.position, bases) <= DropRadius(z) + 25f)
                    .OrderBy(z => Horizontal(z.position, bases)).FirstOrDefault();
                return hideout;
            }
        }

        /// <summary>Any machine: <paramref name="position"/> is inside the hideout, where no robber is arrested.</summary>
        bool InHideout(Vector3 position)
        {
            var zone = Hideout;
            return zone && Horizontal(position, zone.position) <= DropRadius(zone);
        }

        bool CopNear(Vector3 position, float reach) =>
            cops.Any(c => c && c.IsInWorld && Horizontal(c.transform.position, position) < reach);

        static Vector3 Middle(Transform[] points, Vector3 fallback)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var p in points)
            {
                if (!p) continue;
                sum += p.position;
                count++;
            }
            return count > 0 ? sum / count : fallback;
        }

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
            // More cars than the base has marks: the rest on the street beside them (see SpawnSpots).
            var pose = SpawnSpots.Among(points, index, spawnLift);
            player.Teleport(pose.position, pose.rotation);
        }

        // Back onto the nearest street marker, facing along the street.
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
