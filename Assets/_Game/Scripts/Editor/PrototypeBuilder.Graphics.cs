using System.Linq;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastEmber.EditorTools
{
    /// <summary>The look of the world: sky, light, picture settings. Part of the full build; the menu item renews only this.</summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Width of the cloud picture for Low, Medium, High and Ultra.</summary>
        private static readonly int[] CloudSizes = { 896, 1280, 1536, 2048 };
        /// <summary>How far single trees are drawn (as flat pictures) for each level (m).</summary>
        private static readonly float[] FarTreeDistances = { 800f, 1200f, 1600f, 2400f };

        [MenuItem("Tools/Last Ember/Update Graphics")]
        public static void UpdateGraphics()
        {
            BuildTime();
            BuildSkyMaterial();
            BuildVolumeProfile();
            BuildTrees(null);
            var world = AssetDatabase.LoadAssetAtPath<WorldGenSettings>(DataDir + "/World/WG_Default.asset");
            BuildFarMaterials(world, BuildTerrainMaterial());
            BuildMeadow(world);
            BuildRocks(AssetDatabase.LoadAssetAtPath<ItemDefinition>(DataDir + "/Items/Item_stone.asset"));
            BuildScratchedRock(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/World/PF_Scratch.prefab"));
            RebuildGatherables(world);
            RefreshFires();
            RefreshHands();
            RefreshAnimals();
            BuildUtil.RefreshThings();
            ProjectSetup.SetupRenderPipelines();
            for (int i = 0; i < 4; i++)
            {
                var q = AssetDatabase.LoadAssetAtPath<QualityProfile>($"{DataDir}/Quality/Quality_{i}_{ProjectSetup.Levels[i]}.asset");
                q.cloudSize = CloudSizes[i];
                LevelExtras(q, i);
                q.postProcessing = true;
                q.farTreeDistance = FarTreeDistances[i];
                EditorUtility.SetDirty(q);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>What sets High and Ultra apart: they stay sharp on slow computers and show sunlight in the air.</summary>
        private static void LevelExtras(QualityProfile q, int level)
        {
            q.minAdaptiveScale = new[] { 0.6f, 0.7f, 0.85f, 1f }[level];
            q.sunShaftSteps = new[] { 14, 14, 18, 28 }[level];
            q.advancedShaders = level >= 2;
            q.advancedShadowDistance = 60f;
            q.advancedLook = BuildVolumeProfile("VP_Advanced", 0.8f, 0.95f, 0.75f, 20f, 16f, 0.3f);
        }

        private static Material[] ArmMaterials() => new[] { BlenderMaterial("FP_Arms", 1.4f), BlenderMaterial("Fur_Strands", cutout: true) };

        /// <summary>Puts the hands of Blender/tools/le_hands.py on the player made earlier.</summary>
        private static void RefreshHands()
        {
            const string path = PrefabDir + "/Player/PF_Player.prefab";
            var mats = ArmMaterials();
            var root = PrefabUtility.LoadPrefabContents(path);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if (r.GetComponent<MeshFilter>().sharedMesh is Mesh m && m != null && m.name.StartsWith("SM_FP_Arm_")) r.sharedMaterials = mats;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>The plants one gathers from, rebuilt as the full build does it. Items are only read, never changed.</summary>
        private static void RebuildGatherables(WorldGenSettings world)
        {
            var b = new Build();
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { DataDir + "/Items" }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                b.items[item.id] = item;
            }
            world.bushPrefab = BuildBush(b);
            world.hazelnutPrefab = BuildHazelnut(b);
            world.tallGrassPrefab = BuildTallGrass(b);
            world.nettlePrefab = BuildNettle(b);
            BuildLakePlants(world);
            BuildBogPlants(b, world);
            BuildFruitPlants(b, world);
            EditorUtility.SetDirty(world);
        }

        private static TimeSettings BuildTime()
        {
            // a fast day for the prototype (12 real minutes), long enough nights to need a fire
            var t = BuildUtil.LoadOrCreate<TimeSettings>(DataDir + "/Settings/TimeSettings.asset");
            t.realMinutesPerDay = 12f; t.startHour = 9f; t.sunriseHour = 6f; t.sunsetHour = 21f; t.daysPerSeason = 6;
            t.atmosphere = AssetDatabase.LoadAssetAtPath<SkyAtmosphere>(SkyAtmosphereBaker.AssetPath);
            if (t.atmosphere == null) t.atmosphere = SkyAtmosphereBaker.Bake();
            t.sunlight = 2.6f; t.overcastLight = 0.5f;
            t.eyeAdaptation = ElevationCurve((-90f, 0f), (-18f, 0f), (-12f, 5f), (-7f, 9f), (-4f, 7f), (-2f, 4.6f), (0f, 2.9f), (2f, 2.2f), (5f, 1.8f),
                (10f, 1.5f), (20f, 1.22f), (35f, 1.05f), (50f, 1f), (90f, 1f));
            t.shadeBoost = ElevationCurve((-90f, 2.6f), (0f, 2.6f), (5f, 2.2f), (15f, 1.7f), (30f, 1.45f), (90f, 1.4f));
            t.fogDensity = Curve((0, 0.012f), (5f, 0.014f), (7f, 0.018f), (10f, 0.008f), (18f, 0.008f), (21f, 0.011f), (24, 0.012f));
            t.visibleFog = Curve((0, 0.0008f), (5f, 0.002f), (6.5f, 0.0032f), (8f, 0.0012f), (10f, 0.0003f), (18f, 0.0003f), (21f, 0.0008f), (24, 0.0008f));
            t.moonMaxIntensity = 0.3f; t.moonlessAmbient = 60f; t.fullMoonAmbient = 65f; t.nightSky = new Color(0.11f, 0.136f, 0.21f);
            t.moonColor = new Color(0.72f, 0.8f, 0.95f);
            t.latitude = 46f;
            t.starCatalog = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Game/Data/Sky/Stars_BSC5.txt");
            t.starMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightStars.mat");
            t.milkyWayMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightMilkyWay.mat");
            t.moonMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightMoon.mat");
            EditorUtility.SetDirty(t);
            return t;
        }

        private static Material BuildSkyMaterial() =>
            BuildUtil.SaveAsset(new Material(Shader.Find("Last Ember/Sky")), MatDir + "/M_Sky.mat");

        private const string GroundDir = "Assets/_Game/Art/Textures/Ground/";

        /// <summary>The ground: nine photo-scanned kinds (made by Tools/make_ground_textures.py) mixed by the terrain shader.</summary>
        private static Material BuildTerrainMaterial()
        {
            var mat = MaterialWith("M_Terrain", "Last Ember/Terrain");
            mat.SetTexture("_GroundColor", Sheet("T_Ground_Color.jpg", true));
            mat.SetTexture("_GroundShape", Sheet("T_Ground_Shape.jpg", false));
            mat.SetTexture("_Patches", Picture(GroundDir + "T_Patches.png", false));
            return mat;
        }

        /// <summary>The material of this name, made if it is missing, with one of the game's own shaders.</summary>
        private static Material MaterialWith(string name, string shader)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) m = BuildUtil.SaveAsset(new Material(Shader.Find(shader)), path);
            m.name = name;
            m.shader = Shader.Find(shader);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private const string TreeTexDir = "Assets/_Game/Art/Textures/Trees/";

        /// <summary>"Bark_Pine" or "Twigs_Pine": pictures made by Tools/make_bark_textures.py and make_twig_textures.py.</summary>
        private static Material TreeMaterial(string name, float give)
        {
            bool bark = name.StartsWith("Bark_");
            string end = bark ? ".jpg" : ".png";
            var m = MaterialWith("M_Tree_" + name, bark ? "Last Ember/Lit" : "Last Ember/Plant");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TreeTexDir}T_{name}_Color{end}"));
            m.SetTexture("_Shape", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TreeTexDir}T_{name}_Shape{end}"));
            m.SetFloat("_Give", give);
            bool birch = name.EndsWith("Birch"), willow = name.EndsWith("Willow"), pine = name.EndsWith("Pine");
            if (bark)
            {
                m.SetFloat("_Shine", birch ? 0.25f : 0.15f);
                m.SetFloat("_Relief", birch ? 0.8f : 1.2f);
                m.SetFloat("_Moss", birch ? 0.75f : pine ? 0.55f : 1f);
                m.SetFloat("_MossHeight", birch ? 0.7f : pine ? 0.6f : 1.1f);
                m.SetFloat("_SnowHold", 0.75f);
                m.SetColor("_Upper", pine ? new Color(1.5f, 1.05f, 0.75f, 0.4f).gamma : Color.white); // old pines are orange higher up
            }
            else
            {
                m.SetFloat("_Cutoff", 0.4f);
                m.SetFloat("_Round", 0.6f);
                m.SetFloat("_Shine", birch || willow ? 0.3f : 0.22f);
                m.SetFloat("_Loose", birch || willow ? 0.045f : 0.015f);
                m.SetFloat("_SnowHold", 0.8f);
                m.SetColor("_Through", birch ? new Color(0.62f, 0.68f, 0.25f) : willow ? new Color(0.55f, 0.64f, 0.32f) : new Color(0.35f, 0.45f, 0.2f));
            }
            return m;
        }

        /// <summary>One look for all rocks: a scan shared by the six models (Blender/tools/le_boulders.py). Moss grows on them in the forest.</summary>
        private static Material RockMaterial()
        {
            var m = MaterialWith("M_Rock", "Last Ember/Lit");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Textures/Rocks/T_Rock_Color.jpg"));
            m.SetTexture("_Shape", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Textures/Rocks/T_Rock_Shape.jpg"));
            m.SetFloat("_Relief", 1.1f); m.SetFloat("_Shine", 0.22f); m.SetFloat("_Moss", 0.9f); m.SetFloat("_MossHeight", 0.7f); m.SetFloat("_SnowHold", 1f);
            return m;
        }

        /// <summary>Grass of every biome and the plants that only decorate: Blender/tools/le_meadow.py, pictures by Tools/make_twig_textures.py.</summary>
        private static void BuildMeadow(WorldGenSettings s)
        {
            Material Look(string name, string sheet, bool grass, float round, float shine, float snow, Color through)
            {
                var m = MaterialWith("M_" + name, "Last Ember/Plant");
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Game/Art/Textures/Plants/T_{sheet}_Color.png"));
                m.SetTexture("_Shape", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Game/Art/Textures/Plants/T_{sheet}_Shape.png"));
                m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Round", round); m.SetFloat("_Shine", shine); m.SetFloat("_SnowHold", snow);
                m.SetFloat("_Give", 0.12f); m.SetFloat("_Loose", 0.01f); m.SetColor("_Through", through);
                m.SetFloat("_Low", 1f); m.EnableKeyword("_LOW");
                m.SetFloat("_Grass", grass ? 1f : 0f);
                m.SetColor("_BaseColor", grass ? new Color(0.72f, 0.72f, 0.72f).gamma : Color.white);  // blades shade each other
                if (grass) m.EnableKeyword("_GRASS"); else m.DisableKeyword("_GRASS");
                return m;
            }
            GameObject Model(string name, Material m) =>
                BuildUtil.SavePrefab(BlenderPart($"Plants/SM_{name}.fbx", "SM_" + name, "PF_" + name, null, new[] { m }, false), $"{PrefabDir}/World/PF_{name}.prefab");

            var blades = Look("Meadow", "Meadow", true, 1f, 0.1f, 0.5f, new Color(0.62f, 0.66f, 0.3f));
            var leaves = Look("Herbs", "Herbs", false, 0.25f, 0.2f, 0.6f, new Color(0.6f, 0.68f, 0.25f));
            var twigs = Look("Shrub", "Meadow", false, 0.5f, 0.15f, 0.7f, new Color(0.45f, 0.5f, 0.25f));
            var grass = new[] { "Meadow", "Steppe", "Forest", "Tundra", "Sedge" }.ToDictionary(n => n, n => Model("Grass_" + n, blades));
            s.grassPrefab = grass["Meadow"];
            foreach (var b in s.biomes)
            {
                b.grassPrefab = grass[b.biome == Biome.Steppe ? "Steppe" : b.biome == Biome.Forest ? "Forest" : b.biome == Biome.Bog ? "Sedge"
                    : b.biome == Biome.Mountains || b.biome == Biome.Tundra ? "Tundra" : "Meadow"];
                EditorUtility.SetDirty(b);
            }
            Vector2 all = new Vector2(0f, 1f), deepForest = new Vector2(0.5f, 1f), notDry = new Vector2(0f, 0.55f), size = new Vector2(0.75f, 1.25f);
            WildPlant Wild(string name, Material m, float amount, Vector2 forest, Vector2 dry, float patch, float rarity) => new WildPlant
            {
                prefab = Model("Plant_" + name, m), perSquareMetre = amount, forestFloor = forest, wetness = all, dryness = dry,
                patchSize = patch, rarity = rarity, size = size,
            };
            s.wildPlants = new[]
            {
                Wild("Fern_A", leaves, 0.12f, deepForest, notDry, 1.6f, 0f), Wild("Fern_B", leaves, 0.15f, deepForest, notDry, 1.2f, 0.05f),
                Wild("Herbs", leaves, 0.25f, new Vector2(0f, 0.6f), notDry, 0.8f, 0.1f), Wild("Shrub", twigs, 0.2f, new Vector2(0.3f, 1f), all, 1.4f, 0.05f),
            };
            EditorUtility.SetDirty(s);
        }

        /// <summary>A hand-made plant's own bake (Blender/tools/le_bog.py, le_lake.py) on the plant shader, so it sways and carries snow.</summary>
        private static Material WildMaterial(string bake, float give, bool cutout = false)
        {
            var m = MaterialWith("M_Wild_" + bake, "Last Ember/Plant");
            const string plants = "Assets/_Game/Art/Textures/Plants/";
            // a twig sheet, where there is one, replaces the old bake; its alpha is coverage
            var col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{plants}T_{bake}_Color.png");
            if (col != null) cutout = true;
            else col = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_{bake}_BaseColor.png");
            if (col == null) throw new System.Exception($"[LastEmber] Missing Blender texture T_{bake}_BaseColor.png");
            var shape = AssetDatabase.LoadAssetAtPath<Texture2D>($"{plants}T_{bake}_Shape.png");
            if (shape == null) shape = AssetDatabase.LoadAssetAtPath<Texture2D>(plants + "T_Plain_Shape.png");
            m.SetTexture("_BaseMap", col);
            m.SetTexture("_Shape", shape);
            m.SetFloat("_Cutoff", cutout ? 0.4f : 0f);     // opaque bakes keep smoothness in alpha: nothing may be cut
            m.SetFloat("_Round", 0.35f); m.SetFloat("_Shine", 0.2f); m.SetFloat("_SnowHold", 0.6f);
            m.SetFloat("_Give", give); m.SetFloat("_Loose", 0.01f); m.SetColor("_Through", new Color(0.5f, 0.6f, 0.25f));
            m.SetFloat("_Low", 0f); m.DisableKeyword("_LOW");
            m.SetFloat("_Grass", 0f); m.DisableKeyword("_GRASS");
            return m;
        }

        /// <summary>The land and the trees beyond the real chunks (see FarLand).</summary>
        private static void BuildFarMaterials(WorldGenSettings s, Material terrain)
        {
            s.farLandMaterial = MaterialWith("M_FarLand", "Last Ember/Far Land");
            foreach (string wide in new[] { "_Far0", "_Far1", "_Far2" }) s.farLandMaterial.SetVector(wide, terrain.GetVector(wide));
            foreach (string t in new[] { "_GroundColor", "_Patches" }) s.farLandMaterial.SetTexture(t, terrain.GetTexture(t));
            s.farTreeMaterial = MaterialWith("M_FarTrees", "Last Ember/Far Trees");
            FarTreeBaker.Assign(s);
            EditorUtility.SetDirty(s);
        }

        /// <summary>A picture of 3 x 3 squares, read as a stack of nine textures.</summary>
        private static Texture2DArray Sheet(string file, bool color)
        {
            string path = GroundDir + file;
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            var s = new TextureImporterSettings();
            t.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.Texture2DArray;
            s.flipbookColumns = 3; s.flipbookRows = 3;
            s.sRGBTexture = color; s.mipmapEnabled = true; s.aniso = 4; s.ignoreMipmapLimit = true;   // the ground fills half the screen: full size on Low too
            s.wrapMode = TextureWrapMode.Repeat; s.filterMode = FilterMode.Trilinear;
            t.SetTextureSettings(s);
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.streamingMipmaps = false;
            t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        }

        /// <summary>A repeating picture, as colours or as plain numbers.</summary>
        private static Texture2D Picture(string path, bool color)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.sRGBTexture = color; t.mipmapEnabled = true; t.anisoLevel = 4;
            t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>The finish of the picture, like a photo: soft highlights, a little glow round bright things.</summary>
        private static VolumeProfile BuildVolumeProfile(string file = "VP_Global", float glow = 0.3f, float glowFrom = 1.1f, float glowWidth = 0.65f,
            float contrast = 8f, float colour = 0f, float flare = 0f)
        {
            ProjectSetup.EnsureFolder(DataDir + "/Settings");
            string path = DataDir + $"/Settings/{file}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            T C<T>() where T : VolumeComponent
            {
                if (profile.TryGet(out T c)) return c;
                c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            C<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var bloom = C<Bloom>();
            bloom.intensity.Override(glow); bloom.threshold.Override(glowFrom); bloom.scatter.Override(glowWidth);
            if (flare > 0f) C<ScreenSpaceLensFlare>().intensity.Override(flare);
            var grade = C<ColorAdjustments>();
            grade.contrast.Override(contrast); grade.saturation.Override(colour); grade.postExposure.Override(0f);
            var edge = C<Vignette>();
            edge.intensity.Override(0.18f); edge.smoothness.Override(0.45f);
            C<WhiteBalance>().temperature.Override(0f);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            EditorUtility.SetDirty(profile);
            return profile;
        }
    }
}
