using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>Debug: forces the sky (local only, not saved).</summary>
    public enum WeatherOverride { Auto, Clear, Snow, Blizzard, Storm, Wind, Cloudy, Rain, Fog, Thunder, Flood }

    /// <summary>
    /// Read-only view of the weather now, for every system. Written only by the weather system (see <see cref="WeatherModel"/>).
    /// </summary>
    public static class Weather
    {
        public static WeatherSettings Settings { get; internal set; }

        /// <summary>0..1 how hard it snows.</summary>
        public static float Snowfall { get; internal set; }
        /// <summary>0..1 driving snow: you see a few metres, the wind bites.</summary>
        public static float Blizzard { get; internal set; }
        /// <summary>0..1 inside the winter's long storm.</summary>
        public static float Storm { get; internal set; }
        /// <summary>0..1 the spring flood (#144).</summary>
        public static float Flood { get; internal set; }
        /// <summary>Metres the water stands above its normal level.</summary>
        public static float FloodRise => Settings != null ? Flood * Settings.floodRise : 0f;
        /// <summary>0..1 grey, heavy sky: dims the sun.</summary>
        public static float Overcast { get; internal set; }
        /// <summary>Metres of snow on open flat ground.</summary>
        public static float SnowDepth { get; internal set; }
        /// <summary>Fog density the weather adds (also limits what animals see).</summary>
        public static float ExtraFog { get; internal set; }
        /// <summary>Extra fog in the picture (rain and snow veil the view less than they blind an animal).</summary>
        public static float VisibleFog { get; internal set; }
        /// <summary>Wind strength (0..1) the weather adds.</summary>
        public static float ExtraWind { get; internal set; }

        /// <summary>0..1 how hard it rains: puts out open fires and soaks whoever has no roof.</summary>
        public static float Rain { get; internal set; }

        public static WeatherOverride Override { get; set; }
        /// <summary>Debug: forced snow depth in metres (null = by the weather).</summary>
        public static float? ForcedDepth { get; set; }

        /// <summary>0..1 how much of flat open ground is white.</summary>
        public static float GroundCover => Settings != null ? Mathf.Clamp01(SnowDepth / Mathf.Max(0.001f, Settings.fullCoverDepth)) : 0f;

        /// <summary>0..1 how much of the grass is under the snow.</summary>
        public static float GrassBuried => Settings != null
            ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Settings.grassBuriedDepth.x, Settings.grassBuriedDepth.y, SnowDepth)) : 0f;

        /// <summary>Whether the snow is deep enough to keep a footprint.</summary>
        public static bool TakesPrints => Settings != null && SnowDepth >= Settings.minTrackDepth;

        /// <summary>
        /// Speed multiplier wading through the snow. <paramref name="bodyFactor"/> scales the loss: below 1 for those
        /// who walk easier in it (a strong build), above 1 for those who sink and tire.
        /// </summary>
        public static float WadeMultiplier(float bodyFactor)
        {
            if (Settings == null) return 1f;
            float deep = Mathf.Clamp01(SnowDepth / Mathf.Max(0.01f, Settings.deepSnowDepth));
            return 1f - Mathf.Clamp01(Settings.deepSnowSlowdown * deep * bodyFactor);
        }
    }
}
