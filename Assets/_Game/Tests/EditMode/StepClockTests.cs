using System;
using CarParty.Networking;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class StepClockTests
    {
        const double Dt = 0.02;

        // physics steps as Unity runs them: once a frame, as many as fit; step gets the real time they run at
        static void Run(double fps, double seconds, Action<double> step)
        {
            double real = 5.0, done = 5.0;
            while (real < 5.0 + seconds)
            {
                real += 1.0 / fps;
                while (done + Dt <= real)
                {
                    done += Dt;
                    step(real);
                }
            }
        }

        [Test]
        public void StepsEvenlyAtAnyFrameRate([Values(25, 40, 60, 90, 144)] int fps)
        {
            var clock = new StepClock();
            double last = 0.0, worst = 0.0, off = 0.0;
            int steps = 0;
            Run(fps, 10.0, real =>
            {
                double now = clock.Step(real, Dt);
                if (++steps > 200)
                {
                    worst = Math.Max(worst, Math.Abs(now - last - Dt));
                    off = Math.Max(off, Math.Abs(real - now));
                }
                last = now;
            });
            // 1 ms: 3 cm at 30 m/s, before ProxyLead smooths it; the plain real time is up to a frame off
            Assert.That(worst, Is.LessThan(0.001));
            Assert.That(off, Is.LessThan(0.045));
        }

        // what a proxy does with the time (ProxyLead.Show): its own speed plus a share of the way to the goal
        [Test]
        public void ProxyKeepsItsSpeed([Values(40, 60, 144)] int fps)
        {
            const double speed = 30.0;
            double share = 1.0 - Math.Exp(-Dt / 0.1);
            double Wobble(Func<double, double> clock)
            {
                double shown = 5.0 * speed, worst = 0.0;
                int steps = 0;
                Run(fps, 10.0, real =>
                {
                    double before = shown;
                    shown += speed * Dt;
                    shown += (clock(real) * speed - shown) * share;
                    if (++steps > 200) worst = Math.Max(worst, Math.Abs((shown - before) / Dt - speed));
                });
                return worst;
            }
            var steady = new StepClock();
            double plain = Wobble(real => real), stepped = Wobble(real => steady.Step(real, Dt));
            Assert.That(stepped, Is.LessThan(0.3));
            Assert.That(stepped, Is.LessThan(plain * 0.2));
        }

        [Test]
        public void TakesTheRealTimeAfterALongHitch()
        {
            var clock = new StepClock();
            double real = 1.0;
            for (int i = 0; i < 50; i++) clock.Step(real += Dt, Dt);
            real += 0.5;
            Assert.That(clock.Step(real, Dt), Is.EqualTo(real).Within(1e-9));
        }

        [Test]
        public void StartsAtTheRealTimeAgainAfterAReset()
        {
            var clock = new StepClock();
            clock.Step(1.0, Dt);
            clock.Reset();
            Assert.That(clock.Step(1.05, Dt), Is.EqualTo(1.05).Within(1e-9));
        }
    }
}
