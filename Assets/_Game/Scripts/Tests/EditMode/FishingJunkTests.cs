using NUnit.Framework;
using UnityEngine;
using LastEmber.Crafting;
using LastEmber.Survival;

namespace LastEmber.Tests
{
    public class FishingJunkTests
    {
        private static ItemDefinition Item(float spoilDays = 0f)
        {
            var i = ScriptableObject.CreateInstance<ItemDefinition>();
            i.spoilDays = spoilDays;
            return i;
        }

        private static int Count(ItemDefinition want, JunkCatch[] all, JunkCatch[][] bonuses, float[] shares)
        {
            int n = 0;
            for (int k = 0; k < 1000; k++) if (FishingJunk.Pick(all, bonuses, shares, (k + 0.5f) / 1000f) == want) n++;
            return n;
        }

        [Test]
        public void EverythingCanComeUpAndBiomeRaisesItsItems()
        {
            ItemDefinition stick = Item(), stone = Item();
            var all = new[] { new JunkCatch { item = stick, weight = 1f }, new JunkCatch { item = stone, weight = 1f } };
            var none = new JunkCatch[0][];
            Assert.AreEqual(500, Count(stone, all, none, new float[0]));

            var mountains = new[] { new[] { new JunkCatch { item = stone, weight = 2f } } };
            int stones = Count(stone, all, mountains, new[] { 1f });
            Assert.AreEqual(750, stones); // weight 1 x (1 + 1 x 2) = 3 against 1
            Assert.Greater(Count(stick, all, mountains, new[] { 1f }), 0, "sticks still come up in the mountains");
            Assert.Less(Count(stone, all, mountains, new[] { 0.25f }), stones, "a farther biome adds less");
        }

        [Test]
        public void EmptyListGivesNothing()
        {
            Assert.IsNull(FishingJunk.Pick(new JunkCatch[0], new JunkCatch[0][], new float[0], 0.5f));
        }

        [Test]
        public void FoodFromTheWaterIsAlreadyRotten()
        {
            var meat = Item(1.5f);
            var s = new ItemStack(meat, 1, FishingJunk.CollectedAt(meat, 500.0));
            Assert.IsTrue(s.IsSpoiled(500.0));
            Assert.AreEqual(500.0, FishingJunk.CollectedAt(Item(), 500.0), "things that never spoil keep the time");
        }
    }
}
