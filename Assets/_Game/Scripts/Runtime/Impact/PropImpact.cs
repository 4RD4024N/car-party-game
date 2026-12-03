using CarParty.Cars;
using CarParty.Networking;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// A loose prop's own sounds: its material's knock, pitched by mass. Simulated props use real contacts; client
    /// copies infer hits from sudden motion breaks. Rate-limited per prop and per scene.
    /// </summary>
    [DisallowMultipleComponent]
    public class PropImpact : MonoBehaviour
    {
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

        bool Simulated => body && !body.isKinematic;

        void OnCollisionEnter(Collision collision)
        {
            if (!Simulated) return;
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
            Vector3 change = v - lastVelocity;
            lastVelocity = v;
            float broke = change.magnitude;
            if (broke < MinSpeed || v.sqrMagnitude > 80f * 80f) return;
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
            var e = new ImpactEvent
            {
                point = point,
                normal = Vector3.up,
                speed = Mathf.Min(speed, 30f),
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
