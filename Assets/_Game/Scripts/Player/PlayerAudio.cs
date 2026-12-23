using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// Player sounds: footsteps by surface, landing, heavy breathing when out of stamina, teeth chattering when cold,
    /// and a pooled one-shot API for the rest of the game.
    /// </summary>
    public class PlayerAudio : MonoBehaviour
    {
        public enum Sfx { Swing, Throw, HitFlesh, HitHard, Pickup, Eat, Drink, Hurt, Craft, Drill, Ignite, Sting, Triumph, Chop, BowDraw, BowShoot }

        private static PlayerAudio instance;
        [SerializeField] private AudioSource oneShot;
        [SerializeField] private AudioSource breathSource;
        [SerializeField] private int poolSize = 12;

        private PlayerContext ctx;
        private AudioSource[] pool;
        private int poolIndex;
        private float breathTimer, chatterTimer;

        private void Awake()
        {
            instance = this;
            ctx = GetComponent<PlayerContext>();
            pool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                // Not parented to the player: a sound stays where it was made.
                var go = new GameObject("Sfx3D_" + i);
                var s = go.AddComponent<AudioSource>();
                s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 2f; s.maxDistance = 45f;
                s.playOnAwake = false;
                pool[i] = s;
            }
        }

        private void Start()
        {
            ctx.Motor.Stepped += OnStep;
            ctx.Motor.Landed += s => { if (s > 3f) PlayClip("land", 0.6f + s * 0.03f); };
            GameEvents.OnPlayerDamaged += OnDamaged;
        }

        private void OnDestroy()
        {
            GameEvents.OnPlayerDamaged -= OnDamaged;
            if (instance == this) instance = null;
        }

        private float hurtCooldown;
        private void OnDamaged(float amount, DamageType type)
        {
            if (amount < 2f || hurtCooldown > 0f) return;
            hurtCooldown = 0.6f;
            PlayClip("hurt", 0.7f);
        }

        private void OnStep()
        {
            string set = "step_water";
            if (!ctx.Motor.InWater)
            {
                switch (SurfaceUnder())
                {
                    case Surface.Snow: set = "step_snow"; break;
                    case Surface.Stone: set = "step_stone"; break;
                    default: set = "step_grass"; break;
                }
            }
            float vol = ctx.Motor.IsCrouching ? 0.18f : ctx.Motor.IsSprinting ? 0.6f : 0.35f;
            PlayClip(set, vol, Random.Range(0.9f, 1.1f));
        }

        private enum Surface { Grass, Stone, Snow }

        private Surface SurfaceUnder()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<SurfaceTag>() is SurfaceTag tag)
                {
                    if (tag.snow) return Surface.Snow;
                    if (tag.stone) return Surface.Stone;
                }
                if (hit.collider is TerrainCollider tc)
                {
                    var terrain = tc.GetComponent<Terrain>();
                    if (TerrainSurface.IsSnowy(terrain, hit.point)) return Surface.Snow;
                    if (TerrainSurface.IsRocky(terrain, hit.point)) return Surface.Stone;
                }
            }
            return Surface.Grass;
        }

        private void Update()
        {
            hurtCooldown -= Time.deltaTime;
            var v = ctx.Vitals.Model;
            // Heavy breathing when stamina is low
            breathTimer -= Time.deltaTime;
            if (v.Stamina < 30f && breathTimer <= 0f && !ctx.Vitals.IsDead)
            {
                breathSource.PlayOneShot(ProceduralAudio.GetRandom("breath"), Mathf.Lerp(0.6f, 0.2f, v.Stamina / 30f) * SoundSettings.Effects);
                breathTimer = Mathf.Lerp(0.9f, 1.6f, v.Stamina / 30f);
            }
            // Teeth chatter when cold
            chatterTimer -= Time.deltaTime;
            if (v.Warmth < ctx.Vitals.Settings.lowThreshold && chatterTimer <= 0f && !ctx.Vitals.IsDead)
            {
                breathSource.PlayOneShot(ProceduralAudio.GetRandom("chatter"), 0.35f * SoundSettings.Effects);
                chatterTimer = Random.Range(2.5f, 5f);
            }
        }

        private void PlayClip(string name, float volume, float pitch = 1f)
        {
            var clip = ProceduralAudio.GetRandom(name);
            if (clip == null) return;
            oneShot.pitch = pitch;
            oneShot.PlayOneShot(clip, volume * SoundSettings.Effects);
        }

        private static string ClipName(Sfx s)
        {
            switch (s)
            {
                case Sfx.Swing: return "swing";
                case Sfx.Throw: return "throw";
                case Sfx.HitFlesh: return "hit_flesh";
                case Sfx.HitHard: return "hit_hard";
                case Sfx.Pickup: return "pickup";
                case Sfx.Eat: return "eat";
                case Sfx.Drink: return "drink";
                case Sfx.Hurt: return "hurt";
                case Sfx.Craft: return "craft";
                case Sfx.Drill: return "drill";
                case Sfx.Ignite: return "ignite";
                case Sfx.Triumph: return "triumph";
                case Sfx.Chop: return "chop";
                case Sfx.BowDraw: return "bow_draw";
                case Sfx.BowShoot: return "bow_shoot";
                default: return "sting";
            }
        }

        /// <summary>2D one-shot at the player.</summary>
        public static void Play(Sfx s, float volume = 0.6f)
        {
            if (instance == null) return;
            instance.PlayClip(ClipName(s), volume, Random.Range(0.94f, 1.06f));
        }

        private const double MusicCooldownSeconds = 600.0;
        private static double lastMusic = -MusicCooldownSeconds;

        /// <summary>A rare music moment at the player: plays only if none played in the last 10 minutes, scaled by the music volume.</summary>
        public static void PlayMusic(Sfx s, float volume = 0.5f)
        {
            if (instance == null || Time.realtimeSinceStartupAsDouble - lastMusic < MusicCooldownSeconds) return;
            lastMusic = Time.realtimeSinceStartupAsDouble;
            instance.PlayClip(ClipName(s), volume * SoundSettings.Music / Mathf.Max(0.01f, SoundSettings.Effects), 1f);
        }

        /// <summary>2D one-shot of a clip by name (tea: hiss, bubble, plop, stir, sip, pour, crack).</summary>
        public static void PlayNamed(string clipName, float volume = 0.6f)
        {
            if (instance == null) return;
            instance.PlayClip(clipName, volume, Random.Range(0.94f, 1.06f));
        }

        /// <summary>3D one-shot at a world position.</summary>
        public static void PlayAt(Sfx s, Vector3 pos, float volume = 0.8f) => PlayNamedAt(ClipName(s), pos, volume);

        public static void PlayNamedAt(string clipName, Vector3 pos, float volume = 0.8f, float maxDistance = 45f)
        {
            if (instance == null) return;
            var clip = ProceduralAudio.GetRandom(clipName);
            if (clip == null) return;
            var src = instance.pool[instance.poolIndex];
            instance.poolIndex = (instance.poolIndex + 1) % instance.pool.Length;
            src.transform.position = pos;
            src.maxDistance = maxDistance;
            src.pitch = Random.Range(0.94f, 1.06f);
            src.clip = clip;
            src.volume = volume * SoundSettings.Effects;
            src.Play();
        }
    }
}
