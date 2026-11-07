using System;
using System.Collections.Generic;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The football beach's (Map_Football_Beach, "Plaj Kupası") life, all visual and on every machine alike (the server
    /// clock, <see cref="PortClock"/>): gulls circling over the pitch and the bay, beach balls and buoys bobbing on the
    /// sea, and the tide. In a football round's last minute, while the goals narrow (<see cref="FootballMode.NarrowFrom"/>),
    /// the sea rises and its foam line and the wet sand creep up the shore toward the boards; when the round is over the
    /// water goes back out. Nothing here has a collider. Set up by PrototypeBuilder.BuildFootballBeach.
    /// </summary>
    public class FootballBeachAmbience : MonoBehaviour
    {
        [Serializable]
        public struct Gull
        {
            public Transform body;
            [Tooltip("The circle's centre, in the gull's parent's space.")]
            public Vector3 centre;
            public float radius, height, speed, phase;
        }

        [Serializable]
        public struct Floater
        {
            public Transform body;
            public Vector3 rest;
            public Quaternion restRotation;
            [Tooltip("Bob up and down (m), spin about the vertical (deg/s), rock (deg).")]
            public float bob, spin, rock, phase;
        }

        [Serializable]
        public struct TideMover
        {
            public Transform body;
            public Vector3 rest;
            [Tooltip("Where it goes at full tide, besides up by the rise (in its parent's space): inland along the shore.")]
            public Vector3 run;
        }

        [SerializeField] List<Gull> gulls = new();
        [SerializeField] List<Floater> floaters = new();
        [SerializeField] List<TideMover> tideMovers = new();
        [Tooltip("How far the sea rises (m) at the end of the round.")]
        [SerializeField] float tideRise = 0.65f;
        [Tooltip("How fast the tide follows the clock (share per second): the water going out after the round.")]
        [SerializeField] float tideRate = 0.08f;

        float tide;

        public float Tide => tide;

        /// <summary>Editor: a gull flying round <paramref name="centre"/> (its parent's space).</summary>
        public void AddGull(Transform body, Vector3 centre, float radius, float height, float speed, float phase) =>
            gulls.Add(new Gull { body = body, centre = centre, radius = radius, height = height, speed = speed, phase = phase });

        /// <summary>Editor: something floating on the sea (rides the tide, bobs, may turn and rock).</summary>
        public void AddFloater(Transform body, float bob, float spin, float rock, float phase) =>
            floaters.Add(new Floater { body = body, rest = body.localPosition, restRotation = body.localRotation, bob = bob, spin = spin, rock = rock, phase = phase });

        /// <summary>Editor: the sea itself, or a line on the shore that moves with it (<paramref name="worldRun"/> inland at full tide).</summary>
        public void AddTideMover(Transform body, Vector3 worldRun) =>
            tideMovers.Add(new TideMover
            {
                body = body, rest = body.localPosition,
                run = body.parent ? body.parent.InverseTransformVector(worldRun) : worldRun,
            });

        public void SetTide(float rise) => tideRise = rise;

        // How far in the tide should be now: 0 until the goals start narrowing, 1 at the final whistle.
        static float TideTarget()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.State != GameState.Playing || gm.Mode is not FootballMode) return 0f;
            return Mathf.Clamp01(1f - gm.RoundTimeRemaining / FootballMode.NarrowFrom);
        }

        void Update()
        {
            float target = TideTarget();
            // In it follows the clock closely (the narrowing is linear); out it ebbs slowly.
            tide = target > tide ? Mathf.MoveTowards(tide, target, Time.deltaTime * 0.5f) : Mathf.MoveTowards(tide, target, Time.deltaTime * tideRate);
            float t = PortClock.Now;
            float swell = Mathf.Sin(t * 0.7f) * 0.04f; // a slow breathing of the whole sea

            foreach (var m in tideMovers)
            {
                if (!m.body) continue;
                var parent = m.body.parent;
                Vector3 up = parent ? parent.InverseTransformDirection(Vector3.up) : Vector3.up;
                m.body.localPosition = m.rest + up * (tideRise * tide + swell) + m.run * tide;
            }

            for (int i = 0; i < floaters.Count; i++)
            {
                var f = floaters[i];
                if (!f.body) continue;
                var parent = f.body.parent;
                Vector3 up = parent ? parent.InverseTransformDirection(Vector3.up) : Vector3.up;
                float s = t + f.phase;
                f.body.localPosition = f.rest + up * (tideRise * tide + swell + Mathf.Sin(s * 1.9f) * f.bob);
                f.body.localRotation = Quaternion.AngleAxis(s * f.spin % 360f, up) *
                                       Quaternion.Euler(Mathf.Sin(s * 1.3f) * f.rock, 0f, Mathf.Cos(s * 1.1f) * f.rock) * f.restRotation;
            }

            foreach (var g in gulls)
            {
                if (!g.body) continue;
                float a = g.phase + t * g.speed / Mathf.Max(g.radius, 1f);
                float dir = Mathf.Sign(g.speed);
                Vector3 p = g.centre + new Vector3(Mathf.Cos(a) * g.radius, g.height + Mathf.Sin(t * 0.45f + g.phase * 3f) * 1.2f, Mathf.Sin(a) * g.radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * dir;
                // Banked into the turn, nose a little up when climbing.
                float climb = Mathf.Cos(t * 0.45f + g.phase * 3f) * 6f;
                g.body.SetLocalPositionAndRotation(p, Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(-climb, 0f, 22f * dir));
            }
        }
    }
}
