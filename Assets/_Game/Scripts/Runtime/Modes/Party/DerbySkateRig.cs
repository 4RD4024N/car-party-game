using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Kaykay Parkı's small motions on every machine, looks only: the palms swaying in the sea breeze, the pier's wheel
    /// turning, the gulls circling. It also owns the ground collider's mesh, made for this arena.
    /// </summary>
    public sealed class DerbySkateRig : MonoBehaviour
    {
        readonly List<(Transform pivot, Quaternion rest, float degrees, float rate, float phase)> palms = new();
        readonly List<(Transform gull, float radius, float height, float speed, float phase)> gulls = new();
        Transform wheel;
        Quaternion wheelRest;
        float wheelSpeed;
        Mesh owned;

        public void Own(Mesh mesh) => owned = mesh;

        public void Sway(Transform pivot, float degrees, float rate, float phase) =>
            palms.Add((pivot, pivot.localRotation, degrees, rate, phase));

        public void Spin(Transform hub, float degreesPerSecond)
        {
            wheel = hub;
            wheelRest = hub.localRotation;
            wheelSpeed = degreesPerSecond;
            Fx.SurfaceLibrary.AttachToObject(hub.gameObject); // its surfaces turn with it
        }

        public void Circle(Transform gull, float radius, float height, float speed, float phase)
        {
            gulls.Add((gull, radius, height, speed, phase));
            Fx.SurfaceLibrary.AttachToObject(gull.gameObject);
        }

        void Update()
        {
            float t = Time.time;
            foreach (var (pivot, rest, degrees, rate, phase) in palms)
            {
                if (!pivot) continue;
                float a = Mathf.Sin(t * rate + phase) * degrees, b = Mathf.Sin(t * rate * 0.63f + phase * 1.7f) * degrees * 0.6f;
                pivot.localRotation = rest * Quaternion.Euler(a, 0f, b);
            }
            if (wheel) wheel.localRotation = wheelRest * Quaternion.Euler(0f, 0f, t * wheelSpeed);
            foreach (var (gull, radius, height, speed, phase) in gulls)
            {
                if (!gull) continue;
                float angle = t * speed + phase;
                // A wide lazy circle, rising and sinking a little, banked into the turn.
                var at = new Vector3(Mathf.Cos(angle) * radius, height + Mathf.Sin(angle * 2.3f + phase) * 2.5f, Mathf.Sin(angle) * radius);
                var along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(speed);
                gull.SetLocalPositionAndRotation(at, Quaternion.LookRotation(along) * Quaternion.Euler(0f, 0f, -18f * Mathf.Sign(speed)));
            }
        }

        void OnDestroy()
        {
            if (owned) Destroy(owned);
        }
    }
}
