using CarParty.Impact;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The endless climb: its legs join up, a place on it is found again, and the lava catches everybody in the end.</summary>
    public class LavaClimbTests
    {
        [Test]
        public void Road_HasNoStepsAnywhere()
        {
            const float step = 0.25f;
            var last = LavaClimbPath.At(-100f);
            for (float s = -100f + step; s < 2600f; s += step)
            {
                var here = LavaClimbPath.At(s);
                foreach (float o in new[] { -LavaClimbPath.HalfWidth(7, s), 0f, LavaClimbPath.HalfWidth(7, s) })
                    Assert.Less((here.At(o) - last.At(o)).magnitude, step * 1.45f, $"at {s} m, {o} m out");
                Assert.Less(Vector3.Angle(here.forward, last.forward), 0.65f);
                Assert.Less(Vector3.Angle(here.up, last.up), 0.6f);
                last = here;
            }
        }

        [Test]
        public void Road_RunsClockwise_AndLeansInOnCorners()
        {
            Assert.Greater(LavaClimbPath.At(0f).forward.x, 0.9f);
            var corner = LavaClimbPath.At((LavaClimbPath.Corner(0).from + LavaClimbPath.Corner(0).to) * 0.5f);
            Assert.Greater(corner.At(LavaClimbPath.HalfWidth(7, 0f)).y, corner.At(-LavaClimbPath.HalfWidth(7, 0f)).y + 1.8f);
            Assert.AreEqual(LavaClimbPath.Lean, Vector3.Angle(corner.outward, Vector3.ProjectOnPlane(corner.outward, Vector3.up)), 0.2f);
        }

        [Test]
        public void Along_FindsEveryPlaceAgain()
        {
            for (float s = -25f; s < 9000f; s += 3.7f)
                foreach (float o in new[] { -6f, 0f, 6f })
                {
                    float found = LavaClimbPath.Along(LavaClimbPath.At(s).At(o, 0.6f), out float outBy);
                    Assert.AreEqual(s, found, 0.5f, $"{o} m out");
                    Assert.AreEqual(o, outBy, 0.35f, $"at {s} m");
                }
        }

        [Test]
        public void OpenEdges_AreAboutAThird_NoneOnTheFirstLap_NeverTwoRunning()
        {
            int open = 0, all = 0;
            for (int seed = 1; seed < 60; seed++)
                for (int n = 0; n < 60; n++)
                {
                    bool here = LavaClimbPath.OpenEdge(seed, n);
                    Assert.AreEqual(here, LavaClimbPath.OpenEdge(seed, n));
                    if (n < LavaClimbPath.LegsPerLap)
                    {
                        Assert.IsFalse(here);
                        continue;
                    }
                    Assert.IsFalse(here && LavaClimbPath.OpenEdge(seed, n - 1));
                    all++;
                    if (here) open++;
                }
            Assert.That(open / (float)all, Is.InRange(0.27f, 0.39f));
        }

        // a car going this fast from the start, with the others round it: when the lava has it, and the most room it ever has after the first half minute
        static (float caught, float room) Chased(float speed, float othersSpeed)
        {
            float level = LavaClimbPath.LavaStart, room = 0f;
            for (float t = 0f; t < 400f; t += 0.1f)
            {
                float car = (24f + speed * t) * LavaClimbPath.Grade, others = (24f + othersSpeed * t) * LavaClimbPath.Grade;
                float rises = LavaClimbPath.LavaSpeed(t, level, Mathf.Max(car, others), others);
                Assert.GreaterOrEqual(rises, 0f);
                Assert.LessOrEqual(rises, 5.5f);
                level += rises * 0.1f;
                if (level > car) return (t, room);
                if (t > 30f) room = Mathf.Max(room, car - level);
            }
            return (400f, room);
        }

        [Test]
        public void Lava_StaysOnTheHeelsOfFastCars_AndHasTheSlowOnesSoon()
        {
            // flat out all the way: never far ahead of it
            Assert.Less(Chased(28f, 28f).room, 85f);
            Assert.Greater(Chased(28f, 28f).caught, 150f);
            Assert.That(Chased(20f, 20f).caught, Is.InRange(150f, 200f));
            // left behind by the others: a while, not at once and not for long
            Assert.That(Chased(15f, 24f).caught, Is.InRange(40f, 90f));
            // all of them dawdling: its own pace has them
            Assert.Less(Chased(8f, 8f).caught, 100f);
        }

        [Test]
        public void Lava_CreepsAtFirst_AndIsAtFullPaceAMinuteLater()
        {
            float Speed(float seconds, float ahead) => LavaClimbPath.LavaSpeed(seconds, 0f, ahead, ahead);
            Assert.AreEqual(0f, Speed(LavaClimbPath.LavaWait - 0.1f, 200f));
            // however far ahead the cars are, no rush in the first seconds
            Assert.Less(Speed(LavaClimbPath.LavaWait + 1f, 200f), 1.5f);
            Assert.Less(Speed(LavaClimbPath.LavaWait + 1f, 0f), 0.6f);
            Assert.Greater(Speed(LavaClimbPath.LavaWait + LavaClimbPath.Wakes, 200f), 4.4f);
            for (float t = LavaClimbPath.LavaWait; t < 300f; t += 1f) Assert.GreaterOrEqual(Speed(t + 1f, 0f), Speed(t, 0f));
        }

        [Test]
        public void Arches_StandAboutOnceALap_NeverOnSlimOrOpenRoad_AndNothingComesDownOnThem()
        {
            int arches = 0;
            for (int seed = 1; seed < 40; seed++)
                for (int n = 0; n < 40; n++)
                {
                    if (!LavaClimbPath.Arch(seed, n)) continue;
                    arches++;
                    Assert.IsFalse(LavaClimbPath.OpenEdge(seed, n));
                    Assert.AreEqual(0f, LavaClimbPath.Slim(seed, LavaClimbPath.Start(n)));
                    foreach (float off in new[] { -5f, 0f, 5f })
                        Assert.IsFalse(LavaClimbHazards.MayFall(seed, new ClimbFall { Kind = 2, S = LavaClimbPath.Start(n) + off, Size = 2f, Breaks = true }, new()));
                }
            Assert.That(arches / 39f, Is.InRange(8f, 10f));
        }

        [Test]
        public void SlimRoad_IsOneCarWide_Long_AndNeverOnTheFirstStraights()
        {
            for (int seed = 1; seed < 40; seed++)
            {
                float run = 0f, slim = 0f;
                int runs = 0;
                for (float s = 0f; s < 6000f; s += 1f)
                {
                    float half = LavaClimbPath.HalfWidth(seed, s);
                    Assert.GreaterOrEqual(half, LavaClimbPath.SlimHalf - 0.001f);
                    if (half < LavaClimbPath.SlimHalf + 0.05f)
                    {
                        Assert.Greater(s, LavaClimbPath.Start(2));
                        run++;
                        slim++;
                        continue;
                    }
                    if (run > 0f)
                    {
                        Assert.Greater(run, 60f, $"short slim stretch at {s} m");
                        runs++;
                    }
                    run = 0f;
                }
                Assert.Greater(runs, 5);
                Assert.That(slim / 6000f, Is.InRange(0.18f, 0.45f));
            }
        }

        [Test]
        public void Legs_StandFromTheLavaToOverTheHighestCar_AndNoMoreThanTheMost()
        {
            var (first, last) = LavaClimbRoad.Needed(LavaClimbPath.LavaStart, 2f);
            Assert.AreEqual(-1, first);
            Assert.GreaterOrEqual(last, LavaClimbPath.LegsPerLap);
            (first, last) = LavaClimbRoad.Needed(100f, 180f);
            Assert.LessOrEqual(LavaClimbPath.Start(first) * LavaClimbPath.Grade, 100f);
            Assert.Greater(LavaClimbPath.Start(first + 1) * LavaClimbPath.Grade + 4f, 100f);
            Assert.GreaterOrEqual(last, LavaClimbPath.LegAt(1800f) + LavaClimbPath.LegsPerLap);
            (first, last) = LavaClimbRoad.Needed(0f, 900f);
            Assert.AreEqual(LavaClimbRoad.MostLegs, last - first + 1);
        }

        [Test]
        public void Mountain_NarrowsAllTheWayUp_AndSoDoesTheRoad()
        {
            for (int leg = 0; leg < 60; leg++)
            {
                Assert.Less(LavaClimbPath.Apart(leg + 1), LavaClimbPath.Apart(leg));
                var (from, to) = LavaClimbPath.Corner(leg);
                Assert.Greater(from, 15f);
                Assert.Greater(LavaClimbPath.Length(leg) - to, 15f);
            }
            // a cone at the foot: a lap up, the road is well inside the one below
            Assert.Greater(LavaClimbPath.Apart(0) - LavaClimbPath.Apart(LavaClimbPath.LegsPerLap), 40f);
            Assert.Less(LavaClimbPath.HalfWidth(7, 0f), 7f);
            Assert.LessOrEqual(LavaClimbPath.HalfWidth(7, 2000f), LavaClimbPath.HalfWidth(7, 0f));
        }

        [Test]
        public void Flank_KeepsClearOfTheRoadBelow()
        {
            var look = new Mesh();
            var solid = new Mesh();
            for (int leg = 1; leg < 30; leg += 4)
            {
                LavaClimbShape.Leg(7, leg + 4, false, false, look, solid);
                foreach (var v in look.vertices)
                {
                    if (v.y > (LavaClimbPath.Start(leg + 4)) * LavaClimbPath.Grade - 6f) continue;
                    float s = LavaClimbPath.Along(v, out float outBy), over = v.y - LavaClimbPath.At(s).At(outBy).y;
                    if (over > 0.3f && over < 5f) Assert.Less(outBy, -LavaClimbPath.HalfWidth(7, s) + 0.3f, $"rock over the road at {s} m, {over} m up");
                }
            }
            Object.DestroyImmediate(look);
            Object.DestroyImmediate(solid);
        }

        [Test]
        public void Railing_TornLoose_IsWholeAgainNextRound()
        {
            var parent = new GameObject("ClimbTest").transform;
            var road = new LavaClimbRoad(parent, new Vector3(-9000f, 300f, -9000f));
            try
            {
                road.Refresh(7, 0f, 0f);
                var rails = parent.GetComponentsInChildren<BreakableRailing>();
                Assert.Greater(rails.Length, 200);
                var rail = rails[5];
                var home = rail.transform.position;
                rail.Break(Vector3.right * 10f);
                Assert.IsTrue(rail.Broken);
                Assert.IsTrue(rail.GetComponent<Renderer>().enabled);
                rail.transform.position += Vector3.down * 9f;
                road.Refresh(8, 0f, 0f);
                foreach (var one in parent.GetComponentsInChildren<BreakableRailing>())
                {
                    Assert.IsFalse(one.Broken);
                    Assert.IsFalse(one.GetComponent<Renderer>().enabled);
                }
                Assert.IsTrue(System.Array.Exists(parent.GetComponentsInChildren<BreakableRailing>(), r => (r.transform.position - home).magnitude < 0.01f));
            }
            finally
            {
                road.Clear();
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        static ClimbFall Drawn(System.Random dice, int id, float from, float to)
        {
            float Between(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            bool wreck = dice.NextDouble() < 0.45;
            var fall = new ClimbFall
            {
                Id = id, Kind = (byte)(dice.Next(2) + (wreck ? 0 : 2)), S = Between(from, to), Turn = Between(-180f, 180f), Size = wreck ? 1f : Between(1.9f, 3.9f),
                Lands = 50.0, Breaks = !wreck && dice.NextDouble() < 0.3,
            };
            float most = Mathf.Max(0f, LavaClimbPath.HalfWidth(7, fall.S) - LavaClimbHazards.HalfAcross(fall));
            fall.Out = Between(-most, most);
            return fall;
        }

        [Test]
        public void Falls_HoweverMany_AlwaysLeaveAWayPast_AndNoneBlockTheSlimRoad()
        {
            var dice = new System.Random(5);
            var lying = new System.Collections.Generic.List<ClimbFall>();
            for (int i = 0; i < 4000; i++)
            {
                var fall = Drawn(dice, i, 60f, 2500f);
                if (LavaClimbHazards.MayFall(7, fall, lying)) lying.Add(fall);
            }
            lying.RemoveAll(f => f.Breaks);
            Assert.Greater(lying.Count, 60);
            foreach (var fall in lying) Assert.AreEqual(0f, LavaClimbPath.Slim(7, fall.S), "a wreck on the one-car road");
            // at every metre a car fits through somewhere
            for (float s = 60f; s < 2500f; s += 1f)
            {
                float half = LavaClimbPath.HalfWidth(7, s), free = 0f, most = 0f;
                for (float o = -half; o <= half; o += 0.1f)
                {
                    bool taken = lying.Exists(f => Mathf.Abs(f.S - s) < LavaClimbHazards.HalfAlong(f) + 1f && Mathf.Abs(f.Out - o) < LavaClimbHazards.HalfAcross(f));
                    free = taken ? 0f : free + 0.1f;
                    most = Mathf.Max(most, free);
                }
                Assert.Greater(most, LavaClimbHazards.Gap - 0.35f, $"no way past at {s} m");
            }
            // and that is where the bots go
            foreach (var fall in lying)
            {
                Assert.IsTrue(LavaClimbHazards.WayPast(7, lying, fall.S - LavaClimbHazards.HalfAlong(fall) - 8f, 40f, 100.0, 20f, out float past, out bool wait));
                Assert.IsFalse(wait);
                Assert.Less(Mathf.Abs(past), LavaClimbPath.HalfWidth(7, fall.S) - 1.5f);
            }
            Assert.IsFalse(LavaClimbHazards.WayPast(7, lying, 10f, 40f, 100.0, 20f, out _, out _));
        }

        [Test]
        public void Falls_ShadowFirst_ThenTheThing_ThenSolid_AndBurstOnesLeaveTheRoad()
        {
            var parent = new GameObject("ClimbTest").transform;
            var centre = new Vector3(-9000f, 300f, -9000f);
            var set = new LavaClimbFalls(parent, centre, null);
            var falls = new System.Collections.Generic.List<ClimbFall>
            {
                new() { Id = 0, Kind = 0, S = 60f, Out = 2f, Turn = 30f, Size = 1f, Lands = 50.0 },
                new() { Id = 1, Kind = 2, S = 90f, Out = -2f, Size = 3.5f, Lands = 50.0 },
                new() { Id = 2, Kind = 3, S = 120f, Out = 0f, Size = 2.5f, Lands = 50.0, Breaks = true },
            };
            bool Hit(ClimbFall f) => Physics.Raycast(centre + LavaClimbPath.At(f.S).At(f.Out, 6f), Vector3.down, 6f);
            int Shown(string name) => System.Array.FindAll(parent.GetComponentsInChildren<Transform>(), t => t.name == name).Length;
            try
            {
                set.Refresh(falls, 48.0);
                Assert.AreEqual(3, Shown("FallShadow"));
                Assert.AreEqual(0, Shown("FallenWreck") + Shown("FallenRock"));
                set.Refresh(falls, 49.0);
                Assert.AreEqual(3, Shown("FallenWreck") + Shown("FallenRock"));
                Physics.SyncTransforms();
                foreach (var fall in falls) Assert.IsFalse(Hit(fall), "solid before it landed");
                set.Refresh(falls, 50.1);
                Assert.AreEqual(0, Shown("FallShadow"));
                Assert.Greater(Shown("RockChunk"), 0);
                set.Refresh(falls, 52.0);
                Physics.SyncTransforms();
                Assert.IsTrue(Hit(falls[0]));
                Assert.IsTrue(Hit(falls[1]));
                Assert.IsFalse(Hit(falls[2]));
                Assert.AreEqual(0, Shown("RockChunk"));
                falls.Clear();
                set.Refresh(falls, 53.0);
                Assert.AreEqual(0, set.Count + Shown("FallenWreck") + Shown("FallenRock"));
            }
            finally
            {
                set.Clear();
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void Legs_AreSolidUnderTheWheels_AcrossTheJoins_AndUsedAgain()
        {
            var parent = new GameObject("ClimbTest").transform;
            var centre = new Vector3(-9000f, 300f, -9000f);
            var road = new LavaClimbRoad(parent, centre);
            try
            {
                road.Refresh(7, 0f, 0f);
                Physics.SyncTransforms();
                for (float s = -20f; s < LavaClimbPath.Start(6); s += 0.21f)
                    foreach (float o in new[] { -LavaClimbPath.HalfWidth(7, s) + 0.4f, 0f, LavaClimbPath.HalfWidth(7, s) - 0.4f })
                    {
                        var spot = LavaClimbPath.At(s);
                        Assert.IsTrue(Physics.Raycast(centre + spot.At(o, 1f), -spot.up, out var hit, 2f), $"hole at {s} m, {o} m out");
                        Assert.AreEqual(1f, hit.distance, 0.015f, $"step at {s} m, {o} m out");
                    }
                // the mountain stops a car, and so does the rail of the first lap
                var side = LavaClimbPath.At(10f);
                Assert.IsTrue(Physics.Raycast(centre + side.At(0f, 0.5f), -side.outward, 9f));
                Assert.IsTrue(Physics.Raycast(centre + side.At(0f, 0.5f), side.outward, 9f));

                for (float up = 0f; up < 500f; up += 1f) road.Refresh(7, up, up + 40f);
                Assert.LessOrEqual(road.Made, 36, "legs made instead of used again");
                Assert.LessOrEqual(road.Standing, 18);
            }
            finally
            {
                road.Clear();
                Object.DestroyImmediate(parent.gameObject);
            }
        }
    }
}
