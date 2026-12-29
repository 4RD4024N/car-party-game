using CarParty.Modes;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class SumoStageTests
    {
        [Test]
        public void Train_IsOutOfSight_BeforeAndAfterItCrosses()
        {
            const float speed = 20f, lead = 112f, lane = 80f, length = 73f;
            Assert.AreEqual(-lead, SumoRunner.Way(-1000f, speed, 0f, lead, lane, length).along);
            Assert.AreEqual(0f, SumoRunner.Way(0f, speed, 0f, lead, lane, length).along, 0.001f);
            // its tail is off the floor when the event is over
            Assert.GreaterOrEqual(SumoRunner.Way((lane + length) / speed, speed, 0f, lead, lane, length).along - length, lane - 0.01f);
            Assert.GreaterOrEqual(SumoRunner.Way(1000f, speed, 0f, lead, lane, length).along - length, lane + lead - 0.01f);
        }

        [Test]
        public void Jet_WaitsOnTheDeck_AndClimbsOnlyPastIt()
        {
            const float push = 22f, lane = 82f;
            Assert.AreEqual((0f, 0f), SumoRunner.Way(-1f, 0f, push, 0f, lane, 17f));
            float before = 0f;
            for (float t = 0f; t < 8f; t += 0.02f)
            {
                var (along, up) = SumoRunner.Way(t, 0f, push, 0f, lane, 17f);
                Assert.GreaterOrEqual(along, before);
                if (along <= lane) Assert.AreEqual(0f, up);
                before = along;
            }
            Assert.AreEqual((0f, 0f), SumoRunner.Way(1000f, 0f, push, 0f, lane, 17f));
        }

        [Test]
        public void Plate_GoesAllTheWayDown_AndComesBackWithoutAJump()
        {
            float before = 0f, deepest = 0f;
            for (float t = -1f; t <= SumoPlates.Down + 1f; t += 0.02f)
            {
                float now = SumoPlates.Sunk(t, SumoPlates.Down);
                Assert.Less(System.Math.Abs(now - before), 0.03f, $"a jump at {t:0.00} s");
                (before, deepest) = (now, System.Math.Max(deepest, now));
            }
            Assert.AreEqual(1f, deepest, 0.001f);
            Assert.AreEqual(0f, before, 0.001f);
        }

        [Test]
        public void Jets_PushOnlyWhileTheyRun()
        {
            Assert.AreEqual(0f, SumoJets.Force(-0.1f, 3f));
            Assert.AreEqual(1f, SumoJets.Force(1.5f, 3f));
            Assert.AreEqual(0f, SumoJets.Force(3.1f, 3f));
        }
    }
}
