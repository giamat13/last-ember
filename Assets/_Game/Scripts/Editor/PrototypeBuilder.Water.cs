using UnityEditor;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        private const string WaterShaderName = "Last Ember/Water";

        /// <summary>Rivers and lakes (#18): ripples that ride the current, clear shallows, dark depths, sky, sun and foam.</summary>
        public static Material WaterMaterial()
        {
            var m = new Material(Shader.Find(WaterShaderName)) { enableInstancing = true };
            m.SetTexture("_NormalMap", ProcTextures.WaterNormal());
            m.SetTexture("_FoamMap", ProcTextures.WaterFoam());
            return BuildUtil.SaveAsset(m, MatDir + "/M_Water.mat");
        }

        /// <summary>The hot spring pool: the same water, warm green-blue over pale sinter, calm and without foam.</summary>
        public static Material HotSpringWaterMaterial()
        {
            var m = new Material(Shader.Find(WaterShaderName)) { enableInstancing = true };
            m.SetTexture("_NormalMap", ProcTextures.WaterNormal());
            m.SetTexture("_FoamMap", ProcTextures.WaterFoam());
            m.SetColor("_ShallowColor", new Color(0.3f, 0.55f, 0.5f));
            m.SetColor("_DeepColor", new Color(0.05f, 0.25f, 0.27f));
            m.SetFloat("_Absorb", 0.7f);
            m.SetFloat("_CalmStrength", 0.15f);
            m.SetFloat("_ContactFoam", 0.06f);
            return BuildUtil.SaveAsset(m, MatDir + "/M_HotSpring.mat");
        }

        [MenuItem("Tools/Last Ember/Build Water")]
        public static void BuildWaterOnly()
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            var water = WaterMaterial();
            HotSpringWaterMaterial();
            if (settings != null) { settings.waterMaterial = water; EditorUtility.SetDirty(settings); }
            AssetDatabase.SaveAssets();
        }
    }
}
