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
        /// <summary>The game starts at the end of summer.</summary>
        public static int StartSeasonDayOffset { get; internal set; } = 6 + 4;

        public static Season Season
        {
            get
            {
                int d = (Day + StartSeasonDayOffset) / System.Math.Max(1, DaysPerSeason);
                return (Season)(d % 4);
            }
        }

        /// <summary>0 = new moon, 1 = full moon. A lunar cycle of ~29.5 days.</summary>
        public static float MoonFullness
        {
            get
            {
                double phase = ((TotalHours / 24.0) + 10.0) / 29.5 * System.Math.PI * 2.0;
                return (float)(0.5 - 0.5 * System.Math.Cos(phase));
            }
        }

        /// <summary>Converts a real-time delta (seconds) to game hours.</summary>
        public static float ToGameHours(float realSeconds) => realSeconds * GameHoursPerSecond;
    }
}
