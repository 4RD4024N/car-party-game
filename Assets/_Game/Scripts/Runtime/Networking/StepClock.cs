using System;

namespace CarParty.Networking
{
    /// <summary>Real time as physics steps see it: moves one step at a time and leans toward the readings, so the proxy lead does not stutter</summary>
    public sealed class StepClock
    {
        /// <summary>Seconds off from which it takes the real time at once: a hitch longer than the steps made up for.</summary>
        public const double Snap = 0.1;
        // share of the difference taken back each step (about a second to close)
        const double Lean = 0.02;

        bool running;
        double time;

        /// <summary>Call once every physics step: <paramref name="real"/> the real time now, <paramref name="step"/> the real seconds one step stands for.</summary>
        public double Step(double real, double step)
        {
            time += step;
            double off = real - time;
            if (!running || Math.Abs(off) > Snap) time = real;
            else time += off * Lean;
            running = true;
            return time;
        }

        public void Reset() => running = false;
    }
}
