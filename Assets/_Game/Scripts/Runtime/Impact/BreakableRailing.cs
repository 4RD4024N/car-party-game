using System;
using CarParty.Cars;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Impact
{
    // breaks via RailingSweep, not collision events: those come late at speed and never fire for remote kinematic cars
    /// <summary>A railing stretch: solid to a scraping car, torn loose into a light prop by a hard hit; whoever built the map puts it back for the next round (<see cref="Restore"/>).</summary>
    [DisallowMultipleComponent]
    public class BreakableRailing : MonoBehaviour
    {
        [Tooltip("Speed into the railing that tears it loose (m/s, across it).")]
        [SerializeField] float breakSpeed = 4f;
        [Tooltip("Or any speed at all this fast, at any angle (m/s).")]
        [SerializeField] float breakAnySpeed = 11f;
        [SerializeField] float mass = 40f;

        Vector3 homePosition;
        Quaternion homeRotation;
        bool broken;

        public bool Broken => broken;

        /// <summary>It has just been torn loose.</summary>
        public event Action<BreakableRailing> TornLoose;

        void Awake()
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
        }

        // a backstop for a car this machine simulates, should the sweep miss it
        void OnCollisionEnter(Collision collision) => Touched(collision, collision.relativeVelocity);

        void OnCollisionStay(Collision collision)
        {
            var car = collision.rigidbody ? collision.rigidbody.GetComponentInParent<CarController>() : null;
            if (car) Touched(collision, car.Velocity);
        }

        void Touched(Collision collision, Vector3 velocity)
        {
            if (broken || !collision.rigidbody) return;
            var car = collision.rigidbody.GetComponentInParent<CarController>();
            if (car) TryBreak(car, velocity);
        }

        /// <summary>Tears it loose if <paramref name="velocity"/> is hard enough into it.</summary>
        public bool TryBreak(CarController car, Vector3 velocity)
        {
            if (broken) return false;
            // the railing runs along its forward; its across is its right
            float into = Mathf.Abs(Vector3.Dot(velocity, transform.right));
            if (into < breakSpeed && velocity.magnitude < breakAnySpeed) return false;
            Break(car.Velocity);
            return true;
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
            TornLoose?.Invoke(this);
        }

        /// <summary>Whole again, and from now on here (a stretch used again further along).</summary>
        public void Stand(Vector3 localPosition, Quaternion localRotation)
        {
            Restore();
            homePosition = localPosition;
            homeRotation = localRotation;
            transform.SetLocalPositionAndRotation(localPosition, localRotation);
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
