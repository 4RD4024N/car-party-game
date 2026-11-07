using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Saat Kulesi's clockwork (<see cref="StuntClockTrack"/>): turns the gears and the clock's hands from the server's
    /// clock, so they stand alike on every machine, and hides the whole set while the camera is at another map (all the
    /// stunt tracks stand in the sky at once, and the clock wall would show over the neighbours).
    /// </summary>
    public class StuntClockDriver : MonoBehaviour
    {
        /// <summary>The time the clock's moving parts go by: the server's, or the local one offline.</summary>
        public static double Now
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network && network.IsListening ? network.ServerTime.FixedTime : Time.timeAsDouble;
            }
        }

        readonly struct Spinning
        {
            public readonly Transform transform;
            public readonly Quaternion rest;
            public readonly Vector3 axis;
            public readonly float rate, phase;

            public Spinning(Transform transform, Vector3 axis, float rate, float phase)
            {
                this.transform = transform;
                rest = transform.rotation;
                this.axis = axis;
                this.rate = rate;
                this.phase = phase;
            }
        }

        readonly List<Spinning> spinning = new();
        Transform decor;
        float reach;

        /// <summary><paramref name="set"/> shows while the camera is within <paramref name="metres"/> of here.</summary>
        public void Configure(Transform set, float metres)
        {
            decor = set;
            reach = metres;
        }

        /// <summary>Turns <paramref name="part"/> about <paramref name="axis"/> (world), from where it stands now, by <paramref name="rate"/> degrees a second.</summary>
        public void Spin(Transform part, Vector3 axis, float rate, float phase) => spinning.Add(new Spinning(part, axis, rate, phase));

        void Update()
        {
            if (!decor) return;
            var cam = Camera.main;
            bool near = !cam || (cam.transform.position - transform.position).sqrMagnitude < reach * reach;
            if (decor.gameObject.activeSelf != near) decor.gameObject.SetActive(near);
            if (!near) return;
            double now = Now;
            foreach (var s in spinning)
            {
                if (!s.transform) continue;
                float angle = (float)((now * s.rate + s.phase) % 360.0);
                s.transform.rotation = Quaternion.AngleAxis(angle, s.axis) * s.rest;
            }
        }
    }
}
