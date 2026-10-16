using System;
using System.Collections.Generic;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// The car's NetworkTransform. NGO shows a proxy where its owner was a little while ago (the trip here plus the
    /// interpolation buffer, <see cref="ViewLag"/>): two cars bumper to bumper on one machine are a car length apart
    /// on the other, and a crash happens on one screen only. On proxies this component does two things on top of
    /// the replicated path:
    /// <list type="bullet">
    /// <item>It leads the car by its own movement over that lag (and its yaw), so every machine shows it about where
    /// it really is now. Over a fraction of a second the guess is off by about half the acceleration times the lag
    /// squared: some centimetres, also in the host's rule checks, which read these positions. A wall ahead stops the
    /// lead (a car that just crashed into it is not shown inside it).</item>
    /// <item>It runs a crash or a push felt here ahead of the network (<see cref="Predict"/>): the car slides away
    /// at once instead of standing like a wall until its owner's reply shows (<see cref="ReplyLag"/>), then blends
    /// back into the replicated path, which by then carries the push itself.</item>
    /// </list>
    /// </summary>
    public class CarNetworkTransform : NetworkTransform
    {
        const float MaxLead = 0.4f;          // s: never lead by more (a terrible connection: show it late instead)
        const float MaxLeadSpeed = 80f;      // m/s the replicated path may claim for the lead
        const float MaxLeadTurn = 45f;       // degrees of yaw led at most
        const float VelocitySmoothing = 0.3f;
        const float GripTime = 0.6f;         // s: a predicted slide dies away as the tyres would stop it
        const float FadeTime = 0.25f;        // s: a prediction blends back into the path once that carries it
        const float MaxOffset = 6f;          // m
        const float Jump = 10f;              // m in one step of the replicated path: a teleport, not a speed
        const int MaxPending = 64;
        const float RttRefresh = 0.5f;       // s between reads of the connection's round trip

        // A velocity change the owner was sent and the replicated movement does not show yet. Each moves the proxy
        // until its time is up; from then on the replicated path carries it.
        struct Pending
        {
            public Vector3 Velocity;
            public float Until;
        }

        readonly List<Pending> pending = new();
        static readonly RaycastHit[] LeadHits = new RaycastHit[8];

        Rigidbody body;
        BoxCollider hull;
        Vector3 offset;
        bool hasLast;
        Vector3 lastTarget;
        float lastYaw;
        Vector3 pathVelocity;
        float pathYawRate;
        float roundTrip = 0.1f, ownerRoundTrip = 0.1f, nextRttRead;

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            hull = GetComponent<BoxCollider>();
        }

        /// <summary>
        /// Proxy: seconds between where this machine's NGO shows the car and where its owner has it now: the trip
        /// from the owner (via the host for another client's car) and the interpolation buffer, whichever is longer.
        /// </summary>
        public float ViewLag
        {
            get
            {
                var network = NetworkManager;
                if (!network || !network.IsListening) return 0f;
                float tick = network.ServerTime.FixedDeltaTime;
                int ticks = Mathf.Max(1, network.NetworkTimeSystem.TickLatency + InterpolationBufferTickOffset);
                if (!IsServer && !IsOwnedByServer) ticks++; // NGO buffers another client's car one tick more
                return Mathf.Clamp(Mathf.Max(ticks * tick, OneWayFromOwner + tick), 0f, MaxLead);
            }
        }

        /// <summary>
        /// Proxy: seconds until a push sent from here now shows in the replicated movement: the trip to the owner,
        /// then <see cref="ViewLag"/> back.
        /// </summary>
        public float ReplyLag => OneWayFromOwner + ViewLag;

        // The trip between this machine and the owner's: half a round trip to or from the host; another client's car
        // goes through the host both ways (its owner's link taken as like this one's).
        float OneWayFromOwner => IsServer ? ownerRoundTrip * 0.5f : IsOwnedByServer ? roundTrip * 0.5f : roundTrip;

        /// <summary>
        /// Proxy: the owner is about to get <paramref name="velocityChange"/> (a crash or a push felt here); its
        /// replicated movement shows it in about <see cref="ReplyLag"/> seconds.
        /// </summary>
        public void Predict(Vector3 velocityChange)
        {
            if (!IsSpawned || CanCommitToTransform || !body || pending.Count >= MaxPending) return;
            if (!float.IsFinite(velocityChange.x) || !float.IsFinite(velocityChange.z)) return;
            velocityChange.y = 0f; // the lift is the owner's business: a proxy floating up would look worse than none
            pending.Add(new Pending { Velocity = velocityChange, Until = Time.fixedTime + Mathf.Clamp(ReplyLag, 0.05f, 0.8f) });
        }

        public override void OnFixedUpdate()
        {
            base.OnFixedUpdate();
            if (!IsSpawned || CanCommitToTransform || !body)
            {
                Reset();
                return;
            }
            ReadRoundTrips();

            float dt = Time.fixedDeltaTime;
            Vector3 target = GetSpaceRelativePosition(true);
            Quaternion targetRotation = GetSpaceRelativeRotation(true);
            if (!Finite(target)) return;
            float yaw = targetRotation.eulerAngles.y;

            // The replicated path's own velocity and yaw rate (it carries none: positions only).
            Vector3 step = target - lastTarget;
            if (!hasLast || step.sqrMagnitude > Jump * Jump)
            {
                Reset();
                hasLast = true;
            }
            else
            {
                Vector3 velocity = step / dt;
                pathVelocity = Vector3.Lerp(pathVelocity, Vector3.ClampMagnitude(velocity, MaxLeadSpeed), VelocitySmoothing);
                pathYawRate = Mathf.Lerp(pathYawRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, VelocitySmoothing);
            }
            lastTarget = target;
            lastYaw = yaw;

            StepPredictions(dt);

            float lead = ViewLag;
            Quaternion turn = Quaternion.AngleAxis(Mathf.Clamp(pathYawRate * lead, -MaxLeadTurn, MaxLeadTurn), Vector3.up);
            Vector3 ahead = Clear(target, targetRotation, pathVelocity * lead + offset);
            body.MovePosition(target + ahead);
            body.MoveRotation(turn * targetRotation);
        }

        /// <summary>
        /// The part of <paramref name="move"/> (from the replicated position) the hull can make before it meets the
        /// world: walls, kerbs, the ground. Other cars and props (anything with a body) never stop it.
        /// </summary>
        Vector3 Clear(Vector3 from, Quaternion rotation, Vector3 move)
        {
            float distance = move.magnitude;
            if (distance < 0.01f || !hull) return move;
            Vector3 direction = move / distance;
            Vector3 scale = transform.lossyScale;
            Vector3 center = from + rotation * Vector3.Scale(hull.center, scale);
            Vector3 half = Vector3.Scale(hull.size * 0.5f, scale) * 0.9f;
            int count = Physics.BoxCastNonAlloc(center, half, direction, LeadHits, rotation, distance, ~0, QueryTriggerInteraction.Ignore);
            float free = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = LeadHits[i];
                if (hit.collider.attachedRigidbody) continue; // cars, props, this car itself
                if (hit.distance <= 0f) continue;              // touching already: no direction to stop
                free = Mathf.Min(free, Mathf.Max(0f, hit.distance - 0.05f));
            }
            return direction * free;
        }

        void StepPredictions(float dt)
        {
            if (offset == Vector3.zero && pending.Count == 0) return;
            float now = Time.fixedTime, grip = Mathf.Exp(-dt / GripTime);
            Vector3 velocity = Vector3.zero;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now >= pending[i].Until)
                {
                    pending.RemoveAt(i);
                    continue;
                }
                var p = pending[i];
                velocity += p.Velocity;
                p.Velocity *= grip;
                pending[i] = p;
            }
            offset += velocity * dt;
            // Still being pushed: the gap is real, keep it. Done: the led path carries the push now, blend into it.
            if (pending.Count == 0)
            {
                offset *= Mathf.Exp(-dt / FadeTime);
                if (offset.sqrMagnitude < 1e-4f) offset = Vector3.zero;
            }
            offset = Vector3.ClampMagnitude(offset, MaxOffset);
        }

        void ReadRoundTrips()
        {
            if (Time.unscaledTime < nextRttRead) return;
            nextRttRead = Time.unscaledTime + RttRefresh;
            var network = NetworkManager;
            var transport = network ? network.NetworkConfig?.NetworkTransport : null;
            if (transport == null) return;
            try
            {
                if (IsServer) ownerRoundTrip = Mathf.Clamp(transport.GetCurrentRtt(OwnerClientId) / 1000f, 0f, 1f);
                else roundTrip = Mathf.Clamp(transport.GetCurrentRtt(Unity.Netcode.NetworkManager.ServerClientId) / 1000f, 0f, 1f);
            }
            catch (Exception) { }
        }

        void Reset()
        {
            offset = pathVelocity = Vector3.zero;
            pathYawRate = 0f;
            pending.Clear();
            hasLast = false;
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }
}
