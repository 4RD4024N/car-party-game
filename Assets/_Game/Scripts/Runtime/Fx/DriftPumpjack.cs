using UnityEngine;

namespace CarParty.Fx
{
    public class DriftPumpjack : MonoBehaviour
    {
        [SerializeField] Transform beam, crank, rod;
        [SerializeField] float period = 6f, rock = 16f, phase, headReach = 3.2f;
        Vector3 rodBase;

        public void Configure(Transform beam, Transform crank, Transform rod, float period, float phase, float headReach)
        {
            this.beam = beam;
            this.crank = crank;
            this.rod = rod;
            this.period = period;
            this.phase = phase;
            this.headReach = headReach;
        }

        void Awake()
        {
            if (rod) rodBase = rod.localPosition;
        }

        void Update()
        {
            float a = (PortClock.Now + phase) / period * Mathf.PI * 2f;
            if (crank) crank.localRotation = Quaternion.Euler(a * Mathf.Rad2Deg, 0f, 0f);
            float tilt = Mathf.Sin(a) * rock;
            if (beam) beam.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            if (rod) rod.localPosition = rodBase + Vector3.up * (Mathf.Sin(-tilt * Mathf.Deg2Rad) * headReach);
        }
    }
}
