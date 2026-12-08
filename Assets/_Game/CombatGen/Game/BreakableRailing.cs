using CarParty.Cars;
using CarParty.Impact;
using UnityEngine;

namespace CarParty.CombatGen.Game
{
    /// <summary>
    /// One stretch of railing: a solid barrier to a car that scrapes along it, torn loose by one that hits it hard. Torn
    /// loose it is a light prop (cars knock it about instead of meeting it) and flies off with the car's push; the round's
    /// countdown puts it back (<see cref="CombatRoundReset"/>).
    /// <para>
    /// Whether a car tears it loose is not left to collision events: they come a step late at speed (the car has already
    /// bounced off), miss a car that grazes it then turns in, and never come at all for another player's car, a kinematic
    /// stand-in that passes through static colliders. Instead <see cref="RailingSweep"/> sweeps every car's body along its
    /// travel each physics step, as the light props do, and breaks what it is about to hit, on every machine alike.
    /// </para>
    /// </summary>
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
