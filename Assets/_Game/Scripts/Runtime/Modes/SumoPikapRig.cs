using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Pikap, the sumo's giant turntable (Map_Sumo_01_dohyo, built by PrototypeBuilder.SumoPikap from
    /// SumoPikap.fbx): what moves on it.
    /// <list type="bullet">
    /// <item><b>The platter</b> turns (the record and the rim with the strobe dots are drawn turning; the floor under
    /// the wheels is one still collider, the platter being round) and carries round whatever stands on it: every body
    /// simulated here is moved and turned by the step's angle, each machine its own car. It spins up as the round
    /// starts, is pulled back for a few seconds once a cycle (the rewind: the LED ring round it turns magenta and runs
    /// the other way) and turns half as fast again through the sumo's sudden death (33 to 45).</item>
    /// <item><b>The tonearm</b> rests along the deck's right edge: a rail nobody is shoved through. Once a
    /// <see cref="Cycle"/> it is cued (<see cref="Cue"/> seconds of alarm and red lights), swings in over the arm
    /// board, drops its needle on the record, tracks in to the label - a wall across the record's flow - lifts
    /// (<see cref="Lift"/> seconds of warning) and comes back, sweeping whatever is between it and the right edge off
    /// the deck. A kinematic body, turned about its pivot.</item>
    /// <item><b>The club</b> on the beat: the speaker towers pump, the equalizer jumps, the dance floor's tiles light
    /// in turn, the dancers bob, the DJ nods (and scratches through a rewind), the laser fans and light cones
    /// sweep.</item>
    /// </list>
    /// <para>
    /// The timetable is a function of the seconds played (<see cref="GameManager.RoundElapsed"/>, the server's clock),
    /// so every machine turns the record and swings the arm alike with nothing synced. Outside a round the record
    /// runs down and the arm lies at rest. The platter's and the tower's colliders have no Rigidbody on purpose: the
    /// bots and the mode's hazards take only fixed ground for floor (BotDriver.FixedGroundUnder, SumoMode.FloorAt).
    /// </para>
    /// </summary>
    public class SumoPikapRig : MonoBehaviour
    {
        /// <summary>Where the tonearm is in its turn.</summary>
        public enum ArmStage : byte { Rest, Cue, SwingIn, Play, Lift, Return }

        /// <summary>The deck's moving parts and the lights the rig colours.</summary>
        [Serializable]
        public class Deck
        {
            [Tooltip("The platter's middle (the arena's).")]
            public Transform centre;
            [Tooltip("What is drawn turning: the record, the platter's rim.")]
            public Transform[] spinning = Array.Empty<Transform>();
            [Tooltip("The platter's radius (m): bodies standing within it are carried round.")]
            public float platterRadius = 18.7f;
            [Tooltip("The tonearm's kinematic body, at its pivot.")]
            public Rigidbody arm;
            [Tooltip("The arm's model under the body (it lifts a little as it is cued).")]
            public Transform armVisual;
            [Tooltip("Markers of the arm at rest: its pivot, the tube's bend, the head's tip, the stylus.")]
            public Transform pivot, bend, head, stylus;
            [Tooltip("Where the stylus comes down on the record and where it lifts, at the label.")]
            public Transform drop, end;
            [Tooltip("The lamps along the right edge, the chevrons on the arm board.")]
            public Renderer rail, wedge;
            [Tooltip("The LED ring's three groups, in the order they are met going the way the record turns.")]
            public Renderer[] chase = Array.Empty<Renderer>();
            public Renderer startLed, led33, led45, pitchLed, targetLens, stylusLamp;
            public Light targetLight, stylusLight, railLight;
        }

        /// <summary>The club's show: everything that only moves to be looked at.</summary>
        [Serializable]
        public class Show
        {
            public Transform hall;
            public Transform[] speakers = Array.Empty<Transform>();
            public Transform[] equalizer = Array.Empty<Transform>();
            public Transform[] lasers = Array.Empty<Transform>();
            public Transform[] beams = Array.Empty<Transform>();
            [Tooltip("The dancers' three groups (each group's glow sticks under it).")]
            public Transform[] crowd = Array.Empty<Transform>();
            public Renderer[] tiles = Array.Empty<Renderer>();
            public Transform dj;
        }

        [SerializeField] Deck deck = new();
        [SerializeField] Show show = new();

        // ================= The timetable (the same on every machine) =================

        /// <summary>Seconds played before the arm's first cue.</summary>
        public const float FirstCue = 6f;
        /// <summary>Seconds from one cue to the next.</summary>
        public const float Cycle = 32f;
        public const float Cue = 2.5f, SwingIn = 2f, Play = 7f, Lift = 1.2f, Return = 2.6f;
        /// <summary>Seconds into a cycle the rewind's warning begins (the arm is home by then), and how long it warns.</summary>
        public const float RewindWarnAt = 18f, RewindWarn = 1.5f;
        /// <summary>Seconds the record takes to turn round its way, and how long it runs backwards between.</summary>
        public const float RewindRamp = 1.2f, RewindFor = 5f;
        /// <summary>Seconds the platter takes to come up to speed as the round starts.</summary>
        public const float SpinUp = 2.5f;
        /// <summary>Degrees a second: playing, and pulled back (positive turns clockwise seen from above).</summary>
        public const float Speed33 = 9f, SpeedBack = -12f;
        /// <summary>The platter's speed through the sumo's sudden death, as a share of its own: 33 to 45.</summary>
        public const float FastScale = 1.35f;
        const float ArmLift = 0.22f;      // m the arm's model lifts off its rest while cued
        const float SpinDown = 6f;        // degrees a second per second the platter loses outside a round
        const float Bpm = 124f;

        // Seconds into the cycle (negative: the first is still to come).
        static float InCycle(float elapsed)
        {
            float t = elapsed - FirstCue;
            return t < 0f ? t : Mathf.Repeat(t, Cycle);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>Where the arm is <paramref name="elapsed"/> seconds into the round's play.</summary>
        public static ArmStage StageAt(float elapsed)
        {
            float t = InCycle(elapsed);
            if (t < 0f) return ArmStage.Rest;
            if (t < Cue) return ArmStage.Cue;
            t -= Cue;
            if (t < SwingIn) return ArmStage.SwingIn;
            t -= SwingIn;
            if (t < Play) return ArmStage.Play;
            t -= Play;
            if (t < Lift) return ArmStage.Lift;
            return t - Lift < Return ? ArmStage.Return : ArmStage.Rest;
        }

        /// <summary>
        /// How far in the arm is at that moment: 0 at rest, <paramref name="dropShare"/> where the needle comes down,
        /// 1 at the label. It swings in eased, tracks across the record at an even pace and swings back eased.
        /// </summary>
        public static float SwingAt(float elapsed, float dropShare)
        {
            float t = InCycle(elapsed);
            if (t < Cue) return 0f;
            t -= Cue;
            if (t < SwingIn) return dropShare * Smooth(t / SwingIn);
            t -= SwingIn;
            if (t < Play) return Mathf.Lerp(dropShare, 1f, t / Play);
            t -= Play;
            if (t < Lift) return 1f;
            t -= Lift;
            return t < Return ? 1f - Smooth(t / Return) : 0f;
        }

        /// <summary>How far off its rest the arm's model is lifted at that moment (0 down .. 1 up): up while it swings.</summary>
        public static float LiftAt(float elapsed)
        {
            float t = InCycle(elapsed);
            if (t < 0f) return 0f;
            if (t < Cue) return Smooth(t / 0.8f);
            t -= Cue;
            if (t < SwingIn) return 1f;
            t -= SwingIn;
            if (t < Play) return 1f - Smooth(t / 0.35f);
            t -= Play;
            if (t < Lift) return Smooth(t / 0.5f);
            t -= Lift;
            return t < Return ? 1f - Smooth((t - (Return - 0.4f)) / 0.4f) : 0f;
        }

        /// <summary>
        /// The platter's speed (degrees a second) at that moment, before the sudden death's <see cref="FastScale"/>: up
        /// from standing over <see cref="SpinUp"/> seconds, then <see cref="Speed33"/> - but for the rewind once a
        /// cycle, <see cref="SpeedBack"/> for <see cref="RewindFor"/> seconds with a ramp either side.
        /// </summary>
        public static float RecordSpeedAt(float elapsed)
        {
            if (elapsed <= 0f) return 0f;
            float speed = Speed33 * Mathf.Clamp01(elapsed / SpinUp);
            float r = InCycle(elapsed) - (RewindWarnAt + RewindWarn);
            if (r < 0f) return speed;
            if (r < RewindRamp) return Mathf.Lerp(Speed33, SpeedBack, r / RewindRamp);
            r -= RewindRamp;
            if (r < RewindFor) return SpeedBack;
            r -= RewindFor;
            return r < RewindRamp ? Mathf.Lerp(SpeedBack, Speed33, r / RewindRamp) : speed;
        }

        /// <summary>The rewind is announced at that moment (the record still turns its own way).</summary>
        public static bool RewindWarningAt(float elapsed)
        {
            float t = InCycle(elapsed);
            return t >= RewindWarnAt && t < RewindWarnAt + RewindWarn;
        }

        // The seconds of play now, on the round's clock, and whether it is the sumo's sudden death; false outside a
        // sumo round's play.
        static bool Playing(out float elapsed, out bool fast)
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.State == GameState.Playing && gm.Mode is SumoMode;
            elapsed = playing ? gm.RoundElapsed : 0f;
            fast = playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= SumoMode.SuddenDeath;
            return playing;
        }

        // ================= Setting up =================

        /// <summary>The turntable loaded now (one at most: a map scene), or null.</summary>
        public static SumoPikapRig Instance { get; private set; }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Safe = new(0.15f, 1f, 0.75f), Danger = new(1f, 0.12f, 0.08f), Amber = new(1f, 0.55f, 0.08f),
            Forward = new(0.2f, 0.9f, 1f), Backward = new(1f, 0.2f, 0.85f), Dim = new(0.5f, 0.52f, 0.56f);

        readonly Collider[] hits = new Collider[256];
        readonly HashSet<Rigidbody> carried = new();
        MaterialPropertyBlock block;
        Quaternion[] spinRest = Array.Empty<Quaternion>();
        Quaternion armRest;
        Vector3 armVisualRest, pivot, restDir, stylusOff, boardSide;
        float tubeLength, reach, endDegrees, dropShare, headLean;
        bool ready, hasArm;

        // As of the last physics step: the platter's speed (degrees a second), how far in the arm is, how much of the
        // sudden death's speed is on.
        float speed, swing, fastBlend;
        float recordAngle, chaseAt;
        ArmStage stage;
        bool rewindWarned, rewinding;

        // The show's rest poses.
        Vector3[] speakerRest = Array.Empty<Vector3>(), crowdRest = Array.Empty<Vector3>();
        (Vector3 scale, int axis)[] eqRest = Array.Empty<(Vector3, int)>();
        (Quaternion rotation, Vector3 tilt)[] laserRest = Array.Empty<(Quaternion, Vector3)>();
        (Quaternion rotation, Vector3 sway)[] beamRest = Array.Empty<(Quaternion, Vector3)>();
        Vector3 djPosition;
        Quaternion djRotation;

        /// <summary>The editor's (PrototypeBuilder.SumoPikap): the deck's parts and the club's.</summary>
        public void Configure(Deck deck, Show show)
        {
            this.deck = deck;
            this.show = show;
        }

        /// <summary>The platter's speed now (degrees a second; negative while the record is pulled back).</summary>
        public float SpeedNow => speed;

        /// <summary>How far in the arm is now (0 at rest .. 1 at the label).</summary>
        public float SwingNow => swing;

        /// <summary>The arm's stage as of the last frame.</summary>
        public ArmStage StageNow => stage;

        /// <summary>Degrees the platter has carried what stands on it since the scene loaded (signed).</summary>
        public float Turned { get; private set; }

        /// <summary>The share of the arm's whole swing at which the needle comes down (for <see cref="SwingAt"/>).</summary>
        public float DropShare => dropShare;

        /// <summary>The arm's whole swing, degrees about the vertical (signed: the way it swings in).</summary>
        public float EndDegrees => endDegrees;

        /// <summary>The arm's pivot, the way its tube lies at rest, and how far from the pivot the head reaches (m).</summary>
        public Vector3 Pivot => pivot;
        public Vector3 RestDirection => restDir;
        public float Reach => reach;

        /// <summary>The platter's middle and its radius (m): what stands within it is carried round.</summary>
        public Vector3 Centre => deck.centre ? deck.centre.position : transform.position;
        public float PlatterRadius => deck.platterRadius;

        /// <summary>Where the stylus is now (on the floor's level).</summary>
        public Vector3 StylusNow => pivot + Quaternion.AngleAxis(endDegrees * swing, Vector3.up) * stylusOff;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            spinRest = new Quaternion[deck.spinning.Length];
            for (int i = 0; i < deck.spinning.Length; i++)
            {
                if (!deck.spinning[i]) continue;
                spinRest[i] = deck.spinning[i].rotation;
                SurfaceLibrary.AttachToObject(deck.spinning[i].gameObject);
            }

            hasArm = deck.arm && deck.pivot && deck.bend && deck.head && deck.stylus && deck.drop && deck.end;
            if (hasArm)
            {
                pivot = deck.pivot.position;
                stylusOff = Flat(deck.stylus.position - pivot);
                endDegrees = Vector3.SignedAngle(stylusOff, Flat(deck.end.position - pivot), Vector3.up);
                float dropDegrees = Vector3.SignedAngle(stylusOff, Flat(deck.drop.position - pivot), Vector3.up);
                dropShare = Mathf.Abs(endDegrees) > 0.1f ? Mathf.Clamp01(dropDegrees / endDegrees) : 0.5f;
                restDir = Flat(deck.bend.position - pivot);
                tubeLength = restDir.magnitude;
                restDir = tubeLength > 0.01f ? restDir / tubeLength : Vector3.forward;
                Vector3 toHead = Flat(deck.head.position - pivot);
                reach = toHead.magnitude + 0.7f;
                headLean = Vector3.SignedAngle(restDir, toHead, Vector3.up);
                // The way from the platter's middle out to the arm board: square to the arm's rest line.
                Vector3 toPivot = Flat(pivot - Centre);
                boardSide = (toPivot - restDir * Vector3.Dot(toPivot, restDir)).normalized;
                deck.arm.isKinematic = true;
                deck.arm.interpolation = RigidbodyInterpolation.Interpolate;
                armRest = deck.arm.rotation;
                if (deck.armVisual)
                {
                    armVisualRest = deck.armVisual.localPosition;
                    SurfaceLibrary.AttachToObject(deck.armVisual.gameObject);
                }
            }
            if (deck.targetLight) deck.targetLight.enabled = false;
            if (deck.stylusLight) deck.stylusLight.enabled = false;
            if (deck.railLight) deck.railLight.enabled = false;

            Vector3 middle = show.hall ? show.hall.position : transform.position;
            speakerRest = Array.ConvertAll(show.speakers, s => s ? s.localScale : Vector3.one);
            crowdRest = Array.ConvertAll(show.crowd, c => c ? c.localPosition : Vector3.zero);
            eqRest = Array.ConvertAll(show.equalizer, bar =>
            {
                if (!bar) return (Vector3.one, 1);
                // The bar grows along whichever of its own axes points up (the model's import may have turned it).
                Vector3 up = bar.InverseTransformDirection(Vector3.up);
                int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2) : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
                return (bar.localScale, axis);
            });
            laserRest = Array.ConvertAll(show.lasers, l =>
            {
                Vector3 toMiddle = l ? Flat(middle - l.position) : Vector3.forward;
                return (l ? l.rotation : Quaternion.identity, Vector3.Cross(Vector3.up, toMiddle.sqrMagnitude > 0.01f ? toMiddle.normalized : Vector3.forward));
            });
            beamRest = Array.ConvertAll(show.beams, b =>
            {
                Vector3 outward = b ? Flat(b.position - middle) : Vector3.right;
                return (b ? b.rotation : Quaternion.identity, outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.right);
            });
            if (show.dj)
            {
                djPosition = show.dj.localPosition;
                djRotation = show.dj.localRotation;
            }
            ready = true;
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // ================= Moving (the physics step) =================

        void FixedUpdate()
        {
            if (!ready) return;
            float dt = Time.fixedDeltaTime;
            bool playing = Playing(out float elapsed, out bool fast);
            fastBlend = Mathf.MoveTowards(fastBlend, fast ? 1f : 0f, dt / 1.5f);
            speed = playing ? RecordSpeedAt(elapsed) * Mathf.Lerp(1f, FastScale, fastBlend) : Mathf.MoveTowards(speed, 0f, SpinDown * dt);
            Carry(speed * dt);
            if (!hasArm) return;
            // Where the timetable has the arm; outside a round it comes home and stays there.
            swing = playing ? SwingAt(elapsed, dropShare) : Mathf.MoveTowards(swing, 0f, dt / Return);
            deck.arm.MoveRotation(Quaternion.AngleAxis(endDegrees * swing, Vector3.up) * armRest);
        }

        // Everything simulated here that stands on the platter goes round with it by this step's angle (the cars, the
        // loose adapters, a tyre dropped from a drone): moved and turned, as the record under it is drawn.
        void Carry(float degrees)
        {
            Turned += degrees;
            if (Mathf.Abs(degrees) < 1e-5f || !deck.centre) return;
            Vector3 middle = deck.centre.position;
            float radius = deck.platterRadius;
            var turn = Quaternion.AngleAxis(degrees, Vector3.up);
            int count = Physics.OverlapSphereNonAlloc(middle + Vector3.up * 1.2f, radius + 1f, hits, ~0, QueryTriggerInteraction.Ignore);
            carried.Clear();
            for (int i = 0; i < count; i++)
            {
                var body = hits[i].attachedRigidbody;
                hits[i] = null;
                if (!body || body.isKinematic || !carried.Add(body)) continue;
                Vector3 offset = body.position - middle;
                if (offset.y < -0.8f || offset.y > 2.6f) continue; // fallen off, or flying
                if (offset.x * offset.x + offset.z * offset.z > radius * radius) continue;
                body.position = middle + turn * offset;
                body.rotation = turn * body.rotation;
            }
        }

        // ================= Seen and heard (every machine) =================

        void Update()
        {
            if (!ready) return;
            bool playing = Playing(out float elapsed, out _);
            float dt = Time.deltaTime, now = Time.time;

            // The record, drawn turned by what the physics step carries the cars with.
            recordAngle = Mathf.Repeat(recordAngle + speed * dt, 360f);
            var turned = Quaternion.AngleAxis(recordAngle, Vector3.up);
            for (int i = 0; i < deck.spinning.Length; i++)
                if (deck.spinning[i]) deck.spinning[i].rotation = turned * spinRest[i];

            var next = !hasArm ? ArmStage.Rest : playing ? StageAt(elapsed) : swing > 0.001f ? ArmStage.Return : ArmStage.Rest;
            if (next != stage) Announce(stage, next);
            stage = next;
            if (hasArm && deck.armVisual)
                deck.armVisual.localPosition = armVisualRest + Vector3.up * (ArmLift * (playing ? LiftAt(elapsed) : Mathf.Clamp01(swing * 8f)));

            bool warning = playing && RewindWarningAt(elapsed);
            if (warning && !rewindWarned && deck.centre) SoundBank.PlayAt(SoundBank.Whistle, deck.centre.position + Vector3.up * 2f, 0.9f);
            rewindWarned = warning;
            bool back = speed < -0.5f;
            if (back && !rewinding && deck.centre) SoundBank.PlayAt(SoundBank.RecordRewind, deck.centre.position + Vector3.up, 1f); // the rewind
            rewinding = back;

            ShowDeck(warning, now, dt);
            ShowClub(back, now);
        }

        void Announce(ArmStage was, ArmStage next)
        {
            Vector3 stylus = StylusNow;
            switch (next)
            {
                case ArmStage.Cue:
                    SoundBank.PlayAt(SoundBank.Alarm, pivot + Vector3.up, 0.85f);
                    break;
                case ArmStage.Play:
                    // The needle comes down.
                    SoundBank.PlayAt(SoundBank.Clank, stylus, 0.9f);
                    SoundBank.PlayAt(SoundBank.Zap, stylus, 0.5f);
                    FxBursts.Electric(stylus + Vector3.up * 0.3f, 2.2f, new Color(0.6f, 0.95f, 1f));
                    break;
                case ArmStage.Lift:
                    SoundBank.PlayAt(SoundBank.Alarm, stylus + Vector3.up, 1f);
                    break;
                case ArmStage.Rest when was == ArmStage.Return:
                    SoundBank.PlayAt(SoundBank.Clank, pivot + restDir * (tubeLength * 0.4f), 0.7f);
                    break;
            }
        }

        void Paint(Renderer lamp, Color colour, float strength)
        {
            if (!lamp) return;
            lamp.GetPropertyBlock(block);
            block.SetColor(BaseColorId, Color.Lerp(colour, Color.white, 0.15f));
            block.SetColor(EmissionId, colour * strength);
            lamp.SetPropertyBlock(block);
        }

        // The deck's lights: the rail's and the arm board's by where the arm is, the LED ring by how the platter turns.
        void ShowDeck(bool rewindWarning, float now, float dt)
        {
            bool slow = Mathf.Repeat(now * 5f, 1f) < 0.55f, quick = Mathf.Repeat(now * 9f, 1f) < 0.5f;
            // The rail: green while the arm guards the edge; red and blinking as it is cued, red while it is away,
            // blinking fast before it comes back.
            (Color colour, float strength) rail = stage switch
            {
                ArmStage.Rest => (Safe, 1.3f),
                ArmStage.Cue => (Danger, slow ? 5f : 0.3f),
                ArmStage.Lift => (Danger, quick ? 7f : 0.4f),
                ArmStage.Return => (Danger, 7f),
                _ => (Danger, 2.2f),
            };
            Paint(deck.rail, rail.colour, rail.strength);
            // The chevrons on the arm board: dark until the arm is out, red once anything there will be swept.
            (Color colour, float strength) wedge = stage switch
            {
                ArmStage.Play => (Danger, 1.2f),
                ArmStage.Lift => (Danger, quick ? 6f : 0.4f),
                ArmStage.Return => (Danger, 6f),
                _ => (Dim, 0.05f),
            };
            Paint(deck.wedge, wedge.colour, wedge.strength);
            if (deck.railLight)
            {
                bool on = stage is ArmStage.Lift or ArmStage.Return ? quick || stage == ArmStage.Return : stage == ArmStage.Cue && slow;
                if (deck.railLight.enabled != on) deck.railLight.enabled = on;
            }

            // The LED ring: one group of three lit at a time, running the way the platter turns and as fast; all of it
            // blinking amber while a rewind is announced; dim while the platter stands.
            chaseAt = Mathf.Repeat(chaseAt + speed / Speed33 * 7f * dt, 3f);
            int lit = Mathf.Clamp(Mathf.FloorToInt(chaseAt), 0, 2);
            bool turning = Mathf.Abs(speed) > 0.3f;
            Color ring = speed < 0f ? Backward : Forward;
            for (int i = 0; i < deck.chase.Length; i++)
            {
                if (rewindWarning) Paint(deck.chase[i], Amber, quick ? 5f : 0.4f);
                else if (!turning) Paint(deck.chase[i], Dim, 0.35f);
                else Paint(deck.chase[i], ring, i == lit ? 4.5f : 0.5f);
            }

            // The buttons: START green while it turns, the speed that is on, the pitch's lock while it holds 33.
            Paint(deck.startLed, turning ? Safe : Danger, turning ? 2.5f : 1.5f);
            bool at45 = fastBlend > 0.5f;
            Paint(deck.led33, Amber, turning && !at45 ? 3f : 0.15f);
            Paint(deck.led45, Amber, turning && at45 ? (slow ? 4f : 1.5f) : 0.15f);
            Paint(deck.pitchLed, Safe, Mathf.Abs(speed - Speed33) < 0.2f ? 2.5f : 0.1f);

            // The target light looks at where the needle comes down from the cue until it lifts; the stylus glows
            // while it is in the groove.
            bool aimed = stage is ArmStage.Cue or ArmStage.SwingIn or ArmStage.Play;
            Paint(deck.targetLens, Color.white, aimed ? 4f : 0.2f);
            if (deck.targetLight && deck.targetLight.enabled != aimed) deck.targetLight.enabled = aimed;
            bool inGroove = stage == ArmStage.Play;
            Paint(deck.stylusLamp, Forward, inGroove ? 5f + 2f * Mathf.Sin(now * 14f) : 0.2f);
            if (deck.stylusLight && deck.stylusLight.enabled != inGroove) deck.stylusLight.enabled = inGroove;
        }

        // The club on the beat (the server's clock, so every machine sees one show).
        void ShowClub(bool scratching, float now)
        {
            double clock = SumoMarketHeave.Clock(false);
            double beats = clock * Bpm / 60.0;
            float phase = (float)(beats - Math.Floor(beats));
            float kick = Mathf.Exp(-phase * 7f);
            // Louder while the needle is in the groove.
            float drive = stage == ArmStage.Play ? 1.6f : 1f;

            for (int i = 0; i < show.speakers.Length; i++)
                if (show.speakers[i]) show.speakers[i].localScale = speakerRest[i] * (1f + 0.028f * kick * drive * (i % 2 == 0 ? 1f : 0.8f));

            for (int i = 0; i < show.equalizer.Length; i++)
            {
                if (!show.equalizer[i]) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin((float)(clock * (1.7 + 0.37 * (i % 5))) + i * 1.3f);
                float bass = i < show.equalizer.Length / 3 ? kick : kick * 0.5f;
                var (scale, axis) = eqRest[i];
                scale[axis] *= Mathf.Clamp01(0.1f + 0.4f * wave + 0.4f * bass * drive);
                show.equalizer[i].localScale = scale;
            }

            // The dancers jump, each group a third of a beat after the last; the tiles light a group a beat.
            for (int i = 0; i < show.crowd.Length; i++)
            {
                if (!show.crowd[i]) continue;
                double turn = beats + i / 3.0;
                float jump = Mathf.Max(0f, Mathf.Sin((float)(turn - Math.Floor(turn)) * Mathf.PI));
                show.crowd[i].localPosition = crowdRest[i] + Vector3.up * (0.22f * jump * jump);
            }
            int group = (int)(Math.Floor(beats) % 3);
            for (int i = 0; i < show.tiles.Length; i++)
            {
                if (!show.tiles[i]) continue;
                show.tiles[i].GetPropertyBlock(block);
                block.SetColor(EmissionId, Color.white * (i == group ? 1.2f + 2.2f * kick : 0.35f));
                show.tiles[i].SetPropertyBlock(block);
            }

            if (show.dj)
            {
                // He nods on the beat; through a rewind he leans into the scratch.
                show.dj.localPosition = djPosition + Vector3.up * (0.18f * kick);
                float sway = scratching ? Mathf.Sin(now * 22f) * 9f : Mathf.Sin((float)(beats * Math.PI * 0.5)) * 6f;
                show.dj.localRotation = djRotation * Quaternion.AngleAxis(sway, show.dj.InverseTransformDirection(Vector3.up));
            }

            for (int i = 0; i < show.lasers.Length; i++)
            {
                if (!show.lasers[i]) continue;
                float yaw = Mathf.Sin((float)(clock * 0.45 + i * 1.7)) * 20f;
                float tilt = Mathf.Sin((float)(clock * 0.31 + i * 0.9)) * 3f;
                var (rotation, axis) = laserRest[i];
                show.lasers[i].rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(tilt, axis) * rotation;
            }
            for (int i = 0; i < show.beams.Length; i++)
            {
                if (!show.beams[i]) continue;
                var (rotation, axis) = beamRest[i];
                show.beams[i].rotation = Quaternion.AngleAxis(Mathf.Sin((float)(clock * 0.38 + i * 0.8)) * 12f, axis) * rotation;
            }
        }

        // ================= For the bots (host) =================

        // Degrees a point lies in from the arm's rest line, about its pivot (the way the arm swings in is positive),
        // and how far from the pivot.
        float Bearing(Vector3 point, out float distance)
        {
            Vector3 off = Flat(point - pivot);
            distance = off.magnitude;
            return distance < 0.01f ? 0f : Vector3.SignedAngle(restDir, off, Vector3.up) * Mathf.Sign(endDegrees);
        }

        // Between the arm (swung in by this many degrees) and its rest, within its reach: what it sweeps coming back.
        bool InSweep(Vector3 point, float armAt)
        {
            float bearing = Bearing(point, out float distance);
            if (distance > reach + 1.5f || distance < 1.6f) return false;
            // The head leans in past the tube's line, and a car is wider than a point.
            float lean = distance > tubeLength - 1f ? Mathf.Abs(headLean) + 3f : 3f;
            return bearing > -4f && bearing < armAt + lean;
        }

        /// <summary>
        /// Host, for the bots: <paramref name="point"/> is off the platter and not on the arm board - on the ledge
        /// round the platter's front, back and left, or in one of the deck's two left corners. Floor, but a car's width
        /// from the drop and with no room to turn in: nowhere to plan a drive to (a car being shoved there is another
        /// matter, and the mode's own).
        /// </summary>
        public bool OnLedge(Vector3 point)
        {
            if (!ready) return false;
            Vector3 off = Flat(point - Centre);
            float clear = deck.platterRadius + 0.4f;
            return off.sqrMagnitude > clear * clear && Vector3.Dot(off, boardSide) < clear;
        }

        /// <summary>
        /// Host, for the bots: no floor to plan on at <paramref name="point"/> - it is on a ledge
        /// (<see cref="OnLedge"/>), or where the arm will sweep on its way back: between the arm and the right edge
        /// while the needle is down or the arm is coming home.
        /// </summary>
        public bool Unsafe(Vector3 point)
        {
            if (OnLedge(point)) return true;
            if (!ready || !hasArm || !Playing(out float elapsed, out _)) return false;
            return StageAt(elapsed) is ArmStage.Play or ArmStage.Lift or ArmStage.Return
                   && InSweep(point, Mathf.Abs(endDegrees) * SwingAt(elapsed, dropShare));
        }

        /// <summary>
        /// Host, for a bot at <paramref name="position"/>: it stands where the arm will sweep on its way back - the
        /// needle is down (the chevrons on the arm board are lit), the arm has lifted or is coming.
        /// <paramref name="escape"/>: straight out from the pivot to past the head's reach - where a driver who saw
        /// the lights would go.
        /// </summary>
        public bool SweptSoon(Vector3 position, out Vector3 escape)
        {
            escape = position;
            if (!ready || !hasArm || !Playing(out float elapsed, out _)) return false;
            if (StageAt(elapsed) is not (ArmStage.Play or ArmStage.Lift or ArmStage.Return) || position.y < pivot.y - 1f) return false;
            if (!InSweep(position, Mathf.Abs(endDegrees) * SwingAt(elapsed, dropShare))) return false;
            Vector3 off = Flat(position - pivot);
            escape = pivot + (off.sqrMagnitude > 0.25f ? off.normalized : restDir) * (reach + 2.5f);
            escape.y = position.y;
            return true;
        }

        /// <summary>
        /// Host, for a bot driving from <paramref name="from"/> to <paramref name="to"/>: the arm lies across the way
        /// (it is out over the deck). <paramref name="round"/>: a point past its head to drive to first.
        /// </summary>
        public bool Detour(Vector3 from, Vector3 to, out Vector3 round)
        {
            round = to;
            if (!ready || !hasArm || swing < 0.04f) return false;
            Vector3 along = Quaternion.AngleAxis(endDegrees * swing, Vector3.up) * restDir;
            if (!Crosses(from, to, pivot, pivot + along * (reach + 0.8f))) return false;
            round = pivot + Quaternion.AngleAxis(headLean, Vector3.up) * along * (reach + 4f);
            round.y = to.y;
            return true;
        }

        // Two stretches cross, seen from above.
        static bool Crosses(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            static float Side(Vector3 p, Vector3 q, Vector3 r) => (q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x);
            float s1 = Side(a, b, c), s2 = Side(a, b, d), s3 = Side(c, d, a), s4 = Side(c, d, b);
            return s1 * s2 < 0f && s3 * s4 < 0f;
        }
    }
}
