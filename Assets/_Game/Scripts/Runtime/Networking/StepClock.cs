using System;

namespace CarParty.Networking
{
    /// <summary>
    /// Real time as the physics steps see it. Steps run in bunches once a frame, so the real time read in them comes 17, then
    /// 33 ms apart (or 0 for two in one frame) while each step moves everything by the same 20 ms: a proxy led by that reading
    /// was pushed back and forth every step and stuttered. This clock moves one step at a time and leans slowly toward the
    /// readings, so on average it is the real time.
    /// </summary>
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
