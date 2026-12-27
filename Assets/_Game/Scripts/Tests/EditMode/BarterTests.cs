using System.Collections.Generic;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class BarterTests
    {
        private readonly List<Object> made = new List<Object>();
        private TribeSettings settings;

        [SetUp] public void Set() { settings = ScriptableObject.CreateInstance<TribeSettings>(); made.Add(settings); }
        [TearDown] public void Clear() { foreach (var o in made) Object.DestroyImmediate(o); made.Clear(); }

        private ItemDefinition Item(string id, System.Action<ItemDefinition> with = null)
        {
            var i = ScriptableObject.CreateInstance<ItemDefinition>();
            i.id = id; i.maxStack = 20;
            with?.Invoke(i);
            made.Add(i);
            return i;
        }

        private static Barter.Trader With(params (ItemDefinition item, int count)[] things)
        {
            var bag = new Inventory(12, 100f);
            foreach (var t in things) bag.AddStack(new ItemStack(t.item, t.count, 0.0));
            return new Barter.Trader { Bag = bag };
        }

        private Barter.Trader Hurt(Barter.Trader t) { t.Hurt = true; return t; }

        [Test]
        public void NothingNeededMeansNoSwap()
        {
            var stone = Item("stone");
            Assert.IsNull(Barter.Find(With((stone, 5)), With((stone, 5)), settings, 0.0));
        }

        [Test]
        public void EachGetsWhatTheyNeed()
        {
            var spear = Item("spear", i => { i.toolType = ToolType.Spear; i.damage = 30f; });
            var club = Item("club", i => { i.toolType = ToolType.Spear; i.damage = 10f; });
            var herb = Item("herb", i => i.treatsWounds = true);
            var deal = Barter.Find(With((herb, 3), (club, 1)), Hurt(With((spear, 2))), settings, 0.0);
            Assert.AreEqual("spear", deal.take[0].item);
            Assert.AreEqual("herb", deal.give[0].item);
        }

        [Test]
        public void TheOnlyWeaponIsNeverGivenAway()
        {
            var spear = Item("spear", i => { i.toolType = ToolType.Spear; i.damage = 30f; });
            var stone = Item("stone");
            Assert.IsNull(Barter.Find(With((stone, 9)), With((spear, 1)), settings, 0.0));
        }

        [Test]
        public void TheOnlyOneOfAToolIsNeverGivenAway()
        {
            var spear = Item("spear", i => { i.toolType = ToolType.Spear; i.damage = 30f; });
            var knife = Item("knife", i => { i.toolType = ToolType.Knife; i.damage = 10f; i.maxStack = 1; });
            var herb = Item("herb", i => i.treatsWounds = true);
            var deal = Barter.Find(Hurt(With((spear, 1), (knife, 1))), With((herb, 2)), settings, 0.0);
            Assert.AreEqual(0, deal.give.Count);
        }

        [Test]
        public void HealingIsSharedForNothing_AWeaponIsNot()
        {
            var herb = Item("herb", i => i.treatsWounds = true);
            var spear = Item("spear", i => { i.toolType = ToolType.Spear; i.damage = 30f; });
            var gift = Barter.Find(Hurt(With()), With((herb, 2)), settings, 0.0);
            Assert.AreEqual("herb", gift.take[0].item);
            Assert.AreEqual(0, gift.give.Count);
            Assert.IsNull(Barter.Find(With(), With((spear, 2)), settings, 0.0));
        }
    }
}
