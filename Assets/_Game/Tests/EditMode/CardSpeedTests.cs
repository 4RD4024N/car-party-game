using CarParty.Core;
using NUnit.Framework;

namespace CarParty.Tests
{
    /// <summary>The preset the settings menu suggests, for cards of known speed.</summary>
    public class CardSpeedTests
    {
        // ms a pass: the card the figures come from takes 0.56
        [TestCase(0.56f, 2560 * 1440, 16000, 3)]
        [TestCase(1.9f, 1920 * 1080, 12000, 2)]
        // a quarter of that card, what most players are expected to have
        [TestCase(2.24f, 1920 * 1080, 8000, 1)]
        [TestCase(5.6f, 1920 * 1080, 6000, 0)]
        [TestCase(20f, 1920 * 1080, 2000, 0)]
        // fast enough for anything, but short of memory
        [TestCase(0.56f, 1920 * 1080, 4000, 1)]
        [TestCase(0.56f, 1920 * 1080, 6100, 2)]
        public void SuggestsWhatTheCardCanCarry(float pass, int pixels, int megabytes, int preset) =>
            Assert.AreEqual(preset, CardSpeed.Suggest(pass, pixels, megabytes));

        [Test]
        public void ASlowerCardOrABiggerScreenNeverGetsMore()
        {
            int last = 3;
            for (float pass = 0.2f; pass < 30f; pass *= 1.3f)
            {
                int now = CardSpeed.Suggest(pass, 1920 * 1080, 16000);
                Assert.LessOrEqual(now, last);
                Assert.LessOrEqual(CardSpeed.Suggest(pass, 3840 * 2160, 16000), now);
                last = now;
            }
        }
    }
}
