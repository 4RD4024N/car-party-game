using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Kaykay Parký's gulls; looks only, nothing synced.</summary>
    public sealed class DerbySkateRig : MonoBehaviour
    {
        readonly List<(Transform gull, float radius, float height, float speed, float phase)> gulls = new();

        public void Circle(Transform gull, float radius, float height, float speed, float phase) => gulls.Add((gull, radius, height, speed, phase));

        void Update()
        {
            float t = Time.time;
            foreach (var (gull, radius, height, speed, phase) in gulls)
            {
                if (!gull) continue;
                float angle = t * speed + phase;
                var at = new Vector3(Mathf.Cos(angle) * radius, height + Mathf.Sin(angle * 2.3f + phase) * 2.5f, Mathf.Sin(angle) * radius);
                var along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(speed);
                gull.SetLocalPositionAndRotation(at, Quaternion.LookRotation(along) * Quaternion.Euler(0f, 0f, -18f * Mathf.Sign(speed)));
            }
        }
    }
}
