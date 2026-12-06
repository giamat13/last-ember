using LastEmber.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class DynamicSkyTests
    {
        private const string SettingsPath = "Assets/_Game/Data/Settings/TimeSettings.asset";

        private static TimeSettings LoadSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<TimeSettings>(SettingsPath);
            Assert.IsNotNull(settings, "Run Tools/Last Ember/2. Build Prototype to create TimeSettings.");
            return settings;
        }

        private static float Hour(float hour) => hour / 24f;

        [Test]
        public void SkyboxTintHasWarmDawnAndDuskAndCoolDaylight()
        {
            var settings = LoadSettings();
            Assert.IsNotNull(settings.skyboxTint, "Skybox tint gradient is missing.");

            Color dawn = settings.skyboxTint.Evaluate(Hour(6.3f));
            Color day = settings.skyboxTint.Evaluate(Hour(12f));
            Color dusk = settings.skyboxTint.Evaluate(Hour(20.2f));

            Assert.Greater(dawn.r, dawn.b, "Dawn should be warm near the horizon.");
            Assert.Greater(day.b, day.r, "Daylight should retain a natural blue tint.");
            Assert.Greater(dusk.r, dusk.b, "Sunset should be warm near the horizon.");
            Assert.Greater(Vector4.Distance(dawn, day), 0.1f, "The sky should visibly change during the day.");
            Assert.Greater(Vector4.Distance(dusk, day), 0.1f, "The sky should visibly change at sunset.");
        }

        [Test]
        public void SkyboxGroundColourFollowsTheSameWarmHorizonTransitions()
        {
            var settings = LoadSettings();
            Assert.IsNotNull(settings.skyboxGroundColor, "Skybox ground gradient is missing.");

            Color dawn = settings.skyboxGroundColor.Evaluate(Hour(6.3f));
            Color day = settings.skyboxGroundColor.Evaluate(Hour(12f));
            Color dusk = settings.skyboxGroundColor.Evaluate(Hour(20.2f));

            Assert.Greater(dawn.r, dawn.b);
            Assert.Greater(day.b, day.r);
            Assert.Greater(dusk.r, dusk.b);
        }

        [Test]
        public void SkyboxExposureFadesAtNightAndRisesWithTheSun()
        {
            var curve = LoadSettings().skyboxExposureByElevation;
            Assert.IsNotNull(curve, "Skybox exposure curve is missing.");

            Assert.Less(curve.Evaluate(-20f), curve.Evaluate(0f), "The horizon should be brighter than deep night.");
            Assert.Less(curve.Evaluate(0f), curve.Evaluate(20f), "The sky should brighten as the sun rises.");
            Assert.That(curve.Evaluate(20f), Is.InRange(0.9f, 1.2f));
        }

        [Test]
        public void AtmosphereGetsThickerAroundTheHorizon()
        {
            var curve = LoadSettings().skyboxAtmosphereByElevation;
            Assert.IsNotNull(curve, "Skybox atmosphere curve is missing.");

            float horizon = curve.Evaluate(0f);
            Assert.Greater(horizon, curve.Evaluate(-20f), "Dawn/dusk should have a stronger atmospheric band.");
            Assert.Greater(horizon, curve.Evaluate(20f), "Midday should have a thinner atmosphere than the horizon.");
        }
    }
}
