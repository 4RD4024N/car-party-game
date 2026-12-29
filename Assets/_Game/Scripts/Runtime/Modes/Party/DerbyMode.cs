using CarParty.Localization;
using System.Collections.Generic;
using System.Linq;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Demolition derby: per-zone damage (front is the engine) kept on the host, each car reporting only its own.</summary>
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

        const float FreeSpeed = 2f;   // m/s
        const float SameCrash = 0.35f; // s, duplicate crash reports inside this are dropped

        public const float IdleGrace = 15f;
        public const float SuddenDeath = 20f;
        const float IdleDrain = 1.5f;     // per s while overheated
        const float IdleHit = 5f;         // least damage that counts as a hit
        const float WreckBonus = 25f;     // points
        const float WreckRepair = 15f;    // engine damage mended
        internal const string HotTag = " · ISINIYOR", HealthBadge = "SAĞLAM", WreckBadge = "HURDA";
        // ModeValue = integrity (0..100) + points * this
        const int PointsUnit = 1000;
        // added to ModeValue while the last hit was a nose hit
        const int NoseFlag = 500;

        public const float NoseBonus = 1.5f;
        const float NoseFlash = 1.2f;     // s

        public const float KitAt = 60f, KitEvery = 45f;
        public const float KitLife = 15f;
        public const float KitHeal = 45f;
        public const int KitPhase = 1;
        const float KitReach = 2.5f;      // m
        const float KitHover = 1.2f;      // m
        const float BotWantsKit = 60f;
        // within 8 m of the middle, clear of tyre stacks and wrecks
        static readonly Vector2[] KitSpots =
        {
            new(0f, 0f), new(6f, 4f), new(-5f, 3f), new(6f, -4f), new(-6f, -4f), new(0f, 7f), new(0f, -7f), new(8f, 0f), new(-8f, 0f),
        };
        static readonly Color KitWhite = new(0.95f, 0.95f, 0.95f);

        const int Front = 0, Rear = 1, Left = 2, Right = 3;
        const float ZoneMax = 100f;
        public const float BodyMax = 260f;
        // nose has a crumple zone, doors are thin
        static readonly float[] ZoneWeakness = { 0.85f, 1f, 1.2f, 1.2f };

        static readonly Color Dirt = new(0.36f, 0.27f, 0.18f);
        static readonly Color Concrete = new(0.55f, 0.55f, 0.55f);
        static readonly Color Tyre = new(0.1f, 0.1f, 0.11f);

        Transform root;
        readonly List<Material> paint = new();

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float[]> zones = new();
        readonly Dictionary<(NetworkPlayer, NetworkPlayer), float> lastCrash = new();
        readonly Dictionary<NetworkPlayer, float> points = new();
        readonly Dictionary<NetworkPlayer, float> lastDealt = new();
        readonly Dictionary<NetworkPlayer, (int value, bool hot)> shown = new();
        readonly Dictionary<NetworkPlayer, float> noseUntil = new();
        int kitSpot = -1;
        float kitUntil, nextKitAt;
        Transform kit;
        int kitShown = -1;
        Material kitGlow;
        int starting;
        bool playing;
        string verdict;
        // team derby only: Kırmızı members and everyone who started; null when free-for-all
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
                if (p) yield return ("feat.derby.damage", "featunit.derby.damage", p, dealt);
        }

        bool Overheated(NetworkPlayer p) => playing && Time.time - lastDealt.GetValueOrDefault(p, Time.time) > IdleGrace;

        // 100..0, from the engine zone or the whole body, whichever is worse
        float Integrity(NetworkPlayer p)
        {
            if (!p || !zones.TryGetValue(p, out var z)) return 0f;
            float body = (z[Front] + z[Rear] + z[Left] + z[Right]) / BodyMax * ZoneMax;
            return Mathf.Clamp(ZoneMax - Mathf.Max(z[Front], body), 0f, ZoneMax);
        }

        static int ZoneFacing(NetworkPlayer car, Vector3 toward)
        {
            Bounds body = car.Car ? car.Car.BodyBounds : new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.2f, 4.4f));
            Vector3 local = car.transform.InverseTransformPoint(toward) - body.center;
            float along = local.z / Mathf.Max(0.5f, body.extents.z), across = local.x / Mathf.Max(0.5f, body.extents.x);
            if (Mathf.Abs(along) >= Mathf.Abs(across)) return along >= 0f ? Front : Rear;
            return across >= 0f ? Right : Left;
        }

        // returns what the zone actually took
        float Damage(NetworkPlayer p, int zone, float amount)
        {
            if (!zones.TryGetValue(p, out var z) || amount <= 0f) return 0f;
            float taken = Mathf.Min(amount, ZoneMax - z[zone]);
            z[zone] += taken;
            return taken;
        }
        int Points(NetworkPlayer p) => Mathf.FloorToInt(points.GetValueOrDefault(p));

        public override string DisplayName => Loc.T("mode.derby.name");
        public override ChaosKind Chaos => ChaosKind.Tyre;
        public override string Instructions => Loc.T(GameManager.Instance && GameManager.Instance.Rules.DerbyTeams && !GameManager.Instance.IsFinalRound
            ? "mode.derby.rules.teams" : "mode.derby.rules");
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
            foreach (var m in made) if (m) Destroy(m);
            made.Clear();
            if (kitGlow) Destroy(kitGlow);
            kitGlow = null;
            kit = null;
            kitShown = -1;
            if (root) Destroy(root.gameObject);
            root = null;
        }

        readonly List<Mesh> made = new();

        Vector3 OnOval(float angle, float scale = 1f) =>
            center + new Vector3(Mathf.Cos(angle) * radius.x * scale, 0f, Mathf.Sin(angle) * radius.y * scale);

        void BuildBowl()
        {
            root = ArenaKit.Root("DerbyBowl");
            var random = new System.Random(808);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            ArenaKit.Box(root, "Floor", center + Vector3.down * 0.5f, new Vector3(radius.x * 2f + 30f, 1f, radius.y * 2f + 30f), Dirt).GetComponent<Renderer>().enabled = false;

            var look = DerbyLook.Instance;
            const int segments = 44;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 p0 = OnOval(a0, 1.04f), p1 = OnOval(a1, 1.04f);
                Vector3 mid = (p0 + p1) * 0.5f;
                float length = Vector3.Distance(p0, p1) + 0.4f;
                var turn = Quaternion.LookRotation(p1 - p0);
                ArenaKit.Box(root, "DerbyWall", mid + Vector3.up * 1.1f, new Vector3(1.2f, 2.2f, length), Concrete, turn).GetComponent<Renderer>().enabled = false;
                look.Lay(i % 2 == 0 ? "BarrierA" : "BarrierB", p0, turn.eulerAngles.y, new Vector3(1f, 1f, (length - 0.4f) / 6f));
                Invisible("DerbyWallAbove", mid + Vector3.up * (WallTop + (CageHeight - WallTop) * 0.5f),
                    new Vector3(1.2f, CageHeight - WallTop, length), turn);
                if (i % 2 == 0) Tyres("TyreWall", "TyresLow", OnOval((a0 + a1) * 0.5f, 0.995f), 1.4f, 1.2f, i * 40f);
            }

            // thick lid so nothing tunnels through
            Invisible("DerbyLid", center + Vector3.up * (CageHeight + 1f), new Vector3(radius.x * 2f + 8f, 2f, radius.y * 2f + 8f), Quaternion.identity);

            foreach (var (x, z) in new[] { (-22f, 0f), (22f, 0f), (0f, -14f), (0f, 14f) })
                Tyres("TyreStack", "TyresHigh", center + new Vector3(x, 0f, z), 2.4f, 1.8f, x * 7f + z * 3f);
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
                    // fx library smoke if present, else the modelled column
                    if (!CarParty.Fx.FxEmitters.SmokeColumn(root, wreck.position + Vector3.up * 1.2f))
                    {
                        var smoke = ArenaKit.Box(root, "WreckSmoke", wreck.position + Vector3.up * 3.5f, new Vector3(2f, 5f, 2f), Tyre, collider: false);
                        if (!ArenaKit.Dress(smoke, "DerbySmoke")) Destroy(smoke);
                    }
                }

            foreach (float side in new[] { -1f, 1f })
                for (int k = -1; k <= 1; k++)
                    look.Lay((k + (int)side) % 2 == 0 ? "StandA" : "StandB", center + new Vector3(k * 30f, 0f, side * (radius.y + 12f)), side > 0f ? 0f : 180f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    look.Lay("LightTower", center + new Vector3(sx * (radius.x + 6f), 0f, sz * (radius.y + 6f)), Quaternion.LookRotation(new Vector3(sx, 0f, sz)).eulerAngles.y);
            for (int i = 0; i < 8; i++)
            {
                float a = R(0f, Mathf.PI * 2f);
                look.Lay("Pennant", OnOval(a, 1.12f), a * 57f);
            }
            look.Lay("Floor", center);
            look.Draw(root, made, cell: 100f);
            Fair(look);
        }

        void Tyres(string name, string piece, Vector3 foot, float diameter, float height, float yaw)
        {
            ArenaKit.Cylinder(root, name, foot + Vector3.up * (height * 0.5f), diameter, height, Tyre, collider: true).GetComponent<Renderer>().enabled = false;
            DerbyLook.Instance.Lay(piece, foot, yaw);
        }

        /// <summary>The county fair round the oval: nothing here is in reach of a car.</summary>
        void Fair(DerbyLook look)
        {
            void At(string piece, float x, float z, float yaw = 0f, float scale = 1f) => look.Lay(piece, center + new Vector3(x, -0.06f, z), yaw, scale);

            At("Gate", -63f, 0f, -90f);
            At("Booth", 63f, 0f, 90f);
            At("Hulks", 66f, -19f, 70f);
            At("TowTruck", 69f, 15f, 205f);
            At("Caravan", 76f, 26f, 30f);
            At("Caravan", 84f, -30f, 115f);
            At("TentRed", -70f, 21f, 10f);
            At("TentBlue", -73f, -17f, 40f);
            At("TentBlue", -62f, -33f);
            At("BigTop", -92f, 48f);
            At("TentRed", 58f, 58f, 25f);
            At("TentBlue", 72f, 48f, 5f);
            At("FerrisWheel", 22f, 84f);
            At("WaterTower", 86f, -62f, 20f);
            At("TentRed", -54f, -60f);
            var random = new System.Random(31);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 46; i++)
            {
                float a = (i + R(0f, 0.8f)) / 46f * Mathf.PI * 2f, far = R(62f, 96f);
                At(i % 3 == 0 ? "Tree1" : "Tree0", Mathf.Cos(a) * (radius.x + far), Mathf.Sin(a) * (radius.y + far), R(0f, 360f), R(0.85f, 1.35f));
            }
            look.Lay("Land", center);
            look.Draw(root, made, backdrop: true);
        }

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
            float t = Time.time;
            float hover = 0.22f * CarParty.Fx.IdleMotion.Drift(t, spot * 7.3f, 0.7f);
            kit.SetPositionAndRotation(KitPosition(spot) + Vector3.up * (KitHover + hover), Quaternion.Euler(0f, t * 80f, 0f));
        }

        Transform BuildKit(int spot)
        {
            var box = new GameObject("RepairKit").transform;
            box.SetParent(root, false);
            Vector3 at = KitPosition(spot) + Vector3.up * KitHover;
            box.position = at;
            PartyProps.Wear(ArenaKit.Box(box, "KitBox", at, new Vector3(1.6f, 1f, 1.6f), KitWhite, collider: false), "RepairKit");
            if (!kitGlow) kitGlow = ArenaKit.Glow(new Color(0.4f, 1f, 0.5f, 0.35f), 3f);
            var beam = ArenaKit.Cylinder(box, "KitBeam", at + Vector3.up * 6f, 0.8f, 12f, KitWhite);
            var look = beam.GetComponent<Renderer>();
            look.sharedMaterial = kitGlow;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return box;
        }

        // invisible cage above the 2.2 m wall: hard hits used to throw cars out of the bowl
        const float WallTop = 2.2f, CageHeight = 16f;

        void Invisible(string name, Vector3 middle, Vector3 size, Quaternion turn)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(middle, turn);
            go.AddComponent<BoxCollider>().size = size;
            go.AddComponent<Cameras.CameraPassThrough>();
        }

        static CarModelLibrary Library
        {
            get
            {
                var visuals = FindAnyObjectByType<CarVisuals>();
                return visuals ? visuals.Library : null;
            }
        }

        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == FarmArena) return FarmEightSpawn(slot);
            if (IsDerbySkate) return DerbySkateSpawn(slot);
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
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(0, 0f);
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
            if (!Opponents(victim, by)) return;
            var key = (victim, by);
            if (lastCrash.TryGetValue(key, out float at) && Time.time - at < SameCrash) return;
            lastCrash[key] = Time.time;
            float damage = Mathf.Max(0f, byInto - FreeSpeed) * damagePerSpeed + Mathf.Max(0f, victimInto - FreeSpeed) * damagePerSpeed * ownShare;
            if (damage < 1f) return;
            // lands on the zone facing the other car's nearest body point: head-on hits two engines, a T-bone a door
            bool doubled = TimeRemaining <= SuddenDeath;
            Vector3 from = by.Car ? by.Car.ClosestBodyPoint(victim.transform.position) : by.transform.position;
            int zone = ZoneFacing(victim, from);
            float taken = Damage(victim, zone, Mathf.Min(damage, maxHit) * (doubled ? 2f : 1f) * ZoneWeakness[zone]);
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
            p.SetBadge(hot ? $"{HealthBadge} %{value}{HotTag}" : $"{HealthBadge} %{value}");
        }

        void Wreck(NetworkPlayer p)
        {
            alive.Remove(p);
            p.SetModeValue(Points(p) * PointsUnit);
            p.SetBadge(WreckBadge);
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
                // overheating never wrecks a car on its own
                if (Overheated(p) && Integrity(p) > 2f) Damage(p, Front, IdleDrain * deltaTime);
                Show(p);
            }
            TickKit();
        }

        float Elapsed => roundTimeLimit - TimeRemaining;

        void TickKit()
        {
            if (kitSpot >= 0)
            {
                // nearest wins when two reach it in one frame
                Vector3 at = KitPosition(kitSpot);
                var taker = alive.Where(p => p && p.IsInWorld && p.Car && p.Car.BodyDistance(at) <= KitReach)
                    .OrderBy(p => p.Car.BodyDistance(at)).FirstOrDefault();
                if (taker) TakeKit(taker);
                else if (Time.time >= kitUntil) RemoveKit();
                return;
            }
            // none in the dying seconds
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
                // more cars running wins, then more points dealt, else a draw
                int redLeft = RedAlive, blueLeft = BlueAlive;
                bool? redWins = redLeft > blueLeft ? true : blueLeft > redLeft ? false : null;
                if (redWins == null && redLeft > 0)
                {
                    int redPoints = TeamPoints(true), bluePoints = TeamPoints(false);
                    redWins = redPoints > bluePoints ? true : bluePoints > redPoints ? false : null;
                    verdict = Loc.T(redWins == null ? "mode.derby.verdict.draw" : "mode.derby.verdict.teamdamage");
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
            // last one running; at the whistle the most points among survivors, then the soundest
            var winners = standing;
            if (standing.Count > 1)
            {
                int most = standing.Max(Points);
                winners = standing.Where(p => Points(p) == most).ToList();
                float best = winners.Max(Integrity);
                winners = winners.Where(p => Integrity(p) >= best - 0.5f).ToList();
                verdict = most > 0 ? Loc.T("mode.derby.verdict.damage", ("a", most)) : Loc.T("mode.derby.verdict.soundest");
            }
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p)) p.SetBadge(string.Empty);
            return winners;
        }

        public override BotNavGraph Navigation => Arena == FarmArena ? FarmEightNavigation : null;

        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = DerbyHuntGoal(bot);
            if (Arena == FarmArena) return FarmEightGoal(goal);
            if (Arena == ColosseumArena) return ColosseumBotGoal(bot, goal);
            return goal;
        }

        BotGoal DerbyHuntGoal(NetworkPlayer bot)
        {
            if (!playing || !alive.Contains(bot)) return BotGoal.None;
            float mine = Integrity(bot);
            Vector3 position = bot.transform.position;
            if (kitSpot >= 0 && mine < BotWantsKit) return BotGoal.DriveTo(KitPosition(kitSpot), 24f, boost: true);
            // wounded bots flee unless hiding would overheat them or it is sudden death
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
            // hurt engine: never nose to nose, approach from the side or behind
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
            // a nose is stronger than a door: swing round to the side first
            if (d > 10f && (Aggression(bot) < 0.7f || guardEngine) && Mathf.Abs(Vector3.Dot(toUs.normalized, target.transform.forward)) > 0.75f)
            {
                Vector3 flank = target.transform.right * (Vector3.Dot(toUs, target.transform.right) >= 0f ? 1f : -1f);
                return BotGoal.DriveTo(meet + flank * 9f, 22f);
            }
            return BotGoal.DriveTo(meet, suddenDeath ? 30f : 26f, boost: d < 35f || suddenDeath);
        }

        static int HealthOf(NetworkPlayer p) => p.ModeValue % PointsUnit % NoseFlag;
        static bool NoseHitOf(NetworkPlayer p) => p.ModeValue % PointsUnit >= NoseFlag;
        static int PointsOf(NetworkPlayer p) => p.ModeValue / PointsUnit;

        // HUD state: integrity, points and nose hit ride in ModeValue; overheating and wreck in the badge; the kit is the net phase

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudOrder = new();
        int hudOrderFrame = -1;
        int hudHealth = -1, hudPoints = -1;
        bool hudHot, hudKitUp, hudSudden;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        static bool Wrecked(NetworkPlayer p) => p && !p.IsInWorld && p.Badge == WreckBadge;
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

        List<NetworkPlayer> HudOrder()
        {
            if (hudOrderFrame == Time.frameCount) return hudOrder;
            hudOrderFrame = Time.frameCount;
            hudOrder.Clear();
            hudOrder.AddRange(NetworkPlayer.All.Where(p => p && p.IsInWorld).OrderByDescending(HealthOf));
            return hudOrder;
        }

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
            if (hud.StillFor > 3f) into.Hint = new HudText("hud.derby.unstuck");
        }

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

        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local || !local.IsInWorld || Arena != ColosseumArena) return default;
            string key = ColosseumLiftKey();
            return key == null ? default : (default, new HudText(key));
        }
    }
}
