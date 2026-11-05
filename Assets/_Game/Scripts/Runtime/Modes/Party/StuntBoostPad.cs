using CarParty.Audio;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A speed pad on a stunt road: glowing chevrons that fling a car over them forward, up toward
    /// <see cref="TargetSpeed"/> (never slowing one already faster), and top its boost up. Every machine pushes the cars
    /// it simulates itself, as the arenas' gusts do, so nothing of it is networked; the chevrons pulse.
    /// </summary>
    public class StuntBoostPad : MonoBehaviour
    {
        public const float TargetSpeed = 40f;
        const float Push = 70f;       // m/s² while on it and slower than the target
        const float BoostTopUp = 0.35f;

        Vector3 halfSize;
        Renderer[] glows;
        Material glow;
        static readonly Color Colour = new(0.15f, 0.95f, 1f);
        readonly System.Collections.Generic.HashSet<CarController> onPad = new();

        /// <summary>A pad <paramref name="length"/> long, <paramref name="width"/> wide, lying on the road at its transform.</summary>
        public void Configure(float width, float length, Renderer[] chevrons, Material material)
        {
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
                    SoundBank.PlayAt(SoundBank.Launch, car.transform.position, 0.5f);
                }
                float along = Vector3.Dot(car.Body.linearVelocity, forward);
                if (along < TargetSpeed) car.Body.AddForce(forward * Push, ForceMode.Acceleration);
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
