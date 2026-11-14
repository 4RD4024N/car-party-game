using System.Collections.Generic;
using CarParty.Cars;
using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>Visual damage from hits (docs/IMPACT_TASKS.md CH-01, CH-02): dent size and shape, the same on every machine.</summary>
    public class CarDamageTests
    {
        static ImpactEvent Hit(ImpactSurface surface, float speed, float equivalent, float slide = 0f) => new()
        {
            point = Vector3.zero, normal = Vector3.back, speed = speed, equivalent = equivalent, slide = slide,
            surface = surface, other = ImpactOther.World,
        };

        // A flat panel of vertices (6 m along x, 2 m high, 5 cm apart) in the XY plane: the side of a car.
        static Vector3[] Panel()
        {
            var v = new List<Vector3>();
            for (int x = -60; x <= 60; x++)
                for (int y = -20; y <= 20; y++)
                    v.Add(new Vector3(x * 0.05f, y * 0.05f, 0f));
            return v.ToArray();
        }

        [Test]
        public void SoftThings_LeaveNoDent()
        {
            var s = CarDamage.DentSettings.Default;
            foreach (float speed in new[] { 10f, 25f, 40f })
            {
                // Even counted at a wall's full energy, a cone or a hay bale is no dent.
                Assert.AreEqual(0f, CarDamage.ShapeOf(Hit(ImpactSurface.Plastic, speed, speed), s).depth, $"cone {speed}");
                Assert.AreEqual(0f, CarDamage.ShapeOf(Hit(ImpactSurface.Soft, speed, speed), s).depth, $"hay {speed}");
            }
            // Below the dent threshold nothing dents, but the paint is marked.
            var touch = CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 3f, 3f), s);
            Assert.AreEqual(0f, touch.depth);
            Assert.Greater(touch.scratch, 0f);
            // The dent as it always was: by the energy alone, the same off a wall or a crate (no softening).
            float wall = CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 15f, 15f), s).depth;
            Assert.AreEqual(wall, CarDamage.ShapeOf(Hit(ImpactSurface.Wood, 15f, 15f), s).depth, 1e-5f);
            // Harder is deeper and scratches more.
            Assert.Greater(CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 20f, 20f), s).depth, wall);
            Assert.Greater(CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 20f, 20f), s).scratch, touch.scratch);
        }

        [Test]
        public void Scrape_DentStaysRound_ScratchRunsAlong()
        {
            var s = CarDamage.DentSettings.Default;
            var square = CarDamage.ShapeOf(Hit(ImpactSurface.MetalBarrier, 12f, 12f, 0f), s);
            var scrape = CarDamage.ShapeOf(Hit(ImpactSurface.MetalBarrier, 4.5f, 12f, 18f), s);
            Assert.AreEqual(1f, square.stretch, 1e-4f);
            Assert.AreEqual(1f, scrape.stretch, 1e-4f, "dents keep their natural round crumple");
            Assert.AreEqual(square.depth, scrape.depth, 1e-5f);
            Assert.Greater(scrape.scratchStretch, 2f);
            // The scratch is light: even a wreck does not take the paint to bare metal in one go.
            Assert.Less(CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 25f, 25f), s).scratch, 0.6f);

            // On a panel: the scrape's scratch runs along the car (x) much further than across it (y).
            var stock = Panel();
            var mask = new List<Vector2>(new Vector2[stock.Length]);
            CarDamage.Scratch(stock, mask, null, Vector3.zero, Vector3.right, scrape.scratchRadius, scrape.scratchStretch, scrape.scratch, 0f);
            float alongX = 0f, alongY = 0f;
            for (int i = 0; i < stock.Length; i++)
            {
                if (mask[i].x <= 0f) continue;
                if (Mathf.Abs(stock[i].y) < 0.03f) alongX = Mathf.Max(alongX, Mathf.Abs(stock[i].x));
                if (Mathf.Abs(stock[i].x) < 0.03f) alongY = Mathf.Max(alongY, Mathf.Abs(stock[i].y));
            }
            Assert.Greater(alongX, alongY * 1.8f, $"scratch {alongX:0.00} m along, {alongY:0.00} m across");
        }

        [Test]
        public void SameHits_SameBody()
        {
            var s = CarDamage.DentSettings.Default;
            var hits = new[]
            {
                (Hit(ImpactSurface.Concrete, 18f, 18f), new Vector3(0.3f, 0.1f, 0f)),
                (Hit(ImpactSurface.MetalBarrier, 6f, 14f, 15f), new Vector3(-0.4f, -0.2f, 0f)),
                (Hit(ImpactSurface.Wood, 22f, 22f), new Vector3(0f, 0.5f, 0f)),
                (Hit(ImpactSurface.MetalCar, 9f, 9f), new Vector3(0.6f, -0.6f, 0f)),
            };
            var stock = Panel();
            Vector3[] a = (Vector3[])stock.Clone(), b = (Vector3[])stock.Clone();
            var oa = new Vector3[stock.Length];
            var ob = new Vector3[stock.Length];
            var ma = new List<Vector2>(new Vector2[stock.Length]);
            var mb = new List<Vector2>(new Vector2[stock.Length]);
            foreach (var (e, at) in hits)
            {
                var shape = CarDamage.ShapeOf(e, s);
                var push = new Vector3(0f, 0f, shape.depth);
                CarDamage.Deform(stock, oa, a, null, at, push, Vector3.right, shape.radius, shape.stretch, 0.42f, 0.35f, 1f, shape.depth > 0f);
                CarDamage.Scratch(stock, ma, null, at, Vector3.right, shape.scratchRadius, shape.scratchStretch, shape.scratch, 0f);
            }
            foreach (var (e, at) in hits)
            {
                var shape = CarDamage.ShapeOf(e, s);
                var push = new Vector3(0f, 0f, shape.depth);
                CarDamage.Deform(stock, ob, b, null, at, push, Vector3.right, shape.radius, shape.stretch, 0.42f, 0.35f, 1f, shape.depth > 0f);
                CarDamage.Scratch(stock, mb, null, at, Vector3.right, shape.scratchRadius, shape.scratchStretch, shape.scratch, 0f);
            }
            bool any = false;
            for (int i = 0; i < stock.Length; i++)
            {
                Assert.AreEqual(a[i], b[i], $"vertex {i}");
                Assert.AreEqual(ma[i], mb[i], $"mask {i}");
                any |= a[i] != stock[i];
            }
            Assert.IsTrue(any, "the hits dented the panel");
            // Never pushed past each vertex's own limit (at most 1.28 x 0.42 with this crumple), however many hits.
            foreach (var o in oa) Assert.LessOrEqual(o.magnitude, 0.42f * 1.29f);
        }

        [Test]
        public void Battered_StaysCrumpled()
        {
            // Forty hard hits on one spot: the panel reaches its limit but stays uneven (it must not come back flat,
            // as a bumper whose every vertex stopped at one depth would look undamaged).
            var s = CarDamage.DentSettings.Default;
            var shape = CarDamage.ShapeOf(Hit(ImpactSurface.Concrete, 24f, 24f), s);
            var stock = Panel();
            var offsets = new Vector3[stock.Length];
            var moved = (Vector3[])stock.Clone();
            for (int k = 0; k < 40; k++)
                CarDamage.Deform(stock, offsets, moved, null, Vector3.zero, new Vector3(0f, 0f, shape.depth), Vector3.right,
                    shape.radius, 1f, 0.42f, 0.35f, 1f);
            // The middle (within 0.3 m), where every vertex is saturated: their depths still spread out.
            float min = float.MaxValue, max = 0f;
            for (int i = 0; i < stock.Length; i++)
            {
                if (stock[i].magnitude > 0.3f) continue;
                float d = offsets[i].magnitude;
                min = Mathf.Min(min, d);
                max = Mathf.Max(max, d);
            }
            Assert.Greater(max - min, 0.1f, $"battered middle {min:0.00}..{max:0.00} m deep: flattened out");
        }

        [Test]
        public void PaintMarks_StayWhereTheCarWasHit()
        {
            var marks = new PaintMarks();
            var hit = new Vector3(0.9f, 0.5f, 1f);
            marks.Add(hit, Vector3.left, Vector3.zero, 0.3f, 0.5f);
            Assert.AreEqual(0.5f, marks.MaskAt(hit), 1e-4f);
            Assert.Greater(marks.MaskAt(hit + Vector3.forward * 0.15f), 0f);
            Assert.AreEqual(0f, marks.MaskAt(hit + Vector3.forward * 0.4f), "0.4 m along the door: untouched");
            Assert.AreEqual(0f, marks.MaskAt(hit + Vector3.left * 1.8f), "the other side of the car: untouched");
            // Dented in 25 cm, the panel keeps its mark.
            Assert.Greater(marks.MaskAt(hit + Vector3.left * 0.25f), 0.3f);
            // The same spot again adds up, in the same entry; a scrape is a line along the body.
            marks.Add(hit + Vector3.up * 0.05f, Vector3.left, Vector3.zero, 0.3f, 0.5f);
            Assert.AreEqual(1, marks.Count);
            Assert.Greater(marks.MaskAt(hit), 0.7f);
            marks.Add(new Vector3(-0.9f, 0.5f, 0f), Vector3.right, Vector3.forward * 1f, 0.2f, 0.4f);
            Assert.AreEqual(2, marks.Count);
            Assert.Greater(marks.MaskAt(new Vector3(-0.9f, 0.5f, 0.9f)), 0.3f);
            Assert.AreEqual(0f, marks.MaskAt(new Vector3(-0.9f, 0.9f, 0.9f)));
            // Never more than the shader's list; the faintest gives way.
            for (int k = 0; k < 60; k++) marks.Add(new Vector3(0f, 2f, k * 2f), Vector3.down, Vector3.zero, 0.2f, 0.1f + k * 0.01f);
            Assert.AreEqual(PaintMarks.Max, marks.Count);
            Assert.Greater(marks.MaskAt(hit), 0.7f, "the strong old mark is kept");
            marks.Clear();
            Assert.AreEqual(0f, marks.MaskAt(hit));
        }
    }
}
