using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// One-time project configuration, repeatable: layers and tags, player settings, the four URP assets and
    /// quality levels (Low / Medium / High / Ultra), and TextMeshPro's essential resources.
    /// </summary>
    public static class ProjectSetup
    {
        public const string SettingsFolder = "Assets/_Game/Settings";
        public static readonly string[] Levels = { "Low", "Medium", "High", "Ultra" };

        [MenuItem("Tools/Last Ember/1. Project Setup")]
        public static void Run()
        {
            EnsureFolder(SettingsFolder);
            SetupTagsAndLayers();
            SetupPlayerSettings();
            SetupRenderPipelines();
            ImportTmpEssentials();
            AssetDatabase.SaveAssets();
            Debug.Log("[LastEmber] Project setup done.");
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------- Tags & layers ----------

        public static void SetupTagsAndLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            SetLayer(layers, 8, "Player");
            SetLayer(layers, 9, "FirstPerson");
            SetLayer(layers, 10, "Animal");

            var tags = tagManager.FindProperty("tags");
            bool has = false;
            for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == "VitalSpot") has = true;
            if (!has)
            {
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "VitalSpot";
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();

            // Held items never collide; animals and the player do.
            Physics.IgnoreLayerCollision(9, 0, true);
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(9, i, true);
        }

        private static void SetLayer(SerializedProperty layers, int index, string name)
        {
            var p = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = name;
        }

        // ---------- Player settings ----------

        public static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "GIAMAT13";
            PlayerSettings.productName = "Last Ember";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            SetupAndroid();
            // Static + dynamic batching and the SRP Batcher keep draw calls cheap on integrated GPUs.
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var gpuJobs = ps.FindProperty("graphicsJobs");
            if (gpuJobs != null) gpuJobs.boolValue = true;
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Phones and tablets: lying on their side, 64-bit, Vulkan or OpenGL ES 3.</summary>
        public static void SetupAndroid()
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.giamat13.lastember");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)28;
            PlayerSettings.Android.renderOutsideSafeArea = false; // nothing under the camera hole
            PlayerSettings.Android.forceInternetPermission = true; // playing with friends
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            // OpenGL ES 3 for phones whose Vulkan is missing or faulty
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.openGLRequireES31 = false; // our shaders ask for no more than ES 3.0
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            // 0.4.1.2 -> 40102: Android only installs a higher number over an older one.
            var v = System.Version.Parse(PlayerSettings.bundleVersion);
            PlayerSettings.Android.bundleVersionCode = v.Major * 1000000 + v.Minor * 10000 + v.Build * 100 + System.Math.Max(0, v.Revision);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Icon/T_AppIcon.png");
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            ps.FindProperty("activeInputHandler").intValue = 1; // new Input System only
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Render pipelines and quality levels ----------

        public static UniversalRenderPipelineAsset[] SetupRenderPipelines()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(SettingsFolder + "/URP_Renderer.asset");
            if (renderer == null) renderer = CreateRendererData(SettingsFolder + "/URP_Renderer.asset");

            var high = HighRenderer(SettingsFolder + "/URP_Renderer.asset", SettingsFolder + "/URP_Renderer_High.asset");

            var assets = new UniversalRenderPipelineAsset[4];
            for (int i = 0; i < 4; i++)
            {
                string path = $"{SettingsFolder}/URP_{Levels[i]}.asset";
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (a == null)
                {
                    a = UniversalRenderPipelineAsset.Create(renderer);
                    AssetDatabase.CreateAsset(a, path);
                }
                ConfigureUrp(a, i);
                var so = new SerializedObject(a);
                var list = so.FindProperty("m_RendererDataList");
                list.arraySize = 2;   // 1 = with advanced shaders (QualityManager picks)
                list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
                list.GetArrayElementAtIndex(1).objectReferenceValue = high;
                so.ApplyModifiedPropertiesWithoutUndo();
                assets[i] = a;
            }

            GraphicsSettings.defaultRenderPipeline = assets[1];
            SetupQualityLevels(assets);
            return assets;
        }

        /// <summary>The renderer of the advanced shaders: soft dark corners (SSAO) and sunlight in the air on top of the normal one.</summary>
        private static UniversalRendererData HighRenderer(string basePath, string path)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null)
            {
                AssetDatabase.CopyAsset(basePath, path);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            }
            T Feature<T>(string name) where T : ScriptableRendererFeature
            {
                foreach (var f in data.rendererFeatures) if (f is T have) return have;
                var made = ScriptableObject.CreateInstance<T>();
                made.name = name;
                AssetDatabase.AddObjectToAsset(made, data);
                data.rendererFeatures.Add(made);
                return made;
            }

            var ao = Feature<ScreenSpaceAmbientOcclusion>("SSAO");
            var so = new SerializedObject(ao);
            void Set(string n, float v)
            {
                var p = so.FindProperty("m_Settings." + n);
                if (p == null) { Debug.LogWarning("[LastEmber] SSAO field missing: " + n); return; }
                if (p.propertyType == SerializedPropertyType.Float) p.floatValue = v;
                else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v > 0f;
                else p.intValue = (int)v;
            }
            Set("AfterOpaque", 1); // laid over the finished picture, so every shader of the game gets it
            Set("Source", 0);      // from depth alone
            Set("Downsample", 1); Set("Samples", 1); Set("BlurQuality", 0);
            Set("Intensity", 0.45f); Set("Radius", 0.25f); Set("Falloff", 60f);
            so.ApplyModifiedPropertiesWithoutUndo();

            var shafts = Feature<FullScreenPassRendererFeature>("Sun Shafts");
            shafts.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            shafts.fetchColorBuffer = false;
            shafts.requirements = ScriptableRenderPassInput.Depth;
            const string matPath = "Assets/_Game/Art/Materials/M_SunShafts.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Hidden/Last Ember/Sun Shafts")), matPath);
            shafts.passMaterial = mat;

            data.copyDepthMode = CopyDepthMode.AfterOpaques;
            EditorUtility.SetDirty(ao); EditorUtility.SetDirty(shafts); EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            return data;
        }

        private static UniversalRendererData CreateRendererData(string path)
        {
            // URP's own helper (internal) creates a renderer with its post-processing data wired up.
            var m = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (m != null)
            {
                var typeParam = m.GetParameters()[1].ParameterType;
                object universal = Enum.Parse(typeParam, "UniversalRenderer");
                var data = m.Invoke(null, new object[] { path, universal, false, "" }) as UniversalRendererData;
                if (data != null) return data;
            }
            var fallback = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(fallback, path);
            return fallback;
        }

        private static void ConfigureUrp(UniversalRenderPipelineAsset a, int level)
        {
            var so = new SerializedObject(a);
            void SetInt(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else Debug.LogWarning("[LastEmber] URP field missing: " + n); }
            void SetBool(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("[LastEmber] URP field missing: " + n); }
            void SetFloat(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; else Debug.LogWarning("[LastEmber] URP field missing: " + n); }

            bool low = level == 0;
            // real light goes far past white: every level keeps it until the picture is finished
            SetBool("m_SupportsHDR", true);
            SetInt("m_HDRColorBufferPrecision", low ? 0 : 1); // 32 bits per pixel on Low, 64 above
            SetInt("m_ColorGradingMode", 1);                  // grade in HDR
            SetInt("m_MSAA", level >= 3 ? 4 : level == 2 ? 2 : 1);
            SetFloat("m_RenderScale", 1f);
            SetBool("m_MainLightShadowsSupported", true);
            SetInt("m_MainLightShadowmapResolution", level == 0 ? 1024 : level == 3 ? 4096 : 2048);
            SetInt("m_ShadowCascadeCount", level == 0 ? 1 : level == 1 ? 2 : 4);
            SetFloat("m_ShadowDistance", level == 0 ? 25f : level == 1 ? 50f : level == 2 ? 80f : 120f);
            SetBool("m_SoftShadowsSupported", level >= 1);
            SetInt("m_AdditionalLightsRenderingMode", 1); // per pixel
            SetInt("m_AdditionalLightsPerObjectLimit", level == 0 ? 2 : 4);
            SetBool("m_AdditionalLightShadowsSupported", level >= 2);
            SetBool("m_SupportsCameraDepthTexture", level >= 2);
            SetBool("m_SupportsCameraOpaqueTexture", false);
            SetBool("m_UseSRPBatcher", true);
            SetBool("m_SupportsDynamicBatching", true);
            SetInt("m_ColorGradingLutSize", low ? 16 : 32);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
        }

        private static void SetupQualityLevels(UniversalRenderPipelineAsset[] assets)
        {
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var list = qs.FindProperty("m_QualitySettings");
            while (list.arraySize < 4) list.InsertArrayElementAtIndex(list.arraySize);
            while (list.arraySize > 4) list.DeleteArrayElementAtIndex(list.arraySize - 1);
            for (int i = 0; i < 4; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                void S(string n, Action<SerializedProperty> f) { var p = e.FindPropertyRelative(n); if (p != null) f(p); }
                S("name", p => p.stringValue = Levels[i]);
                S("customRenderPipeline", p => p.objectReferenceValue = assets[i]);
                S("vSyncCount", p => p.intValue = 1);
                S("lodBias", p => p.floatValue = new[] { 0.7f, 1f, 1.5f, 2f }[i]);
                S("maximumLODLevel", p => p.intValue = 0);
                S("globalTextureMipmapLimit", p => p.intValue = i == 0 ? 1 : 0); // Low: half-size textures
                S("textureQuality", p => p.intValue = i == 0 ? 1 : 0);
                S("anisotropicTextures", p => p.intValue = i >= 2 ? 2 : 1);
                S("softParticles", p => p.boolValue = i >= 2);
                S("realtimeReflectionProbes", p => p.boolValue = false);
                S("billboardsFaceCameraPosition", p => p.boolValue = i >= 2);
                S("particleRaycastBudget", p => p.intValue = new[] { 64, 256, 1024, 4096 }[i]);
                S("asyncUploadTimeSlice", p => p.intValue = 2);
                S("skinWeights", p => p.intValue = i == 0 ? 2 : 4);
                S("terrainQualityOverrides", p => p.intValue = 0);
            }
            var defaults = qs.FindProperty("m_PerPlatformDefaultQuality");
            if (defaults != null)
                for (int i = 0; i < defaults.arraySize; i++)
                {
                    var second = defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second");
                    if (second != null) second.intValue = 1;
                }
            var current = qs.FindProperty("m_CurrentQuality");
            if (current != null) current.intValue = 1;
            qs.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- TextMeshPro ----------

        public static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            string[] candidates = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (candidates.Length == 0) { Debug.LogWarning("[LastEmber] TMP Essential Resources package not found."); return; }
            AssetDatabase.ImportPackage(candidates[0], false);
        }
    }
}
