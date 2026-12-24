using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace LastEmber.Core
{
    /// <summary>
    /// Graphics levels (Low / Medium / High / Ultra) plus manual overrides, saved in PlayerPrefs.
    /// On first launch it picks a level that suits the hardware. While playing, if the frame rate drops
    /// under the target it lowers the render resolution step by step (and raises it again when there is room),
    /// so weak computers stay playable.
    /// </summary>
    public class QualityManager : MonoBehaviour
    {
        public static QualityManager Instance { get; private set; }

        [SerializeField] private QualityProfile[] profiles = new QualityProfile[4];
        [SerializeField] private float targetFps = 30f;
        [SerializeField] private float fallbackViewDistance = 250f;
        [SerializeField] private float adaptiveStep = 0.1f;
        [SerializeField] private float sampleSeconds = 4f;

        private const string KeyLevel = "le.quality";
        private const string KeyRenderScale = "le.renderScale";
        private const string KeyShadows = "le.shadows";
        private const string KeyWater = "le.waterDetail";
        private const string KeyViewDistance = "le.viewDistance";
        private const string KeyGrass = "le.grass";
        private const string KeyAdaptive = "le.adaptive";
        private const string KeyAdvanced = "le.advancedShaders";
        private const string KeyShowFps = "le.showFps";

        private static readonly int ShaftSteps = Shader.PropertyToID("_LE_ShaftSteps");
        private const string AdvancedKeyword = "LE_ADVANCED";
        private const int SoftShadowLevel = 2;   // the first level whose pipeline has soft, sharp-edged shadows
        private Volume advancedVolume;
        private const string WaterDepthKeyword = "LE_WATER_DEPTH";
        /// <summary>Layer of the far land (Unity's own "TransparentFX"): the only one drawn beyond the view distance.</summary>
        public const int FarLayer = 1;
        private UniversalRenderPipelineAsset[] runtimeAssets;
        private RenderPipelineAsset[] originalAssets;
        private float adaptiveScale = 1f;
        private float sampleTime;
        private int sampleFrames;
        private float goodSeconds;
        private float slowSeconds;
        private bool shadersGivenUp;   // this run only
        private const float GiveUpSeconds = 12f;

        public int Level { get; private set; }
        public QualityProfile Profile => profiles[Mathf.Clamp(Level, 0, profiles.Length - 1)];
        public float AverageFps { get; private set; } = 60f;
        public float AdaptiveScale => adaptiveScale;
        public bool AutoPickedThisRun { get; private set; }

        // Manual overrides (negative = use the level's value).
        public float RenderScaleOverride { get => PlayerPrefs.GetFloat(KeyRenderScale, -1f); set { PlayerPrefs.SetFloat(KeyRenderScale, value); Apply(); } }
        public int WaterDetailOverride { get => PlayerPrefs.GetInt(KeyWater, -1); set { PlayerPrefs.SetInt(KeyWater, value); Apply(); } }
        public int ShadowsOverride { get => PlayerPrefs.GetInt(KeyShadows, -1); set { PlayerPrefs.SetInt(KeyShadows, value); Apply(); } }
        public float ViewDistanceOverride { get => PlayerPrefs.GetFloat(KeyViewDistance, -1f); set { PlayerPrefs.SetFloat(KeyViewDistance, value); Apply(); } }
        public float GrassOverride { get => PlayerPrefs.GetFloat(KeyGrass, -1f); set { PlayerPrefs.SetFloat(KeyGrass, value); Apply(); } }
        public bool Adaptive { get => PlayerPrefs.GetInt(KeyAdaptive, 1) == 1; set { PlayerPrefs.SetInt(KeyAdaptive, value ? 1 : 0); if (!value) adaptiveScale = 1f; Apply(); } }
        /// <summary>
        /// Mirrors in water, sunlight in the air, glow. They add more than a level does, so a computer strong enough
        /// gets them at every level; the player's own choice always wins.
        /// </summary>
        public bool AdvancedOn
        {
            get => PlayerPrefs.GetInt(KeyAdvanced, !shadersGivenUp && ShadersFit() ? 1 : 0) == 1;
            set { PlayerPrefs.SetInt(KeyAdvanced, value ? 1 : 0); Apply(); }
        }
        public bool ShowFps { get => PlayerPrefs.GetInt(KeyShowFps, 0) == 1; set => PlayerPrefs.SetInt(KeyShowFps, value ? 1 : 0); }

        public static string[] LevelNames => new[] { "Low", "Medium", "High", "Ultra" };

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (Application.isMobilePlatform) Screen.sleepTimeout = SleepTimeout.NeverSleep;

            if (!PlayerPrefs.HasKey(KeyLevel))
            {
                PlayerPrefs.SetInt(KeyLevel, DetectLevel());
                AutoPickedThisRun = true;
            }
            Level = Mathf.Clamp(PlayerPrefs.GetInt(KeyLevel), 0, 3);
            SceneManager.sceneLoaded += (_, __) =>
            {
                // GameEvents.ClearAll() runs between scenes; this object lives on, so subscribe again.
                GameEvents.OnWorldAreaChanged -= ApplyToTerrains;
                GameEvents.OnWorldAreaChanged += ApplyToTerrains;
                ApplyToScene();
            };
            Apply();
        }

        /// <summary>Rough hardware check: integrated GPUs and little video memory start on Low.</summary>
        public static int DetectLevel()
        {
            if (Application.isMobilePlatform) return 0;
            string gpu = (SystemInfo.graphicsDeviceName ?? string.Empty).ToLowerInvariant();
            int vram = SystemInfo.graphicsMemorySize;
            bool integrated = gpu.Contains("intel") || gpu.Contains("uhd") || gpu.Contains("iris")
                              || (gpu.Contains("radeon") && (gpu.Contains("vega") || gpu.Contains("graphics") && !gpu.Contains("rx")))
                              || vram < 2048;
            if (integrated || SystemInfo.systemMemorySize < 8000) return 0;
            if (vram < 6500) return 1;
            if (vram < 10500) return 2;
            return 3;
        }

        /// <summary>Old or small graphics chips and short memory cannot carry the advanced shaders.</summary>
        public static bool ShadersFit(string gpu, int vramMb, int ramMb)
        {
            gpu = (gpu ?? string.Empty).ToLowerInvariant();
            if (vramMb < 2048 || ramMb < 8000) return false;
            return !(gpu.Contains("uhd") || gpu.Contains("hd graphics") || gpu.Contains("iris plus") || gpu.Contains("vega") && !gpu.Contains("rx"));
        }

        private static bool ShadersFit() => !Application.isMobilePlatform
            && ShadersFit(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize);

        public void SetLevel(int level)
        {
            Level = Mathf.Clamp(level, 0, 3);
            PlayerPrefs.SetInt(KeyLevel, Level);
            // A new preset clears the manual overrides.
            PlayerPrefs.DeleteKey(KeyRenderScale);
            PlayerPrefs.DeleteKey(KeyShadows);
            PlayerPrefs.DeleteKey(KeyWater);
            PlayerPrefs.DeleteKey(KeyViewDistance);
            PlayerPrefs.DeleteKey(KeyGrass);
            adaptiveScale = 1f;
            Apply();
        }

        public float EffectiveRenderScale
        {
            get
            {
                float s = RenderScaleOverride > 0f ? RenderScaleOverride : HasProfiles ? Profile.renderScale : 1f;
                return Mathf.Clamp(s * adaptiveScale, 0.4f, 1f);
            }
        }

        public bool WaterDetailOn => WaterDetailOverride >= 0 ? WaterDetailOverride == 1 : HasProfiles && Profile.waterDetail;
        public bool ShadowsOn => ShadowsOverride >= 0 ? ShadowsOverride == 1 : HasProfiles && Profile.shadowDistance > 0f;
        public bool HasProfiles => profiles != null && profiles.Length >= 4 && profiles[0] != null;
        public float ViewDistance => ViewDistanceOverride > 0f ? ViewDistanceOverride : HasProfiles ? Profile.viewDistance : fallbackViewDistance;
        public float GrassDensity => GrassOverride >= 0f ? GrassOverride : HasProfiles ? Profile.grassDensity : 1f;

        public void Apply()
        {
            if (profiles == null || profiles.Length < 4 || profiles[0] == null) return;
            QualitySettings.SetQualityLevel(Level, true);
            var p = Profile;

            // Work on a runtime copy so the project's URP assets are never modified.
            runtimeAssets ??= new UniversalRenderPipelineAsset[8];   // the second four: with advanced shaders
            originalAssets ??= new RenderPipelineAsset[4];
            if (originalAssets[Level] == null) originalAssets[Level] = QualitySettings.renderPipeline;
            bool advanced = AdvancedOn;
            var original = originalAssets[Level];
            if (advanced && Level < SoftShadowLevel)
                original = originalAssets[SoftShadowLevel] != null ? originalAssets[SoftShadowLevel] : QualitySettings.GetRenderPipelineAssetAt(SoftShadowLevel);
            int slot = advanced ? Level + 4 : Level;
            var source = original as UniversalRenderPipelineAsset;
            if (source == null) source = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (source != null)
            {
                if (runtimeAssets[slot] == null)
                {
                    runtimeAssets[slot] = Instantiate(source);
                    runtimeAssets[slot].name = source.name + " (runtime)";
                }
                var rp = runtimeAssets[slot];
                rp.renderScale = EffectiveRenderScale;
                rp.shadowDistance = !ShadowsOn ? 0f : advanced ? Mathf.Max(p.advancedShadowDistance, p.shadowDistance) : Mathf.Max(15f, p.shadowDistance);
                rp.msaaSampleCount = Mathf.Max(1, p.antiAliasing);
                rp.maxAdditionalLightsCount = p.additionalLights;
                rp.supportsCameraDepthTexture = WaterDetailOn || advanced;
                rp.supportsCameraOpaqueTexture = advanced;
                QualitySettings.renderPipeline = rp;
            }

            if (advanced) Shader.EnableKeyword(AdvancedKeyword); else Shader.DisableKeyword(AdvancedKeyword);
            ApplyAdvancedLook(advanced ? p.advancedLook : null);
            if (WaterDetailOn) Shader.EnableKeyword(WaterDepthKeyword); else Shader.DisableKeyword(WaterDepthKeyword);
            Shader.SetGlobalFloat(ShaftSteps, advanced ? p.sunShaftSteps : 0);
            QualitySettings.lodBias = p.lodBias;
            QualitySettings.shadowDistance = ShadowsOn ? p.shadowDistance : 0f;
            ApplyToScene();
        }

        private void ApplyAdvancedLook(VolumeProfile look)
        {
            if (advancedVolume == null)
            {
                if (look == null) return;
                advancedVolume = gameObject.AddComponent<Volume>();
                advancedVolume.isGlobal = true;
                advancedVolume.priority = 1f;   // over the scene's own look, under dreams and brewing
            }
            advancedVolume.sharedProfile = look;
            advancedVolume.enabled = look != null;
        }

        private void ApplyToScene()
        {
            var p = Profile;
            if (p == null) return;
            ApplyToTerrains();

            var cam = Camera.main;
            if (cam != null)
            {
                // the far land reaches the horizon; everything else ends at the view distance
                cam.farClipPlane = Mathf.Max(ViewDistance, p.horizon * 1.1f);
                var reach = new float[32];
                for (int i = 0; i < reach.Length; i++) reach[i] = i == FarLayer ? 0f : ViewDistance;
                cam.layerCullDistances = reach;
                cam.layerCullSpherical = true;
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.SetRenderer(AdvancedOn ? 1 : 0);   // the list in ProjectSetup.SetupRenderPipelines
                    data.renderPostProcessing = p.postProcessing;
                    bool fxaa = p.postProcessing && p.antiAliasing <= 1;
                    data.antialiasing = fxaa ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                }
            }
            GameEvents.QualityChanged();
        }

        /// <summary>
        /// Grass, trees and terrain detail for every terrain on screen. Runs again whenever the endless world adds chunks;
        /// values are only written when they differ, so unchanged terrains are not rebuilt.
        /// </summary>
        private void ApplyToTerrains()
        {
            var p = Profile;
            if (p == null) return;
            float density = GrassDensity;
            float grassDistance = density <= 0.001f ? 0f : p.grassDistance;
            float treeDistance = Mathf.Min(p.treeDistance, ViewDistance);
            var shadows = p.vegetationShadows && ShadowsOn ? ShadowCastingMode.On : ShadowCastingMode.Off;
            density *= 1f - Weather.GrassBuried; // deep snow hides the grass
            foreach (var t in Terrain.activeTerrains)
            {
                if (t.detailObjectDensity != density) t.detailObjectDensity = density;
                if (t.detailObjectDistance != grassDistance) t.detailObjectDistance = grassDistance;
                if (t.treeDistance != treeDistance) t.treeDistance = treeDistance;
                if (t.treeBillboardDistance != p.treeBillboardStart) t.treeBillboardDistance = p.treeBillboardStart;
                if (t.heightmapPixelError != p.terrainPixelError) t.heightmapPixelError = p.terrainPixelError;
                if (t.shadowCastingMode != shadows) t.shadowCastingMode = shadows;
                if (!t.drawInstanced) t.drawInstanced = true;
            }
        }

        private void OnEnable() => GameEvents.OnWorldAreaChanged += ApplyToTerrains;
        private void OnDisable() => GameEvents.OnWorldAreaChanged -= ApplyToTerrains;

        /// <summary>Puts the project's own URP assets back (matters in the Editor, where quality settings are saved).</summary>
        private void RestoreOriginalAssets()
        {
            if (originalAssets == null) return;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < originalAssets.Length; i++)
            {
                if (originalAssets[i] == null) continue;
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = originalAssets[i];
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        private void OnApplicationQuit() => RestoreOriginalAssets();

        private void OnDestroy()
        {
            if (Instance == this) { RestoreOriginalAssets(); Instance = null; }
        }

        private float appliedBuried;

        private void Update()
        {
            sampleTime += Time.unscaledDeltaTime;
            sampleFrames++;
            if (sampleTime < sampleSeconds) return;
            // the grass sinks into the snow as it piles up
            if (Mathf.Abs(Weather.GrassBuried - appliedBuried) > 0.03f) { appliedBuried = Weather.GrassBuried; ApplyToTerrains(); }
            AverageFps = sampleFrames / sampleTime;
            float elapsed = sampleTime;
            sampleTime = 0f;
            sampleFrames = 0;

            if (!Adaptive || Time.timeScale == 0f) return;

            // still slow at the smallest render scale, for a while: give up the level first and the shaders last
            bool stuck = HasProfiles && AverageFps < targetFps - 2f && adaptiveScale <= Profile.minAdaptiveScale + 0.001f;
            slowSeconds = stuck ? slowSeconds + elapsed : 0f;
            if (slowSeconds > GiveUpSeconds && AdvancedOn && !PlayerPrefs.HasKey(KeyAdvanced))
            {
                slowSeconds = 0f;
                if (Level > 0) { Level--; adaptiveScale = 1f; }
                else shadersGivenUp = true;
                Apply();
                return;
            }
            if (AverageFps < targetFps - 2f && HasProfiles && adaptiveScale > Profile.minAdaptiveScale + 0.001f)
            {
                adaptiveScale = Mathf.Max(Profile.minAdaptiveScale, adaptiveScale - adaptiveStep);
                goodSeconds = 0f;
                Apply();
            }
            else if (AverageFps > targetFps * 1.7f && adaptiveScale < 1f)
            {
                goodSeconds += elapsed;
                if (goodSeconds > 12f)
                {
                    goodSeconds = 0f;
                    adaptiveScale = Mathf.Min(1f, adaptiveScale + adaptiveStep);
                    Apply();
                }
            }
            else goodSeconds = 0f;
        }
    }
}
