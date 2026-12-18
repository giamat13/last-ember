using UnityEngine;
using UnityEngine.Rendering;

namespace LastEmber.Core
{
    /// <summary>
    /// Drives the game clock, sun, moon, ambient light and fog. Nights are truly dark.
    /// </summary>
    public class TimeOfDay : MonoBehaviour
    {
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
        private Material skyMaterial;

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
            // Work on a copy so the skybox asset is not changed while playing in the Editor.
            if (RenderSettings.skybox != null)
            {
                skyMaterial = new Material(RenderSettings.skybox);
                RenderSettings.skybox = skyMaterial;
            }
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

        /// <summary>Share of the direct sunlight that gets through the snow clouds.</summary>
        private static float SunThroughClouds =>
            1f - Weather.Overcast * (Weather.Settings != null ? Weather.Settings.overcastSunBlock : 0f);

        private bool ComputeIsNight(float hour) => hour < settings.sunriseHour || hour >= settings.sunsetHour;

        /// <summary>0 at sunrise, 0.5 at solar noon, 1 at sunset; negative / above 1 at night.</summary>
        private float DayProgress(float hour) =>
            (hour - settings.sunriseHour) / Mathf.Max(0.1f, settings.sunsetHour - settings.sunriseHour);

        private void Apply()
        {
            float hour = GameClock.Hour;
            float t01 = hour / 24f;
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
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(elevation, azimuth, 0f);
                float k = Mathf.Clamp01(elevation / 12f + 0.15f);
                sun.intensity = settings.sunIntensity.Evaluate(t01) * k * GameClock.EnclosedLight * SunThroughClouds;
                sun.color = settings.sunColor.Evaluate(t01);
                sun.enabled = sun.intensity > 0.001f;
            }
            GameClock.SunElevation = elevation;
            // The real moon: where it stands on the sky follows its phase (full = opposite the sun, new = next to it).
            float year = GameClock.YearFraction;
            Vector3 moonDir = SkyMath.DateToWorld(settings.latitude, SkyMath.SiderealTime(hour, year))
                .MultiplyVector(SkyMath.EclipticToEquatorial(SkyMath.MoonLongitude(year, GameClock.MoonPhaseAngle)));
            GameClock.MoonLight = GameClock.MoonFullness * Mathf.SmoothStep(0f, 1f, moonDir.y / 0.1f);
            if (moon != null)
            {
                if (moonDir.y > 0f) moon.transform.rotation = Quaternion.LookRotation(-moonDir);
                float nightK = Mathf.Clamp01(-elevation / 6f);
                moon.intensity = settings.moonMaxIntensity * GameClock.MoonLight * nightK * GameClock.EnclosedLight;
                moon.color = Color.Lerp(settings.moonColor, settings.eclipseMoonColor, RareEvents.MoonRed);
                moon.intensity *= Mathf.Lerp(1f, settings.eclipseMoonLight, RareEvents.MoonRed);
                moon.enabled = moon.intensity > 0.0005f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            float moonBoost = Mathf.Lerp(settings.moonlessAmbient, settings.fullMoonAmbient, GameClock.MoonLight);
            // Fades in with the dark so dusk does not jump; the floor keeps every screen a little lit.
            // deep in a cave no daylight reaches you at all (#85)
            float ambientScale = Mathf.Lerp(1f, moonBoost, Mathf.Clamp01(-elevation / 6f)) * GameClock.EnclosedLight;
            RenderSettings.ambientSkyColor = settings.ambientSky.Evaluate(t01) * ambientScale;
            RenderSettings.ambientEquatorColor = settings.ambientEquator.Evaluate(t01) * ambientScale;
            RenderSettings.ambientGroundColor = settings.ambientGround.Evaluate(t01) * ambientScale;
            // a snowy sky: grey-white air, a little less light from above
            float overcast = Weather.Overcast;
            float skyDim = 1f - overcast * (Weather.Settings != null ? Weather.Settings.overcastSkyDim : 0f) * 0.4f;
            RenderSettings.ambientSkyColor *= skyDim;
            if (RareEvents.MoonRed > 0f)
            {
                // the eclipse reddens the whole night
                Color red = settings.eclipseMoonColor;
                RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, RenderSettings.ambientSkyColor.grayscale * red * 1.6f, RareEvents.MoonRed);
                RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, RenderSettings.ambientEquatorColor.grayscale * red * 1.6f, RareEvents.MoonRed);
            }
            Color fog = settings.fogColor.Evaluate(t01);
            if (Weather.Settings != null)
            {
                float bright = Mathf.Max(fog.r, Mathf.Max(fog.g, fog.b));
                fog = Color.Lerp(fog, Weather.Settings.snowFogColor * bright, overcast);
            }
            RenderSettings.fogColor = fog * ambientScale;
            // Never thinner than what hides the end of the view distance (the world beyond it is not drawn).
            float view = QualityManager.Instance != null ? QualityManager.Instance.ViewDistance : 0f;
            GameClock.FogDensity = DebugFogDensity >= 0f ? DebugFogDensity : settings.fogDensity.Evaluate(t01) + Weather.ExtraFog;
            RenderSettings.fogDensity = Mathf.Max(GameClock.FogDensity, view > 1f ? settings.fogEdgeFade / view : 0f);

            if (skyMaterial != null)
            {
                // Skybox colours follow the clock; exposure and atmospheric depth follow the sun's height.
                if (skyMaterial.HasProperty("_SkyTint") && settings.skyboxTint != null)
                    skyMaterial.SetColor("_SkyTint", Color.Lerp(settings.skyboxTint.Evaluate(t01), new Color(0.5f, 0.5f, 0.5f), Weather.Overcast));
                if (skyMaterial.HasProperty("_GroundColor") && settings.skyboxGroundColor != null)
                    skyMaterial.SetColor("_GroundColor", settings.skyboxGroundColor.Evaluate(t01));
                if (skyMaterial.HasProperty("_Exposure"))
                {
                    float exposure = settings.skyboxExposureByElevation != null
                        ? settings.skyboxExposureByElevation.Evaluate(elevation)
                        : Mathf.Lerp(0.02f, 1.1f, Mathf.Clamp01(elevation / 15f + 0.25f));
                    skyMaterial.SetFloat("_Exposure", exposure * (1f - Weather.Overcast * (Weather.Settings != null ? Weather.Settings.overcastSkyDim : 0f)));
                }
                if (skyMaterial.HasProperty("_AtmosphereThickness"))
                {
                    float atmosphere = settings.skyboxAtmosphereByElevation != null
                        ? settings.skyboxAtmosphereByElevation.Evaluate(elevation)
                        : 1.1f;
                    skyMaterial.SetFloat("_AtmosphereThickness", atmosphere);
                }
            }
            if (sun != null) RenderSettings.sun = sun;
        }
    }
}
