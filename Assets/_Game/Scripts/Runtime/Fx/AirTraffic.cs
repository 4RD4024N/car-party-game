using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// Aircraft working a runway for ever: down the glide slope, roll out, round onto the taxiway, back to the start, off again
    /// and out of sight until the next approach. The runway runs along local x through the origin, the taxiway beside it at +z;
    /// each aircraft is spread evenly over the round. By the shared clock, so everyone sees the same one land.
    /// </summary>
    public class AirTraffic : MonoBehaviour
    {
        const float Approach = 14f, ApproachSpeed = 75f, Slope = 3.5f, TaxiSpeed = 11f, Hold = 5f, Push = 3.3f, Rotate = 66f, Climb = 17f, Away = 12f;

        [SerializeField] Transform[] aircraft = System.Array.Empty<Transform>();
        [Tooltip("Half the runway's used length, and where wheels touch (m along x).")]
        [SerializeField] float half = 430f, touchdown = -320f;
        [SerializeField] float taxiway = 47f;

        public void Configure(Transform[] aircraft, float half, float touchdown, float taxiway)
        {
            this.aircraft = aircraft;
            this.half = half;
            this.touchdown = touchdown;
            this.taxiway = taxiway;
        }

        float Turn => Mathf.PI * taxiway * 0.5f;
        float RollOut => (half - touchdown) * 2f / (ApproachSpeed + TaxiSpeed);

        public float Round => Approach + RollOut + 2f * Turn / TaxiSpeed + 2f * half / TaxiSpeed + Hold + Rotate / Push + Climb + Away;

        void Update()
        {
            for (int i = 0; i < aircraft.Length; i++)
                if (aircraft[i]) Show(aircraft[i], PortClock.Now + i * Round / aircraft.Length);
        }

        public void Show(Transform plane, float time)
        {
            float t = Mathf.Repeat(time, Round);
            Vector3 at;
            float heading = 90f, nose = 0f;
            bool seen = true;
            if (t < Approach)
            {
                float left = (Approach - t) * ApproachSpeed;
                float height = left * Mathf.Tan(Slope * Mathf.Deg2Rad);
                // the flare: the last of the height goes slowly
                at = new Vector3(touchdown - left, height < 6f ? height * height / 12f + height * 0.5f : height, 0f);
                nose = 3.5f;
            }
            else if ((t -= Approach) < RollOut)
            {
                float slowing = (ApproachSpeed - TaxiSpeed) / RollOut;
                at = new Vector3(touchdown + ApproachSpeed * t - 0.5f * slowing * t * t, 0f, 0f);
                nose = Mathf.Lerp(3.5f, 0f, t / 3f);
            }
            else if ((t -= RollOut) < Turn / TaxiSpeed) at = HalfCircle(half, t * TaxiSpeed, 1f, out heading);
            else if ((t -= Turn / TaxiSpeed) < 2f * half / TaxiSpeed)
            {
                at = new Vector3(half - t * TaxiSpeed, 0f, taxiway);
                heading = 270f;
            }
            else if ((t -= 2f * half / TaxiSpeed) < Turn / TaxiSpeed) at = HalfCircle(-half, t * TaxiSpeed, -1f, out heading);
            else if ((t -= Turn / TaxiSpeed) < Hold) at = new Vector3(-half, 0f, 0f);
            else if ((t -= Hold) < Rotate / Push)
            {
                at = new Vector3(-half + 0.5f * Push * t * t, 0f, 0f);
                nose = 8f * Mathf.SmoothStep(0f, 1f, (t - Rotate / Push + 1.6f) / 1.6f);
            }
            else if ((t -= Rotate / Push) < Climb)
            {
                float lift = Mathf.Min(t, 4f);
                at = new Vector3(-half + Rotate * Rotate / (2f * Push) + Rotate * t, 1.5f * lift * lift + Mathf.Max(0f, t - 4f) * 12f, 0f);
                nose = 10f;
            }
            else
            {
                seen = false;
                at = default;
            }
            if (plane.gameObject.activeSelf != seen) plane.gameObject.SetActive(seen);
            if (seen) plane.SetLocalPositionAndRotation(at, Quaternion.Euler(-nose, heading, 0f));
        }

        // the half circle between runway and taxiway at either end: at +x out to the taxiway, at -x back onto the runway
        Vector3 HalfCircle(float end, float along, float side, out float heading)
        {
            float r = taxiway * 0.5f, a = along / r;
            if (side > 0f)
            {
                heading = 90f - a * Mathf.Rad2Deg;
                return new Vector3(end + Mathf.Sin(a) * r, 0f, r - Mathf.Cos(a) * r);
            }
            heading = 270f - a * Mathf.Rad2Deg;
            return new Vector3(end - Mathf.Sin(a) * r, 0f, r + Mathf.Cos(a) * r);
        }
    }
}
