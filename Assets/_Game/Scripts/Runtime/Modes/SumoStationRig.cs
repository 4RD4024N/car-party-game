using System;
using CarParty.Audio;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Yörünge İstasyonu: gangway door leaves open in alternating pairs on a RoundElapsed timetable (same on every machine, nothing synced). The leaves are Rigidbody-less colliders on purpose: bots and SumoMode.FloorAt only take fixed ground for floor.</summary>
    public class SumoStationRig : MonoBehaviour
    {
        [Serializable]
        public class Gangway
        {
            [Tooltip("The leaf hinged at the hub (its origin on the hinge line, its free end toward the ring).")]
            public Transform hubLeaf;
            [Tooltip("The leaf hinged at the ring (its free end toward the hub).")]
            public Transform ringLeaf;
            [Tooltip("The threshold light bars set into the fixed deck at both ends.")]
            public Renderer[] lamps = Array.Empty<Renderer>();
            [Tooltip("A light over its middle, lit while it warns and while it is open.")]
            public Light warning;
            [Tooltip("Which pair it opens with (0 or 1): opposite gangways share one.")]
            public int pair;

            [NonSerialized] public Quaternion hubRest, ringRest;
            [NonSerialized] public Vector3 hubHinge, ringHinge, radial, axis;
            [NonSerialized] public float length;
            [NonSerialized] public Stage stage;
        }

        public enum Stage : byte { Shut, Warning, Opening, Open, Closing }

        [SerializeField] Gangway[] gangways = Array.Empty<Gangway>();
        [Tooltip("Half a gangway's width (m).")]
        [SerializeField] float halfWidth = 4f;

        /// <summary>The other pair opens half a cycle later.</summary>
        public const float Cycle = 30f;
        public const float FirstWarn = 6f;
        public const float Warn = 2f, Swing = 1f, Open = 5f, Close = 1.2f;
        /// <summary>Degrees a leaf hangs down from level when open.</summary>
        public const float OpenAngle = 80f;
        const int Pairs = 2;
        const float WarningLight = 34f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color Safe = new(0.2f, 1f, 0.45f), Danger = new(1f, 0.12f, 0.08f);

        public static SumoStationRig Instance { get; private set; }

        public float HalfWidth => halfWidth;

        public System.Collections.Generic.IReadOnlyList<Gangway> Gangways => gangways;

        /// <summary>0 level .. 1 hanging.</summary>
        public float OpenNow(int pair) => open[Mathf.Clamp(pair, 0, Pairs - 1)];

        readonly float[] open = new float[Pairs];
        readonly Collider[] riders = new Collider[32];
        MaterialPropertyBlock block;
        bool ready;

        public void Configure(Gangway[] gangways, float halfWidth)
        {
            this.gangways = gangways;
            this.halfWidth = halfWidth;
        }

        // seconds since this pair's warning began, negative before its first
        static float Since(float elapsed, int pair)
        {
            float since = elapsed - FirstWarn - pair * (Cycle / Pairs);
            return since < 0f ? since : Mathf.Repeat(since, Cycle);
        }

        public static Stage StageAt(float elapsed, int pair)
        {
            float t = Since(elapsed, pair);
            if (t < 0f) return Stage.Shut;
            if (t < Warn) return Stage.Warning;
            if (t < Warn + Swing) return Stage.Opening;
            if (t < Warn + Swing + Open) return Stage.Open;
            return t < Warn + Swing + Open + Close ? Stage.Closing : Stage.Shut;
        }

        public static float OpenAt(float elapsed, int pair)
        {
            float t = Since(elapsed, pair);
            if (t < Warn) return 0f;
            t -= Warn;
            if (t < Swing)
            {
                float x = t / Swing;
                return x * x;
            }
            t -= Swing;
            if (t < Open) return 1f;
            t -= Open;
            if (t >= Close) return 0f;
            float y = t / Close;
            return 1f - y * y * (3f - 2f * y);
        }

        static bool Playing(out float elapsed)
        {
            var gm = GameManager.Instance;
            bool playing = gm && gm.IsSpawned && gm.State == GameState.Playing && gm.Mode is SumoMode;
            elapsed = playing ? gm.RoundElapsed : 0f;
            return playing;
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            foreach (var g in gangways)
            {
                if (!g.hubLeaf || !g.ringLeaf) continue;
                g.hubRest = g.hubLeaf.rotation;
                g.ringRest = g.ringLeaf.rotation;
                g.hubHinge = g.hubLeaf.position;
                g.ringHinge = g.ringLeaf.position;
                Vector3 across = Vector3.ProjectOnPlane(g.ringHinge - g.hubHinge, Vector3.up);
                g.length = across.magnitude;
                g.radial = g.length > 0.01f ? across / g.length : Vector3.forward;
                // hinge line direction; a positive turn drops the hub leaf's outer end
                g.axis = Vector3.Cross(Vector3.up, g.radial);
                SurfaceLibrary.AttachToObject(g.hubLeaf.gameObject);
                SurfaceLibrary.AttachToObject(g.ringLeaf.gameObject);
                if (g.warning) g.warning.enabled = false;
            }
            ready = true;
        }

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        void FixedUpdate()
        {
            if (!ready) return;
            Step(Time.fixedDeltaTime);
            foreach (var g in gangways)
                if (g.stage == Stage.Opening) WakeRiders(g);
        }

        void Update()
        {
            if (!ready) return;
            Step(0f);
            bool playing = Playing(out float elapsed);
            float now = Time.time;
            foreach (var g in gangways)
            {
                var stage = playing ? StageAt(elapsed, Pair(g)) : open[Pair(g)] > 0.001f ? Stage.Closing : Stage.Shut;
                if (stage != g.stage) Announce(g, stage);
                g.stage = stage;
                Show(g, stage, now);
            }
        }

        static int Pair(Gangway g) => Mathf.Clamp(g.pair, 0, Pairs - 1);

        // outside a round the leaves come up and stay shut
        void Step(float dt)
        {
            bool playing = Playing(out float elapsed);
            for (int p = 0; p < Pairs; p++)
                open[p] = playing ? OpenAt(elapsed, p) : Mathf.MoveTowards(open[p], 0f, dt / Close);
            foreach (var g in gangways)
            {
                if (!g.hubLeaf || !g.ringLeaf) continue;
                float angle = OpenAngle * open[Pair(g)];
                g.hubLeaf.rotation = Quaternion.AngleAxis(angle, g.axis) * g.hubRest;
                g.ringLeaf.rotation = Quaternion.AngleAxis(-angle, g.axis) * g.ringRest;
            }
        }

        // a leaf moved without a Rigidbody does not wake what sleeps on it, so a canister would hang in the air
        void WakeRiders(Gangway g)
        {
            Vector3 middle = (g.hubHinge + g.ringHinge) * 0.5f + Vector3.up * 0.8f;
            int count = Physics.OverlapBoxNonAlloc(middle, new Vector3(halfWidth, 1.2f, g.length * 0.5f), riders,
                Quaternion.LookRotation(g.radial, Vector3.up), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var body = riders[i].attachedRigidbody;
                if (body && !body.isKinematic && body.IsSleeping()) body.WakeUp();
                riders[i] = null;
            }
        }

        void Announce(Gangway g, Stage stage)
        {
            Vector3 middle = (g.hubHinge + g.ringHinge) * 0.5f;
            switch (stage)
            {
                case Stage.Warning:
                    SoundBank.PlayAt(SoundBank.Alarm, middle + Vector3.up, 0.85f);
                    break;
                case Stage.Opening:
                    SoundBank.PlayAt(SoundBank.Clank, middle, 1f);
                    var gas = new Color(0.85f, 0.95f, 1f, 0.5f);
                    FxBursts.Dust(g.hubHinge + Vector3.up * 0.2f, 2.2f, gas);
                    FxBursts.Dust(g.ringHinge + Vector3.up * 0.2f, 2.2f, gas);
                    break;
                case Stage.Shut when g.stage == Stage.Closing:
                    SoundBank.PlayAt(SoundBank.Clank, middle, 0.7f);
                    break;
            }
        }

        void Show(Gangway g, Stage stage, float now)
        {
            bool blink = stage is Stage.Warning or Stage.Closing;
            bool lit = !blink || Mathf.Repeat(now * 5f, 1f) < 0.55f;
            Color colour = stage == Stage.Shut ? Safe : Danger;
            float strength = stage == Stage.Shut ? 1.4f : lit ? 5f : 0.3f;
            foreach (var lamp in g.lamps)
            {
                if (!lamp) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor(BaseColorId, Color.Lerp(colour, Color.white, 0.15f));
                block.SetColor(EmissionId, colour * strength);
                lamp.SetPropertyBlock(block);
            }
            if (!g.warning) return;
            bool on = stage != Stage.Shut && lit;
            if (g.warning.enabled != on) g.warning.enabled = on;
            if (on) g.warning.intensity = WarningLight;
        }

        // how far along from the hub's hinge and off the middle line; false when not over it (0.5 m margin)
        bool Over(Gangway g, Vector3 point, out float along, out float aside)
        {
            Vector3 off = Vector3.ProjectOnPlane(point - g.hubHinge, Vector3.up);
            along = Vector3.Dot(off, g.radial);
            aside = Vector3.Dot(off, g.axis);
            return along >= -0.5f && along <= g.length + 0.5f && Mathf.Abs(aside) <= halfWidth + 0.5f;
        }

        /// <summary>Host, for the bots: over a gangway whose lights are red. No floor to plan on, even if a leaf looks level to a ray.</summary>
        public bool Unsafe(Vector3 point)
        {
            if (!ready || !Playing(out float elapsed)) return false;
            foreach (var g in gangways)
                if (StageAt(elapsed, Pair(g)) != Stage.Shut && Over(g, point, out _, out _)) return true;
            return false;
        }

        /// <summary>Host, for a bot: on a gangway about to drop; <paramref name="escape"/> is the nearer deck, straight along it.</summary>
        public bool LeavingSoon(Vector3 position, out Vector3 escape)
        {
            escape = position;
            if (!ready || !Playing(out float elapsed)) return false;
            foreach (var g in gangways)
            {
                var stage = StageAt(elapsed, Pair(g));
                if (stage != Stage.Warning && stage != Stage.Opening) continue;
                if (!Over(g, position, out float along, out float aside)) continue;
                if (position.y < g.hubHinge.y - 1f) continue;
                Vector3 lane = g.axis * Mathf.Clamp(aside, -halfWidth + 1.2f, halfWidth - 1.2f);
                escape = along < g.length * 0.5f ? g.hubHinge - g.radial * 4f + lane : g.ringHinge + g.radial * 5f + lane;
                return true;
            }
            return false;
        }
    }
}
