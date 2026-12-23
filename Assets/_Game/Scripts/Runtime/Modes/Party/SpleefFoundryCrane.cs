using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The foundry's travelling crane: it carries a full ladle slowly up and down the hall over the floor. Looks only, on each machine's own clock.</summary>
    public sealed class SpleefFoundryCrane : MonoBehaviour
    {
        const float RunSeconds = 74f, CrossSeconds = 47f;
        Transform trolley, ladle;
        Vector3 home;
        Quaternion hung;
        float along, across;

        public void Begin(Transform onBridge, Transform load, float reachAlong, float reachAcross)
        {
            trolley = onBridge;
            ladle = load;
            along = reachAlong;
            across = reachAcross;
            home = transform.position;
            if (ladle) hung = ladle.localRotation;
        }

        void Update()
        {
            if (!trolley) return;
            float run = Time.time * Mathf.PI * 2f / RunSeconds, cross = Time.time * Mathf.PI * 2f / CrossSeconds;
            transform.position = home + Vector3.forward * (Mathf.Sin(run) * along);
            trolley.localPosition = Vector3.right * (Mathf.Sin(cross) * across);
            // the load trails a little behind and swings
            if (ladle) ladle.localRotation = Quaternion.Euler(1.6f * Mathf.Sin(Time.time * 0.9f), 0f, 1.6f * Mathf.Sin(Time.time * 0.75f + 1f)) * hung;
        }
    }
}
