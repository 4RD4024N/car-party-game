using CarParty.Cars;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// A physics prop shared online (crates, cones, parked cars, balls): the host simulates it and
    /// NetworkTransform replicates the result, clients get a kinematic proxy. Offline it stays a plain Rigidbody.
    /// (NGO's NetworkRigidbody makes the body kinematic in Awake, which would freeze props offline.)
    /// On clients the locally simulated car drives through prop proxies instead of hitting them like walls;
    /// the host sees that car push the real prop a moment later.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(NetworkTransform))]
    public class NetworkProp : NetworkBehaviour
    {
        public const int LocalCarLayer = 8;
        public const int PropLayer = 9;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void SetupLayers() => Physics.IgnoreLayerCollision(LocalCarLayer, PropLayer, true);

        public override void OnNetworkSpawn()
        {
            if (!IsServer) gameObject.layer = PropLayer;

            if (TryGetComponent(out CarController car))
            {
                car.Simulate = IsServer;
                return;
            }

            var body = GetComponent<Rigidbody>();
            body.isKinematic = !IsServer;
            if (!IsServer) body.interpolation = RigidbodyInterpolation.None;
        }
    }
}
