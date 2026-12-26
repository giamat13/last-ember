using LastEmber.AI;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class WolfTests
    {
        [Test]
        public void WolvesNeedAReason()
        {
            Assert.IsFalse(WolfBrain.Motivated(true, false, false, false, false, false));
            Assert.IsTrue(WolfBrain.Motivated(true, false, false, false, false, true));
            Assert.IsFalse(WolfBrain.Motivated(true, false, true, true, true, true), "calm after a bite");
            Assert.IsTrue(WolfBrain.Motivated(true, true, true, false, false, false), "struck first");
            Assert.IsFalse(WolfBrain.Motivated(false, false, false, true, true, true), "not by day");
            Assert.IsTrue(WolfBrain.Motivated(false, true, false, false, false, false), "struck first, by day");
            Assert.IsTrue(WolfBrain.IsMeat("fish_pike"));
            Assert.IsFalse(WolfBrain.IsMeat("fishing_rod"));
        }
    }
}
