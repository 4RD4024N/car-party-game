using System.Collections.Generic;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Blur-style combat race: the race (gates and laps as there, on tracks of its own: Map_Combat_*; onlyTrack, inherited
    /// from <see cref="RaceMode"/>, forces one by its scene's name) with power-up boxes in rows across the road.
    /// Drive through one to take what it holds (one at a time, shown over your car), then fire it forward (F) or
    /// backward (G): rockets, a homing rocket, a gun, mines, oil, a shockwave, nitro, a shield (<see cref="WeaponType"/>).
    /// All of it runs on the host: the boxes, the flight of every projectile, who is hit. A hit car is knocked by its
    /// owner (<see cref="NetworkPlayer.Knock"/>) and shows the hit like a crash, dent included; the show on every machine
    /// comes from <see cref="CombatRaceNet"/>. Bots steer for the box worth most to them, round the mines and slicks on their line, and use what they
    /// hold when it pays.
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

        class Pickup { public Vector3 position; public WeaponType type; public bool mystery, active; public float takenAt; }
        class Projectile { public int id; public WeaponType kind; public Vector3 position, start, velocity; public NetworkPlayer owner, target; public float age; public int hp = Weapons.ShotHitPoints; }
        /// <summary>A mine or an oil slick. Its owner, inside it when dropped, is spared until it has driven out of it.</summary>
        class Drop { public int id; public WeaponType kind; public Vector3 position; public NetworkPlayer owner; public bool ownerClear; public float age; public Dictionary<NetworkPlayer, float> lastHit; }
        class Burst { public NetworkPlayer shooter, target; public bool backward; public float left, nextTick; public int ticks; }

        readonly List<Pickup> pickups = new();
        readonly List<Projectile> projectiles = new();
        readonly List<Drop> drops = new();
        readonly List<Burst> bursts = new();
        readonly Dictionary<NetworkPlayer, WeaponType> held = new();
        // The second slot: taken when the hand is already full, Q swaps it into the hand, used next when the hand empties.
        readonly Dictionary<NetworkPlayer, WeaponType> spare = new();
        readonly Dictionary<NetworkPlayer, float> heldSince = new();
        readonly Dictionary<NetworkPlayer, float> shieldUntil = new();
        readonly Dictionary<NetworkPlayer, float> ghostUntil = new();
        readonly Dictionary<NetworkPlayer, float> mirrorUntil = new();
        readonly Dictionary<NetworkPlayer, float> botThinkAt = new();
        // Host: cars struck by each player's power-ups this round (for the match's titles; not cleared with the weapons).
        readonly Dictionary<NetworkPlayer, int> hits = new();
        // Host: the catch-up within the race (CombatCatchUp) - each car's metres behind the lead and its help, 0 .. 1.
        readonly Dictionary<NetworkPlayer, float> gaps = new();
        readonly Dictionary<NetworkPlayer, float> help = new();
        float helpAt;
        int nextId;
        float clock;

        /// <summary>How often (s) the host works the catch-up out again.</summary>
        const float HelpInterval = 0.25f;

        /// <summary>Host: log where every rocket ends (tests, tuning).</summary>
        public bool LogShots { get; set; }

        public override string DisplayName => Loc.T("mode.combat.name");
        protected override int RulesLaps(Core.MatchRules rules) => rules.CombatLaps;
        public override string Instructions => Loc.Plural("mode.combat.rules", Laps);

        // The race's gates, and on top the power-up hits landed.
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var feat in base.RoundFeats()) yield return feat;
            foreach (var (p, count) in hits)
                if (p && count > 0) yield return ("feat.combat.hits", "featunit.combat.hits", p, count);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            ClearWeapons();
            hits.Clear();
            clock = 0f;
            ClearHelp(players);
            foreach (var p in players) if (p) p.SetBadge(string.Empty);
            PlacePickups();
        }

        public override List<NetworkPlayer> EndRound()
        {
            var winners = base.EndRound();
            ClearWeapons();
            ClearHelp(Players);
            if (Players != null)
                foreach (var p in Players) if (p) p.SetBadge(string.Empty);
            if (net) net.ClearAll();
            return winners;
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            base.OnPlayerLeft(player);
            held.Remove(player);
            spare.Remove(player);
            heldSince.Remove(player);
            shieldUntil.Remove(player);
            ghostUntil.Remove(player);
            mirrorUntil.Remove(player);
            botThinkAt.Remove(player);
            hits.Remove(player);
            gaps.Remove(player);
            help.Remove(player);
        }

        // ================= Catch-up within the race (host) =================
        // A car that falls behind used to stay there: rows of boxes emptied by the pack ahead, "?" boxes hardly better
        // at the back, a mine or a slick in its hands with nobody behind to drop it on, and every hit costing it as much
        // as the leader. Now, by how far it is behind the lead (CombatCatchUp): better "?" boxes and more of them,
        // boxes back sooner around it and easier to take, hits that throw it less, a stronger boost that fills sooner
        // (NetworkPlayer.ModeHelp, where the car is driven). None of it for the first car still racing.

        /// <summary>Host: the catch-up <paramref name="player"/> gets now, 0 (the leader) .. 1 (far behind).</summary>
        public float CatchUpOf(NetworkPlayer player) => player && help.TryGetValue(player, out float h) ? h : 0f;

        /// <summary>Host: metres <paramref name="player"/> is behind the first car still racing (0 for that one, or unknown).</summary>
        public float GapOf(NetworkPlayer player) => player && gaps.TryGetValue(player, out float g) ? g : 0f;

        void UpdateHelp()
        {
            GapsBehindLeader(gaps);
            help.Clear();
            foreach (var p in Players)
            {
                if (!p) continue;
                float h = gaps.TryGetValue(p, out float gap) ? CombatCatchUp.Help(gap) : 0f;
                if (h > 0f) help[p] = h;
                p.SetModeHelp(h);
            }
        }

        void ClearHelp(IReadOnlyList<NetworkPlayer> players)
        {
            gaps.Clear();
            help.Clear();
            helpAt = 0f;
            if (players != null)
                foreach (var p in players) if (p) p.SetModeHelp(0f);
        }

        /// <summary>Host: nobody still racing within <see cref="CombatCatchUp.AloneBehind"/> behind <paramref name="player"/>.</summary>
        bool AloneAtTheBack(NetworkPlayer player)
        {
            if (!gaps.TryGetValue(player, out float mine)) return false;
            foreach (var (p, gap) in gaps)
                if (p != player && gap >= mine && gap - mine <= CombatCatchUp.AloneBehind) return false;
            return true;
        }

        /// <summary>The most help among the cars near <paramref name="position"/> (<see cref="CombatCatchUp.ApproachRange"/>).</summary>
        float HelpNear(Vector3 position)
        {
            float best = 0f;
            foreach (var (p, h) in help)
                if (p && p.IsInWorld && h > best
                    && (p.transform.position - position).sqrMagnitude < CombatCatchUp.ApproachRange * CombatCatchUp.ApproachRange)
                    best = h;
            return best;
        }

        /// <summary>A blast against <paramref name="car"/>, the car's catch-up taken off it (<see cref="Blasts.Strike"/>).</summary>
        void Strike(NetworkPlayer car, Vector3 blast, float push, float lift, float keepSpeed, Vector3? along = null)
        {
            float h = CatchUpOf(car), scale = CombatCatchUp.HitScale(h);
            Blasts.Strike(car, blast, push * scale, lift * scale, CombatCatchUp.Keep(keepSpeed, h), along);
        }

        /// <summary>A weapon's knock on <paramref name="car"/>, the car's catch-up taken off it (<see cref="NetworkPlayer.Knock"/>).</summary>
        void KnockHit(NetworkPlayer car, Vector3 velocityChange, float yawChange, float keepSpeed)
        {
            float h = CatchUpOf(car), scale = CombatCatchUp.HitScale(h);
            car.Knock(velocityChange * scale, yawChange * scale, CombatCatchUp.Keep(keepSpeed, h));
        }

        /// <summary>Host: <paramref name="by"/>'s power-up struck <paramref name="victim"/> (another car): one for the titles.</summary>
        void Hit(NetworkPlayer by, NetworkPlayer victim)
        {
            if (!by || !victim || by == victim) return;
            hits[by] = hits.GetValueOrDefault(by) + 1;
        }

        // ================= The HUD as data (every machine, replicated state only; task M-02) =================
        // The race's own (RaceMode) plus the power-ups: what a car holds is its badge (Weapons.FromName, the same on
        // every machine); the shield, mirror and ghost, the locks, the gunfire are what CombatRaceNet was sent; an EMP's
        // shuffle is the local player's own. The EMP's key map is drawn by UI/Hud/Modes/CombatRaceHud.

        /// <summary>How long a power-up just taken shows as a "?" in its slot before it turns over.</summary>
        const float RevealSeconds = 0.45f;

        WeaponType hudHeld, hudSpare;
        float hudHeldAt = -1f;

        // The tower: the race's row, and a small icon on the row of a car holding something.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = base.HudRank(player, players);
            if (!player || !player.IsInWorld || entry.State != HudRankState.Playing) return entry;
            var type = Weapons.FromName(player.Badge);
            if (type != WeaponType.None)
                entry.Badge = Weapons.Icon(type) != HudIcon.None ? Weapons.Icon(type) : HudIcon.PowerUp;
            return entry;
        }

        bool hudHelped;

        // The header: a chip while the local car gets the catch-up (replicated, ModeHelp), on and off with a margin so it
        // does not flicker at the edge.
        public override void FillHudObjective(HudObjective into)
        {
            base.FillHudObjective(into);
            var local = NetworkPlayer.Local;
            if (!local || !local.IsInWorld)
            {
                hudHelped = false;
                return;
            }
            float h = local.ModeHelp;
            hudHelped = hudHelped ? h > HudHelpOff : h >= HudHelpOn;
            if (hudHelped) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.combat.catchup"));
        }

        /// <summary>The catch-up chip shows from this much help and goes below the second.</summary>
        const float HudHelpOn = 0.35f, HudHelpOff = 0.2f;

        // Zone F: the power-up in hand - forward ({Fire}) and, for one aimed at a car, back ({FireBack}) - lit while
        // there is a car to hit; a "?" turning over as it is taken. Then a shield, mirror or ghost running down.
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            base.FillHudSlots(local, into);
            if (!local || !local.IsInWorld) return;
            var type = Weapons.FromName(local.Badge);
            var second = Weapons.SpareFromName(local.Badge);
            if (type != hudHeld)
            {
                // Only a power-up just taken turns over: one swapped in (Q) or moved up from the spare slot is known.
                bool known = type == hudSpare && type != WeaponType.None;
                if (type != WeaponType.None && !known) hudHeldAt = Time.time;
                hudHeld = type;
            }
            hudSpare = second;
            if (type != WeaponType.None)
            {
                bool revealing = Time.time - hudHeldAt < RevealSeconds;
                var icon = revealing ? HudIcon.PowerUp : Weapons.Icon(type);
                string name = revealing ? "item.mystery" : Weapons.NameKey(type);
                var forward = HudSlot.Make(icon, "Fire", name);
                forward.Lit = !revealing && HasTarget(local, type, false);
                bool bothWays = !revealing && Weapons.AimsBothWays(type);
                if (bothWays) forward.Aim = 1;
                into.Add(forward);
                if (Weapons.AimsBothWays(type))
                {
                    var back = HudSlot.Make(icon, "FireBack", name);
                    back.Lit = !revealing && HasTarget(local, type, true);
                    if (bothWays) back.Aim = -1;
                    into.Add(back);
                }
            }
            if (second != WeaponType.None)
            {
                // The spare: what Q swaps into the hand.
                var swap = HudSlot.Make(Weapons.Icon(second), "SwapItem", Weapons.NameKey(second));
                into.Add(swap);
            }
            if (!net) return;
            var guard = net.Protection(local.NetworkObjectId, out float left);
            if (guard == WeaponType.None) return;
            var ring = HudSlot.Make(Weapons.Icon(guard), null, Weapons.NameKey(guard));
            ring.Cooldown = left;
            into.Add(ring);
        }

        // Under the slots, while a power-up is in hand: what it does and which key does it ("item.rocket.hint", the keys
        // drawn as the device in use has them). The race's own hint (back on track) comes first.
        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            base.FillHudPersonal(local, into);
            if (!local || !local.IsInWorld || !into.Hint.IsEmpty || into.Done) return;
            var type = Weapons.FromName(local.Badge);
            if (type == WeaponType.None || type != hudHeld || Time.time - hudHeldAt < RevealSeconds) return;
            into.Hint = new HudText(Weapons.HintKey(type));
        }

        // Something to hit that way: the car the host would aim it at (a rocket flies anyway).
        static bool HasTarget(NetworkPlayer local, WeaponType type, bool backward)
        {
            if (!Weapons.NeedsTarget(type, out float range, out float cone)) return true;
            Vector3 forward = Vector3.ProjectOnPlane(local.transform.forward, Vector3.up);
            return CombatRaceNet.FindTarget(NetworkPlayer.All, local, backward ? -forward : forward, range, cone);
        }

        // The middle: an EMP's scrambled controls first, then a rocket locked on (what to do about it, holding a shield,
        // a mirror or a ghost), then gunfire; otherwise the race's own (wrong way, final lap).
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local || !local.IsInWorld) return base.HudCenter(local);
            if (local.ScrambledFor > 0f)
                return (new HudText("hud.combat.emp"), new HudText("hud.combat.emp.sub", Mathf.Ceil(local.ScrambledFor)));
            if (net && net.LockDistance >= 0f)
            {
                var held = Weapons.FromName(local.Badge);
                var sub = held switch
                {
                    WeaponType.Shield => new HudText("hud.combat.lock.shield"),
                    WeaponType.Mirror => new HudText("hud.combat.lock.mirror"),
                    WeaponType.Ghost => new HudText("hud.combat.lock.ghost"),
                    _ => new HudText(net.LockFromBehind ? "hud.combat.lock.behind" : "hud.combat.lock.front", Mathf.Round(net.LockDistance)),
                };
                return (new HudText(net.LockLeader ? "hud.combat.leaderlock" : "hud.combat.locked"), sub);
            }
            if (net && net.UnderFire) return (new HudText("hud.combat.underfire"), default);
            return base.HudCenter(local);
        }

        // ================= The round (host) =================

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            clock += deltaTime;
            if (Players == null) return;
            if (clock >= helpAt)
            {
                helpAt = clock + HelpInterval;
                UpdateHelp();
            }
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
                    // Back sooner with a car that is behind coming up to it (the pack ahead empties a row for it), and
                    // then more likely a "?" box: what the catch-up is in.
                    float near = HelpNear(box.position);
                    if (clock < box.takenAt + CombatCatchUp.Respawn(near)) continue;
                    box.active = true;
                    box.type = Weapons.Pick(Random.value);
                    box.mystery = Random.value < CombatCatchUp.Mystery(near);
                    if (net) net.SetPickup(i, true, Shown(box));
                    continue;
                }
                foreach (var p in Players)
                {
                    if (!p || !p.IsInWorld || (Held(p) != WeaponType.None && Spare(p) != WeaponType.None)) continue;
                    float h = CatchUpOf(p);
                    if (Blasts.BodyDistance(p, box.position) > Weapons.PickupReach + CombatCatchUp.ReachBonus * h) continue;
                    ranks ??= Ranks();
                    // A box showing its power-up gives exactly that. A "?" box decides only now - and the further back
                    // the car that takes it, the likelier it holds one of the strong ones (the catch-up); alone at the
                    // back, never a drop with nobody behind to strike.
                    var gets = box.mystery
                        ? Weapons.CatchUp(Weapons.Pick(Random.value), CombatCatchUp.ItemHelp(h, ranks.GetValueOrDefault(p)),
                            h > 0f && AloneAtTheBack(p), Random.value, Random.value)
                        : box.type;
                    if (Held(p) == WeaponType.None)
                    {
                        held[p] = gets;
                        heldSince[p] = clock;
                    }
                    else spare[p] = gets;
                    ShowHeld(p);
                    box.active = false;
                    box.takenAt = clock;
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

        WeaponType Spare(NetworkPlayer p) => spare.TryGetValue(p, out var t) ? t : WeaponType.None;

        /// <summary>Both slots into the car's badge (what every machine shows: the kit on the car, the HUD).</summary>
        void ShowHeld(NetworkPlayer p) => p.SetBadge(Weapons.Badge(Held(p), Spare(p)));

        /// <summary>Host: <paramref name="player"/> swaps the power-up in hand with its spare (Q).</summary>
        public void OnSwap(NetworkPlayer player)
        {
            if (!player || !player.IsInWorld || Players == null) return;
            var hand = Held(player);
            var second = Spare(player);
            if (hand == WeaponType.None || second == WeaponType.None) return;
            held[player] = second;
            spare[player] = hand;
            heldSince[player] = clock;
            ShowHeld(player);
        }

        bool Shielded(NetworkPlayer p) => shieldUntil.TryGetValue(p, out float until) && clock < until;

        /// <summary>A ghost: through the cars, nothing that strikes touches it.</summary>
        bool Ghosted(NetworkPlayer p) => ghostUntil.TryGetValue(p, out float until) && clock < until;

        /// <summary>A mirror up: rockets turn back for whoever sent them (an EMP and a boost theft too).</summary>
        bool Mirrored(NetworkPlayer p) => mirrorUntil.TryGetValue(p, out float until) && clock < until;

        /// <summary>Nothing that strikes gets through: a shield, or a ghost.</summary>
        bool Untouchable(NetworkPlayer p) => Shielded(p) || Ghosted(p);

        // ================= Firing (host: a player's RPC or a bot) =================

        /// <summary>Host: <paramref name="player"/> uses what it holds, forward or (<paramref name="backward"/>) behind.</summary>
        public void OnFire(NetworkPlayer player, bool backward)
        {
            if (!player || !player.IsInWorld || !player.InputEnabled || Players == null) return;
            var type = Held(player);
            if (type == WeaponType.None) return;
            // The spare moves into the hand.
            held[player] = Spare(player);
            spare[player] = WeaponType.None;
            heldSince[player] = clock;
            ShowHeld(player);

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
                    if (net) net.Drop(drop.id, type, spot + normal * 0.03f, lie, player.NetworkObjectId);
                    break;
                }
                case WeaponType.Emp:
                {
                    var target = FindTarget(player, aim, Weapons.EmpRange, Weapons.EmpCone);
                    // A mirror turns it on the one who sent it (and keeps it off the mirrored car even when the sender
                    // is shielded or a ghost itself - then it strikes nobody).
                    if (target && Mirrored(target))
                    {
                        bool back = !Untouchable(player);
                        if (back) player.Scramble(Weapons.EmpTime, shuffleKeys: true);
                        if (net) net.Emp(target.NetworkObjectId, player.NetworkObjectId, false, back, player.NetworkObjectId);
                        break;
                    }
                    bool struck = target && !Untouchable(target);
                    if (struck)
                    {
                        target.Scramble(Weapons.EmpTime * CombatCatchUp.HitScale(CatchUpOf(target)), shuffleKeys: true);
                        Hit(player, target);
                    }
                    if (net) net.Emp(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, backward, struck, player.NetworkObjectId);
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
                case WeaponType.Teleport:
                {
                    // Locked on the car ahead (or behind) in reach; a shield turns it away, and with nobody there it
                    // fizzles.
                    var target = FindTarget(player, aim, Weapons.TeleportRange, Weapons.TeleportCone);
                    bool swapped = target && !Untouchable(target) && !Mirrored(target) && !target.TeleportPending && !player.TeleportPending;
                    if (swapped) SwapPlaces(player, target);
                    if (net) net.Teleport(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, swapped);
                    break;
                }
                case WeaponType.Leader:
                {
                    // Up and away whichever way it was fired, then round for the leader, wherever on the track.
                    var leader = Leader(player);
                    Fire(player, type, (aim + Vector3.up * 0.25f).normalized, Weapons.LeaderSpeed, leader);
                    break;
                }
                case WeaponType.Hook:
                {
                    var target = FindTarget(player, aim, Weapons.HookRange, Weapons.HookCone);
                    bool caught = target && !Untouchable(target) && !Mirrored(target);
                    if (caught)
                    {
                        Vector3 to = Flat(target.transform.position - t.position);
                        if (!backward)
                        {
                            // Forward: reeled in toward it (harder the further it was), and it is dragged back.
                            float pull = Mathf.Min(Weapons.HookPull, to.magnitude * 0.3f + 4f);
                            player.Knock(to.normalized * pull + Vector3.up * 0.5f, 0f);
                            KnockHit(target, -to.normalized * 2f, 0f, Weapons.HookDrag);
                        }
                        else
                        {
                            // Backward: the car behind is held back hard; the user loses nothing.
                            KnockHit(target, to.normalized * 3f, 0f, Weapons.HookDrag - 0.12f);
                        }
                        target.PlayHitEverywhere(CombatRaceNet.AimPoint(target), 5f);
                        Hit(player, target);
                    }
                    if (net) net.Hook(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, backward, caught);
                    break;
                }
                case WeaponType.Ghost:
                    ghostUntil[player] = clock + Weapons.GhostTime;
                    if (net) net.Ghost(player.NetworkObjectId, Weapons.GhostTime);
                    break;
                case WeaponType.Mirror:
                    mirrorUntil[player] = clock + Weapons.MirrorTime;
                    if (net) net.Mirror(player.NetworkObjectId, Weapons.MirrorTime);
                    break;
                case WeaponType.Smoke:
                case WeaponType.FakeBox:
                {
                    // Behind the car like a mine: the cloud's middle well back, the box a few metres back.
                    float back = type == WeaponType.Smoke ? Weapons.SmokeRadius * 0.6f + 3f : 4.5f;
                    Vector3 spot = t.position - forward * back;
                    if (CombatRaceNet.GroundBelow(spot + Vector3.up * 2f, 6f, out float ground)) spot.y = ground;
                    var drop = new Drop { id = nextId++, kind = type, position = spot, owner = player, lastHit = new Dictionary<NetworkPlayer, float>() };
                    drops.Add(drop);
                    if (net) net.Drop(drop.id, type, spot + Vector3.up * (type == WeaponType.FakeBox ? 1.3f : 0.03f), Quaternion.Euler(0f, t.eulerAngles.y, 0f),
                        player.NetworkObjectId);
                    break;
                }
                case WeaponType.Jump:
                    // Up, keeping its speed: over what lies in the road.
                    player.Knock(Vector3.up * Weapons.JumpUp + forward * 1.5f, 0f);
                    if (net) net.Jump(player.NetworkObjectId);
                    break;
                case WeaponType.BoostThief:
                {
                    var target = FindTarget(player, aim, Weapons.ThiefRange, Weapons.ThiefCone);
                    if (!target || Untouchable(target))
                    {
                        if (net) net.Thief(player.NetworkObjectId, target ? target.NetworkObjectId : ulong.MaxValue, false, player.NetworkObjectId);
                        break;
                    }
                    // A mirror turns the theft round: the thief's own tank goes to the other.
                    var from = Mirrored(target) ? player : target;
                    var into = Mirrored(target) ? target : player;
                    float taken = Mathf.Clamp01(from.BoostNormalized);
                    from.AddBoost(-1f);
                    into.AddBoost(Mathf.Max(0.25f, taken));
                    if (net) net.Thief(into.NetworkObjectId, from.NetworkObjectId, true, player.NetworkObjectId);
                    break;
                }
            }
        }

        /// <summary>
        /// The car the leader missile goes for: the race's leader - or, fired by the leader, the second car. Followed as
        /// the order changes on the way (<see cref="TickProjectiles"/>).
        /// </summary>
        NetworkPlayer Leader(NetworkPlayer shooter)
        {
            NetworkPlayer best = null;
            float bestRank = float.MaxValue;
            foreach (var (p, rank) in Ranks())
            {
                if (!p || p == shooter || !p.IsInWorld || rank >= bestRank) continue;
                best = p;
                bestRank = rank;
            }
            return best;
        }

        /// <summary>
        /// The teleport: <paramref name="a"/> and <paramref name="b"/> trade places - each where the other was, facing the
        /// way the other faced, keeping its own speed along its new heading - and their places in the race with them.
        /// </summary>
        void SwapPlaces(NetworkPlayer a, NetworkPlayer b)
        {
            Vector3 pa = a.transform.position, pb = b.transform.position;
            var ra = ArenaKit.Flat(a.transform.forward);
            var rb = ArenaKit.Flat(b.transform.forward);
            float sa = a.Car ? Mathf.Max(0f, a.Car.ForwardSpeed) : 0f, sb = b.Car ? Mathf.Max(0f, b.Car.ForwardSpeed) : 0f;
            a.Teleport(pb + Vector3.up * 0.3f, rb);
            b.Teleport(pa + Vector3.up * 0.3f, ra);
            // The teleport stops a car dead; its speed given back along the way it now faces.
            a.Knock(rb * Vector3.forward * sa, 0f);
            b.Knock(ra * Vector3.forward * sb, 0f);
            SwapProgress(a, b);
        }

        void Fire(NetworkPlayer owner, WeaponType kind, Vector3 direction, float speed, NetworkPlayer target, bool turned = false)
        {
            Vector3 start = owner.transform.position + direction * 3.2f + Vector3.up * Weapons.FlyHeight;
            var shot = new Projectile { id = nextId++, kind = kind, position = start, start = start, velocity = direction * speed, owner = owner, target = target };
            projectiles.Add(shot);
            if (net) net.Launch(shot.id, kind, start, shot.velocity, target ? target.NetworkObjectId : ulong.MaxValue, owner.NetworkObjectId, turned);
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
                bool leaderMissile = shot.kind == WeaponType.Leader;
                // The leader missile follows the lead as it changes hands.
                if (leaderMissile && shot.age > 0.4f)
                {
                    var leader = Leader(shot.owner);
                    if (leader != shot.target && net) net.Retarget(shot.id, leader ? leader.NetworkObjectId : ulong.MaxValue);
                    shot.target = leader;
                }
                Vector3? aim = (shot.kind == WeaponType.Homing || leaderMissile) && shot.target ? CombatRaceNet.AimPoint(shot.target) : null;
                Vector3 from = shot.position;
                CombatRaceNet.Step(ref shot.position, ref shot.velocity, aim, dt, out bool hitWorld, out Vector3 hitPoint);
                // It flies over the rails and through the others for its one car.
                if (leaderMissile && hitWorld)
                {
                    shot.position = from + shot.velocity * dt;
                    hitWorld = false;
                }

                // Two rockets meeting in the air blow each other up.
                var rival = ShotAlong(shot, from, shot.position);
                if (rival != null)
                {
                    Vector3 meet = Vector3.Lerp(shot.position, rival.position, 0.5f);
                    if (LogShots) Debug.Log($"[CombatRace] {shot.kind} and {rival.kind} met in the air");
                    if (net)
                    {
                        net.Explode(shot.id, meet, 4.5f);
                        net.Explode(rival.id, meet, 4.5f);
                    }
                    int at = projectiles.IndexOf(rival);
                    projectiles.RemoveAt(i);
                    projectiles.Remove(rival);
                    if (at < i) i--;
                    continue;
                }

                var struck = CarAlong(from, shot.position, shot.owner, shot.age);
                if (leaderMissile && struck != shot.target) struck = null;
                float life = leaderMissile ? Weapons.LeaderLife : shot.kind == WeaponType.Homing ? Weapons.HomingLife : Weapons.RocketLife;
                if (!struck && !hitWorld && shot.age < life) continue;

                // A mirror: the rocket turns back, now chasing the one who sent it.
                if (struck && Mirrored(struck) && shot.owner && shot.owner != struck)
                {
                    if (net) net.RemoveShot(shot.id);
                    projectiles.RemoveAt(i);
                    Vector3 back = Flat(shot.owner.transform.position - struck.transform.position).normalized;
                    Fire(struck, WeaponType.Homing, back.sqrMagnitude > 0.01f ? back : -shot.velocity.normalized, Weapons.HomingSpeed, shot.owner, turned: true);
                    continue;
                }

                // Struck: where the rocket met the body.
                Vector3 point = struck ? Blasts.HullPoint(struck, shot.position) : hitWorld ? hitPoint : shot.position;
                if (LogShots)
                    Debug.Log($"[CombatRace] {shot.kind} {(struck ? "hit " + struck.DisplayName : hitWorld ? "hit the world" : "spent")} " +
                              $"after {shot.age:F2} s, {Vector3.Distance(point, shot.start):F0} m");
                Blast(point, struck, shot.velocity, shot.kind == WeaponType.Homing ? 0.85f : 1f);
                if (struck && !Untouchable(struck)) Hit(shot.owner, struck);
                // The leader missile: the lead's car is thrown and loses most of its speed.
                if (leaderMissile && struck && !Untouchable(struck)) KnockHit(struck, Vector3.up * 5f, RandomSign() * 2f, 0.25f);
                if (net) net.Explode(shot.id, point, struck ? 6f : 4.5f);
                projectiles.RemoveAt(i);
            }
        }

        /// <summary>Another rocket in flight (not one just fired, not a sibling of the same car) close to the stretch flown this step.</summary>
        Projectile ShotAlong(Projectile shot, Vector3 from, Vector3 to)
        {
            if (shot.age < 0.25f) return null;
            Vector3 d = to - from;
            float length = d.magnitude;
            Vector3 dir = length > 1e-4f ? d / length : Vector3.forward;
            foreach (var other in projectiles)
            {
                if (other == shot || other.age < 0.25f || other.owner == shot.owner) continue;
                float along = Mathf.Clamp(Vector3.Dot(other.position - from, dir), 0f, length);
                if ((from + dir * along - other.position).sqrMagnitude <= Weapons.ShotCollideReach * Weapons.ShotCollideReach) return other;
            }
            return null;
        }

        /// <summary>
        /// The rocket a gun burst would hit before any car: the nearest one in flight (another car's) in the line of fire.
        /// The same test the shooter's screen draws its tracers by (<see cref="CombatRaceNet"/>).
        /// </summary>
        Projectile ShotInSights(NetworkPlayer shooter, Vector3 aim)
        {
            Projectile best = null;
            float bestDistance = Weapons.GunRange;
            Vector3 origin = shooter.transform.position;
            foreach (var shot in projectiles)
            {
                if (shot.owner == shooter) continue;
                Vector3 to = shot.position - origin;
                float d = to.magnitude;
                if (d >= bestDistance || Vector3.Angle(aim, Flat(to)) > Weapons.GunCone) continue;
                best = shot;
                bestDistance = d;
            }
            return best;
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
                if (!p || !p.IsInWorld || (p == owner && age < 0.6f) || Ghosted(p)) continue;
                // Where the flight passes the body closest: the point of the flight nearest the car's middle, then the
                // point of the flight nearest the body there (a long car is met at its nose, a tall one at its roof).
                Vector3 c = CombatRaceNet.AimPoint(p);
                float along = Mathf.Clamp(Vector3.Dot(c - from, dir), 0f, length);
                along = Mathf.Clamp(Vector3.Dot(Blasts.HullPoint(p, from + dir * along) - from, dir), 0f, length);
                if (Blasts.BodyDistance(p, from + dir * along) > Weapons.ProjectileReach) continue;
                if (along < bestAlong)
                {
                    best = p;
                    bestAlong = along;
                }
            }
            return best;
        }

        /// <summary>
        /// A rocket bursting: the car struck takes it full where the rocket met its hull, others close by a share from
        /// the burst; up, along and spun by where it struck (<see cref="Blasts"/>).
        /// </summary>
        void Blast(Vector3 point, NetworkPlayer struck, Vector3 travel, float strength)
        {
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld) continue;
                float share = p == struck ? 1f : 1f - Blasts.BodyDistance(p, point) / Weapons.SplashReach;
                if (share <= 0f) continue;
                share *= strength;
                if (Untouchable(p)) continue;
                // The struck car: from where the rocket came in, so it meets the side of the hull it flew at.
                Vector3 from = p == struck && travel.sqrMagnitude > 0.01f ? point - travel.normalized * 2.5f : point;
                Strike(p, from, 6f * share, 7f * share, Mathf.Lerp(1f, 0.5f, share), p == struck ? travel : null);
                p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 8f + 14f * share);
            }
        }

        void TickDrops(float dt)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var drop = drops[i];
                drop.age += dt;
                bool mine = drop.kind == WeaponType.Mine || drop.kind == WeaponType.FakeBox; // a fake box goes off like one
                bool smoke = drop.kind == WeaponType.Smoke;
                float life = drop.kind == WeaponType.FakeBox ? Weapons.FakeBoxLife : mine ? Weapons.MineLife
                    : smoke ? Weapons.SmokeLife : Weapons.OilLife;
                if (drop.age >= life)
                {
                    if (net) net.RemoveDrop(drop.id);
                    drops.RemoveAt(i);
                    continue;
                }
                if (mine && drop.age < Weapons.MineArm) continue;
                // Met by the body (its nose, its flank, its roof in the smoke), not by its middle.
                float reach = drop.kind == WeaponType.FakeBox ? Weapons.PickupReach : mine ? Weapons.MineReach
                    : smoke ? Weapons.SmokeReach : Weapons.OilReach;
                foreach (var p in Players)
                {
                    if (!p || !p.IsInWorld) continue;
                    bool inside = Blasts.BodyDistance(p, drop.position) <= reach;
                    // Its owner is spared until it has left it once; back in, it is fair game.
                    if (p == drop.owner && !drop.ownerClear)
                    {
                        if (!inside) drop.ownerClear = true;
                        continue;
                    }
                    if (!inside || Ghosted(p)) continue;
                    if (smoke)
                    {
                        // The blinding is each machine's own (CombatRaceNet); a bot, seeing nothing either, wavers.
                        if (p.IsBot && (!drop.lastHit.TryGetValue(p, out float seen) || clock - seen > 0.4f))
                        {
                            drop.lastHit[p] = clock;
                            p.Knock(Vector3.zero, RandomSign() * 0.4f, 0.97f);
                        }
                        continue;
                    }
                    if (mine)
                    {
                        if (!Shielded(p))
                        {
                            Strike(p, drop.position, 3f, 9f, 0.45f);
                            p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 18f);
                            Hit(drop.owner, p);
                        }
                        if (net) net.Explode(drop.id, drop.position + Vector3.up * 0.5f, 6f);
                        drops.RemoveAt(i);
                        break;
                    }
                    // Oil: every car crossing it spins out, once every couple of seconds.
                    if (drop.lastHit.TryGetValue(p, out float last) && clock - last < 2f) continue;
                    drop.lastHit[p] = clock;
                    if (!Shielded(p))
                    {
                        KnockHit(p, Vector3.zero, RandomSign() * 3.2f, 0.8f);
                        if (net) net.OilSpin(p.NetworkObjectId);
                        Hit(drop.owner, p);
                    }
                }
            }
        }

        // A gun round's knock on the car it hits: sideways (m/s) and round (rad/s), every GunTick.
        const float GunSideKick = 1.5f, GunYawKick = 0.6f;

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
                Vector3 aim = Flat(burst.shooter.transform.forward) * (burst.backward ? -1f : 1f);
                // A rocket in the line of fire takes the rounds first: a couple of them bring it down.
                var shot = ShotInSights(burst.shooter, aim);
                if (shot != null)
                {
                    if (--shot.hp > 0) continue;
                    if (LogShots) Debug.Log($"[CombatRace] {shot.kind} shot down by {burst.shooter.DisplayName}");
                    if (net) net.Explode(shot.id, shot.position, 3.5f);
                    projectiles.Remove(shot);
                    continue;
                }
                var target = burst.target;
                if (!target || !target.IsInWorld || Untouchable(target)) continue;
                Vector3 to = Flat(target.transform.position - burst.shooter.transform.position);
                if (to.magnitude > Weapons.GunRange || Vector3.Angle(aim, to) > Weapons.GunCone * 1.5f) continue;
                // Each round knocks it sideways, the other way each time (a clear left-right shimmy under fire, not
                // pushes that cancel out), and takes a bit of its speed.
                float swing = burst.ticks % 2 == 0 ? 1f : -1f;
                Vector3 side = Flat(target.transform.right) * (swing * GunSideKick);
                KnockHit(target, side, swing * GunYawKick, 0.982f);
                if (burst.ticks % 4 == 0) target.PlayHitEverywhere(CombatRaceNet.AimPoint(target) + Random.insideUnitSphere * 0.8f, 6f);
            }
        }

        void Shockwave(NetworkPlayer source)
        {
            Vector3 centre = source.transform.position;
            foreach (var p in Players)
            {
                if (!p || p == source || !p.IsInWorld || Untouchable(p)) continue;
                float d = Blasts.BodyDistance(p, centre);
                if (d > Weapons.ShockReach) continue;
                float share = 1f - d / Weapons.ShockReach;
                Strike(p, centre, 14f * share, 4f * share, Mathf.Lerp(1f, 0.85f, share));
                p.PlayHitEverywhere(CombatRaceNet.AimPoint(p), 8f + 8f * share);
                Hit(source, p);
            }
            if (net) net.Shock(centre, source ? source.NetworkObjectId : ulong.MaxValue);
        }

        void ClearWeapons()
        {
            projectiles.Clear();
            drops.Clear();
            bursts.Clear();
            held.Clear();
            spare.Clear();
            heldSince.Clear();
            shieldUntil.Clear();
            ghostUntil.Clear();
            mirrorUntil.Clear();
            botThinkAt.Clear();
        }

        // ================= Bots (host) =================

        /// <summary>
        /// The race's line, and on it: round any mine or slick ahead (a bot used to drive into every one), and with empty
        /// hands, through the box worth most to it in the row coming up (<see cref="BoxValue"/>).
        /// </summary>
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            var goal = base.GetBotGoal(bot);
            // Off the line (driving back to a missed gate) or standing: as the race says.
            if (!goal.Active || goal.Speed < 12f) return goal;
            var t = bot.transform;
            Vector3 forward = Flat(t.forward).normalized, right = Vector3.Cross(Vector3.up, forward);
            Vector3 position = t.position;

            // The nearest drop in its lane: aim beside it, on the side away from it.
            Drop threat = null;
            float threatAlong = float.MaxValue, threatAcross = 0f;
            foreach (var drop in drops)
            {
                if (drop.owner == bot && !drop.ownerClear) continue;
                Vector3 to = drop.position - position;
                float along = Vector3.Dot(to, forward), across = Vector3.Dot(to, right);
                float radius = drop.kind == WeaponType.Mine ? Weapons.MineRadius : Weapons.OilRadius;
                if (along < 2f || along > 32f || Mathf.Abs(across) > radius + 2.2f || Mathf.Abs(to.y) > 4f || along >= threatAlong) continue;
                threat = drop;
                threatAlong = along;
                threatAcross = across;
            }
            if (threat != null)
            {
                float radius = threat.kind == WeaponType.Mine ? Weapons.MineRadius : Weapons.OilRadius;
                float side = threatAcross >= 0f ? -1f : 1f;
                goal.Target = threat.position + right * side * (radius + 2.6f) + forward * 4f;
                goal.Boost = false;
                return goal;
            }

            var held = Held(bot);
            if (held != WeaponType.None)
            {
                // A shot that has to be aimed: on a straight, onto the line of a car ahead (then it fires). A shockwave:
                // up close to the nearest car ahead. The bends are for the road.
                bool aimed = held is WeaponType.Rocket or WeaponType.Gun or WeaponType.Emp;
                bool shock = held == WeaponType.Shockwave;
                if ((aimed || shock) && botTurn.GetValueOrDefault(bot) < 25f)
                {
                    float reach = shock ? 25f : 60f, nearest = float.MaxValue;
                    NetworkPlayer mark = null;
                    foreach (var p in Players)
                    {
                        if (!p || p == bot || !p.IsInWorld) continue;
                        Vector3 to = Flat(p.transform.position - position);
                        float along = Vector3.Dot(to, forward);
                        if (along < (shock ? 2f : 10f) || along > reach || Vector3.Angle(forward, to) > 25f || along >= nearest) continue;
                        nearest = along;
                        mark = p;
                    }
                    if (mark)
                    {
                        goal.Target = Intercept(bot, mark, 1.2f);
                        if (aimed) goal.Boost = false;
                        else goal.Speed += 4f;
                    }
                }
                return goal;
            }
            float rank = -1f;
            Pickup bestBox = null;
            float bestScore = float.MinValue;
            foreach (var box in pickups)
            {
                if (!box.active) continue;
                Vector3 to = box.position - position;
                float along = Vector3.Dot(to, forward), across = Vector3.Dot(to, right);
                if (along < 4f || along > 32f || Mathf.Abs(across) > 7.5f || Mathf.Abs(to.y) > 4f) continue;
                if (rank < 0f) rank = Ranks().GetValueOrDefault(bot);
                float score = BoxValue(box, rank) - Mathf.Abs(across) * 0.12f;
                if (score <= bestScore) continue;
                bestScore = score;
                bestBox = box;
            }
            if (bestBox != null) goal.Target = bestBox.position;
            return goal;
        }

        /// <summary>
        /// What a box is worth to a bot at <paramref name="rank"/> (0 leading .. 1 last): in front, what guards the lead
        /// (a shield, a mine or oil to drop behind); at the back, the "?" boxes (the catch-up is in them) and what
        /// strikes the cars ahead; in between, a bit of both.
        /// </summary>
        static float BoxValue(Pickup box, float rank)
        {
            if (box.mystery) return Mathf.Lerp(0.4f, 1.3f, rank);
            float attack = box.type switch
            {
                WeaponType.Homing => 1f, WeaponType.Rocket => 0.8f, WeaponType.Emp => 0.8f, WeaponType.Gun => 0.7f,
                WeaponType.Nitro => 0.7f, WeaponType.Shockwave => 0.5f, WeaponType.Teleport => 1f, WeaponType.Leader => 1.2f,
                WeaponType.Hook => 0.9f, WeaponType.BoostThief => 0.7f, WeaponType.Jump => 0.4f, _ => 0.2f,
            };
            float defend = box.type switch
            {
                WeaponType.Shield => 1f, WeaponType.Mine => 0.9f, WeaponType.Oil => 0.8f, WeaponType.Shockwave => 0.5f,
                WeaponType.Nitro => 0.6f, WeaponType.Mirror => 1f, WeaponType.Ghost => 0.9f, WeaponType.FakeBox => 0.8f,
                WeaponType.Smoke => 0.7f, WeaponType.Jump => 0.5f, _ => 0.3f,
            };
            return Mathf.Lerp(defend, attack, rank);
        }

        /// <summary>A car put back at a gate is never set down on a mine or a slick.</summary>
        protected override bool SpotTaken(NetworkPlayer player, Vector3 spot)
        {
            if (base.SpotTaken(player, spot)) return true;
            foreach (var drop in drops)
            {
                if (drop.kind == WeaponType.Smoke) continue;
                float radius = drop.kind == WeaponType.Mine || drop.kind == WeaponType.FakeBox ? Weapons.MineRadius : Weapons.OilRadius;
                if (Flat(drop.position - spot).sqrMagnitude < (radius + 2.5f) * (radius + 2.5f) && Mathf.Abs(drop.position.y - spot.y) < 4f) return true;
            }
            return false;
        }

        /// <summary>
        /// A bot's power-up, used when it pays: what strikes ahead when a car is in reach (forward first, behind if only
        /// one is there), the shield kept until something is actually coming, drops laid when a car is right behind on its
        /// line, nitro on a straight. Held too long with nothing to use it on, it goes anyway (a full hand takes no box).
        /// </summary>
        void ThinkBot(NetworkPlayer bot)
        {
            var type = Held(bot);
            if (type == WeaponType.None) return;
            if (botThinkAt.TryGetValue(bot, out float at) && clock < at) return;
            botThinkAt[bot] = clock + Random.Range(0.25f, 0.55f);

            Vector3 forward = Flat(bot.transform.forward);
            float holding = clock - heldSince.GetValueOrDefault(bot, clock);
            float turn = BotTurnAhead(bot);
            bool straight = turn < 25f;
            bool fire = false, backward = false;
            switch (type)
            {
                case WeaponType.Rocket:
                    // Straight rockets fly straight: only down a straight at a car nearly dead ahead (or behind).
                    if (straight && FindTarget(bot, forward, 60f, 10f)) fire = true;
                    else if (FindTarget(bot, -forward, 30f, 10f)) fire = backward = true;
                    else if (holding > 14f)
                    {
                        if (FindTarget(bot, forward, 110f, 20f)) fire = true;
                        else if (FindTarget(bot, -forward, 50f, 25f)) fire = backward = true;
                        else fire = holding > 25f && straight;
                    }
                    break;
                case WeaponType.Homing:
                    if (FindTarget(bot, forward, Weapons.HomingRange, Weapons.HomingCone)) fire = true;
                    else if (FindTarget(bot, -forward, 60f, Weapons.HomingCone)) fire = backward = true;
                    else fire = holding > 25f;
                    break;
                case WeaponType.Gun:
                    if (FindTarget(bot, forward, 50f, Weapons.GunCone)) fire = true;
                    else if (FindTarget(bot, -forward, 35f, Weapons.GunCone)) fire = backward = true;
                    else if (holding > 20f) fire = backward = FindTarget(bot, -forward, Weapons.GunRange, Weapons.GunCone);
                    break;
                case WeaponType.Mine:
                case WeaponType.Oil:
                    // Someone close behind, in the lane the drop lands in - or, long held, laid on the racing line anyway.
                    fire = CloseBehindOnLine(bot) || (holding > 12f && straight);
                    break;
                case WeaponType.Shockwave:
                    fire = FindTarget(bot, forward, 11f, 180f) || holding > 20f;
                    break;
                case WeaponType.Nitro:
                    // A kick of speed into a bend only throws it into the rails; and a tank still full wastes the refill.
                    fire = bot.Car && bot.Car.ForwardSpeed > 15f && holding > 1.5f && turn < 15f
                           && (bot.Car.BoostNormalized < 0.5f || holding > 8f);
                    break;
                case WeaponType.Shield:
                    // Kept until it is needed: it lasts a few seconds, and only stops what is on its way.
                    fire = Threatened(bot) || holding > 35f;
                    break;
                case WeaponType.Emp:
                    if (FindTarget(bot, forward, 60f, Weapons.EmpCone)) fire = true;
                    else if (FindTarget(bot, -forward, 40f, Weapons.EmpCone)) fire = backward = true;
                    else if (holding > 20f) fire = backward = FindTarget(bot, -forward, Weapons.EmpRange, Weapons.EmpCone);
                    break;
                case WeaponType.Teleport:
                {
                    // Only ever forward (swapping with a car behind gives the place away): as far up the road as it
                    // reaches, and not into a bend (the car comes out facing the other's way at its own speed). A homing
                    // rocket about to hit can be left behind by swapping too.
                    var ahead = FindTarget(bot, forward, Weapons.TeleportRange, Weapons.TeleportCone);
                    if (ahead && (straight || Threatened(bot)))
                        fire = Vector3.Distance(ahead.transform.position, bot.transform.position) > 25f || holding > 10f || Threatened(bot);
                    break;
                }
                case WeaponType.Leader:
                    // At once - unless the bot leads itself and the second car is right on its tail (a hit there
                    // would only be in its own way).
                    fire = holding > 0.6f;
                    if (fire && Ranks().GetValueOrDefault(bot, 1f) <= 0f)
                    {
                        var second = Leader(bot);
                        if (second && Vector3.Distance(second.transform.position, bot.transform.position) < Weapons.SplashRadius + 4f)
                            fire = holding > 15f;
                    }
                    break;
                case WeaponType.Hook:
                {
                    // Reeled in on a straight at a car a good way ahead; a car close behind held back.
                    var ahead = FindTarget(bot, forward, Weapons.HookRange, Weapons.HookCone);
                    if (ahead && straight && Vector3.Distance(ahead.transform.position, bot.transform.position) > 14f) fire = true;
                    else if (FindTarget(bot, -forward, 25f, Weapons.HookCone)) fire = backward = true;
                    else fire = holding > 20f && ahead;
                    break;
                }
                case WeaponType.Ghost:
                    // Through what is coming, or through a pack in the way.
                    fire = Threatened(bot) || FindTarget(bot, forward, 10f, 30f) || holding > 25f;
                    break;
                case WeaponType.Mirror:
                    fire = Threatened(bot) || holding > 35f;
                    break;
                case WeaponType.Smoke:
                case WeaponType.FakeBox:
                    fire = CloseBehindOnLine(bot) || (holding > 12f && straight);
                    break;
                case WeaponType.Jump:
                    // Over a drop lying on its line just ahead, or a car blocking it; long held, for the fun of it.
                    fire = HazardAhead(bot) || (holding > 15f && straight);
                    break;
                case WeaponType.BoostThief:
                {
                    var ahead = FindTarget(bot, forward, Weapons.ThiefRange, Weapons.ThiefCone);
                    var behind = FindTarget(bot, -forward, Weapons.ThiefRange * 0.6f, Weapons.ThiefCone);
                    if (ahead && ahead.BoostNormalized > 0.4f) fire = true;
                    else if (behind && behind.BoostNormalized > 0.4f) fire = backward = true;
                    else fire = holding > 15f && (ahead || behind);
                    if (fire && !ahead) backward = true;
                    break;
                }
            }
            if (fire) OnFire(bot, backward);
        }

        /// <summary>A mine, a slick or a fake box on the bot's line a few lengths ahead: something to jump.</summary>
        bool HazardAhead(NetworkPlayer bot)
        {
            Vector3 forward = Flat(bot.transform.forward).normalized;
            foreach (var drop in drops)
            {
                if (drop.kind == WeaponType.Smoke) continue;
                Vector3 to = drop.position - bot.transform.position;
                float along = Vector3.Dot(to, forward);
                if (along > 5f && along < 16f && Flat(to - forward * along).magnitude < 3f) return true;
            }
            return false;
        }

        /// <summary>A car a few lengths behind the bot and in its lane: a drop laid now lies in its way.</summary>
        bool CloseBehindOnLine(NetworkPlayer bot)
        {
            var t = bot.transform;
            foreach (var p in Players)
            {
                if (!p || p == bot || !p.IsInWorld) continue;
                Vector3 local = t.InverseTransformPoint(p.transform.position);
                if (local.z < -32f || local.z > -6f || Mathf.Abs(local.x) > 3.5f || Mathf.Abs(local.y) > 3f) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Something about to hit the bot that a shield would stop: a homing rocket locked on it a couple of seconds out,
        /// a straight one close and heading its way, a gun burst on it, or a mine it cannot steer round any more.
        /// </summary>
        bool Threatened(NetworkPlayer bot)
        {
            Vector3 c = CombatRaceNet.AimPoint(bot);
            Vector3 botVelocity = bot.Car ? bot.Car.Velocity : Vector3.zero;
            foreach (var shot in projectiles)
            {
                if (shot.owner == bot) continue;
                Vector3 to = c - shot.position;
                if (shot.target == bot)
                {
                    float closing = Vector3.Dot(shot.velocity - botVelocity, to.normalized);
                    if (to.magnitude / Mathf.Max(closing, 5f) < 2.5f) return true;
                    continue;
                }
                if (to.magnitude < 30f && Vector3.Angle(shot.velocity, to) < 15f) return true;
            }
            foreach (var burst in bursts)
                if (burst.target == bot && burst.shooter != bot) return true;
            Vector3 forward = Flat(bot.transform.forward).normalized;
            foreach (var drop in drops)
            {
                if ((drop.kind != WeaponType.Mine && drop.kind != WeaponType.FakeBox) || drop.owner == bot) continue;
                Vector3 to = drop.position - bot.transform.position;
                float along = Vector3.Dot(to, forward);
                if (along > 0f && along < 9f && Flat(to - forward * along).magnitude < Weapons.MineRadius + 0.5f) return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        static float RandomSign() => Random.value < 0.5f ? -1f : 1f;
    }
}
