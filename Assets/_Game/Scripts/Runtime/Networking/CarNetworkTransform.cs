using CarParty.Cars;
using CarParty.Core;
using CarParty.Players;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>The car's NetworkTransform. NGO shows a proxy where its owner was a while ago; here it is shown where the owner has it now, carried on from the newest state (see <see cref="ProxyLead"/>) and stopped by walls ahead. The host's rule checks read these positions too.</summary>
    public class CarNetworkTransform : NetworkTransform
    {
        readonly ProxyLead lead = new();
        Rigidbody body;
        CarController car;
        NetworkPlayer player;

        // the owner's controls carry the proxy on only where its handling model holds: on the ground, gripping, at speed
        const float DriveMinSpeed = 4f;        // m/s: slower, the tyres' geometry turns it, not the yaw model
        const float DriveMaxClimb = 3f;        // m/s up or down: a jump or a fall
        const float DriveMaxDeceleration = 20f; // m/s²

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            car = GetComponent<CarController>();
            // a car's path turns with its nose (ProxyMotion)
            lead.CurvePath = true;
            player = GetComponent<NetworkPlayer>();
            // crashes with a proxy use its owner's speed, not the shown movement (which also catches up on errors)
            if (car) car.ProxyPathVelocity = () => lead.LeadVelocity;
        }

        public float ViewLag => lead.ViewLag(this);

        /// <summary>Proxy: seconds a message from the owner's machine takes to get here.</summary>
        public float OneWay => lead.OneWayFromOwner(this);

        // after a crash seen here: how far the shown car strays from where the states put it, until they catch up (CrashStats)
        const float CrashWatch = 1.5f;
        float crashWatchFrom = float.NegativeInfinity, crashPeakError;
        bool watchingCrash, shownOnce;

        /// <summary>Proxy: seconds until a push sent from here now shows in the replicated movement.</summary>
        public float ReplyLag => lead.OneWayFromOwner(this) + ViewLag;

        /// <summary>Proxy: the owner is about to get <paramref name="velocityChange"/> (a crash or a push felt here).</summary>
        public void Predict(Vector3 velocityChange)
        {
            if (IsSpawned && !CanCommitToTransform) lead.Predict(velocityChange, ReplyLag);
        }

        /// <summary>Proxy: a crash seen here gives the owner <paramref name="velocityChange"/> (shown until the states carry it).</summary>
        public void PredictCrash(Vector3 velocityChange)
        {
            if (!IsSpawned || CanCommitToTransform) return;
            lead.PredictCrash(velocityChange, ReplyLag);
            if (watchingCrash) CrashStats.AddPeakError(crashPeakError);
            watchingCrash = true;
            crashWatchFrom = Time.time;
            crashPeakError = 0f;
        }

        void WatchCrash()
        {
            bool jumped = lead.Snapped && shownOnce;
            shownOnce = true;
            if (jumped) CrashStats.Snaps++;
            if (!watchingCrash) return;
            if (jumped) CrashStats.SnapsAfterCrash++;
            crashPeakError = Mathf.Max(crashPeakError, lead.LastError);
            if (Time.time - crashWatchFrom < CrashWatch) return;
            CrashStats.AddPeakError(crashPeakError);
            watchingCrash = false;
        }

        // what the owner's steering and brakes do to its car from the newest state on (ProxyLead.SetDrive)
        void UpdateDrive()
        {
            if (!car || !player || !lead.HasState)
            {
                lead.SetDrive(false, 0f, 0f);
                return;
            }
            Vector3 velocity = lead.PathVelocity;
            float forwardSpeed = Vector3.Dot(velocity, Quaternion.Euler(0f, lead.StateYaw, 0f) * Vector3.forward);
            var applied = player.AppliedInput;
            var gm = GameManager.Instance;
            bool twisted = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing
                           && gm.Mutator is RoundMutator.Ice or RoundMutator.LowGravity;
            bool holds = !applied.Handbrake && !twisted
                         && Mathf.Abs(forwardSpeed) >= DriveMinSpeed && Mathf.Abs(velocity.y) <= DriveMaxClimb
                         && ProxyMotion.PathFollowsYaw(velocity, lead.StateYaw) >= 0.999f;
            if (!holds || !car.ProxyDrive(applied.Steer, applied.Throttle, forwardSpeed, out float yawRate, out float deceleration))
            {
                lead.SetDrive(false, 0f, 0f);
                return;
            }
            lead.SetDrive(true, yawRate, Mathf.Min(deceleration, DriveMaxDeceleration));
        }

        protected override void OnNetworkTransformStateUpdated(ref NetworkTransformState oldState, ref NetworkTransformState newState)
        {
            base.OnNetworkTransformStateUpdated(ref oldState, ref newState);
            if (CanCommitToTransform || !NetworkManager) return;
            lead.Receive(newState, GetSpaceRelativePosition(true), GetSpaceRelativeRotation(true).eulerAngles.y,
                NetworkManager.ServerTime.FixedDeltaTime);
        }

        public override void OnFixedUpdate()
        {
            base.OnFixedUpdate();
            if (!IsSpawned || CanCommitToTransform || !body)
            {
                lead.Reset();
                shownOnce = watchingCrash = false;
                return;
            }

            // NGO's pose supplies pitch and roll, and position until the first state
            Vector3 interpolated = GetSpaceRelativePosition(true);
            Quaternion rotation = GetSpaceRelativeRotation(true);
            UpdateDrive();
            if (!lead.Extrapolate(lead.OneWayFromOwner(this), out Vector3 goal, out float goalYaw))
            {
                body.MovePosition(interpolated);
                body.MoveRotation(rotation);
                return;
            }

            // sweep from the newest state to now, stopped by walls
            Vector3 from = lead.StatePosition;
            if (car)
            {
                // whole body swept, roof included
                Bounds shape = car.BodyBounds;
                Vector3 scale = transform.lossyScale;
                Quaternion facing = Quaternion.Euler(0f, goalYaw, 0f);
                goal = from + ProxyLead.Clear(from + facing * Vector3.Scale(shape.center, scale),
                    Vector3.Scale(shape.extents, scale) * 0.9f, facing, 0f, goal - from);
            }

            Vector3 position = lead.Show(goal, goalYaw, Time.fixedDeltaTime, out float yaw);
            WatchCrash();
            Quaternion shownRotation = Quaternion.AngleAxis(Mathf.DeltaAngle(rotation.eulerAngles.y, yaw), Vector3.up) * rotation;
            if (lead.Snapped)
            {
                // a jump, not a movement: MovePosition would sweep the body at hundreds of m/s and fling neighbours
                body.position = position;
                body.rotation = shownRotation;
                return;
            }
            body.MovePosition(position);
            body.MoveRotation(shownRotation);
        }
    }
}
