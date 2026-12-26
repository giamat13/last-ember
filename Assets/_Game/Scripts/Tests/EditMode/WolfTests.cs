using LastEmber.AI;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class WolfTests
    {
        [Test]
        public void WolvesNeedAReason()
        {
            Assert.IsFalse(WolfBrain.Motivated(false, false, false, false, false));
            Assert.IsTrue(WolfBrain.Motivated(false, false, false, false, true));
            Assert.IsFalse(WolfBrain.Motivated(false, true, true, true, true), "calm after a bite");
            Assert.IsTrue(WolfBrain.Motivated(true, true, false, false, false), "struck first");
            Assert.IsTrue(WolfBrain.IsMeat("fish_pike"));
            Assert.IsFalse(WolfBrain.IsMeat("fishing_rod"));
        }
    }
}
