using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Tests
{
    public class PlayerStatsTests
    {
        [Test]
        public void CountsAddUpAndOldSavesStartAtZero()
        {
            var stats = new PlayerStats();
            PlayerStats.Add(stats.kills, "wolf");
            PlayerStats.Add(stats.kills, "wolf", 2);
            PlayerStats.Add(stats.kills, null);
            Assert.AreEqual(3, PlayerStats.Count(stats.kills, "wolf"));
            Assert.AreEqual(1, stats.kills.Count);

            var old = JsonUtility.FromJson<PlayerSave>("{\"hunger\":5}");
            Assert.AreEqual(0, old.stats.deaths);
        }
    }
}
