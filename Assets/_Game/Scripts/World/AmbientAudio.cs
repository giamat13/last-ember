using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// The soundscape: wind that follows the wind strength, the river heard from its nearest bank,
    /// and birds by day, a colder, quieter night bed. No music except rare cues.
    /// </summary>
    public class AmbientAudio : MonoBehaviour
    {
        [SerializeField] private float windVolume = 0.35f;
        [SerializeField] private float riverVolume = 0.35f;
        [Tooltip("River loudness where the current is slow (x this); fast water is heard at the full volume (#154).")]
        [SerializeField] private float riverSlowVolume = 0.35f;
        [Tooltip("Current speeds (m/s) from slow and quiet to fast and loud.")]
        [SerializeField] private Vector2 riverSpeedRange = new Vector2(0.3f, 1.9f);
        [Tooltip("Pitch of slow and of fast water.")]
        [SerializeField] private Vector2 riverPitchRange = new Vector2(0.9f, 1.12f);
        [SerializeField] private float nightVolume = 0.25f;
        [SerializeField] private float birdsVolume = 0.3f;
        [Tooltip("Most birds have left or fall silent in winter.")]
        [SerializeField] private float winterBirdsScale = 0.35f;
        [Tooltip("Sharper senses (Perception) hear them louder, up to this much.")]
        [SerializeField] private float birdsPerceptionBonus = 0.4f;
        [SerializeField] private float riverMaxDistance = 60f;
        [SerializeField] private float fadeSpeed = 0.5f;
        [SerializeField] private float riverSearchInterval = 0.5f;
        [Header("Distant wolves at night (#121)")]
        [Tooltip("Chance per game hour of night to hear far-off wolves; doubled in winter.")]
        [SerializeField] private float howlChancePerHour = 0.1f;
        [Tooltip("Minimum game hours between distant background howls.")]
        [SerializeField] private float howlMinIntervalGameHours = 4f;
        [SerializeField] private float howlVolume = 0.35f;
        [Tooltip("Sharper senses (Perception) hear them louder, up to this much.")]
        [SerializeField] private float howlPerceptionBonus = 0.6f;

        private AudioSource wind, river, night, birds, rain;
        private float nightMix;
        private float riverTimer;
        private bool riverNear;
        private Vector3 riverPoint;
        private double nextHowlAllowedHour;

        private void Start()
        {
            wind = MakeLoop("Wind", "wind", false);
            rain = MakeLoop("Rain", "rain", false);
            night = MakeLoop("Night", "night", false);
            birds = MakeLoop("Birds", "birds", false);
            river = MakeLoop("River", "river", true);
            river.maxDistance = riverMaxDistance;
            river.minDistance = 4f;
        }

        private AudioSource MakeLoop(string name, string clip, bool spatial)
        {
            var go = new GameObject("Ambient_" + name);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = ProceduralAudio.GetRandom(clip);
            src.loop = true;
            src.volume = 0f;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0f;
            src.playOnAwake = false;
            src.time = Random.value * (src.clip != null ? src.clip.length * 0.9f : 0f);
            src.Play();
            return src;
        }

        private void Update()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || wind == null) return;
            float dt = Time.deltaTime;

            float targetNight = GameClock.IsNight ? 1f : 0f;
            nightMix = Mathf.MoveTowards(nightMix, targetNight, dt * fadeSpeed * 0.2f);
            MaybeHowl(ctx);

            float windTarget = windVolume * Mathf.Lerp(0.3f, 1f, WindSystem.Strength) * Mathf.Lerp(1f, 1.25f, nightMix) * SoundSettings.Ambience;
            wind.volume = Mathf.MoveTowards(wind.volume, windTarget, dt * fadeSpeed);
            wind.pitch = Mathf.Lerp(0.85f, 1.15f, WindSystem.Strength);
            float rainTarget = Weather.Rain * (ctx.Vitals.Sheltered ? 0.35f : 0.7f) * SoundSettings.Ambience;
            rain.volume = Mathf.MoveTowards(rain.volume, rainTarget, dt * fadeSpeed);
            night.volume = Mathf.MoveTowards(night.volume, nightVolume * nightMix * SoundSettings.Ambience, dt * fadeSpeed);

            float birdsTarget = birdsVolume * (1f - nightMix) * (GameClock.Season == Season.Winter ? winterBirdsScale : 1f)
                * (1f + ctx.Skills.Model.Perception01 * birdsPerceptionBonus) * SoundSettings.Ambience;
            birds.volume = Mathf.MoveTowards(birds.volume, birdsTarget, dt * fadeSpeed);

            // The river is heard from its nearest point; lakes are silent.
            riverTimer -= dt;
            if (riverTimer <= 0f)
            {
                riverTimer = riverSearchInterval;
                var world = WorldStreamer.Instance;
                riverNear = world != null && world.TryFindNearestRiver(ctx.transform.position, riverMaxDistance, out riverPoint);
            }
            if (riverNear) river.transform.position = Vector3.Lerp(river.transform.position, riverPoint, dt * 2f);
            // fast water rushes loud and bright, a slow stretch murmurs, a frozen one is silent
            float rush = riverNear ? Mathf.InverseLerp(riverSpeedRange.x, riverSpeedRange.y, RiverWater.FlowAt(riverPoint).magnitude) : 0f;
            float riverTarget = riverNear && !RiverWater.Frozen ? riverVolume * Mathf.Lerp(riverSlowVolume, 1f, rush) * SoundSettings.Ambience : 0f;
            river.volume = Mathf.MoveTowards(river.volume, riverTarget, dt * fadeSpeed);
            river.pitch = Mathf.MoveTowards(river.pitch, Mathf.Lerp(riverPitchRange.x, riverPitchRange.y, rush), dt * 0.2f);
        }

        /// <summary>Far-off wolves: heard from a random side, not real animals (those howl when a pack comes near).</summary>
        private void MaybeHowl(PlayerContext ctx)
        {
            // asleep the hours race by: they would pile up into one endless howl (#206)
            if (!GameClock.HowlTime || ctx.Asleep) return;
            double now = GameClock.TotalHours;
            if (now < nextHowlAllowedHour) return;

            float chance = howlChancePerHour * (GameClock.Season == Season.Winter ? 2f : 1f);
            float elapsedGameHours = GameClock.ToGameHours(Time.deltaTime);
            float frameChance = 1f - Mathf.Exp(-chance * elapsedGameHours);
            if (Random.value >= frameChance) return;

            Vector2 dir = Random.insideUnitCircle.normalized;
            Vector3 from = ctx.transform.position + new Vector3(dir.x, 0.2f, dir.y) * 35f;
            float volume = howlVolume * Random.Range(0.5f, 1f) * (1f + ctx.Skills.Model.Perception01 * howlPerceptionBonus);
            PlayerAudio.PlayNamedAt("howl", from, volume, 120f);
            nextHowlAllowedHour = now + Mathf.Max(0f, howlMinIntervalGameHours);
        }
    }
}
