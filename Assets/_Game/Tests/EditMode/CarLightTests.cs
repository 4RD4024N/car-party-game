using System.Linq;
using CarParty.Cars;
using NUnit.Framework;
using UnityEngine;

namespace CarParty.Tests
{
    public class CarLightTests
    {
        [Test]
        public void Grants_FollowedCarFirst_RestWithinTheBudget()
        {
            var grants = Enumerable.Range(0, 10).Select(i => CarLightBudget.GrantAt(i, 5, 2, 2, i == 0)).ToArray();
            Assert.AreEqual(5, grants.Count(g => g.lit));
            Assert.AreEqual(2, grants.Count(g => g.shadows));
            Assert.IsTrue(grants[0].shadows && grants[0].bothCast);
            Assert.AreEqual(1, grants.Count(g => g.bothCast));
        }

        [Test]
        public void Grants_NoShadowWithoutLight()
        {
            for (int i = 0; i < 6; i++)
            {
                var grant = CarLightBudget.GrantAt(i, 2, 4, 3, i == 0);
                Assert.IsFalse(grant.shadows && !grant.lit);
            }
        }

        [Test]
        public void EveryLitCar_ThrowsAsManyBeamsAsItHasHeadlamps([Values(0, 1, 2, 3)] int detail, [Values(false, true)] bool followed)
        {
            var car = new GameObject("Car");
            var beams = new CarBeams(car.transform);
            try
            {
                var frame = new CarBeams.Frame
                {
                    lamps = new[] { new Vector3(-0.6f, 0.7f, 2f), new Vector3(0.6f, 0.7f, 2f), new Vector3(-0.6f, 0.7f, -2f), new Vector3(0.6f, 0.7f, -2f) },
                    frontLeft = true, frontRight = true, rearLeft = true, rearRight = true, head = 1f, tail = 1f, darkness = 1f, flicker = 1f,
                    grant = CarLightBudget.GrantAt(followed ? 0 : 1, 2, 0, detail, followed), style = CarLights.Beam,
                };
                beams.Drive(frame, 1f);
                Assert.AreEqual(2, beams.HeadsLit);
                frame.frontLeft = false;
                beams.Drive(frame, 1f);
                Assert.AreEqual(1, beams.HeadsLit, "a smashed lamp throws nothing");
            }
            finally
            {
                beams.Destroy();
                Object.DestroyImmediate(car);
            }
        }

        [Test]
        public void Beams_FadeOutByDay()
        {
            Assert.AreEqual(1f, CarLightBudget.Throw(1f), 1e-4f);
            Assert.Less(CarLightBudget.Throw(0.12f), 0.06f);
            Assert.Greater(CarLightBudget.Throw(0.75f), 0.5f);
        }

        [Test]
        public void DippedBeam_IsDarkAboveTheCutOff_AndStepsUpOnTheKerbSide()
        {
            Assert.Less(HeadlightCookie.Level(0f, 3f), 0.05f);
            Assert.Greater(HeadlightCookie.Level(0f, -3f), 0.4f);
            // the same height just over the level cut-off: lit on the right, dark on the left
            Assert.Greater(HeadlightCookie.Level(7f, 0.3f), HeadlightCookie.Level(-7f, 0.3f) * 3f);
        }
    }
}
