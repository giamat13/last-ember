using System.Collections.Generic;
using LastEmber.Crafting;
using LastEmber.Survival;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class SleepTests
    {
        private SurvivalSettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<SurvivalSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        private VitalsModel.TickInput Hours(float h, bool sleeping, float quality = 1f) => new VitalsModel.TickInput
            { GameHours = h, EffectiveTemperatureC = settings.comfortTemperatureC, Sleeping = sleeping, SleepQuality = quality };

        [Test]
        public void RestDrainsAwakeAndComesBackAsleep()
        {
            var v = new VitalsModel(settings);
            v.Tick(Hours(10f, false));
            Assert.AreEqual(100f - settings.restDrainPerHour * 10f, v.Rest, 0.01f);
            v.Tick(Hours(2f, true));
            Assert.AreEqual(60f + settings.sleepRestPerHour * 2f, v.Rest, 0.01f);
            v.Tick(Hours(10f, true));
            Assert.AreEqual(VitalsModel.Max, v.Rest, 0.01f);
        }

        [Test]
        public void ConditionsDecideHowDeepYouSleep()
        {
            var snug = new VitalsModel(settings) { Warmth = 80f };
            Assert.AreEqual(1f, snug.SleepComfort(true, false, 0f, out var none), 0.001f);
            Assert.AreEqual(VitalsModel.SleepTrouble.None, none);
            Assert.Less(snug.SleepComfort(false, false, 0f, out var open), 1f);
            Assert.AreEqual(VitalsModel.SleepTrouble.Exposed, open);
            Assert.Less(snug.SleepComfort(false, false, 1f, out _), snug.SleepComfort(false, false, 0f, out _));
            var cold = new VitalsModel(settings) { Warmth = 5f, Wetness = 20f };
            Assert.Less(cold.SleepComfort(true, false, 0f, out var trouble), 0.6f);
            Assert.AreEqual(VitalsModel.SleepTrouble.Cold, trouble);
        }

        [Test]
        public void GroundSleepRestsLessThanABed()
        {
            var bed = new VitalsModel(settings) { Rest = 0f };
            var ground = new VitalsModel(settings) { Rest = 0f };
            bed.Tick(Hours(4f, true, 1f));
            ground.Tick(Hours(4f, true, settings.groundSleepQuality));
            Assert.Greater(bed.Rest, ground.Rest);
        }

        [Test]
        public void SleepSlowsHungerAndThirstAndHealsFaster()
        {
            var awake = new VitalsModel(settings) { Health = 50f };
            var asleep = new VitalsModel(settings) { Health = 50f };
            awake.Tick(Hours(4f, false));
            asleep.Tick(Hours(4f, true));
            Assert.Greater(asleep.Hunger, awake.Hunger);
            Assert.Greater(asleep.Thirst, awake.Thirst);
            Assert.Greater(asleep.Health, awake.Health);
        }

        [Test]
        public void TiredEyesBlurAndStaminaComesBackSlower()
        {
            var rested = new VitalsModel(settings) { Stamina = 0f };
            var tired = new VitalsModel(settings) { Stamina = 0f, Rest = 0f };
            Assert.AreEqual(0f, rested.TiredBlur01);
            Assert.AreEqual(settings.tiredBlurMax, tired.TiredBlur01, 0.001f);
            rested.TickStamina(1f, false);
            tired.TickStamina(1f, false);
            Assert.Greater(rested.Stamina, tired.Stamina);
        }

        [Test]
        public void BodyTypeChangesHowFastYouTire()
        {
            var sapiens = new VitalsModel(settings) { RestDrainScale = 0.95f };
            var neanderthal = new VitalsModel(settings) { RestDrainScale = 1.1f };
            sapiens.Tick(Hours(10f, false));
            neanderthal.Tick(Hours(10f, false));
            Assert.Greater(sapiens.Rest, neanderthal.Rest);
        }

        [Test]
        public void CreativityBringsSleepIdeasMoreOften()
        {
            var a = ScriptableObject.CreateInstance<RecipeDefinition>();
            var m = new IdeaModel(new IdeaTuning());
            var one = new List<RecipeDefinition> { a };
            float roll = new IdeaTuning().sleepBaseChance * 1.2f; // misses a beginner, hits a master
            Assert.IsNull(m.PickSleepIdea(one, false, false, false, 1f, 0f, () => roll));
            Assert.AreEqual(a, m.PickSleepIdea(one, false, false, false, 1f, 1f, () => roll));
            Object.DestroyImmediate(a);
        }

        [Test]
        public void SleepBringsAtMostOneIdeaAndNoneWithoutLuck()
        {
            var a = ScriptableObject.CreateInstance<RecipeDefinition>();
            var b = ScriptableObject.CreateInstance<RecipeDefinition>();
            var m = new IdeaModel(new IdeaTuning());
            var possible = new List<RecipeDefinition> { a, b };
            Assert.IsNull(m.PickSleepIdea(possible, false, false, false, 1f, 0f, () => 0.99f));
            var idea = m.PickSleepIdea(possible, false, false, false, 1f, 0f, () => 0f);
            Assert.IsTrue(idea == a || idea == b);
            Assert.IsNull(m.PickSleepIdea(new List<RecipeDefinition>(), false, true, false, 1f, 0f, () => 0f));
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }
    }
}
