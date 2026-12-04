using LastEmber.Core;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class RespawnTimeTests
    {
        [TestCase(22.0, 31.0)]  // died at night -> next morning
        [TestCase(3.0, 7.0)]    // before dawn -> this morning
        [TestCase(7.0, 7.0)]    // exactly the wake hour
        [TestCase(12.0, 31.0)]  // midday -> next morning
        public void DeathAlwaysWakesInTheMorning(double t, double expected) =>
            Assert.AreEqual(expected, GameManager.NextMorning(t, 7f), 1e-6);
    }
}
