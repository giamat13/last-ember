using LastEmber.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class SlopeSpeedTests
    {
        private PlayerSettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<PlayerSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void FlatGroundIsFullSpeed()
        {
            Assert.AreEqual(1f, settings.SlopeSpeedMultiplier(0f), 0.0001f);
        }

        [Test]
        public void UphillIsSlowerThanFlat()
        {
            float up = settings.SlopeSpeedMultiplier(0.5f);
            Assert.Less(up, 1f);
            Assert.Greater(up, settings.minSlopeSpeedMultiplier);
        }

        [Test]
        public void SteepDownhillIsSlowerThanFlatAndSlowerThanGentle()
        {
            float gentle = settings.SlopeSpeedMultiplier(-0.2f);
            float steep = settings.SlopeSpeedMultiplier(-1f);
            Assert.Less(steep, 1f);
            Assert.Less(steep, gentle);
        }

        [Test]
        public void UphillSlowsMoreThanTheSameDownhillGrade()
        {
            Assert.Less(settings.SlopeSpeedMultiplier(0.5f), settings.SlopeSpeedMultiplier(-0.5f));
        }

        [Test]
        public void NeverSlowerThanTheMinimum()
        {
            Assert.AreEqual(settings.minSlopeSpeedMultiplier, settings.SlopeSpeedMultiplier(10f), 0.0001f);
            Assert.AreEqual(settings.minSlopeSpeedMultiplier, settings.SlopeSpeedMultiplier(-10f), 0.0001f);
        }
    }
}
