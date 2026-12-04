using System.Collections.Generic;
using System.Linq;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class FruitTests
    {
        [Test]
        public void FruitOnlyInItsSeasons()
        {
            var sloe = new[] { Season.Autumn, Season.Winter };
            Assert.IsTrue(Harvestable.IsInSeason(sloe, false, Season.Winter));
            Assert.IsFalse(Harvestable.IsInSeason(sloe, false, Season.Summer));
            // old plants without a season list keep working as before
            Assert.IsTrue(Harvestable.IsInSeason(null, false, Season.Winter));
            Assert.IsFalse(Harvestable.IsInSeason(new Season[0], true, Season.Spring));
            Assert.IsTrue(Harvestable.IsInSeason(null, true, Season.Autumn));
        }

        [Test]
        public void EveryFruitGrowsSomewhereWithStableIds()
        {
            var settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
            try
            {
                var noise = new WorldNoise(777, settings);
                var ctx = new ChunkGenContext
                {
                    treeKinds = 6, rockKinds = 6, pickableRockVariant = 5,
                    spawn = new Vector3(-100000f, 0f, -100000f), spawnToWater = Vector3.forward, clearRadius = 14f,
                };
                var seen = new HashSet<int>();
                for (int z = -6; z <= 6; z++)
                    for (int x = -6; x <= 6; x++)
                        foreach (var o in WorldChunkGenerator.Generate(noise, settings, ctx, x * 3, z * 3).objects.Where(o => o.kind == GroundObjectKind.FruitPlant))
                        {
                            Assert.That(o.variant, Is.InRange(0, FruitKinds.Count - 1));
                            Assert.That(o.id, Is.InRange(7000000 + o.variant * 100000, 7000000 + o.variant * 100000 + 99999), "each kind keeps its own id range");
                            seen.Add(o.variant);
                        }
                for (int k = 0; k < FruitKinds.Count; k++) Assert.IsTrue(seen.Contains(k), FruitKinds.Keys[k] + " never grows");
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void RawRowanUpsetsTheStomachAndCooksSafe()
        {
            var raw = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Game/Data/Items/Item_rowan_berries.asset");
            Assert.IsNotNull(raw, "run Tools/Last Ember/2. Build Prototype");
            Assert.Greater(raw.poisonChance, 0f);
            Assert.IsNotNull(raw.cookedResult);
            Assert.AreEqual(0f, raw.cookedResult.poisonChance);
            Assert.Greater(raw.cookedResult.hungerRestore, raw.hungerRestore);
        }
    }
}
