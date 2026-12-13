using LastEmber.AI;
using LastEmber.Crafting;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class LegendTests
    {
        private const string Data = "Assets/_Game/Data/";

        [Test]
        public void HomeIsFixedBySeedAndFarFromStart()
        {
            var start = new Vector3(120f, 0f, -40f);
            var range = new Vector2(700f, 1400f);
            for (int seed = 0; seed < 50; seed++)
            for (int i = 0; i < 2; i++)
            {
                var a = AnimalSpawner.LegendHome(seed, i, start, range);
                Assert.AreEqual(a, AnimalSpawner.LegendHome(seed, i, start, range));
                float d = Vector3.Distance(a, start);
                Assert.That(d, Is.InRange(range.x - 0.01f, range.y + 0.01f));
            }
            Assert.AreNotEqual(AnimalSpawner.LegendHome(1, 0, start, range), AnimalSpawner.LegendHome(1, 1, start, range));
        }

        [TestCase("white_mammoth", "mammoth", "white_hide")]
        [TestCase("old_bear", "bear", "old_bear_claw")]
        public void LegendIsTougherAndLeavesOnePrize(string id, string kind, string prize)
        {
            var legend = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(Data + "Animals/Animal_" + id + ".asset");
            var normal = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(Data + "Animals/Animal_" + char.ToUpper(kind[0]) + kind.Substring(1) + ".asset");
            Assert.IsNotNull(legend); Assert.IsNotNull(normal);
            Assert.Greater(legend.health, normal.health);
            int prizes = 0;
            foreach (var d in legend.drops) if (d.item != null && d.item.id == prize) prizes += d.count;
            Assert.AreEqual(1, prizes);
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Data + "Items/Item_" + prize + ".asset");
            Assert.AreEqual(1, item.maxStack);
        }
    }
}
