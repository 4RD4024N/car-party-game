using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Langırt, the sumo's giant pinball table (Map_Sumo_Pinball, built by PrototypeBuilder.SumoPinball from
    /// SumoPinball.fbx): what moves and kicks on it.
    /// <list type="bullet">
    /// <item><b>The flippers</b> lie along the drain's V-shaped edge as its gates, a mouth between their tips always
    /// open. On a timetable each one warns (<see cref="Warn"/> seconds: its lights red and blinking), flicks up in
    /// <see cref="Flick"/> seconds - what leans on it is batted up the table - stands up for <see cref="Up"/> seconds,
    /// the edge under it bare, and drops back in <see cref="Drop"/> seconds, sweeping what is under it into the drain.
    /// The right one goes half a <see cref="Cycle"/> after the left. Kinematic bodies, turned about their pivots.</item>
    /// <item><b>The pop bumpers and the slingshots</b> kick a car that touches them: the bumpers straight away from
    /// their middle, the slingshots off their long face across the funnel. The host decides (it sees every car) and
    /// knocks the car where it is driven (<see cref="NetworkPlayer.Knock"/>); every machine hears of the kick
    /// (<see cref="PartyModeNet.SplashPing"/>) and flashes the cap, slams the ring, snaps the kicker.</item>
    /// <item><b>The lights</b>: the orbit's running arrows, the dome, the starts, the top lanes (lit under a car), the
    /// backglass's bulbs and its display, the beacon on the head, the spinner turning as a car goes under it, the
    /// other machines' screens and the players at them.</item>
    /// </list>
    /// <para>
    /// The timetable is a function of the seconds played (<see cref="GameManager.RoundElapsed"/>, the server's clock),
    /// so every machine swings the same flipper at the same moment with nothing synced; outside a round the flippers
    /// lie at rest. Through the sumo's sudden death the kickers kick harder (<see cref="FrenzyScale"/>) and every lamp
    /// runs faster. The flippers' colliders ride kinematic bodies, so the bots and the mode's hazards take no floor
    /// from them (BotDriver.FixedGroundUnder, SumoMode.FloorAt).
    /// </para>
    /// </summary>
    public class SumoPinballRig : MonoBehaviour
    {
        /// <summary>Where a flipper is in its turn.</summary>
        public enum FlipStage : byte { Rest, Warn, Flick, Up, Drop }

        [Serializable]
        public class Flipper
        {
            [Tooltip("The flipper's kinematic body, at its pivot.")]
            public Rigidbody body;
            [Tooltip("Markers: the pivot, the tip's middle at rest and flicked up.")]
            public Transform pivot, restTip, upTip;
            [Tooltip("The strip of light along its top (it rides the flipper) and the one in the floor beside it.")]
            public Renderer lamp, gate;
            [Tooltip("A light over the edge it guards, lit while that edge is bare.")]
            public Light warning;

            [NonSerialized] public Quaternion rest;
            [NonSerialized] public Vector3 at, restDir;
            [NonSerialized] public float swing, length, raise;
            [NonSerialized] public FlipStage stage;
            [NonSerialized] public bool ready;
        }

        [Serializable]
        public class Bumper
        {
            [Tooltip("The bumper's body (its origin its foot's middle).")]
            public Transform body;
            [Tooltip("The chrome ring that slams down on a hit.")]
            public Transform ring;
            [Tooltip("The cap and the ring of light in the floor round it: they flash on a hit.")]
            public Renderer cap, skirt;
            public Light flash;

            [NonSerialized] public float hitAt = -10f;
            [NonSerialized] public Vector3 ringRest, capScale;
        }

        [Serializable]
        public class Sling
        {
            [Tooltip("Markers: the two ends of its kicking face.")]
            public Transform faceA, faceB;
            [Tooltip("The kicker behind the band (it snaps out along the face's normal).")]
            public Transform kicker;
            [Tooltip("Its lamps: two under the cover, the arrows in the floor.")]
            public Renderer lamp;
            public Light flash;

            [NonSerialized] public float hitAt = -10f;
            [NonSerialized] public Vector3 middle, along, normal, kickerRest;
            [NonSerialized] public float half;
            [NonSerialized] public bool ready;
        }

        /// <summary>The table's working parts.</summary>
        [Serializable]
        public class Table
        {
            [Tooltip("The arena's middle (the jackpot dome's).")]
            public Transform centre;
            public Flipper[] flippers = Array.Empty<Flipper>();
            public Bumper[] bumpers = Array.Empty<Bumper>();
            public Sling[] slings = Array.Empty<Sling>();
            [Tooltip("A bumper's skirt radius (m): a car this near its middle is kicked.")]
            public float bumperRadius = 1.9f;
            [Tooltip("The outlanes (the ledges outside the slingshots): two opposite corners of each, one after the other.")]
            public Transform[] outlanes = Array.Empty<Transform>();
            [Tooltip("The middle of the drain's mouth, between the flippers' tips.")]
            public Transform mouth;
            [Tooltip("The top lanes' middles and their lamps, in the same order.")]
            public Transform[] lanes = Array.Empty<Transform>();
            public Renderer[] laneLamps = Array.Empty<Renderer>();
            public Renderer shootAgain, special;
            [Tooltip("The spinner's plate, on its axle.")]
            public Transform spinner;
        }

        /// <summary>Everything that only lights up or moves to be looked at.</summary>
        [Serializable]
        public class Show
        {
            public Renderer[] orbit = Array.Empty<Renderer>();
            public Renderer[] dome = Array.Empty<Renderer>();
            public Renderer[] bonus = Array.Empty<Renderer>();
            public Renderer[] bulbs = Array.Empty<Renderer>();
            public Renderer[] screens = Array.Empty<Renderer>();
            public Renderer starts, targets, glass, marquee;
            [Tooltip("The flashers: on the arch's plastics and in the bumpers' nest. They go off with every kick.")]
            public Renderer flashers;
            [Tooltip("The display's pages: one shown at a time.")]
            public GameObject[] pages = Array.Empty<GameObject>();
            public Transform beacon;
            public Transform[] people = Array.Empty<Transform>();
            public Light glassLight, drainLight;
        }

        [SerializeField] Table table = new();
        [SerializeField] Show show = new();

        // ================= The timetable (the same on every machine) =================

        /// <summary>Seconds played before the left flipper's first warning.</summary>
        public const float FirstWarn = 6f;
        /// <summary>Seconds from one flick of a flipper to its next; the right one goes half of it after the left.</summary>
        public const float Cycle = 12f;
        public const float Warn = 1.5f, Flick = 0.4f, Up = 2.2f, Drop = 0.8f;

        /// <summary>The velocity (m/s) a pop bumper sends a car off with, straight away from its middle.</summary>
        public const float BumperKick = 9f;
        /// <summary>The velocity (m/s) a slingshot's face sends a car off with, along the face's normal.</summary>
        public const float SlingKick = 10f;
        /// <summary>How much of a kick is upward (m/s), and how much of its own speed the car keeps through one.</summary>
        public const float KickLift = 1.2f, KickKeep = 0.25f;
        /// <summary>Seconds before a kicker kicks the same car again.</summary>
        public const float KickCooldown = 0.3f;
        /// <summary>The kickers' strength through the sumo's sudden death, as a share of their own.</summary>
        public const float FrenzyScale = 1.3f;

        const float FlashTime = 0.4f, RingSlam = 0.55f, RingTime = 0.22f, KickerReach = 0.6f, KickerTime = 0.25f;
        const float FlashLight = 70f;
        const int SlingPing = 16;         // a slingshot's number in a ping: this and up; a bumper's: its own index

        // Seconds since this flipper's warning last began (negative: its first is still to come).
        static float Since(float elapsed, int flipper)
        {
            float t = elapsed - FirstWarn - (flipper & 1) * (Cycle * 0.5f);
            return t < 0f ? t : Mathf.Repeat(t, Cycle);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>Where a flipper (0 the left, 1 the right) is <paramref name="elapsed"/> seconds into the round's play.</summary>
        public static FlipStage StageAt(float elapsed, int flipper)
        {
            float t = Since(elapsed, flipper);
            if (t < 0f) return FlipStage.Rest;
            if (t < Warn) return FlipStage.Warn;
            t -= Warn;
            if (t < Flick) return FlipStage.Flick;
            t -= Flick;
            if (t < Up) return FlipStage.Up;
            return t - Up < Drop ? FlipStage.Drop : FlipStage.Rest;
        }

        /// <summary>
        /// How far up a flipper is at that moment: 0 at rest along the drain's edge, 1 flicked up. It flicks at all
        /// but an even pace (a bat, not a catapult) and drops back eased.
        /// </summary>
        public static float RaiseAt(float elapsed, int flipper)
        {
            float t = Since(elapsed, flipper) - Warn;
            if (t < 0f) return 0f;
            if (t < Flick)
            {
                float x = t / Flick;
                return Mathf.Lerp(x, Smooth(x), 0.35f);
            }
            t -= Flick;
            if (t < Up) return 1f;
            t -= Up;
            return t < Drop ? 1f - Smooth(t / Drop) : 0f;
        }

        // The seconds of play now, on the round's clock, and whether it is the sumo's sudden death; false outside a
        // sumo round's play.
        static bool Playing(out float elapsed, out bool frenzy)
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.State == GameState.Playing && gm.Mode is SumoMode;
            elapsed = playing ? gm.RoundElapsed : 0f;
            frenzy = playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= SumoMode.SuddenDeath;
            return playing;
        }

        // This machine decides the kicks: the host's, or any machine's with no session (a map looked at on its own).
        static bool Hosting
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return !nm || !nm.IsListening || nm.IsServer;
            }
        }

        // ================= Setting up =================

        /// <summary>The table loaded now (one at most: a map scene), or null.</summary>
        public static SumoPinballRig Instance { get; private set; }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Safe = new(0.2f, 1f, 0.5f), Danger = new(1f, 0.12f, 0.08f), Amber = new(1f, 0.6f, 0.1f), Dim = new(0.55f, 0.56f, 0.6f);

        readonly Collider[] hits = new Collider[32];
        readonly Dictionary<Rigidbody, float> kickedAt = new();
        MaterialPropertyBlock block;
        bool ready, frenzy;
        float lastKickAt = -10f, glassThrob, spinSpeed, spinAngle, beaconAngle, laneCheckAt, glassBase, drainBase;
        int lanesLit;
        Quaternion spinnerRest, beaconRest;
        Vector3 spinnerAxis;
        (Vector3 min, Vector3 max)[] outlaneBoxes = Array.Empty<(Vector3, Vector3)>();
        (Vector3 position, Quaternion rotation)[] peopleRest = Array.Empty<(Vector3, Quaternion)>();

        /// <summary>The editor's (PrototypeBuilder.SumoPinball): the table's parts and its show.</summary>
        public void Configure(Table table, Show show)
        {
            this.table = table;
            this.show = show;
        }

        /// <summary>The arena's middle (the dome's).</summary>
        public Vector3 Centre => table.centre ? table.centre.position : transform.position;

        public int FlipperCount => table.flippers.Length;
        public int BumperCount => table.bumpers.Length;
        public int SlingCount => table.slings.Length;
        public float BumperRadius => table.bumperRadius;

        /// <summary>How far up a flipper is now (0 at rest .. 1 flicked up) and its stage as of the last frame.</summary>
        public float RaiseNow(int flipper) => table.flippers[flipper].raise;
        public FlipStage StageNow(int flipper) => table.flippers[flipper].stage;

        /// <summary>A flipper's pivot, the way it lies at rest (flat, unit), its length (pivot to its tip's middle, m)
        /// and its swing (degrees about the vertical, signed).</summary>
        public Vector3 FlipperPivot(int flipper) => table.flippers[flipper].at;
        public Vector3 FlipperRest(int flipper) => table.flippers[flipper].restDir;
        public float FlipperLength(int flipper) => table.flippers[flipper].length;
        public float FlipperSwing(int flipper) => table.flippers[flipper].swing;

        /// <summary>A bumper's foot.</summary>
        public Vector3 BumperAt(int bumper) => table.bumpers[bumper].body ? table.bumpers[bumper].body.position : Centre;

        /// <summary>A slingshot's kicking face: its middle and the way it kicks (flat, unit).</summary>
        public Vector3 SlingMiddle(int sling) => table.slings[sling].middle;
        public Vector3 SlingNormal(int sling) => table.slings[sling].normal;

        /// <summary>The middle of the drain's mouth, between the flippers' tips.</summary>
        public Vector3 Mouth => table.mouth ? table.mouth.position : Centre;

        /// <summary>Kicks seen on this machine since the scene loaded (bumpers and slingshots).</summary>
        public int Kicks { get; private set; }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            Vector3 centre = Centre;
            foreach (var f in table.flippers)
            {
                f.ready = f.body && f.pivot && f.restTip && f.upTip;
                if (!f.ready) continue;
                f.at = f.pivot.position;
                Vector3 rest = Flat(f.restTip.position - f.at), up = Flat(f.upTip.position - f.at);
                f.length = rest.magnitude;
                f.restDir = f.length > 0.01f ? rest / f.length : Vector3.forward;
                f.swing = Vector3.SignedAngle(rest, up, Vector3.up);
                f.body.isKinematic = true;
                f.body.interpolation = RigidbodyInterpolation.Interpolate;
                f.rest = f.body.rotation;
                SurfaceLibrary.AttachToObject(f.body.gameObject); // its surfaces swing with it
                if (f.warning) f.warning.enabled = false;
            }
            foreach (var b in table.bumpers)
            {
                if (b.ring) b.ringRest = b.ring.position;
                if (b.cap) b.capScale = b.cap.transform.localScale;
                if (b.flash) b.flash.enabled = false;
            }
            foreach (var s in table.slings)
            {
                s.ready = s.faceA && s.faceB;
                if (!s.ready) continue;
                Vector3 a = s.faceA.position, b = s.faceB.position;
                s.middle = (a + b) * 0.5f;
                Vector3 face = Flat(b - a);
                s.half = face.magnitude * 0.5f;
                s.along = s.half > 0.01f ? face.normalized : Vector3.forward;
                // The way it kicks: square to the face, toward the table's middle.
                s.normal = Vector3.Cross(Vector3.up, s.along);
                if (Vector3.Dot(s.normal, Flat(centre - s.middle)) < 0f) s.normal = -s.normal;
                if (s.kicker) s.kickerRest = s.kicker.position;
                if (s.flash) s.flash.enabled = false;
            }
            var boxes = new List<(Vector3, Vector3)>();
            for (int i = 0; i + 1 < table.outlanes.Length; i += 2)
            {
                Transform a = table.outlanes[i], b = table.outlanes[i + 1];
                if (a && b) boxes.Add((Vector3.Min(a.position, b.position), Vector3.Max(a.position, b.position)));
            }
            outlaneBoxes = boxes.ToArray();
            if (table.spinner)
            {
                spinnerRest = table.spinner.rotation;
                // The axle: along the plate's width - its longest side, whichever of its own axes the import gave that.
                spinnerAxis = table.spinner.right;
                if (table.spinner.TryGetComponent(out MeshFilter plate) && plate.sharedMesh)
                {
                    Vector3 size = plate.sharedMesh.bounds.size;
                    Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                    spinnerAxis = table.spinner.TransformDirection(axis).normalized;
                }
            }
            if (show.beacon) beaconRest = show.beacon.rotation;
            if (show.glassLight) glassBase = show.glassLight.intensity;
            if (show.drainLight) drainBase = show.drainLight.intensity;
            peopleRest = Array.ConvertAll(show.people, p => p ? (p.position, p.rotation) : (Vector3.zero, Quaternion.identity));
            for (int i = 0; i < show.pages.Length; i++)
                if (show.pages[i]) show.pages[i].SetActive(i == 0);
            ready = true;
        }

        void OnEnable()
        {
            Instance = this;
            PartyModeNet.Splashed += OnSplashed;
        }

        void OnDisable()
        {
            PartyModeNet.Splashed -= OnSplashed;
            if (Instance == this) Instance = null;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // ================= Moving and kicking (the physics step) =================

        void FixedUpdate()
        {
            if (!ready) return;
            float dt = Time.fixedDeltaTime;
            bool playing = Playing(out float elapsed, out frenzy);
            for (int i = 0; i < table.flippers.Length; i++)
            {
                var f = table.flippers[i];
                if (!f.ready) continue;
                // Where the timetable has it; outside a round it comes down and lies at rest.
                f.raise = playing ? RaiseAt(elapsed, i) : Mathf.MoveTowards(f.raise, 0f, dt / Drop);
                f.body.MoveRotation(Quaternion.AngleAxis(f.swing * f.raise, Vector3.up) * f.rest);
            }
            if (!Hosting) return;
            float scale = frenzy ? FrenzyScale : 1f;
            for (int i = 0; i < table.bumpers.Length; i++)
            {
                var b = table.bumpers[i];
                if (!b.body) continue;
                Vector3 c = b.body.position;
                int count = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * 0.45f, c + Vector3.up * 1.4f, table.bumperRadius + 0.1f, hits, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    var body = hits[k].attachedRigidbody;
                    hits[k] = null;
                    if (!body || body.isKinematic && !CarOf(body)) continue;
                    Vector3 away = Flat(body.worldCenterOfMass - c);
                    if (away.sqrMagnitude < 0.01f) away = -Flat(body.transform.forward);
                    Kick(body, away.normalized * (BumperKick * scale) + Vector3.up * KickLift, i, c + Vector3.up * 1.2f, BumperKick * scale);
                }
            }
            for (int i = 0; i < table.slings.Length; i++)
            {
                var s = table.slings[i];
                if (!s.ready) continue;
                // A thin box along the face, from just behind the band to half a metre before it.
                Vector3 centre = s.middle + s.normal * 0.3f + Vector3.up * 0.7f;
                int count = Physics.OverlapBoxNonAlloc(centre, new Vector3(0.36f, 0.5f, Mathf.Max(0.5f, s.half - 0.8f)), hits,
                    Quaternion.LookRotation(s.along, Vector3.up), ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    var body = hits[k].attachedRigidbody;
                    hits[k] = null;
                    if (!body || body.isKinematic && !CarOf(body)) continue;
                    Vector3 at = s.middle + s.along * Mathf.Clamp(Vector3.Dot(body.worldCenterOfMass - s.middle, s.along), -s.half, s.half);
                    Kick(body, s.normal * (SlingKick * scale) + Vector3.up * KickLift, SlingPing + i, at + Vector3.up * 0.7f, SlingKick * scale);
                }
            }
        }

        CarController CarOf(Rigidbody body) => body ? body.GetComponent<CarController>() : null;

        // Host: the kick itself - a car is knocked where it is driven, anything else loose (a token) here - and word
        // of it to every machine. Once per body per cooldown, whichever kicker it was.
        void Kick(Rigidbody body, Vector3 velocity, int kicker, Vector3 at, float strength)
        {
            float now = Time.time;
            if (kickedAt.TryGetValue(body, out float last) && now - last < KickCooldown) return;
            var car = CarOf(body);
            if (car)
            {
                if (!car.IsInWorld) return;
                var player = car.GetComponent<NetworkPlayer>();
                if (player && player.IsSpawned) player.Knock(velocity, 0f, KickKeep);
                else car.ApplyKnock(velocity, 0f, KickKeep);
            }
            else if (!body.isKinematic)
            {
                body.linearVelocity = body.linearVelocity * KickKeep + velocity;
            }
            else return;
            kickedAt[body] = now;
            var net = PartyModeNet.Instance;
            if (net && net.IsSpawned && net.IsServer) net.Splash(PartyModeNet.SplashPing, at, strength, kicker);
            else Ping(kicker, at);
        }

        // Every machine: a kick's word from the host. A ping is this table's when it lies at the kicker it names.
        void OnSplashed(byte kind, Vector3 point, float size, int kicker)
        {
            if (kind == PartyModeNet.SplashPing && ready) Ping(kicker, point);
        }

        void Ping(int kicker, Vector3 at)
        {
            float now = Time.time;
            if (kicker >= 0 && kicker < table.bumpers.Length)
            {
                var b = table.bumpers[kicker];
                if (!b.body || Flat(at - b.body.position).sqrMagnitude > 16f) return;
                b.hitAt = now;
                SoundBank.PlayAt(SoundBank.Ding, at, 0.85f);
                SoundBank.PlayAt(SoundBank.Bump, at, 0.5f);
                FxBursts.Pop(at, 1.3f, b.flash ? b.flash.color : Color.white);
            }
            else if (kicker >= SlingPing && kicker - SlingPing < table.slings.Length)
            {
                var s = table.slings[kicker - SlingPing];
                if (!s.ready || Flat(at - s.middle).sqrMagnitude > (s.half + 3f) * (s.half + 3f)) return;
                s.hitAt = now;
                SoundBank.PlayAt(SoundBank.Clank, at, 0.8f);
                SoundBank.PlayAt(SoundBank.Ding, at, 0.5f);
                FxBursts.Pop(at, 1.1f, new Color(1f, 0.75f, 0.2f));
            }
            else return;
            Kicks++;
            lastKickAt = now;
            glassThrob = 1f;
        }

        // ================= Seen and heard (every machine) =================

        void Update()
        {
            if (!ready) return;
            bool playing = Playing(out float elapsed, out frenzy);
            float now = Time.time, dt = Time.deltaTime;
            double clock = SumoMarketHeave.Clock(false);
            bool slow = Mathf.Repeat(now * 5f, 1f) < 0.55f, quick = Mathf.Repeat(now * 10f, 1f) < 0.5f;

            bool anyWarning = false, anyBare = false;
            for (int i = 0; i < table.flippers.Length; i++)
            {
                var f = table.flippers[i];
                if (!f.ready) continue;
                var stage = playing ? StageAt(elapsed, i) : f.raise > 0.001f ? FlipStage.Drop : FlipStage.Rest;
                if (stage != f.stage) Announce(f, stage);
                f.stage = stage;
                anyWarning |= stage == FlipStage.Warn;
                anyBare |= stage is FlipStage.Flick or FlipStage.Up or FlipStage.Drop;
                // Green while it guards the edge; red and blinking as it warns; red while the edge is bare, blinking
                // fast as it comes down.
                (Color colour, float strength) light = stage switch
                {
                    FlipStage.Rest => (Safe, 1.2f),
                    FlipStage.Warn => (Danger, slow ? 5f : 0.3f),
                    FlipStage.Drop => (Danger, quick ? 7f : 0.5f),
                    _ => (Danger, 5f),
                };
                Paint(f.gate, light.colour, light.strength);
                Paint(f.lamp, stage == FlipStage.Rest ? Dim : Danger, stage == FlipStage.Rest ? 0.25f : light.strength);
                if (f.warning)
                {
                    bool on = stage is FlipStage.Flick or FlipStage.Up or FlipStage.Drop || stage == FlipStage.Warn && slow;
                    if (f.warning.enabled != on) f.warning.enabled = on;
                }
            }
            Paint(table.shootAgain, anyBare ? Danger : Amber, anyBare ? (quick ? 6f : 1f) : anyWarning ? (slow ? 4f : 0.3f) : 0.35f);
            Paint(table.special, Danger, 1.2f + 1.1f * Mathf.Sin(now * (frenzy ? 9f : 3.2f)));

            foreach (var b in table.bumpers)
            {
                float since = now - b.hitAt;
                float flash = Mathf.Clamp01(1f - since / FlashTime);
                if (b.cap)
                {
                    Glow(b.cap, 1.1f + 0.3f * Mathf.Sin(now * 2.2f + b.cap.transform.position.x) + 7f * flash);
                    b.cap.transform.localScale = b.capScale * (1f + 0.07f * flash);
                }
                Glow(b.skirt, 0.5f + 6f * flash);
                if (b.ring)
                {
                    // Down at once, back up over the rest of its time.
                    float slam = since < RingTime ? 1f - Smooth(since / RingTime) : 0f;
                    b.ring.position = b.ringRest + Vector3.down * (RingSlam * slam);
                }
                if (b.flash)
                {
                    if (b.flash.enabled != flash > 0f) b.flash.enabled = flash > 0f;
                    b.flash.intensity = FlashLight * flash;
                }
            }
            foreach (var s in table.slings)
            {
                if (!s.ready) continue;
                float since = now - s.hitAt;
                float flash = Mathf.Clamp01(1f - since / FlashTime);
                Glow(s.lamp, 0.7f + 6f * flash);
                if (s.kicker)
                {
                    float snap = since < KickerTime ? 1f - Smooth(since / KickerTime) : 0f;
                    s.kicker.position = s.kickerRest + s.normal * (KickerReach * snap);
                }
                if (s.flash)
                {
                    if (s.flash.enabled != flash > 0f) s.flash.enabled = flash > 0f;
                    s.flash.intensity = FlashLight * 0.7f * flash;
                }
            }

            ShowInserts(playing, now, clock);
            ShowHead(anyBare, now, dt, clock);
            ShowArcade(now, dt, clock);
        }

        void Announce(Flipper f, FlipStage stage)
        {
            Vector3 middle = f.at + f.restDir * (f.length * 0.5f);
            switch (stage)
            {
                case FlipStage.Warn:
                    SoundBank.PlayAt(SoundBank.Alarm, middle + Vector3.up, 0.8f);
                    break;
                case FlipStage.Flick:
                    SoundBank.PlayAt(SoundBank.Clank, middle, 1f);
                    SoundBank.PlayAt(SoundBank.Launch, middle, 0.6f);
                    break;
                case FlipStage.Rest when f.stage == FlipStage.Drop:
                    SoundBank.PlayAt(SoundBank.Clank, middle, 0.7f);
                    break;
            }
        }

        // The field's lights: the orbit's arrows run the way a ball goes round, the dome's the other way; the starts
        // breathe; the bonus ladder steps; a top lane is lit while a car is in it.
        void ShowInserts(bool playing, float now, double clock)
        {
            float pace = frenzy ? 2.2f : 1f;
            Chase(show.orbit, clock * 6.0 * pace, 4.2f, 0.45f);
            Chase(show.dome, -clock * 4.0 * pace, 3.6f + 3f * glassThrob, 0.6f);
            for (int i = 0; i < show.bonus.Length; i++)
                Glow(show.bonus[i], ((int)Math.Floor(clock * 2.0 * pace) + i) % 2 == 0 ? 3.4f : 0.5f);
            Glow(show.starts, playing ? 1.3f + 0.5f * Mathf.Sin(now * 2.4f) : 2.2f + 1.6f * Mathf.Sin(now * 5f));
            Glow(show.targets, 1.4f + 0.9f * Mathf.Sin(now * 3.1f));

            if (now >= laneCheckAt)
            {
                // (A look ten times a second: which lanes have a car in them.)
                laneCheckAt = now + 0.1f;
                lanesLit = 0;
                for (int i = 0; i < table.lanes.Length; i++)
                {
                    if (!table.lanes[i]) continue;
                    Vector3 lane = table.lanes[i].position;
                    foreach (var car in CarController.All)
                    {
                        if (!car || !car.IsInWorld) continue;
                        Vector3 off = car.transform.position - lane;
                        if (Mathf.Abs(off.y) < 2f && off.x * off.x + off.z * off.z < 2.6f * 2.6f) lanesLit |= 1 << i;
                    }
                }
            }
            int step = (int)(Math.Floor(clock * 1.5 * pace) % Math.Max(1, table.laneLamps.Length));
            for (int i = 0; i < table.laneLamps.Length; i++)
                Glow(table.laneLamps[i], (lanesLit & (1 << i)) != 0 ? 6f : i == step ? 2.2f : 0.5f);
        }

        // One of the groups lit at a time, in turn.
        void Chase(Renderer[] groups, double steps, float lit, float dim)
        {
            if (groups.Length == 0) return;
            int n = groups.Length;
            int on = (int)(((long)Math.Floor(steps) % n + n) % n);
            for (int i = 0; i < n; i++) Glow(groups[i], i == on ? lit : dim);
        }

        // The backbox: the frame's bulbs chase, the glass throbs with every kick, the display says what goes on (the
        // name; JACKPOT for a moment after a kick; a warning while an edge of the drain is bare), the beacon turns.
        void ShowHead(bool bare, float now, float dt, double clock)
        {
            glassThrob = Mathf.MoveTowards(glassThrob, 0f, dt / 0.6f);
            Chase(show.bulbs, clock * (frenzy ? 16.0 : 7.0), 3.8f, 0.5f);
            Glow(show.glass, 1.05f + 0.12f * Mathf.Sin(now * 1.3f) + 0.9f * glassThrob);
            Glow(show.flashers, 0.25f + 7f * glassThrob * glassThrob);
            Glow(show.marquee, 1.6f + 0.5f * Mathf.Sin(now * 2f) + 1.6f * glassThrob);
            int page = bare ? 2 : now - lastKickAt < 1.4f ? 1 : 0;
            if (page >= show.pages.Length) page = 0;
            // (A warning or a jackpot blinks.)
            bool shown = page == 0 || Mathf.Repeat(now * 4f, 1f) < 0.7f;
            for (int i = 0; i < show.pages.Length; i++)
            {
                if (!show.pages[i]) continue;
                bool active = i == page && shown;
                if (show.pages[i].activeSelf != active) show.pages[i].SetActive(active);
            }
            if (show.beacon)
            {
                beaconAngle = Mathf.Repeat(beaconAngle + (frenzy ? 420f : 150f) * dt, 360f);
                show.beacon.rotation = Quaternion.AngleAxis(beaconAngle, Vector3.up) * beaconRest;
            }
            if (show.glassLight) show.glassLight.intensity = glassBase * (1f + 0.5f * glassThrob);
            if (show.drainLight) show.drainLight.intensity = drainBase * (bare ? 2.6f : 1f + 0.25f * Mathf.Sin(now * 2.1f));
        }

        // The arcade: the spinner turns as a car goes under it and runs down, the other machines' screens flicker,
        // the players at them sway.
        void ShowArcade(float now, float dt, double clock)
        {
            if (table.spinner)
            {
                Vector3 at = table.spinner.position;
                foreach (var car in CarController.All)
                {
                    if (!car || !car.IsInWorld) continue;
                    Vector3 off = car.transform.position - at;
                    if (off.y > 0f || off.y < -4.5f || off.x * off.x + off.z * off.z > 2.4f * 2.4f) continue;
                    // The faster it goes under, the harder the plate is struck: the way it goes sets the way it turns.
                    float through = Vector3.Dot(car.Velocity, Vector3.Cross(Vector3.up, spinnerAxis));
                    if (Mathf.Abs(through) * 60f > Mathf.Abs(spinSpeed)) spinSpeed = through * 60f;
                }
                spinSpeed = Mathf.MoveTowards(spinSpeed * Mathf.Exp(-0.9f * dt), 0f, 25f * dt);
                spinAngle = Mathf.Repeat(spinAngle + spinSpeed * dt, 360f);
                table.spinner.rotation = Quaternion.AngleAxis(spinAngle, spinnerAxis) * spinnerRest;
            }
            for (int i = 0; i < show.screens.Length; i++)
                Glow(show.screens[i], 1.25f + 0.2f * Mathf.Sin((float)(clock * (5.3 + 2.1 * i)) + i) + (Mathf.Repeat((float)clock * (0.7f + 0.3f * i), 1f) < 0.04f ? 0.8f : 0f));
            for (int i = 0; i < show.people.Length; i++)
            {
                var p = show.people[i];
                if (!p) continue;
                // A lean to one side and the other, each to its own time.
                float sway = Mathf.Sin((float)(clock * (0.9 + 0.23 * i)) + i * 1.7f), nod = Mathf.Sin((float)(clock * (1.7 + 0.31 * i)) + i);
                p.rotation = Quaternion.AngleAxis(sway * 2.2f, Vector3.up) * Quaternion.AngleAxis(nod * 0.8f, peopleRest[i].rotation * Vector3.right) * peopleRest[i].rotation;
            }
        }

        // A lamp of the rig's own colour (LAMP_).
        void Paint(Renderer lamp, Color colour, float strength)
        {
            if (!lamp) return;
            lamp.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(colour, Color.white, 0.15f));
            block.SetColor(EmissionId, colour * strength);
            lamp.SetPropertyBlock(block);
        }

        // A light in its own printed colours (LIT_, CAP_, BULB_): how brightly it burns.
        void Glow(Renderer lit, float strength)
        {
            if (!lit) return;
            lit.GetPropertyBlock(block);
            block.SetColor(EmissionId, Color.white * Mathf.Max(0f, strength));
            lit.SetPropertyBlock(block);
        }

        // ================= For the bots (host) =================

        // Where a point is by a flipper: degrees up from its rest line about its pivot (the way it swings is
        // positive) and how far from the pivot.
        static float Bearing(Flipper f, Vector3 point, out float distance)
        {
            Vector3 off = Flat(point - f.at);
            distance = off.magnitude;
            return distance < 0.01f ? 0f : Vector3.SignedAngle(f.restDir, off, Vector3.up) * Mathf.Sign(f.swing);
        }

        // Within what a flipper sweeps from its rest to its flicked pose (a car's width to spare).
        static bool InSweep(Flipper f, Vector3 point)
        {
            float bearing = Bearing(f, point, out float distance);
            if (distance > f.length + 2.2f) return false;
            if (distance < 2.4f) return true;
            float spread = Mathf.Asin(Mathf.Min(1f, 2.2f / distance)) * Mathf.Rad2Deg;
            return bearing > -spread && bearing < Mathf.Abs(f.swing) + spread;
        }

        // On where a flipper lies at rest (a car's half width to spare).
        static bool OnRest(Flipper f, Vector3 point)
        {
            Vector3 off = Flat(point - f.at);
            float along = Vector3.Dot(off, f.restDir);
            if (along < -1.6f || along > f.length + 1.6f) return false;
            return (off - f.restDir * along).magnitude < 2f;
        }

        /// <summary>
        /// Host, for the bots: <paramref name="point"/> is on an outlane - the ledge outside a slingshot, a wall on one
        /// side and the drop on the other (the left one runs down to the front corner, the right one ends at the
        /// shooter lane). Floor, but nowhere to plan a drive to.
        /// </summary>
        public bool OnOutlane(Vector3 point)
        {
            if (!ready) return false;
            foreach (var (min, max) in outlaneBoxes)
                if (point.x > min.x - 0.3f && point.x < max.x + 0.3f && point.z > min.z - 0.3f && point.z < max.z + 0.3f) return true;
            return false;
        }

        /// <summary>
        /// Host, for the bots: no floor to plan on at <paramref name="point"/> - it is on the outlane, where a flipper
        /// lies, or within a flipper's sweep while that one is not at rest (it warns, is up or is coming down: the
        /// drain's edge under it is bare or about to be).
        /// </summary>
        public bool Unsafe(Vector3 point)
        {
            if (!ready) return false;
            if (OnOutlane(point)) return true;
            bool playing = Playing(out float elapsed, out _);
            for (int i = 0; i < table.flippers.Length; i++)
            {
                var f = table.flippers[i];
                if (!f.ready) continue;
                if (OnRest(f, point)) return true;
                if (playing && StageAt(elapsed, i) != FlipStage.Rest && InSweep(f, point)) return true;
            }
            return false;
        }

        /// <summary>
        /// Host, for a bot at <paramref name="position"/>: it stands within the sweep of a flipper that warns, is up or
        /// is coming down. <paramref name="escape"/>: up the table toward its middle, out of the flipper's reach - where
        /// a driver who saw the lights turn red would go.
        /// </summary>
        public bool LeaveSoon(Vector3 position, out Vector3 escape)
        {
            escape = position;
            if (!ready || !Playing(out float elapsed, out _)) return false;
            for (int i = 0; i < table.flippers.Length; i++)
            {
                var f = table.flippers[i];
                if (!f.ready || StageAt(elapsed, i) == FlipStage.Rest || position.y < f.at.y - 1f || !InSweep(f, position)) continue;
                Vector3 toMiddle = Flat(Centre - position);
                escape = position + (toMiddle.sqrMagnitude > 1f ? toMiddle.normalized : -f.restDir) * (f.length + 4f);
                escape.y = position.y;
                return true;
            }
            return false;
        }
    }
}
