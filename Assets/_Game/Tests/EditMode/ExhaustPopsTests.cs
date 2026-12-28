using System.Collections.Generic;
using CarParty.Cars;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class ExhaustPopsTests
    {
        const float Dt = 1f / 60f;

        static ExhaustPops.Moment At(float rpm, float gas, int gear = 3, bool limiting = false, bool boosting = false) =>
            new() { rpm = rpm, gas = gas, gear = gear, limiting = limiting, boosting = boosting };

        static List<float> Run(ExhaustPops pops, ExhaustPops.Moment moment, float seconds, float dt = Dt)
        {
            var bangs = new List<float>();
            for (float t = 0f; t < seconds; t += dt)
            {
                float bang = pops.Step(moment, dt);
                Assert.That(bang, Is.InRange(0f, 1f));
                if (bang > 0f) bangs.Add(bang);
            }
            return bangs;
        }

        // bangs of many engines (seeds) after three seconds flat out, then `then`
        static float Average(EngineSound engine, bool turbo, ExhaustPops.Moment then, float seconds, float before = 0.88f)
        {
            int total = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var pops = new ExhaustPops(engine, turbo, seed);
                Assert.IsEmpty(Run(pops, At(before, 1f), 3f), "steady on the gas is silent");
                total += Run(pops, then, seconds).Count;
            }
            return total / 200f;
        }

        [Test]
        public void Letting_go_at_high_revs_crackles_briefly()
        {
            Assert.That(Average(EngineSound.Sport, true, At(0.7f, 0f), 2f), Is.InRange(1.5f, 4f));
        }

        [Test]
        public void Letting_go_at_low_revs_or_with_a_cold_engine_is_silent()
        {
            Assert.AreEqual(0f, Average(EngineSound.V10, true, At(0.45f, 0f), 2f, before: 0.5f));
            for (int seed = 0; seed < 50; seed++)
            {
                var pops = new ExhaustPops(EngineSound.V10, true, seed);
                Run(pops, At(0.9f, 1f), 0.3f);
                Assert.IsEmpty(Run(pops, At(0.85f, 0f), 2f), "barely on the gas");
            }
        }

        [Test]
        public void A_gear_change_bangs_only_now_and_then()
        {
            int bangs = 0, down = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var pops = new ExhaustPops(EngineSound.V10, true, seed);
                for (int gear = 1; gear <= 6; gear++)
                {
                    bangs += Run(pops, At(0.95f, 1f, gear), 1.5f).Count;
                    Assert.IsEmpty(Run(pops, At(0.99f, 1f, gear, limiting: true), 0.55f), "a slide sits on the limiter before the change");
                }
                Run(pops, At(0.95f, 1f, 6), 1f);

                pops = new ExhaustPops(EngineSound.V10, true, seed);
                Run(pops, At(0.8f, 1f, 5), 3f);
                Run(pops, At(0.7f, 0.3f, 5), 0.6f);
                for (int gear = 4; gear >= 2; gear--) down += Run(pops, At(0.65f, 0f, gear), 0.4f).Count;
                Assert.IsEmpty(Run(pops, At(0.35f, 0f, 1), 0.4f), "low revs");
            }
            Assert.That(bangs / 200f, Is.InRange(0.4f, 1.2f), "of five changes in a run through the gears");
            Assert.That(down / 200f, Is.InRange(0.2f, 0.7f), "of three on the way down");
        }

        [Test]
        public void Tapping_the_gas_does_not_bang_every_time()
        {
            var pops = new ExhaustPops(EngineSound.V10, true, 5);
            Run(pops, At(0.9f, 1f), 3f);
            int bangs = 0;
            for (int i = 0; i < 40; i++) // 20 s of tapping
            {
                bangs += Run(pops, At(0.85f, 0f), 0.25f).Count;
                bangs += Run(pops, At(0.85f, 1f), 0.25f).Count;
            }
            Assert.Less(bangs, 25);
        }

        [Test]
        public void The_nitro_going_out_bangs_hard()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var pops = new ExhaustPops(EngineSound.Standard, false, seed);
                Assert.IsEmpty(Run(pops, At(0.8f, 1f, boosting: true), 1.5f), "the nitro's own flame is burning");
                var bangs = Run(pops, At(0.8f, 1f), 1f);
                Assert.That(bangs.Count, Is.InRange(1, 2));
                Assert.AreEqual(1f, bangs[0]);
                Run(pops, At(0.8f, 1f, boosting: true), 0.2f);
                Assert.IsEmpty(Run(pops, At(0.8f, 1f), 1f), "a dab of nitro");
            }
        }

        [Test]
        public void Held_on_the_limiter_it_bangs_now_and_then()
        {
            var pops = new ExhaustPops(EngineSound.Sport, true, 3);
            Assert.That(Run(pops, At(0.99f, 1f, limiting: true), 12f).Count, Is.InRange(5, 25));
        }

        [Test]
        public void Electric_never_and_diesel_seldom()
        {
            Assert.AreEqual(0f, Average(EngineSound.Electric, false, At(0.7f, 0f), 2f));
            var electric = new ExhaustPops(EngineSound.Electric, false);
            Run(electric, At(0.8f, 1f, boosting: true), 2f);
            Assert.IsEmpty(Run(electric, At(0.8f, 0f), 2f));
            Assert.Less(Average(EngineSound.Diesel, false, At(0.7f, 0f), 2f), 0.5f * Average(EngineSound.Standard, false, At(0.7f, 0f), 2f));
        }

        [Test]
        public void Slow_and_fast_machines_hear_about_the_same()
        {
            foreach (float dt in new[] { 1f / 30f, 1f / 144f })
            {
                int total = 0;
                for (int seed = 0; seed < 200; seed++)
                {
                    var pops = new ExhaustPops(EngineSound.Sport, false, seed);
                    Run(pops, At(0.88f, 1f), 3f, dt);
                    total += Run(pops, At(0.7f, 0f), 2f, dt).Count;
                }
                Assert.That(total / 200f, Is.InRange(1.2f, 3.5f));
            }
        }
    }
}
