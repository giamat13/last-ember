using System.Collections.Generic;
using LastEmber.AI;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class AreaHareTests
    {
        [Test]
        public void CountIsFixedBySeedAndArea()
        {
            var a = new Vector2Int(3, -2);
            Assert.AreEqual(AnimalSpawner.AreaHareCount(42, a, 2.5f), AnimalSpawner.AreaHareCount(42, a, 2.5f));
            Assert.AreEqual(0, AnimalSpawner.AreaHareCount(42, a, 0f));
        }

        [Test]
        public void CountStaysNearExpected()
        {
            float sum = 0;
            for (int i = 0; i < 400; i++) sum += AnimalSpawner.AreaHareCount(7, new Vector2Int(i, -i), 3f);
            Assert.AreEqual(3f, sum / 400f, 0.3f);
        }

        [Test]
        public void KillsRegrowAfterTheSetDays()
        {
            var kills = new List<Vector3Int> { new Vector3Int(1, 10, 2) };
            Assert.AreEqual(1, AnimalSpawner.RecentKills(kills, new Vector2Int(1, 2), 12, 4));
            Assert.AreEqual(0, AnimalSpawner.RecentKills(kills, new Vector2Int(1, 2), 14, 4));
            Assert.AreEqual(0, AnimalSpawner.RecentKills(kills, new Vector2Int(0, 2), 12, 4));
        }
    }
}
