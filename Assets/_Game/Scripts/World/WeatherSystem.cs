using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.World
{
    /// <summary>
    /// Runs the weather (#126): snowfall, blizzards and the winter's long storm (#145) from the seed and the clock,
    /// the snow piling up on the ground, and the flakes around the camera. The sky, fog, wind and cold read <see cref="Weather"/>.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] private WeatherSettings settings;
        [Tooltip("How fast (per second) a forced change of weather blends in.")]
        [SerializeField] private float debugBlendPerSecond = 0.25f;

        private WeatherModel model;
        private int modelSeed;
        private int modelOffset;
        private TemperatureSettings modelTemperature;
        private ParticleSystem flakes;
        private ParticleSystemRenderer flakeRenderer;
        private double warnedStorm = double.NaN;
        private float flood;
        private bool toldFlood;
        private float snow, blizzard, storm, warning;
        private float gale, cloud, rain, mist, thunder;
        private static readonly int RainId = Shader.PropertyToID("_LE_Rain"), GroundId = Shader.PropertyToID("_LE_Ground");
        private float soak = -1f;   // how wet the rain left everything, 0-1
        private double soakTime;
        private bool toldGale, toldRain, toldFog, toldThunder;
        private LightningStrikes lightning;
        private ParticleSystem drops;

        /// <summary>The model the sky runs on (null before the first frame). For debug: when is the next storm.</summary>
        public WeatherModel Model => model;

        private void Awake()
        {
            if (settings == null) { Debug.LogError("WeatherSystem needs WeatherSettings"); enabled = false; return; }
            Weather.Settings = settings;
            BuildFlakes();
            drops = BuildDrops();
            lightning = gameObject.AddComponent<LightningStrikes>();
        }

        private void OnDestroy()
        {
            if (Weather.Settings == settings) Weather.Settings = null;
            Weather.Snowfall = Weather.Blizzard = Weather.Storm = Weather.Flood = Weather.Overcast = Weather.SnowDepth = 0f;
            Weather.ExtraFog = Weather.VisibleFog = Weather.ExtraWind = Weather.Rain = 0f;
        }

        private void Update()
        {
            // the temperature settings come with the player; rebuild when they or the world change
            if (model == null || modelSeed != GameSession.Seed || modelTemperature != TemperatureService.Settings || modelOffset != GameClock.StartSeasonDayOffset)
            {
                modelSeed = GameSession.Seed;
                modelOffset = GameClock.StartSeasonDayOffset; // Christmas Eve can move the seasons on
                modelTemperature = TemperatureService.Settings;
                model = new WeatherModel(settings, modelSeed, GameClock.DaysPerSeason, GameClock.StartSeasonDayOffset, TemperatureService.StillAirAt);
                lightning.Model = model;
            }
            double now = GameClock.TotalHours;
            var sky = model.SkyAt(now);
            if (Weather.Override == WeatherOverride.Auto)
            {
                snow = sky.snow; blizzard = sky.blizzard; storm = sky.storm; warning = sky.warning; gale = sky.gale;
                cloud = sky.cloud; rain = sky.rain; mist = sky.fog; thunder = sky.thunder; flood = sky.flood;
            }
            else
            {
                var o = Weather.Override;
                float step = Time.deltaTime * debugBlendPerSecond;
                snow = Mathf.MoveTowards(snow, o == WeatherOverride.Snow ? 0.6f : o == WeatherOverride.Blizzard || o == WeatherOverride.Storm ? 1f : 0f, step);
                blizzard = Mathf.MoveTowards(blizzard, o == WeatherOverride.Blizzard || o == WeatherOverride.Storm ? 1f : 0f, step);
                storm = Mathf.MoveTowards(storm, o == WeatherOverride.Storm ? 1f : 0f, step);
                gale = Mathf.MoveTowards(gale, o == WeatherOverride.Wind ? 1f : 0f, step);
                cloud = Mathf.MoveTowards(cloud, o == WeatherOverride.Cloudy || o == WeatherOverride.Rain || o == WeatherOverride.Thunder ? 1f : 0f, step);
                rain = Mathf.MoveTowards(rain, o == WeatherOverride.Rain || o == WeatherOverride.Thunder ? 1f : 0f, step);
                mist = Mathf.MoveTowards(mist, o == WeatherOverride.Fog ? 1f : 0f, step);
                thunder = Mathf.MoveTowards(thunder, o == WeatherOverride.Thunder ? 1f : 0f, step);
                flood = Mathf.MoveTowards(flood, o == WeatherOverride.Flood ? 1f : 0f, step);
                warning = 0f;
            }

            // the pass into a hidden valley (#87): a blizzard of its own, with short lulls
            var land = WorldStreamer.Instance;
            var eye = Camera.main;
            float pass = 0f;
            if (land != null && land.Noise != null && eye != null)
                pass = land.Noise.Valleys.StormAt(eye.transform.position)
                       * WorldNoise.SmoothStep(0.25f, 0.45f, Mathf.PerlinNoise((float)now * 0.7f, 8.7f));
            if (pass > 0f) { snow = Mathf.Max(snow, pass); blizzard = Mathf.Max(blizzard, pass); }

            Weather.Snowfall = snow;
            Weather.Blizzard = blizzard;
            Weather.Storm = storm;
            Weather.Flood = flood;
            if (flood > 0.05f && !toldFlood) GameEvents.Message(Loc.Get("msg.flood"), MessageKind.Ambient);
            toldFlood = flood > 0.05f;
            Weather.Overcast = Mathf.Clamp01(Mathf.Max(snow * 1.5f, blizzard, warning,
                cloud * settings.cloudOvercast, rain, mist * 0.5f));
            Weather.Rain = rain;
            Shader.SetGlobalFloat(RainId, rain);   // raindrop rings on open water
            Weather.ExtraFog = snow * settings.snowFog + blizzard * settings.blizzardFog + warning * settings.snowFog
                               + rain * settings.rainFog + mist * settings.mistFog;
            Weather.VisibleFog = (snow + warning) * settings.snowVeil + blizzard * settings.blizzardFog + rain * settings.rainVeil + mist * settings.mistFog;
            Weather.ExtraWind = snow * settings.snowWind + blizzard * settings.blizzardWind + warning * settings.snowWind * 2f
                                + gale * settings.galeWind + rain * settings.rainWind;
            Weather.SnowDepth = Weather.ForcedDepth ?? model.DepthAt(now);
            float hours = Mathf.Clamp((float)(now - soakTime), 0f, 24f);
            soakTime = now;
            soak = soak < 0f ? rain : Mathf.MoveTowards(soak, rain > 0f ? 1f : 0f, hours * (rain > 0f ? rain / settings.soakHours : 1f / settings.dryHours));
            Shader.SetGlobalVector(GroundId, new Vector4(Weather.GroundCover, soak, GameClock.YearFraction * 4f, 1f - Weather.GrassBuried));

            WarnOfStorm(now);
            TellOfGale();
            Tell(rain, ref toldRain, "msg.rain");
            Tell(mist, ref toldFog, "msg.fog");
            Tell(thunder, ref toldThunder, "msg.thunder");
            UpdateFlakes();
            UpdateDrops();
        }

        /// <summary>Once per storm, a few hours ahead: what anyone outside would notice.</summary>
        private void WarnOfStorm(double now)
        {
            if (warning <= 0f || !model.StormIn(model.YearOf(now), out double start, out _) || start == warnedStorm) return;
            warnedStorm = start;
            GameEvents.Message(Loc.Get("msg.stormcoming"), MessageKind.Ambient);
        }

        /// <summary>Once as a strong wind rises (a blizzard says it for itself).</summary>
        private void TellOfGale()
        {
            if (gale <= 0f) toldGale = false;
            if (toldGale || gale < 0.5f || blizzard > 0.5f) return;
            toldGale = true;
            GameEvents.Message(Loc.Get("msg.strongwind"), MessageKind.Ambient);
        }

        /// <summary>Once each time a kind of weather sets in.</summary>
        private static void Tell(float amount, ref bool told, string key)
        {
            if (amount <= 0f) told = false;
            if (told || amount < 0.5f) return;
            told = true;
            GameEvents.Message(Loc.Get(key), MessageKind.Ambient);
        }

        // ---------- Rain ----------

        private ParticleSystem BuildDrops()
        {
            var ps = new GameObject("Raindrops").AddComponent<ParticleSystem>();
            ps.transform.SetParent(transform, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 0.012f;
            main.maxParticles = 2000;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 1f, 24f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = settings.flakeMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            ps.Play();
            return ps;
        }

        private void UpdateDrops()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var q = QualityManager.Instance;
            float amount = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            var local = PlayerContext.Local;
            float open = GameClock.EnclosedLight * (local != null && local.Vitals.Sheltered ? 0.15f : 1f);
            Vector3 wind = WindSystem.Direction * (WindSystem.Strength * 3f);
            drops.transform.position = cam.transform.position + Vector3.up * 8f - wind * 0.5f;
            var c = RenderSettings.fogColor * 1.2f;
            c.a = 0.5f;
            var main = drops.main;
            main.startColor = c;
            var vel = drops.velocityOverLifetime;
            vel.x = wind.x;
            vel.y = -9f;
            vel.z = wind.z;
            var emission = drops.emission;
            emission.rateOverTime = rain * settings.rainDropsPerSecond * amount * open;
        }

        // ---------- Flakes ----------

        private void BuildFlakes()
        {
            flakes = new GameObject("Snowflakes").AddComponent<ParticleSystem>();
            flakes.transform.SetParent(transform, false);
            flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = flakes.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(settings.flakeSize.x, settings.flakeSize.y);
            main.maxParticles = settings.maxFlakes;
            main.gravityModifier = 0f;
            var shape = flakes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 1f, 32f);
            var vel = flakes.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            var noise = flakes.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var emission = flakes.emission;
            emission.rateOverTime = 0f;
            flakeRenderer = flakes.GetComponent<ParticleSystemRenderer>();
            flakeRenderer.sharedMaterial = settings.flakeMaterial;
            flakeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flakeRenderer.receiveShadows = false;
            flakeRenderer.velocityScale = 0.02f;
            flakeRenderer.lengthScale = 1f;
            flakes.Play();
        }

        private void UpdateFlakes()
        {
            var cam = Camera.main;
            if (cam == null || settings.flakeMaterial == null) return;
            var q = QualityManager.Instance;
            float amount = q != null && q.HasProfiles ? q.Profile.particleAmount : 1f;
            var local = PlayerContext.Local;
            // hardly any flakes under a roof, none deep in a cave
            float open = GameClock.EnclosedLight * (local != null && local.Vitals.Sheltered ? 0.15f : 1f);

            float drift = Mathf.Lerp(0.6f, settings.blizzardDrift, blizzard) * Mathf.Lerp(0.5f, 1f, WindSystem.Strength);
            Vector3 wind = WindSystem.Direction * drift;
            float life = Mathf.Lerp(11f, 4f, blizzard);
            // start upwind so the flakes blow through the view instead of past it
            flakes.transform.position = cam.transform.position + Vector3.up * 7f - wind * life * 0.4f;

            var main = flakes.main;
            main.startLifetime = life;
            var c = RenderSettings.fogColor * 1.3f; // lit like the air around them: dark at night
            c.a = 0.9f;
            main.startColor = c;
            var vel = flakes.velocityOverLifetime;
            vel.x = wind.x;
            vel.y = -settings.fallSpeed * Mathf.Lerp(1f, 1.8f, blizzard);
            vel.z = wind.z;
            var emission = flakes.emission;
            emission.rateOverTime = (snow * settings.flakesPerSecond + blizzard * (settings.blizzardFlakesPerSecond - settings.flakesPerSecond))
                                    * amount * open;
            var noise = flakes.noise;
            noise.enabled = amount > 0.4f; // the flutter costs CPU per flake
            var mode = blizzard > 0.5f ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (flakeRenderer.renderMode != mode) flakeRenderer.renderMode = mode;
        }
    }
}
