using NUnit.Framework;
using UnityEngine;
using LastEmber.Survival;

namespace LastEmber.Tests
{
    /// <summary>It gets colder on the way up a mountain (#62); the lowlands stay as they were.</summary>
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

        [Test] public void Lowlands_AreNotColder() => Assert.AreEqual(At(20f), At(settings.mountainFromY), 0.001f);

        [Test] public void Peaks_AreColderByTheFullOffset_AndNoMore()
        {
            Assert.AreEqual(At(20f) + settings.mountainOffset, At(settings.mountainFullY), 0.001f);
            Assert.AreEqual(At(settings.mountainFullY), At(settings.mountainFullY + 50f), 0.001f);
        }

        [Test] public void HalfWayUp_IsHalfAsCold() =>
            Assert.AreEqual(At(20f) + settings.mountainOffset * 0.5f, At((settings.mountainFromY + settings.mountainFullY) * 0.5f), 0.001f);
    }
}
