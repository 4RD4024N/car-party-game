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
    /// time is up, the standing car that dealt the most does.
    /// <para>
    /// Points are the damage a car deals, and a bonus (and some health back) for each car it wrecks. A car that deals
    /// nothing for <see cref="IdleGrace"/> seconds overheats and slowly loses health (never below 1), so hiding by the
    /// wall does not win; the last <see cref="SuddenDeath"/> seconds every hit does double damage.
    /// </para>
    /// <para>
    /// Health is the host's, shown over every car (its badge) and in the HUD (<see cref="NetworkPlayer.ModeValue"/>).
    /// Each crash comes in from the machine of every car in it (<see cref="NetworkPlayer.CarsCollided"/>): each report
    /// is only that car's own damage.
    /// </para>
    /// <para>
    /// With the host's team derby (<see cref="MatchRules.DerbyTeams"/>) it is Kırmızı against Mavi: a team-mate's hit
    /// does no harm, and the team with a car still running when the other has none wins (at the whistle the team with
    /// more cars running, then more points).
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

        /// <summary>Seconds a car may go without dealing damage before it overheats.</summary>
        public const float IdleGrace = 15f;
        /// <summary>Seconds at the end of the round in which every hit counts double.</summary>
        public const float SuddenDeath = 20f;
        const float IdleDrain = 1.5f;     // health per second while overheated
        const float IdleHit = 5f;         // the least damage dealt that counts as having hit someone
        const float WreckBonus = 25f;     // points for wrecking a car
        const float WreckRepair = 15f;    // health back for wrecking a car
        const string HotTag = " · ISINIYOR";
        // ModeValue carries both: health plus points times this (health never reaches it).
        const int PointsUnit = 1000;

        static readonly Color Dirt = new(0.36f, 0.27f, 0.18f);
        static readonly Color Concrete = new(0.55f, 0.55f, 0.55f);
        static readonly Color Tyre = new(0.1f, 0.1f, 0.11f);

        Transform root;
        readonly List<Material> paint = new();

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float> hp = new();
        readonly Dictionary<(NetworkPlayer, NetworkPlayer), float> lastCrash = new();
        // Host: points this round (damage dealt and wreck bonuses), when each car last dealt a real hit, and what its
        // badge last showed.
        readonly Dictionary<NetworkPlayer, float> points = new();
        readonly Dictionary<NetworkPlayer, float> lastDealt = new();
        readonly Dictionary<NetworkPlayer, (int value, bool hot)> shown = new();
        int starting;
        bool playing;
        string verdict;
        // Host, in team derby: this round's Kırmızı and everyone who started (null: everyone for themselves).
        HashSet<NetworkPlayer> red;
        readonly List<NetworkPlayer> everyone = new();
        static readonly Color32 RedPaint = new(230, 60, 50, 255);
        static readonly Color32 BluePaint = new(40, 120, 240, 255);

        bool TeamPlay => red != null;
        bool IsRed(NetworkPlayer p) => red != null && red.Contains(p);
        int RedAlive => alive.Count(IsRed);
        int BlueAlive => alive.Count - RedAlive;
        bool Opponents(NetworkPlayer a, NetworkPlayer b) => a != b && (!TeamPlay || IsRed(a) != IsRed(b));
        int TeamPoints(bool redTeam) => everyone.Where(p => p && IsRed(p) == redTeam).Sum(Points);
        public override bool PlaysInTeams => TeamPlay;

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, dealt) in points)
                if (p) yield return ("Hurdacı", "hasar puanı", p, dealt);
        }

        bool Overheated(NetworkPlayer p) => playing && Time.time - lastDealt.GetValueOrDefault(p, Time.time) > IdleGrace;
        int Points(NetworkPlayer p) => Mathf.FloorToInt(points.GetValueOrDefault(p));

        public override string DisplayName => "DEMOLITION DERBY";
        public override string Instructions => GameManager.Instance && GameManager.Instance.Rules.DerbyTeams && !GameManager.Instance.IsFinalRound
            ? "Takım derby: rakip takımı hurdaya çevir, takım arkadaşına çarpmak can götürmez! Arabası çalışan son takım kazanır."
            : "Çarp, ez, hurdaya çevir! Son ayakta kalan kazanır; süre biterse en çok hasar veren. Çarpmayanın motoru ısınır.";
        public override bool IsRoundOver => TimeRemaining <= 0f
            || (TeamPlay ? RedAlive == 0 || BlueAlive == 0 : starting > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void PrepareRound()
        {
            var gm = GameManager.Instance;
            var players = NetworkPlayer.All;
            red = gm && gm.Rules.DerbyTeams && !gm.IsFinalRound && players.Count >= 2
                ? Teams.FirstTeam(players, gm.Rules.DerbyRedCount(players.Count)) : null;
        }

        public override string Status
        {
            get
            {
                if (!string.IsNullOrEmpty(verdict)) return verdict;
                string clock = TimeRemaining <= SuddenDeath && TimeRemaining > 0f ? $"ANİ ÖLÜM {Seconds(TimeRemaining)} sn" : $"{Seconds(TimeRemaining)} sn";
                if (TeamPlay) return $"KIRMIZI {RedAlive}  -  {BlueAlive} MAVİ   ·   {clock}";
                var leader = alive.Where(p => p && Points(p) > 0).OrderByDescending(Points).FirstOrDefault();
                string lead = leader ? $"   ·   Lider: {leader.DisplayName} {Points(leader)} P" : string.Empty;
                return $"Ayakta: {alive.Count}{lead}   ·   {clock}";
            }
        }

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
                // Over the wall, unseen, up to the lid: a car thrown high stays in the bowl.
                Invisible("DerbyWallAbove", mid + Vector3.up * (WallTop + (CageHeight - WallTop) * 0.5f),
                    new Vector3(1.2f, CageHeight - WallTop, length), turn);
                if (i % 2 == 0)
                    ArenaKit.Cylinder(root, "TyreWall", OnOval((a0 + a1) * 0.5f, 0.995f) + Vector3.up * 0.6f, 1.4f, 1.2f, Tyre, collider: true, art: "DerbyTires");
            }

            // The lid: an unseen slab over the whole bowl, thick enough that nothing tunnels through it.
            Invisible("DerbyLid", center + Vector3.up * (CageHeight + 1f), new Vector3(radius.x * 2f + 8f, 2f, radius.y * 2f + 8f), Quaternion.identity);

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

        // The bowl is a cage nobody sees: the wall's own 2.2 m, then colliders only up to 16 m and a lid over it all. A
        // hard hit used to throw cars over the wall or into the sky - out of the bowl, a wreck.
        const float WallTop = 2.2f, CageHeight = 16f;

        // A collider with nothing to see.
        void Invisible(string name, Vector3 middle, Vector3 size, Quaternion turn)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(middle, turn);
            go.AddComponent<BoxCollider>().size = size;
            go.AddComponent<Cameras.CameraPassThrough>(); // the camera looks over the wall as before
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
            points.Clear();
            lastDealt.Clear();
            shown.Clear();
            verdict = null;
            playing = false;
            starting = alive.Count;
            everyone.Clear();
            everyone.AddRange(alive);
            foreach (var p in alive)
            {
                hp[p] = health;
                if (TeamPlay) p.SetTeamColor(IsRed(p) ? RedPaint : BluePaint);
                Show(p);
            }
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            foreach (var p in alive) lastDealt[p] = Time.time;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (!victim || !by || !alive.Contains(victim) || !hp.ContainsKey(victim)) return;
            if (!Opponents(victim, by)) return; // a team-mate's bump does no harm
            var key = (victim, by);
            if (lastCrash.TryGetValue(key, out float at) && Time.time - at < SameCrash) return;
            lastCrash[key] = Time.time;
            float damage = Mathf.Max(0f, byInto - FreeSpeed) * damagePerSpeed + Mathf.Max(0f, victimInto - FreeSpeed) * damagePerSpeed * ownShare;
            if (damage < 1f) return;
            // Sudden death: twice the damage, and twice the most one hit may take.
            bool doubled = TimeRemaining <= SuddenDeath;
            float taken = Mathf.Min(hp[victim], Mathf.Min(damage, maxHit) * (doubled ? 2f : 1f));
            hp[victim] -= taken;
            // The one who did it gets the credit: the damage as points, a real hit cools its engine, a wreck pays more.
            bool credited = by != victim && alive.Contains(by) && hp.ContainsKey(by);
            if (credited)
            {
                points[by] = points.GetValueOrDefault(by) + taken;
                if (taken >= IdleHit) lastDealt[by] = Time.time;
            }
            if (hp[victim] <= 0f)
            {
                Wreck(victim);
                if (credited)
                {
                    points[by] += WreckBonus;
                    hp[by] = Mathf.Min(health, hp[by] + WreckRepair);
                }
            }
            else Show(victim);
            if (credited) Show(by);
            if (by && damage >= 10f) by.PlayHitEverywhere(by.transform.position + Vector3.up, 2f);
        }

        // Health and points to every machine (the HUD value), health over the car (and whether it is overheating).
        void Show(NetworkPlayer p)
        {
            int value = Mathf.CeilToInt(hp.GetValueOrDefault(p));
            bool hot = Overheated(p);
            p.SetModeValue(Mathf.Clamp(value, 0, PointsUnit - 1) + Points(p) * PointsUnit);
            if (shown.TryGetValue(p, out var last) && last.value == value && last.hot == hot) return;
            shown[p] = (value, hot);
            p.SetBadge(hot ? $"CAN {value}{HotTag}" : $"CAN {value}");
        }

        void Wreck(NetworkPlayer p)
        {
            alive.Remove(p);
            p.SetModeValue(Points(p) * PointsUnit);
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
            {
                if (Fell(p, center.y - 10f))
                {
                    Wreck(p);
                    continue;
                }
                // Overheated: a little health lost every second, down to 1 (it never wrecks a car on its own).
                if (Overheated(p) && hp.TryGetValue(p, out float left) && left > 1f) hp[p] = Mathf.Max(1f, left - IdleDrain * deltaTime);
                Show(p);
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            // Flipped over or wedged: back on its wheels a few metres in from where it is (out of the corner it was
            // stuck in, still inside the wall), at a price.
            if (!playing || !alive.Contains(player)) return;
            hp[player] = Mathf.Max(1f, hp[player] - 10f);
            Show(player);
            Vector3 local = player.transform.position - center;
            local.y = 0f;
            if (local.sqrMagnitude > 9f) local -= local.normalized * 3f;
            local.x = Mathf.Clamp(local.x, -radius.x * 0.85f, radius.x * 0.85f);
            local.z = Mathf.Clamp(local.z, -radius.y * 0.85f, radius.y * 0.85f);
            player.Teleport(center + local + Vector3.up * 0.8f, ArenaKit.Flat(player.transform.forward));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            hp.Remove(player);
            points.Remove(player);
            lastDealt.Remove(player);
            shown.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            var standing = alive.Where(p => p).ToList();
            if (TeamPlay)
            {
                // The team with more cars running (the only one left, or the stronger at the whistle), every player of
                // it; as many each: the team that dealt more; that too level is a draw.
                int redLeft = RedAlive, blueLeft = BlueAlive;
                bool? redWins = redLeft > blueLeft ? true : blueLeft > redLeft ? false : null;
                if (redWins == null && redLeft > 0)
                {
                    int redPoints = TeamPoints(true), bluePoints = TeamPoints(false);
                    redWins = redPoints > bluePoints ? true : bluePoints > redPoints ? false : null;
                    verdict = redWins == null ? "Süre doldu: eşit ayakta, eşit hasar" : "Süre doldu: eşit ayakta, çok hasar veren takım kazandı";
                }
                var teamWinners = redWins == null ? new List<NetworkPlayer>()
                    : everyone.Where(p => p && IsRed(p) == redWins.Value).ToList();
                foreach (var p in everyone.Where(p => p))
                {
                    p.SetBadge(string.Empty);
                    p.SetTeamColor();
                }
                red = null;
                return teamWinners;
            }
            // The last one running; at the whistle, of those still running, the most points, then the most health.
            var winners = standing;
            if (standing.Count > 1)
            {
                int most = standing.Max(Points);
                winners = standing.Where(p => Points(p) == most).ToList();
                float best = winners.Max(p => hp.GetValueOrDefault(p));
                winners = winners.Where(p => hp.GetValueOrDefault(p) >= best - 0.5f).ToList();
                verdict = most > 0 ? $"Süre doldu: en çok hasar veren kazandı ({most} P)" : "Süre doldu: en sağlam araba kazandı";
            }
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p)) p.SetBadge(string.Empty);
            return winners;
        }

        // Bots: ram the nearest car, boost in the last stretch; a wounded one picks on the weakest instead, and any of
        // them goes for a car close by that one good hit would wreck (the wreck's bonus and repair).
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || !alive.Contains(bot)) return BotGoal.None;
            float mine = hp.GetValueOrDefault(bot);
            Vector3 position = bot.transform.position;
            // Wounded with a car coming at it: out of the way, toward open ground.
            var hunter = NearestOpponent(bot, p => alive.Contains(p) && Opponents(bot, p));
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
                ? alive.Where(p => Opponents(bot, p)).OrderBy(p => hp.GetValueOrDefault(p)).FirstOrDefault()
                : hunter;
            var finish = alive.Where(p => p && Opponents(bot, p) && p.IsInWorld && hp.GetValueOrDefault(p) <= 25f
                                          && Vector3.Distance(p.transform.position, position) < 28f)
                .OrderBy(p => hp.GetValueOrDefault(p)).FirstOrDefault();
            if (finish) target = finish;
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

        // ================= HUD (every machine, from replicated state) =================

        static int HealthOf(NetworkPlayer p) => p.ModeValue % PointsUnit;
        static int PointsOf(NetworkPlayer p) => p.ModeValue / PointsUnit;

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.IsInWorld ? $"Canın {HealthOf(player)}   ·   Puanın {PointsOf(player)}   ·   Burnunla vur, yan ve arkadan yeme   ·   Takıldıysan R (-10 can)"
                : $"Hurdaya döndün! Puanın {PointsOf(player)}. Diğerlerini izle.";

        // Overheating (for the car's own driver), and sudden death: announced for its first seconds, then a small line.
        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || !local) return (string.Empty, string.Empty);
            if (local.IsInWorld && local.Badge.EndsWith(HotTag)) return ("MOTOR ISINIYOR!", "Birine çarp, yoksa can erir");
            float left = gm.RoundTimeRemaining;
            if (left <= 0f || left > SuddenDeath) return (string.Empty, string.Empty);
            return (left > SuddenDeath - 3f ? "ANİ ÖLÜM!" : string.Empty, "Her çarpma iki kat hasar");
        }
    }
}
