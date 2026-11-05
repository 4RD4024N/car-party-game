using UnityEngine;

namespace CarParty.Fx
{
    public class DriftWander : MonoBehaviour
    {
        [SerializeField] float radius = 25f, pace = 0.012f;
        Transform[] animals;
        Vector3[] last;
        float[] ground;

        public void Configure(float radius, float pace)
        {
            this.radius = radius;
            this.pace = pace;
        }

        void Awake()
        {
            animals = new Transform[transform.childCount];
            last = new Vector3[animals.Length];
            ground = new float[animals.Length];
            for (int i = 0; i < animals.Length; i++)
            {
                animals[i] = transform.GetChild(i);
                ground[i] = animals[i].localPosition.y;
            }
        }

        Vector3 Spot(int i, float t)
        {
            float seed = i * 3.7f;
            // A slow random walk: noise in time, eased so it lingers (grazing) between ambles.
            float u = t * pace + seed;
            float ease = Mathf.Floor(u) + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - Mathf.Floor(u) - 0.6f) / 0.4f));
            return new Vector3((Mathf.PerlinNoise(seed, ease * 0.7f) - 0.5f) * 2f * radius, 0f, (Mathf.PerlinNoise(ease * 0.7f, seed + 11f) - 0.5f) * 2f * radius);
        }

        void Update()
        {
            if (animals == null) return;
            float t = PortClock.Now;
            for (int i = 0; i < animals.Length; i++)
            {
                Vector3 p = Spot(i, t), ahead = Spot(i, t + 0.5f);
                Vector3 move = ahead - p;
                // The ground under it (the terrain), once in a while.
                if (Time.frameCount % 20 == i % 20)
                {
                    Vector3 world = transform.TransformPoint(p + Vector3.up * 40f);
                    if (Physics.Raycast(world, Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                        ground[i] = transform.InverseTransformPoint(hit.point).y;
                }
                p.y = ground[i];
                var a = animals[i];
                var facing = move.sqrMagnitude > 0.0004f ? Quaternion.LookRotation(new Vector3(move.x, 0f, move.z)) : a.localRotation;
                a.SetLocalPositionAndRotation(p, Quaternion.Slerp(a.localRotation, facing, Time.deltaTime * 2f));
                if (a.childCount > 0)
                {
                    bool grazing = move.sqrMagnitude < 0.0004f;
                    float dip = grazing ? 35f + Mathf.Sin(t * 2.2f + i) * 8f : Mathf.Sin(t * 6f + i) * 4f;
                    var head = a.GetChild(0);
                    head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(dip, 0f, 0f), Time.deltaTime * 3f);
                }
                last[i] = p;
            }
        }
    }

    /// <summary>Things drifting round in the sky (hot-air balloons): each child on its own slow circle, rising and sinking a little.</summary>
}
