using CarParty.Cars;
using CarParty.Networking;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// A loose prop's own sounds (docs/IMPACT_PLAN.md sections 1.3 row 9 and 5): a crate toppling onto the ground, a
    /// cone tumbling, a ball landing - its material's knock, pitched by its mass. Hits on cars are not its business (the
    /// car's hit already says them). Where the prop is simulated (the host, offline) from its real contacts; on a client,
    /// whose copy only follows the host, from a sudden break in its motion - no network message either way. A prop is
    /// heard at most every 0.25 s, and the whole scene at most 6 prop sounds a second.
    /// </summary>
    [DisallowMultipleComponent]
    public class PropImpact : MonoBehaviour
    {
        /// <summary>Closing speed (m/s) of a contact, or the speed lost or turned in a blink, that makes a sound.</summary>
        public const float MinSpeed = 2f;
        public const float Cooldown = 0.25f;
        public const int MaxPerSecond = 6;

        Rigidbody body;
        NetworkProp networkProp;
        Collider ownCollider;
        float quietUntil;
        Vector3 lastVelocity;
        bool hasLast;

        static float windowStart;
        static int windowCount;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            networkProp = GetComponent<NetworkProp>();
            ownCollider = GetComponentInChildren<Collider>();
        }

        // A proxy (a client's copy, kinematic) feels no contacts: its motion has to tell.
        bool Simulated => body && !body.isKinematic;

        void OnCollisionEnter(Collision collision)
        {
            if (!Simulated) return;
            // A car's hit sounds as the car's (its ImpactEvent); a while after one, the prop's own landing still may.
            if (collision.rigidbody && collision.rigidbody.GetComponent<CarController>())
            {
                quietUntil = Time.time + 0.15f;
                return;
            }
            float speed = collision.relativeVelocity.magnitude;
            if (!float.IsFinite(speed) || speed < MinSpeed) return;
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Play(point, speed);
        }

        void FixedUpdate()
        {
            if (Simulated || !networkProp)
            {
                hasLast = false;
                return;
            }
            Vector3 v = networkProp.Velocity;
            if (!hasLast)
            {
                lastVelocity = v;
                hasLast = true;
                return;
            }
            // A sudden change: what it lost or turned straight away is the speed of the contact.
            Vector3 change = v - lastVelocity;
            lastVelocity = v;
            float broke = change.magnitude;
            if (broke < MinSpeed || v.sqrMagnitude > 80f * 80f) return;
            // Pushed by a car right beside it: that is the car's hit, heard already.
            if (CarNear(transform.position, 3f)) return;
            Play(transform.position, broke);
        }

        static bool CarNear(Vector3 position, float distance)
        {
            foreach (var player in Players.NetworkPlayer.All)
                if (player && player.Car && (player.Car.transform.position - position).sqrMagnitude < distance * distance) return true;
            return false;
        }

        void Play(Vector3 point, float speed)
        {
            float now = Time.time;
            if (now < quietUntil) return;
            if (now - windowStart >= 1f)
            {
                windowStart = now;
                windowCount = 0;
            }
            if (windowCount >= MaxPerSecond) return;
            windowCount++;
            quietUntil = now + Cooldown;
            float mass = body ? body.mass : 25f;
            // As a hit of this prop against the ground: its speed, an energy by its own mass against the world.
            var e = new ImpactEvent
            {
                point = point,
                normal = Vector3.up,
                speed = Mathf.Min(speed, 30f),
                // Below a body hit of the car: only the material layers sound (ImpactAudio), never the car's body.
                equivalent = Mathf.Min(speed * Mathf.Sqrt(mass / (mass + 800f)), ImpactEvent.HitFrom - 0.01f),
                surface = ImpactSurfaces.Of(ownCollider),
                other = ImpactOther.Prop,
            };
            ImpactAudio.Play(e);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            windowStart = 0f;
            windowCount = 0;
        }
    }
}
