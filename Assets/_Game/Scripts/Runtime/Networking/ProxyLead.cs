using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Shows a proxy where its owner has it now, not where NGO's interpolation would. Velocity is a line fitted through recent states: two states alone claim half or double the speed and the proxy lurched</summary>
    public sealed class ProxyLead
    {
        public const float MaxLead = 0.4f;   // s, a terrible connection is shown late instead
        const float MaxLeadSpeed = 80f;      // m/s
        const float MaxLeadTurn = 45f;       // degrees of yaw
        const float FitWindow = 0.12f;       // s
        const int MaxSamples = 16;
        const float MaxStateGap = 0.25f;     // s: a longer gap between states means it stood still
        const float ClockDrift = 0.01f;
        const float Correction = 0.1f;       // s
        // m/s: a kinematic proxy catching up hits its neighbours as hard as it moves (a shoved car once threw the next across the map)
        const float MaxCorrectionSpeed = 12f;
        const float Snap = 4f;               // m off: show it there at once
        const float GripTime = 0.6f;         // s
        const float FadeTime = 0.25f;        // s
        const float MaxOffset = 6f;          // m
        const float Jump = 10f;              // m between two states, past what its speed explains: a teleport, not a speed
        const int MaxPending = 64;
        const float RttRefresh = 0.5f;       // s

        // a velocity change the owner got (or will get) that the states do not show yet, and how far it has moved the car since
        struct Pending
        {
            public Vector3 Velocity;
            public Vector3 Offset;
            public float Until;
        }

        // a state from the owner for the fit; yaw unwrapped (no jump at 360)
        struct Sample
        {
            public int Tick;
            public Vector3 Position;
            public float Yaw;
        }

        readonly List<Pending> pending = new();
        Vector3 offset;
        Vector3 predictedVelocity;

        // a crash seen here: the velocity change its owner gets, the state velocity when it was seen, when, and the reply lag then
        const float CrashGrace = 0.1f;       // s past the lag and the fit before a crash the states never showed fades
        bool crashActive;
        Vector3 crashPush, crashBase;
        float crashStart, crashPushAt, crashLag;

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
        // local time minus the owner's tick time for the least delayed state (the link's floor)
        bool hasClock;
        double clockOffset;
        float lastAge;

        bool hasShown;
        Vector3 shown;
        float shownYaw;

        float roundTrip = 0.1f, nextRttRead;

        /// <summary>Carried on along an arc at the states' yaw rate (cars), not straight (props tumble: their spin is no path).</summary>
        public bool CurvePath { get; set; }
        /// <summary>Off: the newest state carried on straight, as before arcs and steering (the network overlay's A/B switch).</summary>
        public static bool CurveEnabled = true;
        /// <summary>Off: the owner's steering and brakes are not used to carry the proxy on (the network overlay's A/B switch).</summary>
        public static bool DriveEnabled = true;
        /// <summary>Off: another client's link to the host is taken as like this one's, as before (the network overlay's A/B switch).</summary>
        public static bool OwnerTripEnabled = true;

        /// <summary>The owner's own round trip to the host in seconds, 0 or less when not known.</summary>
        public Func<float> OwnerRoundTrip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSwitches() => CurveEnabled = DriveEnabled = OwnerTripEnabled = true;

        // the owner's controls as applied to its car (SetDrive): the yaw rate they ask for at the state's speed, and braking
        const float DriveEase = 0.12f;       // s for the yaw rate to reach the steering's
        bool driveActive;
        float driveYawRate, driveDeceleration;

        // what Extrapolate showed for an owner tick, checked when that tick's state comes (CrashStats lead error)
        struct Guess
        {
            public float Tick;
            public Vector3 Position;
        }
        const int MaxGuesses = 32;
        const float MinCheckedSpeed = 2f;    // m/s: standing cars say nothing about the prediction
        readonly List<Guess> guesses = new();

        // velocity and yaw rate at the extrapolated moment (the arc has turned the state's velocity)
        Vector3 leadVelocity;
        float leadYawRate;

        public Vector3 PathVelocity => stateVelocity;

        /// <summary>The newest state's yaw (degrees) and fitted yaw rate (degrees/s).</summary>
        public float StateYaw => stateYaw;
        public float StateYawRate => stateYawRate;

        /// <summary>The velocity the proxy is shown with: the owner's (turned along its arc) plus pushes felt here the states do not carry yet. Not the shown movement, which also catches up on errors.</summary>
        public Vector3 LeadVelocity => leadVelocity + predictedVelocity;

        /// <summary>The owner's controls as its car applies them: <paramref name="targetYawRate"/> (degrees/s) and <paramref name="deceleration"/> (m/s²). Inactive where the model does not hold (sliding, airborne)</summary>
        public void SetDrive(bool active, float targetYawRate, float deceleration)
        {
            driveActive = active && DriveEnabled && float.IsFinite(targetYawRate) && float.IsFinite(deceleration);
            driveYawRate = driveActive ? targetYawRate : 0f;
            driveDeceleration = driveActive ? Mathf.Max(0f, deceleration) : 0f;
        }

        public float LeadYawRate => leadYawRate;

        /// <summary>The last <see cref="Show"/> jumped straight to its goal (a teleport).</summary>
        public bool Snapped { get; private set; }

        /// <summary>How far the last <see cref="Show"/> had the object from its goal before correcting (metres).</summary>
        public float LastError { get; private set; }

        /// <summary>Where the newest state has it (where the owner really was a moment ago).</summary>
        public Vector3 StatePosition => statePosition;

        public bool HasState => hasState;

        public bool Idle => offset == Vector3.zero && pending.Count == 0 && !crashActive && stateVelocity.sqrMagnitude < 1e-4f
                            && Mathf.Abs(stateYawRate) < 0.01f;

        public void Reset()
        {
            offset = stateVelocity = predictedVelocity = leadVelocity = Vector3.zero;
            stateYawRate = leadYawRate = 0f;
            driveActive = false;
            crashActive = false;
            pending.Clear();
            samples.Clear();
            guesses.Clear();
            hasState = hasClock = hasShown = false;
            lastAge = 0f;
        }

        public void Predict(Vector3 velocityChange, float lag)
        {
            if (pending.Count >= MaxPending || !float.IsFinite(velocityChange.x) || !float.IsFinite(velocityChange.z)) return;
            // vertical is the owner's business: a proxy floating up looks worse than none
            velocityChange.y = 0f;
            pending.Add(new Pending { Velocity = velocityChange, Until = Time.time + Mathf.Clamp(lag, 0.05f, 0.8f) });
        }

        /// <summary>A crash seen here gives the owner <paramref name="velocityChange"/>; shown until the states carry it, minus what their velocity already turned by</summary>
        public void PredictCrash(Vector3 velocityChange, float lag)
        {
            if (!float.IsFinite(velocityChange.x) || !float.IsFinite(velocityChange.z)) return;
            velocityChange.y = 0f;
            float now = Time.time;
            if (crashActive) velocityChange += CrashRemaining(now);
            else crashStart = now;
            crashActive = true;
            crashPush = velocityChange;
            crashPushAt = now;
            crashBase = stateVelocity;
            crashLag = Mathf.Clamp(lag, 0.05f, 0.8f);
        }

        // what of the crash the states do not show yet
        Vector3 CrashRemaining(float now)
        {
            // the owner's tyres take the crash's speed off as they do a push's (GripTime): held at full, the proxy flew on
            // past where its owner stopped and was pulled back (a snap past Snap) once the states showed it
            Vector3 push = crashPush * Mathf.Exp(-(now - crashPushAt) / GripTime);
            float size = push.magnitude;
            if (size < 0.01f) return Vector3.zero;
            Vector3 direction = push / size;
            float carried = Mathf.Clamp(Vector3.Dot(stateVelocity - crashBase, direction), 0f, size);
            Vector3 remaining = direction * (size - carried);
            // the owner never felt it (dropped there as an echo, or off the road by then): let go
            float late = now - crashStart - (crashLag + FitWindow + CrashGrace);
            return late > 0f ? remaining * Mathf.Exp(-late / FadeTime) : remaining;
        }

        /// <summary>A state came in from the owner (<see cref="NetworkTransform"/>'s OnNetworkTransformStateUpdated). Only the axes it carries changed; the rest are as before (<paramref name="current"/>, <paramref name="currentYaw"/> for the first).</summary>
        public void Receive(NetworkTransform.NetworkTransformState state, Vector3 current, float currentYaw, float tick)
        {
            if (tick > 0f) tickDelta = tick;
            int stateNumber = state.GetNetworkTick();
            if (hasState && stateNumber <= stateTick && !state.IsTeleportingNextFrame) return;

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

            // a few lost states at 200 km/h are 10 m by themselves
            float travelled = stateVelocity.magnitude * Mathf.Clamp((stateNumber - stateTick) * tickDelta, 0f, MaxStateGap);
            float jump = Jump + travelled;
            bool teleport = !hasState || state.IsTeleportingNextFrame || (position - statePosition).sqrMagnitude > jump * jump;
            if (!teleport) CheckGuess(stateNumber, position);
            if (teleport)
            {
                crashActive = false;
                guesses.Clear();
                samples.Clear();
                hasShown = hasClock = false;
            }
            else
            {
                float span = (stateNumber - stateTick) * tickDelta;
                if (span <= 0f || span > MaxStateGap || samples.Count == 0)
                {
                    // moving again after standing (no states while it stood): from where it stood a tick ago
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

        // least-squares line over the samples' ticks: its slope is the velocity, its value at the newest tick is where extrapolation starts
        void Fit(Vector3 newest, float newestYaw)
        {
            fitPosition = newest;
            fitYaw = newestYaw;
            stateVelocity = leadVelocity = Vector3.zero;
            stateYawRate = leadYawRate = 0f;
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
            fitPosition = meanPosition - stateVelocity * meanT;
            fitYaw = Mathf.Repeat(meanYaw - stateYawRate * meanT, 360f);
            leadVelocity = stateVelocity;
            leadYawRate = stateYawRate;
        }

        /// <summary>Where the owner has the object now, by the newest state; false before any. <paramref name="trip"/>: see <see cref="OneWayFromOwner"/>; <paramref name="now"/>: the real time, in physics steps a <see cref="StepClock"/>'s.</summary>
        public bool Extrapolate(float trip, double now, out Vector3 position, out float yaw)
        {
            position = statePosition;
            yaw = stateYaw;
            if (!hasState) return false;
            // no state for this long: it stopped where the newest has it (a resting object sends nothing), not still moving at the speed it slowed through
            if (now - receivedAt > MaxStateGap && samples.Count > 1)
            {
                samples.RemoveRange(0, samples.Count - 1);
                Fit(statePosition, stateYaw);
            }
            double sentAt = stateTick * (double)tickDelta + clockOffset;
            // age of the newest state: against the least delayed one, plus its trip and half a tick
            lastAge = Mathf.Clamp((float)(now - sentAt) + trip + tickDelta * 0.5f, 0f, MaxLead);
            position = fitPosition + Carry(lastAge, out leadVelocity, out float turned, out leadYawRate);
            yaw = fitYaw + turned;
            if (CurvePath && tickDelta > 0f)
            {
                if (guesses.Count >= MaxGuesses) guesses.RemoveAt(0);
                guesses.Add(new Guess { Tick = stateTick + lastAge / tickDelta, Position = position });
            }
            return true;
        }

        // a state came for an owner tick this machine extrapolated to: how far off was it (pushes and crashes left out, as their own guesses)
        void CheckGuess(int tick, Vector3 position)
        {
            float best = 0.5f;
            int found = -1;
            for (int i = 0; i < guesses.Count; i++)
            {
                float off = Mathf.Abs(guesses[i].Tick - tick);
                if (off <= best)
                {
                    best = off;
                    found = i;
                }
            }
            bool quiet = !crashActive && pending.Count == 0;
            if (found >= 0 && quiet && new Vector2(stateVelocity.x, stateVelocity.z).sqrMagnitude >= MinCheckedSpeed * MinCheckedSpeed)
            {
                Vector3 error = guesses[found].Position - position;
                error.y = 0f;
                CarParty.Cars.CrashStats.AddLeadError(error.magnitude);
            }
            // answered or never will be (no closure: this runs for every state of every car)
            int keep = 0;
            while (keep < guesses.Count && guesses[keep].Tick < tick + 0.5f) keep++;
            if (keep > 0) guesses.RemoveRange(0, keep);
        }

        /// <summary>From the fitted newest state, <paramref name="time"/> seconds on: the displacement, the velocity then, the nose's turn (degrees) and yaw rate then.</summary>
        Vector3 Carry(float time, out Vector3 velocity, out float noseTurn, out float yawRate)
        {
            if (!CurvePath || !CurveEnabled)
            {
                velocity = stateVelocity;
                yawRate = stateYawRate;
                noseTurn = Mathf.Clamp(stateYawRate * time, -MaxLeadTurn, MaxLeadTurn);
                return stateVelocity * time;
            }
            if (driveActive && !crashActive)
            {
                // gripping (SetDrive's caller checks): path and nose turn together, toward what the steering asks;
                // not in a crash the states do not show yet, whose push is no steering
                Vector3 moved = ProxyMotion.Advance(stateVelocity, stateYawRate, driveYawRate, DriveEase, driveDeceleration, time,
                    MaxLeadTurn, out velocity, out noseTurn, out yawRate);
                return moved;
            }
            // the path bends with the nose only as far as the car grips; a sliding or spinning car's nose turns on its own
            float pathRate = stateYawRate * ProxyMotion.PathFollowsYaw(stateVelocity, fitYaw);
            Vector3 carried = ProxyMotion.Advance(stateVelocity, pathRate, pathRate, 0f, 0f, time, MaxLeadTurn,
                out velocity, out _, out _);
            yawRate = stateYawRate;
            noseTurn = Mathf.Clamp(stateYawRate * time, -MaxLeadTurn, MaxLeadTurn);
            return carried;
        }

        /// <summary>One step toward <paramref name="goal"/> (from <see cref="Extrapolate"/>, cleared of walls): what to show, predictions on top.</summary>
        public Vector3 Show(Vector3 goal, float goalYaw, float dt, out float yaw)
        {
            StepPredictions(dt);
            goal += offset;
            Snapped = !hasShown || (goal - shown).sqrMagnitude > Snap * Snap;
            if (Snapped)
            {
                LastError = hasShown ? Vector3.Distance(goal, shown) : 0f;
                shown = goal;
                shownYaw = goalYaw;
                hasShown = true;
            }
            else
            {
                shown += (leadVelocity + predictedVelocity) * dt;
                shownYaw += leadYawRate * dt;
                LastError = Vector3.Distance(goal, shown);
                float k = 1f - Mathf.Exp(-dt / Correction);
                shown += Vector3.ClampMagnitude((goal - shown) * k, MaxCorrectionSpeed * dt);
                shownYaw = Mathf.LerpAngle(shownYaw, goalYaw, k);
                shownYaw = Mathf.Repeat(shownYaw, 360f);
            }
            yaw = shownYaw;
            return shown;
        }

        /// <summary>One step while the object is a real body here (a car in a crash): where it should come back to; false when too far off to come back by itself</summary>
        public bool Follow(Vector3 goal, Vector3 at, float atYaw, float dt, out Vector3 target)
        {
            StepPredictions(dt);
            target = goal + offset;
            Snapped = false;
            LastError = Vector3.Distance(target, at);
            if (!hasShown || LastError > Snap) return false;
            shown = at;
            shownYaw = Mathf.Repeat(atYaw, 360f);
            return true;
        }

        void StepPredictions(float dt)
        {
            predictedVelocity = Vector3.zero;
            float now = Time.time;
            Vector3 crashOffset = Vector3.zero;
            if (crashActive)
            {
                Vector3 remaining = CrashRemaining(now);
                if (remaining.sqrMagnitude < 0.01f) crashActive = false;
                else
                {
                    predictedVelocity = remaining;
                    // the states are this far behind the crash, at most the lag
                    crashOffset = remaining * Mathf.Min(now - crashStart, crashLag);
                }
            }
            if (pending.Count == 0)
            {
                offset = Vector3.ClampMagnitude(crashOffset, MaxOffset);
                return;
            }
            // each push is shown ahead of the states only until they carry it (its reply lag), then it and the way it moved
            // the car leave together. One offset summed over every push of a long shove grew for as long as the shove lasted
            // (sumo: metres), was held while pushes kept coming and slid the car back when they stopped.
            float grip = Mathf.Exp(-dt / GripTime);
            Vector3 push = Vector3.zero, held = Vector3.zero;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (now >= pending[i].Until)
                {
                    pending.RemoveAt(i);
                    continue;
                }
                var p = pending[i];
                push += p.Velocity;
                p.Offset += p.Velocity * dt;
                held += p.Offset;
                p.Velocity *= grip;
                pending[i] = p;
            }
            predictedVelocity += push;
            offset = Vector3.ClampMagnitude(held + crashOffset, MaxOffset);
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

        /// <summary>The trip between this machine and the owner's: half a round trip to or from the host; another client's object goes through the host (half of each one's round trip, plus a tick waiting there).</summary>
        public float OneWayFromOwner(NetworkBehaviour owner)
        {
            float rtt = RoundTrip(owner);
            if (owner.IsServer || owner.IsOwnedByServer) return rtt * 0.5f;
            return ThroughHost(rtt, OwnerTripEnabled && OwnerRoundTrip != null ? OwnerRoundTrip() : 0f, tickDelta);
        }

        /// <summary>Client to host to client. <paramref name="owners"/> not known (0 or less): taken as like <paramref name="mine"/>.</summary>
        public static float ThroughHost(float mine, float owners, float tick) =>
            (mine + (owners > 0f ? Mathf.Min(owners, 1f) : mine)) * 0.5f + tick;

        /// <summary>Seconds between the owner's newest state and now as extrapolated here (before any state: a guess from the trip and NGO's buffer).</summary>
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

        /// <summary>How far along <paramref name="move"/> a box (or a sphere when <paramref name="sphereRadius"/> &gt; 0) can go before meeting walls, kerbs or ground; anything with a body never stops it.</summary>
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
                if (hit.distance <= 0f) continue;
                free = Mathf.Min(free, Mathf.Max(0f, hit.distance - 0.05f));
            }
            return direction * free;
        }
    }
}
