using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.FrontGen.Tests
{
    public class FrontGenTests
    {
        static readonly MineLane Lane = new() { bend = 14f, bendLength = 260f, bendPhase = 0.6f };

        static FrontDefinition Definition(int seed)
        {
            var theme = ScriptableObject.CreateInstance<FrontTheme>();
            foreach (BorderKind kind in System.Enum.GetValues(typeof(BorderKind))) theme.borders.Add(new FrontTheme.Border { kind = kind });
            var definition = ScriptableObject.CreateInstance<FrontDefinition>();
            (definition.seed, definition.theme, definition.resolution) = (seed, theme, 257);
            return definition;
        }

        [Test]
        public void EverySquaresMiddleAndMineLieInIt()
        {
            for (int i = 0; i < Lane.Count; i++)
            {
                Assert.AreEqual(i, Lane.CellAt(Lane.Middle(i)));
                Assert.AreEqual(i, Lane.CellAt(Lane.MineSpot(i, 77)), "mine of square " + i);
            }
        }

        [Test]
        public void MinesLeaveAWayThrough([Values(1, 2, 3, 40, 500)] int seed)
        {
            var mines = Lane.LayMines(0.3f, seed);
            Assert.Greater(mines.Count(m => m), 100);
            Assert.IsFalse(mines.Take(Lane.columns * 2).Any(m => m), "none by the start");
            Assert.IsFalse(mines.Skip(Lane.Count - Lane.columns).Any(m => m), "none on the last row");
            var reached = new HashSet<int>(Enumerable.Range(0, Lane.columns));
            var next = new Queue<int>(reached);
            while (next.Count > 0)
            {
                int i = next.Dequeue(), c = i % Lane.columns;
                foreach (int j in new[] { i + Lane.columns, i - Lane.columns, c > 0 ? i - 1 : -1, c < Lane.columns - 1 ? i + 1 : -1 })
                    if (j >= 0 && j < Lane.Count && !mines[j] && reached.Add(j)) next.Enqueue(j);
            }
            Assert.IsTrue(reached.Any(i => i / Lane.columns == Lane.rows - 1));
        }

        [Test]
        public void TheLineClosesRoundEverySquare([Values(1, 7, 23)] int seed)
        {
            var plan = new FrontPlan(Definition(seed));
            for (int i = 0; i < plan.line.Count; i++)
            {
                var a = plan.line[i];
                float gap = (plan.line[(i + 1) % plan.line.Count].position - a.position).magnitude;
                Assert.Less(gap, 1.6f, "hole in the line at " + a.along);
                Assert.Less(Mathf.Abs(plan.Beyond(a.position.x, a.position.y)), 0.75f, "off its edge at " + a.position);
                var outside = a.position + a.outward * 3f;
                Assert.Greater(plan.Beyond(outside.x, outside.y), 1.5f, "faces in at " + a.position);
            }
            for (int i = 0; i < plan.lane.Count; i++)
            {
                var p = plan.lane.Middle(i);
                Assert.Less(plan.Beyond(p.x, p.z), -2.5f, "square " + i + " is not inside");
            }
        }

        [Test]
        public void TheRunsCoverTheWholeLine([Values(1, 7, 23)] int seed)
        {
            var plan = new FrontPlan(Definition(seed));
            Assert.AreEqual(0f, plan.runs[0].from);
            Assert.AreEqual(plan.Length, plan.runs[^1].to, 0.01f);
            for (int i = 1; i < plan.runs.Count; i++) Assert.AreEqual(plan.runs[i - 1].to, plan.runs[i].from);
        }

        [Test]
        public void TheSameSeedMakesTheSameLand()
        {
            var one = new FrontPlan(Definition(5));
            var two = new FrontPlan(Definition(5));
            one.BuildLand();
            two.BuildLand();
            CollectionAssert.AreEqual(one.heights, two.heights);
            CollectionAssert.AreEqual(one.runs, two.runs);
        }

        [Test]
        public void TheStripCanBeDriven([Values(1, 7, 23)] int seed)
        {
            var plan = new FrontPlan(Definition(seed));
            plan.BuildLand();
            for (int i = 0; i < plan.lane.Count; i++)
            {
                var p = plan.lane.Middle(i);
                Assert.Less(plan.SlopeAt(p.x, p.z, 2f), 24f, "too steep at " + p);
            }
        }
    }
}
