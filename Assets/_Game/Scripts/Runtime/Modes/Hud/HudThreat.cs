using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes.Hud
{
    public enum HudThreatLook
    {
        /// <summary>After you: the red arc.</summary>
        Chasing,
        /// <summary>The leader's rocket: a double blue arc, so it is told apart without its colour.</summary>
        Leader,
        /// <summary>Hitting you now (gunfire): a thin, broken orange arc.</summary>
        Hitting,
    }

    /// <summary>Something coming for the local player. The HUD draws it as an arc round the car on the side it comes from (HudCarRing).</summary>
    public struct HudThreat
    {
        /// <summary>From this far (m) to this near the arc grows from its thinnest to its boldest.</summary>
        public const float Far = 120f, Close = 8f;

        public HudIcon Icon;
        public HudThreatLook Look;
        public Vector3 Position;
        /// <summary>0 far off, 1 about to hit.</summary>
        public float Near;
        /// <summary>0 as its beep sounds, 1 just before the next: the arc beats with it.</summary>
        public float Beat;

        /// <summary>A key: what it is, written beside it while it is new; null: by its look.</summary>
        public string Words;

        public static float NearAt(float metres) => 1f - Mathf.InverseLerp(Close, Far, metres);

        /// <summary>Seconds between two beeps: 2 a second far off, 10 about to hit.</summary>
        public static float Interval(float near) => Mathf.Lerp(0.5f, 0.08f, near);

        /// <summary>The beat of a threat that makes no sound of its own (a rival, the lava): steady, whatever its rate does.</summary>
        public struct Pace
        {
            float beat;

            /// <summary>Every frame; at most four a second, it can stay up for a while.</summary>
            public float Step(float near) => beat = Mathf.Repeat(beat + Time.deltaTime / Interval(near * 0.6f), 1f);
        }

        /// <summary>Where it stands round the car as the camera sees it, degrees clockwise: 0 ahead (up the screen), 180 behind.</summary>
        public static float Bearing(Vector3 cameraForward, Vector3 car, Vector3 threat)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(cameraForward, Vector3.up), to = Vector3.ProjectOnPlane(threat - car, Vector3.up);
            if (ahead.sqrMagnitude < 0.0001f || to.sqrMagnitude < 0.0001f) return 180f;
            return Mathf.Repeat(Vector3.SignedAngle(ahead, to, Vector3.up), 360f);
        }

        /// <summary>Only the nearest few stay, nearest first: more arcs than that say nothing.</summary>
        public static void KeepNearest(List<HudThreat> threats, int most)
        {
            threats.Sort((a, b) => b.Near.CompareTo(a.Near));
            if (threats.Count > most) threats.RemoveRange(most, threats.Count - most);
        }
    }
}
