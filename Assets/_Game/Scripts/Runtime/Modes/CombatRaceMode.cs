using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Blur-style combat race: the race (same tracks, gates and laps) with power-up boxes in rows across the road.
    /// Drive through one to take what it holds (one at a time, shown over your car), then fire it forward (F) or
    /// backward (G): rockets, a homing rocket, a gun, mines, oil, a shockwave, nitro, a shield (<see cref="WeaponType"/>).
    /// All of it runs on the host: the boxes, the flight of every projectile, who is hit. A hit car is knocked by its
    /// owner (<see cref="NetworkPlayer.Knock"/>) and shows the hit like a crash, dent included; the show on every machine
    /// comes from <see cref="CombatRaceNet"/>. Bots pick boxes up on their line and use them when it pays.
    /// </summary>
    public class CombatRaceMode : RaceMode
    {
        [SerializeField] CombatRaceNet net;
        [Tooltip("Road between rows of power-up boxes (m).")]
        [SerializeField] float pickupSpacing = 170f;
        [Tooltip("Boxes in a row stand this far apart across the road (m).")]
        [SerializeField] float pickupLateral = 4.5f;
        [Tooltip("No boxes this close after the start or before the finish (m).")]
        [SerializeField] float pickupClearance = 90f;

        class Pickup { public Vector3 position; public WeaponType type; public bool mystery, active; public float respawnAt; }
        class Projectile { public int id; public WeaponType kind; public Vector3 position, start, velocity; public NetworkPlayer owner, target; public float age; }
        /// <summary>A mine or an oil slick. Its owner, inside it when dropped, is spared until it has driven out of it.</summary>
        class Drop { public int id; public WeaponType kind; public Vector3 position; public NetworkPlayer owner; public bool ownerClear; public float age; public Dictionary<NetworkPlayer, float> lastHit; }
        class Burst { public NetworkPlayer shooter, target; public bool backward; public float left, nextTick; public int ticks; }

        readonly List<Pickup> pickups = new();
        readonly List<Projectile> projectiles = new();
        readonly List<Drop> drops = new();
        readonly List<Burst> bursts = new();
        readonly Dictionary<NetworkPlayer, WeaponType> held = new();
        readonly Dictionary<NetworkPlayer, float> heldSince = new();
        readonly Dictionary<NetworkPlayer, float> shieldUntil = new();
        readonly Dictionary<NetworkPlayer, float> botThinkAt = new();
        int nextId;
        float clock;

        /// <summary>Host: log where every rocket ends (tests, tuning).</summary>
        public bool LogShots { get; set; }

        public override string DisplayName => "SAVAŞ YARIŞI";
        public override string Instructions =>
            $"Yoldaki kutulardan güçlendirici topla: F ileri, G geri ateşle! Kapılardan geçip {Laps} turu ilk bitiren kazanır.";

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            ClearWeapons();
            clock = 0f;
            foreach (var p in players) if (p) p.SetBadge(string.Empty);
            PlacePickups();
        }

        public override List<NetworkPlayer> EndRound()
        {
            var winners = base.EndRound();
            ClearWeapons();
            if (Players != null)
                foreach (var p in Players) if (p) p.SetBadge(string.Empty);
            if (net) net.ClearAll();
            return winners;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            base.OnPlayerLeft(player);
            held.Remove(player);
            heldSince.Remove(player);
            shieldUntil.Remove(player);
            botThinkAt.Remove(player);
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            // The power-up in hand has its own card (CombatRaceNet), bottom left: this line stays the race's.
            return base.DescribeForPlayer(player);
        }

        // ================= The round (host) =================

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            clock += deltaTime;
            if (Players == null) return;
            TickPickups();
            TickProjectiles(deltaTime);
            TickDrops(deltaTime);
            TickBursts(deltaTime);
            foreach (var p in Players)
                if (p && p.IsBot && p.IsInWorld) ThinkBot(p);
        }

        void PlacePickups()
        {
            pickups.Clear();
            var path = Track != null ? Track.path : null;
            if (path == null || path.Length < 3) return;
            int n = path.Length;
            int start = Track.gatePathIndex.Length > 0 ? Track.gatePathIndex[0] : 0;
            float length = 0f;
            for (int i = 0; i < n; i++) length += Vector3.Distance(path[i], path[(i + 1) % n]);

            float travelled = 0f, nextRow = pickupClearance;
            for (int step = 0; step < n; step++)
            {
                int i = (start + step) % n;
                Vector3 a = path[i], b = path[(i + 1) % n];
                float segment = Vector3.Distance(a, b);
                while (nextRow <= travelled + segment && nextRow < length - pickupClearance)
                {
                    Vector3 centre = Vector3.Lerp(a, b, (nextRow - travelled) / Mathf.Max(0.01f, segment));
                    Vector3 along = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
                    Vector3 across = Vector3.Cross(Vector3.up, along);
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 spot = centre + across * (k * pickupLateral);
                        if (CombatRaceNet.GroundBelow(spot + Vector3.up * 6f, 20f, out float ground)) spot.y = ground;
                        pickups.Add(new Pickup { position = spot + Vector3.up * 1.3f, type = Weapons.Pick(Random.value),
                            mystery = Random.value < Weapons.MysteryChance, active = true });
                    }
                    nextRow += pickupSpacing;
                }
                travelled += segment;
            }
            if (!net) return;
            var positions = new Vector3[pickups.Count];
            var types = new WeaponType[pickups.Count];
            for (int i = 0; i < pickups.Count; i++)
            {
                positions[i] = pickups[i].position;
                types[i] = Shown(pickups[i]);
            }
            net.ShowPickups(positions, types);
        }

        void TickPickups()
        {
            Dictionary<NetworkPlayer, float> ranks = null;
            for (int i = 0; i < pickups.Count; i++)
            {
                var box = pickups[i];
                if (!box.active)
                {
                    if (clock < box.respawnAt) continue;
                    box.active = true;
                    box.type = Weapons.Pick(Random.value);
                    box.mystery = Random.value < Weapons.MysteryChance;
                    if (net) net.SetPickup(i, true, Shown(box));
                    continue;
                }
                foreach (var p in Players)
                {
                    if (!p || !p.IsInWorld || Held(p) != WeaponType.None) continue;
                    if ((p.transform.position + Vector3.up * 0.7f - box.position).sqrMagnitude > Weapons.PickupRadius * Weapons.PickupRadius) continue;
                    ranks ??= Ranks();
                    // A "?" box decides only now.
                    var inside = box.mystery ? Weapons.Pick(Random.value) : box.type;
                    var gets = Weapons.CatchUp(inside, ranks.GetValueOrDefault(p), Random.value, Random.value);
                    held[p] = gets;
                    heldSince[p] = clock;
                    p.SetBadge(Weapons.Name(gets));
                    box.active = false;
                    box.respawnAt = clock + Weapons.PickupRespawn;
                    if (net) net.SetPickup(i, false, Shown(box));
                    break;
                }
            }
        }

        /// <summary>Where each car is in the race: 0 the leader .. 1 the last (gates passed, then closeness to the next).</summary>
        Dictionary<NetworkPlayer, float> Ranks()
        {
            var racing = new List<NetworkPlayer>();
            foreach (var p in Players) if (p && p.IsInWorld) racing.Add(p);
            var gates = Gates;
            float ToNext(NetworkPlayer p) =>
                gates.Count > 0 ? Vector3.Distance(p.transform.position, gates[p.ModeValue % gates.Count].position) : 0f;
            racing.Sort((a, b) => a.ModeValue != b.ModeValue ? b.ModeValue.CompareTo(a.ModeValue) : ToNext(a).CompareTo(ToNext(b)));
            var ranks = new Dictionary<NetworkPlayer, float>();
            for (int i = 0; i < racing.Count; i++) ranks[racing[i]] = racing.Count > 1 ? i / (float)(racing.Count - 1) : 0f;
            return ranks;
        }

        /// <summary>What a box shows: its power-up, or None for a "?" box.</summary>
        static WeaponType Shown(Pickup box) => box.mystery ? WeaponType.None : box.type;

        WeaponType Held(NetworkPlayer p) => held.TryGetValue(p, out var t) ? t : WeaponType.None;

        bool Shielded(NetworkPlayer p) => shieldUntil.TryGetValue(p, out float until) && clock < until;

        // ================= Firing (host: a player's RPC or a bot) =================

        /// <summary>Host: <paramref name="player"/> uses what it holds, forward or (<paramref name="backward"/>) behind.</summary>
        public void OnFire(NetworkPlayer player, bool backward)
        {
            if (!player || !player.IsInWorld || !player.InputEnabled || Players == null) return;
            var type = Held(player);
            if (type == WeaponType.None) return;
            held[player] = WeaponType.None;
            player.SetBadge(string.Empty);

            var t = player.transform;
            // Level even when the car is nose-up or on its side (a near-vertical car has no flat forward: use its up).
            Vector3 forward = Flat(t.forward);
            if (forward.sqrMagnitude < 0.01f) forward = Flat(t.up);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 aim = backward ? -forward : forward;
            float carSpeed = Mathf.Max(0f, Vector3.Dot(player.Car ? player.Car.Velocity : Vector3.zero, aim));
            switch (type)
            {
                case WeaponType.Rocket:
                    Fire(player, type, aim, Weapons.RocketSpeed + carSpeed, null);
                    break;
                case WeaponType.Homing:
                    Fire(player, type, aim, Weapons.HomingSpeed + carSpeed * 0.5f, FindTarget(player, aim, Weapons.HomingRange, Weapons.HomingCone));
                    break;
                case WeaponType.Gun:
                {
                    var target = FindTarget(player, aim, Weapons.GunRange, Weapons.GunCone);
                    bursts.Add(new Burst { shooter = player, target = target, backward = backward, left = Weapons.GunTime });
                    if (net) net.Gun(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, backward);
                    break;
                }
                case WeaponType.Mine:
                case WeaponType.Oil:
                {
                    // Well behind the car (a slick's edge a couple of metres past the rear bumper), laid on the ground's
                    // slope so none of it sinks into a hillside.
                    float back = type == WeaponType.Oil ? Weapons.OilRadius + 3f : 4.5f;
                    Vector3 spot = t.position - forward * back;
                    Vector3 normal = Vector3.up;
                    if (CombatRaceNet.GroundBelow(spot + Vector3.up * 2f, 6f, out float ground, out normal)) spot.y = ground;
                    var drop = new Drop { id = nextId++, kind = type, position = spot, owner = player, lastHit = new Dictionary<NetworkPlayer, float>() };
                    drops.Add(drop);
                    var lie = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                    if (net) net.Drop(drop.id, type, spot + normal * 0.03f, lie);
                    break;
                }
                case WeaponType.Emp:
                {
                    var target = FindTarget(player, aim, Weapons.EmpRange, Weapons.EmpCone);
                    bool struck = target && !Shielded(target);
                    if (struck) target.Scramble(Weapons.EmpTime);
                    if (net) net.Emp(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, backward, struck);
                    break;
                }
                case WeaponType.Shockwave:
                    Shockwave(player);
                    break;
                case WeaponType.Nitro:
                    player.Knock(forward * 12f, 0f, 1f, refillBoost: true);
                    if (net) net.Nitro(player.NetworkObjectId);
                    break;
                case WeaponType.Shield:
                    shieldUntil[player] = clock + Weapons.ShieldTime;
                    if (net) net.Shield(player.NetworkObjectId, Weapons.ShieldTime);
                    break;
            }
        }

        void Fire(NetworkPlayer owner, WeaponType kind, Vector3 direction, float speed, NetworkPlayer target)
        {
            Vector3 start = owner.transform.position + direction * 3.2f + Vector3.up * Weapons.FlyHeight;
            var shot = new Projectile { id = nextId++, kind = kind, position = start, start = start, velocity = direction * speed, owner = owner, target = target };
            projectiles.Add(shot);
            if (net) net.Launch(shot.id, kind, start, shot.velocity, target ? target.NetworkObjectId : ulong.MaxValue, owner.NetworkObjectId);
        }

        NetworkPlayer FindTarget(NetworkPlayer from, Vector3 direction, float range, float cone) =>
            CombatRaceNet.FindTarget(Players, from, direction, range, cone);

        // ================= Flight and hits (host) =================

        void TickProjectiles(float dt)
        {
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var shot = projectiles[i];
                shot.age += dt;
                if (shot.target && !shot.target.IsInWorld) shot.target = null;
                Vector3? aim = shot.kind == WeaponType.Homing && shot.target ? CombatRaceNet.AimPoint(shot.target) : null;
                Vector3 from = shot.position;
                CombatRaceNet.Step(ref shot.position, ref shot.velocity, aim, dt, out bool hitWorld, out Vector3 hitPoint);

                var struck = CarAlong(from, shot.position, shot.owner, shot.age);
                float life = shot.kind == WeaponType.Homing ? Weapons.HomingLife : Weapons.RocketLife;
                if (!struck && !hitWorld && shot.age < life) continue;

                Vector3 point = struck ? CombatRaceNet.AimPoint(struck) : hitWorld ? hitPoint : shot.position;
                if (LogShots)
                    Debug.Log($"[CombatRace] {shot.kind} {(struck ? "hit " + struck.DisplayName : hitWorld ? "hit the world" : "spent")} " +
                              $"after {shot.age:F2} s, {Vector3.Distance(point, shot.start):F0} m");
                Blast(point, struck, shot.velocity, shot.kind == WeaponType.Homing ? 0.85f : 1f);
                if (net) net.Explode(shot.id, point, struck ? 6f : 4.5f);
                projectiles.RemoveAt(i);
            }
        }

        /// <summary>The first car (not the shooter in its first moments) within reach of the stretch flown this step.</summary>
        NetworkPlayer CarAlong(Vector3 from, Vector3 to, NetworkPlayer owner, float age)
        {
            NetworkPlayer best = null;
            float bestAlong = float.MaxValue;
            Vector3 d = to - from;
            float length = d.magnitude;
            Vector3 dir = length > 1e-4f ? d / length : Vector3.forward;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || (p == owner && age < 0.6f)) continue;
                Vector3 c = CombatRaceNet.AimPoint(p);
                float along = Mathf.Clamp(Vector3.Dot(c - from, dir), 0f, length);
                if ((from + dir * along - c).sqrMagnitude > Weapons.ProjectileHitRadius * Weapons.ProjectileHitRadius) continue;
                if (along < bestAlong)
                {
                    best = p;
                    bestAlong = along;
                }
            }
            return best;
        }

        /// <summary>A rocket bursting: the car struck takes it full, others close by a share; up, along and spun.</summary>
        void Blast(Vector3 point, NetworkPlayer struck, Vector3 travel, float strength)
        {
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                float share = p == struck ? 1f : 1f - Vector3.Distance(CombatRaceNet.AimPoint(p), point) / Weapons.SplashRadius;
                if (share <= 0f) continue;
                share *= strength;
                if (Shielded(p)) continue;
                Vector3 push = Flat(p == struck ? travel : p.transform.position - point).normalized;
                p.Knock(push * (6f * share) + Vector3.up * (7f * share), RandomSign() * 3f * share, Mathf.Lerp(1f, 0.5f, share));
                p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 8f + 14f * share);
            }
        }

        void TickDrops(float dt)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var drop = drops[i];
                drop.age += dt;
                bool mine = drop.kind == WeaponType.Mine;
                float life = mine ? Weapons.MineLife : Weapons.OilLife;
                if (drop.age >= life)
                {
                    if (net) net.RemoveDrop(drop.id);
                    drops.RemoveAt(i);
                    continue;
                }
                if (mine && drop.age < Weapons.MineArm) continue;
                float radius = mine ? Weapons.MineRadius : Weapons.OilRadius;
                foreach (var p in Players)
                {
                    if (!p || !p.IsInWorld) continue;
                    bool inside = Flat(p.transform.position - drop.position).sqrMagnitude <= radius * radius
                                  && Mathf.Abs(p.transform.position.y - drop.position.y) <= 3f;
                    // Its owner is spared until it has left it once; back in, it is fair game.
                    if (p == drop.owner && !drop.ownerClear)
                    {
                        if (!inside) drop.ownerClear = true;
                        continue;
                    }
                    if (!inside) continue;
                    if (mine)
                    {
                        if (!Shielded(p))
                        {
                            p.Knock(Vector3.up * 9f + Flat(p.transform.forward) * -2f, RandomSign() * 4f, 0.45f);
                            p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 18f);
                        }
                        if (net) net.Explode(drop.id, drop.position + Vector3.up * 0.5f, 6f);
                        drops.RemoveAt(i);
                        break;
                    }
                    // Oil: every car crossing it spins out, once every couple of seconds.
                    if (drop.lastHit.TryGetValue(p, out float last) && clock - last < 2f) continue;
                    drop.lastHit[p] = clock;
                    if (!Shielded(p)) p.Knock(Vector3.zero, RandomSign() * 3.2f, 0.8f);
                }
            }
        }

        void TickBursts(float dt)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var burst = bursts[i];
                burst.left -= dt;
                if (burst.left <= 0f || !burst.shooter || !burst.shooter.IsInWorld)
                {
                    bursts.RemoveAt(i);
                    continue;
                }
                burst.nextTick -= dt;
                if (burst.nextTick > 0f) continue;
                burst.nextTick = Weapons.GunTick;
                burst.ticks++;
                var target = burst.target;
                if (!target || !target.IsInWorld || Shielded(target)) continue;
                Vector3 aim = Flat(burst.shooter.transform.forward) * (burst.backward ? -1f : 1f);
                Vector3 to = Flat(target.transform.position - burst.shooter.transform.position);
                if (to.magnitude > Weapons.GunRange || Vector3.Angle(aim, to) > Weapons.GunCone * 1.5f) continue;
                // Each round shakes it a little sideways and takes a bit of its speed.
                Vector3 side = Flat(target.transform.right) * (RandomSign() * 0.6f);
                target.Knock(side, RandomSign() * 0.25f, 0.982f);
                if (burst.ticks % 4 == 0) target.PlayHitEverywhere(CombatRaceNet.AimPoint(target) + Random.insideUnitSphere * 0.8f, 6f);
            }
        }

        void Shockwave(NetworkPlayer source)
        {
            Vector3 centre = source.transform.position;
            foreach (var p in Players)
            {
                if (!p || p == source || !p.IsInWorld || Shielded(p)) continue;
                Vector3 away = Flat(p.transform.position - centre);
                float d = away.magnitude;
                if (d > Weapons.ShockRadius) continue;
                float share = 1f - d / Weapons.ShockRadius;
                Vector3 dir = d > 0.1f ? away / d : Flat(p.transform.right);
                p.Knock(dir * (14f * share) + Vector3.up * (4f * share), RandomSign() * 1.5f * share, Mathf.Lerp(1f, 0.85f, share));
                p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 8f + 8f * share);
            }
            if (net) net.Shock(centre);
        }

        void ClearWeapons()
        {
            projectiles.Clear();
            drops.Clear();
            bursts.Clear();
            held.Clear();
            heldSince.Clear();
            shieldUntil.Clear();
            botThinkAt.Clear();
        }

        // ================= Bots (host) =================

        void ThinkBot(NetworkPlayer bot)
        {
            var type = Held(bot);
            if (type == WeaponType.None) return;
            if (botThinkAt.TryGetValue(bot, out float at) && clock < at) return;
            botThinkAt[bot] = clock + Random.Range(0.3f, 0.7f);

            Vector3 forward = Flat(bot.transform.forward);
            float holding = clock - heldSince.GetValueOrDefault(bot, clock);
            bool fire = false, backward = false;
            switch (type)
            {
                case WeaponType.Rocket:
                    if (FindTarget(bot, forward, 60f, 10f)) fire = true;
                    else if (FindTarget(bot, -forward, 30f, 10f)) fire = backward = true;
                    else fire = holding > 14f;
                    break;
                case WeaponType.Homing:
                    if (FindTarget(bot, forward, Weapons.HomingRange, Weapons.HomingCone)) fire = true;
                    else if (FindTarget(bot, -forward, 60f, Weapons.HomingCone)) fire = backward = true;
                    break;
                case WeaponType.Gun:
                    if (FindTarget(bot, forward, 50f, Weapons.GunCone)) fire = true;
                    else if (FindTarget(bot, -forward, 35f, Weapons.GunCone)) fire = backward = true;
                    break;
                case WeaponType.Mine:
                case WeaponType.Oil:
                    fire = FindTarget(bot, -forward, 40f, 50f) || holding > 10f;
                    break;
                case WeaponType.Shockwave:
                    fire = FindTarget(bot, forward, 10f, 180f) || holding > 18f;
                    break;
                case WeaponType.Nitro:
                    fire = bot.Car && bot.Car.ForwardSpeed > 15f && holding > 1.5f;
                    break;
                case WeaponType.Shield:
                    fire = Threatened(bot) || holding > 15f;
                    break;
                case WeaponType.Emp:
                    if (FindTarget(bot, forward, 60f, Weapons.EmpCone)) fire = true;
                    else if (FindTarget(bot, -forward, 40f, Weapons.EmpCone)) fire = backward = true;
                    break;
            }
            if (fire) OnFire(bot, backward);
        }

        /// <summary>A rocket coming for the bot (locked on, or close and heading its way).</summary>
        bool Threatened(NetworkPlayer bot)
        {
            Vector3 c = CombatRaceNet.AimPoint(bot);
            foreach (var shot in projectiles)
            {
                if (shot.owner == bot) continue;
                if (shot.target == bot) return true;
                Vector3 to = c - shot.position;
                if (to.magnitude < 30f && Vector3.Angle(shot.velocity, to) < 15f) return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float RandomSign() => Random.value < 0.5f ? -1f : 1f;
    }
}
