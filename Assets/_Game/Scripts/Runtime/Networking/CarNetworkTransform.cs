using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// The car's NetworkTransform. NGO shows a proxy where its owner was a little while ago (<see cref="ViewLag"/>):
    /// two cars bumper to bumper on one machine are a car length apart on the other, and a crash happens on one
    /// screen only. On proxies the car is led to about where it really is now and crashes felt here run ahead of the
    /// network (see <see cref="ProxyLead"/>); a wall ahead stops the lead (a car that just crashed into it is not
    /// shown inside it). The host's rule checks read these positions too: the lead is off by centimetres.
    /// </summary>
    public class CarNetworkTransform : NetworkTransform
    {
        readonly ProxyLead lead = new();
        Rigidbody body;
        BoxCollider hull;

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Rigidbody>();
            hull = GetComponent<BoxCollider>();
        }

        /// <summary>Proxy: seconds between where NGO shows the car here and where its owner has it now.</summary>
        public float ViewLag => lead.ViewLag(this);

        /// <summary>Proxy: seconds until a push sent from here now shows in the replicated movement.</summary>
        public float ReplyLag => lead.OneWayFromOwner(this) + ViewLag;

        /// <summary>Proxy: the owner is about to get <paramref name="velocityChange"/> (a crash or a push felt here).</summary>
        public void Predict(Vector3 velocityChange)
        {
            if (IsSpawned && !CanCommitToTransform) lead.Predict(velocityChange, ReplyLag);
        }

        public override void OnFixedUpdate()
        {
            base.OnFixedUpdate();
            if (!IsSpawned || CanCommitToTransform || !body)
            {
                lead.Reset();
                return;
            }

            Vector3 target = GetSpaceRelativePosition(true);
            Quaternion rotation = GetSpaceRelativeRotation(true);
            Vector3 ahead = lead.Step(target, rotation.eulerAngles.y, Time.fixedDeltaTime, ViewLag, out float yaw);
            if (hull && ahead != Vector3.zero)
            {
                Vector3 scale = transform.lossyScale;
                ahead = ProxyLead.Clear(target + rotation * Vector3.Scale(hull.center, scale),
                    Vector3.Scale(hull.size * 0.5f, scale) * 0.9f, rotation, 0f, ahead);
            }
            body.MovePosition(target + ahead);
            body.MoveRotation(Quaternion.AngleAxis(yaw, Vector3.up) * rotation);
        }
    }
}
