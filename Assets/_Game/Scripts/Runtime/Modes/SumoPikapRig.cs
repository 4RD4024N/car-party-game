using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Pikap, the sumo's giant turntable (Map_Sumo_01_dohyo, PrototypeBuilder.SumoPikap from SumoPikap.fbx): platter, tonearm and club show.
    /// The platter turns visually (the floor is one still collider) and carries every body simulated here by the step's angle; it spins up at round start, rewinds once a cycle and speeds up 33 to 45 in sudden death.
    /// The tonearm cues (<see cref="Cue"/> s of alarm and red lights), swings in, drops its needle, tracks to the label (a wall across the record's flow), lifts (<see cref="Lift"/> s warning) and sweeps whatever is between it and the right edge on its way back.
    /// The timetable follows <see cref="GameManager.RoundElapsed"/> (server clock), so nothing is synced; outside a round the record runs down and the arm rests.
    /// Platter and tower colliders have no Rigidbody on purpose: bots and hazards only take fixed ground as floor (BotDriver.FixedGroundUnder, SumoMode.FloorAt).
    /// </summary>
    public class SumoPikapRig : MonoBehaviour
    {
        public enum ArmStage : byte { Rest, Cue, SwingIn, Play, Lift, Return }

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
        const float ArmLift = 0.22f;      // m lifted off rest while cued
        const float SpinDown = 6f;        // deg/s lost per second outside a round
        const float Bpm = 124f;

        // seconds into the cycle (negative: the first is still to come)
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

        /// <summary>How far in the arm is: 0 at rest, <paramref name="dropShare"/> at needle-down, 1 at the label; swings in eased, tracks evenly, swings back eased.</summary>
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

        /// <summary>Arm model lift off its rest (0 down .. 1 up): up while it swings.</summary>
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

        /// <summary>Platter speed (deg/s) before sudden death's <see cref="FastScale"/>: spin-up over <see cref="SpinUp"/> s, then <see cref="Speed33"/>, but <see cref="SpeedBack"/> for <see cref="RewindFor"/> s once a cycle with ramps.</summary>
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

        public static bool RewindWarningAt(float elapsed)
        {
            float t = InCycle(elapsed);
            return t >= RewindWarnAt && t < RewindWarnAt + RewindWarn;
        }

        // seconds of play on the round's clock, and whether it is sumo sudden death; false outside a sumo round's play
        static bool Playing(out float elapsed, out bool fast)
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.State == GameState.Playing && gm.Mode is SumoMode;
            elapsed = playing ? gm.RoundElapsed : 0f;
            fast = playing && gm.RoundTimeRemaining > 0f && gm.RoundTimeRemaining <= SumoMode.SuddenDeath;
            return playing;
        }

        /// <summary>The turntable loaded now (one at most), or null.</summary>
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

        // as of the last physics step: platter speed (deg/s), arm progress, sudden-death speed share
        float speed, swing, fastBlend;
        float recordAngle, chaseAt;
        ArmStage stage;
        bool rewindWarned, rewinding;

        Vector3[] speakerRest = Array.Empty<Vector3>(), crowdRest = Array.Empty<Vector3>();
        (Vector3 scale, int axis)[] eqRest = Array.Empty<(Vector3, int)>();
        (Quaternion rotation, Vector3 tilt)[] laserRest = Array.Empty<(Quaternion, Vector3)>();
        (Quaternion rotation, Vector3 sway)[] beamRest = Array.Empty<(Quaternion, Vector3)>();
        Vector3 djPosition;
        Quaternion djRotation;

        /// <summary>Editor setup (PrototypeBuilder.SumoPikap): the deck's and club's parts.</summary>
        public void Configure(Deck deck, Show show)
        {
            this.deck = deck;
            this.show = show;
        }

        /// <summary>Platter speed now (deg/s; negative while pulled back).</summary>
        public float SpeedNow => speed;

        public float SwingNow => swing;

        public ArmStage StageNow => stage;

        /// <summary>Degrees the platter has carried riders since load (signed).</summary>
        public float Turned { get; private set; }

        /// <summary>Share of the arm's whole swing at which the needle comes down (for <see cref="SwingAt"/>).</summary>
        public float DropShare => dropShare;

        /// <summary>The arm's whole swing, degrees about the vertical (signed: the way it swings in).</summary>
        public float EndDegrees => endDegrees;

        /// <summary>The arm's pivot, the way its tube lies at rest, and how far from the pivot the head reaches (m).</summary>
        public Vector3 Pivot => pivot;
        public Vector3 RestDirection => restDir;
        public float Reach => reach;

        /// <summary>Platter middle and radius (m): what stands within is carried round.</summary>
        public Vector3 Centre => deck.centre ? deck.centre.position : transform.position;
        public float PlatterRadius => deck.platterRadius;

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
                // from the platter's middle out to the arm board: square to the arm's rest line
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
                // the bar grows along whichever of its axes points up (the import may have turned it)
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

        void FixedUpdate()
        {
            if (!ready) return;
            float dt = Time.fixedDeltaTime;
            bool playing = Playing(out float elapsed, out bool fast);
            fastBlend = Mathf.MoveTowards(fastBlend, fast ? 1f : 0f, dt / 1.5f);
            speed = playing ? RecordSpeedAt(elapsed) * Mathf.Lerp(1f, FastScale, fastBlend) : Mathf.MoveTowards(speed, 0f, SpinDown * dt);
            Carry(speed * dt);
            if (!hasArm) return;
            // the timetable's arm; outside a round it comes home and stays
            swing = playing ? SwingAt(elapsed, dropShare) : Mathf.MoveTowards(swing, 0f, dt / Return);
            deck.arm.MoveRotation(Quaternion.AngleAxis(endDegrees * swing, Vector3.up) * armRest);
        }

        // everything simulated here standing on the platter (cars, adapters, a drone's tyre) is moved and turned by this step's angle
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
                if (offset.y < -0.8f || offset.y > 2.6f) continue;
                if (offset.x * offset.x + offset.z * offset.z > radius * radius) continue;
                body.position = middle + turn * offset;
                body.rotation = turn * body.rotation;
            }
        }

        void Update()
        {
            if (!ready) return;
            bool playing = Playing(out float elapsed, out _);
            float dt = Time.deltaTime, now = Time.time;

            // the record, drawn turned as the physics step carries the cars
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
            if (back && !rewinding && deck.centre) SoundBank.PlayAt(SoundBank.RecordRewind, deck.centre.position + Vector3.up, 1f);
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

        // deck lights: rail and arm board by arm position, LED ring by platter turn
        void ShowDeck(bool rewindWarning, float now, float dt)
        {
            bool slow = Mathf.Repeat(now * 5f, 1f) < 0.55f, quick = Mathf.Repeat(now * 9f, 1f) < 0.5f;
            // rail: green while the arm guards the edge; red blinking when cued, red while away, fast blinking before it returns
            (Color colour, float strength) rail = stage switch
            {
                ArmStage.Rest => (Safe, 1.3f),
                ArmStage.Cue => (Danger, slow ? 5f : 0.3f),
                ArmStage.Lift => (Danger, quick ? 7f : 0.4f),
                ArmStage.Return => (Danger, 7f),
                _ => (Danger, 2.2f),
            };
            Paint(deck.rail, rail.colour, rail.strength);
            // arm board chevrons: dark until the arm is out, red once anything there will be swept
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

            // LED ring: a group of three lit at a time, running with the platter and as fast; amber blinking while a rewind is announced; dim when it stands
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

            // buttons: START green while it turns, the speed on, pitch lock while it holds 33
            Paint(deck.startLed, turning ? Safe : Danger, turning ? 2.5f : 1.5f);
            bool at45 = fastBlend > 0.5f;
            Paint(deck.led33, Amber, turning && !at45 ? 3f : 0.15f);
            Paint(deck.led45, Amber, turning && at45 ? (slow ? 4f : 1.5f) : 0.15f);
            Paint(deck.pitchLed, Safe, Mathf.Abs(speed - Speed33) < 0.2f ? 2.5f : 0.1f);

            // target light follows where the needle comes down from cue until lift; the stylus glows while in the groove
            bool aimed = stage is ArmStage.Cue or ArmStage.SwingIn or ArmStage.Play;
            Paint(deck.targetLens, Color.white, aimed ? 4f : 0.2f);
            if (deck.targetLight && deck.targetLight.enabled != aimed) deck.targetLight.enabled = aimed;
            bool inGroove = stage == ArmStage.Play;
            Paint(deck.stylusLamp, Forward, inGroove ? 5f + 2f * Mathf.Sin(now * 14f) : 0.2f);
            if (deck.stylusLight && deck.stylusLight.enabled != inGroove) deck.stylusLight.enabled = inGroove;
        }

        // club on the beat (server clock, so every machine sees one show)
        void ShowClub(bool scratching, float now)
        {
            double clock = SumoMarketHeave.Clock(false);
            double beats = clock * Bpm / 60.0;
            float phase = (float)(beats - Math.Floor(beats));
            float kick = Mathf.Exp(-phase * 7f);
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

            // dancers jump, each group a third of a beat after the last; tiles light a group per beat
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
                // nods on the beat; leans into the scratch through a rewind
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

        // degrees a point lies in from the arm's rest line about its pivot (positive: the way it swings in), and distance from the pivot
        float Bearing(Vector3 point, out float distance)
        {
            Vector3 off = Flat(point - pivot);
            distance = off.magnitude;
            return distance < 0.01f ? 0f : Vector3.SignedAngle(restDir, off, Vector3.up) * Mathf.Sign(endDegrees);
        }

        // between the arm (swung in by this many degrees) and its rest, within reach: what it sweeps coming back
        bool InSweep(Vector3 point, float armAt)
        {
            float bearing = Bearing(point, out float distance);
            if (distance > reach + 1.5f || distance < 1.6f) return false;
            // the head leans in past the tube's line, and a car is wider than a point
            float lean = distance > tubeLength - 1f ? Mathf.Abs(headLean) + 3f : 3f;
            return bearing > -4f && bearing < armAt + lean;
        }

        /// <summary>Host, for bots: <paramref name="point"/> is on the ledge round the platter or in a left deck corner: floor, but a car's width from the drop with no room to turn, so no drive target.</summary>
        public bool OnLedge(Vector3 point)
        {
            if (!ready) return false;
            Vector3 off = Flat(point - Centre);
            float clear = deck.platterRadius + 0.4f;
            return off.sqrMagnitude > clear * clear && Vector3.Dot(off, boardSide) < clear;
        }

        /// <summary>Host, for bots: no floor to plan on at <paramref name="point"/>: on a ledge (<see cref="OnLedge"/>) or where the arm sweeps coming home.</summary>
        public bool Unsafe(Vector3 point)
        {
            if (OnLedge(point)) return true;
            if (!ready || !hasArm || !Playing(out float elapsed, out _)) return false;
            return StageAt(elapsed) is ArmStage.Play or ArmStage.Lift or ArmStage.Return
                   && InSweep(point, Mathf.Abs(endDegrees) * SwingAt(elapsed, dropShare));
        }

        /// <summary>Host, for a bot at <paramref name="position"/>: it stands where the arm will sweep coming back (needle down, arm lifted or coming). <paramref name="escape"/>: straight out from the pivot past the head's reach.</summary>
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

        /// <summary>Host, for a bot driving <paramref name="from"/> to <paramref name="to"/>: the arm lies across the way. <paramref name="round"/>: a point past its head to drive to first.</summary>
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

        static bool Crosses(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            static float Side(Vector3 p, Vector3 q, Vector3 r) => (q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x);
            float s1 = Side(a, b, c), s2 = Side(a, b, d), s3 = Side(c, d, a), s4 = Side(c, d, b);
            return s1 * s2 < 0f && s3 * s4 < 0f;
        }
    }
}
