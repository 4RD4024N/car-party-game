using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    // Another player's car around a touch: the gap to it, and its time as a real body here (Loose).
    public partial class CarController
    {
        // ---- another player's car as a real body ----
        // Another player's car is a kinematic proxy placed by its owner's states. Around a touch it becomes a real body here
        // (Loose): the solver crashes two masses, it spins, tips and shoves the next car, on its own tyres and its owner's
        // controls, and is led back to its owner's place by forces (ProxyPull, CarNetworkTransform.FollowLoose).

        /// <summary>Off: other players' cars stay kinematic in crashes, as before (the network overlay's A/B switch).</summary>
        public static bool LooseProxies = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLooseSwitch() => LooseProxies = true;

        const float LooseGap = 0.1f;        // m between the bodies: about to touch
        const float LooseLead = 0.06f;      // s of their closing on top: a real body before the solver has them meet
        const float LooseNearExtra = 0.3f;  // m farther before it counts as apart again
        const float LooseApart = 0.3f;      // s apart before it goes back on rails
        const float LooseSettled = 0.3f;    // m off at most then
        const float MaxLooseApart = 2f;     // s apart: back on rails however far off
        bool loose;
        float looseTouchedAt, looseNearAt, looseCrashUntil, looseAgainAt;

        /// <summary>A proxy that is a real body for now.</summary>
        public bool Loose => loose;
        // its body moves by forces here: driven here, or a loose proxy
        bool Physical => simulate || loose;

        bool CanLoosen => LooseProxies && !simulate && !loose && Time.time >= looseAgainAt && IsInWorld && sim != null && ProxyPathVelocity != null
                          // on a loop or wall ride its owner's own gravity holds it
                          && (StuntSurface.Count == 0 || Vector3.Dot(transform.up, Vector3.up) > 0.85f);

        void Loosen()
        {
            if (!CanLoosen) return;
            loose = true;
            looseNearAt = Time.time;
            looseTouchedAt = looseCrashUntil = float.NegativeInfinity;
            boostShare = IsBoosting ? 1f : 0f;
            sim.Reset();
            sim.StartRolling();
            rb.isKinematic = false;
            rb.linearVelocity = lastVelocity = proxyVelocity = Vector3.ClampMagnitude(ProxyPathVelocity(), MaxProxySpeed);
            rb.angularVelocity = lastAngularVelocity = Vector3.up * (ProxyYawRate != null ? ProxyYawRate() * Mathf.Deg2Rad : 0f);
            CrashStats.Loosened++;
        }

        /// <summary>Back on rails: placed by its owner's states again, for at least <paramref name="rest"/> seconds (it could not come back by itself).</summary>
        public void EndLoose(float rest = 0f)
        {
            if (!loose) return;
            loose = false;
            looseAgainAt = Time.time + rest;
            if (!simulate) rb.isKinematic = true;
            OnStuntSurface = false;
            boostShare = 0f;
            sim?.Reset();
        }

        /// <summary>Loose: a crash its owner's states cannot show for <paramref name="seconds"/>; nothing pulls it until then.</summary>
        public void LetGo(float seconds)
        {
            if (loose) looseCrashUntil = Time.time + seconds;
        }

        /// <summary>Loose: nothing near it any more and it is about where its owner has it (<paramref name="error"/> m off).</summary>
        public bool LooseOver(float error)
        {
            float apart = Time.time - Mathf.Max(looseNearAt, Mathf.Max(looseTouchedAt, looseCrashUntil));
            return apart > MaxLooseApart || apart > LooseApart && error < LooseSettled;
        }

        /// <summary>Loose: this step's forces toward where its owner has it.</summary>
        public void PullLoose(Vector3 goal, Vector3 goalVelocity, Quaternion goalRotation, float goalYawRate, float dt)
        {
            if (!loose || rb.isKinematic) return;
            float hold = ProxyPull.Hold(Time.time, looseTouchedAt, looseCrashUntil);
            Vector3 push = ProxyPull.Push(rb.linearVelocity, goal - rb.position, goalVelocity, hold, dt);
            Vector3 twist = ProxyPull.Twist(rb.rotation, rb.angularVelocity, goalRotation, goalYawRate, hold, dt);
            if (float.IsFinite(push.sqrMagnitude)) rb.AddForce(push, ForceMode.VelocityChange);
            if (float.IsFinite(twist.sqrMagnitude)) rb.AddTorque(twist, ForceMode.VelocityChange);
        }

        // gap m between this car and other's proxy: near enough to touch within a few steps, it becomes a real body
        void LoosenNear(CarController other, float gap)
        {
            if (other.simulate) return;
            Vector3 closing = other.Velocity - Velocity;
            closing.y = 0f;
            float reach = LooseGap + closing.magnitude * LooseLead;
            if (other.loose)
            {
                if (gap < reach + LooseNearExtra) other.looseNearAt = Time.time;
                return;
            }
            if (gap < reach && Collides(other)) other.Loosen();
        }

        // not while the pair passes through each other (an echo's ghost, a mode without car contact)
        bool Collides(CarController other) =>
            bodyColliders.Count > 0 && other.bodyColliders.Count > 0 && bodyColliders[0] && other.bodyColliders[0]
            && !Physics.GetIgnoreCollision(bodyColliders[0], other.bodyColliders[0]);

        // a loose proxy's own step: tyres, suspension and engine under its owner's controls; no tank, air control or righting (its owner's business)
        void LooseStep(float dt)
        {
            StuntSurfaceStep();
            if (!Mathf.Approximately(twistGravity, 1f)) rb.AddForce(Physics.gravity * (twistGravity - 1f), ForceMode.Acceleration);
            float throttle = Throttle;
            if (BurnoutBraking && UsesDriftHandling) throttle = Mathf.Abs(ForwardSpeed) > .5f ? -Mathf.Sign(ForwardSpeed) : 0f;
            boostShare = Mathf.MoveTowards(boostShare, IsBoosting ? 1f : 0f, dt / Mathf.Max(0.01f, boostRampTime));
            sim.EnginePull = gearbox.Pull;
            sim.EngineRevs = gearbox.Rpm;
            sim.Step(throttle, InputEnabled ? steerInput : 0f, Handbrake, SpeedLimit, Mathf.Min(topReverseSpeed, SpeedLimit), dt,
                gearbox.DriveFactor, boostAcceleration * boostPowerScale * rb.mass * boostShare * gearbox.DriveFactor,
                stuntAcceleration, OnStuntSurface, BurnoutBraking && !UsesDriftHandling, gearbox.CurrentGearTopSpeed, false);

            // pushed into another player's car: that one gives way too
            foreach (var other in All)
            {
                if (!other || other == this || !other.CanLoosen || !NearForGap(other)) continue;
                LoosenNear(other, GapTo(other));
            }
        }

        // a crash with other, worked out by the car driven here: this proxy leaves it as its owner's car will
        void TakeLooseCrash(CarController other, Vector3 normal, bool shoved, in Shove shove)
        {
            if (!loose) return;
            looseTouchedAt = Time.time;
            ShareMomentum(other, normal);
            if (!shoved) return;
            rb.AddForce(shove.Push, ForceMode.VelocityChange);
            rb.AddTorque(Vector3.up * shove.Yaw, ForceMode.VelocityChange);
        }

        // leaning on a loose proxy the solver moves both; what it gave the proxy goes to its owner
        void ReportLoosePush(Collision collision, Vector3 normal, CarController other)
        {
            float change = Mathf.Abs(Vector3.Dot(collision.impulse, normal)) / Mathf.Max(1f, other.rb.mass);
            if (float.IsFinite(change) && change > MinLoosePush) RemotePushed?.Invoke(other, -normal * change);
        }
        const float MinLoosePush = 0.02f;   // m/s a physics step: less is two cars just resting on each other

        // corners of the body's colliders, in car space and where they are this physics step (ContactGap)
        readonly List<Vector3> bodyPoints = new(), bodyPointsWorld = new();
        float bodyPointsAt = -1f;

        List<Vector3> BodyPointsNow()
        {
            if (bodyPointsAt == Time.fixedTime) return bodyPointsWorld;
            bodyPointsAt = Time.fixedTime;
            bodyPointsWorld.Clear();
            var place = Matrix4x4.TRS(rb.position, rb.rotation, transform.lossyScale);
            foreach (var p in bodyPoints) bodyPointsWorld.Add(place.MultiplyPoint3x4(p));
            return bodyPointsWorld;
        }

        // gaps to other players' cars near this one, as shown here (ContactGap)
        readonly Dictionary<CarController, ContactGap.Trail> gapTrails = new();
        const float GapRange = 2f;          // m between the bodies' circles: farther, the cars count as nowhere near
        // a report also waits for ticks and, a push, for its message (NetworkPlayer.PushSendInterval); the trip is added
        const float ReportDelay = 0.15f;    // s
        const float MaxReportAge = 0.5f;    // s

        // where simulated, every physics step
        void TrackGaps()
        {
            foreach (var other in All)
            {
                if (!other || other == this || other.simulate || !other.IsInWorld) continue;
                if (!NearForGap(other)) continue;
                if (!gapTrails.TryGetValue(other, out var trail)) gapTrails[other] = trail = new ContactGap.Trail();
                float gap = GapTo(other);
                trail.Add(Time.time, gap);
                LoosenNear(other, gap);
            }
        }

        bool NearForGap(CarController other)
        {
            float near = bodyBounds.extents.magnitude + other.bodyBounds.extents.magnitude + GapRange;
            return (other.rb.position - rb.position).sqrMagnitude <= near * near;
        }

        float GapTo(CarController other) => ContactGap.Between(BodyPointsNow(), other.BodyPointsNow(),
            rb.rotation * Vector3.forward, other.rb.rotation * Vector3.forward);

        /// <summary>Where simulated: the least gap (m) shown here to another player's car around a contact its machine now reports, <paramref name="travel"/> seconds after sending.</summary>
        public float GapAtReport(CarController other, float travel) =>
            other && gapTrails.TryGetValue(other, out var trail)
                ? trail.Least(Time.time - Mathf.Min(Mathf.Max(0f, travel) + ReportDelay, MaxReportAge))
                : float.PositiveInfinity;
    }
}
