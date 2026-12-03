using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Turtle-style centre line builder ("350 m straight, 90° right of radius 30"). Points go along straights and every
    /// 30° or less round arcs so straights stay straight and arcs round. Heading is degrees clockwise from +z; positive arcs turn right.
    /// </summary>
    public class TrackSketch
    {
        const float MaxStraightGap = 60f;
        const float MaxArcStep = 30f;

        readonly List<TrackControlPoint> points = new();
        Vector3 position;
        float heading;
        readonly float halfWidth;

        public Vector3 Position => position;
        public float Heading => heading;

        public TrackSketch(Vector3 start, float heading = 0f, float halfWidth = 6f)
        {
            position = start;
            this.heading = heading;
            this.halfWidth = halfWidth;
            points.Add(new TrackControlPoint(start, halfWidth));
        }

        Vector3 Forward => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

        public TrackSketch Straight(float length, float rise = 0f)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / MaxStraightGap));
            for (int i = 0; i < steps; i++)
            {
                position += Forward * (length / steps) + Vector3.up * (rise / steps);
                points.Add(new TrackControlPoint(position, halfWidth));
            }
            return this;
        }

        /// <summary>A circular bend; positive degrees turn right. Positive bank lowers the right edge, so it leans a right-hander.</summary>
        public TrackSketch Arc(float radius, float degrees, float rise = 0f, float bank = 0f)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(degrees) / MaxArcStep));
            float turn = degrees / steps;
            float chord = 2f * radius * Mathf.Sin(Mathf.Abs(turn) * 0.5f * Mathf.Deg2Rad);
            for (int i = 0; i < steps; i++)
            {
                // chord along the mid-piece heading lands exactly on the circle
                heading += turn * 0.5f;
                position += Forward * chord + Vector3.up * (rise / steps);
                heading += turn * 0.5f;
                points.Add(new TrackControlPoint(position, halfWidth, bank));
            }
            return this;
        }

        public List<TrackControlPoint> Build(bool closed)
        {
            var result = new List<TrackControlPoint>(points.Count);
            foreach (var p in points) result.Add(p.Clone());
            if (closed && result.Count > 2 && Vector3.Distance(result[0].position, result[^1].position) < 1f)
                result.RemoveAt(result.Count - 1);
            return result;
        }
    }
}
