using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// The fly agaric vision: for a while the world warps, colours slide and a hum fills the ears. At its height you may
    /// faint where you stand; when it ends you may keep a new idea. Not saved: a loaded game starts clear-headed.
    /// </summary>
    public class PlayerVision : MonoBehaviour
    {
        private PlayerContext ctx;
        private SurvivalSettings s;
        private double startHour = double.NegativeInfinity;
        private bool faintRolled;
        private Volume volume;
        private LensDistortion lens;
        private ChromaticAberration chroma;
        private ColorAdjustments colour;
        private AudioSource hum;
        private float baseFov;
        private UniversalAdditionalCameraData cameraData;
        private bool hadPostProcessing;
        private Tonemapping lowLook;
        private Vignette lowVignette;
        private Bloom lowBloom;

        public bool Active { get; private set; }

        /// <summary>Strength 0..1 at a point t (0..1) through the vision: rises, holds, fades.</summary>
        public static float Strength01(float t, float rise, float fade) =>
            t <= 0f || t >= 1f ? 0f : Mathf.Clamp01(t / Mathf.Max(rise, 0.001f)) * Mathf.Clamp01((1f - t) / Mathf.Max(fade, 0.001f));

        /// <summary>The faint is rolled once, as the vision reaches full strength.</summary>
        public static bool ShouldRollFaint(float t, float rise) => t >= rise;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            s = ctx.Vitals.Settings;
        }

        private void OnEnable() => GameEvents.OnPlayerDied += End;
        private void OnDisable() { GameEvents.OnPlayerDied -= End; End(); }
        // a root object on the Default layer, where the camera's volume mask looks (like HUD's volumes)
        private void OnDestroy() { if (volume != null) Destroy(volume.gameObject); }

        /// <summary>Starts a vision (eating another mushroom during one starts it over).</summary>
        public void Begin()
        {
            if (volume == null) CreateEffects();
            if (!Active)
            {
                baseFov = ctx.Camera.fieldOfView;
                // Low quality renders no post effects; a vision needs them, only while it lasts
                cameraData = ctx.Camera.GetComponent<UniversalAdditionalCameraData>();
                hadPostProcessing = cameraData != null && cameraData.renderPostProcessing;
                if (cameraData != null) cameraData.renderPostProcessing = true;
                // ...but without the grading the higher levels add (it would darken the Low look)
                lowLook.active = !hadPostProcessing;
                lowVignette.active = !hadPostProcessing;
                lowBloom.active = !hadPostProcessing;
            }
            startHour = GameClock.TotalHours;
            faintRolled = false;
            Active = true;
            volume.enabled = true;
            hum.Play();
            GameEvents.Message(Loc.Get("msg.visionstart"), MessageKind.Ambient);
        }

        private void Update()
        {
            if (!Active) return;
            float t = (float)((GameClock.TotalHours - startHour) / Mathf.Max(s.visionHours, 0.01f));
            if (t >= 1f) { Finish(); return; }
            float k = Strength01(t, s.visionRiseShare, s.visionFadeShare);
            float time = Time.time;
            // the volume's weight blends from the scene's own grading, so nothing jumps as it starts or ends
            volume.weight = k;
            lens.intensity.value = Mathf.Sin(time * 0.7f) * s.visionLensWarp;
            chroma.intensity.value = s.visionChroma;
            colour.hueShift.value = Mathf.Sin(time * 0.23f) * s.visionHueSwing;
            colour.saturation.value = s.visionSaturation;
            ctx.Camera.fieldOfView = baseFov + Mathf.Sin(time * 0.9f) * s.visionFovBreath * k;
            hum.volume = s.visionHumVolume * k;
            hum.pitch = 1f + Mathf.Sin(time * 0.31f) * 0.04f * k;

            if (!faintRolled && ShouldRollFaint(t, s.visionRiseShare))
            {
                faintRolled = true;
                if (Random.value < s.visionFaintChance * GameSession.Human.damageTakenMultiplier && !ctx.Sleep.Asleep)
                {
                    ctx.Vitals.TakeDamage(s.visionFaintDamage, DamageType.Fall);
                    ctx.Sleep.PassOut("msg.visionfaint");
                }
            }
        }

        private void Finish()
        {
            End();
            GameEvents.Message(Loc.Get("msg.visionend"), MessageKind.Ambient);
            float chance = s.visionIdeaChance + ctx.Skills.Model.Level01(Skill.Creativity) * s.visionIdeaCreativityBonus;
            if (Random.value < chance && TryGetComponent<IdeaSystem>(out var ideas)) ideas.VisionIdea();
        }

        private void End()
        {
            if (!Active) return;
            Active = false;
            if (volume != null) volume.enabled = false;
            if (hum != null) hum.Stop();
            if (ctx != null && ctx.Camera != null) ctx.Camera.fieldOfView = baseFov;
            if (cameraData != null) cameraData.renderPostProcessing = hadPostProcessing;
        }

        private void CreateEffects()
        {
            var go = new GameObject("VisionVolume");
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 21f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            lens = profile.Add<LensDistortion>(true);
            lens.scale.Override(1f);
            chroma = profile.Add<ChromaticAberration>(true);
            colour = profile.Add<ColorAdjustments>(true);
            colour.hueShift.Override(0f);
            colour.saturation.Override(0f);
            lowLook = profile.Add<Tonemapping>(true);
            lowLook.mode.Override(TonemappingMode.None);
            lowVignette = profile.Add<Vignette>(true);
            lowVignette.intensity.Override(0f);
            lowBloom = profile.Add<Bloom>(true);
            lowBloom.intensity.Override(0f);
            volume.sharedProfile = profile;
            volume.enabled = false;

            hum = gameObject.AddComponent<AudioSource>();
            hum.clip = ProceduralAudio.GetRandom("vision");
            hum.loop = true;
            hum.spatialBlend = 0f;
            hum.playOnAwake = false;
            hum.volume = 0f;
        }
    }
}
