using NUnit.Framework;
using LastEmber.AI;

namespace LastEmber.Tests
{
    public class CompanionTests
    {
        [Test]
        public void KeenSensesTameOneDaySooner()
        {
            Assert.AreEqual(3, CompanionBrain.DaysToTame(0f));
            Assert.AreEqual(2, CompanionBrain.DaysToTame(1f));
        }
    }
}
