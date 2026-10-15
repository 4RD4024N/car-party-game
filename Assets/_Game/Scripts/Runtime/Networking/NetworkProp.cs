using System.Collections.Generic;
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
    /// On clients the locally simulated car drives through prop proxies instead of hitting them like walls, and tells
    /// the host when it touches one (<see cref="Players.NetworkPlayer"/>'s prop pushes): the host gives the real prop
    /// the knock from the client's own view of the hit. The host's copy of a client's car does not touch props at all,
    /// so a hit is never counted twice nor taken from a car position a few frames old.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(NetworkTransform))]
    public class NetworkProp : NetworkBehaviour
    {
        public const int LocalCarLayer = 8;
        public const int PropLayer = 9;

        static readonly List<NetworkProp> all = new();
        /// <summary>Spawned props on this machine.</summary>
        public static IReadOnlyList<NetworkProp> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void SetupLayers()
        {
            Physics.IgnoreLayerCollision(LocalCarLayer, PropLayer, true);
            all.Clear();
        }

        Rigidbody body;
        Collider[] colliders;
        Vector3 lastPosition;
        Vector3 proxyVelocity;

        public Rigidbody Body => body;
        public IReadOnlyList<Collider> Colliders => colliders;

        /// <summary>World velocity: the body's on the host, estimated from the replicated movement on a proxy.</summary>
        public Vector3 Velocity => IsServer || !IsSpawned ? body.linearVelocity : proxyVelocity;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
                foreach (var c in colliders) c.gameObject.layer = PropLayer;
            all.Add(this);
            lastPosition = body.position;

            if (TryGetComponent(out CarController car))
            {
                car.Simulate = IsServer;
            }
            else
            {
                body.isKinematic = !IsServer;
                if (!IsServer) body.interpolation = RigidbodyInterpolation.None;
            }

            if (IsServer)
                foreach (var p in Players.NetworkPlayer.All) IgnoreRemoteCar(p);
        }

        public override void OnNetworkDespawn() => all.Remove(this);

        void FixedUpdate()
        {
            if (IsServer || !IsSpawned) return;
            Vector3 position = body.position;
            Vector3 step = (position - lastPosition) / Time.fixedDeltaTime;
            lastPosition = position;
            // A jump is a reset (the ball back on the spot), not a speed.
            proxyVelocity = step.sqrMagnitude > 80f * 80f ? Vector3.zero : Vector3.Lerp(proxyVelocity, step, 0.5f);
        }

        /// <summary>Host: the copy of a client's car never touches the props (its owner reports its hits instead).</summary>
        public void IgnoreRemoteCar(Players.NetworkPlayer player)
        {
            if (!IsServer || !player || !player.IsSpawned || player.IsOwner) return;
            foreach (var carCollider in player.GetComponentsInChildren<Collider>(true))
            foreach (var propCollider in colliders)
                if (carCollider && propCollider) Physics.IgnoreCollision(carCollider, propCollider, true);
        }

        /// <summary>Host: a client's car hit this prop (from its view): the knock a car of that mass gives.</summary>
        public void ApplyPush(Vector3 normal, Vector3 point, Vector3 carVelocity, float carMass, float closingSpeed)
        {
            if (!IsServer || body.isKinematic) return;
            normal = normal.normalized;
            closingSpeed = Mathf.Clamp(closingSpeed, 0f, 60f);
            carMass = Mathf.Clamp(carMass, 300f, 5000f);
            float bounce = 0.4f;
            foreach (var c in colliders)
                if (c && c.sharedMaterial) bounce = Mathf.Max(bounce, c.sharedMaterial.bounciness);

            // A car is much heavier than a ball: the ball leaves at up to (1 + bounce) times the closing speed.
            float share = carMass / (carMass + body.mass);
            Vector3 change = normal * ((1f + bounce) * closingSpeed * share);
            // A little of the car's sideways motion carries over (a glancing touch steers the ball).
            Vector3 along = carVelocity - Vector3.Dot(carVelocity, normal) * normal - (body.linearVelocity - Vector3.Dot(body.linearVelocity, normal) * normal);
            change += along * (0.15f * share);
            // Struck low by a bumper: a little lift, as the real contact would give.
            change += Vector3.up * (0.12f * closingSpeed * share);
            Vector3 velocity = Vector3.ClampMagnitude(body.linearVelocity + change, 60f);
            body.linearVelocity = velocity;
            if (float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z))
                body.AddTorque(Vector3.Cross(point - body.worldCenterOfMass, change) * 0.05f, ForceMode.VelocityChange);
            body.WakeUp();
        }
    }
}
