using UnityEngine;
using LastEmber.Core;

namespace LastEmber.Survival
{
    /// <summary>
    /// Ambient temperature = season base + time of day + wind (+ zone and weather later).
    /// </summary>
    public static class TemperatureService
    {
        public static TemperatureSettings Settings { get; set; }

        /// <param name="sheltered">Under a roof: the wind does not reach you.</param>
        public static float AmbientAt(Vector3 pos, bool sheltered = false)
        {
            var t = Settings;
            if (t == null) return 10f;
            float temp = t.SeasonBase(GameClock.Season);

            // Coldest just before dawn, warmest early afternoon.
            float hour = GameClock.Hour;
            float daily = Mathf.Cos((hour - 14f) / 24f * Mathf.PI * 2f); // 1 at 14:00, -1 at 02:00
            float nightK = Mathf.InverseLerp(1f, -1f, daily);            // 0 at 14:00, 1 at 02:00
            temp += t.nightOffset * nightK;
            if (!GameClock.IsNight) temp += t.sunOffset * Mathf.Clamp01(daily);

            if (!sheltered) temp += t.strongWindOffset * WindSystem.Strength;
            return temp;
        }
    }
}
