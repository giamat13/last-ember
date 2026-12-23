using NUnit.Framework;
using UnityEngine;
using LastEmber.Survival;

namespace LastEmber.Tests
{
    /// <summary>It gets colder on the way up a mountain (#62).</summary>
    public class MountainColdTests
    {
        private TemperatureSettings settings, before;

        [SetUp] public void SetUp()
        {
            before = TemperatureService.Settings;
            TemperatureService.Settings = settings = ScriptableObject.CreateInstance<TemperatureSettings>();
        }

        [TearDown] public void TearDown()
        {
            TemperatureService.Settings = before;
            Object.DestroyImmediate(settings);
        }

        private static float At(float y) => TemperatureService.AmbientAt(new Vector3(0f, y, 0f), true);

        [Test] public void EveryMetreUp_IsColderByTheSameStep()
        {
            float water = settings.coolingFromY;
            Assert.AreEqual(At(water) - settings.coolingPerMetre * 10f, At(water + 10f), 0.001f);
            Assert.AreEqual(At(water) - settings.coolingPerMetre * 75f, At(water + 75f), 0.001f);
        }

        [Test] public void BelowTheWaterLevel_IsNotWarmer() => Assert.AreEqual(At(settings.coolingFromY), At(settings.coolingFromY - 10f), 0.001f);
    }
}
