using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Hot potato with cars: one car carries a bomb with a fuse and passes it on by hitting another car.
    /// When the fuse runs out the carrier explodes and is out; a new bomb goes to a random survivor.
    /// The carrier's car handles better (more grip, a sharper turn) so it can catch someone.
    /// The last car standing scores, or every survivor when the round's time is up: no fuse outlasts the round, so the
    /// last bomb goes off with it (and with too little time left for a fair one, no new bomb comes).
    /// A pass is a hit seen on the host (the two closing on each other within the carrier's hull, a little enlarged) or a
    /// crash between the two reported by either car's own machine: a guest sees its hit first, and the host sees the
    /// guest's car a little in the past. Leaning on a car or rolling into it does not pass; the one who just handed the
    /// bomb over cannot be given it straight back. The carrier may also throw the bomb (the horn) to the nearest car a
    /// short way ahead of it. The reset key puts a car back on its wheels where it is, now and then.
    /// A big round (<see cref="TwoBombsFrom"/> cars or more at the start) plays with two bombs at once, each its own
    /// hot potato: a car holds one at most, two carriers crashing swap nothing, and once few are left the second bomb
    /// is not replaced when it goes off.
    /// Played in one of four arenas built in code, a new one each time it comes up: the bomb factory
    /// (BombMode.Arena.cs), the scrapyard and the quarry (BombMode.Yards.cs), the metro station with its trains
    /// (BombMode.Arena.Metro.cs).
    /// </summary>
    public partial class BombMode : GameMode
    {
        [Tooltip("Seconds a new bomb's fuse lasts (random in this range).")]
        [SerializeField] Vector2 fuseSeconds = new(28f, 38f);
        [Tooltip("How far beyond the carrier's hull another car counts as touching it (on the host's view).")]
        [SerializeField] float passReach = 0.6f;
        [Tooltip("The new carrier cannot pass the bomb on at all for this long.")]
        [SerializeField] float passCooldown = 1f;
        [Tooltip("...and cannot hand it back to the car it came from for this long.")]
        [SerializeField] float passBackCooldown = 3.5f;
        [Tooltip("How fast (m/s) the two cars must be closing on each other for a touch on the host to pass the bomb.")]
        [SerializeField] float passMinClosing = 2.5f;
        [Tooltip("Seconds between two uses of the reset key, per car.")]
        [SerializeField] float resetCooldown = 8f;
        [SerializeField] float fallHeight = -5f;

        // Less of the round left than this when a bomb goes off: no new one (a fuse that short would be a coin toss).
        const float LastBombMinimum = 10f;
        // This many cars (or more) at the round's start: two bombs at once...
        const int TwoBombsFrom = 6;
        // ...and with fewer than this many left alive, the second bomb is not replaced once it has gone off.
        const int KeepExtraBombsFrom = 4;

        // The throw (the horn): to the nearest car ahead within this reach and this many degrees of the carrier's
        // heading; the thrower is kicked back a little, and cannot throw again for a few seconds.
        const float ThrowRange = 14f, ThrowCone = 35f, ThrowCooldown = 4f, ThrowRecoil = 4f, ThrowImpact = 8f;

        /// <summary>One lit bomb on the host: who holds it and how long its fuse has left.</summary>
        sealed class Bomb
        {
            public NetworkPlayer carrier;
            // Who handed it to the carrier (none for a fresh bomb): it cannot come straight back to them.
            public NetworkPlayer passedBy;
            public float fuse;
            public float lastPassTime;
        }

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float> lastReset = new();
        // Host: how many times each car passed the bomb on this round (for the match's titles).
        readonly Dictionary<NetworkPlayer, int> passes = new();
        // The bombs lit now (one, or two in a big round), each with its own carrier.
        readonly List<Bomb> bombs = new();
        // Host: whether each car's horn was down last Tick (a throw is the horn going down, not held) and when it last threw.
        readonly Dictionary<NetworkPlayer, bool> hornHeld = new();
        readonly Dictionary<NetworkPlayer, float> lastThrow = new();
        // How many bombs this round plays with (from the count at its start).
        int bombsWanted = 1;
        int startingPlayers;
        bool playing, bombsDone;

        public override string DisplayName => Loc.T("mode.bomb.name");
        public override ChaosKind Chaos => ChaosKind.Oil;

        // Warm and dusty: a hot industrial afternoon.
        public override ScreenGrade Grade => MapShown && Arena == MetroArena ? MetroGrade : new()
        {
            Temperature = 24f, Tint = 4f, Saturation = 8f, Contrast = 12f, Exposure = 0.05f, Vignette = 0.06f,
            Filter = new Color(1.05f, 0.97f, 0.9f),
        };
        public override string Instructions => Loc.T("mode.bomb.rules");

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || bombsDone || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in passes)
                if (p && count > 0) yield return ("feat.bomb.passes", "featunit.bomb.passes", p, count);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            bombs.Clear();
            bombsWanted = startingPlayers >= TwoBombsFrom ? 2 : 1;
            bombsDone = false;
            lastReset.Clear();
            passes.Clear();
            hornHeld.Clear();
            lastThrow.Clear();
            botPlans.Clear();
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            StartHazards();
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable() => NetworkPlayer.CarsCollided -= OnCarsCollided;

        /// <summary>The bomb <paramref name="player"/> holds, or null.</summary>
        Bomb Carrying(NetworkPlayer player)
        {
            if (!player) return null;
            foreach (var bomb in bombs)
                if (bomb.carrier == player) return bomb;
            return null;
        }

        // A crash reported between a carrier and another car passes its bomb (a crash is only reported when the two
        // closed fast enough to shove each other: a real hit). Two carriers crashing swap nothing.
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || bombs.Count == 0 || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            var victimBomb = Carrying(victim);
            var byBomb = Carrying(by);
            if (victimBomb != null && byBomb != null) return;
            var bomb = victimBomb ?? byBomb;
            if (bomb == null || Time.time - bomb.lastPassTime < passCooldown) return;
            var other = bomb == victimBomb ? by : victim;
            if (alive.Contains(other) && CanPassTo(bomb, other)) Pass(bomb, other);
        }

        // Not to a car holding a bomb of its own, and not straight back to the car that just handed this one over.
        bool CanPassTo(Bomb bomb, NetworkPlayer p) =>
            Carrying(p) == null && (p != bomb.passedBy || Time.time - bomb.lastPassTime >= passBackCooldown);

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            alive.RemoveAll(p => !p);
            bombs.RemoveAll(b => !b.carrier);

            foreach (var p in alive.ToList())
                if (p.transform.position.y < FallY && !p.TeleportPending) Eliminate(p, explode: false);
            if (playing) TickHazards();

            LightBombs();
            if (bombs.Count == 0) return;

            foreach (var bomb in bombs.ToList())
            {
                bomb.fuse -= deltaTime;
                if (bomb.fuse <= 0f)
                {
                    Eliminate(bomb.carrier, explode: true);
                    continue;
                }
                // The fuse left, in tenths of a second, for every machine's bomb over the car.
                int tenths = Mathf.CeilToInt(bomb.fuse * 10f);
                if (bomb.carrier.ModeValue != tenths) bomb.carrier.SetModeValue(tenths);
            }

            TickThrows();

            foreach (var bomb in bombs.ToList())
            {
                if (Time.time - bomb.lastPassTime < passCooldown) continue;
                var touched = Touching(bomb);
                if (touched) Pass(bomb, touched);
            }
        }

        // As many bombs lit as the round plays with (the second only while enough cars are left for it), each to a
        // random survivor holding none; with too little of the round left for a fair fuse no new one is lit, and with
        // none left burning the survivors have made it.
        void LightBombs()
        {
            int wanted = alive.Count >= KeepExtraBombsFrom ? bombsWanted : 1;
            while (bombs.Count < wanted)
            {
                var free = alive.Where(p => Carrying(p) == null).ToList();
                if (free.Count == 0) break;
                if (TimeRemaining < LastBombMinimum)
                {
                    if (bombs.Count == 0) bombsDone = true;
                    break;
                }
                GiveBomb(free[Random.Range(0, free.Count)]);
            }
        }

        static readonly Collider[] Near = new Collider[24];

        // The nearest other live car within reach of the carrier's hull that the two are closing on fast enough to call
        // it a hit (either one driving into the other), on the host's view.
        NetworkPlayer Touching(Bomb bomb)
        {
            var from = bomb.carrier;
            if (!from.Car) return null;
            // The whole body (roof and all), a little grown: a touch anywhere on it passes the bomb.
            var (middle, extents, rotation) = from.Car.BodyBox(passReach);
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, rotation, ~0, QueryTriggerInteraction.Ignore);
            Vector3 fromVelocity = from.Car ? from.Car.Velocity : Vector3.zero;
            NetworkPlayer nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var body = Near[i].attachedRigidbody;
                var p = body ? body.GetComponent<NetworkPlayer>() : null;
                if (!p || p == from || !alive.Contains(p) || !p.IsInWorld || !CanPassTo(bomb, p)) continue;
                Vector3 gap = p.transform.position - from.transform.position;
                gap.y = 0f;
                Vector3 closing = fromVelocity - (p.Car ? p.Car.Velocity : Vector3.zero);
                closing.y = 0f;
                if (gap.sqrMagnitude < 0.01f || Vector3.Dot(closing, gap.normalized) < passMinClosing) continue;
                float d = (p.transform.position - middle).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = p;
                }
            }
            return nearest;
        }

        void GiveBomb(NetworkPlayer player)
        {
            var bomb = new Bomb
            {
                // Never longer than the round: the last bomb goes off as the time runs out, whoever has it then.
                fuse = Mathf.Min(Random.Range(fuseSeconds.x, fuseSeconds.y), TimeRemaining),
                carrier = player,
                passedBy = null,
                lastPassTime = Time.time,
            };
            bombs.Add(bomb);
            player.SetBadge(Badge);
            player.SetHandlingBoost(true);
        }

        void Pass(Bomb bomb, NetworkPlayer to)
        {
            var from = bomb.carrier;
            from.SetBadge(string.Empty);
            from.SetHandlingBoost(false);
            from.SetModeValue(0);
            passes[from] = passes.GetValueOrDefault(from) + 1;
            bomb.passedBy = from;
            bomb.carrier = to;
            to.SetBadge(Badge);
            to.SetHandlingBoost(true);
            bomb.lastPassTime = Time.time;
        }

        // ================= The throw (host) =================

        // The horn going down in a carrier's car throws its bomb; a bot carrier throws whenever it can. Every live car's
        // horn is remembered so a car that takes the bomb with its horn already down does not throw it at once.
        void TickThrows()
        {
            foreach (var p in alive)
            {
                if (!p) continue;
                bool horn = p.InputState.Horn;
                bool rising = horn && !hornHeld.GetValueOrDefault(p);
                hornHeld[p] = horn;
                var bomb = Carrying(p);
                if (bomb == null) continue;
                if (rising) TryThrow(bomb);
                else if (p.IsBot) BotThrow(bomb);
            }
        }

        // A bot carrier throws at a car in its cone that is not close enough to ram anyway.
        const float BotThrowMinGap = 5f;

        void BotThrow(Bomb bomb)
        {
            var target = ThrowTarget(bomb);
            if (!target) return;
            Vector3 gap = target.transform.position - bomb.carrier.transform.position;
            gap.y = 0f;
            if (gap.magnitude >= BotThrowMinGap) TryThrow(bomb);
        }

        // Instant: the bomb goes to the nearest car in the cone ahead (none there: nothing happens), the thrower is
        // kicked back a little and everyone sees the catch as a hit. The one who caught it cannot pass it straight
        // back (passedBy), as after any pass.
        bool TryThrow(Bomb bomb)
        {
            var from = bomb.carrier;
            if (!from || !from.Car || !from.IsInWorld) return false;
            if (Time.time - bomb.lastPassTime < passCooldown) return false;
            if (lastThrow.TryGetValue(from, out float last) && Time.time - last < ThrowCooldown) return false;
            var target = ThrowTarget(bomb);
            if (!target) return false;
            lastThrow[from] = Time.time;
            Vector3 forward = from.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Pass(bomb, target);
            from.Knock(-forward * ThrowRecoil, 0f);
            target.PlayHitEverywhere(target.transform.position + Vector3.up, ThrowImpact);
            Debug.Log($"[CarParty] Bomb thrown by {from.DisplayName} to {target.DisplayName}");
            return true;
        }

        // The nearest live car the bomb may go to within the throw's reach and cone ahead of the carrier, or null.
        NetworkPlayer ThrowTarget(Bomb bomb)
        {
            var from = bomb.carrier;
            Vector3 position = from.transform.position;
            Vector3 forward = from.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return null;
            forward.Normalize();
            float cosCone = Mathf.Cos(ThrowCone * Mathf.Deg2Rad);
            NetworkPlayer best = null;
            float bestDistance = float.MaxValue;
            foreach (var p in alive)
            {
                if (!p || p == from || !p.IsInWorld || !CanPassTo(bomb, p)) continue;
                Vector3 to = p.transform.position - position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < 0.1f || distance > ThrowRange || distance >= bestDistance) continue;
                if (Vector3.Dot(to / distance, forward) < cosCone) continue;
                bestDistance = distance;
                best = p;
            }
            return best;
        }

        void Eliminate(NetworkPlayer player, bool explode)
        {
            if (explode) player.PlayExplosion();
            player.SetBadge(string.Empty);
            player.SetModeValue(0);
            player.SetHandlingBoost(false);
            player.SetInWorld(false);
            alive.Remove(player);
            bombs.RemoveAll(b => b.carrier == player); // the next Tick lights a fresh bomb for a survivor
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            bombs.RemoveAll(b => b.carrier == player);
            foreach (var bomb in bombs)
                if (bomb.passedBy == player) bomb.passedBy = null;
        }

        // The reset key: back on its wheels where it is (no running from the bomb with it), once every few seconds.
        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player || !alive.Contains(player) || !player.IsInWorld || player.TeleportPending) return;
            if (lastReset.TryGetValue(player, out float last) && Time.time - last < resetCooldown) return;
            lastReset[player] = Time.time;
            // Its heading, read off the roof when it stands on its nose or its tail.
            var t = player.transform;
            var facing = ArenaKit.Flat(Mathf.Abs(t.forward.y) < 0.9f ? t.forward : t.forward.y > 0f ? -t.up : t.up);
            player.Teleport(ResetSpot(player, facing), facing);
        }

        static readonly Collider[] ResetHits = new Collider[16];

        // A little above where the car is; where that is inside the scenery (wedged under something), the first clear
        // spot a few metres to a side, behind or ahead.
        Vector3 ResetSpot(NetworkPlayer player, Quaternion facing)
        {
            Vector3 here = player.transform.position;
            here.y = Mathf.Max(here.y, center.y) + 0.8f;
            // Room for the whole body, roof included.
            Vector3 extents = player.Car ? player.Car.BodyBox().halfExtents : new Vector3(1f, 0.7f, 2.2f);
            Vector3 lift = Vector3.up * (extents.y + 0.2f);
            Vector3 right = facing * Vector3.right, forward = facing * Vector3.forward;
            foreach (var offset in new[] { Vector3.zero, right * 4f, -right * 4f, -forward * 5f, forward * 5f })
            {
                Vector3 spot = here + offset;
                if (MapShown && (Mathf.Abs(spot.x - center.x) > Half - 2f || Mathf.Abs(spot.z - center.z) > Half - 2f)) continue;
                int count = Physics.OverlapBoxNonAlloc(spot + lift, extents, ResetHits, facing, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < count && !blocked; i++) blocked = !ResetHits[i].attachedRigidbody;
                if (!blocked) return spot;
            }
            return here + Vector3.up * 2f;
        }

        // A bomb carrier hunts the easiest car to catch - near, with little room to run, not racing away, holding no
        // bomb of its own - and dashes straight in once close; everyone else runs from the nearest carrier where there
        // is room, sidestepping when it closes in.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!alive.Contains(bot) || bombs.Count == 0) return BotGoal.None;
            // Thought over a few times a second, not every frame (the room is felt with sphere casts); a pass of the
            // bomb is a new situation at once.
            var own = Carrying(bot);
            bool isCarrier = own != null;
            if (botPlans.TryGetValue(bot, out var plan) && Time.time < plan.until && plan.carrier == isCarrier) return plan.goal;
            var goal = isCarrier ? HuntWithTheBomb(bot, own) : RunFromTheBomb(bot);
            botPlans[bot] = (goal, Time.time + (isCarrier ? 0.1f : 0.18f), isCarrier);
            return goal;
        }

        readonly Dictionary<NetworkPlayer, (BotGoal goal, float until, bool carrier)> botPlans = new();

        BotGoal HuntWithTheBomb(NetworkPlayer bot, Bomb bomb)
        {
            Vector3 position = bot.transform.position;
            NetworkPlayer best = null;
            float bestCost = float.MaxValue;
            bool desperate = bomb.fuse < Mathf.Lerp(6f, 14f, Aggression(bot)); // little time left (sooner for the bold): whoever is nearest
            foreach (var p in alive)
            {
                // Another carrier is no catch: a hit between the two passes nothing.
                if (!p || p == bot || !p.IsInWorld || Carrying(p) != null) continue;
                Vector3 to = p.transform.position - position;
                to.y = 0f;
                float distance = to.magnitude;
                float cost = distance;
                if (!desperate)
                {
                    Vector3 away = distance > 0.1f ? to / distance : Vector3.forward;
                    // Cornered (a wall close behind it, the way it would run) is cheap; one racing off is dear.
                    cost += 0.35f * Room(p.transform.position, away, 25f);
                    Vector3 velocity = p.Car ? p.Car.Velocity : Vector3.zero;
                    velocity.y = 0f;
                    cost += 0.4f * Mathf.Max(0f, Vector3.Dot(velocity, away));
                }
                // The one who just handed it over cannot take it back yet: anyone else first.
                if (!CanPassTo(bomb, p)) cost += 60f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = p;
                }
            }
            if (!best) return BotGoal.None;
            float gap = Vector3.Distance(best.transform.position, position);
            // Close: just ahead of it (enough to close on a car running off, not to overshoot one jinking aside);
            // further: where it is going.
            Vector3 aim = Intercept(bot, best, gap < 10f ? 0.35f : 1.4f);
            // Only it left, and not yet to be hit again: shadow it, ready to strike the moment it can be.
            if (!CanPassTo(bomb, best))
            {
                Vector3 back = position - best.transform.position;
                back.y = 0f;
                return gap < 12f ? BotGoal.DriveTo(best.transform.position + back.normalized * 9f, 4f) : BotGoal.DriveTo(Intercept(bot, best, 1.4f), 16f);
            }
            return BotGoal.DriveTo(aim, 30f, boost: gap < 18f || desperate);
        }

        // How far a car could drive from a point along a heading before a wall (other cars and props don't count).
        static readonly RaycastHit[] RoomHits = new RaycastHit[16];

        static float Room(Vector3 from, Vector3 direction, float reach)
        {
            int count = Physics.SphereCastNonAlloc(from + Vector3.up * 1.3f, 0.9f, direction, RoomHits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = reach;
            for (int i = 0; i < count; i++)
            {
                var hit = RoomHits[i];
                if (hit.rigidbody || hit.distance <= 0f) continue;
                best = Mathf.Min(best, hit.distance);
            }
            return best;
        }

        // The bomb nearest the bot (by its carrier), or null with none lit.
        Bomb NearestBomb(Vector3 position)
        {
            Bomb nearest = null;
            float best = float.MaxValue;
            foreach (var bomb in bombs)
            {
                if (!bomb.carrier) continue;
                float d = (bomb.carrier.transform.position - position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = bomb;
                }
            }
            return nearest;
        }

        BotGoal RunFromTheBomb(NetworkPlayer bot)
        {
            // The best of twelve headings: away from the nearest carrier, with room to keep going (no running into a
            // corner), off the line it is driving down when it is close (a sidestep, not a straight run it will
            // catch), and not far from the middle.
            Vector3 center = this.center;
            Vector3 position = bot.transform.position;
            var bomb = NearestBomb(position);
            if (bomb == null) return BotGoal.None;
            var carrier = bomb.carrier;
            Vector3 away = position - carrier.transform.position;
            away.y = 0f;
            float danger = away.magnitude;
            away = danger > 0.1f ? away / danger : Vector3.forward;
            Vector3 chasing = carrier.Car ? carrier.Car.Velocity : carrier.transform.forward;
            chasing.y = 0f;
            chasing = chasing.sqrMagnitude > 0.5f ? chasing.normalized : carrier.transform.forward;
            Vector3 best = position + away * 20f;
            float bestScore = float.MinValue;
            for (int k = 0; k < 12; k++)
            {
                Vector3 d = Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward;
                float room = Room(position, d, 24f);
                Vector3 spot = position + d * Mathf.Clamp(room - 3f, 6f, 20f);
                Vector3 fromMiddle = spot - center;
                fromMiddle.y = 0f;
                float score = Vector3.Dot(d, away) * 2f - fromMiddle.magnitude * 0.05f
                              + room * 0.06f - (room < 8f ? 2.5f : 0f)
                              - (danger < 15f ? Mathf.Max(0f, Vector3.Dot(d, chasing)) * 1.5f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }
            // The fuse nearly out and the carrier close: everything into getting away.
            bool panic = danger < 14f && bomb.fuse < 10f;
            return BotGoal.DriveTo(best, danger < 25f ? 26f : 22f, boost: danger < 12f || panic);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            StopHazards();
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // The time is up with a bomb still lit (its fuse is cut to the round, so this is the same moment): it goes
            // off, and only the others have made it. Two lit: the shorter fuse first, and never the last car standing.
            if (TimeRemaining <= 0f)
                foreach (var bomb in bombs.OrderBy(b => b.fuse).ToList())
                    if (bomb.carrier && alive.Count > 1) Eliminate(bomb.carrier, explode: true);
            foreach (var bomb in bombs)
            {
                if (!bomb.carrier) continue;
                bomb.carrier.SetBadge(string.Empty);
                bomb.carrier.SetHandlingBoost(false);
                bomb.carrier.SetModeValue(0);
            }
            bombs.Clear();
            return new List<NetworkPlayer>(alive); // the last survivor (or everyone left when time runs out)
        }

        /// <summary>The bomb carrier's badge: an id on the wire (<see cref="GameMode.BadgeLabel"/> shows it).</summary>
        public const string BadgeId = "BOMBA";
        const string Badge = BadgeId;
        // The fuse left (tenths of a second) under which the carrier gets the big warning.
        const int LastCallTenths = 50;

        // ================= The HUD as data (every machine, replicated state only; task M-04) =================
        // Standing is being in the world; a carrier is a car with the bomb's badge, its fuse (tenths of a second) its
        // ModeValue. A pass is the badge leaving one car and reaching another in the same look; a bang is a carrier
        // falling out of the world. No seconds anywhere: the fuse is a bar that burns down.

        readonly RaceHudKit hud = new();
        readonly List<NetworkPlayer> hudFell = new();
        readonly List<NetworkPlayer> hudCarriers = new();
        readonly List<NetworkPlayer> hudCarriersNow = new();
        readonly List<NetworkPlayer> hudLost = new();
        // The local car on this machine: when it last got a bomb, when it last threw one, when its horn last went down.
        float hudGotAt = -100f, hudThrewAt = -100f, hudHornAt = -100f;
        bool hudHornHeld;

        public override HudArchetype HudLayout => HudArchetype.Elimination;

        /// <summary>Holding a lit bomb now (any machine): the badge, in the world.</summary>
        static bool HoldsBomb(NetworkPlayer p) => p && p.IsInWorld && p.Badge == Badge;

        static float FuseSeconds(NetworkPlayer p) => p ? p.ModeValue / 10f : 0f;

        /// <summary>
        /// Any machine: whether <paramref name="local"/> holds a bomb now, and its fuse in seconds (the red vignette's
        /// beat; nothing on the screen shows the number).
        /// </summary>
        public bool HudCarrying(NetworkPlayer local, out float seconds)
        {
            var gm = GameManager.Instance;
            bool playingNow = gm && gm.Mode == this && gm.State == GameState.Playing;
            seconds = playingNow && HoldsBomb(local) ? FuseSeconds(local) : 0f;
            return seconds > 0f;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            if (quiet)
            {
                hudCarriers.Clear();
                hudGotAt = hudThrewAt = hudHornAt = -100f;
                hudHornHeld = false;
            }
            hudFell.Clear();
            hud.ObserveFalls(hudFell);
            hudCarriersNow.Clear();
            foreach (var p in NetworkPlayer.All)
                if (HoldsBomb(p)) hudCarriersNow.Add(p);

            // The local horn going down (a throw is the horn's press while holding the bomb).
            bool horn = local && local.InputState.Horn;
            if (horn && !hudHornHeld) hudHornAt = Time.time;
            hudHornHeld = horn;

            // Passes: who lost the badge still standing, who got it.
            hudLost.Clear();
            foreach (var p in hudCarriers)
                if (p && p.IsInWorld && !hudCarriersNow.Contains(p)) hudLost.Add(p);
            int given = 0;
            foreach (var p in hudCarriersNow)
            {
                if (hudCarriers.Contains(p)) continue;
                var from = given < hudLost.Count ? hudLost[given++] : null;
                if (p == local)
                {
                    hudGotAt = Time.time;
                    // Always, even in the first look of the round: the first bomb may land on this car at once.
                    HudEvents.Raise(HudEvent.Center(new HudText("hud.bomb.yours"), new HudText("hud.bomb.yours.sub")));
                }
                if (!quiet && from) HudEvents.Raise(HudEvent.Feed(HudIcon.Bomb, from, p));
            }
            // The local car let it go with its horn just pressed: thrown (the throw's cooldown starts).
            if (local && hudLost.Contains(local) && Time.time - hudHornAt < 0.4f) hudThrewAt = Time.time;

            if (!quiet)
                foreach (var fallen in hudFell)
                {
                    if (fallen == local) HudEvents.Raise(HudEvent.Center(new HudText(hudCarriers.Contains(fallen) ? "hud.bomb.boom" : "hud.elim.you")));
                    else HudEvents.Raise(HudEvent.Feed(hudCarriers.Contains(fallen) ? HudIcon.Explosion : HudIcon.Skull, fallen));
                }

            hudCarriers.Clear();
            hudCarriers.AddRange(hudCarriersNow);
        }

        // The tower: standing first, the fallen under them by when they fell; a bomb on each carrier's row.
        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            hud.EliminationRow(ref entry);
            if (HoldsBomb(player)) entry.Badge = HudIcon.Bomb;
            return entry;
        }

        // The header: how many still stand, how many bombs burn (two in a big round), the last-bomb warning, and the
        // fuse that matters to this machine - its own when it holds one, else the nearest carrier's.
        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.bomb." + Arena;
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.derby.left", Value = RaceHudKit.Standing, Team = -1 });
            if (hudCarriersNow.Count > 1)
                into.Counters.Add(new HudCounter { Icon = HudIcon.Bomb, Key = "hud.bomb.count", Value = hudCarriersNow.Count, Team = -1 });
            var gm = GameManager.Instance;
            if (gm && gm.State == GameState.Playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining < LastBombMinimum)
                into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.bomb.last.chip", gm.RoundTimeRemaining));

            var local = NetworkPlayer.Local;
            NetworkPlayer shown = HoldsBomb(local) ? local : null;
            if (!shown && local)
            {
                float best = float.MaxValue;
                foreach (var p in hudCarriersNow)
                {
                    float d = (p.transform.position - local.transform.position).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        shown = p;
                    }
                }
            }
            if (!shown && hudCarriersNow.Count > 0) shown = hudCarriersNow[0];
            if (shown && shown.ModeValue > 0) into.Fuse = Mathf.Clamp01(FuseSeconds(shown) / Mathf.Max(1f, fuseSeconds.y));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            hud.EliminationPlate(local, into);
            if (!local || !local.IsInWorld) return;
            bool carrying = HoldsBomb(local);
            into.Sub = new HudText(carrying ? "hud.bomb.you" : "hud.bomb.run");
            if (carrying) into.Hint = new HudText("hud.bomb.hint");
        }

        // The throw ({Horn}), for the carrier only: its ring the second after the bomb came (no passing on at once)
        // or the throw's own few seconds; lit with a car to catch it in the cone ahead.
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!HoldsBomb(local)) return;
            var slot = HudSlot.Make(HudIcon.Bomb, "Horn", "hud.bomb.throw");
            float sinceGot = Time.time - hudGotAt, sinceThrow = Time.time - hudThrewAt;
            slot.Cooldown = Mathf.Max(Mathf.Clamp01(1f - sinceGot / Mathf.Max(0.1f, passCooldown)), Mathf.Clamp01(1f - sinceThrow / ThrowCooldown));
            slot.Lit = slot.Cooldown <= 0f && HudThrowTarget(local);
            into.Add(slot);
        }

        // A car the throw would reach from this machine's view (any standing car without a bomb in the cone ahead).
        static bool HudThrowTarget(NetworkPlayer from)
        {
            Vector3 forward = from.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) return false;
            forward.Normalize();
            float cosCone = Mathf.Cos(ThrowCone * Mathf.Deg2Rad);
            foreach (var p in NetworkPlayer.All)
            {
                if (!p || p == from || !p.IsInWorld || HoldsBomb(p)) continue;
                Vector3 to = p.transform.position - from.transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < 0.1f || distance > ThrowRange) continue;
                if (Vector3.Dot(to / distance, forward) >= cosCone) return true;
            }
            return false;
        }

        // The fuse's last seconds, for the one holding the bomb only.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!HudCarrying(local, out _) || local.ModeValue > LastCallTenths) return default;
            return (new HudText("hud.bomb.lastcall"), new HudText("hud.bomb.lastcall.sub"));
        }

        // ================= The bomb over the carrier (every machine) =================

        const float BombHeight = 2.7f, BombSize = 1.1f, FuseLength = 0.95f;
        static readonly Color BombBlack = new(0.07f, 0.07f, 0.08f);
        static readonly Color FuseColor = new(0.72f, 0.6f, 0.4f);
        static readonly Color SparkColor = new(1f, 0.7f, 0.15f);
        static Material sparkMaterial;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        sealed class BombIcon
        {
            public GameObject root;
            public Transform fuse, spark;
            public Renderer body;
            public Light glow;
            public bool modelled;
        }

        readonly Dictionary<NetworkPlayer, BombIcon> icons = new();
        MaterialPropertyBlock block;

        // A bomb over whoever has the badge (one a carrier: two bombs lit, two icons), its fuse burning down as the fuse
        // runs out (the host replicates it in tenths of a second as the carrier's ModeValue); in the last seconds it
        // flashes red, quicker and quicker.
        void Update()
        {
            AnimateStatue();
            var gm = GameManager.Instance;
            bool round = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool want = round && p.Badge == Badge && p.IsInWorld;
                icons.TryGetValue(p, out var icon);
                if (want && icon == null) icons[p] = icon = BuildIcon(p);
                else if (!want && icon != null)
                {
                    if (icon.root) Destroy(icon.root);
                    icons.Remove(p);
                    continue;
                }
                if (want) Animate(icon, p.ModeValue / 10f);
            }
            foreach (var gone in icons.Keys.Where(k => !k).ToList())
            {
                if (icons[gone].root) Destroy(icons[gone].root);
                icons.Remove(gone);
            }
            Warn(round && gm.State == GameState.Playing);
        }

        // ================= The last seconds (every machine) =================

        const float WarnSeconds = 8f;    // the ticking starts (nothing on the screen: everyone reads the fuse)

        // When each carrier's bomb ticks next (only those in their last seconds are in it).
        readonly Dictionary<NetworkPlayer, float> nextTicks = new();

        // Every bomb's timer ticks from its carrier for the last eight seconds, faster and higher the closer the end:
        // about once a second at first, a frantic rattle at the very end. The carrier hears it in its ears too.
        void Warn(bool playing)
        {
            foreach (var gone in nextTicks.Keys.Where(p => !p || !playing || !icons.ContainsKey(p) || p.ModeValue <= 0 || p.ModeValue / 10f > WarnSeconds).ToList())
                nextTicks.Remove(gone);
            if (!playing) return;
            foreach (var bomb in icons.Keys)
            {
                if (!bomb || bomb.ModeValue <= 0) continue;
                float left = bomb.ModeValue / 10f;
                if (left > WarnSeconds) continue;
                if (!nextTicks.TryGetValue(bomb, out float next)) nextTicks[bomb] = next = Time.time;
                if (Time.time < next) continue;
                float urgency = 1f - left / WarnSeconds;
                nextTicks[bomb] = Time.time + Mathf.Lerp(0.9f, 0.1f, urgency * urgency);
                Audio.SoundBank.PlayAt(Audio.SoundBank.BombTick, bomb.transform.position + Vector3.up * BombHeight, Mathf.Lerp(0.7f, 1f, urgency));
                if (bomb == NetworkPlayer.Local) Audio.SoundBank.Play2D(Audio.SoundBank.BombTick, Mathf.Lerp(0.35f, 0.7f, urgency));
            }
        }

        void Animate(BombIcon icon, float secondsLeft)
        {
            if (!icon.root) return;
            float t = Time.time;
            float left = Mathf.Clamp01(secondsLeft / Mathf.Max(1f, fuseSeconds.y));
            // Riding on the car: it rocks a little on its seat (two slow, unrelated swings, so it never looks like a loop)
            // and turns slowly, not a showroom spin.
            icon.root.transform.localPosition = Vector3.up * (BombHeight + Mathf.Sin(t * 2.3f) * 0.05f + Mathf.Sin(t * 3.7f + 1f) * 0.02f);
            icon.root.transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.9f) * 4f, t * 18f, Mathf.Sin(t * 1.3f + 0.6f) * 5f);

            // The fuse: as long as the time left, the spark at its tip.
            float length = Mathf.Max(0.04f, FuseLength * left);
            icon.fuse.localPosition = Vector3.up * (length * 0.5f);
            icon.fuse.localScale = new Vector3(0.08f, length * 0.5f, 0.08f);
            icon.spark.localPosition = Vector3.up * length;
            float flicker = Mathf.PerlinNoise(t * 18f, 0.3f);
            icon.spark.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.36f, flicker);
            if (icon.glow) icon.glow.intensity = Mathf.Lerp(1.5f, 4f, flicker);

            // The last seconds: the bomb flashes red, faster as it nears the end.
            block ??= new MaterialPropertyBlock();
            // A model's palette is tinted (white leaves it as it is); the plain sphere is coloured outright.
            Color color = icon.modelled ? Color.white : BombBlack;
            if (secondsLeft < 6f)
            {
                // A warning lamp's beat, not an on/off square: each blink lit at once and dying away, quicker as it nears
                // the end (the rate and the read as before).
                float rate = Mathf.Lerp(9f, 2f, secondsLeft / 6f);
                float k = Mathf.Repeat(t * rate, 1f) / 0.6f;
                float blink = k < 1f ? (1f - k) * (1f - k) : 0f;
                color = Color.Lerp(color, new Color(0.9f, 0.12f, 0.05f), Mathf.Clamp01(blink * 1.3f));
            }
            block.SetColor(BaseColorId, color);
            block.SetColor("_Color", color);
            icon.body.SetPropertyBlock(block);
        }

        static BombIcon BuildIcon(NetworkPlayer p)
        {
            var icon = new BombIcon { root = new GameObject("BombIcon") };
            var root = icon.root.transform;
            root.SetParent(p.transform, false);
            root.localPosition = Vector3.up * BombHeight;

            var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            body.name = "Bomb";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root, false);
            body.transform.localScale = Vector3.one * BombSize;
            icon.body = body.GetComponent<Renderer>();
            icon.body.sharedMaterial = ArenaKit.Lit(BombBlack);
            // The modelled bomb, where there is one: its own colours, the red flash laid over them.
            if (ArenaKit.Dress(body, "BombCarried"))
            {
                icon.body = ArenaKit.Look(body);
                icon.modelled = true;
            }

            float top = BombSize * 0.5f;
            var cap = ArenaKit.Cylinder(root, "BombCap", root.position + Vector3.up * (top + 0.05f), 0.36f, 0.2f, new Color(0.35f, 0.35f, 0.38f));
            cap.transform.localPosition = Vector3.up * (top + 0.05f);

            // The fuse leans out of the cap; it is drawn from its base, so it shortens toward the bomb.
            var pivot = new GameObject("FuseBase").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = Vector3.up * (top + 0.12f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, -28f);
            icon.fuse = ArenaKit.Cylinder(pivot, "Fuse", pivot.position, 0.08f, FuseLength, FuseColor).transform;

            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "FuseSpark";
            Destroy(spark.GetComponent<Collider>());
            spark.transform.SetParent(pivot, false);
            if (!sparkMaterial) sparkMaterial = ArenaKit.Glow(SparkColor, 3f); // one for every icon (never animated)
            spark.GetComponent<Renderer>().sharedMaterial = sparkMaterial;
            icon.spark = spark.transform;
            icon.glow = spark.AddComponent<Light>();
            icon.glow.type = LightType.Point;
            icon.glow.color = SparkColor;
            icon.glow.range = 3.5f;
            icon.glow.shadows = LightShadows.None;
            // The burning tip as sparks spitting out and a wisp of smoke (the effects library), the glowing ball hidden.
            if (CarParty.Fx.FxEmitters.Fuse(spark.transform, 1f)) spark.GetComponent<Renderer>().enabled = false;

            foreach (var r in icon.root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return icon;
        }
    }
}
