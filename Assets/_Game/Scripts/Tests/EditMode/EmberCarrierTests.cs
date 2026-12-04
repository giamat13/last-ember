using LastEmber.Crafting;
using LastEmber.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class EmberCarrierTests
    {
        private ItemDefinition ember, torch;

        [SetUp]
        public void SetUp()
        {
            ember = ScriptableObject.CreateInstance<ItemDefinition>();
            ember.burnMinutes = 100f; ember.smoulders = true; ember.weakAt = 0.75f;
            torch = ScriptableObject.CreateInstance<ItemDefinition>();
            torch.burnMinutes = 100f;
        }

        [TearDown] public void TearDown() { Object.DestroyImmediate(ember); Object.DestroyImmediate(torch); }

        private static ItemStack Lit(ItemDefinition i) => new ItemStack(i, 1, 0) { lit = true };

        [Test]
        public void EmberWarnsOnceThenDiesAndTheCarrierStays()
        {
            var s = Lit(ember);
            Assert.AreEqual(PlayerTorch.Burn.Burning, PlayerTorch.Tick(s, 70f, false));
            Assert.AreEqual(PlayerTorch.Burn.Weak, PlayerTorch.Tick(s, 10f, false));
            Assert.AreEqual(PlayerTorch.Burn.Burning, PlayerTorch.Tick(s, 10f, false));
            Assert.AreEqual(PlayerTorch.Burn.BurntDown, PlayerTorch.Tick(s, 20f, false));
            Assert.IsFalse(s.lit);
            Assert.AreEqual(0f, s.burnedMinutes);
        }

        [Test]
        public void SkillStretchesTheEmbersLife()
        {
            var s = Lit(ember);
            Assert.AreNotEqual(PlayerTorch.Burn.BurntDown, PlayerTorch.Tick(s, 120f, false, 1.3f));
            Assert.IsTrue(s.lit);
        }

        [Test]
        public void WaterKillsTheEmberButATorchKeepsItsBurnTime()
        {
            var e = Lit(ember); e.burnedMinutes = 30f;
            Assert.AreEqual(PlayerTorch.Burn.Doused, PlayerTorch.Tick(e, 1f, true));
            Assert.IsFalse(e.lit); Assert.AreEqual(0f, e.burnedMinutes);
            var t = Lit(torch); t.burnedMinutes = 30f;
            Assert.AreEqual(PlayerTorch.Burn.Doused, PlayerTorch.Tick(t, 1f, true));
            Assert.AreEqual(30f, t.burnedMinutes);
        }
    }
}
