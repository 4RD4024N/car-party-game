using System;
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
    /// <para>
    /// On clients the locally simulated car drives through prop proxies instead of hitting them like walls, and tells
    /// the host when it touches one (<see cref="Players.NetworkPlayer"/>'s prop pushes), showing the touch on the proxy
    /// at once (<see cref="PropNetworkTransform"/>). On the host a light prop (the ball, crates, cones) meets the
    /// host's copy of a client's car physically: that copy is led to about where the car really is now
    /// (<see cref="CarNetworkTransform"/>), so the ball bounces off it without waiting a round trip for the report,
    /// and the report of the same touch is dropped. A heavy prop (a parked car) leaves the copies alone and takes the
    /// reported knock, from the client's own view of the hit: the copy hits like a wall, as heavy as nothing.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(NetworkTransform))]
    public class NetworkProp : NetworkBehaviour
    {
        public const int LocalCarLayer = 8;
        public const int PropLayer = 9;
        /// <summary>kg: up to this a prop meets the host's copies of client cars physically (see the class notes).</summary>
        public const float HostContactMaxMass = 200f;

        const float MinGhostTime = 0.15f;
        const float MaxGhostTime = 2f;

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
        PropNetworkTransform lead;
        Vector3 lastPosition;
        Vector3 proxyVelocity;

        // Host: when each client's car last touched this prop here, and the cars passing through it for now (a touch
        // the client reported first: the host's own contact with that copy would count it again).
        readonly Dictionary<Players.NetworkPlayer, float> lastHostContact = new();
        readonly Dictionary<Players.NetworkPlayer, float> ghosts = new();
        static readonly List<Players.NetworkPlayer> released = new();

        public Rigidbody Body => body;
        public IReadOnlyList<Collider> Colliders => colliders;

        // Host: when each car (by its owner) last had a hit on this prop played for everyone.
        readonly Dictionary<ulong, float> lastImpact = new();
        /// <summary>Seconds within which a second hit of the same car on this prop is the same hit.</summary>
        public const float ImpactRepeat = 0.2f;

        /// <summary>
        /// Host: notes a hit of <paramref name="carOwner"/>'s car on this prop. False when that car had one here less
        /// than <see cref="ImpactRepeat"/> s ago (the same touch, reported twice: play it once).
        /// </summary>
        public bool NoteImpact(ulong carOwner)
        {
            float now = Time.time;
            if (lastImpact.TryGetValue(carOwner, out float at) && now - at < ImpactRepeat) return false;
            if (lastImpact.Count > 32) lastImpact.Clear();
            lastImpact[carOwner] = now;
            return true;
        }

        /// <summary>True when the host's copies of client cars touch this prop physically (a light prop).</summary>
        public bool HostContacts => body && body.mass <= HostContactMaxMass && !GetComponent<CarController>();

        /// <summary>World velocity: the body's on the host, estimated from the replicated movement on a proxy.</summary>
        public Vector3 Velocity => IsServer || !IsSpawned ? body.linearVelocity : proxyVelocity;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            lead = GetComponent<PropNetworkTransform>();
            Fx.SurfaceLibrary.AttachToObject(gameObject); // pushed about: its surfaces go with it
            // A light prop (a 4 kg cone) checked only once a step: a car at 40 m/s moves most of a metre in a step and
            // sinks right into it before the solver sees them; the cone is then dug out of the hull a little at a time,
            // the two shudder and the cone pops out somewhere else. Swept, it meets the bumper's face and flies off it.
            if (HostContacts && !body.isKinematic) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        public override void OnNetworkSpawn()
        {
            // Scenes built before props had their own sounds get them here.
            if (!GetComponent<Impact.PropImpact>() && !GetComponent<CarController>()) gameObject.AddComponent<Impact.PropImpact>();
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
                // A kinematic proxy can be swept only speculatively (Unity complains of anything else).
                if (!IsServer && body.collisionDetectionMode != CollisionDetectionMode.Discrete)
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.isKinematic = !IsServer;
                if (!IsServer) body.interpolation = RigidbodyInterpolation.None;
            }

            if (IsServer)
                foreach (var p in Players.NetworkPlayer.All) IgnoreRemoteCar(p);
        }

        public override void OnNetworkDespawn() => all.Remove(this);

        void FixedUpdate()
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                if (ghosts.Count > 0) ReleaseGhosts();
                return;
            }
            Vector3 position = body.position;
            Vector3 step = (position - lastPosition) / Time.fixedDeltaTime;
            lastPosition = position;
            // A jump is a reset (the ball back on the spot), not a speed.
            proxyVelocity = step.sqrMagnitude > 80f * 80f ? Vector3.zero : Vector3.Lerp(proxyVelocity, step, 0.5f);
        }

        /// <summary>
        /// Host: a heavy prop never touches the copy of a client's car (its owner reports its hits instead); a light
        /// one does (see the class notes).
        /// </summary>
        public void IgnoreRemoteCar(Players.NetworkPlayer player)
        {
            if (!IsServer || !player || !player.IsSpawned || player.IsOwner || HostContacts) return;
            SetCollisionWith(player, false);
        }

        void SetCollisionWith(Players.NetworkPlayer player, bool collide)
        {
            foreach (var carCollider in player.GetComponentsInChildren<Collider>(true))
            foreach (var propCollider in colliders)
                if (carCollider && propCollider) Physics.IgnoreCollision(carCollider, propCollider, !collide);
        }

        void OnCollisionEnter(Collision collision) => NoteHostContact(collision);
        void OnCollisionStay(Collision collision) => NoteHostContact(collision);

        void NoteHostContact(Collision collision)
        {
            if (!IsServer || !collision.rigidbody) return;
            var player = collision.rigidbody.GetComponent<Players.NetworkPlayer>();
            if (player && !player.IsOwner) lastHostContact[player] = Time.time;
        }

        /// <summary>
        /// Host: <paramref name="by"/>'s car hit this prop (from its client's view): the knock a car of that mass
        /// gives. A light prop the host already saw that car touch took the knock physically, and the report is
        /// dropped; one it did not is knocked, and passes through that car's copy until they are apart (or the copy
        /// would knock it a second time).
        /// </summary>
        public void ApplyPush(Players.NetworkPlayer by, Vector3 normal, Vector3 point, Vector3 carVelocity, float carMass, float closingSpeed)
        {
            if (!IsServer || body.isKinematic) return;
            if (by && HostContacts)
            {
                if (lastHostContact.TryGetValue(by, out float touched) && Time.time - touched < ReportWindow(by)) return;
                SetCollisionWith(by, false);
                ghosts[by] = Time.time;
            }

            Vector3 change = PushChange(normal, carVelocity, carMass, closingSpeed, body.linearVelocity);
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity + change, 60f);
            if (float.IsFinite(point.x) && float.IsFinite(point.y) && float.IsFinite(point.z))
                body.AddTorque(Vector3.Cross(point - body.worldCenterOfMass, change) * 0.05f, ForceMode.VelocityChange);
            body.WakeUp();
        }

        /// <summary>
        /// Client: this machine's car touched the prop and told the host (<see cref="ApplyPush"/>). The proxy takes the
        /// same knock at once, until the host's answer shows (<paramref name="lag"/>: the trip there).
        /// </summary>
        public void PredictPush(Vector3 normal, Vector3 carVelocity, float carMass, float closingSpeed, float lag)
        {
            if (IsServer || !lead) return;
            lead.Predict(PushChange(normal, carVelocity, carMass, closingSpeed, Velocity), HostContacts ? 0f : lag);
        }

        // How long after the host's own contact a client's report of it may arrive: its trip here, with a margin.
        float ReportWindow(Players.NetworkPlayer by)
        {
            float rtt = 0.1f;
            var transport = NetworkManager ? NetworkManager.NetworkConfig?.NetworkTransport : null;
            if (transport != null)
                try { rtt = transport.GetCurrentRtt(by.OwnerClientId) / 1000f; }
                catch (Exception) { }
            return Mathf.Clamp(rtt + 0.2f, 0.25f, 0.8f);
        }

        /// <summary>The velocity change a car of <paramref name="carMass"/> gives this prop across a touch.</summary>
        Vector3 PushChange(Vector3 normal, Vector3 carVelocity, float carMass, float closingSpeed, Vector3 propVelocity)
        {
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
            Vector3 along = carVelocity - Vector3.Dot(carVelocity, normal) * normal - (propVelocity - Vector3.Dot(propVelocity, normal) * normal);
            change += along * (0.15f * share);
            // Struck low by a bumper: a little lift, as the real contact would give.
            change += Vector3.up * (0.12f * closingSpeed * share);
            return change;
        }

        // A car passing through after a reported touch collides with the prop again once the two are apart (never
        // while they overlap: the solver would fling the prop out of the car), or after MaxGhostTime.
        void ReleaseGhosts()
        {
            float now = Time.time;
            released.Clear();
            foreach (var pair in ghosts)
            {
                float since = now - pair.Value;
                if (pair.Key && (since < MinGhostTime || (since < MaxGhostTime && Overlaps(pair.Key)))) continue;
                released.Add(pair.Key);
            }
            foreach (var player in released)
            {
                if (player && player.IsSpawned) SetCollisionWith(player, true);
                ghosts.Remove(player);
            }
        }

        bool Overlaps(Players.NetworkPlayer player)
        {
            foreach (var carCollider in player.GetComponentsInChildren<Collider>())
            {
                if (!carCollider.enabled) continue;
                Bounds bounds = carCollider.bounds;
                bounds.Expand(0.3f);
                foreach (var propCollider in colliders)
                    if (propCollider && propCollider.enabled && bounds.Intersects(propCollider.bounds)) return true;
            }
            return false;
        }
    }
}
