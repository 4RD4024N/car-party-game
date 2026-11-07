using System;
using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Dev Langırt, the sumo's giant pinball table (Map_Sumo_Pinball, built by PrototypeBuilder.SumoPinball): its six
    /// pop bumpers kick a car that touches them away (<see cref="BumperKick"/> m/s), its two flippers flick a short arc
    /// every <see cref="FlipPeriod"/> seconds (in turn, half a period apart), and its lights play: the bumper caps
    /// flash on a hit, a flipper's strip blinks before it flicks, the backglass bulbs chase and the DMD changes page.
    /// <para>
    /// Everything that moves runs on the server's clock (like <see cref="Rotator"/>), so every machine sees the same
    /// flipper at the same moment without syncing it. The flippers are kinematic bodies (they shove what they meet) and
    /// add a flick to the cars on them during the up-stroke; the bumpers' kick, as every knock in the game, is applied
    /// where the car is simulated (its owner's machine; the host for bots), the flash on every machine.
    /// </para>
    /// </summary>
    public class SumoPinballTable : MonoBehaviour
    {
        [Serializable]
        public class Bumper
        {
            [Tooltip("The bumper's body (its origin at the base's centre).")]
            public Transform body;
            [Tooltip("The cap that flashes on a hit.")]
            public Renderer cap;
            [Tooltip("A point light over it, lit on a hit.")]
            public Light flash;
            [NonSerialized] public float hitAt = -10f;
            [NonSerialized] public Vector3 capScale = Vector3.one;
        }

        [Serializable]
        public class Flipper
        {
            [Tooltip("The flipper (kinematic), turning about the vertical through its origin (the pivot).")]
            public Rigidbody body;
            [Tooltip("Its warning strip (glows, blinks before the flick).")]
            public Renderer glow;
            [Tooltip("The arm's direction at rest, in the flipper's own space.")]
            public Vector3 armLocal = Vector3.forward;
            [Tooltip("Degrees about the vertical from rest to the flicked pose (the sign is the direction).")]
            public float swing = 45f;
            [Tooltip("Seconds into each period at which this one flicks.")]
            public float offset;
            public float length = 8f;
            [NonSerialized] public Quaternion rest = Quaternion.identity;
            [NonSerialized] public long flick = long.MinValue;
            [NonSerialized] public readonly HashSet<CarController> kicked = new();
        }

        [SerializeField] Bumper[] bumpers = Array.Empty<Bumper>();
        [SerializeField] Flipper[] flippers = Array.Empty<Flipper>();
        [Tooltip("The bumpers' radius (m).")]
        [SerializeField] float bumperRadius = 1.75f;
        [SerializeField] Renderer[] bulbsA = Array.Empty<Renderer>();
        [SerializeField] Renderer[] bulbsB = Array.Empty<Renderer>();
        [SerializeField] GameObject dmdA, dmdB;
        [Tooltip("The JACKPOT lights on the hill (pulse).")]
        [SerializeField] Renderer jackpot;

        /// <summary>The velocity change (m/s) a pop bumper gives a car, straight away from its centre.</summary>
        public const float BumperKick = 8f;
        /// <summary>Seconds between one flipper's flicks.</summary>
        public const float FlipPeriod = 12f;
        public const float FlipUp = 0.3f, FlipHold = 0.35f, FlipDown = 0.9f;
        /// <summary>Seconds the strip blinks before a flick.</summary>
        public const float FlipWarn = 1.5f;
        const float FlipKickMax = 12f;       // m/s at most from a flick (on top of the body's shove)
        const float BumperCooldown = 0.4f;   // s before the same car is kicked again by any bumper
        const float FlashTime = 0.35f;
        const float FlashLight = 60f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        readonly Collider[] hits = new Collider[24];
        readonly Dictionary<Collider, CarController> carOf = new();
        readonly Dictionary<CarController, float> lastKick = new();
        readonly Dictionary<CarController, float> lastFlash = new();
        MaterialPropertyBlock block;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            foreach (var b in bumpers)
            {
                if (b.cap) b.capScale = b.cap.transform.localScale;
                if (b.cap) Fx.SurfaceLibrary.AttachToObject(b.cap.gameObject);
                if (b.flash) b.flash.enabled = false;
            }
            foreach (var f in flippers)
            {
                if (!f.body) continue;
                f.body.isKinematic = true;
                f.body.interpolation = RigidbodyInterpolation.Interpolate;
                f.rest = f.body.rotation;
                Fx.SurfaceLibrary.AttachToObject(f.body.gameObject); // its surfaces turn with it
            }
        }

        static double ServerTime(bool fixedStep)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return fixedStep ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return fixedStep ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        /// <summary>How far through its swing a flipper is (0 rest, 1 flicked), <paramref name="t"/> s after its flick began.</summary>
        public static float FlipFraction(float t)
        {
            if (t < 0f || t >= FlipUp + FlipHold + FlipDown) return 0f;
            if (t < FlipUp)
            {
                float x = t / FlipUp;
                return 1f - (1f - x) * (1f - x); // quick off the mark
            }
            if (t < FlipUp + FlipHold) return 1f;
            float y = (t - FlipUp - FlipHold) / FlipDown;
            return 1f - y * y * (3f - 2f * y);
        }

        // Seconds into this flipper's period, and which flick that is.
        static float CycleTime(Flipper f, double time, out long index)
        {
            double t = time - f.offset;
            index = (long)Math.Floor(t / FlipPeriod);
            return (float)(t - index * FlipPeriod);
        }

        void FixedUpdate()
        {
            double time = ServerTime(true);
            foreach (var f in flippers) MoveFlipper(f, time);
            for (int i = 0; i < bumpers.Length; i++) CheckBumper(bumpers[i]);
        }

        void MoveFlipper(Flipper f, double time)
        {
            if (!f.body) return;
            float t = CycleTime(f, time, out long index);
            f.body.MoveRotation(Quaternion.AngleAxis(f.swing * FlipFraction(t), Vector3.up) * f.rest);
            if (index != f.flick)
            {
                bool first = f.flick == long.MinValue;
                f.flick = index;
                f.kicked.Clear();
                if (!first && t < FlipUp) SoundBank.PlayAt(SoundBank.Clank, f.body.position, 0.9f);
            }
            if (t >= FlipUp) return;

            // The up-stroke: a flick for the cars on the arm (once each), the faster the further out they are.
            Vector3 pivot = f.body.position;
            Vector3 arm = Vector3.ProjectOnPlane(f.body.rotation * f.armLocal, Vector3.up);
            if (arm.sqrMagnitude < 1e-4f) return;
            arm.Normalize();
            Vector3 centre = pivot + arm * (f.length * 0.5f) + Vector3.up * 0.6f;
            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(1.4f, 0.9f, f.length * 0.5f + 0.4f), hits,
                Quaternion.LookRotation(arm, Vector3.up), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 along = Vector3.Cross(Vector3.up, arm) * Mathf.Sign(f.swing);
            float omega = Mathf.Abs(f.swing) * Mathf.Deg2Rad / FlipUp * 2f * (1f - t / FlipUp); // d(angle)/dt of the ease
            for (int i = 0; i < n; i++)
            {
                var car = CarOf(hits[i]);
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body || !f.kicked.Add(car)) continue;
                float lever = Mathf.Clamp(Vector3.Dot(car.Body.worldCenterOfMass - pivot, arm), 1f, f.length);
                float speed = Mathf.Min(omega * lever, FlipKickMax);
                car.ApplyKnock(along * speed + Vector3.up * 1.5f, 0f);
            }
        }

        void CheckBumper(Bumper b)
        {
            if (!b.body) return;
            Vector3 c = b.body.position;
            int n = Physics.OverlapCapsuleNonAlloc(c + Vector3.up * 0.4f, c + Vector3.up * 1.3f, bumperRadius + 0.25f, hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                var car = CarOf(hits[i]);
                if (!car || !car.Body) continue;
                // The flash (every machine, every car), once per touch.
                if (!lastFlash.TryGetValue(car, out float flashed) || now - flashed > BumperCooldown)
                {
                    lastFlash[car] = now;
                    b.hitAt = now;
                    SoundBank.PlayAt(SoundBank.Ding, c + Vector3.up, 0.8f);
                }
                // The kick (where the car is simulated).
                if (!car.Simulate || !car.IsInWorld) continue;
                if (lastKick.TryGetValue(car, out float kicked) && now - kicked < BumperCooldown) continue;
                Vector3 away = Vector3.ProjectOnPlane(car.Body.worldCenterOfMass - c, Vector3.up);
                if (away.sqrMagnitude < 1e-4f) away = -Vector3.ProjectOnPlane(car.transform.forward, Vector3.up);
                away.Normalize();
                float inbound = Mathf.Max(0f, -Vector3.Dot(car.Body.linearVelocity, away));
                car.ApplyKnock(away * (BumperKick + inbound) + Vector3.up * 1f, 0f);
                lastKick[car] = now;
            }
        }

        CarController CarOf(Collider collider)
        {
            if (!collider) return null;
            if (carOf.TryGetValue(collider, out var car)) return car;
            car = collider.attachedRigidbody ? collider.attachedRigidbody.GetComponent<CarController>() : null;
            if (!car) car = collider.GetComponentInParent<CarController>();
            carOf[collider] = car;
            return car;
        }

        // ================= The lights (every machine) =================

        void Update()
        {
            float now = Time.time;
            foreach (var b in bumpers)
            {
                float flash = Mathf.Clamp01(1f - (now - b.hitAt) / FlashTime);
                if (b.cap)
                {
                    SetGlow(b.cap, 1.1f + 0.25f * Mathf.Sin(now * 2f + b.body.position.x) + 7f * flash);
                    b.cap.transform.localScale = new Vector3(b.capScale.x, b.capScale.y * (1f - 0.12f * flash), b.capScale.z);
                }
                if (b.flash)
                {
                    b.flash.enabled = flash > 0f;
                    b.flash.intensity = FlashLight * flash;
                }
            }

            double time = ServerTime(false);
            foreach (var f in flippers)
            {
                if (!f.glow) continue;
                float t = CycleTime(f, time, out _);
                float toNext = FlipPeriod - t;
                float glow = t < FlipUp + FlipHold ? 6f
                    : toNext < FlipWarn ? (Mathf.Repeat(toNext * 6f, 1f) < 0.5f ? 6f : 0.4f)
                    : 0.8f;
                SetGlow(f.glow, glow);
            }

            bool phase = Mathf.Repeat(now * 2.5f, 2f) < 1f;
            foreach (var r in bulbsA) SetGlow(r, phase ? 4f : 0.35f);
            foreach (var r in bulbsB) SetGlow(r, phase ? 0.35f : 4f);
            if (dmdA && dmdB)
            {
                bool page = Mathf.Repeat(now, 5f) < 2.5f;
                if (dmdA.activeSelf != page) dmdA.SetActive(page);
                if (dmdB.activeSelf == page) dmdB.SetActive(!page);
            }
            if (jackpot) SetGlow(jackpot, 1.6f + 1.2f * Mathf.Sin(now * 3f));
        }

        void SetGlow(Renderer r, float strength)
        {
            if (!r) return;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, Color.white * strength);
            r.SetPropertyBlock(block);
        }
    }
}
