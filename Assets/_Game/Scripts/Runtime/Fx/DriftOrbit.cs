using UnityEngine;

namespace CarParty.Fx
{
    public class DriftOrbit : MonoBehaviour
    {
        [SerializeField] float radius = 300f, speed = 1.5f, bob = 8f;
        Transform[] things;
        Vector3[] start;

        public void Configure(float radius, float speed, float bob)
        {
            this.radius = radius;
            this.speed = speed;
            this.bob = bob;
        }

        void Awake()
        {
            things = new Transform[transform.childCount];
            start = new Vector3[things.Length];
            for (int i = 0; i < things.Length; i++)
            {
                things[i] = transform.GetChild(i);
                start[i] = things[i].localPosition;
            }
        }

        void Update()
        {
            if (things == null) return;
            float t = PortClock.Now;
            for (int i = 0; i < things.Length; i++)
            {
                float seed = i * 2.4f;
                float r = radius * (0.7f + 0.3f * Mathf.Repeat(seed * 0.37f, 1f));
                float angle = seed + t * speed / r;
                things[i].localPosition = new Vector3(Mathf.Cos(angle) * r, start[i].y + Mathf.Sin(t * 0.05f + seed) * bob, Mathf.Sin(angle) * r);
                things[i].localRotation = Quaternion.Euler(0f, t * 2f + seed * 50f, Mathf.Sin(t * 0.3f + seed) * 2f);
            }
        }
    }
}
