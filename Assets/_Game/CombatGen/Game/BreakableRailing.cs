using CarParty.Cars;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// One stretch of railing: a solid barrier to a car that scrapes along it, torn loose by one that hits it hard. Torn
    /// loose it is a light prop (cars knock it about instead of meeting it) and flies off with the car's push; the round's
    /// countdown puts it back (<see cref="CombatRoundReset"/>). Each machine breaks it for the cars it simulates.
    /// </summary>
    [DisallowMultipleComponent]
    public class BreakableRailing : MonoBehaviour
    {
        [Tooltip("Speed into the railing that tears it loose (m/s, across it).")]
        [SerializeField] float breakSpeed = 7f;
        [Tooltip("Or any speed at all this fast, at any angle (m/s).")]
        [SerializeField] float breakAnySpeed = 18f;
        [SerializeField] float mass = 40f;

        Vector3 homePosition;
        Quaternion homeRotation;
        bool broken;

        public bool Broken => broken;

        void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (broken || !collision.rigidbody) return;
            var car = collision.rigidbody.GetComponentInParent<CarController>();
            if (!car) return;
            Vector3 relative = collision.relativeVelocity;
            // the railing runs along its forward; its across is its right
            float into = Mathf.Abs(Vector3.Dot(relative, transform.right));
            if (into < breakSpeed && relative.magnitude < breakAnySpeed) return;
            Break(car.Velocity);
        }

        public void Break(Vector3 push)
        {
            if (broken) return;
            broken = true;
            var body = gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.linearVelocity = push * 0.6f + Vector3.up * 2.5f;
            body.angularVelocity = new Vector3(Random.Range(-3f, 3f), Random.Range(-2f, 2f), Random.Range(-3f, 3f));
            gameObject.AddComponent<LightProp>();
        }

        public void Restore()
        {
            if (!broken) return;
            if (TryGetComponent(out LightProp prop)) DestroyImmediate(prop);
            if (TryGetComponent(out Rigidbody body)) DestroyImmediate(body);
            transform.SetLocalPositionAndRotation(homePosition, homeRotation);
            broken = false;
        }
    }
}
