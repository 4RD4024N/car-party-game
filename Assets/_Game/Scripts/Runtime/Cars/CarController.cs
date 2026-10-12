using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// Car built on a single Rigidbody with raycast suspension. By default it drives on <see cref="SimCarPhysics"/>
    /// (slip-based tyres solved in substeps, eased single-ratio motor, differentials, ABS/ASR); with
    /// <c>useSimPhysics</c> off it falls back to the original arcade forces, where each wheel applies spring,
    /// lateral grip and drive forces at its anchor.
    /// In multiplayer each car is simulated by its owner (<see cref="Simulate"/>); other machines get a
    /// kinematic proxy moved by NetworkTransform (through the Rigidbody, so pushes still carry speed)
    /// that only animates the wheels.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Serializable]
        public class Wheel
        {
            public Transform anchor;
            public Transform visual;
            public bool steers;
            public bool driven = true;

            [NonSerialized] public bool grounded;
            [NonSerialized] public float suspensionLength;
            [NonSerialized] public float spin;
            [NonSerialized] public float rollingSpeed;            // tread speed (simulation physics)
            [NonSerialized] public float slide;                   // 0 gripping .. 1 sliding (simulation physics)
            [NonSerialized] public Vector3 visualRestPosition;    // in car space, suspension fully extended
            [NonSerialized] public Quaternion visualRestRotation; // relative to the car
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Every enabled car in the scene (used by the camera and game modes).</summary>
        public static readonly List<CarController> All = new();

        [Header("Physics model")]
        [Tooltip("Simulation tyres and suspension (SimCarPhysics). Off: the original arcade forces below.")]
        [SerializeField] bool useSimPhysics = true;
        [SerializeField] SimCarProfile simProfile = new();
        [Tooltip("Seconds for boost to build up and fade (simulation physics): a sudden push bobs the body.")]
        [SerializeField] float boostRampTime = 0.15f;

        [Header("Wheels")]
        [SerializeField] Wheel[] wheels = Array.Empty<Wheel>();
        [SerializeField] float wheelRadius = 0.35f;
        [SerializeField] LayerMask groundMask = ~0;

        [Header("Suspension")]
        [SerializeField] float restLength = 0.45f;
        [SerializeField] float springStrength = 12000f;
        [SerializeField] float springDamper = 1300f;

        [Header("Engine")]
        [SerializeField] float acceleration = 16f;
        [SerializeField] float topSpeed = 24f;
        [SerializeField] float topReverseSpeed = 10f;
        [SerializeField] float brakeDeceleration = 25f;
        [SerializeField] float coastDrag = 0.3f;

        [Header("Steering & Grip")]
        [SerializeField] float maxSteerAngle = 32f;
        [SerializeField] float highSpeedSteerAngle = 12f;
        [SerializeField, Range(0f, 1f)] float frontGrip = 0.55f;
        [SerializeField, Range(0f, 1f)] float rearGrip = 0.45f;
        [SerializeField, Range(0f, 1f)] float handbrakeRearGrip = 0.06f;
        [SerializeField] float handbrakeDeceleration = 8f;
        [Tooltip("Max sideways acceleration tyres can produce. Lower = cars slide further when hit.")]
        [SerializeField] float maxGripAcceleration = 35f;

        [Header("Boost")]
        [SerializeField] float boostAcceleration = 18f;
        [SerializeField] float boostCapacity = 2f;
        [SerializeField] float boostRegenPerSecond = 0.35f;

        [Header("Stability")]
        [SerializeField] Vector3 centerOfMass = new(0f, 0.25f, 0f);
        [SerializeField] float airUprightStrength = 6f;
        [SerializeField] float autoFlipDelay = 1.5f;

        [Header("Bumping")]
        [SerializeField] float bumpMultiplier = 0.6f;
        [SerializeField] float bumpLift = 0.25f;
        [SerializeField] float minBumpSpeed = 3f;

        [Header("Visuals")]
        [SerializeField] Renderer[] tintRenderers = Array.Empty<Renderer>();

        Rigidbody rb;
        SimCarPhysics sim;
        float boostShare;
        Collider[] colliders;
        MaterialPropertyBlock propertyBlock;

        float throttleInput;
        float steerInput;
        bool handbrakeInput;
        bool boostInput;

        float steerAngle;
        float boostAmount;
        float flipTimer;
        int drivenWheelCount;
        Vector3 lastVelocity;
        Vector3 lastVisualPosition;
        float visualSpeed;
        Vector3 proxyVelocity;
        Vector3 lastProxyPosition;
        bool simulate = true;

        public Rigidbody Body => rb;
        /// <summary>The simulation model, or null when the car drives on the arcade forces.</summary>
        public SimCarPhysics Sim => sim;
        public IReadOnlyList<Wheel> Wheels => wheels;
        public float WheelRadius => wheelRadius;
        public float TopSpeed => topSpeed;
        public float Throttle => InputEnabled ? throttleInput : 0f;
        public bool Handbrake => InputEnabled && handbrakeInput;

        /// <summary>True where this car's physics runs (its owner). False makes the body a kinematic proxy.</summary>
        public bool Simulate
        {
            get => simulate;
            set
            {
                simulate = value;
                rb.isKinematic = !value || !IsInWorld;
                sim?.Reset();
                boostShare = 0f;
                lastProxyPosition = rb.position;
                proxyVelocity = Vector3.zero;
            }
        }

        /// <summary>World velocity; estimated from movement on proxies, whose kinematic body reports none.</summary>
        public Vector3 Velocity => simulate ? rb.linearVelocity : proxyVelocity;

        public bool InputEnabled { get; set; } = true;
        public bool IsInWorld { get; private set; } = true;
        public bool IsBoosting { get; private set; }
        public int GroundedWheelCount { get; private set; }
        public float ForwardSpeed => Vector3.Dot(transform.forward, Velocity);
        public float BoostNormalized => boostCapacity > 0f ? boostAmount / boostCapacity : 0f;
        public Color Color { get; private set; } = Color.white;

        /// <summary>Last car that bumped into this one; useful for knock-out credit.</summary>
        public CarController LastHitBy { get; private set; }
        public float LastHitTime { get; private set; } = float.NegativeInfinity;
        public Vector3 LastHitPoint { get; private set; }

        /// <summary>Raised where this car is simulated when another car rams it (see <see cref="LastHitPoint"/>).</summary>
        public event Action<CarController, float> Bumped;

        /// <summary>Proxies cannot see the boost tank; the network player tells them when to show boosting.</summary>
        public void SetProxyBoosting(bool boosting)
        {
            if (!simulate) IsBoosting = boosting;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (useSimPhysics)
            {
                // Before the colliders are gathered: it adds a bump stop per wheel.
                sim = new SimCarPhysics(transform, rb, wheels, wheelRadius, groundMask, simProfile) { MaxSteerAngle = maxSteerAngle };
                sim.Setup();
            }
            else
            {
                rb.centerOfMass = centerOfMass;
            }
            colliders = GetComponentsInChildren<Collider>();
            propertyBlock = new MaterialPropertyBlock();
            boostAmount = boostCapacity;

            foreach (var wheel in wheels)
            {
                if (wheel.driven) drivenWheelCount++;
                wheel.suspensionLength = restLength;
                CaptureVisualRest(wheel);
            }
        }

        /// <summary>
        /// Points the wheels at new visual meshes (e.g. after a body swap). Each visual's current pose is taken as
        /// its pose with the suspension fully extended; suspension, steering and spin are applied on top of it.
        /// </summary>
        public void BindWheelVisuals(IReadOnlyList<Transform> visuals)
        {
            for (int i = 0; i < wheels.Length && i < visuals.Count; i++)
            {
                wheels[i].visual = visuals[i];
                CaptureVisualRest(wheels[i]);
            }
        }

        void CaptureVisualRest(Wheel wheel)
        {
            if (!wheel.visual) return;
            wheel.visualRestPosition = transform.InverseTransformPoint(wheel.visual.position);
            wheel.visualRestRotation = Quaternion.Inverse(transform.rotation) * wheel.visual.rotation;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void SetInput(float throttle, float steer, bool handbrake, bool boost)
        {
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            steerInput = Mathf.Clamp(steer, -1f, 1f);
            handbrakeInput = handbrake;
            boostInput = boost;
        }

        public void SetColor(Color color)
        {
            Color = color;
            foreach (var r in tintRenderers)
            {
                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, color);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.position = position;
            rb.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            lastVelocity = Vector3.zero;
            lastProxyPosition = position;
            proxyVelocity = Vector3.zero;
            flipTimer = 0f;
            boostAmount = boostCapacity;
            boostShare = 0f;
            sim?.Reset();
            LastHitBy = null;
        }

        /// <summary>Hides the car and removes it from physics (e.g. when eliminated).</summary>
        public void SetInWorld(bool inWorld)
        {
            if (IsInWorld == inWorld) return;
            IsInWorld = inWorld;

            if (!inWorld)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            if (simulate) rb.isKinematic = !inWorld;
            foreach (var c in colliders) c.enabled = inWorld;
            // Looked up each time: the body can be swapped at runtime (CarVisuals).
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = inWorld;
        }

        void FixedUpdate()
        {
            if (!simulate)
            {
                Vector3 position = rb.position;
                proxyVelocity = Vector3.Lerp(proxyVelocity, (position - lastProxyPosition) / Time.fixedDeltaTime, 0.5f);
                lastProxyPosition = position;
            }
            lastVelocity = Velocity;
            if (!simulate || !IsInWorld) return;

            float dt = Time.fixedDeltaTime;
            float throttle = InputEnabled ? throttleInput : 0f;
            float steer = InputEnabled ? steerInput : 0f;
            bool handbrake = InputEnabled && handbrakeInput;

            if (sim != null)
            {
                SimulateStep(throttle, steer, handbrake, dt);
                return;
            }

            Vector3 up = transform.up;
            float speed = ForwardSpeed;
            float speedRatio = Mathf.Clamp01(Mathf.Abs(speed) / topSpeed);
            steerAngle = steer * Mathf.Lerp(maxSteerAngle, highSpeedSteerAngle, speedRatio);

            float massPerWheel = rb.mass / Mathf.Max(1, wheels.Length);
            float driveShare = drivenWheelCount > 0 ? (float)wheels.Length / drivenWheelCount : 0f;
            int grounded = 0;

            foreach (var wheel in wheels)
            {
                Vector3 origin = wheel.anchor.position;
                Vector3 wheelForward = wheel.steers
                    ? Quaternion.AngleAxis(steerAngle, up) * transform.forward
                    : transform.forward;
                Vector3 wheelRight = Vector3.Cross(up, wheelForward);

                wheel.grounded = Physics.Raycast(origin, -up, out RaycastHit hit, restLength + wheelRadius,
                    groundMask, QueryTriggerInteraction.Ignore);
                if (!wheel.grounded)
                {
                    wheel.suspensionLength = restLength;
                    continue;
                }
                grounded++;

                Vector3 pointVelocity = rb.GetPointVelocity(origin);

                // Suspension spring.
                wheel.suspensionLength = hit.distance - wheelRadius;
                float compression = restLength - wheel.suspensionLength;
                float springVelocity = Vector3.Dot(up, pointVelocity);
                float springForce = Mathf.Max(0f, compression * springStrength - springVelocity * springDamper);
                rb.AddForceAtPosition(up * springForce, origin);

                // Lateral grip, saturated so big hits still make the car slide.
                float grip = wheel.steers ? frontGrip : (handbrake ? handbrakeRearGrip : rearGrip);
                float sideVelocity = Vector3.Dot(wheelRight, pointVelocity);
                float gripAcceleration = Mathf.Clamp(-sideVelocity * grip / dt, -maxGripAcceleration, maxGripAcceleration);
                rb.AddForceAtPosition(wheelRight * (gripAcceleration * massPerWheel), origin);

                float wheelForwardSpeed = Vector3.Dot(wheelForward, pointVelocity);

                if (handbrake && !wheel.steers)
                {
                    float brake = -Mathf.Sign(wheelForwardSpeed) * Mathf.Min(Mathf.Abs(wheelForwardSpeed) / dt, handbrakeDeceleration);
                    rb.AddForceAtPosition(wheelForward * (brake * massPerWheel), origin);
                }

                if (!wheel.driven) continue;

                float driveAcceleration;
                if (Mathf.Abs(throttle) > 0.01f)
                {
                    bool braking = throttle * speed < 0f && Mathf.Abs(speed) > 1f;
                    if (braking)
                    {
                        driveAcceleration = Mathf.Sign(throttle) * brakeDeceleration * Mathf.Abs(throttle);
                    }
                    else
                    {
                        float limit = throttle > 0f ? topSpeed : topReverseSpeed;
                        float ratio = Mathf.Clamp01(Mathf.Abs(speed) / limit);
                        driveAcceleration = throttle * acceleration * (1f - ratio * ratio);
                    }
                }
                else
                {
                    driveAcceleration = -wheelForwardSpeed * coastDrag;
                }
                rb.AddForceAtPosition(wheelForward * (driveAcceleration * massPerWheel * driveShare), origin);
            }

            GroundedWheelCount = grounded;

            if (grounded == 0)
            {
                // Gently level out in the air so cars tend to land on their wheels.
                rb.AddTorque(Vector3.Cross(up, Vector3.up) * airUprightStrength, ForceMode.Acceleration);
            }

            UpdateBoost(dt);
            UpdateAutoFlip(dt);
        }

        void SimulateStep(float throttle, float steer, bool handbrake, float dt)
        {
            // Boost pushes the hull straight (arcade feel), eased in and out like the throttle.
            IsBoosting = InputEnabled && boostInput && boostAmount > 0f;
            if (IsBoosting) boostAmount = Mathf.Max(0f, boostAmount - dt);
            else boostAmount = Mathf.Min(boostCapacity, boostAmount + boostRegenPerSecond * dt);
            boostShare = Mathf.MoveTowards(boostShare, IsBoosting ? 1f : 0f, dt / Mathf.Max(0.01f, boostRampTime));

            sim.Step(throttle, steer, handbrake, rb.rotation * Vector3.forward * (boostAcceleration * boostShare),
                topSpeed, topReverseSpeed, dt);
            steerAngle = sim.SteerAngle;

            int grounded = 0;
            foreach (var simWheel in sim.Wheels)
            {
                var wheel = simWheel.Source;
                wheel.grounded = simWheel.IsGrounded;
                // Distance from the anchor down to the wheel centre, as the visuals and effects read it.
                wheel.suspensionLength = simProfile.wheelCenterBelowAnchor - simWheel.SuspensionTravel + simWheel.SpringLength;
                wheel.rollingSpeed = simWheel.SurfaceSpeedOr(ForwardSpeed);
                wheel.slide = simWheel.Slide;
                if (wheel.grounded) grounded++;
            }
            GroundedWheelCount = grounded;

            if (grounded == 0)
            {
                // Gently level out in the air so cars tend to land on their wheels.
                rb.AddTorque(Vector3.Cross(transform.up, Vector3.up) * airUprightStrength, ForceMode.Acceleration);
            }

            UpdateAutoFlip(dt);
        }

        void UpdateBoost(float dt)
        {
            IsBoosting = InputEnabled && boostInput && boostAmount > 0f;
            if (IsBoosting)
            {
                rb.AddForce(transform.forward * boostAcceleration, ForceMode.Acceleration);
                boostAmount = Mathf.Max(0f, boostAmount - dt);
            }
            else
            {
                boostAmount = Mathf.Min(boostCapacity, boostAmount + boostRegenPerSecond * dt);
            }
        }

        void UpdateAutoFlip(float dt)
        {
            bool stuck = Vector3.Dot(transform.up, Vector3.up) < 0.3f && rb.linearVelocity.sqrMagnitude < 4f;
            flipTimer = stuck ? flipTimer + dt : 0f;
            if (flipTimer < autoFlipDelay) return;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Teleport(rb.position + Vector3.up * 1.5f, Quaternion.LookRotation(forward.normalized, Vector3.up));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed;
            if (simulate)
            {
                speed = ForwardSpeed;
            }
            else
            {
                // Proxy: derive speed from movement and probe the ground for wheel height.
                Vector3 position = transform.position;
                float rawSpeed = Vector3.Dot(transform.forward, position - lastVisualPosition) / dt;
                visualSpeed = Mathf.Lerp(visualSpeed, rawSpeed, 10f * dt);
                lastVisualPosition = position;
                speed = visualSpeed;
                steerAngle = Mathf.Lerp(steerAngle, steerInput * maxSteerAngle, 10f * dt);
                int grounded = 0;
                foreach (var wheel in wheels)
                {
                    wheel.grounded = Physics.Raycast(wheel.anchor.position, -transform.up, out RaycastHit hit,
                        restLength + wheelRadius, groundMask, QueryTriggerInteraction.Ignore);
                    wheel.suspensionLength = wheel.grounded ? hit.distance - wheelRadius : restLength;
                    if (wheel.grounded) grounded++;
                }
                GroundedWheelCount = grounded;
            }

            foreach (var wheel in wheels)
            {
                if (!wheel.visual) continue;
                float rolling = simulate && sim != null ? wheel.rollingSpeed : speed;
                wheel.spin = Mathf.Repeat(wheel.spin + rolling / wheelRadius * Mathf.Rad2Deg * dt, 360f);
                wheel.visual.position = transform.TransformPoint(
                    wheel.visualRestPosition + Vector3.up * (restLength - wheel.suspensionLength));
                wheel.visual.rotation = transform.rotation * Quaternion.Euler(0f, wheel.steers ? steerAngle : 0f, 0f)
                                        * Quaternion.Euler(wheel.spin, 0f, 0f) * wheel.visualRestRotation;
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            // Only the machine simulating this car reacts; proxies just mirror the result.
            if (!simulate) return;
            if (!collision.rigidbody || !collision.rigidbody.TryGetComponent(out CarController other)) return;

            // Push this car away based on how fast the *other* car was driving into it,
            // so the rammer keeps its momentum and the victim goes flying.
            Vector3 direction = transform.position - other.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            direction.Normalize();

            float impact = Vector3.Dot(other.lastVelocity, direction);
            if (impact < minBumpSpeed) return;

            rb.AddForce((direction + Vector3.up * bumpLift) * (impact * bumpMultiplier), ForceMode.VelocityChange);
            LastHitBy = other;
            LastHitTime = Time.time;
            LastHitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Bumped?.Invoke(other, impact);
        }

        void OnDrawGizmosSelected()
        {
            if (wheels == null) return;
            Gizmos.color = Color.yellow;
            foreach (var wheel in wheels)
            {
                if (!wheel.anchor) continue;
                Vector3 p = wheel.anchor.position;
                Gizmos.DrawLine(p, p - transform.up * (restLength + wheelRadius));
            }
        }
    }
}
