using CarParty.Cars;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// The car's NetworkTransform. NGO shows a proxy where its owner was a little while ago: two cars bumper to bumper
    /// on one machine are a car length apart on the other, and a crash happens on one screen only. On proxies the car
    /// is shown where its owner has it now, carried on from the newest state the owner sent, and crashes felt here run
    /// ahead of the network (see <see cref="ProxyLead"/>); a wall ahead stops the lead (a car that just crashed into it
    /// is not shown inside it). The host's rule checks read these positions too. NGO's interpolation still gives the
    /// pitch and roll.
    /// </summary>
    public class CarNetworkTransform : NetworkTransform
    {
        readonly ProxyLead lead = new();
        Rigidbody body;
        CarController car;

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            car = GetComponent<CarController>();
            // A crash with this proxy is worked out from its owner's speed, not from the shown movement (which also
            // catches up on errors: a car seen a little behind would hit as if it were faster than it is).
            if (car) car.ProxyPathVelocity = () => lead.LeadVelocity;
        }

        /// <summary>Proxy: seconds between the owner's newest state and where it is shown here (now).</summary>
        public float ViewLag => lead.ViewLag(this);

        /// <summary>Proxy: seconds until a push sent from here now shows in the replicated movement.</summary>
        public float ReplyLag => lead.OneWayFromOwner(this) + ViewLag;

        /// <summary>Proxy: the owner is about to get <paramref name="velocityChange"/> (a crash or a push felt here).</summary>
        public void Predict(Vector3 velocityChange)
        {
            if (IsSpawned && !CanCommitToTransform) lead.Predict(velocityChange, ReplyLag);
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
                return;
            }

            // NGO's interpolated pose: the pitch and roll, and the place until the first state comes in.
            Vector3 interpolated = GetSpaceRelativePosition(true);
            Quaternion rotation = GetSpaceRelativeRotation(true);
            if (!lead.Extrapolate(lead.OneWayFromOwner(this), out Vector3 goal, out float goalYaw))
            {
                body.MovePosition(interpolated);
                body.MoveRotation(rotation);
                return;
            }

            // From where the owner really was (the newest state) to now: stopped by a wall in between.
            Vector3 from = lead.StatePosition;
            if (car)
            {
                // The whole body swept, roof and all (a van under a low ceiling stops at it).
                Bounds shape = car.BodyBounds;
                Vector3 scale = transform.lossyScale;
                Quaternion facing = Quaternion.Euler(0f, goalYaw, 0f);
                goal = from + ProxyLead.Clear(from + facing * Vector3.Scale(shape.center, scale),
                    Vector3.Scale(shape.extents, scale) * 0.9f, facing, 0f, goal - from);
            }

            Vector3 position = lead.Show(goal, goalYaw, Time.fixedDeltaTime, out float yaw);
            Quaternion shownRotation = Quaternion.AngleAxis(Mathf.DeltaAngle(rotation.eulerAngles.y, yaw), Vector3.up) * rotation;
            if (lead.Snapped)
            {
                // A jump, not a movement: MovePosition would sweep the kinematic body there at hundreds of m/s and
                // fling whatever stands beside it.
                body.position = position;
                body.rotation = shownRotation;
                return;
            }
            body.MovePosition(position);
            body.MoveRotation(shownRotation);
        }
    }
}
