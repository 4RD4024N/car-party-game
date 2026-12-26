using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;

namespace CarParty.TrackGen
{
    /// <summary>Times the steps of a map's build: each is a profiler marker ("Map build: ...", so PerfLog names what a load froze on) and a line in <see cref="Steps"/>.</summary>
    public static class BuildClock
    {
        public const string Prefix = "Map build: ";

        static readonly Dictionary<string, ProfilerMarker> Markers = new();

        /// <summary>Set on a thread that works a map out ahead (<see cref="MapAhead"/>): its steps freeze nothing and are not timed.</summary>
        [ThreadStatic] internal static bool Quiet;

        /// <summary>Name and ms of every step since <see cref="Clear"/>, nested ones too.</summary>
        public static readonly List<(string step, double ms)> Steps = new();

        public static void Clear() => Steps.Clear();

        /// <summary>Main thread only: <c>using (BuildClock.Step("Rain")) ...</c></summary>
        public static Span Step(string name)
        {
            if (Quiet) return default;
            if (!Markers.TryGetValue(name, out var marker)) Markers[name] = marker = new ProfilerMarker(Prefix + name);
            return new Span(name, marker);
        }

        public readonly struct Span : IDisposable
        {
            readonly string name;
            readonly ProfilerMarker marker;
            readonly long from;

            public Span(string name, ProfilerMarker marker)
            {
                this.name = name;
                this.marker = marker;
                marker.Begin();
                from = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                if (name == null) return;
                Steps.Add((name, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency));
                marker.End();
            }
        }
    }
}
