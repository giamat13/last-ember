using LastEmber.Player;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class HandMotionTests
    {
        [Test]
        public void Blow_RestsAtEnds_PullsBackThenStrikes()
        {
            Assert.AreEqual(0f, FirstPersonHands.Blow(0f, 0.3f, 0.45f, 0.4f));
            Assert.AreEqual(0f, FirstPersonHands.Blow(1f, 0.3f, 0.45f, 0.4f));
            Assert.AreEqual(-0.4f, FirstPersonHands.Blow(0.3f, 0.3f, 0.45f, 0.4f), 1e-4f);
            Assert.AreEqual(1f, FirstPersonHands.Blow(0.45f, 0.3f, 0.45f, 0.4f), 1e-4f);
            Assert.Less(FirstPersonHands.Blow(0.98f, 0.3f, 0.45f, 0.4f), 0.05f);
        }
    }
}
