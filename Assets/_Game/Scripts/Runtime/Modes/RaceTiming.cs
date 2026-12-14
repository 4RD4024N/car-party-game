using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Any machine: when each car was where along the race, so the gap between two cars is the time the one behind needs to reach
    /// where the other already was. Reads only what every machine has (progress along the road); nothing of it goes over the network.
    /// </summary>
    public class RaceTiming
    {
        const float SwapSettles = 0.5f; // after a swap, for this long (s) a car may still be seen where it was
        const float Standing = 0.6f; // no headway for this long (s): the gap grows with the clock

        sealed class Run
        {
            public readonly List<(float along, float time)> trail = new();
            public int passed = -1;
            public float lapStart = -1f;
            public float heldUntil = float.MinValue;
        }

        readonly Dictionary<NetworkPlayer, Run> runs = new();

        /// <summary>The last look's time: stands still once nobody looks any more (the round's end).</summary>
        public float Now { get; private set; }

        public void Clear() => runs.Clear();

        /// <summary>A look at one car: gates passed and how far along the race it is (gates and the share of the road to the next).</summary>
        public void Observe(NetworkPlayer player, int passed, int gatesPerLap, float along, float now)
        {
            Now = now;
            if (!player || gatesPerLap < 1) return;
            if (!runs.TryGetValue(player, out var run)) runs[player] = run = new Run();
            if (now < run.heldUntil) return;
            // a lap starts at the line; joined in the middle of one, it is not known when
            if (run.passed >= 0 && passed != run.passed && passed > 0 && (passed - 1) % gatesPerLap == 0) run.lapStart = now;
            run.passed = passed;
            if (run.trail.Count == 0 || along > run.trail[^1].along) run.trail.Add((along, now));
        }

        /// <summary>Two cars traded places: each goes on with the other's way so far, its lap too.</summary>
        public void Swap(NetworkPlayer a, NetworkPlayer b)
        {
            if (!a || !b || a == b) return;
            bool hasA = runs.Remove(a, out var ra), hasB = runs.Remove(b, out var rb);
            // the word of it, the gates passed and the move itself reach a machine one by one
            if (hasA) (runs[b] = ra).heldUntil = Now + SwapSettles;
            if (hasB) (runs[a] = rb).heldUntil = Now + SwapSettles;
        }

        /// <summary>Seconds into the lap the car is on; -1 before the first or when not known.</summary>
        public float RunningLap(NetworkPlayer player) =>
            player && runs.TryGetValue(player, out var run) && run.lapStart >= 0f ? Now - run.lapStart : -1f;

        /// <summary>Seconds <paramref name="behind"/> is behind <paramref name="ahead"/>; false while the one ahead was not seen that far back.</summary>
        public bool Gap(NetworkPlayer ahead, NetworkPlayer behind, float finish, out float seconds)
        {
            seconds = 0f;
            if (!ahead || !behind || !runs.TryGetValue(ahead, out var a) || !runs.TryGetValue(behind, out var b)) return false;
            if (a.trail.Count == 0 || b.trail.Count == 0) return false;
            var (along, time) = b.trail[^1];
            if (along < a.trail[0].along || along > a.trail[^1].along) return false;
            // in: the gap at the line stays
            if (along < finish && Now - time > Standing) time = Now;
            seconds = Mathf.Max(0f, time - TimeAt(a.trail, along));
            return true;
        }

        static float TimeAt(List<(float along, float time)> trail, float along)
        {
            int lo = 0, hi = trail.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (trail[mid].along <= along) lo = mid;
                else hi = mid;
            }
            var (a0, t0) = trail[lo];
            var (a1, t1) = trail[hi];
            return a1 > a0 ? Mathf.Lerp(t0, t1, Mathf.InverseLerp(a0, a1, along)) : t0;
        }

        /// <summary>When a car seen at a gate is on its line: a gate counts a few metres before or after it.</summary>
        public static float LineTime(Transform gate, Vector3 position, Vector3 velocity, float now)
        {
            float z = gate.InverseTransformPoint(position).z;
            float speed = Mathf.Max(8f, Vector3.Dot(velocity, gate.forward));
            return now - Mathf.Clamp(z / speed, -0.6f, 0.6f);
        }

        /// <summary>Went over the gate's line the right way round between two looks; <paramref name="share"/>: at which part of the step.</summary>
        public static bool CrossedLine(RaceTrackSet.Track track, int index, Vector3 from, Vector3 to, out float share)
        {
            share = 0f;
            var gate = track.gates[index];
            Vector3 a = gate.InverseTransformPoint(from), b = gate.InverseTransformPoint(to);
            if (a.z >= 0f || b.z < 0f) return false;
            share = a.z / (a.z - b.z);
            return track.IsThroughGate(index, Vector3.Lerp(from, to, share));
        }
    }
}
