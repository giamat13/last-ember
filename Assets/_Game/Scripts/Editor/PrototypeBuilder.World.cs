using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.UI;
using LastEmber.World;

namespace LastEmber.EditorTools
{
    public static partial class PrototypeBuilder
    {
        // =====================================================================
        // World scene: no fixed land. The WorldStreamer grows an endless world from a new seed each game.
        // =====================================================================

        private static void BuildWorldScene(Build b)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ProjectSetup.EnsureFolder(SceneDir + "/World");
            AssetDatabase.DeleteAsset(SceneDir + "/World/NavMesh-World.asset");
            AssetDatabase.DeleteAsset(ArtDir + "/Terrain/TD_Valley.asset");

            SetupLighting(b, out var sun, out var moon, night: false);
            var gen = BuildWorldGenSettings(b);
            var weather = BuildWeatherAssets(gen);

            var world = new GameObject("World");
            var streamer = world.AddComponent<WorldStreamer>();
            BuildUtil.Set(streamer, "settings", gen);
            var nav = world.AddComponent<LocalNavMesh>();
            BuildUtil.Set(nav, "layers", ~((1 << LayerPlayer) | (1 << LayerFP) | (1 << LayerAnimal) | (1 << LayerWater) | (1 << LayerIgnoreRaycast)));

            // Systems
            var systems = new GameObject("Systems");
            var tod = systems.AddComponent<TimeOfDay>();
            BuildUtil.Set(tod, "settings", b.time); BuildUtil.Set(tod, "sun", sun); BuildUtil.Set(tod, "moon", moon);
            var gm = systems.AddComponent<GameManager>();
            BuildUtil.Set(gm, "timeOfDay", tod);
            AddRarePrizes(b, systems);
            systems.AddComponent<WindSystem>();
            AddWeather(systems, weather);
            var spawner = systems.AddComponent<AnimalSpawner>();
            BuildUtil.Set(spawner, "harePrefab", b.harePrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "wolfPrefab", b.wolfPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "pupItem", b.items["wolf_pup"]);
            BuildUtil.Set(spawner, "pupPrefab", b.pupPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "bearPrefab", b.bearPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "smilodonPrefab", b.smilodonPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "mammothPrefab", b.mammothPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "reindeerPrefab", b.reindeerPrefab.GetComponent<AnimalBrain>());
            BuildUtil.Set(spawner, "legendPrefabs", b.legends.Cast<Object>().ToArray());
            var fishSpawner = systems.AddComponent<FishSpawner>();
            BuildUtil.Set(fishSpawner, "species", b.fish);
            BuildUtil.Set(fishSpawner, "ripplePrefab", b.fishRipples);
            BuildUtil.Set(fishSpawner, "splashPrefab", b.fishSplash);
            systems.AddComponent<AmbientAudio>();
            BuildUtil.Set(systems.AddComponent<BirdFlocks>(), "kinds", b.birdPrefabs.Select(x => (Object)x.GetComponent<Bird>()).ToArray());
            AddQualityManager(b);
            AddVolume(b);
            new GameObject("UI").AddComponent<UIRoot>();

            // The streamer moves the player to the start point of the new world before the first frame.
            var player = (GameObject)PrefabUtility.InstantiatePrefab(b.playerPrefab);
            player.transform.position = new Vector3(0f, 120f, 0f);

            EditorSceneManager.SaveScene(scene, SceneDir + "/World.unity");
        }

