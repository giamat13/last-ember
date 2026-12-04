using LastEmber.Player;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class VisionTests
    {
        [Test]
        public void VisionRisesHoldsAndFades()
        {
            Assert.AreEqual(0f, PlayerVision.Strength01(0f, 0.2f, 0.4f));
            Assert.AreEqual(0.5f, PlayerVision.Strength01(0.1f, 0.2f, 0.4f), 1e-4f);
            Assert.AreEqual(1f, PlayerVision.Strength01(0.4f, 0.2f, 0.4f), 1e-4f);
            Assert.AreEqual(0.5f, PlayerVision.Strength01(0.8f, 0.2f, 0.4f), 1e-4f);
            Assert.AreEqual(0f, PlayerVision.Strength01(1f, 0.2f, 0.4f));
        }

        [Test]
        public void FaintIsRolledOnlyAtFullStrength()
        {
            Assert.IsFalse(PlayerVision.ShouldRollFaint(0.1f, 0.2f));
            Assert.IsTrue(PlayerVision.ShouldRollFaint(0.2f, 0.2f));
        }
    }
}
