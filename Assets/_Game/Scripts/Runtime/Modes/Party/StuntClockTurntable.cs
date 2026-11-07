using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A turntable on Saat Kulesi's road: a flat disc (no collider) turning under the cars on it. Its surface carries a car
    /// round with it and twists it, so one side of the disc speeds a car up and the other holds it back. Every machine
    /// pushes the cars it simulates itself, as <see cref="StuntBoostPad"/> does, so nothing of it is networked.
    /// </summary>
    public class StuntClockTurntable : MonoBehaviour
    {
        const float Push = 14f;  // m/s² at the rim
        const float Twist = 4.5f; // rad/s²

        float radius = 4f, rate = 110f;
        Quaternion rest;
        readonly HashSet<CarController> riding = new();

        /// <summary><paramref name="metres"/> across from its middle, turning <paramref name="degreesPerSecond"/> (positive: clockwise from above).</summary>
        public void Configure(float metres, float degreesPerSecond)
        {
            radius = metres;
            rate = degreesPerSecond;
            rest = transform.rotation;
            Fx.SurfaceLibrary.AttachToObject(gameObject); // its surfaces turn with it
        }

        void Update()
        {
            float angle = (float)(StuntClockDriver.Now * rate % 360.0);
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.up) * rest;
        }

        void FixedUpdate()
        {
            float sign = Mathf.Sign(rate);
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                Vector3 from = car.Body.worldCenterOfMass - transform.position;
                float height = from.y;
                from.y = 0f;
                if (height < -0.5f || height > 2.6f || from.sqrMagnitude > radius * radius)
                {
                    riding.Remove(car);
                    continue;
                }
                if (riding.Add(car)) SoundBank.PlayAt(SoundBank.Launch, car.transform.position, 0.25f);
                // The way the surface moves under it, more toward the rim.
                car.Body.AddForce(Vector3.Cross(Vector3.up, from) * (sign * Push / radius), ForceMode.Acceleration);
                car.Body.AddTorque(Vector3.up * (sign * Twist), ForceMode.Acceleration);
            }
        }
    }
}
