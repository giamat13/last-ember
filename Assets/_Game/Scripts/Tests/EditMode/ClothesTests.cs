using LastEmber.Crafting;
using LastEmber.Survival;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class ClothesTests
    {
        private SurvivalSettings settings;
        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<SurvivalSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void Clothes_LiftColdByInsulation_ButNeverPastComfort()
        {
            var v = new VitalsModel(settings);
            float comfort = settings.comfortTemperatureC;
            Assert.AreEqual(comfort - 14f, v.WithClothing(comfort - 20f, 6f), 0.01f);
            Assert.AreEqual(comfort, v.WithClothing(comfort - 5f, 20f), 0.01f);
            Assert.AreEqual(comfort + 10f, v.WithClothing(comfort + 10f, 20f), 0.01f); // hot: clothes do not warm further
            Assert.AreEqual(-10f, v.WithClothing(-10f, 0f), 0.01f);
        }

        [Test]
        public void WetClothes_KeepOnlyPartOfTheirInsulation()
        {
            var v = new VitalsModel(settings) { Wetness = VitalsModel.Max };
            float cold = settings.comfortTemperatureC - 30f;
            Assert.AreEqual(cold + 12f * settings.wetInsulationShare, v.WithClothing(cold, 12f), 0.01f);
        }
    }
}
