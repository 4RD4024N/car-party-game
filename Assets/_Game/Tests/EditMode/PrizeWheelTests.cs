using System.Linq;
using CarParty.Modes;
using CarParty.Players;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class PrizeWheelTests
    {
        static float Kmh(float v) => v / 3.6f;

        [Test]
        public void Harder_hits_turn_it_further_but_not_for_ever()
        {
            float turns = 0f;
            for (float v = 10f; v <= 140f; v += 10f)
            {
                Assert.That(WheelSpin.Turns(Kmh(v)), Is.GreaterThan(turns));
                turns = WheelSpin.Turns(Kmh(v));
            }
            Assert.That(WheelSpin.Turns(Kmh(200f)), Is.EqualTo(turns).Within(1e-3f));
            Assert.That(WheelSpin.Seconds(Kmh(200f)), Is.LessThanOrEqualTo(10f));
            Assert.That(WheelSpin.Seconds(Kmh(10f)), Is.GreaterThan(3f));
        }

        [Test]
        public void It_stops_on_the_slice_drawn()
        {
            foreach (int slices in new[] { 3, 10, 42 })
                for (int slice = 0; slice < slices; slice++)
                    foreach (float from in new[] { 0f, 77f, 359f })
                        foreach (float within in new[] { -1f, 0f, 1f })
                            foreach (float v in new[] { 10f, 60f, 200f })
                            {
                                float stop = WheelSpin.Stop(from, Kmh(v), slice, slices, within), seconds = WheelSpin.Seconds(Kmh(v));
                                Assert.AreEqual(slice, WheelSpin.SliceAt(WheelSpin.At(from, stop, seconds, seconds), slices));
                                float turns = (stop - from) / 360f - WheelSpin.Turns(Kmh(v));
                                Assert.That(turns, Is.InRange(-1e-3f, 1.001f));
                            }
        }

        [Test]
        public void It_only_slows_down()
        {
            float stop = WheelSpin.Stop(0f, 30f, 4, 10, 0f), last = float.MaxValue;
            for (float t = 0.1f; t < 9f; t += 0.1f)
            {
                float moved = WheelSpin.At(0f, stop, 9f, t) - WheelSpin.At(0f, stop, 9f, t - 0.1f);
                Assert.That(moved, Is.InRange(0f, last));
                last = moved + 0.01f;
            }
        }

        [Test]
        public void A_turn_for_each_level_reached()
        {
            Assert.AreEqual(0, WheelTickets.TurnsLeft(1, 0));
            Assert.AreEqual(1, WheelTickets.TurnsLeft(2, 0));
            Assert.AreEqual(3, WheelTickets.TurnsLeft(6, 2));
            Assert.AreEqual(0, WheelTickets.TurnsLeft(3, 5));
        }

        [Test]
        public void The_wheel_knows_every_car_and_can_give_the_ones_it_names()
        {
            var cars = PrizeWheelLook.Instance.cars;
            Assert.IsTrue(cars);
            var open = Enumerable.Range(0, cars.Count).Where(cars.IsSelectable).Select(i => cars[i].displayName).ToArray();
            CollectionAssert.IsSubsetOf(WheelTickets.Cars, open);
        }

        [Test]
        public void Every_prize_is_another_car()
        {
            Assert.That(WheelTickets.Cars.Length, Is.GreaterThan(2));
            Assert.AreEqual(WheelTickets.Cars.Length, WheelTickets.Cars.Distinct().Count());
        }

        [Test]
        public void Cars_the_levels_had_opened_are_kept_and_cost_no_more_than_the_turns_there_were()
        {
            Assert.AreEqual(0, WheelTickets.HadAt(1));
            Assert.AreEqual(4, WheelTickets.HadAt(7));
            Assert.AreEqual(WheelTickets.Cars.Length, WheelTickets.HadAt(Progression.MaxLevel));
            for (int level = 1; level <= Progression.MaxLevel; level++) Assert.That(WheelTickets.HadAt(level), Is.LessThanOrEqualTo(level - 1));
        }
    }
}
