using LastEmber.Building;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class TrapTests
    {
        [Test]
        public void TheLongerYouAreAwayTheLikelierACatch()
        {
            var t = ScriptableObject.CreateInstance<TrapDefinition>();
            t.awayPerHour = 0.05f;
            Assert.AreEqual(0f, t.AwayChance(0f, 1f));
            Assert.Less(t.AwayChance(2f, 1f), t.AwayChance(24f, 1f));
            Assert.Less(t.AwayChance(24f, 1f), t.AwayChance(24f, 3f)); // bait helps
            Assert.LessOrEqual(t.AwayChance(10000f, 3f), 1f);
            Object.DestroyImmediate(t);
        }
    }
}
