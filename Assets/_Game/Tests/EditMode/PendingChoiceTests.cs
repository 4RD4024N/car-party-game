using CarParty.Players;
using NUnit.Framework;

namespace CarParty.Tests
{
    /// <summary>A client's garage choice on its way to the host: what is named on screen, and when it is sent again.</summary>
    public class PendingChoiceTests
    {
        const float Late = PendingChoice<int>.AnswerWithin + 0.01f;

        [Test]
        public void TheOwnersChoiceIsShownAtOnce_NotTheHostsOldOne()
        {
            var choice = new PendingChoice<int>();
            Assert.AreEqual(3, choice.Shown(3), "nothing chosen: the host's");
            choice.Choose(4, 0f);
            Assert.AreEqual(4, choice.Shown(3));
            choice.Choose(5, 0.05f);
            Assert.AreEqual(5, choice.Shown(4), "the answer to the first click does not take the second back");
            Assert.IsFalse(choice.SayAgain(4, 0.1f));
            Assert.AreEqual(5, choice.Shown(4));
            Assert.IsFalse(choice.SayAgain(5, 0.05f + Late));
            Assert.IsFalse(choice.Waiting, "in force");
            Assert.AreEqual(7, choice.Shown(7), "and the host's word counts again");
        }

        [Test]
        public void ThereAndBackQuickly_TheOneInBetweenIsNeverShown()
        {
            var choice = new PendingChoice<int>();
            choice.Choose(4, 0f);
            choice.Choose(3, 0.05f); // the host still has 3: it has not heard of 4 yet
            Assert.IsFalse(choice.SayAgain(3, 0.06f));
            Assert.AreEqual(3, choice.Shown(4), "4 comes in on its way");
        }

        [Test]
        public void NotTaken_ItIsSentAgain_AndGivenUpInTheEnd()
        {
            var choice = new PendingChoice<int>();
            choice.Choose(4, 0f);
            float now = 0f;
            int again = 0;
            for (int i = 0; i < 20; i++)
                if (choice.SayAgain(3, now += Late)) again++;
            Assert.AreEqual(PendingChoice<int>.Tries - 1, again);
            Assert.AreEqual(3, choice.Shown(3), "the car really worn is the one named");
        }
    }
}
