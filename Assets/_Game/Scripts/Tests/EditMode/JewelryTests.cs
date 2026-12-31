using System.Linq;
using LastEmber.AI;
using LastEmber.Crafting;
using LastEmber.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class JewelryTests
    {
        private static ItemDefinition Item(string id) => AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");

        [Test]
        public void NecklacesAreWornAndTeethAreWorthMore()
        {
            Assert.AreEqual(ClothingSlot.Neck, Item("shell_necklace").clothingSlot);
            Assert.Greater(Item("tooth_necklace").giftTrust, Item("shell_necklace").giftTrust);
            var wolf = AssetDatabase.LoadAssetAtPath<AnimalDefinition>("Assets/_Game/Data/Animals/Animal_Wolf.asset");
            Assert.IsTrue(wolf.drops.Any(d => d.item == Item("tooth")));
        }

        [Test]
        public void ShellsLieJustAboveTheWater()
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath);
            Assert.IsNotNull(settings.shellPrefab);
            var noise = new WorldNoise(12345, settings);
            var ctx = new ChunkGenContext { treeKinds = 6, rockKinds = 6, spawn = new Vector3(-100000f, 0f, -100000f), spawnToWater = Vector3.forward };
            int found = 0;
            for (int z = -4; z <= 4; z++)
                for (int x = -4; x <= 4; x++)
                    foreach (var o in WorldChunkGenerator.Generate(noise, settings, ctx, x * 2, z * 2).objects.Where(o => o.kind == GroundObjectKind.Shell))
                    {
                        found++;
                        Assert.That(o.position.y - settings.waterLevel, Is.InRange(0f, 0.7f));
                    }
            Assert.Greater(found, 0);
        }
    }
}
