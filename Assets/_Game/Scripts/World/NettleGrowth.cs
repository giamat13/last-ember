using System;

namespace LastEmber.World
{
    /// <summary>
    /// How much of a nettle patch is green and how much is dry stems, for any moment of game time.
    /// Pure math, no state: the patch is derived from the clock, so old saves need no new fields.
    /// The year starts at spring; the growth curves are measured in days from that start.
    /// </summary>
    public static class NettleGrowth
    {
        public readonly struct State
        {
            /// <summary>0 = gone, 1 = full green leaves.</summary>
            public readonly float green;
            /// <summary>0 = none, 1 = full dry stems (winter).</summary>
            public readonly float dry;
            public State(float green, float dry) { this.green = green; this.dry = dry; }
        }

        /// <summary>Green leaves count as food/gatherable from this value up.</summary>
        public const float GreenThreshold = 0.5f;
        /// <summary>Mature leaves (full yield) from this value up.</summary>
        public const float MatureThreshold = 0.9f;
        public const float DryThreshold = 0.5f;

        /// <summary>
        /// hours: game time in hours. daysPerSeason and startSeasonDayOffset must match GameClock
        /// (the game starts at the end of summer, so the offset puts day 0 in summer).
        /// </summary>
        public static State Sample(double hours, int daysPerSeason = 6, int startSeasonDayOffset = 10)
        {
            int yearDays = Math.Max(1, daysPerSeason) * 4;
            double d = (hours / 24.0 + startSeasonDayOffset) % yearDays; // 0 = start of spring
            return new State(Green(d, daysPerSeason), Dry(d, daysPerSeason));
        }

        /// <summary>Season-scaled day: 0 at the start of spring, 1 at the start of the next. The curves are written for 6-day seasons.</summary>
        private static double Scale(double d, int daysPerSeason) => d * 6.0 / Math.Max(1, daysPerSeason);

        // Green: sprouts in late winter, grows for ~6 days, stays full through summer, fades in autumn.
        private static float Green(double rawDay, int dps)
        {
            double d = Scale(rawDay, dps);
            // shift so the sprout starts at day 20 (late winter) and is 0 at day 20..24
            double u = (d - 20.0 + 24.0) % 24.0;
            if (u < 6.0) return (float)(u / 6.0);        // sprout 20 -> 2 (late winter to early spring)
            if (u < 14.0) return 1f;                      // 2 -> 10: spring and summer
            if (u < 20.0) return (float)(1.0 - (u - 14.0) / 6.0); // 10 -> 16: autumn fade
            return 0f;                                    // 16 -> 20: none
        }

        // Dry stems: stems dry out slowly from mid autumn, stay through winter, and are replaced by new shoots in spring.
        private static float Dry(double rawDay, int dps)
        {
            double d = Scale(rawDay, dps);
            if (d >= 14.0 && d < 20.0) return (float)((d - 14.0) / 6.0);
            if (d >= 20.0 || d < 2.0) return 1f;
            if (d >= 2.0 && d < 6.0) return (float)(1.0 - (d - 2.0) / 4.0);
            return 0f;
        }
    }
}
