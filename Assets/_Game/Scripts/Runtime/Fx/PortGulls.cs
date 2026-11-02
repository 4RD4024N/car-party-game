using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A flock of gulls wheeling over the drift port: each child a gull (its first two children its wings) circling
    /// round this object at its own radius and height, flapping in bursts and gliding between, banked into the turn.
    /// </summary>
    public class PortGulls : MonoBehaviour
    {
        [SerializeField] float radius = 35f, speed = 9f;

        Transform[] gulls;

        public void Configure(float radius, float speed)
        {
            this.radius = radius;
            this.speed = speed;
        }

        void Awake()
        {
            gulls = new Transform[transform.childCount];
            for (int i = 0; i < gulls.Length; i++) gulls[i] = transform.GetChild(i);
        }

        void Update()
        {
            float t = PortClock.Now;
            for (int i = 0; i < gulls.Length; i++)
            {
                var gull = gulls[i];
                float seed = i * 2.399f; // the golden angle: spread round the circle
                float r = radius * (0.65f + 0.35f * Mathf.Repeat(seed * 0.37f, 1f));
                float angle = seed + t * speed / r;
                Vector3 at = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r
                             + Vector3.up * (Mathf.Repeat(seed * 0.61f, 1f) * 8f + Mathf.Sin(t * 0.6f + seed) * 2f);
                Vector3 heading = new(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                gull.SetLocalPositionAndRotation(at, Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 0f, 18f));
                if (gull.childCount < 2) continue;
                bool flapping = Mathf.Sin(t * 0.5f + seed) > 0.2f;
                float wing = flapping ? Mathf.Sin(t * 9f + seed) * 35f + 5f : 8f + Mathf.Sin(t * 1.5f + seed) * 3f;
                gull.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, -wing);
                gull.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, wing);
            }
        }
    }
}
