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
            spearRecipe.prerequisites.Add("sharp_stone");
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
        public void CannotLearnSpearBeforeSharpStoneButCanLearnItAfterwards()
        {
            var book = new RecipeBook(new[] { sharpRecipe, spearRecipe });
            Assert.IsTrue(book.CanDiscover(sharpRecipe));
            Assert.IsFalse(book.CanDiscover(spearRecipe));
            Assert.IsFalse(book.Learn("spear"));
            Assert.IsTrue(book.Learn("sharp_stone"));
            Assert.IsTrue(book.CanDiscover(spearRecipe));
            Assert.IsTrue(book.Learn("spear"));
            Assert.IsTrue(book.IsKnown(spearRecipe));
        }

        [Test]
        public void DebugUnlockOpensRequestedTechnologyAndPrerequisitesInOrder()
        {
            var book = new RecipeBook(new[] { sharpRecipe, spearRecipe });
            var unlocked = book.UnlockWithPrerequisites("spear");

            Assert.AreEqual(2, unlocked.Count);
            Assert.AreSame(sharpRecipe, unlocked[0]);
            Assert.AreSame(spearRecipe, unlocked[1]);
            Assert.IsTrue(book.IsKnown(sharpRecipe));
            Assert.IsTrue(book.IsKnown(spearRecipe));
            Assert.AreEqual(0, book.UnlockWithPrerequisites("spear").Count);
        }

        [Test]
        public void DebugUnlockDoesNotPartiallyUnlockWhenPrerequisiteIsMissing()
        {
            var advanced = Make<RecipeDefinition>();
            advanced.id = "advanced";
            advanced.prerequisites.Add("missing_technology");
            var book = new RecipeBook(new[] { sharpRecipe, advanced });

            Assert.AreEqual(0, book.UnlockWithPrerequisites("advanced").Count);
            Assert.IsFalse(book.IsKnown(sharpRecipe));
            Assert.IsFalse(book.IsKnown(advanced));
        }

        [Test]
        public void DebugUnlockRejectsDependencyCyclesWithoutPartialChanges()
        {
            var first = Make<RecipeDefinition>();
            first.id = "first";
            first.prerequisites.Add("second");
            var second = Make<RecipeDefinition>();
            second.id = "second";
            second.prerequisites.Add("first");
            var book = new RecipeBook(new[] { first, second });

            Assert.AreEqual(0, book.UnlockWithPrerequisites("first").Count);
            Assert.IsFalse(book.IsKnown(first));
            Assert.IsFalse(book.IsKnown(second));
        }

        [Test]
        public void RestoringAnOlderSaveRestoresPrerequisitesFirst()
        {
            var book = new RecipeBook(new[] { sharpRecipe, spearRecipe });
            book.RestoreKnown(new[] { "spear" });
            Assert.IsTrue(book.IsKnown(sharpRecipe));
            Assert.IsTrue(book.IsKnown(spearRecipe));
        }

        [Test]
        public void UnknownPrerequisiteKeepsARecipeLocked()
        {
            var recipe = Make<RecipeDefinition>();
            recipe.id = "advanced";
            recipe.prerequisites.Add("missing_technology");
            var book = new RecipeBook(new[] { sharpRecipe, recipe });
            Assert.IsFalse(book.CanDiscover(recipe));
            Assert.IsFalse(book.Learn("advanced"));
        }

        [Test]
        public void EveryPrerequisiteMustBeKnown()
        {
            var campfire = Make<RecipeDefinition>();
            campfire.id = "campfire";
            var cooking = Make<RecipeDefinition>();
            cooking.id = "cooking";
            cooking.prerequisites.Add("sharp_stone");
            cooking.prerequisites.Add("campfire");

            var book = new RecipeBook(new[] { sharpRecipe, campfire, cooking });
            Assert.IsFalse(book.Learn("cooking"));
            Assert.IsTrue(book.Learn("sharp_stone"));
            Assert.IsFalse(book.Learn("cooking"));
            Assert.IsTrue(book.Learn("campfire"));
            Assert.IsTrue(book.CanDiscover(cooking));
            Assert.IsTrue(book.Learn("cooking"));
        }

        [Test]
        public void RestoringDeepPrerequisiteChainRestoresEveryParent()
        {
            var intermediate = Make<RecipeDefinition>();
            intermediate.id = "intermediate_technology";
            intermediate.prerequisites.Add("sharp_stone");
            var advanced = Make<RecipeDefinition>();
            advanced.id = "advanced_technology";
            advanced.prerequisites.Add("intermediate_technology");

            var book = new RecipeBook(new[] { sharpRecipe, intermediate, advanced });
            book.RestoreKnown(new[] { "advanced_technology" });

            Assert.IsTrue(book.IsKnown(sharpRecipe));
            Assert.IsTrue(book.IsKnown(intermediate));
            Assert.IsTrue(book.IsKnown(advanced));
        }

        [Test]
        public void OneOfEachIngredientAndToolCountsAsHavingTheMaterials()
        {
            var inv = new Inventory(6, 50f);
            Assert.IsFalse(RecipeBook.Sparks(sharpRecipe, inv));
            inv.Add(stone, 1, 0);
            Assert.IsTrue(RecipeBook.Sparks(sharpRecipe, inv));
            inv.Add(stick, 1, 0);
            Assert.IsFalse(RecipeBook.Sparks(spearRecipe, inv));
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
