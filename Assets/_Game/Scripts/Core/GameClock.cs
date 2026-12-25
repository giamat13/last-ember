namespace LastEmber.Core
{
    public enum Season { Spring, Summer, Autumn, Winter }

    /// <summary>
    /// Read-only view of game time for every system. Written only by <see cref="TimeOfDay"/>.
    /// </summary>
    public static class GameClock
    {
        /// <summary>Hours since the start of the game (day 0, 00:00).</summary>
        public static double TotalHours { get; internal set; }
        public static float Hour => (float)(TotalHours % 24.0);
        public static int Day => (int)(TotalHours / 24.0);
        public static float GameHoursPerSecond { get; internal set; } = 24f / (48f * 60f);
        public static bool IsNight { get; internal set; }
        public static float SunriseHour { get; internal set; } = 6f;
        public static float SunsetHour { get; internal set; } = 21f;
        public static int DaysPerSeason { get; internal set; } = 6;
        public static float HowlsEndBeforeSunrise { get; internal set; } = 2f;
        /// <summary>Night, but not the last hours before sunrise, which already feel like morning.</summary>
        public static bool HowlTime => IsNight && (Hour >= SunsetHour || Hour < SunriseHour - HowlsEndBeforeSunrise);
        /// <summary>The game starts at the end of summer.</summary>
        public const int BaseSeasonDayOffset = 6 + 4;
        /// <summary>Days the seasons were moved on (Christmas Eve brings winter, see Christmas.cs). Saved per world.</summary>
        public static int SeasonShiftDays { get; set; }
        public static int StartSeasonDayOffset => BaseSeasonDayOffset + SeasonShiftDays;

        /// <summary>Days to add to the season offset so that game day <paramref name="day"/> is the first day of winter;
        /// 0 if it is winter already.</summary>
        public static int DaysToMakeWinter(int day, int offset, int daysPerSeason)
        {
            int per = System.Math.Max(1, daysPerSeason);
            if ((day + offset) / per % 4 == (int)Season.Winter) return 0;
            for (int k = 1; k <= 4 * per; k++)
                if ((day + offset + k) % per == 0 && (day + offset + k) / per % 4 == (int)Season.Winter) return k;
            return 0;
        }

        /// <summary>Years since the start (each starts on the first day of spring, so a winter lies in one year).</summary>
        public static int Year => (Day + StartSeasonDayOffset) / (4 * System.Math.Max(1, DaysPerSeason));

        /// <summary>Whole days after today before the season changes (0 on its last day).</summary>
        public static int DaysLeftInSeason =>
            System.Math.Max(1, DaysPerSeason) - 1 - (Day + StartSeasonDayOffset) % System.Math.Max(1, DaysPerSeason);

        /// <summary>Share of daylight that reaches the eye (1 outside, near 0 deep in a cave). Set by the caves.</summary>
        public static float EnclosedLight { get; set; } = 1f;

        public static Season Season => SeasonAt(TotalHours);

        /// <summary>The season at any game hour.</summary>
        public static Season SeasonAt(double totalHours) => SeasonAt(totalHours, SeasonShiftDays);

        /// <summary>The season in a world that is not running, from its save.</summary>
        public static Season SeasonAt(double totalHours, int shiftDays)
        {
            int d = ((int)System.Math.Floor(totalHours / 24.0) + BaseSeasonDayOffset + shiftDays) / System.Math.Max(1, DaysPerSeason);
            return (Season)(((d % 4) + 4) % 4);
        }

        /// <summary>Moon's angle ahead of the sun (radians, 0..2pi): 0 = new moon, pi = full moon. A lunar cycle of ~29.5 days.</summary>
        public static float MoonPhaseAngle => MoonPhaseAngleAt(TotalHours);
        public static float MoonPhaseAngleAt(double totalHours) => (float)((((totalHours / 24.0) + 10.0) / 29.5 % 1.0) * System.Math.PI * 2.0);

        /// <summary>0 = new moon, 1 = full moon.</summary>
        public static float MoonFullness => MoonFullnessAt(TotalHours);
        public static float MoonFullnessAt(double totalHours) => 0.5f - 0.5f * (float)System.Math.Cos(MoonPhaseAngleAt(totalHours));

        /// <summary>0..1 through the game year, 0 = first day of spring (the spring equinox).</summary>
        public static float YearFraction
        {
            get
            {
                double days = TotalHours / 24.0 + StartSeasonDayOffset;
                double year = 4.0 * System.Math.Max(1, DaysPerSeason);
                return (float)((days % year) / year);
            }
        }

        /// <summary>Moonlight reaching the ground, 0..1: phase times how high the moon is (0 when it is below the horizon).</summary>
        public static float MoonLight { get; internal set; }

        /// <summary>Sun elevation in degrees (negative at night).</summary>
        public static float SunElevation { get; internal set; }

        /// <summary>Fog density felt in the world (exponential fog). Does not include the graphics-only fog that hides the view distance.</summary>
        public static float FogDensity { get; internal set; }

        /// <summary>Converts a real-time delta (seconds) to game hours.</summary>
        public static float ToGameHours(float realSeconds) => realSeconds * GameHoursPerSecond;
    }
}
