using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// A prop's NetworkTransform (see <see cref="NetworkProp"/>). On a client the host's prop is shown where it was
    /// a little while ago; a ball flying at a car would be inside it before the host's answer came back. Here the
    /// proxy is led to about where the prop really is now, and a touch by this machine's car runs ahead of the
    /// network (see <see cref="ProxyLead"/>). A prop at rest costs nothing.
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

        public override void OnUpdate()
        {
            base.OnUpdate();
            if (!IsSpawned || CanCommitToTransform)
            {
                lead.Reset();
                return;
            }

            Vector3 target = GetSpaceRelativePosition(true);
            // Hundreds of props stand still: only a moving one (or one being pushed) asks for the lag.
            Vector3 ahead = lead.Step(target, 0f, Time.deltaTime, lead.Idle ? 0f : ViewLag, out _);
            if (ahead == Vector3.zero) return;
            if (shape)
            {
                // A box for anything boxy, a sphere for a ball: the lead stops at the ground and walls it would meet.
                Vector3 offset = shape.bounds.center - transform.position;
                if (shape is SphereCollider)
                    ahead = ProxyLead.Clear(target + offset, Vector3.zero, Quaternion.identity, shape.bounds.extents.x * 0.9f, ahead);
                else
                    ahead = ProxyLead.Clear(target + offset, shape.bounds.extents * 0.9f, Quaternion.identity, 0f, ahead);
            }
            transform.position = target + ahead;
        }
    }
}
