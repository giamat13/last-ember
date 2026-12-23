using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Survival
{
    /// <summary>
    /// Ambient temperature = season base + time of day + height + wind + blizzard.
    /// </summary>
    public static class TemperatureService
    {
        public static TemperatureSettings Settings { get; set; }

        /// <param name="sheltered">Under a roof: the wind does not reach you.</param>
        public static float AmbientAt(Vector3 pos, bool sheltered = false)
        {
            var t = Settings;
            if (t == null) return 10f;
            float temp = StillAirAt(GameClock.TotalHours) + t.mountainOffset * Mathf.InverseLerp(t.mountainFromY, t.mountainFullY, pos.y);
            if (!sheltered) temp += t.strongWindOffset * WindSystem.Strength + t.blizzardOffset * Weather.Blizzard;
            return temp;
        }

        /// <summary>Air temperature at any game hour with no wind, shelter or weather: what the snow and its melting follow.</summary>
        public static float StillAirAt(double totalHours)
        {
            var t = Settings;
            if (t == null) return 10f;
            float temp = t.SeasonBase(GameClock.SeasonAt(totalHours));

            // Coldest just before dawn, warmest early afternoon.
            float hour = (float)(((totalHours % 24.0) + 24.0) % 24.0);
            float daily = Mathf.Cos((hour - 14f) / 24f * Mathf.PI * 2f); // 1 at 14:00, -1 at 02:00
            float nightK = Mathf.InverseLerp(1f, -1f, daily);            // 0 at 14:00, 1 at 02:00
            temp += t.nightOffset * nightK;
            bool day = hour >= GameClock.SunriseHour && hour < GameClock.SunsetHour;
            if (day) temp += t.sunOffset * Mathf.Clamp01(daily);
            return temp;
        }
    }
}
