using LastEmber.Crafting;
using LastEmber.Survival;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class MushroomTests
    {
        [Test]
        public void UnknownMushroomShowsItsLookUntilEaten()
        {
            var m = ScriptableObject.CreateInstance<ItemDefinition>();
            m.id = "t_shroom"; m.displayName = "Death cap"; m.unknownName = "Pale green mushroom";
            ItemKnowledge.Restore(null);
            Assert.AreEqual("Pale green mushroom", ItemKnowledge.Name(m));
            Assert.IsTrue(ItemKnowledge.Learn(m.id));
            Assert.IsFalse(ItemKnowledge.Learn(m.id));
            Assert.AreEqual("Death cap", ItemKnowledge.Name(m));
            ItemKnowledge.Restore(new[] { "other" });
            Assert.IsFalse(ItemKnowledge.IsKnown(m));
            Object.DestroyImmediate(m);
        }

        [Test]
        public void OnlyAKnownPoisonousMushroomLooksPoisonous()
        {
            var bad = ScriptableObject.CreateInstance<ItemDefinition>();
            bad.id = "t_bad"; bad.unknownName = "Brown mushroom"; bad.poisonChance = 0.5f;
            var good = ScriptableObject.CreateInstance<ItemDefinition>();
            good.id = "t_good"; good.unknownName = "Brown mushroom";
            int changed = 0;
            System.Action count = () => changed++;
            ItemKnowledge.Changed += count;
            ItemKnowledge.Restore(null);
            Assert.IsFalse(ItemKnowledge.KnownPoisonous(bad));
            ItemKnowledge.Learn(bad.id); ItemKnowledge.Learn(good.id);
            Assert.IsTrue(ItemKnowledge.KnownPoisonous(bad));
            Assert.IsFalse(ItemKnowledge.KnownPoisonous(good));
            Assert.AreEqual(3, changed);
            ItemKnowledge.Changed -= count;
            ItemKnowledge.Restore(null);
            Object.DestroyImmediate(bad); Object.DestroyImmediate(good);
        }

        [Test]
        public void DeadlyPoisonWaitsThenLastsLonger()
        {
            var s = ScriptableObject.CreateInstance<SurvivalSettings>();
            var v = new VitalsModel(s);
            v.PoisonLater(6f, 4f);
            var r = v.Tick(new VitalsModel.TickInput { GameHours = 5f, EffectiveTemperatureC = 21f });
            Assert.IsFalse(v.IsPoisoned); Assert.IsFalse(r.DelayedPoisonStarted);
            r = v.Tick(new VitalsModel.TickInput { GameHours = 1.5f, EffectiveTemperatureC = 21f });
            Assert.IsTrue(r.DelayedPoisonStarted);
            Assert.Greater(v.PoisonHoursLeft, s.poisonDurationHours * 3f);
            v.Poison();  // a light poisoning never shortens a bad one
            Assert.Greater(v.PoisonHoursLeft, s.poisonDurationHours * 3f);
            Object.DestroyImmediate(s);
        }
    }
}
