using System.Collections.Generic;
using LastEmber.Crafting;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class RecipeBookTests
    {
        private readonly List<Object> created = new List<Object>();
        private ItemDefinition stone, stick, sharp, spear;
        private RecipeDefinition sharpRecipe, spearRecipe;

        private T Make<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance<T>();
            created.Add(o);
            return o;
        }

        private ItemDefinition Item(string id)
        {
            var i = Make<ItemDefinition>();
            i.id = id; i.weightKg = 0.5f; i.maxStack = 10;
            return i;
        }

        [SetUp]
        public void SetUp()
        {
            stone = Item("stone"); stick = Item("stick"); sharp = Item("sharp_stone"); spear = Item("spear");
            sharpRecipe = Make<RecipeDefinition>();
            sharpRecipe.id = "sharp_stone"; sharpRecipe.output = sharp;
            sharpRecipe.ingredients.Add(new ItemAmount { item = stone, count = 2 });
            spearRecipe = Make<RecipeDefinition>();
            spearRecipe.id = "spear"; spearRecipe.output = spear;
            spearRecipe.ingredients.Add(new ItemAmount { item = stick, count = 1 });
            spearRecipe.tools.Add(sharp);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        [Test]
        public void IdeaComesWhenHoldingIngredients()
        {
            var book = new RecipeBook(new[] { sharpRecipe, spearRecipe });
            var inv = new Inventory(6, 50f);
            Assert.IsEmpty(book.CheckForIdeas(inv));
            inv.Add(stone, 1, 0);
            var learned = book.CheckForIdeas(inv);
            Assert.AreEqual(1, learned.Count);
            Assert.IsTrue(book.IsKnown(sharpRecipe));
            Assert.IsFalse(book.IsKnown(spearRecipe));
        }

        [Test]
        public void CanCraftNeedsFullAmountsAndTools()
        {
            var inv = new Inventory(6, 50f);
            inv.Add(stone, 1, 0);
            Assert.IsFalse(RecipeBook.CanCraft(sharpRecipe, inv));
            inv.Add(stone, 1, 0);
            Assert.IsTrue(RecipeBook.CanCraft(sharpRecipe, inv));

            inv.Add(stick, 1, 0);
            Assert.IsFalse(RecipeBook.CanCraft(spearRecipe, inv));
            inv.Add(sharp, 1, 0);
            Assert.IsTrue(RecipeBook.CanCraft(spearRecipe, inv));
        }

        [Test]
        public void CraftingUsesIngredientsButKeepsTools()
        {
            var inv = new Inventory(6, 50f);
            inv.Add(stick, 2, 0);
            inv.Add(sharp, 1, 0);
            Assert.IsTrue(RecipeBook.ConsumeIngredients(spearRecipe, inv));
            Assert.AreEqual(1, inv.Count(stick));
            Assert.AreEqual(1, inv.Count(sharp));
        }

        [Test]
        public void ConsumeFailsWithoutChangingTheBag()
        {
            var inv = new Inventory(6, 50f);
            inv.Add(stone, 1, 0);
            Assert.IsFalse(RecipeBook.ConsumeIngredients(sharpRecipe, inv));
            Assert.AreEqual(1, inv.Count(stone));
        }
    }
}
