using System.Linq;
using CarParty.Cars;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class CarLightTests
    {
        [Test]
        public void Grants_FollowedCarFirst_RestWithinTheBudget()
        {
            var grants = Enumerable.Range(0, 10).Select(i => CarLightBudget.GrantAt(i, 5, 2, 2)).ToArray();
            Assert.AreEqual(5, grants.Count(g => g.lit));
            Assert.AreEqual(2, grants.Count(g => g.shadows));
            Assert.IsTrue(grants[0].pair && grants[0].shadows);
            Assert.AreEqual(1, grants.Count(g => g.pair));
        }

        [Test]
        public void Grants_NoShadowWithoutLight()
        {
            for (int i = 0; i < 6; i++)
            {
                var grant = CarLightBudget.GrantAt(i, 2, 4, 3);
                Assert.IsFalse(grant.shadows && !grant.lit);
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
