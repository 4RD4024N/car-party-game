using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Demolition derby: everyone in a walled dirt bowl, every car with 100 points of health. A crash costs the car hit
    /// health by how hard the other car drove into it, and the car that hit a little by how hard it hit (a nose is
    /// stronger than a door); walls cost nothing. At 0 the car blows up and is out. The last car running scores; when the
    /// time is up, the healthiest ones do.
    /// <para>
    /// Health is the host's, shown over every car (its badge) and in the HUD (<see cref="NetworkPlayer.ModeValue"/>).
    /// Each crash comes in from the machine of every car in it (<see cref="NetworkPlayer.CarsCollided"/>): each report
    /// is only that car's own damage.
    /// </para>
    /// </summary>
    public class DerbyMode : GameMode
    {
        [Header("Arena")]
        [SerializeField] Vector3 center = new(-1200f, 300f, 1200f);
        [Tooltip("Half the bowl's length and width (an oval).")]
        [SerializeField] Vector2 radius = new(50f, 34f);

        [Header("Rules")]
        [SerializeField] int health = 100;
        [Tooltip("Health per m/s the other car drove into this one, over the first few.")]
        [SerializeField] float damagePerSpeed = 3.2f;
        [Tooltip("Share of that the car that hits takes itself.")]
        [SerializeField] float ownShare = 0.25f;
        [SerializeField] float maxHit = 45f;

        const float FreeSpeed = 2f;   // m/s: a nudge does nothing
        const float SameCrash = 0.35f; // s: a second report of the same crash is dropped

        static readonly Color Dirt = new(0.36f, 0.27f, 0.18f);
        static readonly Color Concrete = new(0.55f, 0.55f, 0.55f);
        static readonly Color Tyre = new(0.1f, 0.1f, 0.11f);

        Transform root;
        readonly List<Material> paint = new();

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float> hp = new();
        readonly Dictionary<(NetworkPlayer, NetworkPlayer), float> lastCrash = new();
        int starting;
        bool playing;

        public override string DisplayName => "DEMOLITION DERBY";
        public override string Instructions => "Çarp, ez, hurdaya çevir! Çarpılan hasar alır; canı biten patlar. Son ayakta kalan kazanır.";
        public override bool IsRoundOver => TimeRemaining <= 0f || (starting > 1 ? alive.Count <= 1 : alive.Count == 0);
        public override string Status => $"Ayakta: {alive.Count}   ·   {Seconds(TimeRemaining)} sn";

        protected override bool BuildsMap => true;
        protected override void BuildMap() => BuildBowl();

        protected override void ClearMap()
        {
            foreach (var m in paint) if (m) Destroy(m);
            paint.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
        }

        // ================= The bowl (every machine) =================

        Vector3 OnOval(float angle, float scale = 1f) =>
            center + new Vector3(Mathf.Cos(angle) * radius.x * scale, 0f, Mathf.Sin(angle) * radius.y * scale);

        void BuildBowl()
        {
            root = ArenaKit.Root("DerbyBowl");
            var random = new System.Random(808);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(radius.x * 2f + 30f, 1f, radius.y * 2f + 30f), Dirt, art: "DerbyFloor");

            // The wall: concrete blocks round the oval, a ring of tyres inside it.
            const int segments = 44;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = OnOval(a0, 1.04f), p1 = OnOval(a1, 1.04f);
                Vector3 mid = (p0 + p1) * 0.5f;
                float length = Vector3.Distance(p0, p1) + 0.4f;
                var turn = Quaternion.LookRotation(p1 - p0);
                ArenaKit.Box(root, "DerbyWall", mid + Vector3.up * 1.1f, new Vector3(1.2f, 2.2f, length), Concrete, turn, art: "DerbyBarrier");
                if (i % 2 == 0)
                    ArenaKit.Cylinder(root, "TyreWall", OnOval((a0 + a1) * 0.5f, 0.995f) + Vector3.up * 0.6f, 1.4f, 1.2f, Tyre, collider: true, art: "DerbyTires");
            }

            // In the bowl: a few tyre stacks and two wrecks to ram each other round.
            foreach (var (x, z) in new[] { (-22f, 0f), (22f, 0f), (0f, -14f), (0f, 14f) })
                ArenaKit.Cylinder(root, "TyreStack", center + new Vector3(x, 0.9f, z), 2.4f, 1.8f, Tyre, collider: true, art: "DerbyTires");
            var library = Library;
            if (library)
                foreach (var (x, z, yaw) in new[] { (-10f, 5f, 30f), (12f, -6f, 200f) })
                {
                    var wreck = new GameObject("DerbyWreck").transform;
                    wreck.SetParent(root, false);
                    wreck.SetPositionAndRotation(center + new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                    var bounds = TrafficCar.Dress(wreck, library, library.Selectable(random.Next(library.Count)), new Color(0.3f, 0.2f, 0.15f), out _, out var material);
                    if (material) paint.Add(material);
                    var box = wreck.gameObject.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = bounds.size;
                    // Smoke rising from it (a model only: nothing shows without one).
                    var smoke = ArenaKit.Box(root, "WreckSmoke", wreck.position + Vector3.up * 3.5f, new Vector3(2f, 5f, 2f), Tyre, collider: false);
                    if (!ArenaKit.Dress(smoke, "DerbySmoke")) Destroy(smoke);
                }

            // Outside: stands on the long sides, floodlights at the four corners (looks only).
            foreach (float side in new[] { -1f, 1f })
                for (int k = -1; k <= 1; k++)
                    ArenaKit.Box(root, "Stand", center + new Vector3(k * 30f, 4f, side * (radius.y + 12f)), new Vector3(28f, 8f, 10f), Concrete,
                        Quaternion.LookRotation(new Vector3(0f, 0f, -side)), collider: false, art: "DerbyStand");
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ArenaKit.Box(root, "Floodlight", center + new Vector3(sx * (radius.x + 6f), 9f, sz * (radius.y + 6f)), new Vector3(3f, 18f, 3f), Concrete,
                        Quaternion.LookRotation(new Vector3(-sx, 0f, -sz)), collider: false, art: "DerbyLight");
            for (int i = 0; i < 8; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                ArenaKit.Box(root, "Flag", OnOval(a, 1.12f) + Vector3.up * 2.5f, new Vector3(0.8f, 5f, 0.2f), new Color(0.9f, 0.2f, 0.15f), collider: false, art: "DerbyFlag");
            }
        }

        static CarModelLibrary Library
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals ? visuals.Library : null;
            }
        }

        // ================= Round (host) =================

        public override Pose GetSpawnPose(int slot)
        {
            // Round the edge, facing the middle.
            float angle = (Mathf.Abs(slot) % 12) / 12f * Mathf.PI * 2f + 0.2f;
            Vector3 position = OnOval(angle, 0.78f) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(center - position));
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players.Where(p => p));
            hp.Clear();
            lastCrash.Clear();
            starting = alive.Count;
            foreach (var p in alive)
            {
                hp[p] = health;
                Show(p);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (!victim || !by || !alive.Contains(victim) || !hp.ContainsKey(victim)) return;
            var key = (victim, by);
            if (lastCrash.TryGetValue(key, out float at) && Time.time - at < SameCrash) return;
            lastCrash[key] = Time.time;
            float damage = Mathf.Max(0f, byInto - FreeSpeed) * damagePerSpeed + Mathf.Max(0f, victimInto - FreeSpeed) * damagePerSpeed * ownShare;
            if (damage < 1f) return;
            hp[victim] = Mathf.Max(0f, hp[victim] - Mathf.Min(damage, maxHit));
            if (hp[victim] <= 0f) Wreck(victim);
            else Show(victim);
            // The one who did it gets the credit (for the HUD's line).
            if (by && damage >= 10f) by.PlayHitEverywhere(by.transform.position + Vector3.up, 2f);
        }

        void Show(NetworkPlayer p)
        {
            int value = Mathf.CeilToInt(hp.GetValueOrDefault(p));
            p.SetModeValue(value);
            p.SetBadge($"CAN {value}");
        }

        void Wreck(NetworkPlayer p)
        {
            alive.Remove(p);
            p.SetModeValue(0);
            p.SetBadge("HURDA");
            if (PartyModeNet.Instance) PartyModeNet.Instance.Boom(p.transform.position + Vector3.up, 6f);
            p.SetInWorld(false);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            alive.RemoveAll(p => !p);
            if (!playing) return;
            foreach (var p in alive.ToList())
                if (Fell(p, center.y - 10f)) Wreck(p);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            // Flipped over: back on its wheels where it is, at a price.
            if (!playing || !alive.Contains(player)) return;
            hp[player] = Mathf.Max(1f, hp[player] - 10f);
            Show(player);
            var position = player.transform.position;
            player.Teleport(new Vector3(position.x, center.y + 0.8f, position.z), ArenaKit.Flat(player.transform.forward));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            hp.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            var standing = alive.Where(p => p).ToList();
            float best = standing.Count > 0 ? standing.Max(p => hp.GetValueOrDefault(p)) : 0f;
            var winners = standing.Where(p => hp.GetValueOrDefault(p) >= best - 0.5f).ToList();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p)) p.SetBadge(string.Empty);
            return winners;
        }

        // Bots: ram the nearest car, boost in the last stretch; a wounded one picks on the weakest instead.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || !alive.Contains(bot)) return BotGoal.None;
            float mine = hp.GetValueOrDefault(bot);
            Vector3 position = bot.transform.position;
            // Wounded with a car coming at it: out of the way, toward open ground.
            var hunter = NearestOpponent(bot, p => alive.Contains(p));
            if (mine < 30f && hunter)
            {
                Vector3 from = position - hunter.transform.position;
                from.y = 0f;
                Vector3 coming = hunter.Car ? hunter.Car.Velocity : Vector3.zero;
                coming.y = 0f;
                if (from.magnitude < 18f && Vector3.Dot(coming, from) > 0f)
                {
                    Vector3 sidestep = Vector3.Cross(Vector3.up, coming.normalized) * (Vector3.Dot(from, Vector3.Cross(Vector3.up, coming)) >= 0f ? 1f : -1f);
                    Vector3 flee = position + (from.normalized + sidestep) * 15f;
                    Vector3 local = flee - center;
                    flee = center + new Vector3(Mathf.Clamp(local.x, -radius.x * 0.75f, radius.x * 0.75f), 0f, Mathf.Clamp(local.z, -radius.y * 0.75f, radius.y * 0.75f));
                    return BotGoal.DriveTo(flee, 24f, boost: true);
                }
            }
            var target = mine < 35f
                ? alive.Where(p => p != bot).OrderBy(p => hp.GetValueOrDefault(p)).FirstOrDefault()
                : hunter;
            if (!target) return BotGoal.DriveTo(center, 8f);
            Vector3 meet = Intercept(bot, target, 1.2f);
            float d = Vector3.Distance(meet, position);
            // A nose is stronger than a door: in front of it or behind it, swing round to its side first (the bold
            // ones go straight in).
            Vector3 toUs = position - target.transform.position;
            toUs.y = 0f;
            if (d > 10f && Aggression(bot) < 0.7f && Mathf.Abs(Vector3.Dot(toUs.normalized, target.transform.forward)) > 0.75f)
            {
                Vector3 flank = target.transform.right * (Vector3.Dot(toUs, target.transform.right) >= 0f ? 1f : -1f);
                return BotGoal.DriveTo(meet + flank * 9f, 22f);
            }
            return BotGoal.DriveTo(meet, 26f, boost: d < 25f);
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.IsInWorld ? $"Canın {player.ModeValue}   ·   Burnunla vur, yan ve arkadan yeme   ·   Ters döndüysen R (-10 can)"
                : "Hurdaya döndün! Diğerlerini izle.";
    }
}
