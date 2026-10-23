using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// Where <see cref="CarNetworkTransform"/> and <see cref="PropNetworkTransform"/> show a proxy: where its owner has
    /// it now, not where NGO's interpolation shows it (a buffer of ticks plus lerp smoothing behind, which no formula
    /// here could match: a car length at speed).
    /// <list type="bullet">
    /// <item>Each state the owner sends is kept with its tick. The velocity is a line fitted through the states of
    /// the last <see cref="FitWindow"/> over their ticks (the owner's own clock: no network jitter in it), and the
    /// position now is that line at the newest state carried on by its age: how long since the owner sent it,
    /// measured against the least delayed state seen plus the trip from the owner. One fitted line, not the step
    /// between two states: the owner reads its body's position at a network tick, after the physics steps that
    /// happened to run before it - none or two of them as often as one - so two states alone claim half or double
    /// the speed, and the proxy lurched forward and back every few ticks.</item>
    /// <item>What is shown moves with that velocity and only its error is smoothed away (never faster than
    /// <see cref="MaxCorrectionSpeed"/>): steady driving adds no lag, a late or early packet no jerk.</item>
    /// <item>Predictions: a push felt here (a crash, a touch) runs ahead of the network, then blends back into the
    /// path once that carries the push itself.</item>
    /// </list>
    /// </summary>
    public sealed class ProxyLead
    {
        public const float MaxLead = 0.4f;   // s: never extrapolate further (a terrible connection: show it late instead)
        const float MaxLeadSpeed = 80f;      // m/s the states may claim
        const float MaxLeadTurn = 45f;       // degrees of yaw led at most
        const float FitWindow = 0.12f;       // s of states the velocity is fitted through
        const int MaxSamples = 16;
        const float MaxStateGap = 0.25f;     // s between two states for a velocity from them (longer: it stood still)
        const float ClockDrift = 0.01f;      // per state: how fast the least-delay estimate creeps up to a slower link
        const float Correction = 0.1f;       // s: an error between shown and extrapolated dies away this fast
        // m/s: the error goes no faster than this. A kinematic proxy catching up hits whatever is beside it as hard as
        // it moves: a car shoved on its owner's machine leapt here and threw the next car across the map.
        const float MaxCorrectionSpeed = 12f;
        const float Snap = 4f;               // m off: show it there at once (a teleport, see Snapped)
        const float GripTime = 0.6f;         // s: a predicted slide dies away as tyres or rolling would stop it
        const float FadeTime = 0.25f;        // s: a prediction blends back into the path once that carries it
        const float MaxOffset = 6f;          // m
        const float Jump = 10f;              // m between two states: a teleport, not a speed
        const int MaxPending = 64;
        const float RttRefresh = 0.5f;       // s between reads of the connection's round trip

        // A velocity change the owner got (or will get) that the states do not show yet. Each moves the proxy until
        // its time is up; from then on the states carry it.
        struct Pending
        {
            public Vector3 Velocity;
            public float Until;
        }

        // A state from the owner, for the fit: its tick, and the yaw unwrapped (no jump at 360).
        struct Sample
        {
            public int Tick;
            public Vector3 Position;
            public float Yaw;
        }

        readonly List<Pending> pending = new();
        Vector3 offset;
        Vector3 predictedVelocity;

        // The newest state from the owner, and the fitted line through the last ones (at the newest tick).
        readonly List<Sample> samples = new();
        bool hasState;
        Vector3 statePosition;
        float stateYaw;
        int stateTick;
        float tickDelta = 0.02f;
        double receivedAt;
        Vector3 fitPosition;
        float fitYaw;
        Vector3 stateVelocity;
        float stateYawRate;
        // Local realtime minus the owner's tick time, for the least delayed state (the link's floor).
        bool hasClock;
        double clockOffset;
        float lastAge;

        // What is shown.
        bool hasShown;
        Vector3 shown;
        float shownYaw;

        float roundTrip = 0.1f, nextRttRead;

        /// <summary>The owner's velocity, from its states.</summary>
        public Vector3 PathVelocity => stateVelocity;

        /// <summary>
        /// The velocity the proxy is shown with: the owner's, and the pushes felt here that its states do not carry
        /// yet. Not the shown movement itself, which also catches up on errors.
        /// </summary>
        public Vector3 LeadVelocity => stateVelocity + predictedVelocity;

        /// <summary>The last <see cref="Show"/> jumped straight to its goal: a teleport, not a movement.</summary>
        public bool Snapped { get; private set; }

        /// <summary>Where the newest state has it (where the owner really was, a moment ago).</summary>
        public Vector3 StatePosition => statePosition;

        /// <summary>A state has come in (the proxy can be shown from the states).</summary>
        public bool HasState => hasState;

        /// <summary>Nothing to add: the states stand still and no prediction runs.</summary>
        public bool Idle => offset == Vector3.zero && pending.Count == 0 && stateVelocity.sqrMagnitude < 1e-4f
                            && Mathf.Abs(stateYawRate) < 0.01f;

        public void Reset()
        {
            offset = stateVelocity = predictedVelocity = Vector3.zero;
            stateYawRate = 0f;
            pending.Clear();
            samples.Clear();
            hasState = hasClock = hasShown = false;
            lastAge = 0f;
        }

        /// <summary>A velocity change the states will show in <paramref name="lag"/> seconds.</summary>
        public void Predict(Vector3 velocityChange, float lag)
        {
            if (pending.Count >= MaxPending || !float.IsFinite(velocityChange.x) || !float.IsFinite(velocityChange.z)) return;
            velocityChange.y = 0f; // the lift is the owner's business: a proxy floating up would look worse than none
            pending.Add(new Pending { Velocity = velocityChange, Until = Time.time + Mathf.Clamp(lag, 0.05f, 0.8f) });
        }

        /// <summary>
        /// A state came in from the owner (<see cref="NetworkTransform"/>'s OnNetworkTransformStateUpdated). Only the
        /// axes it carries changed; the others are as before (<paramref name="current"/>, <paramref name="currentYaw"/>
        /// for the first).
        /// </summary>
        public void Receive(NetworkTransform.NetworkTransformState state, Vector3 current, float currentYaw, float tick)
        {
            if (tick > 0f) tickDelta = tick;
            int stateNumber = state.GetNetworkTick();
            if (hasState && stateNumber <= stateTick && !state.IsTeleportingNextFrame) return; // late: a newer one is in

            Vector3 position = hasState ? statePosition : current;
            if (state.HasPositionChange)
            {
                Vector3 sent = state.GetPosition();
                if (state.HasPositionX) position.x = sent.x;
                if (state.HasPositionY) position.y = sent.y;
                if (state.HasPositionZ) position.z = sent.z;
            }
            float yaw = hasState ? stateYaw : currentYaw;
            if (state.HasRotAngleY || state.QuaternionSync && state.HasRotAngleChange) yaw = state.GetRotation().eulerAngles.y;
            if (!Finite(position) || !float.IsFinite(yaw)) return;

            bool teleport = !hasState || state.IsTeleportingNextFrame || (position - statePosition).sqrMagnitude > Jump * Jump;
            if (teleport)
            {
                samples.Clear();
                hasShown = hasClock = false;
            }
            else
            {
                float span = (stateNumber - stateTick) * tickDelta;
                if (span <= 0f || span > MaxStateGap || samples.Count == 0)
                {
                    // Moving again after standing (no states while it stood): from where it stood a tick ago.
                    samples.Clear();
                    samples.Add(new Sample { Tick = stateNumber - 1, Position = statePosition, Yaw = stateYaw });
                }
            }
            float previousYaw = samples.Count > 0 ? samples[samples.Count - 1].Yaw : yaw;
            float unwrapped = previousYaw + Mathf.DeltaAngle(previousYaw, yaw);
            samples.Add(new Sample { Tick = stateNumber, Position = position, Yaw = unwrapped });
            int oldest = stateNumber - Mathf.Max(1, Mathf.RoundToInt(FitWindow / tickDelta));
            while (samples.Count > 2 && (samples[0].Tick < oldest || samples.Count > MaxSamples)) samples.RemoveAt(0);
            Fit(position, yaw);
            receivedAt = Time.realtimeSinceStartupAsDouble;

            double gap = Time.realtimeSinceStartupAsDouble - stateNumber * (double)tickDelta;
            if (!hasClock || gap < clockOffset) clockOffset = gap;
            else clockOffset += (gap - clockOffset) * ClockDrift;
            hasClock = true;

            hasState = true;
            statePosition = position;
            stateYaw = yaw;
            stateTick = stateNumber;
        }

        // The least-squares line through the samples over their ticks: its slope is the velocity, its value at the
        // newest tick where the extrapolation starts. One sample: standing there.
        void Fit(Vector3 newest, float newestYaw)
        {
            fitPosition = newest;
            fitYaw = newestYaw;
            stateVelocity = Vector3.zero;
            stateYawRate = 0f;
            int count = samples.Count;
            if (count < 2) return;

            int last = samples[count - 1].Tick;
            float meanT = 0f, meanYaw = 0f;
            Vector3 meanPosition = Vector3.zero;
            foreach (var s in samples)
            {
                meanT += (s.Tick - last) * tickDelta;
                meanPosition += s.Position;
                meanYaw += s.Yaw;
            }
            meanT /= count;
            meanPosition /= count;
            meanYaw /= count;

            float spread = 0f, yawSlope = 0f;
            Vector3 slope = Vector3.zero;
            foreach (var s in samples)
            {
                float t = (s.Tick - last) * tickDelta - meanT;
                spread += t * t;
                slope += (s.Position - meanPosition) * t;
                yawSlope += (s.Yaw - meanYaw) * t;
            }
            if (spread < 1e-8f) return;
            stateVelocity = Vector3.ClampMagnitude(slope / spread, MaxLeadSpeed);
            stateYawRate = yawSlope / spread;
            if (!Finite(stateVelocity) || !float.IsFinite(stateYawRate))
            {
                stateVelocity = Vector3.zero;
                stateYawRate = 0f;
                return;
            }
            // The line at the newest tick (t = 0).
            fitPosition = meanPosition - stateVelocity * meanT;
            fitYaw = Mathf.Repeat(meanYaw - stateYawRate * meanT, 360f);
        }

        /// <summary>
        /// Where the owner has the object now, by the newest state: false before any. <paramref name="trip"/>: the
        /// trip from the owner (<see cref="OneWayFromOwner"/>).
        /// </summary>
        public bool Extrapolate(float trip, out Vector3 position, out float yaw)
        {
            position = statePosition;
            yaw = stateYaw;
            if (!hasState) return false;
            double now = Time.realtimeSinceStartupAsDouble;
            // No state for this long: it stopped where the newest one has it (an object at rest sends nothing), not
            // still moving at the speed the last few states slowed down through.
            if (now - receivedAt > MaxStateGap && samples.Count > 1)
            {
                samples.RemoveRange(0, samples.Count - 1);
                Fit(statePosition, stateYaw);
            }
            double sentAt = stateTick * (double)tickDelta + clockOffset;
            // Since the least delayed state, plus that state's own trip and half a tick (when in its tick it was sent).
            lastAge = Mathf.Clamp((float)(now - sentAt) + trip + tickDelta * 0.5f, 0f, MaxLead);
            position = fitPosition + stateVelocity * lastAge;
            yaw = fitYaw + Mathf.Clamp(stateYawRate * lastAge, -MaxLeadTurn, MaxLeadTurn);
            return true;
        }

        /// <summary>
        /// One step (<paramref name="dt"/>) toward <paramref name="goal"/> (from <see cref="Extrapolate"/>, cleared of
        /// walls): what to show, with the predictions on top.
        /// </summary>
        public Vector3 Show(Vector3 goal, float goalYaw, float dt, out float yaw)
        {
            StepPredictions(dt);
            goal += offset;
            Snapped = !hasShown || (goal - shown).sqrMagnitude > Snap * Snap;
            if (Snapped)
            {
                shown = goal;
                shownYaw = goalYaw;
                hasShown = true;
            }
            else
            {
                // Along with the owner and the pushes felt here, then the error away.
                shown += (stateVelocity + predictedVelocity) * dt;
                shownYaw += stateYawRate * dt;
                float k = 1f - Mathf.Exp(-dt / Correction);
                shown += Vector3.ClampMagnitude((goal - shown) * k, MaxCorrectionSpeed * dt);
                shownYaw = Mathf.LerpAngle(shownYaw, goalYaw, k);
                shownYaw = Mathf.Repeat(shownYaw, 360f);
            }
            yaw = shownYaw;
            return shown;
        }

        void StepPredictions(float dt)
        {
            predictedVelocity = Vector3.zero;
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
            predictedVelocity = push;
            // Still being pushed: the gap is real, keep it. Done: the states carry the push now, blend into them.
            if (pending.Count == 0)
            {
                offset *= Mathf.Exp(-dt / FadeTime);
                if (offset.sqrMagnitude < 1e-4f) offset = Vector3.zero;
            }
            offset = Vector3.ClampMagnitude(offset, MaxOffset);
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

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
        /// object goes through the host (its owner's link taken as like this one's, and a tick waiting there).
        /// </summary>
        public float OneWayFromOwner(NetworkBehaviour owner)
        {
            float rtt = RoundTrip(owner);
            return owner.IsServer || owner.IsOwnedByServer ? rtt * 0.5f : rtt + tickDelta;
        }

        /// <summary>
        /// Seconds between the owner's newest state and now as extrapolated here (before any state: the trip and
        /// NGO's buffer, as a guess).
        /// </summary>
        public float ViewLag(NetworkTransform transform)
        {
            if (hasState) return lastAge;
            var network = transform.NetworkManager;
            if (!network || !network.IsListening) return 0f;
            float tick = network.ServerTime.FixedDeltaTime;
            int ticks = Mathf.Max(1, network.NetworkTimeSystem.TickLatency + NetworkTransform.InterpolationBufferTickOffset);
            if (!transform.IsServer && !transform.IsOwnedByServer) ticks++;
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
