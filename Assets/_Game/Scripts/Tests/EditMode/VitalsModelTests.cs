using LastEmber.Survival;
using LastEmber.Crafting;
using LastEmber.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class VitalsModelTests
    {
        private SurvivalSettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<SurvivalSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        private static VitalsModel.TickInput Hours(float h, float tempC) =>
            new VitalsModel.TickInput { GameHours = h, EffectiveTemperatureC = tempC };

        [Test]
        public void Rain_Soaks_UnlessCovered_AndFireDries()
        {
            var v = new VitalsModel(settings);
            var t = Hours(1f, settings.comfortTemperatureC);
            t.Rain = 1f;
            v.Tick(t);
            Assert.AreEqual(settings.wetnessGainInRainPerHour, v.Wetness, 0.01f);
            t.NearFire = true;
            v.Tick(t);
            Assert.AreEqual(0f, v.Wetness, 0.01f);
            t.NearFire = false; t.CoveredWithHide = true;
            v.Tick(t);
            Assert.AreEqual(0f, v.Wetness, 0.01f);
        }

        [Test]
        public void SunDriesFasterAndWetHideInsulatesHalf()
        {
            var v = new VitalsModel(settings) { Wetness = VitalsModel.Max };
            var t = Hours(1f, settings.comfortTemperatureC);
            t.InSun = true;
            v.Tick(t);
            Assert.AreEqual(VitalsModel.Max - settings.wetnessDryInSunPerHour, v.Wetness, 0.01f);

            // standing in water keeps a soaked player soaked, so only the hide differs
            float Lost(float wetness, bool hide)
            {
                var m = new VitalsModel(settings) { Wetness = wetness, Warmth = VitalsModel.Max };
                var i = Hours(0.1f, settings.comfortTemperatureC - 10f);
                i.InWater = true; i.CoveredWithHide = hide;
                if (wetness <= 0f) i.InWater = false;
                m.Tick(i);
                return VitalsModel.Max - m.Warmth;
            }
            float hideShare = 1f - settings.hideCoverWarmthRateMultiplier;
            Assert.AreEqual(1f - hideShare, Lost(0f, true) / Lost(0f, false), 0.01f);
            Assert.AreEqual(1f - hideShare * settings.wetInsulationShare, Lost(VitalsModel.Max, true) / Lost(VitalsModel.Max, false), 0.01f);
        }

        [Test]
        public void UntreatedWoundGetsInfectedAndPasses()
        {
            var v = new VitalsModel(settings);
            Assert.IsFalse(v.Wound(settings.woundMinDamage - 1f));
            Assert.IsTrue(v.Wound(settings.woundMinDamage));
            Assert.IsTrue(v.Tick(Hours(settings.woundInfectionDelayHours, settings.comfortTemperatureC)).InfectionStarted);
            v.Treat(true, false); // plantain is too weak now
            Assert.IsTrue(v.IsInfected);
            v.Health = v.Hunger = v.Thirst = VitalsModel.Max; // a whole day with no food or water would kill first
            Assert.IsTrue(v.Tick(Hours(settings.infectionHours, settings.comfortTemperatureC)).InfectionPassed);
        }

        [Test]
        public void TreatedWoundStaysClean()
        {
            var v = new VitalsModel(settings);
            v.Wound(settings.woundMinDamage);
            v.Treat(true, false);
            Assert.IsFalse(v.Tick(Hours(settings.woundInfectionDelayHours, settings.comfortTemperatureC)).InfectionStarted);
        }

        [Test]
        public void NeedsAboveMaxStayUntilSpent()
        {
            var v = new VitalsModel(settings) { Hunger = 500f, Health = 300f };
            v.Eat(10f); // food never pushes a need further above its max
            Assert.AreEqual(500f, v.Hunger, 0.01f);
            v.Damage(1f);
            Assert.Greater(v.Health, VitalsModel.Max);
            v.Hunger = 50f;
            v.Eat(80f);
            Assert.AreEqual(VitalsModel.Max, v.Hunger, 0.01f);
        }

        [Test]
        public void HungerAndThirstDrainOverTime()
        {
            var v = new VitalsModel(settings);
            v.Tick(Hours(2f, settings.comfortTemperatureC));
            Assert.AreEqual(100f - settings.hungerDrainPerHour * 2f, v.Hunger, 0.01f);
            Assert.AreEqual(100f - settings.thirstDrainPerHour * 2f, v.Thirst, 0.01f);
        }

        [Test]
        public void EatingCanRestoreOrDamageHealth()
        {
            var v = new VitalsModel(settings) { Health = 50f };
            v.Eat(0f, 0f, -10f);
            Assert.AreEqual(40f, v.Health);
            v.Eat(0f, 0f, 20f);
            Assert.AreEqual(60f, v.Health);
        }

        [Test]
        public void DehydrationBlurIncreasesAsThirstFalls()
        {
            var v = new VitalsModel(settings);
            v.Thirst = settings.lowThreshold;
            Assert.AreEqual(0f, v.DehydrationBlur01, 0.001f);
            v.Thirst = settings.lowThreshold * 0.5f;
            Assert.AreEqual(0.5f, v.DehydrationBlur01, 0.001f);
            v.Thirst = 0f;
            Assert.AreEqual(1f, v.DehydrationBlur01, 0.001f);
            v.Thirst = VitalsModel.Max;
            Assert.AreEqual(0f, v.DehydrationBlur01, 0.001f);
        }

        [Test]
        public void NoWaterKills()
        {
            var v = new VitalsModel(settings) { Thirst = 0f };
            for (int i = 0; i < 200 && !v.IsDead; i++) v.Tick(Hours(1f, settings.comfortTemperatureC));
            Assert.IsTrue(v.IsDead);
        }

        [Test]
        public void NoFoodKills()
        {
            var v = new VitalsModel(settings) { Hunger = 0f };
            for (int i = 0; i < 200 && !v.IsDead; i++)
            {
                v.Drink(100f);
                v.Tick(Hours(1f, settings.comfortTemperatureC));
            }
            Assert.IsTrue(v.IsDead);
        }

        [Test]
        public void ColdNightWithoutFireKills()
        {
            var v = new VitalsModel(settings);
            for (int i = 0; i < 48 && !v.IsDead; i++)
            {
                v.Hunger = v.Thirst = VitalsModel.Max; // fed without eating: a meal would also heal
                v.Tick(Hours(1f, -10f));
            }
            Assert.IsTrue(v.IsDead);
        }

        [Test]
        public void NightByTheFireIsSurvivable()
        {
            var v = new VitalsModel(settings) { Warmth = 40f };
            for (int i = 0; i < 10; i++)
            {
                v.Eat(100f, 100f);
                v.Tick(new VitalsModel.TickInput { GameHours = 1f, EffectiveTemperatureC = 21f, NearFire = true });
            }
            Assert.IsFalse(v.IsDead);
            Assert.Greater(v.Warmth, 40f);
        }

        [Test]
        public void HideCoverSlowsWarmthLossInCold()
        {
            const float initialWarmth = 70f;
            var uncovered = new VitalsModel(settings) { Warmth = initialWarmth };
            var covered = new VitalsModel(settings) { Warmth = initialWarmth };
            float coldTemperature = settings.comfortTemperatureC - 10f;

            uncovered.Tick(Hours(1f, coldTemperature));
            covered.Tick(new VitalsModel.TickInput
            {
                GameHours = 1f,
                EffectiveTemperatureC = coldTemperature,
                CoveredWithHide = true
            });

            float normalLoss = initialWarmth - uncovered.Warmth;
            Assert.Greater(normalLoss, 0f);
            Assert.AreEqual(normalLoss * settings.hideCoverWarmthRateMultiplier,
                initialWarmth - covered.Warmth, 0.01f);
        }

        [Test]
        public void HideCoverSlowsWarmthGainInHeat()
        {
            const float initialWarmth = 30f;
            var uncovered = new VitalsModel(settings) { Warmth = initialWarmth };
            var covered = new VitalsModel(settings) { Warmth = initialWarmth };
            float hotTemperature = settings.comfortTemperatureC + 10f;

            uncovered.Tick(Hours(1f, hotTemperature));
            covered.Tick(new VitalsModel.TickInput
            {
                GameHours = 1f,
                EffectiveTemperatureC = hotTemperature,
                CoveredWithHide = true
            });

            float normalGain = uncovered.Warmth - initialWarmth;
            Assert.Greater(normalGain, 0f);
            Assert.AreEqual(normalGain * settings.hideCoverWarmthRateMultiplier,
                covered.Warmth - initialWarmth, 0.01f);
        }

        [Test]
        public void HideCoverRequiresTheTechnologyToBeDiscovered()
        {
            var technology = ScriptableObject.CreateInstance<RecipeDefinition>();
            technology.id = PlayerVitals.HideCoverTechnologyId;
            try
            {
                var book = new RecipeBook(new[] { technology });
                Assert.IsFalse(PlayerVitals.HasHideCoverTechnology(book));
                Assert.IsTrue(book.Learn(PlayerVitals.HideCoverTechnologyId));
                Assert.IsTrue(PlayerVitals.HasHideCoverTechnology(book));
            }
            finally
            {
                Object.DestroyImmediate(technology);
            }
        }

        [Test]
        public void SprintingUsesStaminaAndItComesBack()
        {
            var v = new VitalsModel(settings);
            v.TickStamina(5f, true);
            float after = v.Stamina;
            Assert.Less(after, 100f);
            v.TickStamina(settings.staminaRegenDelay + 0.01f, false);
            v.TickStamina(2f, false);
            Assert.Greater(v.Stamina, after);
        }

        [Test]
        public void DeadVitalsDoNotChange()
        {
            var v = new VitalsModel(settings) { Health = 0f, Hunger = 50f };
            v.Tick(Hours(5f, -20f));
            Assert.AreEqual(50f, v.Hunger);
        }
    }
}
