using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>Engine angular momentum and an automatic slipping clutch. No stored launch bonus:
    /// torque taken by the clutch slows the engine, and only the tyres can accelerate the chassis.</summary>
    public sealed class SimEngine
    {
        public const float Idle = .12f;
        const float RedlineAngularSpeed = 700f;
        float angularSpeed = Idle * RedlineAngularSpeed;
        public float Rpm => angularSpeed / RedlineAngularSpeed;
        public float Load { get; private set; }
        public bool Limiting { get; private set; }

        public void Reset()
        {
            angularSpeed = Idle * RedlineAngularSpeed;
            Load = 0f;
            Limiting = false;
        }

        public float Prepare(float throttle, float treadSpeed, float gearTopSpeed, float maxForce,
            float power, float inertia, float driveFactor, float dt)
        {
            if (dt <= 0f) return 0f;
            inertia = Mathf.Max(.1f, inertia);
            float ratio = RedlineAngularSpeed / Mathf.Max(5f, gearTopSpeed);
            float wheelSpeed = Mathf.Abs(treadSpeed) * ratio;
            float pedal = Mathf.Clamp01(Mathf.Abs(throttle));
            float peakTorque = maxForce / ratio;
            // Broad torque peak; idle makes less torque, over-revving gains no extra power.
            float curve = Mathf.Lerp(.85f, 1f, Mathf.InverseLerp(Idle, .3f, Rpm));
            curve *= Mathf.Lerp(1f, .95f, Mathf.InverseLerp(.8f, 1f, Rpm));
            if (Rpm >= .995f) Limiting = true;
            else if (Rpm < .95f || pedal < .05f) Limiting = false;
            float drag = peakTorque * (.06f + .12f * Rpm);
            // Profiles specify power at the wheels: combustion also supplies internal engine losses.
            float combustion = Limiting ? 0f : (Mathf.Min(peakTorque * curve, power / Mathf.Max(angularSpeed, 1f)) + drag) * pedal;
            float engagement = .85f * Mathf.InverseLerp(Idle, .85f, Rpm);
            float capacity = peakTorque * engagement * Mathf.Clamp01(pedal * 2f) * Mathf.Clamp01(driveFactor);
            float clutch = Mathf.Min(capacity, Mathf.Max(0f, (angularSpeed - wheelSpeed) * inertia / dt));
            angularSpeed += (combustion - drag - clutch) / inertia * dt;
            angularSpeed = Mathf.Clamp(angularSpeed, Idle * RedlineAngularSpeed, RedlineAngularSpeed);
            Load = peakTorque > 0f ? Mathf.Clamp01(clutch / peakTorque) : 0f;
            return clutch * ratio * Mathf.Sign(throttle);
        }

        // The arcade motor resumes as soon as the brake opens. Only the flywheel's excess
        // angular momentum can add torque, and every Nm delivered is removed from it.
        public float Release(float throttle, float treadSpeed, float gearTopSpeed, float maxForce,
            float inertia, float engagement, float dt)
        {
            inertia = Mathf.Max(.1f, inertia);
            float ratio = RedlineAngularSpeed / Mathf.Max(5f, gearTopSpeed);
            float coupled = Mathf.Max(.35f * RedlineAngularSpeed, Mathf.Abs(treadSpeed) * ratio);
            float available = Mathf.Max(0f, angularSpeed - coupled) * inertia;
            float torque = Mathf.Min(available / Mathf.Max(.001f, dt),
                .65f * maxForce / ratio * Mathf.Clamp01(throttle * engagement));
            angularSpeed -= torque * dt / inertia;
            Load = Mathf.Clamp01(throttle * engagement);
            Limiting = false;
            return torque * ratio;
        }
    }
}
