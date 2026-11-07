using System.Collections.Generic;
using CarParty.Cars;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The wind in a gap of <see cref="StuntWindTrack"/>: a box of air that pushes the cars flying through it (never one on
    /// its wheels). A crosswind comes in gusts on the server's clock, this way and then that, windsocks and streaks showing
    /// it; an updraft blows steadily, and only up to a speed, so a slow car (longer in it) gains more than a fast one.
    /// Every machine pushes the cars it simulates itself, as <see cref="StuntBoostPad"/> does, so nothing of it is networked.
    /// </summary>
    public class StuntWindGust : MonoBehaviour
    {
        // A full swing of the crosswind: a gust one way in the first half, the other way in the second.
        const float GustPeriod = 9f;
        const float CrossPush = 1.8f;  // m/s²: over a 30 m gap, at the gust's peak, about 5 m of drift by the landing: to the road's edge from its middle, no further
        const float CrossCap = 5f;     // sideways speed it stops adding to

        Vector3 halfSize;
        Vector3 localWind = Vector3.up;
        float push, cap, phase;
        bool gusting;

        Material streakMaterial;
        Color streakColour;
        Transform[] streaks;
        Vector3[] streakFrom;
        float[] streakRate, streakOffset;
        float span;
        readonly List<Transform> socks = new();

        /// <summary>A gusting wind along the box's local <paramref name="windAxis"/>, half a box of <paramref name="half"/>.</summary>
        public void Crosswind(Vector3 half, Vector3 windAxis, float phaseSeconds)
        {
            halfSize = half;
            localWind = windAxis.normalized;
            push = CrossPush;
            cap = CrossCap;
            phase = phaseSeconds;
            gusting = true;
        }

        /// <summary>A steady blow straight up: <paramref name="acceleration"/> m/s², until the car climbs at <paramref name="maxClimb"/>.</summary>
        public void Updraft(Vector3 half, float acceleration, float maxClimb)
        {
            halfSize = half;
            localWind = Vector3.up;
            push = acceleration;
            cap = maxClimb;
            gusting = false;
        }

        /// <summary>Thin bright streaks running through the box with the wind.</summary>
        public void Streaks(int count, Color colour)
        {
            streakColour = colour;
            streakMaterial = ArenaKit.Fade(colour);
            streaks = new Transform[count];
            streakFrom = new Vector3[count];
            streakRate = new float[count];
            streakOffset = new float[count];
            span = Mathf.Abs(Vector3.Dot(localWind, halfSize)) * 2f;
            var random = new System.Random(count * 31 + 7);
            var along = Quaternion.LookRotation(transform.TransformDirection(localWind), Mathf.Abs(localWind.y) > 0.9f ? transform.forward : Vector3.up);
            for (int i = 0; i < count; i++)
            {
                float R() => (float)random.NextDouble() * 2f - 1f;
                float length = 5f + 6f * (float)random.NextDouble();
                var streak = ArenaKit.Box(transform, "Streak", transform.position, new Vector3(0.1f, 0.1f, length), Color.white, along, collider: false);
                var r = streak.GetComponent<Renderer>();
                r.sharedMaterial = streakMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                streaks[i] = streak.transform;
                // The offset across the wind only: the wind runs it along itself.
                Vector3 local = new(R() * halfSize.x, R() * halfSize.y, R() * halfSize.z);
                local -= localWind * Vector3.Dot(local, localWind);
                streakFrom[i] = local;
                streakRate[i] = 0.5f + 0.5f * (float)random.NextDouble();
                streakOffset[i] = (float)random.NextDouble();
            }
        }

        /// <summary>A windsock's pivot (at its mouth, the sock along its +Z) that shows this wind.</summary>
        public void AddSock(Transform pivot) => socks.Add(pivot);

        static double Now
        {
            get
            {
                var network = NetworkManager.Singleton;
                return network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble;
            }
        }

        // How hard it blows now (0 .. 1), and which way along its axis.
        void Wind(double time, out float strength, out float sign)
        {
            sign = 1f;
            strength = 1f;
            if (!gusting) return;
            double t = time + phase;
            double half = GustPeriod * 0.5;
            long swing = (long)System.Math.Floor(t / half);
            float s = Mathf.Sin((float)((t - swing * half) / half) * Mathf.PI);
            strength = s * s;
            sign = swing % 2 == 0 ? 1f : -1f;
        }

        void FixedUpdate()
        {
            Wind(Now, out float strength, out float sign);
            if (strength < 0.01f) return;
            Vector3 wind = transform.TransformDirection(localWind) * sign;
            foreach (var car in CarController.All)
            {
                if (!car || !car.Simulate || !car.IsInWorld || !car.Body) continue;
                if (car.GroundedWheelCount > 0) continue;
                Vector3 local = transform.InverseTransformPoint(car.Body.worldCenterOfMass);
                if (Mathf.Abs(local.x) > halfSize.x || Mathf.Abs(local.y) > halfSize.y || Mathf.Abs(local.z) > halfSize.z) continue;
                if (Vector3.Dot(car.Body.linearVelocity, wind) >= cap) continue;
                car.Body.AddForce(wind * (push * strength), ForceMode.Acceleration);
            }
        }

        void Update()
        {
            double time = Now;
            Wind(time, out float strength, out float sign);
            Vector3 wind = transform.TransformDirection(localWind) * sign;

            if (streaks != null)
            {
                Color colour = streakColour;
                colour.a *= strength;
                ArenaKit.SetColor(streakMaterial, colour);
                if (strength > 0.01f)
                {
                    float run = (float)(time * 0.4 % 1000.0);
                    for (int i = 0; i < streaks.Length; i++)
                    {
                        float p = Mathf.Repeat(run * streakRate[i] + streakOffset[i], 1f);
                        streaks[i].position = transform.TransformPoint(streakFrom[i]) + wind * ((p - 0.5f) * span);
                    }
                }
            }

            for (int i = 0; i < socks.Count; i++)
            {
                var sock = socks[i];
                if (!sock) continue;
                // Hanging limp in the lull, standing out with the gust, and never quite still.
                float flutter = Mathf.Sin((float)(time * 7.0) + i * 2f) * 0.1f * strength + Mathf.Sin((float)(time * 1.3) + i) * 0.06f;
                Vector3 pointing = wind * (0.2f + strength) + Vector3.down * (1f - strength) * 1.4f
                    + Vector3.Cross(Vector3.up, wind) * flutter;
                sock.rotation = Quaternion.LookRotation(pointing.normalized, Mathf.Abs(pointing.normalized.y) > 0.98f ? Vector3.forward : Vector3.up);
            }
        }

        void OnDestroy()
        {
            if (streakMaterial) Destroy(streakMaterial);
        }
    }
}
