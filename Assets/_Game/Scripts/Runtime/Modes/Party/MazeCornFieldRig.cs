using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Mısır Tarlası's small motions, each machine on its own clock (nothing here touches a car): the scarecrows rocking in
    /// the wind, and the crows circling over the clearings, flapping and gliding.
    /// </summary>
    public sealed class MazeCornFieldRig : MonoBehaviour
    {
        /// <summary>The crow's body and its wings at rest, as boxes (see MazeCornField.py).</summary>
        public static readonly Vector3 CrowBody = new(0.44f, 0.48f, 1.7f), CrowWings = new(2.4f, 0.53f, 0.73f);

        // The wings are flapped by height: their roots stay at this point of the body, the tips rise and fall.
        const float WingRoot = 0.04f, WingLow = 0.08f, WingHigh = 0.62f, FlapRate = 9f;
        const float SwayRate = 1.1f, SwayDegrees = 2.6f;
        const float BobHeight = 0.22f, BankDegrees = 14f;

        readonly List<(Transform pivot, float phase)> scarecrows = new();
        readonly List<(Transform root, Transform wings, Vector3 middle, float height, float orbit, float speed, float phase)> crows = new();

        /// <summary>A scarecrow to rock about the foot of its <paramref name="pivot"/>.</summary>
        public void AddSway(Transform pivot)
        {
            Fx.SurfaceLibrary.AttachToObject(pivot.gameObject);
            scarecrows.Add((pivot, pivot.position.x * 0.13f + pivot.position.z * 0.07f));
        }

        /// <summary>A crow, to circle <paramref name="middle"/> (speed in radians a second, its sign the way round).</summary>
        public void AddCrow((Transform root, Transform wings) crow, Vector3 middle, float height, float orbit, float speed, float phase)
        {
            Fx.SurfaceLibrary.AttachToObject(crow.root.gameObject);
            crows.Add((crow.root, crow.wings, middle, height, orbit, speed, phase));
        }

        void Update()
        {
            float now = Time.time;
            foreach (var (pivot, phase) in scarecrows)
            {
                if (!pivot) continue;
                float t = now * SwayRate + phase;
                pivot.localRotation = Quaternion.Euler(Mathf.Sin(t) * SwayDegrees, 0f, Mathf.Sin(t * 0.63f + 1f) * SwayDegrees * 1.3f);
            }
            foreach (var (root, wings, middle, height, orbit, speed, phase) in crows)
            {
                if (!root) continue;
                float angle = now * speed + phase;
                root.position = middle + new Vector3(Mathf.Cos(angle) * orbit, height + Mathf.Sin(angle * 2.3f) * BobHeight, Mathf.Sin(angle) * orbit);
                float round = Mathf.Sign(speed);
                root.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle) * round, 0f, Mathf.Cos(angle) * round))
                                * Quaternion.Euler(0f, 0f, -round * BankDegrees);
                // Flaps for a while, then a glide with the wings held up a little.
                float beat = Mathf.Sin(angle * 0.9f) > -0.2f ? 0.5f + 0.5f * Mathf.Sin(now * FlapRate + phase) : 0.45f;
                float high = Mathf.Lerp(WingLow, WingHigh, beat);
                wings.localScale = new Vector3(CrowWings.x, high, CrowWings.z);
                wings.localPosition = new Vector3(0f, WingRoot + high * 0.5f, 0f);
            }
        }
    }
}
