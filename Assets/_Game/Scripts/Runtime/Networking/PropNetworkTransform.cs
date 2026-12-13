using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>A prop's NetworkTransform (see <see cref="NetworkProp"/>). The proxy is shown where the host has the prop now, carried on from its newest state, so a touch by this machine's car runs ahead of the network (see <see cref="ProxyLead"/>).</summary>
    public class PropNetworkTransform : NetworkTransform
    {
        readonly ProxyLead lead = new();
        Collider shape;

        protected override void Awake()
        {
            base.Awake();
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger)
                {
                    shape = c;
                    break;
                }
        }

        public float ViewLag => lead.ViewLag(this);

        /// <summary>Proxy: seconds until a push sent from here now shows in the replicated movement.</summary>
        public float ReplyLag => lead.OneWayFromOwner(this) + ViewLag;

        public Vector3 PathVelocity => lead.PathVelocity;

        /// <summary>Proxy: this car touched the prop; the host gets <paramref name="velocityChange"/> in about <paramref name="lag"/> s and it shows here <see cref="ViewLag"/> later.</summary>
        public void Predict(Vector3 velocityChange, float lag)
        {
            if (IsSpawned && !CanCommitToTransform) lead.Predict(velocityChange, lag + ViewLag);
        }

        protected override void OnNetworkTransformStateUpdated(ref NetworkTransformState oldState, ref NetworkTransformState newState)
        {
            base.OnNetworkTransformStateUpdated(ref oldState, ref newState);
            if (CanCommitToTransform || !NetworkManager) return;
            lead.Receive(newState, GetSpaceRelativePosition(true), 0f, NetworkManager.ServerTime.FixedDeltaTime);
        }

        public override void OnUpdate()
        {
            base.OnUpdate();
            if (!IsSpawned || CanCommitToTransform)
            {
                lead.Reset();
                return;
            }
            // hundreds of props stand still: one at rest costs nothing
            if (!lead.HasState || lead.Idle && (transform.position - lead.StatePosition).sqrMagnitude < 1e-6f) return;
            if (!lead.Extrapolate(lead.OneWayFromOwner(this), Time.realtimeSinceStartupAsDouble, out Vector3 goal, out _)) return;

            Vector3 from = lead.StatePosition;
            if (shape && !lead.Idle)
            {
                // box for anything boxy, sphere for a ball: the lead stops at the ground and walls
                Vector3 offset = shape.bounds.center - transform.position;
                goal = from + (shape is SphereCollider
                    ? ProxyLead.Clear(from + offset, Vector3.zero, Quaternion.identity, shape.bounds.extents.x * 0.9f, goal - from)
                    : ProxyLead.Clear(from + offset, shape.bounds.extents * 0.9f, Quaternion.identity, 0f, goal - from));
            }
            transform.position = lead.Show(goal, 0f, Time.deltaTime, out _);
        }
    }
}
