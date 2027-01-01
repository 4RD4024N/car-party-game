using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The races' answer to a car thrown off the ground (ramp, crest, bank, blast): it flies lower, comes round toward what it will land
    /// on, and once over rolls back onto its wheels by itself with what speed it has left. Stepped where the car is simulated.
    /// </summary>
    public sealed class AirSteady
    {
        const float Ease = 0.15f;           // s off the ground before it all works: a hop over a kerb stays as it is
        const float ExtraGravity = 0.4f;    // share of gravity on top
        const float RiseFree = 6f, RiseHeld = 5f; // m/s up a flight may keep; 1/s what is over it goes (a bank met at speed throws a car house-high)
        const float TippingUp = 0.94f;      // up·world-up: 20 degrees over on one side's wheels
        const float Stiffness = 14f, Damping = 5.5f, MostTurn = 16f; // 1/s², 1/s, rad/s²
        const float WildFrom = 3f, WildFull = 6f, WildShare = 0.3f;  // rad/s: a car really tumbling is steadied less, so a hard crash still rolls it
        const float LandingLook = 40f, LandingLevel = 0.7f;

        const float OverUp = 0.5f;          // up·world-up: 60 degrees over
        const float OverFor = 0.6f;         // s lying over before it rolls back
        const float OverSpeed = 35f;        // m/s: faster it slides on first
        const float LyingHeight = 1.3f;     // m from the centre of mass to what it lies on
        const float RightingHop = 3.4f;     // m/s up, room to turn
        const float RightingTurn = 6.5f;    // rad/s at most
        const float RightingTime = 0.9f, RightingDone = 0.94f;

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        float air, over, righting;
        bool floating;

        /// <summary>It is rolling back onto its wheels now.</summary>
        public bool Righting => righting > 0f;

        public void Reset()
        {
            air = over = righting = 0f;
            floating = false;
        }

        /// <summary>A jump meant as one (the jump power-up): this flight goes as high and long as ever.</summary>
        public void Float() => floating = true;

        /// <summary>A weapon's push on a car this heavy, against the usual one.</summary>
        public static float MassShare(float mass) => Mathf.Clamp(Mathf.Sqrt(1200f / Mathf.Max(1f, mass)), 0.8f, 1.15f);

        /// <param name="keys">0..1: how much the driver turns the car in the air himself.</param>
        /// <param name="gravity">The round's gravity share; the extra only comes on top of a full one.</param>
        public void Step(Rigidbody body, int grounded, float keys, float gravity, int groundMask, float dt)
        {
            Vector3 up = body.rotation * Vector3.up;
            float upness = up.y;
            if (grounded > 0 && upness > OverUp)
            {
                // its wheels are down: floating lasts until it has truly left the ground and come back
                if (air > Ease) floating = false;
                air = over = righting = 0f;
                // one side up a ramp's edge or a bank: held from going over, all wheels down it drives as ever
                if (grounded <= 2 && upness < TippingUp) Steady(body, up, Vector3.up, 1f - 0.7f * Mathf.Clamp01(keys));
                return;
            }
            bool below = Below(body, groundMask, out RaycastHit ground);
            bool lying = below && ground.distance < LyingHeight && !ground.collider.attachedRigidbody;

            if (righting > 0f)
            {
                righting -= dt;
                if (upness > RightingDone) righting = 0f;
                else Turn(body, up, Vector3.up);
                return;
            }
            over = lying && upness < OverUp && body.linearVelocity.sqrMagnitude < OverSpeed * OverSpeed ? over + dt : 0f;
            if (over >= OverFor)
            {
                over = 0f;
                righting = RightingTime;
                Vector3 velocity = body.linearVelocity;
                velocity.y = Mathf.Max(velocity.y, RightingHop);
                body.linearVelocity = velocity;
                return;
            }

            if (grounded > 0 || lying && upness < OverUp)
            {
                air = 0f;
                return;
            }
            air += dt;
            float eased = Mathf.Clamp01(air / Ease);
            if (!floating && gravity >= 1f)
            {
                float rising = Mathf.Max(0f, body.linearVelocity.y - RiseFree);
                body.AddForce(Physics.gravity * (ExtraGravity * eased) + Vector3.down * (rising * RiseHeld), ForceMode.Acceleration);
            }

            Vector3 target = below && ground.normal.y > LandingLevel ? ground.normal : Vector3.up;
            Steady(body, up, target, eased * (1f - 0.7f * Mathf.Clamp01(keys)));
        }

        static void Steady(Rigidbody body, Vector3 up, Vector3 target, float share)
        {
            Vector3 spin = body.angularVelocity;
            spin -= up * Vector3.Dot(spin, up);
            Vector3 turn = Axis(body, up, target, out float angle) * (Mathf.Min(angle, 1.2f) * Stiffness) - spin * Damping;
            share *= Mathf.Lerp(1f, WildShare, Mathf.InverseLerp(WildFrom, WildFull, spin.magnitude));
            body.AddTorque(Vector3.ClampMagnitude(turn, MostTurn) * share, ForceMode.Acceleration);
        }

        static void Turn(Rigidbody body, Vector3 up, Vector3 target)
        {
            Vector3 axis = Axis(body, up, target, out float angle);
            Vector3 spin = body.angularVelocity;
            spin -= up * Vector3.Dot(spin, up);
            body.AddTorque((axis * Mathf.Min(RightingTurn, angle * 6f) - spin) * 14f, ForceMode.Acceleration);
        }

        // the shortest way round; right on its roof it goes over its side, not its nose
        static Vector3 Axis(Rigidbody body, Vector3 up, Vector3 target, out float angle)
        {
            Vector3 axis = Vector3.Cross(up, target);
            angle = Vector3.Angle(up, target) * Mathf.Deg2Rad;
            if (angle < 2.6f) return axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector3.zero;
            Vector3 forward = body.rotation * Vector3.forward;
            return Vector3.Dot(axis, forward) < 0f ? -forward : forward;
        }

        static bool Below(Rigidbody body, int mask, out RaycastHit nearest)
        {
            nearest = default;
            int count = Physics.RaycastNonAlloc(body.worldCenterOfMass, Vector3.down, Hits, LandingLook, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.attachedRigidbody == body || Hits[i].distance >= best) continue;
                best = Hits[i].distance;
                nearest = Hits[i];
            }
            return best < float.MaxValue;
        }
    }
}
