using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A moored barge of the sumo's floating market (Map_Sumo_06_market): it rises and falls on the canal's swell,
    /// <see cref="amplitude"/> up and down over <see cref="period"/> seconds, each barge out of step with the next
    /// (<see cref="phase"/>, in turns). Its height comes from the server's clock, so every machine shows it the same
    /// without syncing, as the sumo sweeper does (<see cref="Rotator"/>).
    /// <para>
    /// The deck's colliders have no Rigidbody on purpose: the bots and the hazards take only fixed ground (no
    /// Rigidbody) for floor, and a swell of 0.2 m over 6.5 s carries the cars resting on it well enough.
    /// </para>
    /// </summary>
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

        /// <summary>Where it rests (the swell's middle), in the world.</summary>
        public Vector3 RestPosition => ready ? rest : transform.position;

        /// <summary>How far above its rest the barge rides at <paramref name="time"/> (the server's seconds).</summary>
        public float OffsetAt(double time)
        {
            if (period <= 0f) return 0f;
            double turns = time / period + phase;
            return amplitude * Mathf.Sin((float)(turns - System.Math.Floor(turns)) * Mathf.PI * 2f);
        }

        /// <summary>
        /// The clock the market's moving parts share: the server's in a session (its physics step's time in
        /// FixedUpdate), this machine's own otherwise.
        /// </summary>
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
            Fx.SurfaceLibrary.AttachToObject(gameObject); // its planks ride with it
        }

        void FixedUpdate()
        {
            transform.position = rest + Vector3.up * OffsetAt(Clock(true));
            WakeRiders();
        }

        // A deck moved without a Rigidbody does not wake what sleeps on it: a fruit crate left lying would hang in the
        // air as the deck sinks, or sink into it as it rises. Everything loose on the deck is kept awake.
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
