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

        [Header("Light")]
        public Gradient sunColor;
        public AnimationCurve sunIntensity = AnimationCurve.Linear(0, 0, 1, 1);
        public Gradient ambientSky;
        public Gradient ambientEquator;
        public Gradient ambientGround;
        public Gradient fogColor;
        public AnimationCurve fogDensity = AnimationCurve.Constant(0, 1, 0.004f);

        [Header("Dynamic skybox")]
        [Tooltip("Procedural skybox tint through the 24-hour day.")]
        public Gradient skyboxTint;
        [Tooltip("Procedural skybox ground/horizon tint through the 24-hour day.")]
        public Gradient skyboxGroundColor;
        [Tooltip("Procedural skybox exposure at each sun elevation, in degrees.")]
        public AnimationCurve skyboxExposureByElevation = AnimationCurve.Linear(-90f, 0.02f, 90f, 1.1f);
        [Tooltip("Procedural skybox atmospheric thickness at each sun elevation, in degrees.")]
        public AnimationCurve skyboxAtmosphereByElevation = AnimationCurve.Linear(-90f, 1.1f, 90f, 1.1f);

        [Tooltip("Fog is at least this / view distance thick, so the edge of the drawn world fades out (3 = about 5% left).")]
        public float fogEdgeFade = 3f;
        [Tooltip("Moonlight intensity at full moon.")]
        public float moonMaxIntensity = 0.08f;
        public Color moonColor = new Color(0.55f, 0.65f, 0.9f);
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
