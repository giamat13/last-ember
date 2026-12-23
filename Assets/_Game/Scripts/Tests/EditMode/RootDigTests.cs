using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Survival;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class RootDigTests
    {
        [Test]
        public void RootsAreRarerInWinterAndMountains()
        {
            var s = ScriptableObject.CreateInstance<SurvivalSettings>();
            float forest = GroundDig.RootChance(s, Biome.Forest, Season.Autumn, 0f);
            Assert.Less(GroundDig.RootChance(s, Biome.Mountains, Season.Autumn, 0f), forest);
            Assert.Less(GroundDig.RootChance(s, Biome.Forest, Season.Winter, 0f), forest);
            Assert.Greater(GroundDig.RootChance(s, Biome.Forest, Season.Autumn, 0.2f), forest);
        }
    }
}
