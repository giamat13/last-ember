using System.IO;
using System.Linq;
using LastEmber.AI;
using LastEmber.Core;
using NUnit.Framework;
using UnityEngine;

namespace LastEmber.Tests
{
    public class NightSkyTests
    {
        private static Vector3 Equatorial(float raDeg, float decDeg)
        {
            float ra = raDeg * Mathf.Deg2Rad, dec = decDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(dec) * Mathf.Cos(ra), Mathf.Cos(dec) * Mathf.Sin(ra), Mathf.Sin(dec));
        }

        [Test]
        public void TodayThePoleIsTheJ2000Pole()
        {
            Assert.Less(Vector3.Angle(SkyMath.PoleOfEpochJ2000(0f), Vector3.forward), 0.01f);
        }

        [Test]
        public void ThubanWasThePoleStarWhenThePyramidsWereBuilt()
        {
            // ~2800 BC: Thuban (alpha Draconis) sat within a fraction of a degree of the pole.
            Assert.Less(Vector3.Angle(SkyMath.PoleOfEpochJ2000(4800f), Equatorial(211.10f, 64.38f)), 2f);
        }

        [Test]
        public void InTheIceAgeThePoleWasNearVega()
        {
            Assert.Less(Vector3.Angle(SkyMath.PoleOfEpochJ2000(15000f), Equatorial(279.23f, 38.78f)), 10f);
        }

        [Test]
        public void ThePoleStandsAsHighAsTheLatitude()
        {
            Vector3 pole = SkyMath.DateToWorld(46f, 1.234f).MultiplyVector(Vector3.forward);
            Assert.AreEqual(Mathf.Sin(46f * Mathf.Deg2Rad), pole.y, 1e-4f);
            Assert.Greater(pole.z, 0f, "the pole is in the north");
        }

        [Test]
        public void AtNoonTheSunIsDueSouth()
        {
            float year = 0.3f;
            Vector3 sun = SkyMath.DateToWorld(46f, SkyMath.SiderealTime(12f, year))
                .MultiplyVector(SkyMath.EclipticToEquatorial(SkyMath.SunLongitude(year)));
            Assert.AreEqual(0f, sun.x, 1e-3f);
            Assert.Less(sun.z, 0f);
            Assert.Greater(sun.y, 0f);
        }

        [Test]
        public void FullMoonRisesInTheEveningAndStandsOppositeTheSun()
        {
            float year = 0.6f;
            Vector3 sun = SkyMath.EclipticToEquatorial(SkyMath.SunLongitude(year));
            Vector3 full = SkyMath.EclipticToEquatorial(SkyMath.MoonLongitude(year, Mathf.PI));
            Vector3 fresh = SkyMath.EclipticToEquatorial(SkyMath.MoonLongitude(year, 0f));
            Assert.AreEqual(180f, Vector3.Angle(sun, full), 0.1f);
            Assert.Less(Vector3.Angle(sun, fresh), 0.1f);
            Vector3 midnight = SkyMath.DateToWorld(46f, SkyMath.SiderealTime(0f, year)).MultiplyVector(full);
            Assert.Greater(midnight.y, 0f, "a full moon is up at midnight");
        }

        [Test]
        public void StarCatalogueHoldsTheRealBrightStars()
        {
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "_Game/Data/Sky/Stars_BSC5.txt"));
            var stars = NightSky.ParseCatalog(text, out float yearsAgo);
            Assert.AreEqual(15000f, yearsAgo);
            Assert.Greater(stars.Count, 9000);
            Assert.AreEqual(-1.46f, stars.Min(s => s.mag), 0.01f, "Sirius");
        }

        [Test]
        public void FogShortensSightOnlyForAnimalsThatRelyOnTheirEyes()
        {
            Assert.AreEqual(25f, AnimalSenses.FogLimitedRange(25f, 0f, 1f));
            Assert.AreEqual(25f, AnimalSenses.FogLimitedRange(25f, 0.01f, 1f), "light fog: 300 m visibility");
            Assert.AreEqual(10f, AnimalSenses.FogLimitedRange(25f, 0.3f, 1f), 1e-4f);
            Assert.AreEqual(25f, AnimalSenses.FogLimitedRange(25f, 0.3f, 0f));
            Assert.AreEqual(17.5f, AnimalSenses.FogLimitedRange(25f, 0.3f, 0.5f), 1e-4f);
        }
    }
}