        /// <summary>The world generation settings asset: ground layers, materials and what grows and lies around.</summary>
        private static WorldGenSettings BuildWorldGenSettings(Build b)
        {
            string dir = ArtDir + "/Terrain";
            ProjectSetup.EnsureFolder(dir);
            TerrainLayer Layer(string name, Texture2D tex, float tile)
            {
                string p = $"{dir}/TL_{name}.terrainlayer";
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
                if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, p); }
                l.diffuseTexture = tex; l.tileSize = new Vector2(tile, tile); l.smoothness = 0.05f; l.metallic = 0f;
                EditorUtility.SetDirty(l);
                return l;
            }

            ProjectSetup.EnsureFolder(DataDir + "/World");
            string path = DataDir + "/World/WG_Default.asset";
            var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(path);
            if (s == null)
            {
                s = ScriptableObject.CreateInstance<WorldGenSettings>();
                AssetDatabase.CreateAsset(s, path);
            }
            // Tuning values stay as they are in the asset; only the references are refreshed.
            s.terrainLayers = new[]
            {
                Layer("Grass", b.tex["grass"], 7f), Layer("Dirt", b.tex["dirt"], 5f),
                Layer("Rock", b.tex["groundrock"], 9f), Layer("Gravel", b.tex["gravel"], 4f)
            };
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Terrain.mat");
            if (mat == null) mat = BuildUtil.SaveAsset(new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")), MatDir + "/M_Terrain.mat");
            s.terrainMaterial = mat;
            s.waterMaterial = b.mats["Water"];
            s.grassTexture = b.tex["grassBlades"];
            s.grassPrefab = BuildGrassTuft();
            // The Blender tuft already carries its own colour, so the tints only vary it a little.
            s.grassHealthy = new Color(0.92f, 0.96f, 0.86f);
            s.grassDry = new Color(1.05f, 0.95f, 0.78f);
            s.treePrefabs = b.treePrefabs;
            s.rockPrefabs = b.rockPrefabs;
            s.bushPrefab = b.bushPrefab;
            s.hazelnutPrefab = b.hazelnutPrefab;
            s.hazelnutsPerChunk = 3;
            s.tallGrassPrefab = b.tallGrassPrefab;
            s.mudPrefab = b.mudPrefab;
            s.nettlePrefab = b.nettlePrefab;
            BuildLakePlants(s);
            BuildBogPlants(b, s);
            BuildFruitPlants(b, s);
            BuildHotSpring(s);
            BuildCave(s);
            s.deadwoodPrefab = b.deadwoodPrefab;
            s.stickPrefab = b.items["stick"].worldPrefab;
            s.stonePrefab = b.items["stone"].worldPrefab;
            EditorUtility.SetDirty(s);
            AssetDatabase.SaveAssets();
            return s;
        }

        private static void SetupLighting(Build b, out Light sun, out Light moon, bool night)
        {
            var ls = new LightingSettings { bakedGI = false, realtimeGI = false };
            string lsPath = SceneDir + (night ? "/LS_Menu.lighting" : "/LS_World.lighting");
            AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;

            RenderSettings.skybox = night ? null : b.sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = night ? 0.06f : 0.008f;
            RenderSettings.fogColor = night ? new Color(0.015f, 0.018f, 0.03f) : new Color(0.62f, 0.68f, 0.74f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = night ? new Color(0.03f, 0.035f, 0.06f) : new Color(0.45f, 0.5f, 0.58f);
            RenderSettings.ambientEquatorColor = night ? new Color(0.02f, 0.022f, 0.035f) : new Color(0.34f, 0.35f, 0.34f);
            RenderSettings.ambientGroundColor = night ? new Color(0.01f, 0.01f, 0.015f) : new Color(0.19f, 0.18f, 0.15f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 0.3f;

            sun = null;
            if (!night)
            {
                var s = new GameObject("Sun").AddComponent<Light>();
                s.type = LightType.Directional; s.shadows = LightShadows.Soft; s.shadowStrength = 0.85f; s.intensity = 1.2f;
                s.color = new Color(1f, 0.95f, 0.86f);
                s.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
                RenderSettings.sun = sun = s;
            }
            var m = new GameObject("Moon").AddComponent<Light>();
            m.type = LightType.Directional; m.shadows = LightShadows.None; m.intensity = night ? 0.12f : 0.05f;
            m.color = new Color(0.55f, 0.65f, 0.9f);
            m.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            moon = m;
            if (night) RenderSettings.sun = m;
        }

        private static void AddQualityManager(Build b)
        {
            var q = new GameObject("QualityManager").AddComponent<QualityManager>();
            BuildUtil.Set(q, "profiles", b.quality.Cast<Object>().ToArray());
        }

        private static void AddVolume(Build b)
        {
            ProjectSetup.EnsureFolder(DataDir + "/Settings");
            string path = DataDir + "/Settings/VP_Global.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                void AddC<T>(System.Action<T> cfg) where T : VolumeComponent
                {
                    var c = profile.Add<T>(true);
                    c.name = typeof(T).Name;
                    cfg(c);
                    AssetDatabase.AddObjectToAsset(c, profile);
                }
                AddC<Tonemapping>(c => c.mode.Override(TonemappingMode.ACES));
                AddC<Bloom>(c => { c.intensity.Override(0.35f); c.threshold.Override(1.0f); c.scatter.Override(0.6f); });
                AddC<ColorAdjustments>(c => { c.contrast.Override(10f); c.saturation.Override(-10f); c.postExposure.Override(0.15f); });
                AddC<Vignette>(c => { c.intensity.Override(0.22f); c.smoothness.Override(0.4f); });
                AddC<WhiteBalance>(c => { c.temperature.Override(-6f); });
                EditorUtility.SetDirty(profile);
            }
            var v = new GameObject("Global Volume").AddComponent<Volume>();
            v.isGlobal = true;
            v.sharedProfile = profile;
        }

        // =====================================================================
        // Main menu scene: night, a burning fire, the title.
        // =====================================================================

        private static void BuildMenuScene(Build b)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupLighting(b, out _, out _, night: true);

            var mb = new MeshBuilder(1);
            mb.Blob(0, new Vector3(0, -0.6f, 0), new Vector3(30f, 0.6f, 30f), 4, 0.02f, 3f, 7);
            var ground = BuildUtil.MeshObject("Ground", null, SaveMesh(mb.Build("SM_MenuGround")), M(b, "Ground"), Vector3.zero);
            ground.AddComponent<MeshCollider>();

            var fire = (GameObject)PrefabUtility.InstantiatePrefab(b.campfire);
            fire.transform.position = Vector3.zero;
            var campfire = fire.GetComponent<Campfire>();
            BuildUtil.Set(campfire, "eternal", true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(campfire);

            void Prop(GameObject prefab, Vector3 pos, float yaw, float scale)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = Vector3.one * scale;
            }
            Prop(b.rockPrefabs[0], new Vector3(1.6f, -0.1f, 0.6f), 20f, 0.55f);
            Prop(b.rockPrefabs[2], new Vector3(-1.9f, -0.15f, 1.4f), 140f, 0.7f);
            Prop(b.rockPrefabs[1], new Vector3(3.5f, -0.3f, 5f), 70f, 1.8f);
            Prop(b.treePrefabs[0], new Vector3(-5f, 0, 7f), 0f, 1.1f);
            Prop(b.treePrefabs[3], new Vector3(4f, 0, 9f), 50f, 1.0f);
            Prop(b.treePrefabs[1], new Vector3(-9f, 0, 12f), 90f, 1.2f);
            Prop(b.treePrefabs[5], new Vector3(8f, 0, 14f), 10f, 1.0f);
            Prop(b.treePrefabs[2], new Vector3(-2f, 0, 15f), 200f, 1.1f);
            var spear = (GameObject)PrefabUtility.InstantiatePrefab(b.items["spear"].worldPrefab);
            spear.transform.position = new Vector3(1.25f, 0.42f, 0.25f);
            spear.transform.rotation = Quaternion.Euler(-28f, -70f, 0f);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.015f, 0.025f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 120f; cam.fieldOfView = 50f;
            camGo.transform.position = new Vector3(-0.9f, 1.15f, -3.6f);
            camGo.transform.LookAt(new Vector3(0.6f, 0.55f, 0.5f));
            camGo.AddComponent<AudioListener>();
            var data = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (data == null) data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;

            AddQualityManager(b);
            AddVolume(b);
            var menu = new GameObject("MenuUI").AddComponent<MainMenuUI>();
            BuildUtil.Set(menu, "coopPrefab", AssetDatabase.LoadAssetAtPath<LastEmber.Net.CoopSession>("Assets/_Game/Prefabs/Net/PF_Coop.prefab"));
            EditorSceneManager.SaveScene(scene, SceneDir + "/MainMenu.unity");
        }
    }
}
