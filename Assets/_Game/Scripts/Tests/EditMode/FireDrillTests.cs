using NUnit.Framework;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.Tests
{
    public class FireDrillTests
    {
        [Test]
        public void RainSlowsTheDrillAndPractisedHandsSpeedIt()
        {
            var s = ScriptableObject.CreateInstance<ProgressSettings>();
            float dry = PlayerExperiments.DrillRate(s, 1f, 0f);
            Assert.Less(PlayerExperiments.DrillRate(s, 1f, 1f), dry * 0.5f);
            Assert.Greater(PlayerExperiments.DrillRate(s, 1.5f, 0f), dry);
        }
    }
}
