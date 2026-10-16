using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// What <see cref="CarNetworkTransform"/> and <see cref="PropNetworkTransform"/> add on a proxy, on top of the
    /// replicated path NGO interpolates (which shows the object where its owner had it a little while ago):
    /// <list type="bullet">
    /// <item>A lead by the path's own movement over that lag (and its yaw), so every machine shows the object about
    /// where it really is now. Over a fraction of a second the guess is off by about half the acceleration times the
    /// lag squared: some centimetres.</item>
    /// <item>Predictions: a push felt here (a crash, a touch) runs ahead of the network, then blends back into the
    /// path once that carries the push itself.</item>
    /// </list>
    /// </summary>
    public sealed class ProxyLead
    {
        public const float MaxLead = 0.4f;   // s: never lead by more (a terrible connection: show it late instead)
        const float MaxLeadSpeed = 80f;      // m/s the replicated path may claim for the lead
        const float MaxLeadTurn = 45f;       // degrees of yaw led at most
        const float VelocitySmoothing = 0.3f;
        const float GripTime = 0.6f;         // s: a predicted slide dies away as tyres or rolling would stop it
        const float FadeTime = 0.25f;        // s: a prediction blends back into the path once that carries it
        const float MaxOffset = 6f;          // m
        const float Jump = 10f;              // m in one step of the replicated path: a teleport, not a speed
        const int MaxPending = 64;
        const float RttRefresh = 0.5f;       // s between reads of the connection's round trip

        // A velocity change the owner got (or will get) that the replicated path does not show yet. Each moves the
        // proxy until its time is up; from then on the path carries it.
        struct Pending
        {
            public Vector3 Velocity;
            public float Until;
        }

        readonly List<Pending> pending = new();
        Vector3 offset;
        bool hasLast;
        Vector3 lastTarget;
        float lastYaw;
        Vector3 velocity;
        float yawRate;
        float roundTrip = 0.1f, nextRttRead;

        /// <summary>The replicated path's velocity (it carries none: positions only).</summary>
        public Vector3 PathVelocity => velocity;

        /// <summary>Nothing to add: the path stands still and no prediction runs.</summary>
        public bool Idle => offset == Vector3.zero && pending.Count == 0 && velocity.sqrMagnitude < 1e-4f;

        public void Reset()
        {
            offset = velocity = Vector3.zero;
            yawRate = 0f;
            pending.Clear();
            hasLast = false;
        }

        /// <summary>A velocity change the replicated path will show in <paramref name="lag"/> seconds.</summary>
        public void Predict(Vector3 velocityChange, float lag)
        {
            if (pending.Count >= MaxPending || !float.IsFinite(velocityChange.x) || !float.IsFinite(velocityChange.z)) return;
            velocityChange.y = 0f; // the lift is the owner's business: a proxy floating up would look worse than none
            pending.Add(new Pending { Velocity = velocityChange, Until = Time.time + Mathf.Clamp(lag, 0.05f, 0.8f) });
        }

        /// <summary>
        /// One step (<paramref name="dt"/>) of the path, now at <paramref name="target"/> with yaw
        /// <paramref name="yaw"/>: the move to show on top of it, and the yaw to turn ahead (degrees).
        /// </summary>
        public Vector3 Step(Vector3 target, float yaw, float dt, float lead, out float yawLead)
        {
            yawLead = 0f;
            if (dt <= 0f || !float.IsFinite(target.x) || !float.IsFinite(target.y) || !float.IsFinite(target.z))
                return Vector3.zero;

            if (!hasLast || (target - lastTarget).sqrMagnitude > Jump * Jump)
            {
                Reset();
                hasLast = true;
            }
            else
            {
                Vector3 step = Vector3.ClampMagnitude((target - lastTarget) / dt, MaxLeadSpeed);
                velocity = Vector3.Lerp(velocity, step, VelocitySmoothing);
                yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, VelocitySmoothing);
            }
            lastTarget = target;
            lastYaw = yaw;

            StepPredictions(dt);
            yawLead = Mathf.Clamp(yawRate * lead, -MaxLeadTurn, MaxLeadTurn);
            return velocity * lead + offset;
        }

        void StepPredictions(float dt)
        {
            if (offset == Vector3.zero && pending.Count == 0) return;
            float now = Time.time, grip = Mathf.Exp(-dt / GripTime);
            Vector3 push = Vector3.zero;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now >= pending[i].Until)
                {
                    pending.RemoveAt(i);
                    continue;
                }
                var p = pending[i];
                push += p.Velocity;
                p.Velocity *= grip;
                pending[i] = p;
            }
            offset += push * dt;
            // Still being pushed: the gap is real, keep it. Done: the led path carries the push now, blend into it.
            if (pending.Count == 0)
            {
                offset *= Mathf.Exp(-dt / FadeTime);
                if (offset.sqrMagnitude < 1e-4f) offset = Vector3.zero;
            }
            offset = Vector3.ClampMagnitude(offset, MaxOffset);
        }

        /// <summary>Seconds, this machine to the host (a client) or the host to <paramref name="owner"/>'s client.</summary>
        public float RoundTrip(NetworkBehaviour owner)
        {
            if (Time.unscaledTime < nextRttRead) return roundTrip;
            nextRttRead = Time.unscaledTime + RttRefresh;
            var network = owner.NetworkManager;
            var transport = network ? network.NetworkConfig?.NetworkTransport : null;
            if (transport == null) return roundTrip;
            try
            {
                ulong peer = network.IsServer ? owner.OwnerClientId : NetworkManager.ServerClientId;
                roundTrip = Mathf.Clamp(transport.GetCurrentRtt(peer) / 1000f, 0f, 1f);
            }
            catch (Exception) { }
            return roundTrip;
        }

        /// <summary>
        /// The trip between this machine and the owner's: half a round trip to or from the host; another client's
        /// object goes through the host (its owner's link taken as like this one's).
        /// </summary>
        public float OneWayFromOwner(NetworkBehaviour owner)
        {
            float rtt = RoundTrip(owner);
            return owner.IsServer || owner.IsOwnedByServer ? rtt * 0.5f : rtt;
        }

        /// <summary>
        /// Seconds between where this machine's NGO shows <paramref name="transform"/> and where its owner has it
        /// now: the trip from the owner and the interpolation buffer, whichever is longer.
        /// </summary>
        public float ViewLag(NetworkTransform transform)
        {
            var network = transform.NetworkManager;
            if (!network || !network.IsListening) return 0f;
            float tick = network.ServerTime.FixedDeltaTime;
            int ticks = Mathf.Max(1, network.NetworkTimeSystem.TickLatency + NetworkTransform.InterpolationBufferTickOffset);
            if (!transform.IsServer && !transform.IsOwnedByServer) ticks++; // NGO buffers another client's object one tick more
            return Mathf.Clamp(Mathf.Max(ticks * tick, OneWayFromOwner(transform) + tick), 0f, MaxLead);
        }

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>
        /// How far along <paramref name="move"/> a box (or, with <paramref name="sphereRadius"/> &gt; 0, a sphere) can
        /// go before it meets the world: walls, kerbs, the ground. Anything with a body (cars, props, the object
        /// itself) never stops it.
        /// </summary>
        public static Vector3 Clear(Vector3 center, Vector3 halfExtents, Quaternion rotation, float sphereRadius, Vector3 move)
        {
            float distance = move.magnitude;
            if (distance < 0.01f) return move;
            Vector3 direction = move / distance;
            int count = sphereRadius > 0f
                ? Physics.SphereCastNonAlloc(center, sphereRadius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore)
                : Physics.BoxCastNonAlloc(center, halfExtents, direction, Hits, rotation, distance, ~0, QueryTriggerInteraction.Ignore);
            float free = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                if (hit.collider.attachedRigidbody) continue;
                if (hit.distance <= 0f) continue; // touching already: no direction to stop
                free = Mathf.Min(free, Mathf.Max(0f, hit.distance - 0.05f));
            }
            return direction * free;
        }
    }
}
