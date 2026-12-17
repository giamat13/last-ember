using NUnit.Framework;
using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Tests
{
    /// <summary>Snow weather (#126), the long storm (#145) and the snow laid on the ground.</summary>
    public class WeatherTests
    {
        private const int Dps = 6, Offset = 10;
        private WeatherSettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<WeatherSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        /// <summary>Season temperatures like the game's: spring 6, summer 14, autumn 4, winter -14, colder at night.</summary>
        private static float Air(double hours)
        {
            int season = (((int)System.Math.Floor((hours / 24.0 + Offset) / Dps)) % 4 + 4) % 4;
            float hour = (float)(((hours % 24.0) + 24.0) % 24.0);
            return new[] { 6f, 14f, 4f, -14f }[season] - 6f + 6f * Mathf.Cos((hour - 14f) / 24f * Mathf.PI * 2f);
        }

        private WeatherModel Model(int seed) => new WeatherModel(settings, seed, Dps, Offset, Air);

        /// <summary>Game hour at the start of a season of a year (0 spring .. 3 winter).</summary>
        private static double SeasonStart(int year, int season) => ((year * 4 + season) * (double)Dps - Offset) * 24.0;

        [Test]
        public void SameSeedSameSky_OtherSeedOtherSky()
        {
            var a = Model(42); var b = Model(42); var c = Model(43);
            bool differs = false;
            for (double h = SeasonStart(1, 3); h < SeasonStart(1, 3) + Dps * 24; h += 1.0)
            {
                Assert.AreEqual(a.SkyAt(h).snow, b.SkyAt(h).snow);
                if (Mathf.Abs(a.SkyAt(h).snow - c.SkyAt(h).snow) > 0.01f) differs = true;
            }
            Assert.IsTrue(differs);
        }

        [Test]
        public void NoSnowInSummer_SnowInWinter()
        {
            for (int seed = 1; seed <= 5; seed++)
            {
                var m = Model(seed);
                float summer = 0f, winter = 0f;
                for (double h = SeasonStart(1, 1); h < SeasonStart(1, 2); h += 1.0) summer = Mathf.Max(summer, m.SkyAt(h).snow);
                for (double h = SeasonStart(1, 3); h < SeasonStart(2, 0); h += 1.0) winter = Mathf.Max(winter, m.SkyAt(h).snow);
                Assert.AreEqual(0f, summer, "seed " + seed);
                Assert.Greater(winter, 0.3f, "seed " + seed);
                Assert.AreEqual(0f, m.DepthAt(SeasonStart(1, 1) + 30.0), "seed " + seed);
            }
        }

        [Test]
        public void SpringFlood_LiesInSpring_PeaksInMiddle_AndDrains()
        {
            int found = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = Model(seed);
                if (!m.FloodIn(1, out double start, out double end)) continue;
                found++;
                Assert.GreaterOrEqual(start, SeasonStart(1, 0));
                Assert.LessOrEqual(end, SeasonStart(1, 1) + 0.001);
                Assert.AreEqual(1f, m.SkyAt((start + end) / 2.0).flood, 0.001f);
                Assert.AreEqual(0f, m.SkyAt(end).flood, 0.001f);
            }
            Assert.Greater(found, 5);
            Assert.Less(found, 40);
        }

        [Test]
        public void LongStorm_LiesInWinter_BlowsHard_AndIsWarnedOf()
        {
            int found = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var m = Model(seed);
                if (!m.StormIn(1, out double start, out double end)) continue;
                found++;
                Assert.GreaterOrEqual(start, SeasonStart(1, 3));
                Assert.LessOrEqual(end, SeasonStart(2, 0) + 0.001);
                Assert.AreEqual(settings.stormDays * 24.0, end - start, 0.001);
                var mid = m.SkyAt((start + end) / 2.0);
                Assert.Greater(mid.blizzard, 0.8f);
                Assert.Greater(mid.storm, 0.8f);
                Assert.Greater(m.SkyAt(start - 1.0).warning, 0f);
                Assert.Greater(m.DepthAt(end), 0.2f, "three days of storm leave deep snow");
            }
            Assert.Greater(found, 10, "most winters have a long storm");
            Assert.Less(found, 40, "but not every winter");
        }

        [Test]
        public void Depth_StaysInRange_AndCacheMatchesFreshModel()
        {
            var m = Model(7);
            for (double h = SeasonStart(1, 2); h < SeasonStart(2, 1); h += 5.5)
            {
                float d = m.DepthAt(h);
                Assert.GreaterOrEqual(d, 0f);
                Assert.LessOrEqual(d, settings.maxDepth);
            }
            double t = SeasonStart(1, 3) + 50.25;
            Assert.AreEqual(Model(7).DepthAt(t), m.DepthAt(t), 1e-4f, "going back in time gives the same depth");
        }

        [Test]
        public void StrongWind_ComesNowAndThen_InEverySeason_SameForAll()
        {
            var a = Model(42); var b = Model(42);
            for (int season = 0; season < 4; season++)
            {
                int hours = 0, windy = 0;
                for (double h = SeasonStart(1, season); h < SeasonStart(1, season) + Dps * 24; h += 0.25, hours++)
                {
                    float g = a.SkyAt(h).gale;
                    Assert.AreEqual(g, b.SkyAt(h).gale);
                    Assert.That(g, Is.InRange(0f, 1f));
                    if (g > 0.5f) windy++;
                }
                Assert.That(windy / (float)hours, Is.InRange(0.01f, 0.35f), "season " + season);
            }
        }

        [Test]
        public void Wind_SlowsAgainst_HelpsBehind_PushesOnlyWhenStrong()
        {
            var p = ScriptableObject.CreateInstance<LastEmber.Player.PlayerSettings>();
            Assert.AreEqual(1f, p.WindSpeedMultiplier(-1f, 0.2f, 1f), 1e-5f);
            Assert.Less(p.WindSpeedMultiplier(-1f, 1f, 1f), p.WindSpeedMultiplier(-1f, 0.6f, 1f));
            Assert.Greater(p.WindSpeedMultiplier(1f, 1f, 1f), 1f);
            Assert.AreEqual(0f, p.WindPush(0.5f, 1f));
            Assert.AreEqual(p.windPushSpeed, p.WindPush(1f, 1f), 1e-5f);
            Assert.Less(p.WindPush(1f, 0.8f), p.WindPush(1f, 1f));
            Object.DestroyImmediate(p);
        }

        [Test]
        public void RainFogCloudsAndThunder_ComeAtTheRightTimes()
        {
            var m = Model(11);
            float rain = 0f, fog = 0f, cloud = 0f, thunder = 0f;
            bool clear = false;
            for (int i = 0; i < 4 * Dps * 24 * 4; i++)
            {
                double h = SeasonStart(1, 0) + i * 0.25;
                var sky = m.SkyAt(h);
                if (Air(h) < settings.snowMaxTemperature) Assert.AreEqual(0f, sky.rain, "no rain in frost");
                double hour = ((h % 24.0) + 24.0) % 24.0;
                if (sky.fog > 0f) Assert.That(hour, Is.InRange(settings.fogStartHours.x, settings.fogStartHours.y + settings.fogHours));
                Assert.GreaterOrEqual(sky.cloud, sky.rain);
                rain = Mathf.Max(rain, sky.rain); fog = Mathf.Max(fog, sky.fog);
                cloud = Mathf.Max(cloud, sky.cloud); thunder = Mathf.Max(thunder, sky.thunder);
                clear |= sky.cloud == 0f;
            }
            Assert.That(new[] { rain, fog, cloud, thunder }, Is.All.GreaterThan(0.9f));
            Assert.IsTrue(clear);
        }

        [Test]
        public void Lightning_StrikesOnlyInThunder_SameForAll()
        {
            var a = Model(11); var b = Model(11);
            int strikes = 0;
            long first = (long)(SeasonStart(1, 1) / settings.strikeSlotHours);
            for (long slot = first; slot < first + 8 * 4 * Dps * 24 * 4; slot++) // eight years
                for (int x = -1; x <= 1; x++)
                {
                    bool hit = a.StrikeIn(slot, x, 0, out float u, out float v);
                    Assert.AreEqual(hit, b.StrikeIn(slot, x, 0, out float u2, out _));
                    if (!hit) continue;
                    strikes++;
                    Assert.AreEqual(u, u2);
                    Assert.That(u, Is.InRange(0f, 1f));
                    Assert.That(v, Is.InRange(0f, 1f));
                    Assert.Greater(a.SkyAt((slot + 0.5) * settings.strikeSlotHours).thunder, 0.5f);
                }
            Assert.Greater(strikes, 0);
        }

        [Test]
        public void Snowed_KeepsWeights_AndWhitensFlatGroundFirst()
        {
            var alpha = new float[1, 2, 4];
            alpha[0, 0, 0] = 0.5f; alpha[0, 0, 3] = 0.5f; // grass and gravel
            alpha[0, 1, 2] = 1f;                         // rock
            var catchMap = new float[1, 2] { { 1f, 0.1f } };
            var into = new float[1, 2, 4];

            WorldChunkGenerator.Snowed(alpha, catchMap, 0f, into);
            Assert.AreEqual(0f, into[0, 0, 3], "no snow: the gravel slot is empty");
            Assert.AreEqual(0.5f, into[0, 0, 1], 1e-5f, "the gravel went under as dirt");

            WorldChunkGenerator.Snowed(alpha, catchMap, 0.3f, into);
            Assert.AreEqual(1f, into[0, 0, 3], 1e-5f, "flat ground is white early");
            Assert.AreEqual(0f, into[0, 1, 3], 1e-5f, "steep rock is still bare");

            WorldChunkGenerator.Snowed(alpha, catchMap, 1f, into);
            for (int x = 0; x < 2; x++)
            {
                float sum = 0f;
                for (int l = 0; l < 4; l++) sum += into[0, x, l];
                Assert.AreEqual(1f, sum, 1e-5f);
            }
            Assert.Less(into[0, 1, 3], 0.5f, "steep rock never turns fully white");
        }
    }
}
