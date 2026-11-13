using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Cops and robbers, on one of four maps (the coast city, Kapadokya, the gold-rush town, the prison island: see
    /// <see cref="MapNames"/>; another each round). The host sets how many are cops in police cars (<see cref="MatchRules.Cops"/>;
    /// half the players, rounded down, by default), the rest are robbers; who's who rotates each round. Everyone starts at their base (police station / hideout) and everyone goes when the
    /// countdown ends.
    /// Robbers pick up gold bags lying around the city (a few at a time; a new one turns up elsewhere when one is
    /// taken) and bank them at the hideout or an escape zone. A cop ramming a robber - a real hit, driven into them,
    /// not a brush or a car parked alongside - arrests them: the robber loses what they carry and sits out a few
    /// seconds before starting again at the hideout. A car that ends up in the stream, the canal or the sea is put
    /// back on the street. No names over the cars: the colours and the police cars tell the teams apart.
    /// Robbers win the round by banking enough; the cops win by enough arrests or when the time runs out.
    /// Each side has an item on the horn key (H / LB): a cop drops a spike strip behind its car (a few per round, one
    /// more per arrest) that blows a robber's tyres - a hard brake and a crawl for a few seconds; a robber drops a
    /// paint bomb (one per round, one more per bag banked, two at most) that blinds every cop close by: their controls
    /// go backwards and their tracker arrows stay off for those seconds (there is no per-screen blind overlay, so the
    /// blind is the EMP scramble).
    /// </summary>
    public class CopsAndRobbersMode : GameMode
    {
        public const string CopBadge = "POLİS";
        public const string RobberBadge = "HIRSIZ";
        public static readonly Color32 PoliceBlue = new(25, 55, 150, 255);
        static readonly Color32 RobberRed = new(215, 60, 35, 255);

        // ----- The horn items (host rules; see the class summary) -----
        /// <summary>Spike strips a cop starts the round with, one more per arrest, and the most it holds.</summary>
        public const int SpikeCharges = 2, SpikeChargesMax = 4;
        /// <summary>Paint bombs a robber starts the round with, one more per bag banked, and the most it holds.</summary>
        public const int PaintCharges = 1, PaintChargesMax = 2;
        /// <summary>A strip is laid this far (m) behind the cop's car, across its heading, this long (m).</summary>
        public const float SpikeBehind = 3f, SpikeLength = 7f;
        /// <summary>Seconds a strip lies on the road (the same as its visual, <see cref="PartyFx.SpikeLife"/>).</summary>
        public const float SpikeLife = PartyFx.SpikeLife;
        /// <summary>A robber whose body is this close (m) to a strip's line is caught by it.</summary>
        public const float SpikeReach = 1.2f;
        /// <summary>Tyres blown: the speed left at once, the seconds flat, the crawl (m/s) the host holds it to meanwhile.</summary>
        public const float SpikeKeepSpeed = 0.3f, FlatSeconds = 5f, FlatMaxSpeed = 10f;
        /// <summary>Flat: every this many seconds the host sheds the speed over the crawl again (not every frame: an RPC each).</summary>
        public const float FlatShedInterval = 0.2f;
        /// <summary>A paint bomb's reach (m) and how long (s) a cop in it is blind (its controls reversed).</summary>
        public const float PaintRadius = 9f, PaintBlind = 3f;
        // A robber put somewhere else (jail, the water) moved further than this since last tick: not a drive over a strip.
        const float SpikeTeleportJump = 15f;
        // Bots: a cop bot lays a strip with a robber this close behind it; a robber bot with bags throws paint with a
        // cop this close; and each bot waits this long between items.
        const float BotSpikeBehind = 12f, BotPaintReach = 8f, BotItemCooldown = 6f;

        [Header("Map")]
        [Tooltip("Always this map (its scene's name, e.g. Map_Cops_Prison), to try one out; empty: another each time.")]
        [SerializeField] string onlyMap = string.Empty;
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

        /// <summary>
        /// Any machine: the cops' tracker is showing now (on the server's clock, the same for every cop) - unless this
        /// machine's own cop is blinded by a paint bomb (its controls scrambled, see <see cref="PaintBlind"/>): then
        /// its arrows stay off.
        /// </summary>
        public bool TrackerShowing => TrackerPhase < trackerDuration && !LocalBlinded;

        /// <summary>Any machine: this machine's player is a cop blinded by a paint bomb right now (its scramble is the blind).</summary>
        public static bool LocalBlinded
        {
            get
            {
                var local = NetworkPlayer.Local;
                return local && local.Badge == CopBadge && local.ScrambledFor > 0f;
            }
        }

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
            public int paint;             // paint bombs in hand
            public float flatUntil = -1f; // tyres blown until (-1: fine)
            public float nextShed;        // flat: when the host next sheds its speed
            public Vector3 lastPosition;  // where it was last tick (for driving over a strip between ticks)
            public bool moved;            // lastPosition is set
        }

        // A spike strip lying on the road: its line (a to b), whose it is, and when it is gone.
        class Strip
        {
            public Vector3 a, b;
            public NetworkPlayer owner;
            public float until;
        }

        readonly List<NetworkPlayer> cops = new();
        readonly List<Robber> robbers = new();
        readonly List<Strip> strips = new();
        readonly Dictionary<NetworkPlayer, int> spikeCharges = new();
        readonly Dictionary<NetworkPlayer, bool> hornHeld = new();
        readonly Dictionary<NetworkPlayer, float> botNextItem = new();
        readonly Dictionary<NetworkPlayer, float> copRespawns = new();
        readonly List<(int point, float at)> pendingLoot = new();
        readonly Dictionary<NetworkPlayer, float> wetSince = new();
        int lootMask;
        int roundNumber;
        bool playing;
        int banked, arrests;
        List<Bounds> water;

        BotNavGraph navigation;
        // The map the bots' graph was made for (it is kept while the same map comes round again).
        string navigationMap;

        // ================= The maps =================

        // Each map scene's name on screen (an unknown scene: none).
        static readonly Dictionary<string, string> MapNames = new()
        {
            { "Map_City", "Kıyı Şehri" },
            { "Map_Cops_Capp", "Kapadokya" },
            { "Map_Cops_West", "Altına Hücum Kasabası" },
            { "Map_Cops_Prison", "Hapishane Adası" },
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

        /// <summary>The streets for bots: this map's respawn, loot, drop-off and spawn markers, linked where clear.</summary>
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
        public override string Instructions => MapPrefix +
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

        // ================= Round =================

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            cops.Clear();
            robbers.Clear();
            copRespawns.Clear();
            pendingLoot.Clear();
            wetSince.Clear();
            strips.Clear();
            spikeCharges.Clear();
            hornHeld.Clear();
            botNextItem.Clear();
            playing = false;
            banked = arrests = 0;
            // Worked out from this round's map, which is loaded and linked by now.
            water = FindWater();
            if (navigationMap != MapScene || navigation is { Count: 0 })
            {
                navigation = null;
                navigationMap = MapScene;
            }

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
            if (PartyModeNet.Instance) PartyModeNet.Instance.ClearItems(); // last round's counts off every HUD

            for (int i = 0; i < cops.Count; i++)
            {
                var cop = cops[i];
                cop.SetModelOverride(policeCarModel);
                cop.SetTeamColor(PoliceBlue);
                cop.SetBadge(CopBadge);
                Place(cop, copSpawns, i);
                spikeCharges[cop] = SpikeCharges;
                SendCharges(cop, SpikeCharges);
            }
            for (int i = 0; i < robbers.Count; i++)
            {
                var robber = robbers[i];
                robber.player.SetTeamColor(RobberRed);
                robber.paint = PaintCharges;
                SendCharges(robber.player, PaintCharges);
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
            strips.RemoveAll(s => now >= s.until || !s.owner);

            if (playing)
            {
                // The horn key is the item key: a press (the replicated horn flag going up since last tick) uses it.
                foreach (var cop in cops) if (HornPressed(cop)) UseSpikes(cop);
                foreach (var robber in robbers) if (HornPressed(robber.player)) UsePaint(robber);
                TickBotItems(now);
            }

            foreach (var robber in robbers) TickRobber(robber, now);
            foreach (var cop in cops)
            {
                if (!cop.IsInWorld || cop.TeleportPending) continue;
                if (cop.transform.position.y < fallHeight || Soaked(cop, now)) PutBack(cop, cop.transform.position);
            }

            if (lootState) lootState.SetLoot(lootMask);
        }

        // Host: the player's horn went down since last tick (the replicated input's flag: a rising edge per player).
        // A bot's input never carries the horn (its BotDriver sends no flag), so bots use their items in TickBotItems.
        bool HornPressed(NetworkPlayer player)
        {
            bool horn = player.InputState.Horn;
            hornHeld.TryGetValue(player, out bool held);
            hornHeld[player] = horn;
            return horn && !held && player.InputEnabled && player.IsInWorld;
        }

        // Host: the bots' items. A cop bot lays a strip with a robber close behind it (where the robber is heading over
        // where it just drove); a robber bot with bags throws paint with a cop close.
        void TickBotItems(float now)
        {
            foreach (var cop in cops)
            {
                if (!cop.IsBot || !cop.IsInWorld || !ChargesOf(cop, out int charges) || charges <= 0) continue;
                if (botNextItem.TryGetValue(cop, out float next) && now < next) continue;
                Vector3 position = cop.transform.position;
                Vector3 forward = cop.transform.forward;
                forward.y = 0f;
                bool chased = robbers.Any(r => Catchable(r, now) && Horizontal(r.player.transform.position, position) < BotSpikeBehind
                    && Vector3.Dot(r.player.transform.position - position, forward) < 0f);
                if (!chased) continue;
                botNextItem[cop] = now + BotItemCooldown;
                UseSpikes(cop);
            }
            foreach (var robber in robbers)
            {
                var bot = robber.player;
                if (!bot.IsBot || robber.paint <= 0 || robber.carried <= 0 || robber.jailedUntil >= 0f || !bot.IsInWorld) continue;
                if (botNextItem.TryGetValue(bot, out float next) && now < next) continue;
                if (!CopNear(bot.transform.position, BotPaintReach)) continue;
                botNextItem[bot] = now + BotItemCooldown;
                UsePaint(robber);
            }
        }

        bool ChargesOf(NetworkPlayer cop, out int charges) => spikeCharges.TryGetValue(cop, out charges);

        // ================= Items =================

        /// <summary>Host: the cop lays a spike strip behind its car, across its heading (one of its charges).</summary>
        public void UseSpikes(NetworkPlayer cop)
        {
            if (!playing || !cop || !cop.IsInWorld || !cops.Contains(cop)) return;
            if (!ChargesOf(cop, out int charges) || charges <= 0) return;
            spikeCharges[cop] = charges - 1;
            SendCharges(cop, charges - 1);

            Vector3 forward = Vector3.ProjectOnPlane(cop.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 centre = cop.transform.position - forward * SpikeBehind;
            Vector3 across = Vector3.Cross(Vector3.up, forward); // the car's right
            int yaw = Mathf.RoundToInt(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
            yaw = ((yaw % 360) + 360) % 360;
            strips.Add(new Strip
            {
                a = centre - across * (SpikeLength * 0.5f),
                b = centre + across * (SpikeLength * 0.5f),
                owner = cop,
                until = Time.time + SpikeLife,
            });
            // Everyone sees it lie there: the length as the size, the yaw in the colour (see PartyModeNet.SplashSpikes).
            var net = PartyModeNet.Instance;
            if (net) net.Splash(PartyModeNet.SplashSpikes, centre, SpikeLength, yaw);
            Debug.Log($"[CarParty] {cop.DisplayName} laid a spike strip ({charges - 1} left)");
        }

        // Host: the robber throws a paint bomb where it is: every cop in reach is blinded (one of its charges).
        void UsePaint(Robber robber)
        {
            var player = robber.player;
            if (!playing || !player || !player.IsInWorld || robber.jailedUntil >= 0f || robber.paint <= 0) return;
            robber.paint--;
            SendCharges(player, robber.paint);
            Vector3 position = player.transform.position;
            var net = PartyModeNet.Instance;
            if (net) net.Splash(PartyModeNet.SplashPaint, position, PaintRadius, player.Slot);
            int blinded = 0;
            foreach (var cop in cops)
            {
                if (!cop || !cop.IsInWorld || Horizontal(cop.transform.position, position) > PaintRadius) continue;
                // "Blind": the controls go backwards (the EMP scramble) and the local tracker stays off (LocalBlinded).
                cop.Scramble(PaintBlind);
                blinded++;
            }
            Debug.Log($"[CarParty] {player.DisplayName} threw a paint bomb: {blinded} cop(s) blinded ({robber.paint} left)");
        }

        // Host: the strips a robber drove over since last tick - the first one catches it: tyres blown.
        void TickStrips(Robber robber, Vector3 position, float now)
        {
            var player = robber.player;
            Vector3 from = robber.moved && Horizontal(robber.lastPosition, position) < SpikeTeleportJump ? robber.lastPosition : position;
            if (robber.flatUntil < 0f && now >= robber.protectedUntil)
            {
                for (int i = 0; i < strips.Count; i++)
                {
                    var strip = strips[i];
                    if (!Crosses(strip, from, position)) continue;
                    strips.RemoveAt(i);
                    robber.flatUntil = now + FlatSeconds;
                    robber.nextShed = now + FlatShedInterval;
                    // A hard brake and a twitch of the tail; then the crawl is held below (no handling hook for it).
                    player.Knock(Vector3.zero, Random.Range(-0.8f, 0.8f), SpikeKeepSpeed);
                    player.PlayHitEverywhere(position, 12f);
                    var net = PartyModeNet.Instance;
                    if (net) net.Splash(PartyModeNet.SplashZap, position, 2f);
                    Debug.Log($"[CarParty] {player.DisplayName} hit {(strip.owner ? strip.owner.DisplayName : "a cop")}'s spike strip");
                    break;
                }
            }
            // Flat: whatever speed it gathers over the crawl is shed again, a few times a second.
            if (robber.flatUntil >= 0f)
            {
                if (now >= robber.flatUntil) robber.flatUntil = -1f;
                else if (now >= robber.nextShed)
                {
                    robber.nextShed = now + FlatShedInterval;
                    Vector3 velocity = player.Car ? player.Car.Velocity : Vector3.zero;
                    velocity.y = 0f;
                    float speed = velocity.magnitude;
                    if (speed > FlatMaxSpeed) player.Knock(Vector3.zero, 0f, FlatMaxSpeed / speed);
                }
            }
            robber.lastPosition = position;
            robber.moved = true;
        }

        // The robber's drive from one tick to the next went over the strip: its body is within reach of the strip's
        // line at either end, or the two lines cross (a fast car steps right over it between ticks).
        static bool Crosses(Strip strip, Vector3 from, Vector3 to)
        {
            if (SegmentDistance(to, strip.a, strip.b) <= SpikeReach) return true;
            if (from == to) return false;
            if (SegmentDistance(from, strip.a, strip.b) <= SpikeReach) return true;
            return SegmentsCross(from, to, strip.a, strip.b);
        }

        // Horizontal distance from a point to a line segment.
        static float SegmentDistance(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector2 p = new(point.x, point.z), s = new(a.x, a.z), e = new(b.x, b.z);
            Vector2 line = e - s;
            float length = line.sqrMagnitude;
            float t = length > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - s, line) / length) : 0f;
            return Vector2.Distance(p, s + line * t);
        }

        // Two horizontal segments cross (strictly, each straddling the other's line).
        static bool SegmentsCross(Vector3 p1, Vector3 p2, Vector3 q1, Vector3 q2)
        {
            static float Side(Vector3 a, Vector3 b, Vector3 c) => (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
            float d1 = Side(q1, q2, p1), d2 = Side(q1, q2, p2), d3 = Side(p1, p2, q1), d4 = Side(p1, p2, q2);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        // Host: a player's item count to every machine (its own HUD shows it), by its slot (PartyModeNet.SetItem).
        static void SendCharges(NetworkPlayer player, int charges)
        {
            var net = PartyModeNet.Instance;
            if (net) net.SetItem(player.Slot, charges);
        }

        // Any machine: the item count the host set for this player, or -1 before any.
        static int ChargesShown(NetworkPlayer player)
        {
            var net = PartyModeNet.Instance;
            return net ? net.Item(player.Slot) : -1;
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

            if (playing && player.IsInWorld && !player.TeleportPending) TickStrips(robber, position, now);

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
                    // A bag banked earns a paint bomb (up to the most it holds).
                    if (robber.paint < PaintChargesMax)
                    {
                        robber.paint++;
                        SendCharges(player, robber.paint);
                    }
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
            // An arrest earns the cop a spike strip (up to the most it holds).
            if (ChargesOf(cop, out int charges) && charges < SpikeChargesMax)
            {
                spikeCharges[cop] = charges + 1;
                SendCharges(cop, charges + 1);
            }
            Drop(robber);
            robber.jailedUntil = now + jailTime;
            robber.player.SetInWorld(false);
            UpdateRobber(robber);
            gm.Celebrate(robber.player.transform.position);
        }

        // ================= Water =================

        /// <summary>This map's water (WATER_ meshes: the city's stream, canal, pond and sea, the town's pools, the bay); the city's fountain is too shallow to matter.</summary>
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
            strips.Clear();
            hornHeld.Clear();
            botNextItem.Clear();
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

        // ================= The HUD as data (every machine, replicated state only; task M-07) =================
        // Roles are the badges. A cop's arrests are its ModeValue; a robber's is the bags it carries, plus a hundred for
        // each it has banked (UpdateRobber) - the vault is the sum of those. The tower lists only the local player's
        // own side (names stay hidden in this mode: no row, no feed line names the other side's cars); the other side
        // is a count up top. Item counts are the party net's.

        const int BankedUnit = 100;

        readonly RaceHudKit hud = new();
        int hudVault = -1;
        bool hudWasJailed;

        public override HudArchetype HudLayout => HudArchetype.Asymmetric;
        public override string HudMetricKey => "hud.metric.score";

        static bool IsCop(NetworkPlayer p) => p && p.Badge == CopBadge;
        static bool IsRobber(NetworkPlayer p) => p && p.Badge.StartsWith(RobberBadge);
        static int Carried(NetworkPlayer p) => p ? p.ModeValue % BankedUnit : 0;

        static int RobberCount => NetworkPlayer.All.Count(IsRobber);
        static int CopCount => NetworkPlayer.All.Count(IsCop);
        static int Vault => NetworkPlayer.All.Where(IsRobber).Sum(p => p.ModeValue / BankedUnit);
        static int Arrests => NetworkPlayer.All.Where(IsCop).Sum(p => p.ModeValue);

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            int vault = Vault;
            if (!quiet && hudVault >= 0 && vault > hudVault)
                HudEvents.Raise(HudEvent.Center(new HudText("hud.cops.banked", vault - hudVault), new HudText("hud.cops.banked.sub", vault, Mathf.Max(1, RobberCount) * lootPerRobber)));
            hudVault = vault;
            bool jailed = IsRobber(local) && !local.IsInWorld;
            if (jailed && !hudWasJailed && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.cops.jailed.you"), new HudText("hud.cops.jailed.sub", jailTime)));
            hudWasJailed = jailed;
        }

        // The local side only, in slot order (the other side is a count up top: who is who stays hidden).
        public override void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            var local = NetworkPlayer.Local;
            bool cop = IsCop(local), robber = IsRobber(local);
            if (!cop && !robber || players == null) return;
            foreach (var p in players)
                if (p && (cop ? IsCop(p) : IsRobber(p))) into.Add(HudRank(p, players));
            into.Sort(CompareRows);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            if (IsCop(player))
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
                entry.ValueKey = "hud.cops.jailed";
                entry.Badge = HudIcon.Handcuffs;
                return entry;
            }
            int carried = Carried(player);
            if (carried > 0)
            {
                entry.Kind = HudValueKind.Count;
                entry.Value = carried;
                entry.Max = maxCarried;
                entry.Badge = HudIcon.Money;
            }
            return entry;
        }

        // Up top: both sides' goals, whichever fills first wins; a cop's tracker.
        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            if (MapNames.ContainsKey(MapScene ?? string.Empty)) into.MapKey = "map." + MapScene;
            int robbers = Mathf.Max(1, RobberCount);
            into.Counters.Add(new HudCounter { Icon = HudIcon.Money, Key = "hud.cops.vault", Value = Vault, Max = robbers * lootPerRobber, Team = -1 });
            if (CopCount > 0)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Handcuffs, Key = "hud.cops.arrests", Value = Arrests, Max = robbers * arrestsPerRobber, Team = -1 });
            if (!IsCop(NetworkPlayer.Local)) return;
            into.Chips.Add(TrackerShowing ? new HudChip(HudChipKind.Warning, "hud.cops.radar.on")
                : new HudChip(HudChipKind.Event, "hud.cops.radar", TrackerIn));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (IsCop(local))
            {
                into.Main = new HudText("hud.cops.role.cop");
                into.Sub = local.ScrambledFor > 0f ? new HudText("hud.cops.blind", Mathf.Ceil(local.ScrambledFor))
                    : TrackerShowing ? new HudText("hud.cops.radar.on") : new HudText("hud.cops.hunt");
                return;
            }
            if (!IsRobber(local)) return;
            if (!local.IsInWorld)
            {
                into.Main = new HudText("hud.cops.jailed.you");
                return;
            }
            into.Main = new HudText("hud.cops.role.robber");
            int carried = Carried(local);
            into.Sub = InHideout(local.transform.position) ? new HudText("hud.cops.safe")
                : carried > 0 ? new HudText("hud.cops.carry", carried, maxCarried) : new HudText("hud.cops.collect");
        }

        // A cop's spike strips, a robber's paint bombs ({Horn}).
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || !local.IsInWorld) return;
            bool cop = IsCop(local);
            if (!cop && !IsRobber(local)) return;
            int charges = ChargesShown(local);
            if (charges < 0) return;
            var slot = HudSlot.Make(cop ? HudIcon.None : HudIcon.Paint, "Horn", cop ? "hud.cops.spikes" : "hud.cops.paint");
            slot.Count = charges;
            into.Add(slot);
        }

        // A robber: the nearest bag lying in the city while there is room, the nearest drop zone while carrying.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!IsRobber(local) || !local.IsInWorld) return;
            Vector3 at = local.transform.position;
            int carried = Carried(local);
            if (carried > 0)
            {
                var zone = dropZones.Where(z => z).OrderBy(z => Horizontal(z.position, at)).FirstOrDefault();
                if (zone) into.Add(new HudArrow { Icon = HudIcon.Money, Position = zone.position, Team = -1, Primary = true, OnScreen = true });
            }
            if (carried >= maxCarried || !lootState) return;
            int mask = lootState.LootMask;
            Transform nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < lootPoints.Length; i++)
            {
                if ((mask & (1 << i)) == 0 || !lootPoints[i]) continue;
                float d = Horizontal(lootPoints[i].position, at);
                if (d >= best) continue;
                best = d;
                nearest = lootPoints[i];
            }
            if (nearest) into.Add(new HudArrow { Icon = HudIcon.Money, Position = nearest.position, Team = -1, Primary = carried == 0, OnScreen = true });
        }

        // ================= Helpers =================

        void UpdateRobber(Robber robber)
        {
            // The badge shows the loot carried (everyone sees whom to chase); the mode value the same, plus a hundred
            // for each bag banked (every machine's vault, see the HUD).
            robber.player.SetBadge(robber.carried > 0 ? $"{RobberBadge} ${robber.carried}" : RobberBadge);
            robber.player.SetModeValue(robber.carried + BankedUnit * robber.banked);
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

        /// <summary>
        /// Any machine: the hideout - the drop-off at the robbers' base (where they start and come out of jail), or
        /// null where none stands there. Kept while its map is loaded: the marker goes with the map, and the next map's is
        /// found then.
        /// </summary>
        Transform Hideout
        {
            get
            {
                if (hideout) return hideout;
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
