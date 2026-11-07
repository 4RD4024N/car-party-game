using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Fx;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A lava vent on the volcano pitch's halfway line (Map_Football_Volcano): every <see cref="Period"/> seconds it
    /// glows hotter for <see cref="Warn"/> seconds (a rumble, the pool and its light swelling), then puffs, flinging
    /// whatever is over it - a car or the ball - about <see cref="launchHeight"/> metres up and a little toward the
    /// middle of the pitch.
    /// <para>
    /// Timed on the server clock (the network's, or the local one offline), so every machine sees the glow and the puff
    /// at the same moment with nothing networked; as the arenas' gusts and the stunt boost pads do, each machine launches
    /// the cars it simulates itself, and the host launches the balls (it simulates them). Puffs only while a round is
    /// being played.
    /// </para>
    /// </summary>
    public class FootballVolcanoVent : MonoBehaviour
    {
        /// <summary>Seconds between two puffs of one vent.</summary>
        public const float Period = 20f;
        /// <summary>Seconds of glowing before a puff.</summary>
        public const float Warn = 3.5f;
        /// <summary>Seconds the puff lifts what comes over the vent.</summary>
        public const float PuffSeconds = 0.45f;
        const float IdleGlow = 1.3f, PuffGlow = 7f;
        const float LightPerGlow = 14f;
        const float InwardPush = 3f;       // m/s toward the pitch's middle, so it does not land back on the vent
        static readonly Color Orange = new(1f, 0.45f, 0.12f);
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Seconds added to the server clock: two vents half a period apart take turns.")]
        [SerializeField] float phase;
        [Tooltip("Metres from the vent's middle (flat) a car's or ball's centre must be to be launched.")]
        [SerializeField] float radius = 2.9f;
        [SerializeField] float launchHeight = 6f;
        [SerializeField] Rigidbody[] balls = System.Array.Empty<Rigidbody>();
        [SerializeField] Renderer[] glows = System.Array.Empty<Renderer>();
        [SerializeField] Light glowLight;
        [Tooltip("Where the pitch's middle is (the launch leans toward it).")]
        [SerializeField] Transform middle;

        readonly HashSet<Rigidbody> launched = new();
        long launchCycle = long.MinValue, puffShown = long.MinValue, warnShown = long.MinValue;
        MaterialPropertyBlock block;
        GameObject wisps;

        /// <summary>Editor (the map builder): the vent's timing, what it can launch besides cars, and its glow.</summary>
        public void Configure(float phaseSeconds, Rigidbody[] launchBalls, Renderer[] glowRenderers, Light light, Transform pitchMiddle)
        {
            phase = phaseSeconds;
            balls = launchBalls ?? System.Array.Empty<Rigidbody>();
            glows = glowRenderers ?? System.Array.Empty<Renderer>();
            glowLight = light;
            middle = pitchMiddle;
        }

        static double Now
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm && nm.IsListening ? nm.ServerTime.Time : Time.timeAsDouble;
            }
        }

        // A round is being played (no GameManager: a preview of the map on its own, always live).
        static bool Live
        {
            get
            {
                var gm = GameManager.Instance;
                return !gm || !gm.IsSpawned || gm.State == GameState.Playing;
            }
        }

        static bool Hosting
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return !nm || !nm.IsListening || nm.IsServer;
            }
        }

        // The cycle the clock is in and how far into it (s); a puff opens each cycle.
        void Clock(out long cycle, out float t)
        {
            double s = Now + phase;
            cycle = (long)System.Math.Floor(s / Period);
            t = (float)(s - cycle * Period);
        }

        void Start()
        {
            // A few embers always rising off the pool.
            wisps = ArenaWeather.Embers(transform, transform.position + Vector3.up * 0.3f, new Vector3(2f, 0.2f, 2f), 6f);
        }

        void FixedUpdate()
        {
            if (!Live) return;
            Clock(out long cycle, out float t);
            if (t >= PuffSeconds) return;
            if (cycle != launchCycle)
            {
                launchCycle = cycle;
                launched.Clear();
            }
            float lift = Mathf.Sqrt(2f * Mathf.Max(1f, Physics.gravity.magnitude) * launchHeight);
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                if (Over(car.Body.worldCenterOfMass, 0f) && launched.Add(car.Body)) Launch(car.Body, lift);
            }
            if (!Hosting) return;
            foreach (var ball in balls)
            {
                if (!ball || ball.isKinematic) continue;
                if (Over(ball.worldCenterOfMass, ball.transform.lossyScale.x * 0.5f) && launched.Add(ball)) Launch(ball, lift);
            }
        }

        // Over the vent: within its radius (flat) and not far above it.
        bool Over(Vector3 point, float extra)
        {
            Vector3 off = point - transform.position;
            float up = off.y;
            off.y = 0f;
            return off.sqrMagnitude <= (radius + extra) * (radius + extra) && up > -1f && up < 3.5f + extra;
        }

        void Launch(Rigidbody body, float lift)
        {
            Vector3 v = body.linearVelocity;
            v.y = Mathf.Max(v.y, lift);
            if (middle)
            {
                Vector3 inward = middle.position - transform.position;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.01f) v += inward.normalized * InwardPush;
            }
            body.linearVelocity = v;
        }

        void Update()
        {
            Clock(out long cycle, out float t);
            bool live = Live;
            float glow;
            if (!live) glow = IdleGlow;
            else if (t < PuffSeconds) glow = PuffGlow;
            else if (t >= Period - Warn)
            {
                float k = (t - (Period - Warn)) / Warn;
                glow = Mathf.Lerp(IdleGlow, PuffGlow * 0.7f, k * k) * (1f + 0.18f * Mathf.Sin(Time.time * (18f + 30f * k)));
            }
            else glow = IdleGlow + (PuffGlow - IdleGlow) * Mathf.Exp(-(t - PuffSeconds) * 2.2f);
            SetGlow(glow);

            if (!live) return;
            Vector3 at = transform.position;
            // The rumble as it starts to glow; the puff itself: a burst of fire and ash, a whoomph.
            long warnCycle = cycle + 1;
            if (t >= Period - Warn && warnShown != warnCycle)
            {
                warnShown = warnCycle;
                SoundBank.PlayAt(SoundBank.Gust, at, 0.55f);
            }
            if (t < PuffSeconds && puffShown != cycle)
            {
                puffShown = cycle;
                SoundBank.PlayAt(SoundBank.Launch, at, 1f);
                FxBursts.Burst(at + Vector3.up * 0.8f, 3.2f, Orange, 46);
                FxBursts.Dust(at + Vector3.up * 0.4f, 5f, new Color(0.22f, 0.2f, 0.19f, 0.8f));
            }
        }

        void SetGlow(float strength)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var r in glows)
            {
                if (!r) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionColorId, Color.white * strength);
                r.SetPropertyBlock(block);
            }
            if (glowLight) glowLight.intensity = strength * LightPerGlow;
        }

        void OnDestroy()
        {
            if (wisps) Destroy(wisps);
        }
    }
}
