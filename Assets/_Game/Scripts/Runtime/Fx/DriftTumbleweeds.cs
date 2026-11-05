using UnityEngine;

namespace CarParty.Fx
{
    public class DriftTumbleweeds : MonoBehaviour
    {
        [SerializeField] float span = 300f, width = 160f, speed = 5f;
        Transform[] weeds;
        float[] radius;

        public void Configure(float span, float width, float speed)
        {
            this.span = span;
            this.width = width;
            this.speed = speed;
        }

        void Awake()
        {
            weeds = new Transform[transform.childCount];
            radius = new float[weeds.Length];
            for (int i = 0; i < weeds.Length; i++)
            {
                weeds[i] = transform.GetChild(i);
                radius[i] = Mathf.Max(0.2f, weeds[i].localScale.y * 0.5f);
            }
        }

        void Update()
        {
            if (weeds == null) return;
            float t = PortClock.Now;
            for (int i = 0; i < weeds.Length; i++)
            {
                float seed = i * 7.31f;
                float mySpeed = speed * (0.75f + 0.5f * Mathf.Repeat(seed * 0.13f, 1f));
                // Gusts: faster and slower in turns.
                float travel = t * mySpeed + Mathf.Sin(t * 0.21f + seed) * 6f + seed * 40f;
                float z = Mathf.Repeat(travel, span) - span * 0.5f;
                float x = (Mathf.PerlinNoise(seed, t * 0.03f) - 0.5f) * width;
                float r = radius[i];
                float hop = Mathf.Abs(Mathf.Sin(travel * 0.45f + seed)) * r * 1.6f;
                weeds[i].localPosition = new Vector3(x, r + hop, z);
                weeds[i].localRotation = Quaternion.Euler(travel / r * Mathf.Rad2Deg, seed * 30f, Mathf.Sin(travel * 0.2f) * 20f);
            }
        }
    }
}
