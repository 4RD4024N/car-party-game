using CarParty.Audio;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Speed pad: pushes cars forward toward its speed (<see cref="TargetSpeed"/> unless told) (never slowing faster ones) and tops up boost. Each machine pushes its own simulated cars, nothing networked</summary>
    public class StuntBoostPad : MonoBehaviour
    {
        public const float TargetSpeed = 40f;
        const float Push = 70f;  // m/s² while on it and slower than the target
        const float BoostTopUp = 0.35f;

        Vector3 halfSize;
        Renderer[] glows;
        Material glow;
        float target = TargetSpeed;
        static readonly Color Colour = new(0.15f, 0.95f, 1f);
        readonly System.Collections.Generic.HashSet<CarController> onPad = new();

        public void Configure(float width, float length, Renderer[] chevrons, Material material, float speed = TargetSpeed)
        {
            target = speed;
            halfSize = new Vector3(width * 0.5f, 1.6f, length * 0.5f);
            glows = chevrons;
            glow = material;
        }

        void FixedUpdate()
        {
            Vector3 forward = transform.forward;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 local = transform.InverseTransformPoint(car.Body.worldCenterOfMass);
                bool on = Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.z) <= halfSize.z && local.y > -0.5f && local.y < halfSize.y * 2f;
                if (!on)
                {
                    onPad.Remove(car);
                    continue;
                }
                if (onPad.Add(car))
                {
                    car.AddBoost(BoostTopUp);
                    SoundBank.PlayAt(SoundBank.BoostPad, car.transform.position, 0.5f);
                }
                float along = Vector3.Dot(car.Body.linearVelocity, forward);
                if (along < target) car.Body.AddForce(forward * Push, ForceMode.Acceleration);
            }
        }

        void Update()
        {
            if (!glow) return;
            float pulse = 2.2f + 1.4f * Mathf.Sin(Time.time * 9f);
            ArenaKit.SetGlow(glow, Colour, pulse);
        }

        void OnDestroy()
        {
            if (glow) Destroy(glow);
        }
    }
}
