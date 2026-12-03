using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Impact
{
    /// <summary>
    /// A light loose thing a car knocks flying (a track's cones and tyres): it never meets a car in the physics at all.
    /// Met by the solver, a 3 kg cone against an 800 kg car at 40 m/s is sunk deep in the hull before the step sees it,
    /// is dug out a little at a time, shudders and pops out anywhere, and the car drives on through the cones behind.
    /// Here every car (simulated or a proxy) sweeps its body over the props each physics step and knocks the ones it
    /// meets the way a car that heavy would: away from the face that struck them, a little along with the car, and up.
    /// The car keeps its speed, less the little a cone takes. The prop still meets the ground, the walls and the
    /// other props as any body does. The car's machine plays the hit (its sound, its sparks) as any other.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public class LightProp : MonoBehaviour
    {
        /// <summary>Seconds before the same car knocks the same prop again (it is still leaving the car).</summary>
        const float Repeat = 0.25f;
        /// <summary>Closing speed (m/s) below which a car only nudges a prop: no knock, the prop is just pushed aside.</summary>
        const float MinClosing = 0.3f;
        const float MaxKnock = 45f;      // m/s a prop may be sent off at
        const float Lift = 0.28f;        // upward share of the closing speed: struck low by a bumper, it flies
        const float Carry = 0.25f;       // share of the car's speed along the face that drags the prop with it
        const float Spin = 0.9f;         // tumble from where it was struck (rad/s per m/s per metre)
        const float BodyMargin = 0.05f;  // m round the body box the sweep reaches

        static readonly List<LightProp> all = new();
        static readonly Collider[] Hits = new Collider[32];
        static readonly HashSet<LightProp> seen = new();

        Rigidbody body;
        Collider[] colliders;
        CarController lastBy;
        float lastAt = float.NegativeInfinity;

        public Rigidbody Body => body;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
        }

        void OnEnable()
        {
            all.Add(this);
            foreach (var car in CarController.All) IgnoreCar(car, true);
        }

        void OnDisable()
        {
            all.Remove(this);
            foreach (var car in CarController.All) IgnoreCar(car, false);
        }

        void IgnoreCar(CarController car, bool ignore)
        {
            if (!car) return;
            var carColliders = car.AllColliders;
            if (carColliders == null) return;
            foreach (var mine in colliders)
            foreach (var theirs in carColliders)
                if (mine && theirs) Physics.IgnoreCollision(mine, theirs, ignore);
        }

        /// <summary>A car's colliders changed (it woke, a new shape, new bump stops): every light prop leaves them alone.</summary>
        public static void IgnoreAll(CarController car)
        {
            foreach (var prop in all) prop.IgnoreCar(car, true);
        }

        /// <summary>
        /// Every physics step, for every car in the world: the props its body sweeps over this step are knocked. The
        /// sweep covers the way the car went in the step, so a fast car misses nothing between two steps.
        /// </summary>
        public static void Sweep(CarController car, float dt)
        {
            if (all.Count == 0 || !car || !car.IsInWorld) return;
            Vector3 velocity = car.Velocity;
            if (!float.IsFinite(velocity.x + velocity.y + velocity.z)) return;

            var (center, half, rotation) = car.BodyBox(BodyMargin);
            // Stretched back over the way it came this step (in its own frame), so nothing slips between two steps.
            Vector3 travel = Quaternion.Inverse(rotation) * (velocity * dt);
            Vector3 stretch = new(Mathf.Abs(travel.x), Mathf.Abs(travel.y), Mathf.Abs(travel.z));
            center -= rotation * (travel * 0.5f);
            half += stretch * 0.5f;

            int count = Physics.OverlapBoxNonAlloc(center, half, Hits, rotation, ~0, QueryTriggerInteraction.Ignore);
            if (count == 0) return;
            seen.Clear();
            float now = Time.time;
            for (int i = 0; i < count; i++)
            {
                var hit = Hits[i];
                var rigidbody = hit ? hit.attachedRigidbody : null;
                if (!rigidbody || !rigidbody.TryGetComponent(out LightProp prop) || !prop.enabled || !seen.Add(prop)) continue;
                if (prop.lastBy == car && now - prop.lastAt < Repeat) continue;
                prop.KnockedBy(car, hit, velocity, now);
            }
        }

        void KnockedBy(CarController car, Collider hit, Vector3 carVelocity, float now)
        {
            if (body.isKinematic) return;
            Vector3 propCenter = hit.bounds.center;
            Vector3 point = car.ClosestBodyPoint(propCenter);
            // Away from the face that struck it; inside the body already (the sweep's stretch), away from its middle.
            Vector3 normal = propCenter - point;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-4f)
            {
                normal = propCenter - car.Body.worldCenterOfMass;
                normal.y = 0f;
            }
            if (normal.sqrMagnitude < 1e-4f) normal = carVelocity;
            normal.y = 0f;
            if (normal.sqrMagnitude < 1e-4f) return;
            normal.Normalize();

            Vector3 relative = carVelocity - body.linearVelocity;
            float closing = Vector3.Dot(relative, normal);
            if (!float.IsFinite(closing) || closing < MinClosing) return;
            lastBy = car;
            lastAt = now;

            float carMass = Mathf.Max(1f, car.Body ? car.Body.mass : 1200f);
            float share = carMass / (carMass + Mathf.Max(0.01f, body.mass));
            float bounce = 0.3f;
            foreach (var c in colliders)
                if (c && c.sharedMaterial) bounce = Mathf.Max(bounce, c.sharedMaterial.bounciness);

            Vector3 along = relative - normal * closing;
            along.y = 0f;
            Vector3 change = normal * ((1f + bounce) * closing * share)
                             + along * (Carry * share)
                             + Vector3.up * (Lift * closing * share);
            change = Vector3.ClampMagnitude(change, MaxKnock);
            body.WakeUp();
            body.linearVelocity += change;
            Vector3 lever = point - body.worldCenterOfMass;
            body.angularVelocity += Vector3.ClampMagnitude(Vector3.Cross(lever, change) * Spin
                                                           + Random.insideUnitSphere * (0.15f * closing), body.maxAngularVelocity);

            // The car's machine: the car gives up the cone's momentum (hardly anything), and plays the hit.
            if (!car.Simulate || !car.Body || car.Body.isKinematic) return;
            float taken = (1f + bounce) * closing * (1f - share);
            car.Body.AddForce(-normal * taken, ForceMode.VelocityChange);
            car.RaiseImpact(new ImpactEvent
            {
                point = point,
                normal = -normal,
                speed = closing,
                slide = ImpactEvent.SlideOf(relative, normal),
                equivalent = ImpactEvent.EquivalentSpeed(closing, carMass, body.mass),
                surface = ImpactSurfaces.Of(hit),
                other = ImpactOther.Prop,
                zone = ImpactEvent.ZoneOf(car, point, -normal),
            });
        }
    }
}
