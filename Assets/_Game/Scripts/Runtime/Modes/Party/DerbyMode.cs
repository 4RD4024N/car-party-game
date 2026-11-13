using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Demolition derby: everyone in a walled dirt bowl, and no health bar - the damage is where the car was hit. Each
    /// car has four zones: the front (its engine), the rear, the left and the right side. A crash damages the zone of the
    /// car hit that faced the other car, by how hard the other car drove into it, and the car that hit a little at its
    /// own front (a nose is stronger than a door, so the sides take more); walls cost nothing. The damage drives: a
    /// smashed front has less power and a lower top speed, a smashed rear less power, a smashed side pulls the car
    /// toward it (<see cref="CarController.SetWear"/>). The engine wrecked (its zone full) or the whole body worn through
    /// (<see cref="BodyMax"/> over all four) and the car blows up and is out: ram with care, hit flanks and tails. The
    /// last car running scores; when the time is up, the standing car that dealt the most does.
    /// <para>
    /// Points are the damage a car deals, and a bonus (and some of its engine mended) for each car it wrecks. A car that
    /// deals nothing for <see cref="IdleGrace"/> seconds overheats: its engine wears, but never through, so hiding by
    /// the wall does not win; the last <see cref="SuddenDeath"/> seconds every hit does double damage. A hit landed
    /// with the nose (the attacker's front zone toward the victim) pays <see cref="NoseBonus"/> times the points - the
    /// damage is the same, the risk to the engine is the reward.
    /// </para>
    /// <para>
    /// From <see cref="KitAt"/> seconds in, and every <see cref="KitEvery"/> after, a repair kit drops near the middle
    /// of the bowl for <see cref="KitLife"/> seconds: the first car to reach it mends every zone by <see cref="KitHeal"/>.
    /// The kit is replicated as the party net's phase (<see cref="PartyModeNet.SetPhase"/>: <see cref="KitPhase"/>
    /// while one is up, its spot in <see cref="PartyModeNet.Pick"/>), and every machine draws it from that.
    /// </para>
    /// <para>
    /// The damage is the host's: by zone on every car (<see cref="NetworkPlayer.SetWear"/>), what of the car still holds
    /// over it (its badge) and in the HUD (<see cref="NetworkPlayer.ModeValue"/>).
    /// Each crash comes in from the machine of every car in it (<see cref="NetworkPlayer.CarsCollided"/>): each report
    /// is only that car's own damage.
    /// </para>
    /// <para>
    /// With the host's team derby (<see cref="MatchRules.DerbyTeams"/>) it is Kırmızı against Mavi: a team-mate's hit
    /// does no harm, and the team with a car still running when the other has none wins (at the whistle the team with
    /// more cars running, then more points).
    /// </para>
    /// </summary>
    public partial class DerbyMode : GameMode
    {
        [Header("Arena")]
        [SerializeField] Vector3 center = new(-1200f, 300f, 1200f);
        [Tooltip("Half the bowl's length and width (an oval).")]
        [SerializeField] Vector2 radius = new(50f, 34f);

        [Header("Rules")]
        [Tooltip("Damage (to a zone, of 100) per m/s the other car drove into this one, over the first few.")]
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
        const float IdleDrain = 1.5f;     // engine damage per second while overheated
        const float IdleHit = 5f;         // the least damage dealt that counts as having hit someone
        const float WreckBonus = 25f;     // points for wrecking a car
        const float WreckRepair = 15f;    // engine damage mended for wrecking a car
        const string HotTag = " · ISINIYOR";
        // ModeValue carries both: what of the car holds (0 .. 100) plus points times this.
        const int PointsUnit = 1000;
        // Added to the held part of ModeValue while the car's last hit was a nose hit (the flash on its own screen).
        const int NoseFlag = 500;

        /// <summary>Points a hit landed with the nose (the attacker's front zone) is worth, times the damage.</summary>
        public const float NoseBonus = 1.5f;
        const float NoseFlash = 1.2f;     // s the nose hit is shown to the driver

        /// <summary>Seconds into the round the first repair kit drops, and between the ones after it.</summary>
        public const float KitAt = 60f, KitEvery = 45f;
        /// <summary>Seconds a repair kit lies there for the taking.</summary>
        public const float KitLife = 15f;
        /// <summary>Damage mended on every zone of the car that takes a kit.</summary>
        public const float KitHeal = 45f;
        /// <summary><see cref="PartyModeNet.Phase"/> while a kit is up (0: none).</summary>
        public const int KitPhase = 1;
        const float KitReach = 2.5f;      // m from the kit a car's body takes it
        const float KitHover = 1.2f;      // m over the floor the kit floats
        const float BotWantsKit = 60f;    // a bot holding less than this goes for the kit
        // Where a kit may drop, from the bowl's middle: within 8 m, clear of the tyre stacks and the wrecks.
        static readonly Vector2[] KitSpots =
        {
            new(0f, 0f), new(6f, 4f), new(-5f, 3f), new(6f, -4f), new(-6f, -4f), new(0f, 7f), new(0f, -7f), new(8f, 0f), new(-8f, 0f),
        };
        static readonly Color KitWhite = new(0.95f, 0.95f, 0.95f);
        static readonly Color KitRed = new(0.95f, 0.12f, 0.1f);

        // The zones of a car, and how much each is worth: a full zone (ZoneMax) is wrecked; the front is the engine.
        const int Front = 0, Rear = 1, Left = 2, Right = 3;
        const float ZoneMax = 100f;
        /// <summary>All four zones together worn this far wrecks a car too, however its engine is.</summary>
        public const float BodyMax = 260f;
        // How hard a hit lands on each zone: the nose has its crumple zone, a door is thin.
        static readonly float[] ZoneWeakness = { 0.85f, 1f, 1.2f, 1.2f };

        static readonly Color Dirt = new(0.36f, 0.27f, 0.18f);
        static readonly Color Concrete = new(0.55f, 0.55f, 0.55f);
        static readonly Color Tyre = new(0.1f, 0.1f, 0.11f);

        Transform root;
        readonly List<Material> paint = new();

        readonly List<NetworkPlayer> alive = new();
        // Host: each car's damage by zone (Front, Rear, Left, Right; 0 .. ZoneMax).
        readonly Dictionary<NetworkPlayer, float[]> zones = new();
        readonly Dictionary<(NetworkPlayer, NetworkPlayer), float> lastCrash = new();
        // Host: points this round (damage dealt and wreck bonuses), when each car last dealt a real hit, and what its
        // badge last showed.
        readonly Dictionary<NetworkPlayer, float> points = new();
        readonly Dictionary<NetworkPlayer, float> lastDealt = new();
        readonly Dictionary<NetworkPlayer, (int value, bool hot)> shown = new();
        // Host: until when each car's last hit shows as a nose hit.
        readonly Dictionary<NetworkPlayer, float> noseUntil = new();
        // Host: the kit up now (its spot, -1 none), when it goes, and how far into the round the next one drops.
        int kitSpot = -1;
        float kitUntil, nextKitAt;
        // Every machine: the kit drawn (from the replicated phase), and the spot it is drawn at.
        Transform kit;
        int kitShown = -1;
        Material kitGlow;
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

        /// <summary>
        /// Host: what of the car still holds, 100 .. 0 (wrecked): the engine's zone or the whole body, whichever is
        /// worse off. A car with no damage record (not in the round) holds nothing.
        /// </summary>
        float Integrity(NetworkPlayer p)
        {
            if (!p || !zones.TryGetValue(p, out var z)) return 0f;
            float body = (z[Front] + z[Rear] + z[Left] + z[Right]) / BodyMax * ZoneMax;
            return Mathf.Clamp(ZoneMax - Mathf.Max(z[Front], body), 0f, ZoneMax);
        }

        /// <summary>
        /// The zone of <paramref name="car"/> facing <paramref name="toward"/> (world): the front or the rear when it
        /// lies more along the car than across it (measured against the body's own length and width), else a side.
        /// </summary>
        static int ZoneFacing(NetworkPlayer car, Vector3 toward)
        {
            Bounds body = car.Car ? car.Car.BodyBounds : new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.2f, 4.4f));
            Vector3 local = car.transform.InverseTransformPoint(toward) - body.center;
            float along = local.z / Mathf.Max(0.5f, body.extents.z), across = local.x / Mathf.Max(0.5f, body.extents.x);
            if (Mathf.Abs(along) >= Mathf.Abs(across)) return along >= 0f ? Front : Rear;
            return across >= 0f ? Right : Left;
        }

        /// <summary>Host: <paramref name="amount"/> of damage on a zone of the car (capped at the zone's full); what it took.</summary>
        float Damage(NetworkPlayer p, int zone, float amount)
        {
            if (!zones.TryGetValue(p, out var z) || amount <= 0f) return 0f;
            float taken = Mathf.Min(amount, ZoneMax - z[zone]);
            z[zone] += taken;
            return taken;
        }
        int Points(NetworkPlayer p) => Mathf.FloorToInt(points.GetValueOrDefault(p));

        public override string DisplayName => "DEMOLITION DERBY";
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override string Instructions => ArenaName + ": " + (GameManager.Instance && GameManager.Instance.Rules.DerbyTeams && !GameManager.Instance.IsFinalRound
            ? "Takım derby: rakip takımı hurdaya çevir, takım arkadaşına çarpmak hasar vermez! Motorunu koru, yandan ve arkadan vur. Arabası çalışan son takım kazanır."
            : "Çarp, ez, hurdaya çevir! Hasar vurulan yere gelir: önden yiyen motor gücünü kaybeder, yandan yiyen o tarafa çeker. Motoru giden elenir. Son ayakta kalan kazanır.");
        public override bool IsRoundOver => TimeRemaining <= 0f
            || (TeamPlay ? RedAlive == 0 || BlueAlive == 0 : starting > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override void PrepareRound()
        {
            var gm = GameManager.Instance;
            var players = NetworkPlayer.All;
            red = gm && gm.Rules.DerbyTeams && !gm.IsFinalRound && players.Count >= 2
                ? Teams.FirstTeam(players, gm.Rules.DerbyRedCount(players.Count)) : null;
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            foreach (var m in paint) if (m) Destroy(m);
            paint.Clear();
            if (kitGlow) Destroy(kitGlow);
            kitGlow = null;
            kit = null; // under the root
            kitShown = -1;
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
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(radius.x * 2f + 30f, 1f, radius.y * 2f + 30f), ThemeFloorColor, art: ThemeArt("Floor"));

            // The wall: concrete blocks round the oval, a ring of tyres inside it.
            const int segments = 44;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = OnOval(a0, 1.04f), p1 = OnOval(a1, 1.04f);
                Vector3 mid = (p0 + p1) * 0.5f;
                float length = Vector3.Distance(p0, p1) + 0.4f;
                var turn = Quaternion.LookRotation(p1 - p0);
                ArenaKit.Box(root, "DerbyWall", mid + Vector3.up * 1.1f, new Vector3(1.2f, 2.2f, length), ThemeWallColor, turn, art: ThemeArt("Barrier"));
                // Over the wall, unseen, up to the lid: a car thrown high stays in the bowl.
                Invisible("DerbyWallAbove", mid + Vector3.up * (WallTop + (CageHeight - WallTop) * 0.5f),
                    new Vector3(1.2f, CageHeight - WallTop, length), turn);
                if (i % 2 == 0)
                    ArenaKit.Cylinder(root, "TyreWall", OnOval((a0 + a1) * 0.5f, 0.995f) + Vector3.up * 0.6f, 1.4f, 1.2f, ThemeTyreColor, collider: true, art: ThemeArt("Tires"));
            }

            // The lid: an unseen slab over the whole bowl, thick enough that nothing tunnels through it.
            Invisible("DerbyLid", center + Vector3.up * (CageHeight + 1f), new Vector3(radius.x * 2f + 8f, 2f, radius.y * 2f + 8f), Quaternion.identity);

            // In the bowl: a few tyre stacks and two wrecks to ram each other round.
            foreach (var (x, z) in new[] { (-22f, 0f), (22f, 0f), (0f, -14f), (0f, 14f) })
                ArenaKit.Cylinder(root, "TyreStack", center + new Vector3(x, 0.9f, z), 2.4f, 1.8f, ThemeTyreColor, collider: true, art: ThemeArt("Tires"));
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
                    // Real smoke and flames where there is the effects library; else the modelled column.
                    if (!CarParty.Fx.FxEmitters.SmokeColumn(root, wreck.position + Vector3.up * 1.2f))
                    {
                        var smoke = ArenaKit.Box(root, "WreckSmoke", wreck.position + Vector3.up * 3.5f, new Vector3(2f, 5f, 2f), Tyre, collider: false);
                        if (!ArenaKit.Dress(smoke, "DerbySmoke")) Destroy(smoke);
                    }
                }

            // Outside: stands on the long sides, floodlights at the four corners (looks only).
            foreach (float side in new[] { -1f, 1f })
                for (int k = -1; k <= 1; k++)
                    ArenaKit.Box(root, "Stand", center + new Vector3(k * 30f, 4f, side * (radius.y + 12f)), new Vector3(28f, 8f, 10f), Concrete,
                        Quaternion.LookRotation(new Vector3(0f, 0f, -side)), collider: false, art: ThemeArt("Stand"));
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    ArenaKit.Box(root, "Floodlight", center + new Vector3(sx * (radius.x + 6f), 9f, sz * (radius.y + 6f)), new Vector3(3f, 18f, 3f), Concrete,
                        Quaternion.LookRotation(new Vector3(-sx, 0f, -sz)), collider: false, art: ThemeArt("Light"));
            for (int i = 0; i < 8; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                ArenaKit.Box(root, "Flag", OnOval(a, 1.12f) + Vector3.up * 2.5f, new Vector3(0.8f, 5f, 0.2f), new Color(0.9f, 0.2f, 0.15f), collider: false, art: ThemeArt("Flag"));
            }
            ThemeScenery();
        }

        // ================= The repair kit (every machine, from the replicated phase) =================

        Vector3 KitPosition(int spot)
        {
            var s = KitSpots[Mathf.Clamp(spot, 0, KitSpots.Length - 1)];
            return center + new Vector3(s.x, DerbySkateKitFloor, s.y);
        }

        void Update()
        {
            if (!root) return;
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            bool up = net && gm && gm.IsSpawned && gm.Mode == this && gm.State == GameState.Playing
                      && net.Phase == KitPhase && net.PhaseRemaining > 0f;
            int spot = up ? Mathf.Clamp(net.Pick, 0, KitSpots.Length - 1) : -1;
            if (spot != kitShown)
            {
                if (kit) Destroy(kit.gameObject);
                kit = spot >= 0 ? BuildKit(spot) : null;
                kitShown = spot;
            }
            if (!kit) return;
            // Bobbing and spinning, so it is seen from across the bowl.
            float t = Time.time;
            kit.SetPositionAndRotation(KitPosition(spot) + Vector3.up * (KitHover + Mathf.Sin(t * 3f) * 0.25f), Quaternion.Euler(0f, t * 90f, 0f));
        }

        // A bright box with a red cross on its top and sides, a beam of light over it; nothing of it collides.
        Transform BuildKit(int spot)
        {
            var box = new GameObject("RepairKit").transform;
            box.SetParent(root, false);
            Vector3 at = KitPosition(spot) + Vector3.up * KitHover;
            box.position = at;
            ArenaKit.Box(box, "KitBox", at, new Vector3(1.6f, 1f, 1.6f), KitWhite, collider: false);
            ArenaKit.Box(box, "KitCross", at + Vector3.up * 0.51f, new Vector3(1.1f, 0.06f, 0.3f), KitRed, collider: false);
            ArenaKit.Box(box, "KitCross", at + Vector3.up * 0.51f, new Vector3(0.3f, 0.06f, 1.1f), KitRed, collider: false);
            ArenaKit.Box(box, "KitCross", at, new Vector3(1.66f, 0.3f, 0.3f), KitRed, collider: false);
            ArenaKit.Box(box, "KitCross", at, new Vector3(0.3f, 0.3f, 1.66f), KitRed, collider: false);
            if (!kitGlow) kitGlow = ArenaKit.Glow(new Color(0.4f, 1f, 0.5f, 0.35f), 3f);
            var beam = ArenaKit.Cylinder(box, "KitBeam", at + Vector3.up * 6f, 0.8f, 12f, KitWhite);
            var look = beam.GetComponent<Renderer>();
            look.sharedMaterial = kitGlow;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return box;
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
            if (Arena == FarmArena) return FarmEightSpawn(slot);
            if (IsDerbySkate) return DerbySkateSpawn(slot);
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
            zones.Clear();
            lastCrash.Clear();
            points.Clear();
            lastDealt.Clear();
            shown.Clear();
            noseUntil.Clear();
            verdict = null;
            playing = false;
            kitSpot = -1;
            nextKitAt = KitAt;
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(0, 0f); // whatever the mode before left in it
            starting = alive.Count;
            everyone.Clear();
            everyone.AddRange(alive);
            foreach (var p in alive)
            {
                zones[p] = new float[4];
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
            if (!victim || !by || !alive.Contains(victim) || !zones.ContainsKey(victim)) return;
            if (!Opponents(victim, by)) return; // a team-mate's bump does no harm
            var key = (victim, by);
            if (lastCrash.TryGetValue(key, out float at) && Time.time - at < SameCrash) return;
            lastCrash[key] = Time.time;
            float damage = Mathf.Max(0f, byInto - FreeSpeed) * damagePerSpeed + Mathf.Max(0f, victimInto - FreeSpeed) * damagePerSpeed * ownShare;
            if (damage < 1f) return;
            // Sudden death: twice the damage, and twice the most one hit may take. It lands on the zone facing the other
            // car - its body's nearest point to this one: a head-on hit is two engines, a T-bone a door.
            bool doubled = TimeRemaining <= SuddenDeath;
            Vector3 from = by.Car ? by.Car.ClosestBodyPoint(victim.transform.position) : by.transform.position;
            int zone = ZoneFacing(victim, from);
            float taken = Damage(victim, zone, Mathf.Min(damage, maxHit) * (doubled ? 2f : 1f) * ZoneWeakness[zone]);
            // The one who did it gets the credit: the damage as points (more for a hit with the nose - its own engine
            // in the way), a real hit cools its engine, a wreck pays more.
            bool credited = by != victim && alive.Contains(by) && zones.ContainsKey(by);
            if (credited)
            {
                Vector3 toward = victim.Car ? victim.Car.ClosestBodyPoint(by.transform.position) : victim.transform.position;
                bool nose = ZoneFacing(by, toward) == Front;
                points[by] = points.GetValueOrDefault(by) + taken * (nose ? NoseBonus : 1f);
                if (taken >= IdleHit) lastDealt[by] = Time.time;
                if (nose && taken >= IdleHit) noseUntil[by] = Time.time + NoseFlash;
            }
            if (Integrity(victim) <= 0f)
            {
                Wreck(victim);
                if (credited)
                {
                    points[by] += WreckBonus;
                    zones[by][Front] = Mathf.Max(0f, zones[by][Front] - WreckRepair);
                }
            }
            else Show(victim);
            if (credited) Show(by);
            if (by && damage >= 10f) by.PlayHitEverywhere(by.transform.position + Vector3.up, 2f);
        }

        // The damage to every machine: by zone on the car (it drives the worse for it), what of it still holds and the
        // points (the HUD value), what holds over the car (and whether it is overheating).
        void Show(NetworkPlayer p)
        {
            if (zones.TryGetValue(p, out var z))
                p.SetWear(z[Front] / ZoneMax, z[Rear] / ZoneMax, z[Left] / ZoneMax, z[Right] / ZoneMax);
            int value = Mathf.CeilToInt(Integrity(p));
            bool hot = Overheated(p);
            int held = Mathf.Clamp(value, 0, NoseFlag - 1) + (Time.time < noseUntil.GetValueOrDefault(p) ? NoseFlag : 0);
            p.SetModeValue(held + Points(p) * PointsUnit);
            if (shown.TryGetValue(p, out var last) && last.value == value && last.hot == hot) return;
            shown[p] = (value, hot);
            p.SetBadge(hot ? $"SAĞLAM %{value}{HotTag}" : $"SAĞLAM %{value}");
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
                // Overheated: the engine wears a little every second, never through (it never wrecks a car on its own).
                if (Overheated(p) && Integrity(p) > 2f) Damage(p, Front, IdleDrain * deltaTime);
                Show(p);
            }
            TickKit();
        }

        // ================= The repair kit (host) =================

        float Elapsed => roundTimeLimit - TimeRemaining;

        void TickKit()
        {
            if (kitSpot >= 0)
            {
                // The first car whose body reaches it takes it (the nearest, were two to reach it in one frame).
                Vector3 at = KitPosition(kitSpot);
                var taker = alive.Where(p => p && p.IsInWorld && p.Car && p.Car.BodyDistance(at) <= KitReach)
                    .OrderBy(p => p.Car.BodyDistance(at)).FirstOrDefault();
                if (taker) TakeKit(taker);
                else if (Time.time >= kitUntil) RemoveKit();
                return;
            }
            // The next kit when its time comes - not in the dying seconds, where nobody could reach it.
            if (Elapsed >= nextKitAt && TimeRemaining > KitLife) DropKit();
        }

        void DropKit()
        {
            kitSpot = Random.Range(0, KitSpots.Length);
            kitUntil = Time.time + KitLife;
            nextKitAt += KitEvery;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(KitPhase, KitLife, kitSpot);
            Debug.Log($"[CarParty] Derby: repair kit at spot {kitSpot}, {Seconds(TimeRemaining)} s left");
        }

        void TakeKit(NetworkPlayer p)
        {
            if (zones.TryGetValue(p, out var z))
                for (int i = 0; i < z.Length; i++) z[i] = Mathf.Max(0f, z[i] - KitHeal);
            Show(p);
            var net = PartyModeNet.Instance;
            if (net) net.Splash(PartyModeNet.SplashPaint, KitPosition(kitSpot) + Vector3.up * 0.5f, 5f, p.Slot);
            Debug.Log($"[CarParty] Derby: {p.DisplayName} took the repair kit, holds {Mathf.CeilToInt(Integrity(p))}%");
            RemoveKit();
        }

        void RemoveKit()
        {
            kitSpot = -1;
            var net = PartyModeNet.Instance;
            if (net) net.SetPhase(0, 0f);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            // Flipped over or wedged: back on its wheels a few metres in from where it is (out of the corner it was
            // stuck in, still inside the wall), at a price.
            if (!playing || !alive.Contains(player)) return;
            if (Integrity(player) > 11f) Damage(player, Front, 10f);
            Show(player);
            if (Arena == FarmArena)
            {
                player.Teleport(FarmEightUnstuck(player.transform.position), ArenaKit.Flat(player.transform.forward));
                return;
            }
            if (IsDerbySkate)
            {
                player.Teleport(DerbySkateRespawnPoint(player.transform.position), ArenaKit.Flat(player.transform.forward));
                return;
            }
            Vector3 local = player.transform.position - center;
            local.y = 0f;
            if (local.sqrMagnitude > 9f) local -= local.normalized * 3f;
            local.x = Mathf.Clamp(local.x, -radius.x * 0.85f, radius.x * 0.85f);
            local.z = Mathf.Clamp(local.z, -radius.y * 0.85f, radius.y * 0.85f);
            Vector3 spot = center + local + Vector3.up * 0.8f;
            if (Arena == ColosseumArena) spot = ColosseumClearSpot(spot);
            player.Teleport(spot, ArenaKit.Flat(player.transform.forward));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            zones.Remove(player);
            points.Remove(player);
            lastDealt.Remove(player);
            shown.Remove(player);
            noseUntil.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            RemoveKit();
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
            // The last one running; at the whistle, of those still running, the most points, then the soundest.
            var winners = standing;
            if (standing.Count > 1)
            {
                int most = standing.Max(Points);
                winners = standing.Where(p => Points(p) == most).ToList();
                float best = winners.Max(Integrity);
                winners = winners.Where(p => Integrity(p) >= best - 0.5f).ToList();
                verdict = most > 0 ? $"Süre doldu: en çok hasar veren kazandı ({most} P)" : "Süre doldu: en sağlam araba kazandı";
            }
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p)) p.SetBadge(string.Empty);
            return winners;
        }

        // The figure-8's road for the bots; the other arenas are open ground (the mode's bot grid).
        public override BotNavGraph Navigation => Arena == FarmArena ? FarmEightNavigation : null;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = DerbyHuntGoal(bot);
            if (Arena == FarmArena) return FarmEightGoal(goal);
            if (Arena == ColosseumArena) return ColosseumBotGoal(bot, goal);
            return goal;
        }

        // Bots: ram the nearest car, boost in the last stretch; a wounded one picks on the weakest instead, and any of
        // them goes for a car close by that one good hit would wreck (the wreck's bonus and repair).
        BotGoal DerbyHuntGoal(NetworkPlayer bot)
        {
            if (!playing || !alive.Contains(bot)) return BotGoal.None;
            float mine = Integrity(bot);
            Vector3 position = bot.transform.position;
            // A kit up and the bot worn: the kit before any hunting.
            if (kitSpot >= 0 && mine < BotWantsKit) return BotGoal.DriveTo(KitPosition(kitSpot), 24f, boost: true);
            // Wounded with a car coming at it: out of the way, toward open ground - unless hiding would overheat it
            // (nothing dealt for a while) or it is the sudden death, when every hit counts double: then it fights.
            var hunter = NearestOpponent(bot, p => alive.Contains(p) && Opponents(bot, p));
            bool suddenDeath = TimeRemaining > 0f && TimeRemaining <= SuddenDeath;
            bool mustFight = suddenDeath || Time.time - lastDealt.GetValueOrDefault(bot, Time.time) > 10f;
            if (mine < 30f && hunter && !mustFight)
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
            // Wounded: the weakest worth the drive (a weak one far off is not worth crossing the bowl for).
            var target = mine < 35f
                ? alive.Where(p => Opponents(bot, p)).OrderBy(p => Vector3.Distance(p.transform.position, position) - (100f - Integrity(p)) * 0.4f).FirstOrDefault()
                : hunter;
            var finish = alive.Where(p => p && Opponents(bot, p) && p.IsInWorld && Integrity(p) <= 40f
                                          && Vector3.Distance(p.transform.position, position) < 40f)
                .OrderBy(Integrity).FirstOrDefault();
            if (finish) target = finish;
            if (!target) return BotGoal.DriveTo(center, 8f);
            Vector3 meet = Intercept(bot, target, 1.2f);
            float d = Vector3.Distance(meet, position);
            Vector3 toUs = position - target.transform.position;
            toUs.y = 0f;
            // Its engine hurt (a head-on hit would cost the most there): never nose to nose. A car coming at it head on is
            // let past to the side; any target is taken from the side or behind, never from in front of it.
            float engine = zones.TryGetValue(bot, out var own) ? own[Front] : 0f;
            bool guardEngine = engine >= 40f;
            if (guardEngine && target.Car && toUs.magnitude < 20f && Vector3.Dot(target.transform.forward, toUs.normalized) > 0.7f
                && Vector3.Dot(target.Car.Velocity, toUs.normalized) > 4f)
            {
                Vector3 aside = Vector3.Cross(Vector3.up, toUs.normalized) * (Vector3.Dot(bot.transform.right, Vector3.Cross(Vector3.up, toUs)) >= 0f ? 1f : -1f);
                Vector3 dodge = position + aside * 12f;
                Vector3 inside = dodge - center;
                dodge = center + new Vector3(Mathf.Clamp(inside.x, -radius.x * 0.75f, radius.x * 0.75f), 0f, Mathf.Clamp(inside.z, -radius.y * 0.75f, radius.y * 0.75f));
                return BotGoal.DriveTo(dodge, 22f, boost: true);
            }
            // A nose is stronger than a door: in front of it or behind it, swing round to its side first (the bold
            // ones go straight in, unless their own engine is hurt).
            if (d > 10f && (Aggression(bot) < 0.7f || guardEngine) && Mathf.Abs(Vector3.Dot(toUs.normalized, target.transform.forward)) > 0.75f)
            {
                Vector3 flank = target.transform.right * (Vector3.Dot(toUs, target.transform.right) >= 0f ? 1f : -1f);
                return BotGoal.DriveTo(meet + flank * 9f, 22f);
            }
            return BotGoal.DriveTo(meet, suddenDeath ? 30f : 26f, boost: d < 35f || suddenDeath);
        }

        // ================= HUD (every machine, from replicated state) =================

        static int HealthOf(NetworkPlayer p) => p.ModeValue % PointsUnit % NoseFlag;
        static bool NoseHitOf(NetworkPlayer p) => p.ModeValue % PointsUnit >= NoseFlag;
        static int PointsOf(NetworkPlayer p) => p.ModeValue / PointsUnit;

        // ================= The HUD as data (every machine, replicated state only; task M-05) =================
        // What of each car holds, its points and a nose hit just landed are its ModeValue (HealthOf, PointsOf,
        // NoseHitOf); overheating and a wreck are in its badge; the team is its paint; the kit is the party net's phase.
        // The damage dealt and taken pops up as numbers over the slots (HudEvents, Popup).

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudHealth = -1, hudPoints = -1;
        bool hudHot, hudKitUp, hudSudden;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        static bool Wrecked(NetworkPlayer p) => p && !p.IsInWorld && p.Badge == "HURDA";
        static bool Hot(NetworkPlayer p) => p && p.IsInWorld && p.Badge.EndsWith(HotTag);
        static int TeamOf(NetworkPlayer p) => !p ? -1 : p.TeamColorIs(RedPaint) ? 0 : p.TeamColorIs(BluePaint) ? 1 : -1;

        bool KitUp
        {
            get
            {
                var net = PartyModeNet.Instance;
                return net && net.Phase == KitPhase && net.PhaseRemaining > 0f;
            }
        }

        static bool InSuddenDeath
        {
            get
            {
                var gm = GameManager.Instance;
                return gm && gm.State == GameState.Playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= SuddenDeath;
            }
        }

        // The cars still running, soundest first.
        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld).OrderByDescending(HealthOf));
            return hudOrder;
        }

        // What changed since the last look, once: the local car's damage taken and dealt (popups), its engine
        // overheating, a car wrecked, the kit, sudden death.
        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            if (local && local.IsInWorld)
            {
                int health = HealthOf(local), pts = PointsOf(local);
                if (!quiet && hudHealth >= 0)
                {
                    if (health < hudHealth) HudEvents.Raise(HudEvent.Popup(new HudText("hud.derby.taken", hudHealth - health), HudTone.Loss));
                    else if (health > hudHealth + 1) HudEvents.Raise(HudEvent.Popup(new HudText("hud.derby.mended", health - hudHealth), HudTone.Gain));
                    if (pts > hudPoints && hudPoints >= 0) HudEvents.Raise(HudEvent.Popup(new HudText("hud.derby.dealt", pts - hudPoints), HudTone.Gain));
                }
                hudHealth = health;
                hudPoints = pts;
                bool hot = Hot(local);
                if (hot && !hudHot && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.derby.hot"), new HudText("hud.derby.hot.sub")));
                hudHot = hot;
            }
            else hudHealth = hudPoints = -1;

            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                if (!hud.Changed(p, Wrecked(p) ? 1 : 0, out int was) || quiet || was != 0) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Explosion, p));
                if (p == local)
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.derby.youwrecked"), new HudText("hud.derby.points", PointsOf(p))));
            }

            bool kit = KitUp;
            if (kit && !hudKitUp && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.derby.kit"), new HudText("hud.derby.kit.sub", KitHeal)));
            hudKitUp = kit;
            bool sudden = InSuddenDeath;
            if (sudden && !hudSudden && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.derby.sudden"), new HudText("hud.derby.sudden.sub")));
            hudSudden = sudden;
            hud.TrackLocal(local);
        }

        // The tower: a health bar per car, soundest first (level ones share the place); a wreck dimmed at the bottom.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            entry.Team = TeamOf(player);
            if (Wrecked(player))
            {
                entry.State = HudRankState.Out;
                entry.ValueKey = "hud.derby.wreck";
                entry.Badge = HudIcon.Skull;
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            var order = HudOrder();
            int index = order.IndexOf(player), health = HealthOf(player);
            while (index > 0 && HealthOf(order[index - 1]) == health) index--;
            entry.Rank = index + 1;
            entry.Kind = HudValueKind.Health;
            entry.Value = health;
            entry.Max = ZoneMax;
            if (Hot(player)) entry.Badge = HudIcon.Heat;
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.derby." + Arena;
            int red = 0, blue = 0, running = 0;
            bool teams = false;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                int team = TeamOf(p);
                teams |= team >= 0;
                if (!p.IsInWorld) continue;
                running++;
                if (team == 0) red++;
                else if (team == 1) blue++;
            }
            if (teams)
            {
                into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.team.left.red", Value = red, Team = 0 });
                into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.team.left.blue", Value = blue, Team = 1 });
            }
            else into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = running, Team = -1 });

            var gm = GameManager.Instance;
            if (InSuddenDeath) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.derby.sudden.chip", gm.RoundTimeRemaining));
            if (KitUp) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.derby.kit.chip", PartyModeNet.Instance.PhaseRemaining));
            var local = NetworkPlayer.Local;
            if (Hot(local)) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.derby.hot.chip"));
            if (local && local.IsInWorld && NoseHitOf(local)) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.derby.nose"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            if (!local.IsInWorld)
            {
                if (!Wrecked(local)) return;
                into.Main = new HudText("hud.derby.youwrecked");
                into.Sub = new HudText("hud.derby.points", PointsOf(local));
                return;
            }
            into.Main = new HudText("hud.derby.health", HealthOf(local));
            into.Sub = new HudText("hud.derby.points", PointsOf(local));
            // Flipped or wedged: the way out costs the engine a little (OnRespawnRequested).
            if (hud.StillFor > 3f) into.Hint = new HudText("hud.derby.unstuck");
        }

        // The repair kit, while it lies there.
        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || !local.IsInWorld || !KitUp) return;
            into.Add(new HudArrow
            {
                Icon = HudIcon.Repair,
                Position = KitPosition(Mathf.Clamp(PartyModeNet.Instance.Pick, 0, KitSpots.Length - 1)) + Vector3.up * KitHover,
                Team = -1,
                Primary = true,
                OnScreen = true,
            });
        }

        // The middle keeps only the colosseum's lifts (a moment of the arena's own); the rest come as events.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local || !local.IsInWorld || Arena != ColosseumArena) return default;
            string key = ColosseumLiftKey();
            return key == null ? default : (default, new HudText(key));
        }
    }
}
