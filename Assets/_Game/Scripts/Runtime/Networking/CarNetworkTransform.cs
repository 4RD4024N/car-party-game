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
        // the proxy is moved in physics steps: its place is worked out for the step's time, not the moment the step happens to run
        readonly StepClock clock = new();
        double stepTime;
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
            if (car) car.ProxyYawRate = () => lead.LeadYawRate;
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
            if (car) car.LetGo(Mathf.Clamp(ReplyLag + CrashStatesMargin, 0.15f, 0.6f));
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

        // a car that is a real body here (CarController.Loose) comes back to its owner's place by forces
        const float CrashStatesMargin = 0.1f; // s past the reply before the states' fitted velocity shows a crash
        const float MaxFall = 0.75f;          // m below its owner's place: fell off something here only
        const float StuckError = 1.5f, StuckTime = 1f; // m off for s: something is in its way
        const float LostRest = 0.5f;          // s on rails after it could not come back by itself
        const float TiltFade = 0.15f;         // s
        float stuckFor;
        // pitch and roll of the newest state (NGO's interpolation rests while loose)
        Vector3 stateEuler;
        // back on rails: what is left of the tilt the crash gave it here
        Quaternion tiltLeft = Quaternion.identity;

        // false: no longer loose (or never was), place it as usual
        bool FollowLoose()
        {
            if (!car || !car.Loose) return false;
            if (!lead.HasState || !CarController.LooseProxies)
            {
                EndLoose();
                return false;
            }
            UpdateDrive();
            lead.Extrapolate(lead.OneWayFromOwner(this), stepTime, out Vector3 goal, out float goalYaw);
            goal = ClearOfWalls(goal, goalYaw);
            float dt = Time.fixedDeltaTime;
            bool near = lead.Follow(goal, body.position, body.rotation.eulerAngles.y, dt, out Vector3 target);
            WatchCrash();
            stuckFor = lead.LastError > StuckError ? stuckFor + dt : 0f;
            bool lost = !near || stuckFor > StuckTime || body.position.y < target.y - MaxFall;
            if (lost || car.LooseOver(lead.LastError))
            {
                EndLoose(lost ? LostRest : 0f);
                return false;
            }
            car.PullLoose(target, lead.LeadVelocity, Quaternion.Euler(stateEuler.x, goalYaw, stateEuler.z), lead.LeadYawRate, dt);
            return true;
        }

        void EndLoose(float rest = 0f)
        {
            stuckFor = 0f;
            Quaternion shown = body.rotation;
            tiltLeft = Quaternion.Inverse(Quaternion.Euler(stateEuler.x, shown.eulerAngles.y, stateEuler.z)) * shown;
            car.EndLoose(rest);
        }

        // sweep from the newest state to goal, stopped by walls; whole body swept, roof included
        Vector3 ClearOfWalls(Vector3 goal, float goalYaw)
        {
            if (!car) return goal;
            Vector3 from = lead.StatePosition;
            Bounds shape = car.BodyBounds;
            Vector3 scale = transform.lossyScale;
            Quaternion facing = Quaternion.Euler(0f, goalYaw, 0f);
            return from + ProxyLead.Clear(from + facing * Vector3.Scale(shape.center, scale),
                Vector3.Scale(shape.extents, scale) * 0.9f, facing, 0f, goal - from);
        }

        protected override void OnNetworkTransformStateUpdated(ref NetworkTransformState oldState, ref NetworkTransformState newState)
        {
            base.OnNetworkTransformStateUpdated(ref oldState, ref newState);
            if (CanCommitToTransform || !NetworkManager) return;
            lead.Receive(newState, GetSpaceRelativePosition(true), GetSpaceRelativeRotation(true).eulerAngles.y,
                NetworkManager.ServerTime.FixedDeltaTime);
            Vector3 euler = newState.HasRotAngleChange ? newState.GetRotation().eulerAngles : stateEuler;
            if (newState.HasRotAngleX && float.IsFinite(euler.x)) stateEuler.x = euler.x;
            if (newState.HasRotAngleZ && float.IsFinite(euler.z)) stateEuler.z = euler.z;
            if (newState.IsTeleportingNextFrame && car && car.Loose) EndLoose();
        }

        public override void OnFixedUpdate()
        {
            if (IsSpawned && !CanCommitToTransform)
                stepTime = clock.Step(Time.realtimeSinceStartupAsDouble, Time.fixedDeltaTime / Mathf.Max(0.01f, Time.timeScale));
            // before NGO's own step: it would place the body where the owner was
            if (IsSpawned && !CanCommitToTransform && body && FollowLoose()) return;
            base.OnFixedUpdate();
            if (!IsSpawned || CanCommitToTransform || !body)
            {
                if (car && car.Loose) EndLoose();
                lead.Reset();
                clock.Reset();
                shownOnce = watchingCrash = false;
                return;
            }

            // NGO's pose supplies pitch and roll, and position until the first state
            Vector3 interpolated = GetSpaceRelativePosition(true);
            Quaternion rotation = GetSpaceRelativeRotation(true);
            UpdateDrive();
            if (!lead.Extrapolate(lead.OneWayFromOwner(this), stepTime, out Vector3 goal, out float goalYaw))
            {
                body.MovePosition(interpolated);
                body.MoveRotation(rotation);
                return;
            }

            goal = ClearOfWalls(goal, goalYaw);
            Vector3 position = lead.Show(goal, goalYaw, Time.fixedDeltaTime, out float yaw);
            WatchCrash();
            Quaternion shownRotation = Quaternion.AngleAxis(Mathf.DeltaAngle(rotation.eulerAngles.y, yaw), Vector3.up) * rotation;
            if (lead.Snapped) tiltLeft = Quaternion.identity;
            tiltLeft = Quaternion.Slerp(tiltLeft, Quaternion.identity, 1f - Mathf.Exp(-Time.fixedDeltaTime / TiltFade));
            shownRotation *= tiltLeft;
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
