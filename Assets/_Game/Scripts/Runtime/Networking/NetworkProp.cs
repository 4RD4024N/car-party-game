using CarParty.Cars;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>
    /// A physics prop shared online (crates, cones, parked cars): the host simulates it and NetworkTransform
    /// replicates the result, clients get a kinematic proxy. Offline it stays a plain Rigidbody.
    /// (NGO's NetworkRigidbody makes the body kinematic in Awake, which would freeze props offline.)
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(NetworkTransform))]
    public class NetworkProp : NetworkBehaviour
    {
        public override void OnNetworkSpawn()
        {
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
