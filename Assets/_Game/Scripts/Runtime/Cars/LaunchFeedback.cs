using UnityEngine;

namespace CarParty.Cars
{
    // driving-machine presentation; tail > 0 when the rear contact patches travel right
    public struct LaunchFeedback
    {
        public float preload, kick, tail;

        public static LaunchFeedback Step(LaunchFeedback previous, SimCarPhysics sim, float dt)
        {
            if (sim.GroundedCount < 2 || (sim.LaunchBlend <= 0f && sim.RearLaunchSlip <= 0f)) return default;
            if (sim.PreparingLaunch)
                return new LaunchFeedback { preload = Mathf.InverseLerp(.22f, .9f, sim.Engine.Rpm)
                    * Mathf.Lerp(.55f, 1f, sim.Engine.Load) };

            float kick = previous.kick * Mathf.Exp(-dt / .18f);
            if (previous.preload > 0f)
            {
                // one recoil on clutch take-up; spinning tyres use part of the stored energy
                float pull = Mathf.Clamp01(sim.ReleasedForce / Mathf.Max(1f, sim.Profile.mass * 4f));
                kick = previous.preload * Mathf.Lerp(.45f, 1f, pull);
            }
            float side = 0f, load = 0f;
            foreach (var wheel in sim.Wheels)
            {
                if (wheel.IsSteerable || !wheel.IsGrounded) continue;
                side += wheel.LateralSlipSpeed * wheel.Slide * wheel.Load;
                load += wheel.Load;
            }
            float signed = load > 0f ? side / load : 0f;
            float tail = Mathf.Sign(signed) * Mathf.InverseLerp(.12f, 1.7f, Mathf.Abs(signed)) * Mathf.Max(sim.LaunchBlend, sim.RearLaunchSlip);
            return new LaunchFeedback { kick = kick, tail = Mathf.Lerp(previous.tail, tail, 1f - Mathf.Exp(-dt / .06f)) };
        }

        public static LaunchFeedback Lerp(LaunchFeedback from, LaunchFeedback to, float t) => new()
        {
            preload = Mathf.Lerp(from.preload, to.preload, t), kick = Mathf.Lerp(from.kick, to.kick, t),
            tail = Mathf.Lerp(from.tail, to.tail, t)
        };

        public Vector2 BodyLean => new(-1.5f * preload - 5f * kick, 2.4f * tail);

        public float Shudder(float time) => (preload * .35f + kick) *
            (.7f * Mathf.Sin(time * 51f) + .3f * Mathf.Sin(time * 73f));

        // metres in the vehicle frame
        public Vector3 CameraTravel => new(-.12f * tail, 0f, -.16f * kick);
        public Vector3 CameraTilt => new(.18f * preload - .38f * kick, -.22f * tail, -.42f * tail);

        public Vector3 CameraSwayOffset(float time, float wheelspin = 0f)
        {
            float spin = Mathf.Max(kick, wheelspin);
            float b = Mathf.Clamp01(preload * .75f + spin * .85f + Mathf.Abs(tail) * .35f);
            if (b <= 1e-4f) return Vector3.zero;
            float x = 0.55f * Mathf.Sin(time * 8.5f) + 0.45f * (Mathf.PerlinNoise(time * 5.5f, 0.31f) - 0.5f) * 2f;
            float y = 0.60f * Mathf.Sin(time * 11.8f + 0.8f) + 0.40f * (Mathf.PerlinNoise(0.73f, time * 7.2f) - 0.5f) * 2f;
            return new Vector3(x * 0.011f, y * 0.008f, 0f) * b;
        }

        public Vector3 CameraSwayAngles(float time, float wheelspin = 0f)
        {
            float spin = Mathf.Max(kick, wheelspin);
            float b = Mathf.Clamp01(preload * .75f + spin * .85f + Mathf.Abs(tail) * .35f);
            if (b <= 1e-4f) return Vector3.zero;
            float pitch = (0.16f * Mathf.Sin(time * 9.8f) + 0.12f * (Mathf.PerlinNoise(time * 5.2f, 0.52f) - 0.5f) * 2f) * b;
            float yaw = 0.12f * Mathf.Sin(time * 7.6f + 0.6f) * b;
            float roll = (0.20f * Mathf.Sin(time * 8.5f + 1.1f) + 0.14f * (Mathf.PerlinNoise(0.19f, time * 5.8f) - 0.5f) * 2f) * b;
            return new Vector3(pitch, yaw, roll);
        }
    }
}
