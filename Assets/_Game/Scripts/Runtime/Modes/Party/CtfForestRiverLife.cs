using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The little that moves at "Orman Kampı", for looks only and on every machine by its own clock: logs drifting down the
    /// river, birds wheeling over the pines, streaks of white falling down the waterfall and the foam under it swelling.
    /// Nothing here touches a car.
    /// </summary>
    public sealed class CtfForestRiverLife : MonoBehaviour
    {
        const float DriftSpeed = 1.6f;
        const float FlockHeight = 24f, FlockRadius = 34f, FlockRate = 0.11f;
        const float FallTop = 2.1f, FallBottom = -2.7f, FallRate = 0.55f;

        Vector3 water;
        float reach;
        readonly List<Transform> logs = new(), birds = new(), streaks = new();
        Transform foam;
        Vector3 foamScale;

        public void Begin(Vector3 waterMiddle, float riverHalfLength, List<Transform> driftLogs, List<Transform> flock, List<Transform> fallStreaks, Transform foamPool)
        {
            water = waterMiddle;
            reach = riverHalfLength;
            logs.AddRange(driftLogs);
            birds.AddRange(flock);
            streaks.AddRange(fallStreaks);
            foam = foamPool;
            foamScale = foamPool.localScale;
        }

        void Update()
        {
            float now = Time.time;
            for (int i = 0; i < logs.Count; i++)
            {
                // From the falls to the cave, one after the other, each in its own part of the channel.
                float span = reach * 2f;
                float travelled = Mathf.Repeat(now * DriftSpeed + i * span / logs.Count, span);
                float x = (i - 1) * 1.1f;
                logs[i].position = water + new Vector3(x, -0.12f + Mathf.Sin(now * 1.3f + i) * 0.02f, reach - travelled);
                logs[i].rotation = Quaternion.Euler(0f, 8f * (i - 1) + Mathf.Sin(now * 0.35f + i * 2f) * 7f, Mathf.Sin(now * 0.8f + i) * 3f);
            }
            for (int i = 0; i < birds.Count; i++)
            {
                float a = now * FlockRate + i * 0.32f;
                float r = FlockRadius + (i % 3) * 3f;
                Vector3 at = water + new Vector3(Mathf.Cos(a) * r, 3.05f + FlockHeight + Mathf.Sin(now * 0.4f + i) * 1.5f, Mathf.Sin(a) * r * 0.75f);
                Vector3 step = new(-Mathf.Sin(a), 0f, Mathf.Cos(a) * 0.75f);
                birds[i].SetPositionAndRotation(at, Quaternion.LookRotation(step, Vector3.up));
            }
            for (int i = 0; i < streaks.Count; i++)
            {
                float t = Mathf.Repeat(now * FallRate + i * 0.37f, 1f);
                Vector3 p = streaks[i].position;
                p.x = water.x + (i - 2.5f) * 0.62f;
                p.y = water.y + 3.05f + Mathf.Lerp(FallTop, FallBottom, t * t);
                streaks[i].position = p;
            }
            if (foam)
            {
                float swell = 1f + Mathf.Sin(now * 2.1f) * 0.05f;
                foam.localScale = new Vector3(foamScale.x * swell, foamScale.y, foamScale.z * (2f - swell));
            }
        }
    }
}
