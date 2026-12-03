using LastEmber.AI;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class FishSeasonTests
    {
        private static FishDefinition Fish(string id, Season s, bool allYear = false, float abundance = 1f)
        {
            var f = ScriptableObject.CreateInstance<FishDefinition>();
            f.id = id; f.season = s; f.allYear = allYear; f.abundance = abundance;
            return f;
        }

        [Test]
        public void OnlySpeciesInSeasonAreChosen()
        {
            var salmon = Fish("salmon", Season.Autumn);
            var grayling = Fish("grayling", Season.Spring);
            var all = new[] { salmon, grayling };
            for (float r = 0f; r < 1f; r += 0.05f)
            {
                Assert.AreEqual(salmon, FishSpawner.PickSpecies(all, Season.Autumn, r));
                Assert.AreEqual(grayling, FishSpawner.PickSpecies(all, Season.Spring, r));
            }
            Assert.IsNull(FishSpawner.PickSpecies(all, Season.Winter, 0.5f));
        }

        [Test]
        public void AllYearSpeciesSharesByAbundance()
        {
            var pike = Fish("pike", Season.Summer, abundance: 3f);
            var trout = Fish("trout", Season.Spring, allYear: true, abundance: 1f);
            var all = new[] { pike, trout };
            Assert.AreEqual(pike, FishSpawner.PickSpecies(all, Season.Summer, 0.7f));
            Assert.AreEqual(trout, FishSpawner.PickSpecies(all, Season.Summer, 0.8f));
            Assert.AreEqual(trout, FishSpawner.PickSpecies(all, Season.Winter, 0.1f));
        }
    }
}
