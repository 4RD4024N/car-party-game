using CarParty.Core;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class RoomSetupTests
    {
        static RoomSetup.ModeInfo Mode(string name, params string[] maps) => new(name, maps);

        static readonly RoomSetup.ModeInfo[] Before = { Mode("Race", "meadow", "valley", "summit"), Mode("Sumo", "ring"), Mode("Bomb", "a", "b") };

        [Test]
        public void ComesBackAsItWasLeft()
        {
            var rules = new MatchRules { Points = 9, SumoTeams = true, Wreck = 3, RaceLaps = 2 };
            string json = RoomSetup.Write(Before, 0b101, new[] { 0b110, 0, 0 }, rules);
            Assert.IsTrue(RoomSetup.Read(json, Before, out int modes, out var maps, out var read));
            Assert.AreEqual(0b101, modes);
            CollectionAssert.AreEqual(new[] { 0b110, 0, 0 }, maps);
            Assert.AreEqual(rules, read);
        }

        [Test]
        public void CatchUpIsOn_AlsoInARoomSavedBefore_AndStaysOffOnceSwitchedOff()
        {
            Assert.IsTrue(default(MatchRules).CatchUp);
            foreach (var preset in MatchRules.Presets)
            {
                var rules = new MatchRules { CatchUp = false };
                rules.ApplyPreset(preset);
                Assert.IsTrue(rules.CatchUp, preset.ToString());
            }
            Assert.IsTrue(RoomSetup.Read("{\"all\":true,\"rules\":{\"Points\":9,\"CatchUp\":false}}", Before, out _, out _, out var old));
            Assert.AreEqual(9, old.Points);
            Assert.IsTrue(old.CatchUp, "off was only the default then");
            string json = RoomSetup.Write(Before, ~0, new int[0], new MatchRules { CatchUp = false });
            Assert.IsTrue(RoomSetup.Read(json, Before, out _, out _, out var off));
            Assert.IsFalse(off.CatchUp);
        }

        [Test]
        public void ModesAndMapsAreFoundByName()
        {
            string json = RoomSetup.Write(Before, 0b101, new[] { 0b110, 0, 0b01 }, default);
            // a new mode first, sumo gone, a new map in the race, the bomb's picked map gone
            var after = new[] { Mode("New", "x"), Mode("Bomb", "b", "c"), Mode("Race", "coast", "meadow", "valley", "summit") };
            Assert.IsTrue(RoomSetup.Read(json, after, out int modes, out var maps, out _));
            Assert.AreEqual(0b110, modes);
            CollectionAssert.AreEqual(new[] { 0, 0, 0b1100 }, maps);
        }

        [TestCase(~0)]
        [TestCase(0b111)]
        [TestCase(0)]
        public void AllOrNoneOpensWithEverythingAndNewModes(int mask)
        {
            string json = RoomSetup.Write(Before, mask, new int[0], default);
            Assert.IsTrue(RoomSetup.Read(json, Before, out int modes, out _, out _));
            Assert.AreEqual(~0, modes);
        }

        [TestCase("")]
        [TestCase("{broken")]
        public void NothingReadableIsTheDefault(string json)
        {
            Assert.IsFalse(RoomSetup.Read(json, Before, out int modes, out var maps, out var rules));
            Assert.AreEqual(~0, modes);
            CollectionAssert.AreEqual(new int[3], maps);
            Assert.AreEqual(default(MatchRules), rules);
        }
    }
}
