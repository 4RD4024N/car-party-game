using UnityEngine;

namespace CarParty.Fx
{
    public class DriftCableway : MonoBehaviour
    {
        [SerializeField] Vector3[] loop = System.Array.Empty<Vector3>();
        [SerializeField] float speed = 4f;
        Transform[] cabins;
        float[] along;
        float length;

        public void Configure(Vector3[] loop, float speed)
        {
            this.loop = loop;
            this.speed = speed;
        }

        void Awake()
        {
            cabins = new Transform[transform.childCount];
            for (int i = 0; i < cabins.Length; i++) cabins[i] = transform.GetChild(i);
            along = new float[loop.Length + 1];
            for (int i = 0; i < loop.Length; i++) along[i + 1] = along[i] + Vector3.Distance(loop[i], loop[(i + 1) % loop.Length]);
            length = along[loop.Length];
        }

        void Update()
        {
            if (cabins == null || length <= 0f) return;
            float t = PortClock.Now;
            for (int c = 0; c < cabins.Length; c++)
            {
                float d = Mathf.Repeat(t * speed + c * length / cabins.Length, length);
                int i = 0;
                while (i < loop.Length - 1 && along[i + 1] < d) i++;
                Vector3 a = loop[i], b = loop[(i + 1) % loop.Length];
                float span = Mathf.Max(0.01f, along[i + 1] - along[i]);
                Vector3 p = Vector3.Lerp(a, b, (d - along[i]) / span);
                Vector3 heading = b - a;
                heading.y = 0f;
                // A little swing as it goes.
                var swing = Quaternion.Euler(Mathf.Sin(t * 1.3f + c) * 2.5f, 0f, Mathf.Sin(t * 0.9f + c * 2f) * 1.5f);
                cabins[c].SetLocalPositionAndRotation(p, Quaternion.LookRotation(heading.sqrMagnitude > 0.01f ? heading : Vector3.forward) * swing);
            }
        }
    }
}
