using System;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The chess park's pigeons (Map_Hill_03): flocks wheeling round over the park, each bird on its own circle and
    /// height, rising and dipping, banking into the turn and beating its wings now and then (a squash of its span).
    /// Scenery only: this machine's own time, no colliders.
    /// </summary>
    public class HillChessFlock : MonoBehaviour
    {
        [Serializable]
        public class Bird
        {
            public Transform transform;
            public float radius = 30f, height = 16f, speed = 0.25f, phase;
        }

        [SerializeField] Bird[] birds = Array.Empty<Bird>();
        [Tooltip("The model's facing (its MK_FWD) as a yaw in degrees from +Z, so it flies head first.")]
        [SerializeField] float modelYaw;

#if UNITY_EDITOR
        /// <summary>Editor (the map's builder): the birds and which way the model faces.</summary>
        public void Configure(Bird[] birds, float modelYaw)
        {
            this.birds = birds;
            this.modelYaw = modelYaw;
        }
#endif

        void Update()
        {
            float t = Time.time;
            Vector3 centre = transform.position;
            foreach (var b in birds)
            {
                if (b == null || !b.transform) continue;
                float a = b.phase + t * b.speed;
                // Wobbling circles: the radius breathes so the flock never looks like a merry-go-round.
                float r = b.radius * (1f + 0.12f * Mathf.Sin(a * 1.7f + b.phase * 3f));
                float h = b.height + 2.2f * Mathf.Sin(a * 2.3f + b.phase);
                Vector3 p = centre + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                // Head along the circle (counter-clockwise for a positive speed), banked into the turn.
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(b.speed);
                // The model turned to face +Z, rolled about that, then turned along the circle.
                float heading = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                float bank = -18f * Mathf.Sign(b.speed);
                b.transform.SetPositionAndRotation(p,
                    Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(0f, 0f, bank) * Quaternion.Euler(0f, -modelYaw, 0f));
                // Wing beats in bursts, then a glide: the span (across the model's facing) squashed and let go.
                float burst = Mathf.Clamp01(Mathf.Sin(t * 0.9f + b.phase * 5f) * 2f);
                float flap = 1f - 0.35f * burst * (0.5f + 0.5f * Mathf.Sin(t * 14f + b.phase * 7f));
                bool spanAlongX = Mathf.Abs(Mathf.Sin(modelYaw * Mathf.Deg2Rad)) < 0.7f;
                b.transform.localScale = spanAlongX ? new Vector3(flap, 1f, 1f) : new Vector3(1f, 1f, flap);
            }
        }
    }
}
