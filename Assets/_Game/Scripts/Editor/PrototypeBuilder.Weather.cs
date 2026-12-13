using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    /// <summary>Snow weather (#126, #145) and tracks in the snow (#61): textures, materials, settings and the scene systems.</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>The weather assets; also gives the world its snow layer and each animal its footprint.</summary>
        private static WeatherSettings BuildWeatherAssets(WorldGenSettings gen)
        {
            string dir = ArtDir + "/Terrain";
            ProjectSetup.EnsureFolder(dir);
            string layerPath = dir + "/TL_Snow.terrainlayer";
            var snow = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (snow == null) { snow = new TerrainLayer(); AssetDatabase.CreateAsset(snow, layerPath); }
            snow.diffuseTexture = ProcTextures.GroundSnow();
            snow.tileSize = new Vector2(6f, 6f);
            snow.smoothness = 0.3f;
            snow.metallic = 0f;
            EditorUtility.SetDirty(snow);
            gen.snowLayer = snow;
            EditorUtility.SetDirty(gen);

            var w = BuildUtil.LoadOrCreate<WeatherSettings>(DataDir + "/Settings/WeatherSettings.asset");
            // tuning stays as it is in the asset; only the references are refreshed
            w.flakeMaterial = BuildUtil.TransparentMaterial(MatDir + "/M_Snowflake.mat",
                Shader.Find("Universal Render Pipeline/Particles/Unlit"), Color.white, false, ProcTextures.SoftParticle(), 0f);
            w.trackMaterial = BuildUtil.TransparentMaterial(MatDir + "/M_SnowPrint.mat",
                Shader.Find("Universal Render Pipeline/Lit"), Color.white, false, ProcTextures.SnowPrints(), 0.1f);
            EditorUtility.SetDirty(w);

            void Track(string animal, TrackKind kind)
            {
                var d = AssetDatabase.LoadAssetAtPath<AnimalDefinition>($"{DataDir}/Animals/Animal_{animal}.asset");
                if (d == null) return;
                d.trackKind = kind;
                EditorUtility.SetDirty(d);
            }
            Track("Reindeer", TrackKind.Hoof);
            Track("Wolf", TrackKind.Paw);
            Track("WolfPup", TrackKind.Paw);
            Track("Hare", TrackKind.Hare);
            Track("Bear", TrackKind.Bear);
            Track("Mammoth", TrackKind.Mammoth);
            return w;
        }

        private static void AddWeather(GameObject systems, WeatherSettings settings)
        {
            var weather = systems.GetComponent<WeatherSystem>();
            if (weather == null) weather = systems.AddComponent<WeatherSystem>();
            BuildUtil.Set(weather, "settings", settings);
            if (systems.GetComponent<SnowTracks>() == null) systems.AddComponent<SnowTracks>();
        }

        /// <summary>For -executeMethod: only the weather, without rebuilding the whole prototype.</summary>
        public static void BuildWeatherOnly()
        {
            var gen = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            var w = BuildWeatherAssets(gen);
            AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.OpenScene(SceneDir + "/World.unity", OpenSceneMode.Single);
            var systems = GameObject.Find("Systems");
            AddWeather(systems, (WeatherSettings)BuildUtil.Revive(w));
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LastEmber] Weather built.");
        }
    }
}
