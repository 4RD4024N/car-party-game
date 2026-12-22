using CarParty.Networking;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class LinkHealthTests
    {
        static void Run(LinkHealth link, float seconds, int ping, float delivered = 1f, bool relayed = false)
        {
            for (float t = 0f; t < seconds; t += 0.5f) link.Step(0.5f, ping, delivered, relayed, true);
        }

        [Test]
        public void ShortSpikeIsNotShown()
        {
            var link = new LinkHealth();
            Run(link, 5f, 60);
            Run(link, 1f, 400);
            Run(link, 5f, 60);
            Assert.IsFalse(link.HighPing);
        }

        [Test]
        public void HighPingShowsAndStaysUntilWellBelow()
        {
            var link = new LinkHealth();
            Run(link, 3f, 200);
            Assert.IsTrue(link.HighPing);
            Run(link, 10f, 140);
            Assert.IsTrue(link.HighPing);
            Run(link, 4f, 80);
            Assert.IsFalse(link.HighPing);
        }

        [Test]
        public void LossShowsOnlyWhenKnown()
        {
            var link = new LinkHealth();
            Run(link, 5f, 60, -1f);
            Assert.IsFalse(link.Losing);
            Run(link, 3f, 60, 0.9f);
            Assert.IsTrue(link.Losing);
            Assert.AreEqual(10, link.LossPercent);
        }

        [Test]
        public void RelayIsToldOnceAfterItSettles()
        {
            var link = new LinkHealth();
            Run(link, 5f, 60, 1f, true);
            Assert.IsFalse(link.RelayNotice);
            Run(link, 6f, 60, 1f, true);
            Assert.IsTrue(link.RelayNotice);
            Run(link, 10f, 60, 1f, true);
            Assert.IsFalse(link.RelayNotice);
        }

        [Test]
        public void TripUsesBothLinks()
        {
            Assert.AreEqual(0.11f, ProxyLead.ThroughHost(0.03f, 0.15f, 0.02f), 1e-5f);
            // not known: taken as like this one's
            Assert.AreEqual(0.05f, ProxyLead.ThroughHost(0.03f, 0f, 0.02f), 1e-5f);
        }
    }
}
