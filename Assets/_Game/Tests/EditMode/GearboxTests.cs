using CarParty.Cars;
using NUnit.Framework;

namespace CarParty.Tests
{
    public class GearboxTests
    {
        const float Dt = 0.02f;

        static Gearbox AtSpeed(float speed)
        {
            var box = new Gearbox();
            box.Configure(6, 0.3f, 50f);
            for (float v = 0f; v < speed; v += 8f * Dt) box.Step(v, 1f, Dt);
            return box;
        }

        [Test]
        public void BrakingBlipsTheEngineUpToEachLowerGear()
        {
            var box = AtSpeed(48f);
            int top = box.Gear, blips = 0;
            float before = 0f, peak = 0f, gas = 0f;
            bool was = false;
            for (float v = 48f; v > 14f; v -= 9f * Dt)
            {
                float revs = box.Rpm;
                box.Step(v, -1f, Dt);
                if (box.Shifting && !was) { before = revs; peak = gas = 0f; }
                if (box.Shifting) { peak = UnityEngine.Mathf.Max(peak, box.Rpm); gas = UnityEngine.Mathf.Max(gas, box.Stab); }
                if (!box.Shifting && was)
                {
                    blips++;
                    Assert.Greater(peak, before + 0.1f, "revs thrown up");
                    Assert.Greater(peak, box.Rpm + 0.05f, "and settled onto the lower gear's");
                    Assert.Greater(gas, 0.8f, "with gas that is heard");
                    Assert.AreEqual(0f, box.Stab, "the foot is off again");
                }
                was = box.Shifting;
            }
            Assert.Greater(top, 3);
            Assert.GreaterOrEqual(blips, 2);
        }

        [Test]
        public void UpshiftsAndStandingStillAreNotBlipped()
        {
            var box = new Gearbox();
            box.Configure(6, 0.3f, 50f);
            for (float v = 0f; v < 48f; v += 8f * Dt)
            {
                box.Step(v, 1f, Dt);
                Assert.AreEqual(0f, box.Stab);
            }
            for (int i = 0; i < 200; i++) box.Step(0.2f, 0f, Dt);
            Assert.AreEqual(0f, box.Stab);
        }

        [Test]
        public void AnotherPlayersDownshiftIsHeardOnce()
        {
            var box = new Gearbox();
            box.Configure(6, 0.3f, 50f);
            box.ApplyRemote(5, 0.5f, 1f, false, Dt);
            float gas = 0f;
            for (int i = 0; i < 12; i++)
            {
                box.ApplyRemote(4, 0.6f, 0.3f, false, Dt);
                gas = UnityEngine.Mathf.Max(gas, box.Stab);
            }
            Assert.Greater(gas, 0.8f);
            for (int i = 0; i < 20; i++) box.ApplyRemote(4, 0.6f, 1f, false, Dt);
            Assert.AreEqual(0f, box.Stab);
        }
    }
}
