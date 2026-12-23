using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Core
{
    /// <summary>
    /// Drives the game clock, sun, moon, ambient light and fog. Nights are truly dark.
    /// </summary>
    public class TimeOfDay : MonoBehaviour
    {
        private static readonly int AirId = Shader.PropertyToID("_LE_AirDensity");

        [SerializeField] private TimeSettings settings;
        [SerializeField] private Light sun;
        [SerializeField] private Light moon;
        [Tooltip("Compass direction (degrees) of the sun's path.")]
        [SerializeField] private float sunAzimuth = -30f;
        [Tooltip("Maximum sun elevation at noon (end of the Ice Age, high latitude).")]
        [SerializeField] private float maxSunElevation = 50f;

        private float lastBroadcastHour = -1f;
        private int lastDay = -1;
        private bool wasNight;
        private SkyRenderer sky;

        public TimeSettings Settings => settings;

        /// <summary>Debug: forces the world fog density (negative = normal). Not saved.</summary>
        public float DebugFogDensity { get; set; } = -1f;

        private void Awake()
        {
            if (settings == null) { Debug.LogError("TimeOfDay needs TimeSettings"); enabled = false; return; }
            GameClock.GameHoursPerSecond = settings.GameHoursPerRealSecond;
            GameClock.SunriseHour = settings.sunriseHour;
            GameClock.SunsetHour = settings.sunsetHour;
            GameClock.DaysPerSeason = settings.daysPerSeason;
            GameClock.HowlsEndBeforeSunrise = settings.howlsEndBeforeSunrise;
            if (GameClock.TotalHours <= 0.0001) GameClock.TotalHours = settings.startHour;
            wasNight = ComputeIsNight(GameClock.Hour);
            GameClock.IsNight = wasNight;
            sky = new GameObject("Sky").AddComponent<SkyRenderer>();
            sky.Init(settings);
            if (settings.starCatalog != null)
                new GameObject("NightSky").AddComponent<NightSky>().Init(settings);
            Apply();
        }

        /// <summary>Sets the clock (used by save/load and debug).</summary>
        public void SetTime(double totalHours)
        {
            GameClock.TotalHours = totalHours;
            Apply();
        }

        private void Update()
        {
            GameClock.GameHoursPerSecond = settings.GameHoursPerRealSecond;
            GameClock.TotalHours += Time.deltaTime * settings.GameHoursPerRealSecond;
            Apply();

            float hour = GameClock.Hour;
            if (Mathf.Abs(hour - lastBroadcastHour) > 0.05f)
            {
                lastBroadcastHour = hour;
                GameEvents.TimeOfDayChanged(hour, GameClock.Day);
            }
            if (GameClock.Day != lastDay)
            {
                if (lastDay >= 0) GameEvents.NewDay(GameClock.Day);
                lastDay = GameClock.Day;
            }
            bool night = ComputeIsNight(hour);
            GameClock.IsNight = night;
            if (night != wasNight)
            {
                wasNight = night;
                if (night) GameEvents.NightStarted(); else GameEvents.DayStarted();
            }
        }

        private bool ComputeIsNight(float hour) => hour < settings.sunriseHour || hour >= settings.sunsetHour;

        /// <summary>0 at sunrise, 0.5 at solar noon, 1 at sunset; negative / above 1 at night.</summary>
        private float DayProgress(float hour) =>
            (hour - settings.sunriseHour) / Mathf.Max(0.1f, settings.sunsetHour - settings.sunriseHour);

        private void Apply()
        {
            float hour = GameClock.Hour;
            float p = DayProgress(hour);

            // Sun: rises in the east, arcs to max elevation, sets. Below the horizon at night.
            float elevation = Mathf.Sin(p * Mathf.PI) * maxSunElevation;
            if (p < 0f || p > 1f)
            {
                float nightLen = 24f - (settings.sunsetHour - settings.sunriseHour);
                float n = ((hour - settings.sunsetHour + 24f) % 24f) / Mathf.Max(0.1f, nightLen);
                elevation = -Mathf.Sin(n * Mathf.PI) * 30f;
            }
            float azimuth = sunAzimuth + Mathf.Lerp(-100f, 100f, Mathf.Clamp01(p));
            GameClock.SunElevation = elevation;
            // The real moon: where it stands on the sky follows its phase (full = opposite the sun, new = next to it).
            float year = GameClock.YearFraction;
            Vector3 moonDir = SkyMath.DateToWorld(settings.latitude, SkyMath.SiderealTime(hour, year))
                .MultiplyVector(SkyMath.EclipticToEquatorial(SkyMath.MoonLongitude(year, GameClock.MoonPhaseAngle)));
            GameClock.MoonLight = GameClock.MoonFullness * Mathf.SmoothStep(0f, 1f, moonDir.y / 0.1f);
            // deep in a cave no daylight reaches you at all (#85)
            float open = GameClock.EnclosedLight;
            Quaternion sunTurn = Quaternion.Euler(elevation, azimuth, 0f);
            var weather = Weather.Settings;
            var light = OutdoorLight.At(settings, sunTurn * Vector3.back, moonDir, GameClock.MoonLight, RareEvents.MoonRed,
                Weather.Overcast, weather != null ? weather.overcastSunBlock : 0f, Weather.GroundCover);
            if (sky != null) sky.Show(light, open);
            float shade = sky != null ? sky.Shade : 1f;
            if (sun != null)
            {
                sun.transform.rotation = sunTurn;
                OutdoorLight.Set(sun, light.sun * (open * shade));
                RenderSettings.sun = sun;
            }
            if (moon != null)
            {
                if (moonDir.y > 0f) moon.transform.rotation = Quaternion.LookRotation(-moonDir);
                OutdoorLight.Set(moon, light.moon * (open * shade));
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = (light.up * open).gamma;
            RenderSettings.ambientEquatorColor = (light.side * open).gamma;
            RenderSettings.ambientGroundColor = (light.ground * open).gamma;
            // far things fade into the sky behind them
            var cam = Camera.main;
            RenderSettings.fogColor = (light.Horizon(cam != null ? cam.transform.forward : Vector3.forward) * open).gamma;
            // what animals see through is thicker than the picture: on a clear day a person sees for kilometres
            GameClock.FogDensity = DebugFogDensity >= 0f ? DebugFogDensity : settings.fogDensity.Evaluate(hour / 24f) + Weather.ExtraFog;
            RenderSettings.fogDensity = DebugFogDensity >= 0f ? DebugFogDensity : settings.visibleFog.Evaluate(hour / 24f) + Weather.VisibleFog;
            Shader.SetGlobalVector(AirId, settings.clearAir + Vector3.one * settings.landHaze);
        }
    }
}
