using System.Collections.Generic;
using CarParty.Audio;
using CarParty.Core;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// What moves on the İstanbul map by itself: the two trams and the ferries out at sea. A tram is a kinematic body:
    /// it shoves what stands on its rails aside and nothing stops it; it is no player and no <see cref="TrafficCar"/>, so a
    /// police car touching it neither catches anyone nor earns the wrong-car penalty.
    /// </summary>
    public sealed class TrafficIstMotion : MonoBehaviour
    {
        const float TramHeight = 3.9f;

        sealed class Tram
        {
            public TrafficIstTramLine line;
            public Rigidbody body;
            public float lastBell;
        }

        sealed class Ferry
        {
            public Transform transform;
            public Vector3 from, to;
            public float seconds, phase;
        }

        readonly List<Tram> trams = new();
        readonly List<Ferry> ferries = new();
        Vector3 center;
        readonly List<Vector3> crossings = new();

        public void Setup(Vector3 cityCenter)
        {
            center = cityCenter;
            for (int j = 2; j <= 6; j++) crossings.Add(center + TrafficIstLayout.Lattice(TrafficIstLayout.AvenueColumn, j));
        }

        public void AddTram(TrafficIstTramLine line, Rigidbody body)
        {
            var tram = new Tram { line = line, body = body };
            trams.Add(tram);
            Place(tram, Clock, true);
        }

        public void AddFerry(Transform ferry, Vector3 from, Vector3 to, float seconds, float phase) =>
            ferries.Add(new Ferry { transform = ferry, from = from, to = to, seconds = seconds, phase = phase });

        /// <summary>The same on every machine (the network's clock; before there is one, the local one).</summary>
        public static double Clock => NetworkManager.Singleton && NetworkManager.Singleton.IsListening
            ? NetworkManager.Singleton.ServerTime.Time
            : Time.timeAsDouble;

        void Place(Tram tram, double time, bool teleport)
        {
            float s = tram.line.At(time, out int heading);
            Vector3 a = tram.line.Point(s - 5f), b = tram.line.Point(s + 5f), p = tram.line.Point(s);
            // Always pointing up the avenue: the car has a cab at both ends.
            var rotation = Quaternion.LookRotation((b - a).normalized);
            Vector3 world = center + p + rotation * Vector3.up * (TramHeight * 0.5f);
            if (teleport)
            {
                tram.body.position = world;
                tram.body.rotation = rotation;
                tram.body.transform.SetPositionAndRotation(world, rotation);
                return;
            }
            tram.body.MovePosition(world);
            tram.body.MoveRotation(rotation);
            // The bell, coming up to a crossing.
            if (heading == 0 || Time.time - tram.lastBell < 7f) return;
            foreach (var crossing in crossings)
            {
                Vector3 d = crossing - world;
                d.y = 0f;
                if (d.sqrMagnitude > 28f * 28f || Vector3.Dot(d, rotation * Vector3.forward * heading) < 0f) continue;
                tram.lastBell = Time.time;
                SoundBank.PlayAt(SoundBank.Horn, world, 0.5f * GameSettings.CarVolume);
                break;
            }
        }

        void FixedUpdate()
        {
            double time = Clock;
            foreach (var tram in trams)
                if (tram.body) Place(tram, time, false);
        }

        void Update()
        {
            foreach (var ferry in ferries)
            {
                if (!ferry.transform) continue;
                float t = Mathf.Repeat(Time.time / ferry.seconds + ferry.phase, 1f);
                // Over and back: a slow turn at each end is out of sight in the haze.
                bool back = t > 0.5f;
                float u = back ? (1f - t) * 2f : t * 2f;
                ferry.transform.position = Vector3.Lerp(ferry.from, ferry.to, u);
                Vector3 run = ferry.to - ferry.from;
                ferry.transform.rotation = Quaternion.LookRotation(back ? -run : run);
            }
        }

        /// <summary>Host: points along each tram now, for the street cars to keep clear of (see TrafficSim's obstacles).</summary>
        public void AddObstacles(List<Vector3> obstacles, List<bool> isPlayer)
        {
            double time = Clock;
            foreach (var tram in trams)
            {
                float s = tram.line.At(time, out _);
                for (int k = -2; k <= 2; k++)
                {
                    obstacles.Add(center + tram.line.Point(s + k * 3f));
                    isPlayer.Add(false);
                }
            }
        }
    }
}
