using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// A prop's NetworkTransform (see <see cref="NetworkProp"/>). On a client NGO shows the host's prop where it was
    /// a little while ago; a ball flying at a car would be inside it before the host's answer came back. Here the
    /// proxy is shown where the prop really is now, carried on from the host's newest state, and a touch by this
    /// machine's car runs ahead of the network (see <see cref="ProxyLead"/>). A prop at rest costs nothing.
    /// </summary>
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

        /// <summary>Proxy: seconds between where NGO shows the prop here and where the host has it now.</summary>
        public float ViewLag => lead.ViewLag(this);

        /// <summary>Proxy: seconds until a push sent from here now shows in the replicated movement.</summary>
        public float ReplyLag => lead.OneWayFromOwner(this) + ViewLag;

        /// <summary>World velocity of the replicated movement, on a proxy.</summary>
        public Vector3 PathVelocity => lead.PathVelocity;

        /// <summary>
        /// Proxy: this machine's car touched the prop, which gets <paramref name="velocityChange"/> on the host in
        /// about <paramref name="lag"/> seconds and shows it here <see cref="ViewLag"/> later.
        /// </summary>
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
            // Hundreds of props stand still: one at rest where its last state has it costs nothing.
            if (!lead.HasState || lead.Idle && (transform.position - lead.StatePosition).sqrMagnitude < 1e-6f) return;
            if (!lead.Extrapolate(lead.OneWayFromOwner(this), out Vector3 goal, out _)) return;

            Vector3 from = lead.StatePosition;
            if (shape && !lead.Idle)
            {
                // A box for anything boxy, a sphere for a ball: the lead stops at the ground and walls it would meet.
                Vector3 offset = shape.bounds.center - transform.position;
                goal = from + (shape is SphereCollider
                    ? ProxyLead.Clear(from + offset, Vector3.zero, Quaternion.identity, shape.bounds.extents.x * 0.9f, goal - from)
                    : ProxyLead.Clear(from + offset, shape.bounds.extents * 0.9f, Quaternion.identity, 0f, goal - from));
            }
            transform.position = lead.Show(goal, 0f, Time.deltaTime, out _);
        }
    }
}
