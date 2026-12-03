using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Saat Kulesi's clockwork (<see cref="StuntClockTrack"/>): gears and hands turn from the server clock, and the set hides while the camera is at another map (all stunt tracks stand in the sky at once)</summary>
    public class StuntClockDriver : MonoBehaviour
    {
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

        public void Configure(Transform set, float metres)
        {
            decor = set;
            reach = metres;
        }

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
