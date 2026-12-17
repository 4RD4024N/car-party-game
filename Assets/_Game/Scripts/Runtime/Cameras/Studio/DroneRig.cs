using CarParty.Players;
using UnityEngine;

namespace CarParty.Cameras.Studio
{
    /// <summary>An FPV racing drone flown by hand. Level mode (default, the keyboard's): the sticks tilt it and it rights itself,
    /// Space/Ctrl climb. Acro (pad, Y to switch): the sticks are rates, the throttle is raw, as on a real quad.
    /// It has weight, thrust, drag and bounces off walls; the lens is tilted up on the frame like an FPV camera</summary>
    public class DroneRig : StudioRig
    {
        const float Gravity = 9.81f;
        const float MaxThrust = Gravity * 3.4f;
        const float Radius = 0.22f;
        const float LevelTilt = 32f, FastTilt = 55f;
        const float AcroRate = 560f;

        public bool Acro { get; set; }
        /// <summary>Flown by the auto director: chases the car from behind and above, banking into its turns.</summary>
        public bool Autopilot { get; set; }
        public float Speed => velocity.magnitude;
        public override bool NeedsTarget => false;

        Vector3 velocity;
        Quaternion body = Quaternion.identity;
        float yaw, pitch, roll;
        float shake;

        public override void Enter(Vector3 position, Quaternion rotation, NetworkPlayer target)
        {
            base.Enter(position, rotation, target);
            yaw = rotation.eulerAngles.y;
            pitch = roll = 0f;
            body = Quaternion.Euler(0f, yaw, 0f);
            velocity = Vector3.zero;
            side = 0f;
            FieldOfView = 100f;
        }

        public override void Tick(float dt, in StudioInput input, NetworkPlayer target)
        {
            dt = Mathf.Min(dt, 0.05f);
            if (Autopilot && target)
            {
                Chase(dt, target);
                return;
            }
            Vector3 thrust;
            if (Acro)
            {
                // rates with a little expo: fine near the middle, fast at the ends
                float Expo(float v) => v * (0.35f + 0.65f * v * v);
                var rates = new Vector3(Expo(input.Move.y), Expo(input.Yaw), -Expo(input.Move.x)) * AcroRate;
                body *= Quaternion.Euler(rates * dt);
                float throttle = input.Throttle >= 0f ? input.Throttle : 0.5f + input.Lift * 0.5f;
                thrust = body * Vector3.up * (throttle * MaxThrust);
            }
            else
            {
                float tilt = input.Fast ? FastTilt : LevelTilt;
                yaw += input.Yaw * 150f * dt + input.Look.x;
                pitch = Mathf.Lerp(pitch, input.Move.y * tilt, 1f - Mathf.Exp(-dt * 6f));
                roll = Mathf.Lerp(roll, -input.Move.x * tilt, 1f - Mathf.Exp(-dt * 6f));
                body = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch, 0f, roll);
                // holds height on its own; the climb asks for more or less than its weight
                float cos = Mathf.Max(0.45f, Vector3.Dot(body * Vector3.up, Vector3.up));
                float lift = Mathf.Clamp((Gravity + input.Lift * 9f - velocity.y * 1.5f) / cos, 0f, MaxThrust);
                thrust = body * Vector3.up * lift;
            }

            var acceleration = thrust + Vector3.down * Gravity;
            // air: a little linear, mostly with the square of the speed (top speed near 130 km/h)
            acceleration -= velocity * 0.08f + velocity * velocity.magnitude * 0.018f;
            velocity += acceleration * dt;
            Move(velocity * dt);

            // props and air, felt on the lens; more when fast or hitting the ground's wash
            shake = Mathf.Lerp(shake, Mathf.Clamp01(velocity.magnitude / 30f) * 0.35f + 0.05f, 1f - Mathf.Exp(-dt * 3f));
            float t = Time.unscaledTime;
            var jitter = Quaternion.Euler(
                (Mathf.PerlinNoise(t * 9f, 0.1f) - 0.5f) * shake,
                (Mathf.PerlinNoise(0.3f, t * 9f) - 0.5f) * shake,
                (Mathf.PerlinNoise(t * 7f, 0.7f) - 0.5f) * shake);
            // FPV camera tilted up on the frame: flat forward flight looks level when the quad leans in
            float uptilt = Acro ? 28f : 10f;
            Rotation = body * Quaternion.Euler(-uptilt, 0f, 0f) * jitter;
            FieldOfView = Acro ? 110f : 100f;
        }

        float side;

        // a pilot on the car's tail: aims a little behind, beside and above it, led by its speed; leans like a quad would
        void Chase(float dt, NetworkPlayer target)
        {
            var t = target.transform;
            var carVelocity = target.Car ? target.Car.Velocity : Vector3.zero;
            var forward = Vector3.ProjectOnPlane(carVelocity.sqrMagnitude > 4f ? carVelocity : t.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.5f) forward = Vector3.forward;
            if (side == 0f) side = Random.value < 0.5f ? -1f : 1f;
            var right = Vector3.Cross(Vector3.up, forward);
            float sway = Mathf.Sin(Time.unscaledTime * 0.35f) * 2.5f;
            var want = t.position - forward * 7f + right * (side * 2f + sway) + Vector3.up * 2.6f + carVelocity * 0.25f;
            // a spring to the spot, capped like a real quad's push
            var accel = (want - Position) * 3.2f + (carVelocity - velocity) * 2.4f;
            accel = Vector3.ClampMagnitude(accel, MaxThrust);
            var before = velocity;
            velocity += accel * dt;
            Move(velocity * dt);
            // nose to the car, tilted into the push as a quad leans to fly
            var look = t.position + Vector3.up * 0.6f - Position;
            var lean = Vector3.ProjectOnPlane((velocity - before) / Mathf.Max(dt, 1e-3f), Vector3.up);
            float bank = Mathf.Clamp(Vector3.Dot(lean, Vector3.Cross(Vector3.up, look.normalized)) * -2.2f, -35f, 35f);
            var aim = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look, Vector3.up) : Rotation;
            body = Quaternion.Slerp(body, aim * Quaternion.Euler(0f, 0f, bank), 1f - Mathf.Exp(-dt * 5f));
            Rotation = body;
            FieldOfView = 95f;
        }

        void Move(Vector3 step)
        {
            for (int i = 0; i < 3 && step.sqrMagnitude > 1e-8f; i++)
            {
                float length = step.magnitude;
                var dir = step / length;
                if (!Cast(Position, Radius, dir, length, out var hit, true))
                {
                    Position += step;
                    return;
                }
                Position += dir * Mathf.Max(0f, hit.distance - 0.01f);
                // a bounce, losing most of the speed into the surface
                float into = Vector3.Dot(velocity, hit.normal);
                if (into < 0f) velocity -= hit.normal * into * 1.35f;
                velocity *= 0.8f;
                step = Vector3.ProjectOnPlane(dir * (length - hit.distance), hit.normal);
            }
        }
    }
}
