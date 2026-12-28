using CarParty.Modes;
using NUnit.Framework;

namespace CarParty.Tests
{
    /// <summary>The combat race's item key: a tap swaps, a hold throws away what is in hand.</summary>
    public class ItemKeyTests
    {
        const float Frame = 1f / 60f;

        // presses, keeps it down so long, lets go; how often each came
        static (int swaps, int discards) Press(ItemKey key, float seconds, WeaponType first, WeaponType then, float changesAt = 99f)
        {
            int swaps = 0, discards = 0;
            void Count(ItemKey.Does what)
            {
                if (what == ItemKey.Does.Swap) swaps++;
                if (what == ItemKey.Does.Discard) discards++;
            }
            Count(key.Update(true, true, first, Frame));
            for (float t = 0f; t < seconds; t += Frame) Count(key.Update(false, true, t < changesAt ? first : then, Frame));
            Count(key.Update(false, false, then, Frame));
            return (swaps, discards);
        }

        [Test]
        public void ATapSwaps_AHoldThrowsAwayOnce()
        {
            var key = new ItemKey();
            Assert.AreEqual((1, 0), Press(key, 0.1f, WeaponType.Rocket, WeaponType.Rocket));
            Assert.AreEqual((0, 1), Press(key, 3f, WeaponType.Rocket, WeaponType.Mine, ItemKey.Hold + 0.1f), "the next one in hand stays");
            Assert.AreEqual((0, 0), Press(key, 0.6f, WeaponType.Rocket, WeaponType.Rocket), "let go half way: nothing");
            Assert.AreEqual(ItemKey.Does.Swap, key.Update(true, false, WeaponType.Rocket, Frame), "down and up in one frame");
        }

        [Test]
        public void OnlyThePowerUpInHandWhenPressed_IsThrownAway()
        {
            var key = new ItemKey();
            Assert.AreEqual((0, 0), Press(key, 2f, WeaponType.Rocket, WeaponType.Mine, 0.4f), "fired meanwhile, another came up");
            Assert.AreEqual((0, 0), Press(key, 2f, WeaponType.None, WeaponType.Mine, 0.4f), "picked up while holding");
            key.Update(true, true, WeaponType.Rocket, Frame);
            for (int i = 0; i < 30; i++) key.Update(false, true, WeaponType.Rocket, Frame);
            Assert.Greater(key.Progress, 0f);
            key.Cancel();
            Assert.AreEqual(0f, key.Progress);
            Assert.AreEqual(ItemKey.Does.Nothing, key.Update(false, true, WeaponType.Rocket, 5f), "a menu opened, still held");
        }
    }
}
