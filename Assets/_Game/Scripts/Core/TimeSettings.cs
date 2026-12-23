using UnityEngine;

namespace LastEmber.Core
{
    [CreateAssetMenu(menuName = "Last Ember/Time Settings", fileName = "TimeSettings")]
    public class TimeSettings : ScriptableObject
    {
        [Tooltip("Real minutes for one full game day (design: 48).")]
        public float realMinutesPerDay = 48f;
        [Tooltip("Hour the game starts at.")]
        [Range(0, 24)] public float startHour = 9f;
        [Tooltip("Sunrise hour. Day lasts from sunrise to sunset.")]
        [Range(0, 24)] public float sunriseHour = 6f;
        [Range(0, 24)] public float sunsetHour = 21f;
        [Tooltip("Wolves fall silent this many hours before sunrise.")]
        [Range(0, 6)] public float howlsEndBeforeSunrise = 2f;
        [Tooltip("Days per season (design: 6).")]
        public int daysPerSeason = 6;

        [Header("Sky and light")]
        [Tooltip("The baked sky (SkyAtmosphereBaker): colours of sun, sky, shadows and haze for every height of the sun.")]
        public SkyAtmosphere atmosphere;
        [Tooltip("Strength of sunlight above the air.")]
        public float sunlight = 2.6f;
        [Tooltip("How much brighter everything looks by sun elevation (degrees): eyes get used to the dark.")]
        public AnimationCurve eyeAdaptation = AnimationCurve.Constant(-90f, 90f, 1f);
        [Tooltip("Light in the shade by sun elevation (x what the open sky and the ground give).")]
        public AnimationCurve shadeBoost = AnimationCurve.Constant(-90f, 90f, 1.5f);
        [Tooltip("Share of the daylight that comes through a closed cover of clouds.")]
        [Range(0f, 1f)] public float overcastLight = 0.5f;
        [Tooltip("Colour of the land, for the light it throws back; and of land under snow.")]
        public Color groundTint = new Color(0.44f, 0.45f, 0.34f), snowTint = new Color(0.86f, 0.87f, 0.89f);
        [Tooltip("Glow of the night sky, and light on the ground on a moonless night (x moonlessAmbient / fullMoonAmbient).")]
        public Color nightSky = new Color(0.05f, 0.062f, 0.095f), nightAmbient = new Color(0.03f, 0.034f, 0.045f);

        [Header("Clouds and haze")]
        [Tooltip("Share of the sky under fair-weather clouds: least and most, it drifts between them.")]
        public Vector2 fairClouds = new Vector2(0.28f, 0.56f);
        [Tooltip("How fast the cloudiness of a fair day changes.")]
        public float cloudChangePerHour = 0.13f;
        [Tooltip("Height of the clouds' flat base and of the highest tops (m).")]
        public Vector2 cloudHeights = new Vector2(1100f, 2700f);
        [Tooltip("Light lost per metre of thick cloud.")]
        public float cloudDensity = 0.035f;
        [Tooltip("Speed of the clouds in an average wind (m/s).")]
        public float cloudSpeed = 11f;
        [Tooltip("The clouds are drawn in this many strips, one each frame.")]
        public int cloudStrips = 40;
        [Tooltip("Darkness of the clouds' shade on the land, and the width of land it is drawn for (m).")]
        [Range(0f, 1f)] public float cloudShade = 0.85f;
        public float cloudShadeWidth = 14000f;
        [Tooltip("Light lost per metre of clear air: far hills turn blue.")]
        public Vector3 clearAir = new Vector3(3.2e-5f, 4.2e-5f, 6.8e-5f);
        [Tooltip("Haze over the land on a clear day, light lost per metre on top of the clear air: far hills turn pale.")]
        public float landHaze = 1.5e-4f;
        [Tooltip("How well animals see through the air by the hour (0-1 = midnight to midnight).")]
        public AnimationCurve fogDensity = AnimationCurve.Constant(0, 1, 0.004f);
        [Tooltip("Fog in the picture by the hour, on top of the haze: thick around sunrise, almost none at noon.")]
        public AnimationCurve visibleFog = AnimationCurve.Constant(0, 1, 0.0004f);
        [Tooltip("Moonlight intensity at full moon.")]
        public float moonMaxIntensity = 0.08f;
        public Color moonColor = new Color(0.72f, 0.8f, 0.95f);
        [Tooltip("Moonlight colour at the height of a lunar eclipse (copper red).")]
        public Color eclipseMoonColor = new Color(0.75f, 0.28f, 0.12f);
        [Tooltip("Moonlight left at the height of a lunar eclipse (x normal).")]
        public float eclipseMoonLight = 0.35f;
        [Tooltip("Extra star magnitude (fainter stars shown) after New Year midnight's star fall.")]
        public float starFallMagnitude = 0.8f;
        [Tooltip("Night ambient light with no moon (x the ambient gradients). Never 0: on every screen you must see a little.")]
        public float moonlessAmbient = 5f;
        [Tooltip("Night ambient light under a full moon high in the sky (x the ambient gradients).")]
        public float fullMoonAmbient = 7f;

        [Header("Night sky (real stars and moon)")]
        [Tooltip("Observer latitude (degrees north). Ice Age Europe, south of the ice sheet.")]
        public float latitude = 46f;
        [Tooltip("Star list made by Tools/make_stars.py (real catalogue, moved to the Ice Age).")]
        public TextAsset starCatalog;
        public Material starMaterial;
        public Material milkyWayMaterial;
        public Material moonMaterial;
        [Tooltip("Moon diameter on the sky (degrees). The real moon is 0.52; drawn larger so it reads on a screen.")]
        public float moonAngularSize = 2f;
        [Tooltip("Double full moon night: the moon is drawn this many times bigger.")]
        public float rareMoonScale = 3f;
        [Tooltip("Radius of the ice-crystal halo around the double full moon (degrees; the real halo is 22).")]
        public float moonHaloDegrees = 22f;
        [Tooltip("How bright the halo ring and the glow around the moon are.")]
        public float moonHaloBrightness = 0.5f;
        [Tooltip("How bright the moon disc is in daylight (it looks pale against the blue sky).")]
        [Range(0f, 1f)] public float moonDayBrightness = 0.35f;
        [Tooltip("Fog density at which stars and moon start to fade.")]
        public float skyFogStart = 0.02f;
        [Tooltip("How fast stars and moon fade in fog above skyFogStart.")]
        public float skyFogFade = 150f;

        public float GameHoursPerRealSecond => 24f / Mathf.Max(0.01f, realMinutesPerDay * 60f);
    }
}
