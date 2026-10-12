using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Cops and robbers in the city. Half the players (rounded down) are cops in police cars, the rest robbers; the
    /// teams rotate each round. Everyone starts at their base (police station / hideout); when the countdown ends the
    /// robbers go at once and the cops are held in the station for a head start.
    /// Robbers pick up gold bags lying around the city (a few at a time; a new one turns up elsewhere when one is
    /// taken) and bank them at the hideout or an escape zone. A cop touching a robber arrests them: the robber loses
    /// what they carry and sits out a few seconds before starting again at the hideout. Robbers win the round by
    /// banking enough; the cops win by enough arrests or when the time runs out.
    /// </summary>
    public class CopsAndRobbersMode : GameMode
    {
        public const string CopBadge = "POLİS";
        public const string RobberBadge = "HIRSIZ";
        static readonly Color32 PoliceBlue = new(25, 55, 150, 255);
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

        [Header("Rules")]
        [Tooltip("Seconds the cops wait in the station after the start.")]
        [SerializeField] float copReleaseDelay = 8f;
        [SerializeField] int activeLoot = 4;
        [SerializeField] int maxCarried = 3;
        [SerializeField] float pickupRadius = 4f;
        [SerializeField] float defaultDropRadius = 9f;
        [SerializeField] float lootRespawnDelay = 2f;
        [Tooltip("Bags each robber is worth: the robbers win by banking robbers × this.")]
        [SerializeField] int lootPerRobber = 3;
        [Tooltip("Arrests each robber is worth: the cops win early with robbers × this.")]
        [SerializeField] int arrestsPerRobber = 2;
        [Tooltip("Car centres closer than this: the cop has caught the robber.")]
        [SerializeField] float catchDistance = 4.3f;
        [SerializeField] float jailTime = 6f;
        [Tooltip("After starting again a robber can't be caught for this long.")]
        [SerializeField] float protectTime = 3f;
        [SerializeField] float respawnCooldown = 4f;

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
        int lootMask;
        int roundNumber;
        float elapsed;
        bool copsReleased;
        int banked, arrests;

        BotNavGraph navigation;

        public override string DisplayName => "HIRSIZ POLİS";

        /// <summary>The streets for bots: the city's respawn, loot, drop-off and spawn markers, linked where clear.</summary>
        public override BotNavGraph Navigation => navigation ??= new BotNavGraph(
            respawnPoints.Concat(lootPoints).Concat(dropZones).Concat(copSpawns).Concat(robberSpawns));

        // Robber bots go for the nearest bag until full (or none is left), then the nearest drop-off;
        // cop bots chase the nearest robber that can be caught.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var robber = robbers.FirstOrDefault(r => r.player == bot);
            Vector3 position = bot.transform.position;
            if (robber != null)
            {
                if (robber.jailedUntil >= 0f) return BotGoal.None;
                if (robber.carried < maxCarried && lootMask != 0)
                {
                    var bag = Enumerable.Range(0, lootPoints.Length).Where(i => (lootMask & (1 << i)) != 0)
                        .OrderBy(i => Horizontal(lootPoints[i].position, position)).First();
                    return BotGoal.DriveTo(lootPoints[bag].position, 18f, boost: true);
                }
                if (robber.carried > 0 && dropZones.Length > 0)
                {
                    var zone = dropZones.OrderBy(z => Horizontal(z.position, position)).First();
                    return BotGoal.DriveTo(zone.position, 14f, boost: true);
                }
                return BotGoal.None;
            }
            if (!cops.Contains(bot) || !copsReleased) return BotGoal.None;
            float now = Time.time;
            var target = robbers.Where(r => r.jailedUntil < 0f && now >= r.protectedUntil && r.player.IsInWorld)
                .OrderBy(r => Horizontal(r.player.transform.position, position)).FirstOrDefault();
            return target != null ? BotGoal.DriveTo(target.player.transform.position, 30f, boost: true) : BotGoal.None;
        }
        public override string Instructions =>
            "Hırsızlar: altın çantaları topla, sığınağa ya da yeşil kaçış noktalarına götür. Polisler: hırsızlara çarpıp tutukla!";

        int LootTarget => Mathf.Max(1, robbers.Count) * lootPerRobber;
        int ArrestTarget => Mathf.Max(1, robbers.Count) * arrestsPerRobber;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || banked >= LootTarget || (cops.Count > 0 && arrests >= ArrestTarget);

        public override string Status
        {
            get
            {
                string loot = $"Kasa {banked}/{LootTarget}";
                if (cops.Count > 0 && !copsReleased)
                    return $"{loot}   ·   Polisler {Seconds(copReleaseDelay - elapsed)} sn sonra peşinizde!";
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
            elapsed = 0f;
            copsReleased = false;
            banked = arrests = 0;

            // Half the players (rounded down) are cops, the rest robbers; who's who rotates every round.
            int count = players.Count;
            int copCount = count >= 2 ? count / 2 : 0;
            for (int i = 0; i < count; i++)
            {
                var player = players[i];
                bool cop = (i + roundNumber) % count < copCount;
                if (cop) cops.Add(player);
                else robbers.Add(new Robber { player = player });
            }
            roundNumber++;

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
            // The robbers' head start: the cops stay in the station a little longer.
            foreach (var cop in cops) cop.SetInputEnabled(false);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            elapsed += deltaTime;
            cops.RemoveAll(p => !p);
            robbers.RemoveAll(r => !r.player);

            if (!copsReleased && elapsed >= copReleaseDelay)
            {
                copsReleased = true;
                foreach (var cop in cops) cop.SetInputEnabled(true);
            }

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
                if (cop.transform.position.y < fallHeight && !cop.TeleportPending) PutBack(cop, cop.transform.position);
            }

            if (copsReleased) CheckArrests(now);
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
            if (position.y < fallHeight && !player.TeleportPending)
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

        void CheckArrests(float now)
        {
            foreach (var cop in cops)
            {
                if (!cop.IsInWorld) continue;
                foreach (var robber in robbers)
                {
                    if (robber.jailedUntil >= 0f || now < robber.protectedUntil || !robber.player.IsInWorld) continue;
                    if (Vector3.Distance(cop.transform.position, robber.player.transform.position) > catchDistance) continue;

                    arrests++;
                    cop.SetModeValue(cop.ModeValue + 1);
                    Drop(robber);
                    robber.jailedUntil = now + jailTime;
                    robber.player.SetInWorld(false);
                    UpdateRobber(robber);
                    if (GameManager.Instance) GameManager.Instance.Celebrate(robber.player.transform.position);
                }
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            var robber = robbers.FirstOrDefault(r => r.player == player);
            if (robber != null)
            {
                // Not out of a corner for free: a robber who resets drops what they carry.
                if (robber.jailedUntil >= 0f || Time.time - robber.lastRespawn < respawnCooldown) return;
                robber.lastRespawn = Time.time;
                Drop(robber);
                PutBack(player, player.transform.position);
                return;
            }
            if (!cops.Contains(player) || !copsReleased) return;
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
            bool robbersWin = banked >= LootTarget;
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
                return !player.InputEnabled ? "Merkezde bekle, hırsızlara biraz avans veriliyor..."
                    : TrackerShowing ? "Oklar hırsızları gösteriyor!"
                    : $"Hırsızlara çarp ve tutukla!   ·   Hırsız konumu {Mathf.CeilToInt(TrackerIn)} sn sonra";
            if (!player.Badge.StartsWith(RobberBadge)) return string.Empty;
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
            var point = points[Mathf.Abs(index) % points.Length];
            player.Teleport(point.position + Vector3.up * spawnLift, Flat(point));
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
