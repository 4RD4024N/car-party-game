using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// One track of the İstanbul map's tramway and where a tram is on it at any moment: a tram shuttles up and down its
    /// own track (driving from either end, as the old ones do), slowing into every stop and waiting there. All of it
    /// follows from the clock, so every machine shows the same tram without a word sent.
    /// </summary>
    public sealed class TrafficIstTramLine
    {
        const float Cruise = 9f, Pull = 1.2f, Dwell = 6f;

        readonly List<Vector3> points;
        readonly float[] along;
        readonly List<float> stops = new();
        readonly float[] legTime;
        readonly float cycle, phase;

        public float Length { get; }
        public IReadOnlyList<float> Stops => stops;

        public TrafficIstTramLine(int side, float phaseOfCycle)
        {
            points = TrafficIstLayout.TrackLine(side, TrafficIstLayout.TerminusBack);
            along = new float[points.Count];
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 d = points[i] - points[i - 1];
                d.y = 0f;
                along[i] = along[i - 1] + d.magnitude;
            }
            Length = along[along.Length - 1];
            stops.Add(0f);
            // Points 1 and on are the crossings, so a stretch starts at its own number; the terminus is the line's end.
            foreach (int stretch in TrafficIstLayout.StopStretches)
                if (stretch != TrafficIstLayout.TerminusStretch) stops.Add(along[stretch] + TrafficIstLayout.StopAlong(stretch));
            stops.Add(Length);
            legTime = new float[stops.Count - 1];
            float total = 0f;
            for (int i = 0; i < legTime.Length; i++)
            {
                legTime[i] = (stops[i + 1] - stops[i]) / Cruise + Cruise / Pull;
                total += legTime[i] + Dwell;
            }
            cycle = total * 2f;
            phase = phaseOfCycle * cycle;
        }

        // How far along a leg after t seconds: pulling away, cruising, braking into the stop.
        static float LegDistance(float t, float distance, float time)
        {
            float ramp = Cruise / Pull;
            if (t < ramp) return 0.5f * Pull * t * t;
            if (t < time - ramp) return 0.5f * Pull * ramp * ramp + Cruise * (t - ramp);
            float left = Mathf.Max(0f, time - t);
            return distance - 0.5f * Pull * left * left;
        }

        /// <summary>Distance along the track at this clock time, and its speed sign now (0 standing at a stop).</summary>
        public float At(double time, out int heading)
        {
            float t = (float)((time + phase) % cycle);
            if (t < 0f) t += cycle;
            int legs = legTime.Length;
            for (int leg = 0; leg < legs; leg++)
            {
                if (t < legTime[leg])
                {
                    heading = 1;
                    return stops[leg] + LegDistance(t, stops[leg + 1] - stops[leg], legTime[leg]);
                }
                t -= legTime[leg];
                if (t < Dwell)
                {
                    heading = 0;
                    return stops[leg + 1];
                }
                t -= Dwell;
            }
            for (int leg = legs - 1; leg >= 0; leg--)
            {
                if (t < legTime[leg])
                {
                    heading = -1;
                    return stops[leg + 1] - LegDistance(t, stops[leg + 1] - stops[leg], legTime[leg]);
                }
                t -= legTime[leg];
                if (t < Dwell)
                {
                    heading = 0;
                    return stops[leg];
                }
                t -= Dwell;
            }
            heading = 0;
            return 0f;
        }

        /// <summary>The rail's point at a distance along (a little past the ends: straight on), from the city's centre.</summary>
        public Vector3 Point(float s)
        {
            int n = points.Count;
            int k = 1;
            while (k < n - 1 && along[k] < s) k++;
            float span = Mathf.Max(0.01f, along[k] - along[k - 1]);
            Vector3 p = points[k - 1] + (points[k] - points[k - 1]) * ((s - along[k - 1]) / span);
            p.y = TrafficIstLayout.CarY(p.x, p.z);
            return p;
        }
    }
}
