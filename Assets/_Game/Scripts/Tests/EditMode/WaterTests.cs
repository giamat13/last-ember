using LastEmber.Core;
using LastEmber.Survival;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class WaterTests
    {
        [Test]
        public void StillWaterIsRiskierThanFlowing()
        {
            var s = ScriptableObject.CreateInstance<SurvivalSettings>();
            float river = s.WaterSicknessChance(WaterSource.River, 1f, 0f);
            float lake = s.WaterSicknessChance(WaterSource.Lake, 1f, 0f);
            float bog = s.WaterSicknessChance(WaterSource.Bog, 1f, 0f);
            Assert.Less(river, lake);
            Assert.Less(lake, bog);
            Assert.AreEqual(river, s.WaterSicknessChance(WaterSource.Spring, 1f, 0f));
            Assert.Less(s.WaterSicknessChance(WaterSource.Bog, 1.5f, 0f), bog);
            Assert.Less(s.WaterSicknessChance(WaterSource.Bog, 1f, 1f), bog);
            Assert.AreEqual(WaterSource.River, new CupState().source);  // old saves
            Object.DestroyImmediate(s);
        }
    }
}
