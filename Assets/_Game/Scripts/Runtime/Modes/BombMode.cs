using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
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
    /// bomb over cannot be given it straight back. The reset key puts a car back on its wheels where it is, now and then.
    /// Played in its own arena built in code, the bomb factory (BombMode.Arena.cs).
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

        readonly List<NetworkPlayer> alive = new();
        readonly Dictionary<NetworkPlayer, float> lastReset = new();
        // Host: how many times each car passed the bomb on this round (for the match's titles).
        readonly Dictionary<NetworkPlayer, int> passes = new();
        NetworkPlayer carrier;
        // Who handed the bomb to the carrier (none for a fresh bomb): it cannot come straight back to them.
        NetworkPlayer passedBy;
        float fuse;
        float lastPassTime;
        int startingPlayers;
        bool playing, bombsDone;

        public override string DisplayName => "BOMBA";

        // Warm and dusty: a hot industrial afternoon.
        public override ScreenGrade Grade => new()
        {
            Temperature = 24f, Tint = 4f, Saturation = 8f, Contrast = 12f, Exposure = 0.05f, Vignette = 0.06f,
            Filter = new Color(1.05f, 0.97f, 0.9f),
        };
        public override string Instructions => "Bombayı başkasına hızla çarparak geçir! Süre bitince bomba kimdeyse patlar.";

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || bombsDone || (startingPlayers > 1 ? alive.Count <= 1 : alive.Count == 0);

        // No seconds on the screen: the fuse over the carrier's car is the clock.
        public override string Status => carrier
            ? $"Bomba: {carrier.DisplayName}   ·   Ayakta: {alive.Count}"
            : $"Ayakta: {alive.Count}";

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var (p, count) in passes)
                if (p && count > 0) yield return ("Bombacı", "pas", p, count);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            alive.Clear();
            alive.AddRange(players);
            startingPlayers = players.Count;
            carrier = passedBy = null;
            bombsDone = false;
            lastReset.Clear();
            passes.Clear();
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

        // A crash reported between the carrier and another car passes the bomb (a crash is only reported when the two
        // closed fast enough to shove each other: a real hit).
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !carrier || !gm || gm.Mode != this || gm.State != GameState.Playing) return;
            if (Time.time - lastPassTime < passCooldown) return;
            if (victim == carrier && alive.Contains(by) && CanPassTo(by)) Pass(by);
            else if (by == carrier && alive.Contains(victim) && CanPassTo(victim)) Pass(victim);
        }

        // Not straight back to the car that just handed it over.
        bool CanPassTo(NetworkPlayer p) => p != passedBy || Time.time - lastPassTime >= passBackCooldown;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            alive.RemoveAll(p => !p);

            foreach (var p in alive.ToList())
                if (p.transform.position.y < FallY && !p.TeleportPending) Eliminate(p, explode: false);
            if (playing) TickHazards();

            if (!carrier && alive.Count > 0)
            {
                // Too little of the round left for a fair fuse: no new bomb, the survivors have made it.
                if (TimeRemaining < LastBombMinimum) bombsDone = true;
                else GiveBomb(alive[Random.Range(0, alive.Count)]);
            }
            if (!carrier) return;

            fuse -= deltaTime;
            if (fuse <= 0f)
            {
                Eliminate(carrier, explode: true);
                return;
            }
            // The fuse left, in tenths of a second, for every machine's bomb over the car.
            int tenths = Mathf.CeilToInt(fuse * 10f);
            if (carrier.ModeValue != tenths) carrier.SetModeValue(tenths);

            if (Time.time - lastPassTime < passCooldown) return;
            var touched = Touching(carrier);
            if (touched) Pass(touched);
        }

        static readonly Collider[] Near = new Collider[24];

        // The nearest other live car within reach of the carrier's hull that the two are closing on fast enough to call
        // it a hit (either one driving into the other), on the host's view.
        NetworkPlayer Touching(NetworkPlayer from)
        {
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
                if (!p || p == from || !alive.Contains(p) || !p.IsInWorld || !CanPassTo(p)) continue;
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
            // Never longer than the round: the last bomb goes off as the time runs out, whoever has it then.
            fuse = Mathf.Min(Random.Range(fuseSeconds.x, fuseSeconds.y), TimeRemaining);
            carrier = player;
            passedBy = null;
            carrier.SetBadge(Badge);
            carrier.SetHandlingBoost(true);
            lastPassTime = Time.time;
        }

        void Pass(NetworkPlayer to)
        {
            carrier.SetBadge(string.Empty);
            carrier.SetHandlingBoost(false);
            carrier.SetModeValue(0);
            passes[carrier] = passes.GetValueOrDefault(carrier) + 1;
            passedBy = carrier;
            carrier = to;
            carrier.SetBadge(Badge);
            carrier.SetHandlingBoost(true);
            lastPassTime = Time.time;
        }

        void Eliminate(NetworkPlayer player, bool explode)
        {
            if (explode) player.PlayExplosion();
            player.SetBadge(string.Empty);
            player.SetModeValue(0);
            player.SetHandlingBoost(false);
            player.SetInWorld(false);
            alive.Remove(player);
            if (carrier == player) carrier = null; // the next Tick hands a fresh bomb to a survivor
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            alive.Remove(player);
            if (carrier == player) carrier = null;
            if (passedBy == player) passedBy = null;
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

        // The bomb carrier hunts the easiest car to catch - near, with little room to run, not racing away - and dashes
        // straight in once close; everyone else runs where there is room, sidestepping when it closes in.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!alive.Contains(bot) || !carrier) return BotGoal.None;
            // Thought over a few times a second, not every frame (the room is felt with sphere casts); a pass of the
            // bomb is a new situation at once.
            bool isCarrier = bot == carrier;
            if (botPlans.TryGetValue(bot, out var plan) && Time.time < plan.until && plan.carrier == isCarrier) return plan.goal;
            var goal = isCarrier ? HuntWithTheBomb(bot) : RunFromTheBomb(bot);
            botPlans[bot] = (goal, Time.time + (isCarrier ? 0.1f : 0.18f), isCarrier);
            return goal;
        }

        readonly Dictionary<NetworkPlayer, (BotGoal goal, float until, bool carrier)> botPlans = new();

        BotGoal HuntWithTheBomb(NetworkPlayer bot)
        {
            Vector3 position = bot.transform.position;
            NetworkPlayer best = null;
            float bestCost = float.MaxValue;
            bool desperate = fuse < Mathf.Lerp(6f, 14f, Aggression(bot)); // little time left (sooner for the bold): whoever is nearest
            foreach (var p in alive)
            {
                if (!p || p == bot || !p.IsInWorld) continue;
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
                if (!CanPassTo(p)) cost += 60f;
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
            if (!CanPassTo(best))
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

        BotGoal RunFromTheBomb(NetworkPlayer bot)
        {
            // The best of twelve headings: away from the carrier, with room to keep going (no running into a corner),
            // off the line it is driving down when it is close (a sidestep, not a straight run it will catch), and not
            // far from the middle.
            Vector3 center = this.center;
            Vector3 position = bot.transform.position;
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
            bool panic = danger < 14f && fuse < 10f;
            return BotGoal.DriveTo(best, danger < 25f ? 26f : 22f, boost: danger < 12f || panic);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            StopHazards();
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // The time is up with the bomb still lit (its fuse is cut to the round, so this is the same moment): it goes
            // off, and only the others have made it.
            if (carrier && TimeRemaining <= 0f && alive.Count > 1) Eliminate(carrier, explode: true);
            if (carrier)
            {
                carrier.SetBadge(string.Empty);
                carrier.SetHandlingBoost(false);
                carrier.SetModeValue(0);
            }
            carrier = null;
            return new List<NetworkPlayer>(alive); // the last survivor (or everyone left when time runs out)
        }

        public override string DescribeForPlayer(NetworkPlayer player) =>
            player.Badge == Badge ? "BOMBA SENDE! Birine hızla çarp, bomba geçsin! (Aracın daha çevik)" : "Bombacıdan kaç!";

        // The fuse's last seconds, for the one holding the bomb only (from the replicated badge and fuse tenths).
        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing) return (string.Empty, string.Empty);
            if (!local || !local.IsInWorld || local.Badge != Badge) return (string.Empty, string.Empty);
            int tenths = local.ModeValue;
            if (tenths <= 0 || tenths > LastCallTenths) return (string.Empty, string.Empty);
            return ("BOMBA PATLIYOR!", "Hemen birine çarp!");
        }

        const string Badge = "BOMBA";
        // The fuse left (tenths of a second) under which the carrier gets the big warning.
        const int LastCallTenths = 50;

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

        // A bomb over whoever has the badge, its fuse burning down as the fuse runs out (the host replicates it in
        // tenths of a second as the carrier's ModeValue); in the last seconds it flashes red, quicker and quicker.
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

        NetworkPlayer ticking;
        float nextTick;

        /// <summary>The carrier and its fuse left, as every machine sees it (no carrier, or not known yet: null, 0).</summary>
        (NetworkPlayer carrier, float secondsLeft) Fuse()
        {
            foreach (var p in icons.Keys)
                if (p && p.ModeValue > 0) return (p, p.ModeValue / 10f);
            return (null, 0f);
        }

        // The bomb's timer ticks from the carrier for the last eight seconds, faster and higher the closer the end:
        // about once a second at first, a frantic rattle at the very end. The carrier hears it in its ears too.
        void Warn(bool playing)
        {
            var (bomb, left) = playing ? Fuse() : ((NetworkPlayer)null, 0f);
            if (!bomb || left > WarnSeconds)
            {
                ticking = null;
                return;
            }
            if (bomb != ticking)
            {
                ticking = bomb;
                nextTick = Time.time;
            }
            if (Time.time < nextTick) return;
            float urgency = 1f - left / WarnSeconds;
            nextTick = Time.time + Mathf.Lerp(0.9f, 0.1f, urgency * urgency);
            Audio.SoundBank.PlayAt(Audio.SoundBank.BombTick, bomb.transform.position + Vector3.up * BombHeight, Mathf.Lerp(0.7f, 1f, urgency));
            if (bomb == NetworkPlayer.Local) Audio.SoundBank.Play2D(Audio.SoundBank.BombTick, Mathf.Lerp(0.35f, 0.7f, urgency));
        }

        void Animate(BombIcon icon, float secondsLeft)
        {
            if (!icon.root) return;
            float t = Time.time;
            float left = Mathf.Clamp01(secondsLeft / Mathf.Max(1f, fuseSeconds.y));
            icon.root.transform.localPosition = Vector3.up * (BombHeight + Mathf.Sin(t * 3f) * 0.08f);
            icon.root.transform.localRotation = Quaternion.Euler(0f, t * 40f, 0f);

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
                float rate = Mathf.Lerp(9f, 2f, secondsLeft / 6f);
                if (Mathf.Repeat(t * rate, 1f) < 0.45f) color = new Color(0.85f, 0.1f, 0.05f);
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

            foreach (var r in icon.root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return icon;
        }
    }
}
