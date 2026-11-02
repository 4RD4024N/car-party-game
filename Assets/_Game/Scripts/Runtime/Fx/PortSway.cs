using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Something afloat in the drift port (the ship, a buoy): it rises and falls and rolls with the swell.</summary>
    public class PortSway : MonoBehaviour
    {
        [SerializeField] float bob = 0.2f, roll = 3f, pitch = 1f, period = 4f, phase;

        Vector3 basePosition;
        Quaternion baseRotation;

        public void Configure(float bob, float roll, float pitch, float period, float phase)
        {
            this.bob = bob;
            this.roll = roll;
            this.pitch = pitch;
            this.period = period;
            this.phase = phase;
        }

        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
        }

        void Update()
        {
            float a = (PortClock.Now + phase) * Mathf.PI * 2f / period;
            transform.SetLocalPositionAndRotation(basePosition + Vector3.up * (Mathf.Sin(a) * bob),
                baseRotation * Quaternion.Euler(Mathf.Sin(a * 0.83f + 1f) * pitch, 0f, Mathf.Sin(a * 1.07f) * roll));
        }
    }
}
