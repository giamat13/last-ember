using NUnit.Framework;
using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Tests
{
    public class FlintTests
    {
        [Test]
        public void FlintBladeCountsAsASharpStone()
        {
            var sharp = ScriptableObject.CreateInstance<ItemDefinition>(); sharp.id = "sharp_stone"; sharp.maxStack = 5;
            var blade = ScriptableObject.CreateInstance<ItemDefinition>(); blade.id = "flint_blade"; blade.maxStack = 1;
            var inv = new Inventory(4, 100f);
            inv.Add(sharp, 1, 0); inv.Add(blade, 1, 0);
            var need = new ItemAmount(sharp, 2) { alt = blade };
            Assert.AreEqual(2, need.Held(inv));
            Assert.IsTrue(need.Take(inv));
            Assert.AreEqual(0, need.Held(inv));
        }
    }
}
