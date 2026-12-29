using CarParty.Modes;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class SumoCraneTests
    {
        const float Duration = 280f / SumoCrane.DegreesPerSecond + 0.8f;

        [Test]
        public void Turn_RunsFromStartToEnd_WithoutAJerk()
        {
            Assert.AreEqual(0f, SumoCrane.Turned(-1f, Duration));
            Assert.AreEqual(1f, SumoCrane.Turned(Duration + 1f, Duration));
            const float step = 0.02f;
            float before = 0f, speed = 0f;
            for (float t = step; t <= Duration; t += step)
            {
                float now = SumoCrane.Turned(t, Duration), v = (now - before) * 280f / step;
                Assert.GreaterOrEqual(v, -0.01f);
                Assert.LessOrEqual(v, SumoCrane.DegreesPerSecond + 0.5f, $"too fast at {t:0.00} s");
                Assert.LessOrEqual(System.Math.Abs(v - speed), 1.5f, $"a jerk at {t:0.00} s");
                (before, speed) = (now, v);
            }
        }

        [Test]
        public void Load_IsDownBeforeItSwings_AndOutOfReachBeforeAndAfter()
        {
            Assert.Greater(SumoCrane.Lift(-SumoCrane.Warn, Duration), 6f);
            for (float t = -0.4f; t <= Duration; t += 0.1f) Assert.Less(SumoCrane.Lift(t, Duration), 0.4f, $"at {t:0.0} s");
            Assert.Greater(SumoCrane.Lift(Duration + 3f, Duration), 6f);
        }
    }
}
