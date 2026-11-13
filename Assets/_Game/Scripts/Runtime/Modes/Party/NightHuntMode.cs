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
    /// The night hunt: hunters and hiders on a closed map (four of them, see NightHuntMode.Arenas.cs), always at night, in fog. The hunters are players (the
    /// host's number of them, <see cref="MatchRules.Creatures"/>; a van stands in for their model), let loose from the
    /// chapel a little after the hiders scatter; a hunter touching a hider's car catches them, and the hider is out.
    /// Hiders who are still free when the time is up score; if every hider is caught, the hunters do.
    /// <para>
    /// The dark is the game: nobody sees far without their headlights, and headlights give a car away. So does noise:
    /// the throttle, speed, boost and horn make a hider heard - the engine itself, and on the hunters' screens a ring
    /// somewhere near a loud car. Holding Alt shuts a hider's exhaust: nearly silent, but held to 40 km/h and only
    /// for so long (<see cref="MatchRules.MuffleSeconds"/>, filling again in <see cref="MatchRules.MuffleRefill"/>).
    /// Held past empty, the exhaust bangs - PATTT - and the hunters see that car through every wall for a few seconds.
    /// </para>
    /// The village is built in code on every machine (art keys "Haunt*", see ArtSource/Party/HORROR_BLENDER_PROMPT.md);
    /// the night, the fog, the rings and the outlines are each machine's own, from replicated state (badges, the
    /// replicated input, <see cref="NetworkPlayer.RevealedFor"/>).
    /// </summary>
    public partial class NightHuntMode : GameMode
    {
        public const string HunterBadge = "YARATIK";
        public const string HiderBadge = "SAKLANAN";
        static readonly Color32 HunterPaint = new(28, 26, 30, 255);

        [Header("Village")]
        [SerializeField] Vector3 center = new(-1400f, 300f, 0f);
        /// <summary>Half the village's width: the walls stand this far from the middle (the layout is drawn for it).</summary>
        const float half = 160f;

        [Header("Rules")]
        [Tooltip("Seconds the hiders get before the hunters are let out of the chapel.")]
        [SerializeField] float headStart = 12f;
        [Tooltip("How close (m) a hunter's hull must come to a hider's to catch it: a touch.")]
        [SerializeField] float catchReach = 0.45f;
        [SerializeField] float respawnCooldown = 5f;
        [Tooltip("A hider can't use the reset key with a hunter this close (m): no escaping a catch that way.")]
        [SerializeField] float resetHunterReach = 30f;
        [Tooltip("Seconds left at which the chapel bell tolls and every hider shows to the hunters for a moment (no sitting out the end).")]
        [SerializeField] float[] bellTolls = { 45f, 20f };
        [Tooltip("How long (s) each toll shows them.")]
        [SerializeField] float bellHold = 2.5f;

        [Header("Night")]
        [Tooltip("A grey mist, not a black one: the dark shapes of houses and cars stand out against it.")]
        [SerializeField] Color fogColor = new(0.2f, 0.21f, 0.23f);
        [SerializeField] float fogDensity = 0.028f;
        [SerializeField] Color ambient = new(0.07f, 0.075f, 0.085f);
        [Tooltip("The hunters' eyes: a red-tinted, thinner night.")]
        [SerializeField] Color hunterFogColor = new(0.17f, 0.1f, 0.11f);
        [SerializeField] float hunterFogDensity = 0.02f;
        [SerializeField] Color hunterAmbient = new(0.12f, 0.06f, 0.065f);
        [Tooltip("The headlights in the dark: like a torch, a pool of light on the road just ahead and little round it.")]
        [SerializeField] CarLights.BeamStyle beam = new()
        {
            intensity = 90f, range = 34f, spread = 58f, innerSpread = 22f, pitch = 4.5f, flicker = 0.35f,
            torch = true, shadows = true,
        };

        static readonly Color Mud = new(0.17f, 0.15f, 0.12f);
        static readonly Color Stone = new(0.27f, 0.27f, 0.29f);
        static readonly Color Wood = new(0.22f, 0.15f, 0.1f);
        static readonly Color DeadWood = new(0.12f, 0.1f, 0.09f);
        static readonly Color Rust = new(0.3f, 0.17f, 0.1f);
        static readonly Color Hay = new(0.42f, 0.36f, 0.2f);
        static readonly Color LampGlow = new(0.75f, 0.85f, 0.45f);
        static readonly Color Bark = new(0.2f, 0.14f, 0.09f);
        static readonly Color DarkBark = new(0.14f, 0.1f, 0.07f);
        static readonly Color SawnWood = new(0.5f, 0.38f, 0.22f);

        // ---------------------------------------------------------------- state (host)

        readonly HashSet<NetworkPlayer> hunters = new();
        readonly List<NetworkPlayer> hiding = new();
        readonly List<NetworkPlayer> caught = new();
        readonly List<NetworkPlayer> escaped = new(); // hiders still free as the round ended (for the match's titles)
        readonly Dictionary<NetworkPlayer, float> lastRespawn = new();
        readonly Dictionary<NetworkPlayer, int> botPlace = new(); // a hiding bot's hiding place (index in hidingPlaces)
        int roundNumber, nextToll;
        float releaseAt, tolledAt = -100f;
        bool playing;
        // The round began with hunters (alone in the room there are none: the village is yours till the time is up).
        bool hadHunters;

        // ---------------------------------------------------------------- the village

        Transform root;
        readonly List<Vector3> hiderSpots = new();     // where hiders start, round the edge
        readonly List<Vector3> hunterSpots = new();    // in the chapel
        readonly List<Vector3> hidingPlaces = new();   // for hiding bots: in the sheds, behind the crypt...
        readonly List<Vector3> patrol = new();         // for hunting bots
        readonly Dictionary<NetworkPlayer, (Vector3 where, float at)> lastClue = new(); // a hunting bot's last trace of a hider
        readonly List<(Light light, float seed, float level)> lamps = new();

        public override string DisplayName => "GECE AVI";
        public override bool PlaysInTeams => true;

        // Dark and drained: moonlit blues, heavy corners, the headlights doing the work.
        public override ScreenGrade Grade => new()
        {
            Temperature = -18f, Tint = 2f, Saturation = -30f, Contrast = 18f, Exposure = -0.45f, Vignette = 0.22f,
            Filter = new Color(0.86f, 0.9f, 1.05f),
        };
        public override string Instructions =>
            ArenaName + ": Karanlıkta saklan, süre bitene kadar yakalanma! Gaz ve korna ses yapar; Alt ile egzozu kapat (40 km/s'yi geçemezsin). " +
            "Yaratıklar: saklananları bul, dokun ve yakala. Son 45 ve 20 sn'de çan çalar: saklananlar kısa süre görünür." + ArenaHint;
        public override bool ShowNameTags => false;

        public override bool IsRoundOver =>
            TimeRemaining <= 0f || (playing && (hiding.Count == 0 || (hadHunters && hunters.Count(h => h) == 0)));

        // A hunter's ModeValue is its catches this round (see Catch); the hiders still free at the end got away.
        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var h in hunters)
                if (h && h.ModeValue > 0) yield return ("Avcı", "yakalama", h, h.ModeValue);
            foreach (var p in escaped)
                if (p) yield return ("Kaçak", "kurtuluş", p, 1f);
        }

        protected override bool BuildsMap => true;

        protected override void ClearMap()
        {
            SetNight(false, false);
            foreach (var (shells, material) in outlines.Values)
            {
                foreach (var shell in shells) if (shell) Destroy(shell);
                if (material) Destroy(material);
            }
            outlines.Clear();
            foreach (var glow in glows.Values) if (glow) Destroy(glow.gameObject);
            glows.Clear();
            foreach (var (ring, material, _) in rings)
            {
                if (ring) Destroy(ring.gameObject);
                if (material) Destroy(material);
            }
            rings.Clear();
            if (root) Destroy(root.gameObject);
            root = null;
            shroomRig = null;
            hiderSpots.Clear();
            hunterSpots.Clear();
            hidingPlaces.Clear();
            reserved.Clear();
            patrol.Clear();
            lamps.Clear();
        }

        // ================= Roles =================

        /// <summary>Any machine: a hunter this round (from the badge the host gave).</summary>
        public static bool IsHunter(NetworkPlayer p) => p && p.Badge == HunterBadge;

        /// <summary>Any machine: a hider still free this round.</summary>
        public static bool IsHider(NetworkPlayer p) => p && p.Badge == HiderBadge && p.IsInWorld;

        public override bool AllowsMuffle(NetworkPlayer player) => IsHider(player);

        // Host, before anyone is placed: who hunts this round (the host's number, the turns going round the room).
        public override void PrepareRound()
        {
            hunters.Clear();
            var players = NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot).ToList();
            int count = players.Count < 2 ? 0 : GameManager.Instance ? GameManager.Instance.Rules.CreatureCount(players.Count) : 1;
            for (int i = 0; i < players.Count; i++)
                if ((i + roundNumber) % players.Count < count) hunters.Add(players[i]);
            roundNumber++;
        }

        public override Pose GetSpawnPose(int slot)
        {
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            bool hunter = player && hunters.Contains(player);
            var spots = hunter ? hunterSpots : hiderSpots;
            if (spots.Count == 0) return new Pose(center + Vector3.up * 0.6f, Quaternion.identity);
            var team = NetworkPlayer.All.Where(p => p && hunters.Contains(p) == hunter);
            int index = player ? Teams.IndexInTeam(team, player) : Mathf.Abs(slot);
            Vector3 spot = spots[index % spots.Count] + Vector3.up * 0.6f;
            // Hiders face the middle; hunters face out of the chapel's door (south).
            Quaternion facing = hunter ? Quaternion.LookRotation(Vector3.back) : ArenaKit.Flat(center - spot);
            if (index >= spots.Count) spot += facing * Vector3.back * 7f * (index / spots.Count);
            return new Pose(spot, facing);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            hiding.Clear();
            caught.Clear();
            escaped.Clear();
            lastRespawn.Clear();
            botPlace.Clear();
            lastClue.Clear();
            tolledAt = -100f;
            // Tolls before the hunters are out (a short round) are skipped.
            nextToll = 0;
            while (nextToll < bellTolls.Length && bellTolls[nextToll] > roundTimeLimit - headStart - 5f) nextToll++;
            playing = false;
            hadHunters = hunters.Count > 0;
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(0, 0f); // whatever the mode before left in it
            int van = VanModel();
            foreach (var p in players)
            {
                if (hunters.Contains(p))
                {
                    p.SetBadge(HunterBadge);
                    p.SetTeamColor(HunterPaint);
                    if (van >= 0) p.SetModelOverride(van);
                }
                else
                {
                    p.SetBadge(HiderBadge);
                    hiding.Add(p);
                }
            }
        }

        /// <summary>
        /// The hunters' car: their own model ("creature", see ArtSource/Party/HORROR_BLENDER_PROMPT.md) once it is in the
        /// car library, the van until then.
        /// </summary>
        static int VanModel()
        {
            var visuals = FindAnyObjectByType<CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (!library) return -1;
            int van = -1;
            for (int i = 0; i < library.Count; i++)
            {
                if (!library[i].model) continue;
                if (library[i].model.name == "creature") return i;
                if (library[i].model.name == "van") van = i;
            }
            return van;
        }

        public override void OnPlayingStarted()
        {
            playing = true;
            releaseAt = Time.time + headStart;
            // The wait, to every machine's HUD (the party net's phase, for as long as it lasts).
            if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(ReleasePhase, headStart);
            // The hiders are off; the hunters wait in the chapel a little.
            foreach (var h in hunters) if (h) h.SetInputEnabled(false);
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            NetworkPlayer.CarsCollided += OnCarsCollided;
        }

        void OnDisable()
        {
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            SetNight(false, false);
        }

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            hiding.RemoveAll(p => !p);
            hunters.RemoveWhere(p => !p);
            if (!playing) return;

            if (Time.time >= releaseAt)
                foreach (var h in hunters)
                    if (h && !h.InputEnabled) h.SetInputEnabled(true);

            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || p.TeleportPending) continue;
                if (p.transform.position.y < center.y - 10f) PlaceAtSpawn(p);
            }

            // A touch catches: any hider car within reach of a hunter's hull.
            if (Time.time < releaseAt) return;

            // The chapel bell near the end: every hider shown to the hunters for a moment, wherever it hides.
            if (hadHunters && nextToll < bellTolls.Length && TimeRemaining <= bellTolls[nextToll])
            {
                nextToll++;
                tolledAt = Time.time;
                if (PartyModeNet.Instance) PartyModeNet.Instance.SetPhase(BellPhase, bellHold);
                foreach (var hider in hiding) if (hider && hider.IsInWorld) hider.Reveal(bellHold);
            }
            foreach (var hunter in hunters)
            {
                if (!hunter || !hunter.IsInWorld) continue;
                foreach (var hider in Touching(hunter)) Catch(hider, hunter);
            }
        }

        static readonly Collider[] Near = new Collider[24];

        List<NetworkPlayer> Touching(NetworkPlayer hunter)
        {
            var found = new List<NetworkPlayer>();
            if (!hunter.Car) return found;
            // The hunter's whole body (the van's tall roof too), a little grown.
            var (middle, extents, rotation) = hunter.Car.BodyBox(catchReach);
            int count = Physics.OverlapBoxNonAlloc(middle, extents, Near, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var body = Near[i].attachedRigidbody;
                var p = body ? body.GetComponent<NetworkPlayer>() : null;
                if (p && p != hunter && hiding.Contains(p) && p.IsInWorld && !found.Contains(p)) found.Add(p);
            }
            return found;
        }

        // A crash reported between a hunter and a hider is a catch too, however soft.
        void OnCarsCollided(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            var gm = GameManager.Instance;
            if (!playing || !gm || gm.Mode != this || gm.State != GameState.Playing || Time.time < releaseAt) return;
            if (hunters.Contains(by) && hiding.Contains(victim)) Catch(victim, by);
            else if (hunters.Contains(victim) && hiding.Contains(by)) Catch(by, victim);
        }

        void Catch(NetworkPlayer hider, NetworkPlayer hunter)
        {
            if (!hiding.Remove(hider)) return;
            caught.Add(hider);
            hider.PlayCaught();
            hider.SetInWorld(false);
            hunter.SetModeValue(hunter.ModeValue + 1);
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (!playing || !player.IsInWorld) return;
            if (lastRespawn.TryGetValue(player, out float last) && Time.time - last < respawnCooldown) return;
            bool hider = hiding.Contains(player);
            // The reset key is no way out of a hunter's reach.
            if (hider && Time.time >= releaseAt && hunters.Any(h => h && h.IsInWorld
                    && Vector3.Distance(h.transform.position, player.transform.position) < resetHunterReach)) return;
            lastRespawn[player] = Time.time;
            // Back on the nearest open start spot (or a hunter's in the chapel), not one's own across the village:
            // a stuck car is freed, nobody is carried off to safety.
            Vector3 from = player.transform.position;
            var spots = hider ? hiderSpots : hiderSpots.Concat(hunterSpots);
            if (!spots.Any())
            {
                PlaceAtSpawn(player);
                return;
            }
            Vector3 spot = spots.OrderBy(s => Vector3.Distance(s, from)).First();
            player.Teleport(spot + Vector3.up * 0.6f, ArenaKit.Flat(center - spot));
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            hunters.Remove(player);
            hiding.Remove(player);
            caught.Remove(player);
            botPlace.Remove(player);
            lastClue.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            playing = false;
            NetworkPlayer.CarsCollided -= OnCarsCollided;
            // Free hiders at the end score; with none left, the hunters do - if they caught any (hiders who all left
            // the game are no win for them).
            var winners = hiding.Count > 0 ? hiding.Where(p => p).ToList()
                : caught.Count > 0 ? hunters.Where(p => p).ToList() : new List<NetworkPlayer>();
            foreach (var p in (Players ?? new List<NetworkPlayer>()).Where(p => p))
            {
                p.SetBadge(string.Empty);
                p.SetTeamColor();
                p.SetModelOverride();
                if (!p.IsInWorld) p.SetInWorld(true);
            }
            escaped.Clear();
            escaped.AddRange(hiding.Where(p => p)); // read by RoundFeats just after this
            hiding.Clear();
            caught.Clear();
            return winners;
        }

        // ================= Bots =================

        // A hiding bot makes for its hiding place, quietly once a hunter is near, and runs for the place furthest from
        // a hunter that comes close. A hunting bot goes for a hider it can find - given away, noisy, lit up or near -
        // and walks the village otherwise.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!playing || hidingPlaces.Count == 0) return BotGoal.None;
            if (ShroomBotRoute(bot, out var down)) return down;
            Vector3 position = bot.transform.position;
            if (hunters.Contains(bot))
            {
                if (Time.time < releaseAt) return BotGoal.None;
                NetworkPlayer target = null;
                float best = float.MaxValue, bestDistance = float.MaxValue;
                foreach (var h in hiding)
                {
                    if (!h || !h.IsInWorld) continue;
                    float d = Vector3.Distance(h.transform.position, position);
                    if (ShroomHidden(h, d)) continue;
                    bool found = h.RevealedFor > 0f || d < 15f || (Noise(h) > 0.5f && d < 60f) || (h.InputState.Headlights && d < 55f);
                    if (!found) continue;
                    // One another hunter is already nearer to is theirs: spread out over the hiders found.
                    bool taken = hunters.Any(o => o && o != bot && o.IsInWorld && Vector3.Distance(o.transform.position, h.transform.position) < d);
                    float score = d + (taken ? 50f : 0f);
                    if (score >= best) continue;
                    best = score;
                    bestDistance = d;
                    target = h;
                }
                if (target)
                {
                    lastClue[bot] = (target.transform.position, Time.time);
                    return BotGoal.DriveTo(Intercept(bot, target, 1.2f), 30f, boost: bestDistance < 25f);
                }
                // Lost it: where it was last heard or seen, for a while, before patrolling again.
                if (lastClue.TryGetValue(bot, out var clue) && Time.time - clue.at < 8f && Vector3.Distance(clue.where, position) > 6f)
                    return BotGoal.DriveTo(clue.where, 20f);
                // There and nothing: the hiding places nearest it next, one after another, before the patrol.
                if (lastClue.TryGetValue(bot, out clue) && Time.time - clue.at < 16f)
                {
                    var nearby = hidingPlaces.OrderBy(h => Vector3.Distance(h, clue.where)).Take(2)
                        .Where(h => Vector3.Distance(h, position) > 8f).ToList();
                    if (nearby.Count > 0) return BotGoal.DriveTo(nearby[0], 16f);
                }
                // The patrol: the grid by turns with the places a car hides (each hunter its own round).
                int turn = (int)(Time.time / 9f);
                var spot = turn % 2 == 0 ? patrol[(bot.Slot * 7 + turn) % patrol.Count]
                    : hidingPlaces[(bot.Slot * 5 + turn * 3) % hidingPlaces.Count];
                return BotGoal.DriveTo(spot, 18f);
            }
            if (!IsHider(bot)) return BotGoal.None;
            var near = hunters.Where(h => h && h.IsInWorld && h.InputEnabled)
                .OrderBy(h => Vector3.Distance(h.transform.position, position)).FirstOrDefault();
            float danger = near ? Vector3.Distance(near.transform.position, position) : float.MaxValue;
            bool quiet = danger < 40f && bot.Car && bot.Car.MuffleNormalized > 0.25f;
            if (!botPlace.TryGetValue(bot, out int index) || index >= hidingPlaces.Count) index = Mathf.Abs(bot.Slot * 3 + 1) % hidingPlaces.Count;
            // Given away (the bell, the bang) or found: this place is burnt - the one furthest from the hunter on the
            // far side of the hider, so the way there does not lead past it.
            bool flee = danger < 22f;
            if (near)
            {
                Vector3 hunterAt = near.transform.position;
                bool burnt = (flee && Vector3.Distance(hidingPlaces[index], hunterAt) < 40f)
                             || (bot.RevealedFor > 0f && Vector3.Distance(hidingPlaces[index], position) < 25f && danger < 90f);
                if (burnt)
                {
                    Vector3 away = position - hunterAt;
                    away.y = 0f;
                    float bestScore = float.MinValue;
                    int current = index;
                    for (int i = 0; i < hidingPlaces.Count; i++)
                    {
                        Vector3 to = hidingPlaces[i] - position;
                        to.y = 0f;
                        float fromHunter = Vector3.Distance(hidingPlaces[i], hunterAt);
                        if (fromHunter < 40f || i == current || to.magnitude < 25f) continue;
                        float score = fromHunter - to.magnitude * 0.3f + (Vector3.Dot(to, away) > 0f ? 60f : 0f);
                        if (score <= bestScore) continue;
                        bestScore = score;
                        index = i;
                    }
                }
            }
            botPlace[bot] = index;
            Vector3 place = hidingPlaces[index];
            // In place: stop dead, lights off, engine quiet (circling it would make rings).
            // Found already: noise no longer matters, so all out.
            float speed = flee ? 28f : Vector3.Distance(place, position) < 30f ? 0f : 9f;
            return BotGoal.DriveTo(place, speed, boost: danger < 18f, muffle: quiet && danger >= 12f);
        }

        /// <summary>
        /// Any machine: how much noise a car makes now, 0 silent .. 1: its throttle and speed, a boost or the horn at
        /// full; a shut exhaust takes it down to a whisper (the horn still sounds).
        /// </summary>
        public static float Noise(NetworkPlayer p)
        {
            if (!p || !p.IsInWorld) return 0f;
            var input = p.InputState;
            float speed = p.Car ? Mathf.Abs(p.Car.ForwardSpeed) : 0f;
            float engine = Mathf.Clamp01(Mathf.Abs(input.Throttle) * 0.75f + Mathf.Clamp01(speed / 22f) * 0.35f);
            if (p.IsBoosting) engine = 1f;
            if (input.Muffle) engine *= 0.15f;
            return input.Horn ? 1f : engine;
        }

        // ================= The HUD as data (every machine, replicated state only; task M-07) =================
        // Roles are the badges; a hider caught is out of the world; a hunter's catches are its ModeValue. The hunters'
        // wait and the bell are the party net's phase (ReleasePhase, BellPhase: set by the host for their length) -
        // no longer read out of the host's status line. Names stay hidden: the tower lists only the local side, the
        // other is a count up top, and nothing in the feed names a car.

        /// <summary><see cref="PartyModeNet.Phase"/>: the hunters still wait in their den; the bell has just shown every hider.</summary>
        const int ReleasePhase = 1, BellPhase = 2;

        readonly RaceHudKit hud = new();
        bool hudWaiting, hudWasCaught;

        public override HudArchetype HudLayout => HudArchetype.Asymmetric;
        public override string HudMetricKey => "hud.metric.score";

        static bool HiderBadged(NetworkPlayer p) => p && p.Badge == HiderBadge;

        // Any machine: the hunters' wait, and the bell's moment (the party net's phase while it lasts).
        static bool HuntersWaiting => PhaseOn(ReleasePhase);
        static bool BellTolled => PhaseOn(BellPhase);

        static bool PhaseOn(int phase)
        {
            var gm = GameManager.Instance;
            var net = PartyModeNet.Instance;
            return gm && net && gm.State == GameState.Playing && net.Phase == phase && net.PhaseRemaining > 0f;
        }

        // Any machine: seconds until the next bell (MaxValue: none left), from the round's clock and the tolls.
        float NextBellIn()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing) return float.MaxValue;
            float left = gm.RoundTimeRemaining, best = float.MaxValue;
            foreach (float toll in bellTolls)
                if (toll <= roundTimeLimit - headStart - 5f && toll < left) best = Mathf.Min(best, left - toll);
            return best;
        }

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            bool waiting = HuntersWaiting;
            if (!waiting && hudWaiting && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.night.released"), new HudText("hud.night.released.sub")));
            hudWaiting = waiting;
            bool caughtNow = HiderBadged(local) && !local.IsInWorld;
            if (caughtNow && !hudWasCaught && !quiet) HudEvents.Raise(HudEvent.Center(new HudText("hud.night.caughtyou")));
            hudWasCaught = caughtNow;
        }

        // The local side only (who is who stays hidden).
        public override void HudRanks(IReadOnlyList<NetworkPlayer> players, List<HudRankEntry> into)
        {
            var local = NetworkPlayer.Local;
            bool hunter = IsHunter(local), hider = HiderBadged(local);
            if (!hunter && !hider || players == null) return;
            foreach (var p in players)
                if (p && (hunter ? IsHunter(p) : HiderBadged(p))) into.Add(HudRank(p, players));
            into.Sort(CompareRows);
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            if (IsHunter(player))
            {
                entry.Badge = HudIcon.Ghost;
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
                entry.ValueKey = "hud.night.caught";
                return entry;
            }
            entry.ValueKey = "hud.night.free";
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.night." + Arena;
            int free = NetworkPlayer.All.Count(IsHider), all = NetworkPlayer.All.Count(HiderBadged);
            into.Counters.Add(new HudCounter { Icon = HudIcon.Car, Key = "hud.night.hiding", Value = free, Max = all, Team = -1 });
            var net = PartyModeNet.Instance;
            if (HuntersWaiting) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.night.release", net.PhaseRemaining));
            else if (BellTolled) into.Chips.Add(new HudChip(HudChipKind.Warning, "hud.night.bell"));
            else if (NextBellIn() < 6f) into.Chips.Add(new HudChip(HudChipKind.Event, "hud.night.bellsoon", NextBellIn()));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (IsHunter(local))
            {
                into.Main = new HudText("hud.night.role.hunter");
                into.Sub = HuntersWaiting ? new HudText("hud.night.wait") : new HudText("hud.night.catches", local.ModeValue);
                return;
            }
            if (!HiderBadged(local)) return;
            if (!local.IsInWorld)
            {
                into.Main = new HudText("hud.night.caughtyou");
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.night.role.hider");
            into.Sub = new HudText(Noise(local) > 0.5f ? "hud.night.loud" : "hud.night.quiet");
        }

        // A hider's own noise (a ring filling with it: throttle, boost, the horn) and its headlights, on or off.
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!IsHider(local)) return;
            var noise = HudSlot.Make(HudIcon.Noise, null, "hud.night.noise");
            noise.Cooldown = Noise(local);
            into.Add(noise);
            var lights = HudSlot.Make(HudIcon.Headlight, "Headlights", "hud.night.lights");
            lights.Lit = local.InputState.Headlights;
            into.Add(lights);
        }

        // The wait, being given away, the mushrooms' light: the middle while it lasts.
        public override (HudText main, HudText sub) HudCenter(NetworkPlayer local)
        {
            if (!local) return default;
            if (ShroomCenterKeys(local, out string shroomMain, out string shroomSub))
                return (new HudText(shroomMain), new HudText(shroomSub));
            if (HuntersWaiting)
            {
                if (IsHunter(local)) return (new HudText("hud.night.wait.big"), new HudText("hud.night.wait.sub"));
                if (IsHider(local)) return (new HudText("hud.night.hide"), new HudText("hud.night.hide.sub"));
                return default;
            }
            if (IsHider(local) && local.RevealedFor > 0f)
                return (new HudText("hud.night.seen"), new HudText(BellTolled ? "hud.night.seen.bell" : "hud.night.seen.bang"));
            if (IsHunter(local) && BellTolled) return (new HudText("hud.night.bell.big"), new HudText("hud.night.bell.sub"));
            return default;
        }

        // ================= The night, the rings, the outlines (every machine) =================

        bool nightOn, nightHunter;
        bool savedFog;
        FogMode savedFogMode;
        Color savedFogColor, savedAmbient;
        float savedFogDensity, savedReflections;
        UnityEngine.Rendering.AmbientMode savedAmbientMode;
        Material savedSkybox;
        Camera savedCamera;
        CameraClearFlags savedClear;
        Color savedBackground;
        readonly List<(Light light, float intensity)> savedSuns = new();

        // A given-away car's outline: a shell under each of its parts, and their material.
        readonly Dictionary<NetworkPlayer, (List<GameObject> shells, Material material)> outlines = new();
        readonly Dictionary<NetworkPlayer, Light> glows = new();
        readonly Dictionary<NetworkPlayer, float> nextRing = new();
        readonly List<(Transform ring, Material material, float born)> rings = new();
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Update()
        {
            var gm = GameManager.Instance;
            var camera = Camera.main;
            bool round = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            bool here = camera && InVillage(camera.transform.position);
            var local = NetworkPlayer.Local;
            SetNight(round && here, IsHunter(local));
            FlickerLamps();

            UpdateHunterGlows(round);
            bool hunterView = round && IsHunter(local);
            UpdateOutlines(hunterView);
            UpdateRings(hunterView);
        }

        bool InVillage(Vector3 p)
        {
            Vector3 d = p - center;
            return Mathf.Abs(d.x) < half + 40f && Mathf.Abs(d.z) < half + 40f && d.y > -60f && d.y < 120f;
        }

        void SetNight(bool on, bool hunter)
        {
            if (on == nightOn && (!on || hunter == nightHunter)) return;
            if (on && !nightOn)
            {
                savedFog = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogDensity = RenderSettings.fogDensity;
                savedAmbientMode = RenderSettings.ambientMode;
                savedAmbient = RenderSettings.ambientLight;
                savedReflections = RenderSettings.reflectionIntensity;
                savedSkybox = RenderSettings.skybox;
                savedSuns.Clear();
                foreach (var light in FindObjectsByType<Light>())
                    if (light.type == LightType.Directional && light.enabled)
                    {
                        savedSuns.Add((light, light.intensity));
                        light.intensity = 0f;
                    }
                savedCamera = Camera.main;
                if (savedCamera)
                {
                    savedClear = savedCamera.clearFlags;
                    savedBackground = savedCamera.backgroundColor;
                    savedCamera.clearFlags = CameraClearFlags.SolidColor;
                }
            }
            nightOn = on;
            nightHunter = hunter;
            if (on)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = hunter ? hunterFogColor : fogColor;
                RenderSettings.fogDensity = hunter ? hunterFogDensity : fogDensity;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = hunter ? hunterAmbient : ambient;
                RenderSettings.reflectionIntensity = 0.05f;
                RenderSettings.skybox = null;
                if (savedCamera) savedCamera.backgroundColor = RenderSettings.fogColor;
                CarLights.Beam = beam;
                return;
            }
            RenderSettings.fog = savedFog;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.ambientMode = savedAmbientMode;
            RenderSettings.ambientLight = savedAmbient;
            RenderSettings.reflectionIntensity = savedReflections;
            RenderSettings.skybox = savedSkybox;
            foreach (var (light, intensity) in savedSuns) if (light) light.intensity = intensity;
            savedSuns.Clear();
            if (savedCamera)
            {
                savedCamera.clearFlags = savedClear;
                savedCamera.backgroundColor = savedBackground;
            }
            CarLights.Beam = CarLights.BeamStyle.Default;
        }

        void FlickerLamps()
        {
            float t = Time.time;
            foreach (var (light, seed, level) in lamps)
            {
                if (!light) continue;
                float n = Mathf.PerlinNoise(t * 3.1f, seed);
                // Now and then a lamp dies for a moment.
                bool dead = Mathf.PerlinNoise(t * 0.7f, seed + 11f) < 0.22f;
                light.intensity = dead ? 0f : level * Mathf.Lerp(0.35f, 1.1f, n);
            }
        }

        // Every hunter carries a dull red glow: the hiders see one coming (and the hunter sees a little round itself).
        void UpdateHunterGlows(bool round)
        {
            foreach (var p in NetworkPlayer.All)
            {
                bool want = round && IsHunter(p) && p.IsInWorld;
                glows.TryGetValue(p, out var glow);
                if (want && !glow)
                {
                    var go = new GameObject("HunterGlow");
                    go.transform.SetParent(p.transform, false);
                    go.transform.localPosition = new Vector3(0f, 1.6f, 1.2f);
                    glow = go.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = new Color(1f, 0.12f, 0.08f);
                    glow.range = 11f;
                    glow.intensity = 2.2f;
                    glow.shadows = LightShadows.None;
                    glows[p] = glow;
                }
                else if (!want && glow)
                {
                    Destroy(glow.gameObject);
                    glows.Remove(p);
                }
                if (glow) glow.intensity = 1.8f + Mathf.Sin(Time.time * 2.3f + p.Slot) * 0.5f;
            }
            foreach (var gone in glows.Keys.Where(k => !k).ToList()) glows.Remove(gone);
        }

        // A hider whose exhaust banged: the hunters see its car through everything, pulsing red, for a few seconds.
        void UpdateOutlines(bool hunterView)
        {
            float pulse = 0.45f + 0.25f * Mathf.Sin(Time.time * 9f);
            foreach (var p in NetworkPlayer.All)
            {
                bool want = hunterView && IsHider(p) && p.RevealedFor > 0f;
                bool has = outlines.TryGetValue(p, out var outline);
                if (want && !has) outlines[p] = outline = RevealShells.Build(p.transform, new Color(1f, 0.12f, 0.08f, 0.55f));
                else if (!want && has)
                {
                    RevealShells.Destroy(outline);
                    outlines.Remove(p);
                    continue;
                }
                if (want && outline.material) outline.material.SetColor(ColorId, new Color(1f, 0.12f, 0.08f, pulse));
            }
            foreach (var gone in outlines.Keys.Where(k => !k).ToList())
            {
                RevealShells.Destroy(outlines[gone]);
                outlines.Remove(gone);
            }
        }

        // A loud hider: rings spread on the hunters' screens somewhere near it - the louder, the nearer the mark.
        void UpdateRings(bool hunterView)
        {
            float now = Time.time;
            if (hunterView)
                foreach (var p in NetworkPlayer.All)
                {
                    if (!IsHider(p)) continue;
                    float noise = Noise(p);
                    if (noise < 0.5f) continue;
                    if (nextRing.TryGetValue(p, out float at) && now < at) continue;
                    nextRing[p] = now + Mathf.Lerp(0.9f, 0.35f, noise);
                    Vector2 off = Random.insideUnitCircle * Mathf.Lerp(9f, 2f, noise);
                    SpawnRing(p.transform.position + new Vector3(off.x, 0.3f, off.y), noise);
                }
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var (ring, material, born) = rings[i];
                float age = (now - born) / 1.3f;
                if (!ring || age >= 1f || !hunterView)
                {
                    if (ring) Destroy(ring.gameObject);
                    if (material) Destroy(material);
                    rings.RemoveAt(i);
                    continue;
                }
                float size = Mathf.Lerp(1.5f, 9f, age);
                ring.localScale = new Vector3(size, 0.02f, size);
                material.SetColor(ColorId, new Color(1f, 0.85f, 0.5f, (1f - age) * 0.35f));
            }
        }

        void SpawnRing(Vector3 position, float noise)
        {
            var material = RevealShells.Material(new Color(1f, 0.85f, 0.5f, 0.35f), 0f);
            if (!material || !root) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(go.GetComponent<Collider>()); // not even for a frame: cars drive through the rings
            go.name = "NoiseRing";
            go.transform.SetParent(root, false);
            go.transform.position = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rings.Add((go.transform, material, Time.time));
        }

        // ================= The village (every machine) =================

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        void BuildVillage()
        {
            root = ArenaKit.Root("NightHuntVillage");
            var random = new System.Random(6661);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            // The ground, and a wall all round (the village is closed: no way out in the dark).
            float span = half * 2f;
            ArenaKit.Box(root, "Ground", At(0f, 0f, -0.5f), new Vector3(span + 4f, 1f, span + 4f), Mud, art: "HauntFloor");
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                Vector3 size = Abs(along * (span + 2f) + normal * 1.2f + Vector3.up * 5f);
                ArenaKit.LongBox(root, "Wall", center + normal * (half + 0.6f) + Vector3.up * 2.5f, size, Stone, "HauntWall");
            }

            // Hiders start round the edge, facing in (nothing random is put on these spots).
            float e = half - 14f;
            foreach (var (x, z) in new[]
                     {
                         (-e, -e), (e, e), (e, -e), (-e, e), (0f, -e), (0f, e), (-e, 0f), (e, 0f),
                         (-e * 0.5f, -e), (e * 0.5f, e), (e, -e * 0.5f), (-e, e * 0.5f), (e * 0.5f, -e), (-e * 0.5f, e), (-e, -e * 0.5f), (e, e * 0.5f),
                     })
                hiderSpots.Add(At(x, z));

            // Middle: the chapel. East: the graveyard. West: the dead forest. South: the hamlet. North: the burnt farm.
            // The corners east: the lumber mill (north) and the crypt hollow (south).
            BuildChapel();
            BuildHideouts(R);
            BuildGraveyard(R);
            BuildForest(R);
            BuildHamlet(R);
            BuildFarm(R);
            BuildLumberMill(R);
            BuildCryptHollow(R);
            BuildLamps();

            // The hunters wait in the chapel; the bots walk a grid.
            foreach (var (x, z) in new[] { (-3.5f, -2f), (3.5f, -2f), (-3.5f, 6f), (3.5f, 6f) })
                hunterSpots.Add(At(x, z));
            for (int x = -120; x <= 120; x += 40)
                for (int z = -120; z <= 120; z += 40)
                    patrol.Add(At(x, z));
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>A random piece may go at (x, z): not on a hider's start (a car must fit there, with room round it).</summary>
        bool Free(float x, float z, float room = 7f)
        {
            Vector3 p = At(x, z);
            foreach (var spot in hiderSpots)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(spot.x, spot.z)) < room) return false;
            return true;
        }

        /// <summary>A modelled piece where there is a model for <paramref name="key"/>, nothing otherwise (decoration only).</summary>
        GameObject ArtOnly(string name, Vector3 middle, Vector3 size, string key, Quaternion? rotation = null)
        {
            var go = ArenaKit.Box(root, name, middle, size, Color.black, rotation, collider: false);
            if (ArenaKit.Dress(go, key)) return go;
            Destroy(go);
            return null;
        }

        static bool HasArt(string key) => PartyArt.Instance && PartyArt.Instance.Get(key);

        /// <summary>
        /// Something to bump into whose model is wider than what stops a car (a cross's arms, a lamp's arm, a tree's
        /// branches): a collider of <paramref name="solid"/> size, and the model in its own box of
        /// <paramref name="look"/> size. Without a model the plain collider box shows.
        /// </summary>
        void Solid(string name, Vector3 middle, Vector3 solid, Vector3 look, Color color, string key, Quaternion? rotation = null)
        {
            var box = ArenaKit.Box(root, name, middle, solid, color, rotation);
            if (!HasArt(key)) return;
            box.GetComponent<Renderer>().enabled = false;
            ArtOnly(name + "Look", middle, look, key, rotation);
        }

        /// <summary>
        /// A wall of a building turned <paramref name="turn"/>: built along its own Z (the wall models' length axis),
        /// as <see cref="ArenaKit.LongBox"/> does for walls that are not turned.
        /// </summary>
        GameObject TurnedWall(string name, Vector3 middle, Vector3 size, Color color, string key, Quaternion turn, bool collider = true)
        {
            if (size.x > size.z)
            {
                size = new Vector3(size.z, size.y, size.x);
                turn *= Quaternion.Euler(0f, 90f, 0f);
            }
            return ArenaKit.Box(root, name, middle, size, color, turn, collider, key);
        }

        // The chapel in the middle: the hunters' den. A nave with a wide door south and a narrow one north, pews, an
        // altar, a bell tower at the back; hiders who dare can slip in and out.
        void BuildChapel()
        {
            float w = 22f, l = 30f, h = 8f, t = 1f;
            var wall = new Color(0.3f, 0.29f, 0.3f);
            void Wall(string name, float x, float z, float sx, float sz) =>
                ArenaKit.LongBox(root, name, At(x, z, h * 0.5f), new Vector3(sx, h, sz), wall, "HauntChapelWall");
            Wall("ChapelWall_W", -w * 0.5f, 0f, t, l);
            Wall("ChapelWall_E", w * 0.5f, 0f, t, l);
            // South front: a 7 m door in the middle; north back: a 4 m door.
            Wall("ChapelWall_SW", -w * 0.25f - 1.75f, -l * 0.5f, w * 0.5f - 3.5f, t);
            Wall("ChapelWall_SE", w * 0.25f + 1.75f, -l * 0.5f, w * 0.5f - 3.5f, t);
            Wall("ChapelWall_NW", -w * 0.25f - 1f, l * 0.5f, w * 0.5f - 2f, t);
            Wall("ChapelWall_NE", w * 0.25f + 1f, l * 0.5f, w * 0.5f - 2f, t);
            ArenaKit.Box(root, "ChapelRoof", At(0f, 0f, h + 1.5f), new Vector3(w + 2f, 3f, l + 2f), new Color(0.16f, 0.15f, 0.16f),
                collider: false, art: "HauntChapelRoof");
            ArenaKit.Box(root, "BellTower", At(0f, l * 0.5f + 3.5f, 9f), new Vector3(6f, 18f, 6f), wall, art: "HauntSteeple");
            ArenaKit.Box(root, "Altar", At(0f, l * 0.5f - 4f, 0.6f), new Vector3(5f, 1.2f, 2f), Stone, art: "HauntAltar");
            for (int row = 0; row < 3; row++)
                for (int s = -1; s <= 1; s += 2)
                    ArenaKit.Box(root, "Pew", At(s * 5.5f, 2f + row * 4.5f, 0.5f), new Vector3(6f, 1f, 1.2f), Wood, art: "HauntPew");
            hidingPlaces.Add(At(-8f, 11f));
            hidingPlaces.Add(At(8f, 11f));
        }

        // East: the graveyard - long crooked rows of stones and crosses behind a rusted fence, a lane down the middle,
        // a row of crypts at the far end to hide behind.
        void BuildGraveyard(System.Func<float, float, float> R)
        {
            for (int row = 0; row < 12; row++)
                for (int col = 0; col < 10; col++)
                {
                    float x = 36f + col * 7.5f + R(-1.2f, 1.2f), z = -52f + row * 9.5f + R(-1.5f, 1.5f);
                    if (Mathf.Abs(z) < 5f) continue; // the lane
                    if (R(0f, 1f) < 0.12f || Built(x, z)) continue; // a gap here and there
                    var tilt = Quaternion.Euler(R(-12f, 12f), R(-25f, 25f), R(-10f, 10f));
                    bool cross = (row * 7 + col) % 4 == 0;
                    if (cross) Solid("Cross", At(x, z, 1.1f), new Vector3(0.3f, 2.2f, 0.3f), new Vector3(1.2f, 2.2f, 0.25f), Stone, "HauntCross", tilt);
                    else ArenaKit.Box(root, "Grave", At(x, z, 0.7f), new Vector3(1f, 1.4f, 0.35f), Stone, tilt, art: "HauntGrave");
                }
            foreach (float z in new[] { -38f, 38f }) // the great crypt between them (BuildHideouts)
            {
                ArenaKit.Box(root, "Crypt", At(118f, z, 2.5f), new Vector3(10f, 5f, 8f), Stone, art: "HauntCrypt");
                hidingPlaces.Add(At(127f, z));
            }
            // A crypt among the stones too, and dead trees leaning over them.
            ArenaKit.Box(root, "Crypt", At(70f, 26f, 2.5f), new Vector3(10f, 5f, 8f), Stone, Quaternion.Euler(0f, 90f, 0f), art: "HauntCrypt");
            hidingPlaces.Add(At(70f, 34f));
            for (int i = 0; i < 9; i++) DeadTree(R, R(34f, 110f), R(-58f, 58f));
            // The fence: the west side but for the lane, north and south; the east open to the crypts.
            ArenaKit.LongBox(root, "GraveFence_W", At(30f, -33f, 0.6f), new Vector3(0.3f, 1.2f, 56f), Rust, "HauntFence");
            ArenaKit.LongBox(root, "GraveFence_W", At(30f, 33f, 0.6f), new Vector3(0.3f, 1.2f, 56f), Rust, "HauntFence");
            ArenaKit.LongBox(root, "GraveFence_N", At(70f, 61f, 0.6f), new Vector3(80f, 1.2f, 0.3f), Rust, "HauntFence");
            ArenaKit.LongBox(root, "GraveFence_S", At(70f, -61f, 0.6f), new Vector3(80f, 1.2f, 0.3f), Rust, "HauntFence");
        }

        // West: the dead forest - bare trunks close together, scarecrows between them, two muddy tracks through it and a
        // clearing with a burnt hut.
        void BuildForest(System.Func<float, float, float> R)
        {
            for (int i = 0; i < 260; i++)
            {
                float x = R(-152f, -34f), z = R(-152f, 152f);
                if (Mathf.Abs(z) < 6f && x > -40f) continue;                     // the way into the village
                if (Mathf.Abs(z) < 4.5f || Mathf.Abs(x + 95f) < 4.5f) continue;   // the tracks
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-118f, 70f)) < 14f) continue; // the clearing
                DeadTree(R, x, z);
            }
            RuinedHouse(At(-118f, 70f), 90f, 9f, 8f, R);
            for (int i = 0; i < 10; i++)
                Scarecrow(At(R(-140f, -40f), R(-140f, 140f)), R(0f, 360f));
            hidingPlaces.Add(At(-70f, -40f));
            hidingPlaces.Add(At(-60f, 55f));
            hidingPlaces.Add(At(-130f, -110f));
            hidingPlaces.Add(At(-125f, 120f));
        }

        // A bare, twisted tree (the model) or a trunk with two branches (plain shapes); nothing on a hider's start.
        void DeadTree(System.Func<float, float, float> R, float x, float z)
        {
            if (!Free(x, z) || Built(x, z)) return;
            float height = R(7f, 12f);
            var trunk = ArenaKit.Cylinder(root, "Trunk", At(x, z, height * 0.5f), R(0.6f, 1f), height, DeadWood, collider: true);
            if (HasArt("HauntTree"))
            {
                trunk.GetComponent<Renderer>().enabled = false;
                ArtOnly("Tree", At(x, z, height * 0.5f), new Vector3(5f, height, 5f), "HauntTree", Quaternion.Euler(0f, R(0f, 360f), 0f));
                return;
            }
            for (int b = 0; b < 2; b++)
            {
                float yaw = R(0f, 360f), up = R(30f, 55f), at = height * R(0.55f, 0.85f);
                var turn = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(up, 0f, 0f);
                ArenaKit.Box(root, "Branch", At(x, z, at) + turn * Vector3.forward * 1.3f, new Vector3(0.25f, 0.25f, 2.8f), DeadWood, turn, collider: false);
            }
        }

        void Scarecrow(Vector3 foot, float yaw)
        {
            if (ArtOnly("Scarecrow", foot + Vector3.up * 1.4f, new Vector3(1.6f, 2.8f, 0.5f), "HauntScarecrow", Quaternion.Euler(0f, yaw, 0f))) return;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            ArenaKit.Box(root, "ScarecrowPost", foot + Vector3.up * 1.3f, new Vector3(0.18f, 2.6f, 0.18f), Wood, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowArms", foot + Vector3.up * 2f, new Vector3(1.6f, 0.15f, 0.15f), Wood, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowBody", foot + Vector3.up * 1.7f, new Vector3(0.7f, 0.9f, 0.35f), Hay, turn, collider: false);
            ArenaKit.Box(root, "ScarecrowHead", foot + Vector3.up * 2.45f, new Vector3(0.45f, 0.45f, 0.45f), new Color(0.35f, 0.25f, 0.12f), turn, collider: false);
        }

        // South: the abandoned hamlet - two rows of sheds open on one side (a car fits inside, lights off), roofless
        // houses with gaping doors, rusting wrecks, crates, two old wells.
        void BuildHamlet(System.Func<float, float, float> R)
        {
            var sheds = new[]
            {
                (-60f, -65f, 0f), (-25f, -72f, 0f), (25f, -70f, 180f), (60f, -62f, 90f), (0f, -40f, 270f),
                (-15f, -118f, 0f), (20f, -125f, 180f), (55f, -112f, 270f), (90f, -95f, 90f), (-20f, -95f, 90f), (85f, -135f, 0f),
            };
            foreach (var (x, z, yaw) in sheds) Shed(At(x, z), yaw);
            var houses = new[] { (-5f, -88f, 0f, 12f, 10f), (35f, -92f, 90f, 10f, 9f), (75f, -78f, 180f, 11f, 10f), (40f, -145f, 0f, 12f, 9f), (-25f, -142f, 90f, 10f, 10f) };
            foreach (var (x, z, yaw, w, d) in houses) RuinedHouse(At(x, z), yaw, w, d, R);
            ArenaKit.Cylinder(root, "Well", At(0f, -62f, 0.6f), 3f, 1.2f, Stone, collider: true, art: "HauntWell");
            ArenaKit.Cylinder(root, "Well", At(60f, -128f, 0.6f), 3f, 1.2f, Stone, collider: true, art: "HauntWell");
            for (int i = 0; i < 18; i++)
            {
                float x = R(-30f, 100f), z = R(-152f, -42f);
                if (!Free(x, z) || Built(x, z)) continue;
                ArenaKit.Box(root, "Wreck", At(x, z, 0.8f), new Vector3(2f, 1.6f, 4.4f), Rust, Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-6f, 6f)), art: "HauntWreck");
            }
            for (int i = 0; i < 30; i++)
            {
                float x = R(-30f, 100f), z = R(-152f, -32f), s = R(1.1f, 1.6f);
                if (!Free(x, z) || Built(x, z)) continue;
                ArenaKit.Box(root, "Crate", At(x, z, s * 0.5f), Vector3.one * s, Wood, Quaternion.Euler(0f, R(0f, 90f), 0f), art: "HauntCrate");
            }
            for (int i = 0; i < 6; i++)
            {
                float x = R(-30f, 100f), z = R(-152f, -40f);
                if (!Built(x, z)) DeadTree(R, x, z);
            }
        }

        /// <summary>Something already stands at (x, z): inside a shed or a house (where a car must fit), or a well.</summary>
        bool Built(float x, float z)
        {
            Vector3 p = At(x, z);
            foreach (var spot in hidingPlaces)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(spot.x, spot.z)) < 8f) return true;
            foreach (var (middle, radius) in reserved)
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(middle.x, middle.z)) < radius) return true;
            return false;
        }

        // ================= Hideouts: places a car fits into or behind =================

        // Room kept for a hideout: nothing scattered at random lands there.
        readonly List<(Vector3 middle, float radius)> reserved = new();

        void Reserve(Vector3 middle, float radius) => reserved.Add((middle, radius));

        /// <summary>
        /// Every hideout of the village, placed before anything is scattered: an open barn, a big crypt a car drives into,
        /// drain pipes, tarp shelters, bus wrecks, piles of crushed cars, ruined corners, forts of hay, and thickets of
        /// thorn and tall grass a car can sink into (those stop nothing).
        /// </summary>
        void BuildHideouts(System.Func<float, float, float> R)
        {
            Barn(At(-22f, 100f), 0f);
            BigCrypt(At(118f, 0f), 270f);
            Culvert(At(-95f, -100f), 0f);
            Culvert(At(65f, -95f), 0f);
            foreach (var (x, z, yaw) in new[] { (-60f, -88f, 20f), (-130f, 30f, 110f), (-80f, 125f, 250f), (75f, -50f, 0f), (-12f, -55f, 90f), (140f, 58f, 180f), (115f, 60f, 0f) })
                Tarp(At(x, z), yaw);
            foreach (var (x, z, yaw) in new[] { (-70f, 20f, 30f), (17f, -140f, 90f), (-120f, -135f, 300f) })
                Bus(At(x, z), yaw);
            foreach (var (x, z) in new[] { (110f, 150f), (122f, 150f), (134f, 151f), (150f, 112f), (150f, 100f) })
                LogPile(At(x, z), R(80f, 100f));
            foreach (var (x, z, yaw) in new[] { (-140f, -60f, 0f), (-55f, 95f, 90f), (95f, -58f, 180f), (55f, 145f, 270f), (-48f, -140f, 0f) })
                RuinCorner(At(x, z), yaw);
            foreach (var (x, z, yaw) in new[] { (10f, 100f, 0f), (34f, 84f, 90f) })
                HayFort(At(x, z), yaw);
            foreach (var (x, z) in new[] { (50f, 20f), (90f, -20f), (60f, -45f), (100f, 45f), (130f, -120f), (112f, -95f), (140f, -140f), (86f, 40f) })
                GraveHole(At(x, z), R(0f, 360f));

            // Thorn thickets and patches of tall grass: across the forest, round the farm's field, by the graveyard
            // fence and in the hollows.
            Scatter(R, 30, -150f, -36f, -150f, 150f, Bush);
            Scatter(R, 10, -30f, 100f, -150f, -35f, Bush);
            Scatter(R, 8, 30f, 150f, -60f, 60f, Bush);
            Scatter(R, 8, 100f, 150f, -150f, -70f, Bush);
            Scatter(R, 12, -150f, -36f, -150f, 150f, TallGrass);
            Scatter(R, 14, -12f, 60f, 70f, 140f, TallGrass);
            Scatter(R, 4, -30f, 100f, -150f, -35f, TallGrass);
        }

        void Scatter(System.Func<float, float, float> R, int count, float x0, float x1, float z0, float z1, System.Action<Vector3, float> place)
        {
            for (int i = 0; i < count; i++)
            {
                float x = R(x0, x1), z = R(z0, z1);
                if (!Free(x, z, 9f) || Built(x, z) || (Mathf.Abs(x) < 20f && Mathf.Abs(z) < 26f)) continue; // not in the chapel
                place(At(x, z), R(0f, 360f));
            }
        }

        /// <summary>
        /// A hideout of solid parts (local centre and size, in the hideout's turn) dressed with one model of
        /// <paramref name="look"/> size; without the model the parts show as plain boxes.
        /// </summary>
        void Hut(string name, Vector3 middle, Quaternion turn, Vector3 look, string key, Color color, params (Vector3 at, Vector3 size)[] parts)
        {
            bool modelled = HasArt(key);
            foreach (var (at, size) in parts)
            {
                var box = ArenaKit.Box(root, name, middle + turn * at, size, color, turn);
                if (modelled) box.GetComponent<Renderer>().enabled = false;
            }
            if (modelled) ArtOnly(name + "Look", middle + Vector3.up * look.y * 0.5f, look, key, turn);
        }

        // A tall open barn: a car drives in at one end and out at the other; hay against the walls inside.
        void Barn(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            float w = 14f, l = 20f, h = 6f;
            TurnedWall("BarnWall", middle + turn * new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.5f, h, l), Wood, "HauntBarnWall", turn);
            TurnedWall("BarnWall", middle + turn * new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.5f, h, l), Wood, "HauntBarnWall", turn);
            foreach (float end in new[] { -l * 0.5f, l * 0.5f })
                foreach (float side in new[] { -5f, 5f })
                    TurnedWall("BarnWall", middle + turn * new Vector3(side, h * 0.5f, end), new Vector3(4f, h, 0.5f), Wood, "HauntBarnWall", turn);
            ArenaKit.Box(root, "BarnRoof", middle + turn * new Vector3(0f, h + 2f, 0f), new Vector3(w + 1f, 4f, l + 1f),
                new Color(0.2f, 0.13f, 0.09f), turn, collider: false, art: "HauntBarnRoof");
            ArenaKit.Box(root, "Hay", middle + turn * new Vector3(-4.5f, 1f, -4f), new Vector3(3f, 2f, 3f), Hay, turn, art: "HauntHay");
            ArenaKit.Box(root, "Hay", middle + turn * new Vector3(4.5f, 1f, 5f), new Vector3(3f, 2f, 3f), Hay, turn, art: "HauntHay");
            Reserve(middle, 14f);
            hidingPlaces.Add(middle + turn * new Vector3(-3f, 0f, 3f));
            hidingPlaces.Add(middle + turn * new Vector3(3f, 0f, -3f));
        }

        // A great crypt with its doors fallen in: a dark hall a car drives into, open toward yaw.
        void BigCrypt(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Hut("BigCrypt", middle, turn, new Vector3(12f, 7f, 14f), "HauntBigCrypt", Stone,
                (new Vector3(0f, 3.5f, -6.5f), new Vector3(12f, 7f, 1f)),
                (new Vector3(-5.5f, 3.5f, 0f), new Vector3(1f, 7f, 14f)),
                (new Vector3(5.5f, 3.5f, 0f), new Vector3(1f, 7f, 14f)),
                (new Vector3(-4f, 3.5f, 6.5f), new Vector3(3f, 7f, 1f)),
                (new Vector3(4f, 3.5f, 6.5f), new Vector3(3f, 7f, 1f)),
                (new Vector3(0f, 6.5f, 0f), new Vector3(12f, 1f, 14f)));
            Reserve(middle, 11f);
            hidingPlaces.Add(middle + turn * new Vector3(0f, 0f, -2f));
        }

        // A big concrete drain pipe half sunk in the mud, a car's width inside: in at one end, out at the other.
        void Culvert(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Hut("Culvert", middle, turn, new Vector3(5f, 4.6f, 12f), "HauntCulvert", Stone,
                (new Vector3(-2.2f, 2.3f, 0f), new Vector3(0.6f, 4.6f, 12f)),
                (new Vector3(2.2f, 2.3f, 0f), new Vector3(0.6f, 4.6f, 12f)),
                (new Vector3(0f, 4.3f, 0f), new Vector3(5f, 0.6f, 12f)));
            Reserve(middle, 9f);
            hidingPlaces.Add(middle);
        }

        // A torn tarp sagging on four poles: a roof over a parked car, open on every side.
        void Tarp(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var poles = new List<(Vector3, Vector3)>();
            foreach (float x in new[] { -3.3f, 3.3f })
                foreach (float z in new[] { -4.3f, 4.3f })
                    poles.Add((new Vector3(x, 1.5f, z), new Vector3(0.2f, 3f, 0.2f)));
            Hut("Tarp", middle, turn, new Vector3(7f, 3f, 9f), "HauntTarp", Wood, poles.ToArray());
            if (!HasArt("HauntTarp"))
                ArenaKit.Box(root, "TarpSheet", middle + turn * new Vector3(0f, 3f, 0f), new Vector3(7f, 0.1f, 9f), new Color(0.2f, 0.22f, 0.16f), turn, collider: false);
            Reserve(middle, 7f);
            hidingPlaces.Add(middle);
        }

        // A burnt-out bus on its rims: a long wall to park behind.
        void Bus(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, R0(middle) * 4f);
            Hut("Bus", middle, turn, new Vector3(2.6f, 3.2f, 11f), "HauntBus", Rust, (new Vector3(0f, 1.6f, 0f), new Vector3(2.6f, 3.2f, 11f)));
            Reserve(middle, 8f);
            hidingPlaces.Add(middle + turn * new Vector3(3.5f, 0f, 0f));
        }

        // A tilt from where it stands (-1..1), the same on every machine.
        static float R0(Vector3 p) => Mathf.PerlinNoise(p.x * 0.13f, p.z * 0.13f) * 2f - 1f;

        // Felled trunks piled high against the mill's edge: a wall of timber, the pale cut ends showing.
        void LogPile(Vector3 middle, float yaw)
        {
            LogStack(middle, yaw, 5f, 3, 1.1f, true);
            Reserve(middle, 5f);
        }

        /// <summary>
        /// Logs lying along the stack's local Z in a pyramid, <paramref name="rows"/> on the ground and one fewer on each row
        /// above; one solid box stops a car, the logs themselves have no collider.
        /// </summary>
        void LogStack(Vector3 middle, float yaw, float length, int rows, float thick, bool cutEnds = false)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            float rise = thick * 0.866f;
            float height = thick + (rows - 1) * rise;
            var box = ArenaKit.Box(root, "LogStack", middle + Vector3.up * height * 0.5f, new Vector3(rows * thick, height, length), Bark, turn);
            box.GetComponent<Renderer>().enabled = false;
            var lying = turn * Quaternion.Euler(90f, 0f, 0f);
            for (int row = 0; row < rows; row++)
                for (int i = 0; i < rows - row; i++)
                {
                    float x = (i - (rows - row - 1) * 0.5f) * thick;
                    // Trunks are never cut quite even: each its own length, so no two ends line up.
                    float along = ((row * 3 + i * 5) % 4 - 1.5f) * 0.09f;
                    Vector3 at = middle + turn * new Vector3(x, thick * 0.5f + row * rise, along);
                    var log = ArenaKit.Cylinder(root, "Log", at, thick * 0.96f, length, (row + i) % 2 == 0 ? Bark : DarkBark);
                    log.transform.rotation = lying;
                    if (!cutEnds) continue;
                    var core = ArenaKit.Cylinder(root, "LogCore", at, thick * 0.76f, length + 0.05f, SawnWood);
                    core.transform.rotation = lying;
                }
        }

        // What is left of a burnt house: its back wall with the chimney still standing in the middle and the stumps of
        // the side walls; a car tucks in against it, open toward yaw.
        void RuinCorner(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Hut("RuinCorner", middle, turn, new Vector3(7f, 7f, 7f), "HauntRuinCorner", new Color(0.14f, 0.12f, 0.11f),
                (new Vector3(0f, 2f, -3.1f), new Vector3(7f, 4f, 0.8f)),
                (new Vector3(-3.1f, 2f, -1.6f), new Vector3(0.8f, 4f, 3f)),
                (new Vector3(3.1f, 2f, -1.6f), new Vector3(0.8f, 4f, 3f)),
                (new Vector3(0f, 3.5f, -2.75f), new Vector3(1.5f, 7f, 1.5f)));
            Reserve(middle, 7f);
            hidingPlaces.Add(middle + turn * new Vector3(0f, 0f, 0.5f));
        }

        // Hay bales stacked into a wall on three sides: a fort in the field, open toward yaw.
        void HayFort(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            TurnedWall("HayWall", middle + turn * new Vector3(0f, 1.5f, -5f), new Vector3(10f, 3f, 3f), Hay, "HauntHayWall", turn);
            TurnedWall("HayWall", middle + turn * new Vector3(-5f, 1.5f, 0.75f), new Vector3(3f, 3f, 8.5f), Hay, "HauntHayWall", turn);
            TurnedWall("HayWall", middle + turn * new Vector3(5f, 1.5f, 0.75f), new Vector3(3f, 3f, 8.5f), Hay, "HauntHayWall", turn);
            Reserve(middle, 9f);
            hidingPlaces.Add(middle);
        }

        // A dead thorn thicket: nothing stops a car in it, but a car in it is hard to see.
        void Bush(Vector3 foot, float yaw)
        {
            if (ArtOnly("Bush", foot + Vector3.up * 0.85f, new Vector3(3.5f, 1.7f, 3.5f), "HauntBush", Quaternion.Euler(0f, yaw, 0f))) return;
            ArenaKit.Box(root, "Bush", foot + Vector3.up * 0.7f, new Vector3(3f, 1.4f, 3f), new Color(0.13f, 0.12f, 0.08f), Quaternion.Euler(0f, yaw, 0f), collider: false);
        }

        // Tall dead grass, higher than a car's roof: drive in and vanish.
        void TallGrass(Vector3 foot, float yaw)
        {
            if (ArtOnly("TallGrass", foot + Vector3.up * 0.9f, new Vector3(6f, 1.8f, 6f), "HauntTallGrass", Quaternion.Euler(0f, yaw, 0f))) return;
            ArenaKit.Box(root, "TallGrass", foot + Vector3.up * 0.75f, new Vector3(6f, 1.5f, 6f), new Color(0.3f, 0.28f, 0.16f), Quaternion.Euler(0f, yaw, 0f), collider: false);
        }

        // A freshly dug grave: a dark pit and its heap of earth, a shovel left in it (nothing to bump into).
        void GraveHole(Vector3 foot, float yaw)
        {
            if (!Free(foot.x - center.x, foot.z - center.z, 5f)) return;
            Reserve(foot, 3f);
            if (ArtOnly("GraveHole", foot + Vector3.up * 0.4f, new Vector3(2f, 0.8f, 3.5f), "HauntGraveHole", Quaternion.Euler(0f, yaw, 0f))) return;
            ArenaKit.Box(root, "GraveHeap", foot + Vector3.up * 0.3f, new Vector3(1.6f, 0.6f, 1.6f), Mud * 0.8f, Quaternion.Euler(0f, yaw, 0f), collider: false);
        }

        // A shed, its open side toward yaw: three walls and a sagging roof over a car-sized floor.
        void Shed(Vector3 middle, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            float w = 7f, d = 8f, h = 3.6f;
            TurnedWall("ShedBack", middle + turn * new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, 0.4f), Wood, "HauntShedWall", turn);
            TurnedWall("ShedSide", middle + turn * new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.4f, h, d), Wood, "HauntShedWall", turn);
            TurnedWall("ShedSide", middle + turn * new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.4f, h, d), Wood, "HauntShedWall", turn);
            ArenaKit.Box(root, "ShedRoof", middle + turn * new Vector3(0f, h + 0.25f, 0f), new Vector3(w + 0.8f, 0.4f, d + 0.8f),
                new Color(0.18f, 0.12f, 0.08f), turn, collider: false, art: "HauntShedRoof");
            hidingPlaces.Add(middle + turn * new Vector3(0f, 0f, 1f));
        }

        // A burnt, roofless house: four broken walls of uneven height, a doorway wide enough for a car toward yaw.
        void RuinedHouse(Vector3 middle, float yaw, float w, float d, System.Func<float, float, float> R)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var burnt = new Color(0.14f, 0.12f, 0.11f);
            float door = 4.5f, side = (w - door) * 0.5f;
            void Part(float x, float z, float sx, float sz)
            {
                float h = R(1.8f, 4.5f);
                TurnedWall("RuinWall", middle + turn * new Vector3(x, h * 0.5f, z), new Vector3(sx, h, sz), burnt, "HauntRuinWall", turn);
            }
            Part(0f, -d * 0.5f, w, 0.8f);
            Part(-w * 0.5f, 0f, 0.8f, d);
            Part(w * 0.5f, 0f, 0.8f, d);
            Part(-(door + side) * 0.5f, d * 0.5f, side, 0.8f);
            Part((door + side) * 0.5f, d * 0.5f, side, 0.8f);
            hidingPlaces.Add(middle);
        }

        // North: a burnt farm - the farmhouse and the barn in ruins, a field of hay bales and scarecrows, a dead orchard.
        void BuildFarm(System.Func<float, float, float> R)
        {
            var burnt = new Color(0.14f, 0.12f, 0.11f);
            (float x, float z, float sx, float sz)[] walls =
            {
                (-30f, 55f, 18f, 0.8f), (-39f, 64f, 0.8f, 18f), (-30f, 73f, 10f, 0.8f), (-21f, 60f, 0.8f, 9f),
                (25f, 50f, 0.8f, 26f), (45f, 50f, 0.8f, 26f), (35f, 63f, 20f, 0.8f),
                (60f, 95f, 0.8f, 30f), (84f, 95f, 0.8f, 30f), (72f, 110f, 24f, 0.8f), (66f, 80f, 12f, 0.8f),
            };
            foreach (var (x, z, sx, sz) in walls)
            {
                float height = R(1.8f, 5f);
                ArenaKit.LongBox(root, "RuinWall", At(x, z, height * 0.5f), new Vector3(sx, height, sz), burnt, "HauntRuinWall");
            }
            RuinedHouse(At(-10f, 125f), 180f, 12f, 10f, R);
            RuinedHouse(At(25f, 140f), 180f, 10f, 9f, R);
            // The field: bales in loose rows, scarecrows standing guard.
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 5; col++)
                {
                    float x = -10f + col * 12f + R(-2f, 2f), z = 80f + row * 10f + R(-2f, 2f);
                    if (R(0f, 1f) < 0.35f || !Free(x, z) || Built(x, z)) continue;
                    ArenaKit.Box(root, "Hay", At(x, z, 1f), new Vector3(3f, 2f, 3f), Hay, Quaternion.Euler(0f, R(0f, 90f), 0f), art: "HauntHay");
                }
            foreach (var (x, z, yaw) in new[] { (0f, 70f, 180f), (30f, 100f, 200f), (-12f, 82f, 160f), (50f, 125f, 190f) })
                Scarecrow(At(x, z), yaw);
            // The dead orchard along the back wall.
            for (int col = 0; col < 12; col++)
                for (int row = 0; row < 2; row++)
                {
                    float x = -25f + col * 10f + R(-1.5f, 1.5f), z = 147f - row * 9f + R(-1.5f, 1.5f);
                    if (!Built(x, z)) DeadTree(R, x, z);
                }
            hidingPlaces.Add(At(-30f, 65f));
            hidingPlaces.Add(At(35f, 55f));
            hidingPlaces.Add(At(72f, 95f));
        }

        // North-east corner: the lumber mill - an open saw shed a car can slip through, rows of stacked logs, a timber
        // fence, stacks of sawn planks and crates between.
        void BuildLumberMill(System.Func<float, float, float> R)
        {
            BuildSawShed(At(128f, 116f));
            for (int row = 0; row < 6; row++)
                for (int col = 0; col < 5; col++)
                {
                    float x = 108f + col * 9f, z = 72f + row * 13f;
                    if (!Free(x, z, 9f) || Built(x, z) || R(0f, 1f) < 0.2f) continue;
                    float yaw = 90f + R(-12f, 12f);
                    // Some waist-high, some piled over a car's roof.
                    LogStack(At(x, z), yaw, 5f, R(0f, 1f) < 0.45f ? 3 : 2, 0.8f);
                }
            foreach (var (x, z, length) in new[] { (103f, 105f, 60f), (130f, 92f, 30f) })
                ArenaKit.LongBox(root, "MillFence", At(x, z, 0.6f), new Vector3(0.3f, 1.2f, length), Wood, "HauntFence");
            for (int i = 0; i < 20; i++)
            {
                float x = R(104f, 152f), z = R(66f, 152f), s = R(1.1f, 1.6f), yaw = R(0f, 90f);
                if (!Free(x, z) || Built(x, z)) continue;
                if (i % 2 == 0) ArenaKit.Box(root, "Crate", At(x, z, s * 0.5f), Vector3.one * s, Wood, Quaternion.Euler(0f, yaw, 0f), art: "HauntCrate");
                else ArenaKit.Box(root, "Planks", At(x, z, s * 0.3f), new Vector3(s, s * 0.6f, s * 3f), SawnWood, Quaternion.Euler(0f, yaw, 0f));
            }
            hidingPlaces.Add(At(112f, 98f));
            hidingPlaces.Add(At(139f, 124f));
        }

        // The saw shed: a roof on four posts, open all round, a long saw bench down the middle with its round blade
        // standing up through it and a trunk waiting on it. Hiders tuck in beside the bench.
        void BuildSawShed(Vector3 middle)
        {
            const float w = 16f, l = 12f, h = 5.5f;
            foreach (var (sx, sz) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                ArenaKit.Box(root, "ShedPost", middle + new Vector3(sx * (w * 0.5f - 0.4f), h * 0.5f, sz * (l * 0.5f - 0.4f)), new Vector3(0.5f, h, 0.5f), Wood);
            ArenaKit.Box(root, "ShedRoof", middle + Vector3.up * (h + 0.2f), new Vector3(w + 1f, 0.4f, l + 1f), DarkBark, collider: false);
            ArenaKit.Box(root, "SawBench", middle + Vector3.up * 0.5f, new Vector3(7f, 1f, 1.8f), SawnWood);
            // The blade's axis along Z: a disc standing in the bench's length.
            var blade = ArenaKit.Cylinder(root, "SawBlade", middle + new Vector3(1.4f, 1.15f, 0f), 2.6f, 0.08f, new Color(0.5f, 0.52f, 0.55f));
            blade.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var trunk = ArenaKit.Cylinder(root, "SawLog", middle + new Vector3(-2f, 1.42f, 0f), 0.8f, 3f, Bark);
            trunk.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Reserve(middle, 11f);
            hidingPlaces.Add(middle + new Vector3(-6f, 0f, 3f));
        }

        // South-east corner: the crypt hollow - an old burial ground among dead trees, its crypts in a ring round an altar.
        void BuildCryptHollow(System.Func<float, float, float> R)
        {
            Vector3 middle = At(122f, -112f);
            for (int i = 0; i < 5; i++)
            {
                var turn = Quaternion.Euler(0f, i * 72f + 20f, 0f);
                Vector3 at = middle + turn * Vector3.forward * 22f;
                Vector3 local = at - center;
                if (Mathf.Abs(local.x) > half - 8f || Mathf.Abs(local.z) > half - 8f || !Free(local.x, local.z, 9f)) continue;
                ArenaKit.Box(root, "Crypt", at + Vector3.up * 2.5f, new Vector3(10f, 5f, 8f), Stone, turn, art: "HauntCrypt");
                hidingPlaces.Add(middle + turn * Vector3.forward * 14f);
            }
            ArenaKit.Box(root, "Altar", middle + Vector3.up * 0.6f, new Vector3(5f, 1.2f, 2f), Stone, art: "HauntAltar");
            for (int i = 0; i < 45; i++)
            {
                float x = R(100f, 152f), z = R(-152f, -72f);
                Vector3 p = At(x, z);
                if (!Free(x, z, 6f) || Vector2.Distance(new Vector2(p.x, p.z), new Vector2(middle.x, middle.z)) < 6f || Built(x, z)) continue;
                var tilt = Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-12f, 12f));
                if (i % 5 == 0) Solid("Cross", At(x, z, 1.1f), new Vector3(0.3f, 2.2f, 0.3f), new Vector3(1.2f, 2.2f, 0.25f), Stone, "HauntCross", tilt);
                else ArenaKit.Box(root, "Grave", At(x, z, 0.7f), new Vector3(1f, 1.4f, 0.35f), Stone, tilt, art: "HauntGrave");
            }
            for (int i = 0; i < 14; i++)
            {
                float x = R(100f, 152f), z = R(-152f, -70f);
                if (!Built(x, z)) DeadTree(R, x, z);
            }
        }

        // Lamp posts along the paths, their sick light flickering and now and then dying.
        void BuildLamps()
        {
            var posts = new[]
            {
                (0f, -20f), (0f, -50f), (-20f, 0f), (-45f, 3f), (20f, 22f), (14f, -28f), (40f, -40f), (-40f, -40f), (0f, 40f), (-15f, 80f), (60f, 40f),
                (0f, -100f), (2f, -135f), (40f, -108f), (25f, 5f), (75f, 4f), (107f, 11f), (-75f, 5.5f), (-100.5f, 40f), (-100.5f, -60f), (-100.5f, 110f),
                (5f, 108f), (40f, 118f), (98f, 66f), (100f, -78f), (-60f, -130f), (-60f, 130f), (145f, 45f), (-125f, 5.5f), (90f, 140f),
            };
            int i = 0;
            foreach (var (x, z) in posts)
            {
                if (!Free(x, z, 4f) || Built(x, z)) continue;
                Solid("LampPost", At(x, z, 2.5f), new Vector3(0.35f, 5f, 0.35f), new Vector3(1.4f, 5.2f, 1.4f), Rust, "HauntLamp");
                var go = new GameObject("LampLight");
                go.transform.SetParent(root, false);
                go.transform.position = At(x, z, 4.8f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = LampGlow;
                light.range = 13f;
                light.shadows = LightShadows.None;
                lamps.Add((light, i++ * 3.7f, 1.6f));
            }
        }
    }
}
