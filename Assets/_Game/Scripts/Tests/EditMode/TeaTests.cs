using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.Tests
{
    public class TeaTests
    {
        private TeaSettings s;
        private readonly List<Object> made = new List<Object>();

        private ItemDefinition Item(string id)
        {
            var it = ScriptableObject.CreateInstance<ItemDefinition>();
            it.id = id;
            made.Add(it);
            return it;
        }

        [SetUp]
        public void SetUp()
        {
            s = ScriptableObject.CreateInstance<TeaSettings>();
            made.Add(s);
            var yarrow = Item("yarrow"); var plantain = Item("plantain"); var marigold = Item("marsh_marigold");
            marigold.healthChange = -5f;
            s.ingredients.Add(new TeaIngredient { item = yarrow, health = 4f, treatsWounds = true, bitterAfterMinutes = 10f });
            s.ingredients.Add(new TeaIngredient { item = plantain, health = 6f });
            s.ingredients.Add(new TeaIngredient { item = marigold, keepsPoison = true });
            s.blends.Add(new TeaBlend { nameKey = "tea.blend.wound", a = yarrow, b = plantain, health = 10f, curesInfection = true });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void MoreOfOneIsStronger_DifferentOnesCountLess()
        {
            float one = TeaModel.Effect(new[] { "yarrow" }, TeaStage.Perfect, 5f, s).health;
            float two = TeaModel.Effect(new[] { "yarrow", "yarrow" }, TeaStage.Perfect, 5f, s).health;
            Assert.AreEqual(4f, one, 0.01f);
            Assert.AreEqual(8f, two, 0.01f);
            s.blends.Clear();
            float mixed = TeaModel.Effect(new[] { "yarrow", "plantain" }, TeaStage.Perfect, 5f, s).health;
            Assert.AreEqual((4f + 6f) * 0.75f, mixed, 0.01f);
        }

        [Test]
        public void WoundBlend_HealsMoreAndHasItsName()
        {
            var e = TeaModel.Effect(new[] { "yarrow", "plantain" }, TeaStage.Perfect, 5f, s);
            Assert.AreEqual("tea.blend.wound", e.blendKey);
            Assert.IsTrue(e.treatsWounds && e.curesInfection);
            Assert.Greater(e.health, 10f);
        }

        [Test]
        public void ShortSteep_IsWeak_LongSteep_IsBitter()
        {
            float quick = TeaModel.Effect(new[] { "yarrow" }, TeaStage.Perfect, 0f, s).health;
            Assert.AreEqual(4f * s.steepFloor, quick, 0.01f);
            var plain = TeaModel.Effect(new[] { "yarrow" }, TeaStage.Perfect, 5f, s);
            var bitter = TeaModel.Effect(new[] { "yarrow" }, TeaStage.Perfect, 30f, s);
            Assert.IsFalse(plain.bitter);
            Assert.IsTrue(bitter.bitter);
            Assert.Less(bitter.thirst, plain.thirst);
        }

        [Test]
        public void Temperature_SetsWarmthAndBurns()
        {
            Assert.IsTrue(TeaModel.Effect(new string[0], TeaStage.Boiling, 0f, s).burns);
            Assert.AreEqual(s.hotWarmth, TeaModel.Effect(new string[0], TeaStage.Perfect, 0f, s).warmth, 0.01f);
            Assert.AreEqual(s.hotWarmth * s.warmFraction, TeaModel.Effect(new string[0], TeaStage.Warm, 0f, s).warmth, 0.01f);
            Assert.AreEqual(0f, TeaModel.Effect(new string[0], TeaStage.Cold, 0f, s).warmth, 0.01f);
            Assert.AreEqual(s.waterThirst, TeaModel.Effect(new string[0], TeaStage.Cold, 0f, s).thirst, 0.01f);
        }

        [Test]
        public void PoisonStays_UnknownIdsIgnored()
        {
            var e = TeaModel.Effect(new[] { "marsh_marigold", "gone_item" }, TeaStage.Perfect, 5f, s);
            Assert.AreEqual(1, e.poisons.Count);
        }

        [Test]
        public void Cooling_ClayKeepsHeatLongerThanBark_WindAndBlowingCoolFaster()
        {
            CupState Hot() => new CupState { filled = true, heatC = 80f };
            var bark = Hot(); var clay = Hot(); var windy = Hot(); var blown = Hot();
            TeaModel.Cool(bark, 60f, 5f, 300f, 0f, false, s);
            TeaModel.Cool(clay, 60f, 5f, 480f, 0f, false, s);
            TeaModel.Cool(windy, 60f, 5f, 300f, 1f, false, s);
            TeaModel.Cool(blown, 5f, 5f, 300f, 0f, true, s);
            Assert.Greater(clay.heatC, bark.heatC);
            Assert.Less(windy.heatC, bark.heatC);
            Assert.AreEqual(5f + 75f * Mathf.Exp(-60f / 300f), bark.heatC, 0.01f);
            Assert.Less(blown.heatC, 80f - 5f);
            // a few hours in mild air: cold
            TeaModel.Cool(bark, 600f, 5f, 300f, 0f, false, s);
            Assert.AreEqual(TeaStage.Cold, TeaModel.Stage(bark, s));
        }

        [Test]
        public void Freezes_InFrost_AndThawsInWarmth()
        {
            var c = new CupState { filled = true, heatC = 20f };
            float t = 0f;
            while (c.ice01 < 1f && t < 5000f) { TeaModel.Cool(c, 5f, -15f, 300f, 0f, false, s); t += 5f; }
            Assert.AreEqual(TeaStage.Frozen, TeaModel.Stage(c, s));
            Assert.Greater(t, s.freezeMinutesAtMinus15);
            Assert.Less(t, s.freezeMinutesAtMinus15 + 1000f);
            float thaw = 0f;
            while (c.ice01 > 0f && thaw < 5000f) { TeaModel.Cool(c, 5f, 15f, 300f, 0f, false, s); thaw += 5f; }
            Assert.AreEqual(s.thawMinutesAt15, thaw, 5f);
            TeaModel.Cool(c, 300f, 15f, 300f, 0f, false, s);
            Assert.Greater(c.heatC, 5f);
        }

        [Test]
        public void Reheat_OnFire_MeltsAndHeats()
        {
            var c = new CupState { filled = true, heatC = 0f, ice01 = 1f };
            TeaModel.Cool(c, 600f, 90f, 30f, 0f, false, s);
            Assert.AreEqual(0f, c.ice01);
            Assert.AreEqual(TeaStage.Boiling, TeaModel.Stage(c, s));
        }

        [Test]
        public void ClayDriesFasterByFire_SlowerInRain_SkilledHandsCrackLess()
        {
            Assert.AreEqual(10f * s.dryFireFactor, TeaModel.DryStep(10f, true, 0f, s), 0.01f);
            Assert.AreEqual(10f * s.dryRainFactor, TeaModel.DryStep(10f, false, 1f, s), 0.01f);
            Assert.AreEqual(0.25f, TeaModel.CrackChance(0.25f, 0f, s), 0.001f);
            Assert.Less(TeaModel.CrackChance(0.25f, 1f, s), 0.25f);
        }

        [Test]
        public void Save_KeepsCup_AndOldSavesLoad()
        {
            var save = new StackSave { item = "clay_cup", count = 1, cup = new CupState { filled = true, contents = "yarrow,plantain", heatC = 52f, ice01 = 0.3f, boiled = true } };
            var back = JsonUtility.FromJson<StackSave>(JsonUtility.ToJson(save));
            Assert.IsTrue(back.cup.filled);
            Assert.AreEqual("yarrow,plantain", back.cup.contents);
            Assert.AreEqual(52f, back.cup.heatC, 0.001f);
            Assert.AreEqual(0.3f, back.cup.ice01, 0.001f);

            var old = JsonUtility.FromJson<StackSave>("{\"item\":\"stick\",\"count\":3,\"durabilityLeft\":0}");
            Assert.IsNotNull(old.cup);
            Assert.IsFalse(old.cup.filled);

            var fire = JsonUtility.FromJson<StructureSave>(JsonUtility.ToJson(new StructureSave { recipe = "campfire", firingItem = "mud_cup", firingMinutes = 30f }));
            Assert.AreEqual("mud_cup", fire.firingItem);
            Assert.AreEqual(30f, fire.firingMinutes, 0.001f);
            var oldFire = JsonUtility.FromJson<StructureSave>("{\"recipe\":\"campfire\"}");
            Assert.IsTrue(string.IsNullOrEmpty(oldFire.firingItem));
        }
    }
}
