using LastEmber.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LastEmber.Tests
{
    public class DynamicSkyTests
    {
        private const string SettingsPath = "Assets/_Game/Data/Settings/TimeSettings.asset";

        private static OutdoorLight At(float sunElevation, float moonShare = 0f, float overcast = 0f)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TimeSettings>(SettingsPath);
            Assert.IsNotNull(settings, "Run Tools/Last Ember/2. Build Prototype to create TimeSettings.");
            Assert.IsNotNull(settings.atmosphere, "Run Tools/Last Ember/Update Graphics to bake the sky.");
            float e = sunElevation * Mathf.Deg2Rad;
            return OutdoorLight.At(settings, new Vector3(Mathf.Cos(e), Mathf.Sin(e), 0f), new Vector3(-0.6f, 0.8f, 0f),
                moonShare, 0f, overcast, 0.8f, 0f);
        }

        [Test]
        public void NoonSkyIsBlueAndSunIsNearlyWhite()
        {
            var noon = At(50f);
            Assert.Greater(noon.up.b, noon.up.r * 1.5f, "Shade should be lit by blue sky.");
            Assert.That(noon.sun.b / noon.sun.r, Is.InRange(0.6f, 0.95f));
            Assert.Greater(noon.sun.grayscale, noon.up.grayscale * 2f, "Sunlight should be much stronger than the shade.");
        }

        [Test]
        public void SunsetIsRedTowardsTheSunAndBluerAwayFromIt()
        {
            var dusk = At(2f);
            Color towards = dusk.Horizon(Vector3.right), away = dusk.Horizon(Vector3.left);
            Assert.Greater(dusk.sun.r, dusk.sun.b * 5f);
            Assert.Greater(towards.r, towards.b * 3f);
            Assert.Greater(towards.grayscale, away.grayscale);
            Assert.Less(away.r / away.b, towards.r / towards.b);
        }

        [Test]
        public void LightFadesSmoothlyFromDayToNightButNeverToBlack()
        {
            float before = float.MaxValue;
            for (float e = 50f; e >= -30f; e -= 1f)
            {
                float now = At(e).up.grayscale;
                Assert.Less(now, before * 1.12f, $"The shade got brighter as the sun sank to {e} degrees.");
                before = now;
            }
            Assert.Greater(before, 0.002f);
            Assert.Greater(At(-30f, moonShare: 1f).up.grayscale, before, "A full moon should light the night.");
        }

        [Test]
        public void CloudsTakeTheSunAndTurnTheLightGrey()
        {
            Color clear = At(40f).up, grey = At(40f, overcast: 1f).up;
            Assert.Less(At(40f, overcast: 1f).sun.grayscale, At(40f).sun.grayscale * 0.3f);
            Assert.Less(Mathf.Abs(grey.b / grey.r - 1f), Mathf.Abs(clear.b / clear.r - 1f) * 0.3f);
        }
    }
}
