using NUnit.Framework;
using LastEmber.AI;

namespace LastEmber.Tests
{
    public class CompanionTests
    {
        [Test]
        public void SkillsRiseWithUseUpToTheTop()
        {
            Assert.AreEqual(0, CompanionBrain.LevelOf(19f, 20f));
            Assert.AreEqual(2, CompanionBrain.LevelOf(40f, 20f));
            Assert.AreEqual(CompanionBrain.MaxLevel, CompanionBrain.LevelOf(9999f, 20f));
        }

        [Test]
        public void KeenSensesTameOneDaySooner()
        {
            Assert.AreEqual(3, CompanionBrain.DaysToTame(0f));
            Assert.AreEqual(2, CompanionBrain.DaysToTame(1f));
        }
    }
}
