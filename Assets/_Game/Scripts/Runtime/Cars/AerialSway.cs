using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>The aerial's whip (CarKit.Topper): leans back with speed and springs against the car's pushes and turns.</summary>
    public class AerialSway : MonoBehaviour
    {
        // spring (1/s), damping share, degrees per m/s² of push, degrees of lean at full speed, the most it bends
        const float Frequency = 3.2f, Damping = 0.16f, PerAccel = 1.4f, SpeedLean = 14f, FullSpeed = 40f, MaxAngle = 38f;
        const float Step = 1f / 120f;

        CarController car;
        Vector3 lastVelocity;
        // bend about the car's right (x: + tips back) and forward (y: + tips right) axes, and its rate
        Vector2 angle, rate;
        float clock;
        bool primed;

        void Awake() => car = GetComponentInParent<CarController>();

        void OnEnable() => primed = false;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!car || dt <= 0f) return;
            Vector3 velocity = car.Velocity;
            if (!primed)
            {
                lastVelocity = velocity;
                primed = true;
            }
            Vector3 accel = (velocity - lastVelocity) / Mathf.Max(dt, 1e-3f);
            lastVelocity = velocity;
            // a teleport or a respawn is not a push
            if (accel.sqrMagnitude > 2500f) accel = Vector3.zero;
            Vector3 local = car.transform.InverseTransformDirection(accel);
            float forwardSpeed = Vector3.Dot(velocity, car.transform.forward);
            var target = new Vector2(
                Mathf.Clamp01(Mathf.Abs(forwardSpeed) / FullSpeed) * SpeedLean * Mathf.Sign(forwardSpeed) + local.z * PerAccel,
                -local.x * PerAccel);

            float w = Frequency * Mathf.PI * 2f;
            clock += Mathf.Min(dt, 0.1f);
            while (clock >= Step)
            {
                clock -= Step;
                Vector2 force = (target - angle) * (w * w) - rate * (2f * Damping * w);
                rate += force * Step;
                angle += rate * Step;
            }
            angle = Vector2.ClampMagnitude(angle, MaxAngle);
            transform.localRotation = Quaternion.Euler(-angle.x, 0f, -angle.y);
        }
    }
}
