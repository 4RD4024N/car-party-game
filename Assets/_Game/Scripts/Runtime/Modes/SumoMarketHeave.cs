using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A moored sumo-market barge heaving on the canal swell, timed by the server clock like <see cref="Rotator"/>. Deck colliders have no Rigidbody on purpose: bots and hazards only treat static ground as floor.</summary>
    [DisallowMultipleComponent]
    public class SumoMarketHeave : MonoBehaviour
    {
        [SerializeField] float amplitude = 0.2f;
        [SerializeField] float period = 6.5f;
        [Tooltip("Where in its swing the barge starts, in turns (0..1).")]
        [SerializeField] float phase;

        Vector3 rest;
        bool ready;

        public void Configure(float amplitude, float period, float phase)
        {
            this.amplitude = amplitude;
            this.period = period;
            this.phase = phase;
        }

        public Vector3 RestPosition => ready ? rest : transform.position;

        public float OffsetAt(double time)
        {
            if (period <= 0f) return 0f;
            double turns = time / period + phase;
            return amplitude * Mathf.Sin((float)(turns - System.Math.Floor(turns)) * Mathf.PI * 2f);
        }

        /// <summary>Shared clock for the market's moving parts: server time in a session, local otherwise.</summary>
        public static double Clock(bool physicsStep)
        {
            var network = NetworkManager.Singleton;
            if (network && network.IsListening) return physicsStep ? network.ServerTime.FixedTime : network.ServerTime.Time;
            return physicsStep ? Time.fixedTimeAsDouble : Time.timeAsDouble;
        }

        void Awake()
        {
            rest = transform.position;
            ready = true;
            Fx.SurfaceLibrary.AttachToObject(gameObject);
        }

        void FixedUpdate()
        {
            transform.position = rest + Vector3.up * OffsetAt(Clock(true));
            WakeRiders();
        }

        // a deck moved without a Rigidbody doesn't wake sleepers (crates would hang in air), so keep loose bodies awake
        const float RiderReach = 12.5f;
        static readonly Collider[] Riders = new Collider[32];

        void WakeRiders()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, RiderReach, Riders, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var body = Riders[i].attachedRigidbody;
                if (body && !body.isKinematic && body.IsSleeping()) body.WakeUp();
                Riders[i] = null;
            }
        }

        void Update() => transform.position = rest + Vector3.up * OffsetAt(Clock(false));
    }
}
