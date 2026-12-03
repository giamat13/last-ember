using NUnit.Framework;
using LastEmber.Survival;

namespace LastEmber.Tests
{
    public class FishingCastTests
    {
        [Test]
        public void StrikeDuringBiteCatches()
        {
            var c = new FishingCast();
            c.Cast(5f, 3f);
            Assert.AreEqual(FishingEvent.None, c.Tick(4f));
            Assert.AreEqual(FishingEvent.Bite, c.Tick(1.5f));
            Assert.IsTrue(c.Strike());
            Assert.AreEqual(FishingState.Idle, c.State);
        }

        [Test]
        public void LateStrikeLosesTheFish()
        {
            var c = new FishingCast();
            c.Cast(1f, 3f);
            c.Tick(1f);
            Assert.AreEqual(FishingEvent.Escaped, c.Tick(3.1f));
            Assert.IsFalse(c.Strike());
        }

        [Test]
        public void StrikeBeforeBiteCancels()
        {
            var c = new FishingCast();
            c.Cast(5f, 3f);
            c.Tick(2f);
            Assert.IsFalse(c.Strike());
            Assert.AreEqual(FishingEvent.None, c.Tick(10f));
        }
    }
}
