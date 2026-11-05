using UnityEngine;

namespace CarParty.Fx
{
    public class DriftWave : MonoBehaviour
    {
        [SerializeField] Vector3 axis = Vector3.forward;
        [SerializeField] float amplitude = 30f, period = 1f, phase, centre;
        // Waving in bursts (a marshal between cars): this share of the time (1: always).
        [SerializeField] float duty = 1f;
        Quaternion baseRotation;

        public void Configure(Vector3 axis, float amplitude, float period, float phase, float centre = 0f, float duty = 1f)
        {
            this.axis = axis;
            this.amplitude = amplitude;
            this.period = period;
            this.phase = phase;
            this.centre = centre;
            this.duty = duty;
        }

        void Awake() => baseRotation = transform.localRotation;

        void Update()
        {
            float t = PortClock.Now + phase;
            float on = duty >= 1f ? 1f : Mathf.Clamp01((Mathf.Sin(t * 0.37f) * 0.5f + 0.5f - (1f - duty)) * 6f);
            float angle = centre + Mathf.Sin(t * Mathf.PI * 2f / period) * amplitude * on;
            transform.localRotation = baseRotation * Quaternion.AngleAxis(angle, axis);
        }
    }
}
