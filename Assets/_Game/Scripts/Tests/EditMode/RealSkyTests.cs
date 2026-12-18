using System;
using LastEmber.Core;
using NUnit.Framework;

namespace LastEmber.Tests
{
    public class RealSkyTests
    {
        private static RealSky.FullMoon Night(int y, int mo, int d, int h)
        {
            Assert.IsTrue(RealSky.FullMoonTonight(new DateTime(y, mo, d, h, 0, 0), TimeSpan.Zero, out var m), $"no full moon the night of {y}-{mo}-{d}");
            return m;
        }

        [TestCase(2025, 3, 14, 6, 59, true)]   // total
        [TestCase(2025, 9, 7, 18, 12, true)]   // total
        [TestCase(2026, 3, 3, 11, 34, true)]   // total
        [TestCase(2026, 8, 28, 4, 13, false)]  // partial
        public void KnownLunarEclipsesAreFound(int y, int mo, int d, int h, int min, bool total)
        {
            var m = Night(y, mo, d, h);
            Assert.IsTrue(m.Eclipse);
            Assert.AreEqual(total, m.umbralMagnitude >= 1.0, $"umbral magnitude {m.umbralMagnitude:0.00}");
            Assert.Less(Math.Abs((m.utc - new DateTime(y, mo, d, h, min, 0, DateTimeKind.Utc)).TotalMinutes), 20.0);
        }

        [TestCase(2026, 1, 3, 10)]
        [TestCase(2027, 2, 20, 23)]  // penumbral only: the moon does not turn red
        public void PlainFullMoonsAreNotEclipses(int y, int mo, int d, int h) => Assert.IsFalse(Night(y, mo, d, h).Eclipse);

        [Test]
        public void ANightRunsFromNoonToNoonInLocalTime()
        {
            // the 2026-03-03 eclipse (11:34 UTC) seen from UTC+2: that is the night that began at noon on the 3rd local time
            Assert.IsTrue(RealSky.FullMoonTonight(new DateTime(2026, 3, 3, 22, 0, 0), TimeSpan.FromHours(2), out var m));
            Assert.IsTrue(m.Eclipse);
            Assert.IsFalse(RealSky.FullMoonTonight(new DateTime(2026, 3, 10, 22, 0, 0), TimeSpan.FromHours(2), out _));
        }

        [Test]
        public void OldSavesGetEmptyRarePrizes()
        {
            var save = UnityEngine.JsonUtility.FromJson<SaveData>("{}");
            Assert.IsNotNull(save.rare);
            Assert.IsNotNull(save.rare.marks);
            Assert.AreEqual(0, save.rare.midnightYear);
        }
    }
}
