using LastEmber.Core;
using LastEmber.World;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class BirdFlockTests
    {
        [Test]
        public void SneakingLetsYouGetCloserAndRunningScaresThemFromFarther()
        {
            float walk = BirdFlocks.AlarmDistance(14f, false, false, 0.5f, 1.6f);
            Assert.AreEqual(14f, walk, 0.001f);
            Assert.Less(BirdFlocks.AlarmDistance(14f, true, false, 0.5f, 1.6f), walk);
            Assert.Greater(BirdFlocks.AlarmDistance(14f, false, true, 0.5f, 1.6f), walk);
        }

        [Test]
        public void CrouchingBeatsSprintingWhenBoth()
        {
            Assert.AreEqual(7f, BirdFlocks.AlarmDistance(14f, true, true, 0.5f, 1.6f), 0.001f);
        }

        [Test]
        public void NoBirdsAtNightFewInWinter()
        {
            Assert.AreEqual(0, BirdFlocks.AllowedFlocks(4, true, Season.Summer, 0.25f));
            Assert.AreEqual(4, BirdFlocks.AllowedFlocks(4, false, Season.Summer, 0.25f));
            Assert.AreEqual(1, BirdFlocks.AllowedFlocks(4, false, Season.Winter, 0.25f));
            Assert.AreEqual(0, BirdFlocks.AllowedFlocks(4, false, Season.Winter, 0.1f));
        }
    }
}
