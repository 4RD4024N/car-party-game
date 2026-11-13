using CarParty.Impact;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    /// <summary>The numbers of a hit (docs/IMPACT_TASKS.md CK-01..CK-03): mass to weight, tiers, sides, materials, the wire form.</summary>
    public class ImpactEventTests
    {
        const float Car = 800f;

        [Test]
        public void EquivalentSpeed_ScalesWithTheMassHit()
        {
            // A fixed wall counts in full; no mass, or infinite, is a wall.
            Assert.AreEqual(20f, ImpactEvent.EquivalentSpeed(20f, Car, 0f), 1e-4f);
            Assert.AreEqual(20f, ImpactEvent.EquivalentSpeed(20f, Car, float.PositiveInfinity), 1e-4f);
            // A 3 kg cone at 20 m/s is a nudge, a 25 kg crate a touch, a car of the same mass about 71 %.
            Assert.AreEqual(1.22f, ImpactEvent.EquivalentSpeed(20f, Car, 3f), 0.01f);
            Assert.Less(ImpactEvent.EquivalentSpeed(20f, Car, 3f), ImpactEvent.HitFrom);
            Assert.AreEqual(3.48f, ImpactEvent.EquivalentSpeed(20f, Car, 25f), 0.01f);
            Assert.AreEqual(20f / Mathf.Sqrt(2f), ImpactEvent.EquivalentSpeed(20f, Car, Car), 0.01f);
            // Heavier is always harder, never above the full speed.
            float last = 0f;
            foreach (float mass in new[] { 1f, 10f, 100f, 1000f, 100000f })
            {
                float v = ImpactEvent.EquivalentSpeed(20f, Car, mass);
                Assert.Greater(v, last);
                Assert.LessOrEqual(v, 20f);
                last = v;
            }
        }

        [Test]
        public void Weight_IsEquivalentSpeedOverItsCeiling()
        {
            Assert.AreEqual(0f, ImpactEvent.WeightOf(0f));
            Assert.AreEqual(0.5f, ImpactEvent.WeightOf(ImpactEvent.MaxEquivalent * 0.5f), 1e-4f);
            Assert.AreEqual(1f, ImpactEvent.WeightOf(ImpactEvent.MaxEquivalent * 3f));
            Assert.AreEqual(0f, ImpactEvent.WeightOf(float.NaN));
            var e = new ImpactEvent { equivalent = 12f };
            Assert.AreEqual(12f / ImpactEvent.MaxEquivalent, e.Weight, 1e-4f);
        }

        [Test]
        public void Tiers_HaveTheirBoundaries()
        {
            Assert.AreEqual(ImpactTier.Touch, ImpactEvent.TierOf(0f));
            Assert.AreEqual(ImpactTier.Touch, ImpactEvent.TierOf(3.99f));
            Assert.AreEqual(ImpactTier.Hit, ImpactEvent.TierOf(4f));
            Assert.AreEqual(ImpactTier.Hit, ImpactEvent.TierOf(8.99f));
            Assert.AreEqual(ImpactTier.Smash, ImpactEvent.TierOf(9f));
            Assert.AreEqual(ImpactTier.Smash, ImpactEvent.TierOf(15.99f));
            Assert.AreEqual(ImpactTier.Wreck, ImpactEvent.TierOf(16f));
            Assert.AreEqual(ImpactTier.Wreck, ImpactEvent.TierOf(60f));
        }

        [Test]
        public void Zone_IsTheNearestFaceOfTheBodyBox()
        {
            var half = new Vector3(0.9f, 0.7f, 2.2f);
            Assert.AreEqual(ImpactZone.Front, ImpactEvent.ZoneOf(new Vector3(0.2f, 0f, 2.2f), half));
            Assert.AreEqual(ImpactZone.Rear, ImpactEvent.ZoneOf(new Vector3(-0.3f, 0.1f, -2.1f), half));
            Assert.AreEqual(ImpactZone.Left, ImpactEvent.ZoneOf(new Vector3(-0.9f, 0f, 0.8f), half));
            Assert.AreEqual(ImpactZone.Right, ImpactEvent.ZoneOf(new Vector3(0.9f, 0.2f, -1f), half));
            Assert.AreEqual(ImpactZone.Roof, ImpactEvent.ZoneOf(new Vector3(0.1f, 0.7f, 0.3f), half));
            Assert.AreEqual(ImpactZone.Under, ImpactEvent.ZoneOf(new Vector3(0f, -0.7f, 0.5f), half));
            // A low hit under the bumper with a level normal is the front, not the underside.
            Assert.AreEqual(ImpactZone.Front, ImpactEvent.ZoneOf(new Vector3(0f, -0.7f, 2.0f), half, Vector3.back));
            Assert.AreEqual(ImpactZone.Roof, ImpactEvent.ZoneOf(new Vector3(0.1f, 0.7f, 0.3f), half, Vector3.down));
            // A front corner a little more forward than sideways (in box units) is the front.
            Assert.AreEqual(ImpactZone.Front, ImpactEvent.ZoneOf(new Vector3(0.85f, 0f, 2.15f), half));
        }

        [Test]
        public void Slide_IsTheSpeedAlongTheContact()
        {
            Assert.AreEqual(0f, ImpactEvent.SlideOf(new Vector3(0f, 0f, -10f), Vector3.forward), 1e-4f);
            Assert.AreEqual(5f, ImpactEvent.SlideOf(new Vector3(5f, 0f, -10f), Vector3.forward), 1e-4f);
        }

        [Test]
        public void SurfaceGuess_KnowsTheRepoNames()
        {
            var expected = new (string name, ImpactSurface surface)[]
            {
                ("Cone", ImpactSurface.Plastic),
                ("04_Cone___safety_orange", ImpactSurface.Plastic),
                ("Crate", ImpactSurface.Wood),
                ("Crate_pine_warm_brown", ImpactSurface.Wood),
                ("Pallet___weathered_wood", ImpactSurface.Wood),
                ("Tire_rubber", ImpactSurface.Rubber),
                ("Tyre___rubber", ImpactSurface.Rubber),
                ("Barrier___galvanised_steel", ImpactSurface.MetalBarrier),
                ("Barrier___weathered_concrete", ImpactSurface.Concrete),
                ("Guardrail_Steel", ImpactSurface.MetalBarrier),
                ("Container___faded_teal", ImpactSurface.MetalBarrier),
                ("Hay", ImpactSurface.Soft),
                ("Ship___bridge_glass", ImpactSurface.Glass),
                ("TrafficCone", ImpactSurface.Plastic),
                ("Street_lamp", ImpactSurface.MetalBarrier),
                ("Tent_fabric___dark_navy", ImpactSurface.Soft),
            };
            foreach (var (name, surface) in expected)
                Assert.AreEqual(surface, ImpactSurfaces.Guess(name), name);
            Assert.IsFalse(ImpactSurfaces.TryGuess("Ship___painted_deck", out _));
            Assert.AreEqual(ImpactSurface.Concrete, ImpactSurfaces.Guess("Ship___painted_deck"));
            Assert.AreEqual(ImpactSurface.Concrete, ImpactSurfaces.Guess(null));
        }

        [Test]
        public void Surface_TagBeatsTheName()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.name = "Crate";
                var collider = go.GetComponent<Collider>();
                Assert.AreEqual(ImpactSurface.Wood, ImpactSurfaces.Of(collider));
                var other = GameObject.CreatePrimitive(PrimitiveType.Cube);
                try
                {
                    other.name = "Crate";
                    ImpactSurfaceTag.Set(other, ImpactSurface.Glass);
                    Assert.AreEqual(ImpactSurface.Glass, ImpactSurfaces.Of(other.GetComponent<Collider>()));
                }
                finally { Object.DestroyImmediate(other); }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Network_RoundTripsWithinItsPrecision()
        {
            var e = new ImpactEvent
            {
                point = new Vector3(1f, 2f, 3f),
                normal = new Vector3(0.3f, -0.2f, -0.93f).normalized,
                speed = 18.3f,
                slide = 6.7f,
                equivalent = 11.1f,
                surface = ImpactSurface.Wood,
                other = ImpactOther.Prop,
                zone = ImpactZone.Left,
            };
            e.ToNetwork(out ushort normal, out byte slide, out byte speed, out byte surface, out byte kind);
            Assert.IsTrue(ImpactEvent.TryFromNetwork(e.point, e.equivalent, normal, slide, speed, surface, kind, 60f, out var back));
            Assert.AreEqual(e.point, back.point);
            Assert.Greater(Vector3.Dot(e.normal, back.normal), 0.995f);
            Assert.AreEqual(e.speed, back.speed, 0.13f);
            Assert.AreEqual(e.slide, back.slide, 0.13f);
            Assert.AreEqual(e.equivalent, back.equivalent, 1e-4f);
            Assert.AreEqual(e.surface, back.surface);
            Assert.AreEqual(e.other, back.other);
            Assert.AreEqual(e.zone, back.zone);
            // Every direction survives two bytes.
            var random = new System.Random(3);
            for (int i = 0; i < 200; i++)
            {
                var n = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
                if (n.sqrMagnitude < 1e-3f) continue;
                n.Normalize();
                Assert.Greater(Vector3.Dot(n, ImpactEvent.UnpackNormal(ImpactEvent.PackNormal(n))), 0.99f, n.ToString());
            }
        }

        [Test]
        public void Network_DropsBrokenValues()
        {
            byte kind = ImpactEvent.PackKind(ImpactOther.World, ImpactZone.Front);
            Assert.IsFalse(ImpactEvent.TryFromNetwork(new Vector3(float.NaN, 0f, 0f), 5f, 0, 0, 0, 0, kind, 60f, out _));
            Assert.IsFalse(ImpactEvent.TryFromNetwork(Vector3.zero, float.NaN, 0, 0, 0, 0, kind, 60f, out _));
            Assert.IsFalse(ImpactEvent.TryFromNetwork(Vector3.zero, float.PositiveInfinity, 0, 0, 0, 0, kind, 60f, out _));
            Assert.IsFalse(ImpactEvent.TryFromNetwork(Vector3.zero, 5f, 0, 0, 0, 255, kind, 60f, out _));
            Assert.IsFalse(ImpactEvent.TryFromNetwork(Vector3.zero, 5f, 0, 0, 0, 0, 0x0F, 60f, out _));
            Assert.IsFalse(ImpactEvent.TryFromNetwork(Vector3.zero, 5f, 0, 0, 0, 0, 0xF0, 60f, out _));
            Assert.IsTrue(ImpactEvent.TryFromNetwork(Vector3.zero, 500f, 0, 0, 0, 0, kind, 60f, out var clamped));
            Assert.AreEqual(60f, clamped.equivalent);
            Assert.GreaterOrEqual(clamped.speed, clamped.equivalent);
        }

        [Test]
        public void Legacy_SoundsAsBefore()
        {
            var e = ImpactEvent.Legacy(Vector3.one, 12f);
            Assert.AreEqual(12f, e.speed);
            Assert.AreEqual(12f, e.equivalent);
            Assert.AreEqual(ImpactSurface.MetalCar, e.surface);
            Assert.AreEqual(ImpactOther.Weapon, e.other);
        }
    }
}
