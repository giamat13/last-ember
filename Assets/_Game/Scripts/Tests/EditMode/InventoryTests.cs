using System.Collections.Generic;
using LastEmber.Crafting;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class InventoryTests
    {
        private readonly List<Object> created = new List<Object>();

        private ItemDefinition Item(string id, float kg, int stack, int durability = 0, float spoilDays = 0f)
        {
            var i = ScriptableObject.CreateInstance<ItemDefinition>();
            i.id = id; i.weightKg = kg; i.maxStack = stack; i.durability = durability; i.spoilDays = spoilDays;
            created.Add(i);
            return i;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void TheAmountToMakeIsLimitedByTheScarcestMaterial()
        {
            var stick = Item("stick", 0.1f, 20);
            var rope = Item("rope", 0.1f, 10);
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            created.Add(recipe);
            recipe.ingredients.Add(new ItemAmount(stick, 2));
            recipe.ingredients.Add(new ItemAmount(rope, 1));
            var inv = new Inventory(4, 100f);
            Assert.AreEqual(0, RecipeBook.MaxCraftable(recipe, inv));
            inv.Add(stick, 9, 0);
            inv.Add(rope, 3, 0);
            Assert.AreEqual(3, RecipeBook.MaxCraftable(recipe, inv));
        }

        private ItemDefinition Basket(string id)
        {
            var b = Item(id, 1f, 1);
            b.extraSlots = 2; b.carryFactor = 0.75f;
            return b;
        }

        [Test]
        public void EveryBasketAddsItsOwnSlots()
        {
            var inv = new Inventory(3, 100f);
            inv.PutInSlot(0, new ItemStack(Basket("a"), 1, 0));
            inv.PutInSlot(1, new ItemStack(Basket("b"), 1, 0));
            Assert.AreEqual(3 + 2 + 2, inv.SlotCount);
            Assert.IsTrue(inv.TryGetGroup(1, out int start, out int count));
            Assert.AreEqual(5, start);
            Assert.AreEqual(2, count);
        }

        [Test]
        public void ThingsStayWithTheirBasketWhenBasketsSwap()
        {
            var stone = Item("stone", 1f, 1);
            var inv = new Inventory(3, 100f);
            var a = new ItemStack(Basket("a"), 1, 0);
            inv.PutInSlot(0, a);
            inv.PutInSlot(1, new ItemStack(Basket("b"), 1, 0));
            inv.PutInSlot(3, new ItemStack(stone, 1, 0));   // first slot of basket a
            inv.Swap(0, 1);
            Assert.IsTrue(inv.TryGetGroup(1, out int start, out _));
            Assert.AreSame(a, inv[1]);
            Assert.AreEqual(stone, inv[start].item);
        }

        [Test]
        public void ThingsFallIntoTheBagOrOutWhenABasketLeaves()
        {
            var stone = Item("stone", 1f, 1);
            var inv = new Inventory(2, 100f);
            inv.PutInSlot(0, new ItemStack(Basket("a"), 1, 0));
            inv.PutInSlot(2, new ItemStack(stone, 1, 0));
            inv.PutInSlot(3, new ItemStack(stone, 1, 0));
            inv.TakeSlot(0, 1);
            Assert.AreEqual(2, inv.SlotCount);
            Assert.AreEqual(2, inv.Count(stone));
            Assert.AreEqual(0, inv.TakeSpilled().Count);
            inv.Clear();
            inv.PutInSlot(0, new ItemStack(Basket("a"), 1, 0));
            inv.PutInSlot(1, new ItemStack(stone, 1, 0));
            inv.PutInSlot(2, new ItemStack(stone, 1, 0));
            inv.PutInSlot(3, new ItemStack(stone, 1, 0));
            inv.TakeSlot(0, 1);                              // only slot 0 is free for the two stones
            Assert.AreEqual(1, inv.TakeSpilled().Count);
        }

        [Test]
        public void BasketAndItsSlotsWeighLessAgainstCarrying()
        {
            var stone = Item("stone", 1f, 1);
            var inv = new Inventory(2, 100f);
            inv.PutInSlot(0, new ItemStack(Basket("a"), 1, 0));
            inv.PutInSlot(1, new ItemStack(stone, 1, 0));
            inv.PutInSlot(2, new ItemStack(stone, 1, 0));
            Assert.AreEqual(0.75f + 1f + 0.75f, inv.TotalWeight, 1e-4f);
            Assert.AreEqual(1f, inv.ContentsWeight(0), 1e-4f);
        }

        [Test]
        public void ATorchKeepsItsBurnWhenTakenAndSaved()
        {
            var torch = Item("torch", 0.35f, 1);
            torch.burnMinutes = 90f;
            var inv = new Inventory(2, 100f);
            inv.PutInSlot(0, new ItemStack(torch, 1, 0) { burnedMinutes = 40f, lit = true });
            var taken = inv.TakeSlot(0, 1);
            Assert.AreEqual(40f, taken.burnedMinutes);
            Assert.IsTrue(taken.lit);
            var save = taken.ToSave();
            Assert.AreEqual(40f, save.burnedMinutes);
            Assert.IsTrue(save.lit);
        }

        [Test]
        public void AddStacksIntoExistingSlots()
        {
            var stick = Item("stick", 0.3f, 10);
            var inv = new Inventory(4, 100f);
            Assert.AreEqual(7, inv.Add(stick, 7, 0));
            Assert.AreEqual(5, inv.Add(stick, 5, 0));
            Assert.AreEqual(12, inv.Count(stick));
            Assert.AreEqual(10, inv[0].count);
            Assert.AreEqual(2, inv[1].count);
        }

        [Test]
        public void WeightLimitStopsAdding()
        {
            var stone = Item("stone", 2f, 20);
            var inv = new Inventory(6, 5f);
            Assert.AreEqual(2, inv.Add(stone, 5, 0));
            Assert.AreEqual(4f, inv.TotalWeight, 0.001f);
        }

        [Test]
        public void SlotsLimitStopsAdding()
        {
            var spear = Item("spear", 1f, 1, durability: 10);
            var inv = new Inventory(2, 100f);
            Assert.AreEqual(2, inv.Add(spear, 3, 0));
        }

        [Test]
        public void RemoveFailsWhenNotEnough()
        {
            var berries = Item("berries", 0.1f, 20);
            var inv = new Inventory(4, 10f);
            inv.Add(berries, 3, 0);
            Assert.IsFalse(inv.Remove(berries, 4));
            Assert.AreEqual(3, inv.Count(berries));
            Assert.IsTrue(inv.Remove(berries, 3));
            Assert.AreEqual(0, inv.Count(berries));
            Assert.IsNull(inv[0]);
        }

        [Test]
        public void MeatSpoilsAfterItsTime()
        {
            var meat = Item("raw_meat", 0.5f, 5, spoilDays: 1f);
            var inv = new Inventory(4, 10f);
            inv.Add(meat, 1, 10.0);
            Assert.IsFalse(inv[0].IsSpoiled(20.0));
            Assert.IsTrue(inv[0].IsSpoiled(10.0 + 24.5));
        }

        [Test]
        public void ToolBreaksAfterDurability()
        {
            var spear = Item("spear", 1f, 1, durability: 2);
            var inv = new Inventory(4, 10f);
            inv.Add(spear, 1, 0);
            Assert.IsFalse(inv.WearSlot(0));
            Assert.IsTrue(inv.WearSlot(0));
            Assert.IsNull(inv[0]);
        }
    }
}
