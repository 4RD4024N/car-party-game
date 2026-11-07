using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Small garden motion, nothing to hit: a flower leaning in the breeze about its foot, or (<see cref="Spin"/>) a
    /// sprinkler's jets turning with its arm on the same clock as <see cref="Rotator"/>.
    /// </summary>
    public class StuntGardenSway : MonoBehaviour
    {
        float amplitude, speed, phase;
        float spin;
        bool spinning;
        Quaternion rest;

        void Awake() => rest = transform.localRotation;

        /// <summary>Leans up to <paramref name="degrees"/> either way, about once in <paramref name="period"/> seconds.</summary>
        public StuntGardenSway Lean(float degrees, float period, float startPhase)
        {
            amplitude = degrees;
            speed = 2f * Mathf.PI / Mathf.Max(0.1f, period);
            phase = startPhase;
            Fx.SurfaceLibrary.AttachToObject(gameObject); // its surfaces move with it
            return this;
        }

        public StuntGardenSway Spin(float degreesPerSecond)
        {
            spin = degreesPerSecond;
            spinning = true;
            return this;
        }

        void Update()
        {
            if (spinning)
            {
                var network = NetworkManager.Singleton;
                double time = network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
                transform.localRotation = Quaternion.AngleAxis((float)(time * spin % 360.0), Vector3.up) * rest;
                return;
            }
            float t = Time.time * speed + phase;
            transform.localRotation = rest * Quaternion.Euler(Mathf.Sin(t) * amplitude, 0f, Mathf.Sin(t * 0.73f + 1.1f) * amplitude * 0.7f);
        }
    }
}
