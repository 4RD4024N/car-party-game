using CarParty.Fx;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class MapHoursTests
    {
        [Test]
        public void OwnHour_KeepsTheMapsLight()
        {
            var valley = MapSky.GoldenHour;
            Assert.AreEqual(valley.sunColour, MapHours.At(MapHour.Sunset, valley).sunColour);
            Assert.AreEqual(valley.fogDensity, MapHours.At(MapHour.Own, valley).fogDensity);
        }

        [Test]
        public void EachHour_HasItsSky_AndKeepsTheSunsSide()
        {
            var day = MapSky.Day;
            Assert.AreEqual(SkyStyle.GoldenHour, MapHours.At(MapHour.Sunset, day).sky);
            Assert.AreEqual(SkyStyle.Night, MapHours.At(MapHour.Evening, day).sky);
            Assert.AreEqual(SkyStyle.Day, MapHours.At(MapHour.Sunny, MapSky.GoldenHour).sky);
            Assert.AreEqual(day.sunAngles.y, MapHours.At(MapHour.Evening, day).sunAngles.y);
        }

        [Test]
        public void Dusk_IsASunset_AndColdAirIsNone()
        {
            var dusk = MapSky.Evening;
            Assert.AreEqual(dusk.sunColour, MapHours.At(MapHour.Sunset, dusk).sunColour);
            Assert.AreEqual(SkyStyle.Night, MapHours.At(MapHour.Evening, dusk).sky);
            var jungle = MapSky.GoldenHour;
            jungle.fog = new UnityEngine.Color(0.71f, 0.81f, 0.72f);
            Assert.AreNotEqual(jungle.sunColour, MapHours.At(MapHour.Sunset, jungle).sunColour);
        }

        [Test]
        public void Evening_IsFoggierThanDay_ButClearAirStaysClearer()
        {
            float evening = MapHours.At(MapHour.Evening, MapSky.Day).fogDensity;
            Assert.Greater(evening, MapSky.Day.fogDensity * 2f);
            Assert.Less(MapHours.At(MapHour.Evening, MapSky.CombatSummit).fogDensity, evening);
            Assert.Less(MapMood.For(SkyStyle.Night).hazeMost, MapMood.For(SkyStyle.Night).Misty().hazeMost);
        }
    }
}
