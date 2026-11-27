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

        private void Awake()
        {
            if (settings == null) { Debug.LogError("TimeOfDay needs TimeSettings"); enabled = false; return; }
            GameClock.GameHoursPerSecond = settings.GameHoursPerRealSecond;
            GameClock.SunriseHour = settings.sunriseHour;
            GameClock.SunsetHour = settings.sunsetHour;
            GameClock.DaysPerSeason = settings.daysPerSeason;
            if (GameClock.TotalHours <= 0.0001) GameClock.TotalHours = settings.startHour;
            wasNight = ComputeIsNight(GameClock.Hour);
            GameClock.IsNight = wasNight;
            // Work on a copy so the skybox asset is not changed while playing in the Editor.
            if (RenderSettings.skybox != null)
            {
                skyMaterial = new Material(RenderSettings.skybox);
                RenderSettings.skybox = skyMaterial;
            }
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
                sun.intensity = settings.sunIntensity.Evaluate(t01) * k;
                sun.color = settings.sunColor.Evaluate(t01);
                sun.enabled = sun.intensity > 0.001f;
            }
            if (moon != null)
            {
                float moonElevation = Mathf.Max(5f, -elevation * 1.2f + 10f);
                moon.transform.rotation = Quaternion.Euler(moonElevation, azimuth + 180f, 0f);
                float nightK = Mathf.Clamp01(-elevation / 6f);
                moon.intensity = settings.moonMaxIntensity * GameClock.MoonFullness * nightK;
                moon.color = settings.moonColor;
                moon.enabled = moon.intensity > 0.0005f;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            float moonBoost = Mathf.Lerp(0.35f, 1f, GameClock.MoonFullness);
            bool night = p < 0f || p > 1f;
            float ambientScale = night ? moonBoost : 1f;
            RenderSettings.ambientSkyColor = settings.ambientSky.Evaluate(t01) * ambientScale;
            RenderSettings.ambientEquatorColor = settings.ambientEquator.Evaluate(t01) * ambientScale;
            RenderSettings.ambientGroundColor = settings.ambientGround.Evaluate(t01) * ambientScale;
            RenderSettings.fogColor = settings.fogColor.Evaluate(t01) * ambientScale;
            // Never thinner than what hides the end of the view distance (the world beyond it is not drawn).
            float view = QualityManager.Instance != null ? QualityManager.Instance.ViewDistance : 0f;
            RenderSettings.fogDensity = Mathf.Max(settings.fogDensity.Evaluate(t01), view > 1f ? settings.fogEdgeFade / view : 0f);

            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty("_Exposure"))
                    skyMaterial.SetFloat("_Exposure", Mathf.Lerp(0.02f, 1.1f, Mathf.Clamp01(elevation / 15f + 0.25f)));
                if (skyMaterial.HasProperty("_AtmosphereThickness"))
                    skyMaterial.SetFloat("_AtmosphereThickness", 1.1f);
            }
            if (sun != null) RenderSettings.sun = sun;
        }
    }
}
