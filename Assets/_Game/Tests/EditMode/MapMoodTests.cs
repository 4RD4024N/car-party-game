using System;
using CarParty.Fx;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class MapMoodTests
    {
        [Test]
        public void EverySky_HasAWholeMood()
        {
            foreach (SkyStyle style in Enum.GetValues(typeof(SkyStyle)))
            {
                var mood = MapMood.For(style);
                Assert.Greater(mood.shade.maxColorComponent, 0.3f, $"{style} shade");
                Assert.Greater(mood.light.maxColorComponent, 0.3f, $"{style} light");
                Assert.Greater(mood.bloomThreshold, 0.5f, $"{style} bloom");
                Assert.Greater(mood.lamps, 0f, $"{style} lamps");
                Assert.Greater(mood.flame, 0f, $"{style} flame");
                Assert.Greater(mood.horizon, 0f, $"{style} horizon");
            }
        }

        [Test]
        public void Lamps_ComeUpFromDayToNight()
        {
            float day = MapMood.For(SkyStyle.Day).lamps, golden = MapMood.For(SkyStyle.GoldenHour).lamps;
            float dusk = MapMood.For(SkyStyle.Dusk).lamps, night = MapMood.For(SkyStyle.Night).lamps;
            Assert.IsTrue(day < golden && golden < dusk && dusk < night);
            Assert.IsTrue(MapMood.For(SkyStyle.Night).headlightsDue && !MapMood.For(SkyStyle.Day).headlightsDue);
        }

        [Test]
        public void Glow_EndsAtTheFloodlitNightsBloom()
        {
            foreach (var style in new[] { SkyStyle.Dusk, SkyStyle.Night })
                Assert.AreEqual(PartyAtmosphere.NightBloomIntensity, MapMood.For(style).Glowing(1f).bloomIntensity, 1e-4f);
        }
    }
}
