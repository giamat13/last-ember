using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// The weather worked out from the world seed and the clock alone: every player in a shared world sees the same
    /// sky, and nothing needs saving (old saves get snow at once). No scene access, so tests build it directly.
    /// </summary>
    public sealed class WeatherModel
    {
        public struct Sky
        {
            /// <summary>0..1 how hard it snows.</summary>
            public float snow;
            /// <summary>0..1 how much of it is a blizzard (driving snow, almost no view).</summary>
            public float blizzard;
            /// <summary>0..1 inside the winter's long storm (#145).</summary>
            public float storm;
            /// <summary>0..1 in the hours before the long storm: the sky turns heavy, the wind rises.</summary>
            public float warning;
            /// <summary>0..1 a spell of strong wind, any season (#125).</summary>
            public float gale;
        }

        private readonly WeatherSettings s;
        private readonly int seed;
        private readonly int daysPerSeason;
        private readonly int startOffsetDays;
        private readonly Func<double, float> stillAirAt;
        private readonly float noiseX, noiseY;

        private double cacheFrom = double.NaN;
        private long cacheHour;
        private float cacheDepth;

        /// <param name="stillAirAt">Air temperature (°C, no wind) at a game hour.</param>
        public WeatherModel(WeatherSettings settings, int seed, int daysPerSeason, int startOffsetDays, Func<double, float> stillAirAt)
        {
            s = settings;
            this.seed = seed;
            this.daysPerSeason = Math.Max(1, daysPerSeason);
            this.startOffsetDays = startOffsetDays;
            this.stillAirAt = stillAirAt;
            noiseX = (Hash(seed, 1, 126) % 20000) * 0.0123f + 0.37f;
            noiseY = (Hash(seed, 2, 126) % 20000) * 0.0117f + 0.61f;
        }

        private double YearDays => 4.0 * daysPerSeason;
        private double DayOf(double hours) => hours / 24.0 + startOffsetDays;
        public int YearOf(double hours) => (int)Math.Floor(DayOf(hours) / YearDays);

        /// <summary>0..1 through the year, 0 = first day of spring.</summary>
        public float YearFraction(double hours)
        {
            double d = DayOf(hours) % YearDays;
            if (d < 0) d += YearDays;
            return (float)(d / YearDays);
        }

        /// <summary>Game hour the winter of <paramref name="year"/> begins.</summary>
        public double WinterStart(int year) => ((year * 4 + 3) * (double)daysPerSeason - startOffsetDays) * 24.0;

        /// <summary>Whether that winter has a long storm, and when it blows (game hours).</summary>
        public bool StormIn(int year, out double start, out double end)
        {
            uint h = Hash(seed, year, 145);
            double winter = daysPerSeason * 24.0;
            double length = Math.Min(Math.Max(1f, s.stormDays) * 24.0, winter);
            start = WinterStart(year) + ((h >> 8) % 1000) / 1000.0 * (winter - length);
            end = start + length;
            return (h & 0xFF) / 256f < s.stormChancePerWinter;
        }

        public Sky SkyAt(double hours)
        {
            var sky = new Sky();
            float chance = s.snowChance.Evaluate(YearFraction(hours));
            if (chance > 0f)
            {
                float n = Mathf.PerlinNoise(noiseX + (float)(hours / Math.Max(0.5f, s.spellHours)), noiseY);
                float excess = n - (1f - chance);
                if (excess > 0f)
                {
                    float t = stillAirAt(hours);
                    float cold = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.snowMaxTemperature - 1f, s.snowMaxTemperature + 1f, t));
                    sky.snow = Mathf.Clamp01(excess / Mathf.Max(0.01f, s.heavySnowExcess)) * cold;
                    sky.blizzard = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s.blizzardExcess, s.blizzardExcess + 0.06f, excess)) * cold;
                }
            }

            if (StormIn(YearOf(hours), out double a, out double b))
            {
                double ramp = Math.Max(0.1, s.stormRampHours);
                float storm = (float)Math.Max(0.0, Math.Min(1.0, Math.Min(hours - a, b - hours) / ramp));
                // short lulls, never a clear sky
                if (storm > 0f) storm *= 0.85f + 0.15f * Mathf.PerlinNoise(noiseY, (float)(hours / 3.0));
                sky.storm = storm;
                if (hours < a && hours > a - s.stormWarningHours)
                    sky.warning = (float)(1.0 - (a - hours) / Math.Max(0.1, s.stormWarningHours));
            }
            sky.snow = Mathf.Max(sky.snow, sky.storm);
            sky.blizzard = Mathf.Max(sky.blizzard, sky.storm);
            sky.gale = GaleAt(hours);
            return sky;
        }

        /// <summary>Each half day may hold one spell of strong wind, at a random time inside it.</summary>
        private float GaleAt(double hours)
        {
            const double block = 12.0;
            long i = (long)Math.Floor(hours / block);
            uint h = Hash(seed, (int)i, 125);
            if ((h & 0xFF) / 256f >= s.galeChancePerHalfDay) return 0f;
            double length = Math.Min(Math.Max(0.5f, s.galeHours), block);
            double a = i * block + ((h >> 8) % 1000) / 1000.0 * (block - length);
            double ramp = Math.Max(0.1, s.galeRampHours);
            return (float)Math.Max(0.0, Math.Min(1.0, Math.Min(hours - a, a + length - hours) / ramp));
        }

        /// <summary>Metres of snow on open flat ground: all that fell since the last summer, less what melted.</summary>
        public float DepthAt(double hours)
        {
            double from = LastSummerStart(hours);
            long target = (long)Math.Floor(hours);
            if (from != cacheFrom || target < cacheHour)
            {
                cacheFrom = from;
                cacheHour = (long)Math.Floor(from);
                cacheDepth = 0f;
            }
            while (cacheHour < target) cacheDepth = Mathf.Clamp(cacheDepth + Change(cacheHour++ + 0.5), 0f, s.maxDepth);
            return Mathf.Clamp(cacheDepth + Change(target + 0.5) * (float)(hours - target), 0f, s.maxDepth);
        }

        /// <summary>Metres gained (snowfall) or lost (melt) in one game hour around <paramref name="hours"/>.</summary>
        private float Change(double hours) =>
            SkyAt(hours).snow * s.snowfallPerHour - Mathf.Max(0f, stillAirAt(hours)) * s.meltPerDegreeHour;

        /// <summary>Game hour the most recent summer began: no snow lasts through a summer.</summary>
        public double LastSummerStart(double hours)
        {
            double summerDay = (YearOf(hours) * 4 + 1) * (double)daysPerSeason;
            if (DayOf(hours) < summerDay) summerDay -= YearDays;
            return (summerDay - startOffsetDays) * 24.0;
        }

        private static uint Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
    }
}
