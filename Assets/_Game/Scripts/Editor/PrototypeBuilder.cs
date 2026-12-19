using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;
using LastEmber.World;
using LePlayerSettings = LastEmber.Player.PlayerSettings;

namespace LastEmber.EditorTools
{
    /// <summary>
    /// Builds the whole prototype from code: data assets, placeholder textures/materials/meshes, prefabs,
    /// the valley (terrain, river, trees, rocks), the World and MainMenu scenes and the build settings.
    /// Safe to re-run: existing assets are updated in place so references keep working.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        public const string DataDir = "Assets/_Game/Data";
        public const string ArtDir = "Assets/_Game/Art";
        public const string MeshDir = "Assets/_Game/Art/Meshes";
        public const string MatDir = "Assets/_Game/Art/Materials";
        public const string PrefabDir = "Assets/_Game/Prefabs";
        public const string SceneDir = "Assets/_Game/Scenes";

        private static int LayerPlayer => LayerMask.NameToLayer("Player");
        private static int LayerFP => LayerMask.NameToLayer("FirstPerson");
        private static int LayerAnimal => LayerMask.NameToLayer("Animal");
        private const int LayerWater = 4;
        private const int LayerIgnoreRaycast = 2;

        private class Build
        {
            public TimeSettings time;
            public SurvivalSettings survival;
            public TemperatureSettings temperature;
            public LePlayerSettings player;
            public ItemDatabase db;
            public ProgressSettings progress;
            public readonly Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>();
            public readonly Dictionary<string, RecipeDefinition> recipes = new Dictionary<string, RecipeDefinition>();
            public AnimalDefinition hare, wolf, bear, pup;
            public FishDefinition[] fish;
            public ParticleSystem fishRipples, fishSplash;
            public QualityProfile[] quality;
            public readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
            public readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
            public AnimalBrain[] legends;
            public GameObject[] birdPrefabs;
            public GameObject campfire, playerPrefab, harePrefab, wolfPrefab, pupPrefab, bearPrefab, smilodonPrefab, mammothPrefab, reindeerPrefab, bushPrefab, hazelnutPrefab, deadwoodPrefab, tallGrassPrefab, mudPrefab, nettlePrefab;
            public GameObject[] treePrefabs, rockPrefabs;
            public Material sky;
        }

        [MenuItem("Tools/Last Ember/2. Build Prototype")]
        public static void BuildAll()
        {
            var b = new Build();
            try
            {
                Step("Data", 0.05f); BuildData(b);
                Step("Textures", 0.15f); BuildTextures(b);
                AssetDatabase.SaveAssets();
                ReloadTextures(b);
                Step("Materials", 0.3f); BuildMaterials(b);
                Step("Prefabs", 0.4f); BuildPrefabs(b);
                Step("World scene", 0.55f); BuildWorldScene(b);
                Step("Main menu", 0.9f); BuildMenuScene(b);
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(SceneDir + "/MainMenu.unity", true),
                    new EditorBuildSettingsScene(SceneDir + "/World.unity", true)
                };
                BuildTrapsOnly();
                BuildTeaOnly();
                BuildCraftVisualsOnly();
                ItemIconBaker.BakeRecipes();
                AssetDatabase.SaveAssets();
                Debug.Log("[LastEmber] Prototype built.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private static void Step(string what, float p)
        {
            Debug.Log("[LastEmber] Building: " + what);
            if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Last Ember", what, p);
        }

        // =====================================================================
        // Data
        // =====================================================================

        private static Gradient G(params (float hour, Color c)[] keys)
        {
            UnityEngine.Debug.Assert(keys.Length <= 8, "Gradient has more than 8 keys; Unity turns it white");
            var g = new Gradient();
            g.SetKeys(keys.Select(k => new GradientColorKey(k.c, k.hour / 24f)).ToArray(),
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private static AnimationCurve Curve(params (float hour, float v)[] keys)
        {
            var c = new AnimationCurve(keys.Select(k => new Keyframe(k.hour / 24f, k.v)).ToArray());
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        private static AnimationCurve ElevationCurve(params (float elevation, float v)[] keys)
        {
            var c = new AnimationCurve(keys.Select(k => new Keyframe(k.elevation, k.v)).ToArray());
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        private static void BuildData(Build b)
        {
            string s = DataDir + "/Settings";

            // --- Time: a fast day for the prototype (12 real minutes), long enough nights to need a fire.
            var t = b.time = BuildUtil.LoadOrCreate<TimeSettings>(s + "/TimeSettings.asset");
            t.realMinutesPerDay = 12f; t.startHour = 9f; t.sunriseHour = 6f; t.sunsetHour = 21f; t.daysPerSeason = 6;
            Color night = new Color(0.05f, 0.07f, 0.14f);
            Color blueHour = new Color(0.28f, 0.32f, 0.48f);
            Color dawn = new Color(1f, 0.42f, 0.25f);
            Color warmLight = new Color(1f, 0.72f, 0.52f);
            Color day = new Color(1f, 0.95f, 0.86f);
            Color dusk = new Color(1f, 0.48f, 0.29f);
            // Eight keys at most per gradient: Unity drops a longer list and the gradient turns white (white nights).
            t.sunColor = G(
                (0, night), (5.2f, blueHour), (6.0f, dawn), (7.8f, day),
                (18f, day), (20.3f, dusk), (21.1f, blueHour), (24, night));
            t.sunIntensity = Curve(
                (0, 0), (5.6f, 0), (6.2f, 0.15f), (6.8f, 0.55f), (8f, 0.9f), (10f, 1.25f),
                (17f, 1.25f), (18.5f, 1.1f), (19.5f, 0.85f), (20.3f, 0.5f), (21.1f, 0.05f),
                (21.5f, 0), (24, 0));

            // The world light and fog share the longer blue-hour and warm-horizon transitions.
            t.ambientSky = G(
                (0, new Color(0.025f, 0.03f, 0.055f)), (5.8f, new Color(0.13f, 0.11f, 0.18f)),
                (6.5f, new Color(0.29f, 0.19f, 0.21f)), (9.5f, new Color(0.45f, 0.50f, 0.58f)),
                (18f, new Color(0.45f, 0.50f, 0.58f)), (19.5f, new Color(0.40f, 0.25f, 0.25f)),
                (21.3f, new Color(0.12f, 0.085f, 0.14f)), (24, new Color(0.025f, 0.03f, 0.055f)));
            t.ambientEquator = G(
                (0, new Color(0.018f, 0.02f, 0.035f)), (5.8f, new Color(0.10f, 0.075f, 0.12f)),
                (6.5f, new Color(0.24f, 0.15f, 0.15f)), (9.5f, new Color(0.34f, 0.35f, 0.34f)),
                (18f, new Color(0.34f, 0.35f, 0.34f)), (19.5f, new Color(0.28f, 0.17f, 0.15f)),
                (21.3f, new Color(0.08f, 0.055f, 0.09f)), (24, new Color(0.018f, 0.02f, 0.035f)));
            t.ambientGround = G(
                (0, new Color(0.01f, 0.01f, 0.015f)), (5.8f, new Color(0.035f, 0.025f, 0.03f)),
                (6.5f, new Color(0.10f, 0.07f, 0.06f)), (10f, new Color(0.19f, 0.18f, 0.15f)),
                (17f, new Color(0.19f, 0.18f, 0.15f)), (19.5f, new Color(0.13f, 0.075f, 0.06f)),
                (22f, new Color(0.01f, 0.01f, 0.015f)), (24, new Color(0.01f, 0.01f, 0.015f)));
            t.fogColor = G(
                (0, new Color(0.02f, 0.025f, 0.045f)), (5.8f, new Color(0.19f, 0.13f, 0.17f)),
                (6.6f, new Color(0.57f, 0.34f, 0.27f)), (10f, new Color(0.62f, 0.68f, 0.74f)),
                (17f, new Color(0.62f, 0.68f, 0.74f)), (19.5f, new Color(0.52f, 0.29f, 0.22f)),
                (21.5f, new Color(0.08f, 0.07f, 0.12f)), (24, new Color(0.02f, 0.025f, 0.045f)));
            t.fogDensity = Curve((0, 0.012f), (5f, 0.014f), (7f, 0.018f), (10f, 0.008f), (18f, 0.008f), (21f, 0.011f), (24, 0.012f));

            // The whole procedural sky dome changes over the day; low sun thickens the atmosphere.
            // Eight keys at most (Unity's gradient limit); before the first and after the last it stays night.
            t.skyboxTint = G(
                (4.8f, new Color(0.30f, 0.36f, 0.52f)), (6.3f, new Color(0.78f, 0.48f, 0.38f)),
                (7.2f, new Color(0.64f, 0.55f, 0.56f)), (9f, new Color(0.52f, 0.62f, 0.76f)),
                (18f, new Color(0.52f, 0.62f, 0.76f)), (19.4f, new Color(0.69f, 0.48f, 0.42f)),
                (20.2f, new Color(0.86f, 0.48f, 0.34f)), (22.2f, new Color(0.30f, 0.36f, 0.52f)));
            t.skyboxGroundColor = G(
                (4.8f, new Color(0.018f, 0.025f, 0.05f)), (6.3f, new Color(0.34f, 0.16f, 0.12f)),
                (7.2f, new Color(0.30f, 0.21f, 0.19f)), (9f, new Color(0.25f, 0.28f, 0.31f)),
                (18f, new Color(0.25f, 0.28f, 0.31f)), (19.4f, new Color(0.34f, 0.17f, 0.12f)),
                (20.2f, new Color(0.42f, 0.18f, 0.12f)), (22.2f, new Color(0.018f, 0.025f, 0.05f)));
            t.skyboxExposureByElevation = ElevationCurve(
                (-90f, 0.02f), (-18f, 0.02f), (-8f, 0.035f), (-4f, 0.10f), (-1f, 0.25f),
                (0f, 0.42f), (1f, 0.56f), (4f, 0.78f), (10f, 0.98f), (20f, 1.08f), (90f, 1.1f));
            t.skyboxAtmosphereByElevation = ElevationCurve(
                (-90f, 1.05f), (-18f, 1.05f), (-8f, 1.12f), (-4f, 1.35f), (-1f, 2.05f),
                (0f, 2.4f), (2f, 2.2f), (6f, 1.55f), (12f, 1.2f), (30f, 1.1f), (90f, 1.1f));            t.moonMaxIntensity = 0.09f;
            t.moonColor = new Color(0.55f, 0.65f, 0.9f);
            t.latitude = 46f;
            t.starCatalog = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Game/Data/Sky/Stars_BSC5.txt");
            t.starMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightStars.mat");
            t.milkyWayMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightMilkyWay.mat");
            t.moonMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_NightMoon.mat");
            EditorUtility.SetDirty(t);

            // --- Survival: tuned so one cold night without a fire is deadly, thirst kills in ~15 real minutes.
            var sv = b.survival = BuildUtil.LoadOrCreate<SurvivalSettings>(s + "/SurvivalSettings.asset");
            sv.hungerDrainPerHour = 4f; sv.starvationDamagePerHour = 6f;
            sv.thirstDrainPerHour = 6f; sv.dehydrationDamagePerHour = 9f;
            sv.comfortTemperatureC = 5f; sv.warmthLossPerDegreeHour = 1.8f; sv.warmthGainPerDegreeHour = 3f;
            sv.hideCoverWarmthRateMultiplier = 0.6f;
            sv.maxWarmthChangePerHour = 45f; sv.hypothermiaDamagePerHour = 16f;
            EditorUtility.SetDirty(sv);

            var tp = b.temperature = BuildUtil.LoadOrCreate<TemperatureSettings>(s + "/TemperatureSettings.asset");
            tp.fireMaxHeatC = 30f; tp.fireRadius = 5f;
            EditorUtility.SetDirty(tp);

            b.player = BuildUtil.LoadOrCreate<LePlayerSettings>(s + "/PlayerSettings.asset");
            EditorUtility.SetDirty(b.player);

            // --- Items
            ItemDefinition Item(string id, string name, ItemCategory cat, float kg, int stack, Color icon)
            {
                var it = BuildUtil.LoadOrCreate<ItemDefinition>($"{DataDir}/Items/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.weightKg = kg; it.maxStack = stack; it.iconColor = icon;
                b.items[id] = it;
                return it;
            }
            var stick = Item("stick", "Stick", ItemCategory.Material, 0.4f, 20, new Color(0.55f, 0.4f, 0.25f));
            stick.fuelMinutes = 120f; stick.damage = 6f;
            // held upright like the torch (same fist pose), user request
            stick.grip = HandGrip.Torch; stick.heldEuler = new Vector3(0f, -110f, 0f); stick.heldPosition = new Vector3(-0.221f, 0.010f, -0.125f); // curved stick: grip 0.25 m from its centre (AgentScripts/StickGrip)
            var stone = Item("stone", "Stone", ItemCategory.Material, 0.6f, 10, new Color(0.55f, 0.55f, 0.55f));
            stone.throwable = true; stone.damage = 5f; stone.throwSpeed = 20f; stone.heldPosition = Vector3.zero;
            var sharp = Item("sharp_stone", "Sharp stone", ItemCategory.Tool, 0.3f, 5, new Color(0.75f, 0.75f, 0.8f));
            sharp.toolType = ToolType.SharpStone; sharp.damage = 8f; sharp.reach = 1.4f; sharp.durability = 40; sharp.heldPosition = Vector3.zero;
            var spear = Item("spear", "Wooden spear", ItemCategory.Weapon, 1.2f, 1, new Color(0.7f, 0.55f, 0.35f));
            spear.toolType = ToolType.Spear; spear.damage = 22f; spear.reach = 2.4f; spear.throwable = true; spear.throwSpeed = 24f; spear.durability = 25;
            spear.heldPosition = new Vector3(0f, 0.035f, 0.25f); spear.heldEuler = new Vector3(-8f, 0f, 0f);
            var berries = Item("berries", "Berries", ItemCategory.Food, 0.1f, 20, new Color(0.6f, 0.08f, 0.12f)); berries.damage = 1f;
            berries.hungerRestore = 6f; berries.thirstRestore = 2f; berries.spoilDays = 3f; berries.heldPosition = new Vector3(0f, -0.012f, 0.1f); berries.heldScale = 1.4f;
            var hazelnuts = Item("hazelnuts", "Hazelnuts", ItemCategory.Food, 0.05f, 30, new Color(0.56f, 0.34f, 0.16f));
            hazelnuts.damage = 1f; hazelnuts.hungerRestore = 9f; hazelnuts.spoilDays = 0f; hazelnuts.heldPosition = new Vector3(0f, -0.012f, 0.1f); hazelnuts.heldScale = 1.4f; // small: pinched in front of the fingers, not hidden in the fist
            var carried = Item("wolf_pup", "Your wolf", ItemCategory.Material, 8f, 1, new Color(0.45f, 0.43f, 0.4f)); carried.heldPosition = Vector3.zero;
            var cooked = Item("cooked_meat", "Cooked meat", ItemCategory.Food, 0.4f, 5, new Color(0.45f, 0.25f, 0.12f)); cooked.damage = 10f;
            cooked.hungerRestore = 30f; cooked.spoilDays = 3f; cooked.heldPosition = Vector3.zero;
            var raw = Item("raw_meat", "Raw meat", ItemCategory.Food, 0.5f, 5, new Color(0.7f, 0.15f, 0.15f)); raw.damage = 7f;
            raw.hungerRestore = 12f; raw.poisonChance = 0.35f; raw.spoilDays = 1.5f; raw.cookedResult = cooked; raw.heldPosition = Vector3.zero;
            var hide = Item("hide", "Hide", ItemCategory.Material, 1.0f, 5, new Color(0.5f, 0.42f, 0.32f)); hide.damage = 11f; hide.isSkin = true;
            hide.heldPosition = Vector3.zero;
            var grass = Item("grass", "Grass", ItemCategory.Material, 0.05f, 40, new Color(0.72f, 0.62f, 0.32f)); grass.damage = 2f; grass.fuelMinutes = 3f;
            grass.heldPosition = Vector3.zero; grass.heldEuler = new Vector3(-35f, 0f, 0f);
            var leaves = Item("leaves", "Leaves", ItemCategory.Material, 0.03f, 40, Color.green);
            SetUpLeavesItem(leaves);
            var rope = Item("rope", "Rope", ItemCategory.Material, 0.2f, 10, new Color(0.6f, 0.48f, 0.26f)); rope.damage = 13f;
            rope.heldPosition = Vector3.zero;
            var mud = Item("mud", "Mud", ItemCategory.Material, 1.0f, 10, new Color(0.3f, 0.21f, 0.13f)); mud.damage = 1.5f;
            mud.heldPosition = Vector3.zero;
            var pyrite = Item("pyrite", "Pyrite", ItemCategory.Material, 0.5f, 5, new Color(0.8f, 0.68f, 0.28f)); pyrite.damage = 3f;
            pyrite.heldPosition = Vector3.zero;
            // raw nettle has no hunger value (not food) and must be cooked; cooking removes the sting
            var nettleRaw = Item("nettle_raw", "Raw nettle", ItemCategory.Food, 0.1f, 20, new Color(0.3f, 0.5f, 0.2f));
            nettleRaw.healthChange = -10f; nettleRaw.handDamageOnGather = 4f; nettleRaw.spoilDays = 1f; nettleRaw.heldPosition = Vector3.zero;
            var nettleCooked = Item("nettle_cooked", "Cooked nettle", ItemCategory.Food, 0.1f, 20, new Color(0.38f, 0.52f, 0.18f));
            nettleCooked.hungerRestore = 4f; nettleCooked.thirstRestore = 3f; nettleCooked.spoilDays = 2f; nettleCooked.heldPosition = Vector3.zero;
            nettleRaw.cookedResult = nettleCooked;
            // dry stems burn fast, like tinder
            var dryNettle = Item("dry_nettle", "Dry nettle stems", ItemCategory.Material, 0.05f, 20, new Color(0.55f, 0.5f, 0.3f));
            dryNettle.fuelMinutes = 8f; dryNettle.heldPosition = Vector3.zero;
            BuildFishItems(b);
            // heldPosition is now a nudge from the fist (HeldItemPose centres the mesh); clear the old far default
            foreach (var it in b.items.Values)
                if (it.heldPosition == new Vector3(0.25f, -0.25f, 0.5f)) it.heldPosition = Vector3.zero;
            BuildBearItems(b);
            BuildSmilodonItems(b);
            BuildClothesItems(b);
            BuildMammothItems(b);
            BuildLegendItems(b);
            BuildRareItems(b);
            BuildReindeerItems(b);
            BuildBogItems(b);
            BuildFruitItems(b);
            // Fishing and tier-4 gear (Blender/tools/le_fishing.py)
            var str = Item("string", "String", ItemCategory.Material, 0.02f, 40, new Color(0.62f, 0.52f, 0.3f)); str.damage = 1f;
            str.heldPosition = Vector3.zero;
            var bone = Item("bone", "Bone", ItemCategory.Material, 0.15f, 10, new Color(0.8f, 0.74f, 0.6f)); bone.damage = 5f;
            bone.heldPosition = Vector3.zero;
            var hook = Item("bone_hook", "Bone fish hook", ItemCategory.Material, 0.01f, 10, new Color(0.85f, 0.8f, 0.66f)); hook.damage = 1f;
            hook.heldPosition = Vector3.zero; hook.heldScale = 1.6f;
            var rod = Item("fishing_rod", "Fishing rod", ItemCategory.Tool, 0.5f, 1, new Color(0.5f, 0.38f, 0.22f));
            rod.toolType = ToolType.FishingRod; rod.durability = 10; rod.damage = 0f;
            rod.heldPosition = new Vector3(0f, 0.45f, 0.75f); // the mesh is centred on the fist: slide the 2.2 m rod forward so the hand grips the butt rod.heldEuler = new Vector3(-35f, 0f, 0f);
            var basket = Item("basket", "Basket", ItemCategory.Tool, 0.7f, 1, new Color(0.62f, 0.5f, 0.3f)); basket.damage = 1f;
            // short reach, hits by its weight; what is in it counts 25% lighter against carrying
            basket.extraSlots = 6; basket.carryFactor = 0.75f; basket.damagePerKg = 2.5f; basket.reach = 1.1f;
            // hangs from the fist by its handle: handle top in the hand, handle running through the fist
            basket.heldEuler = new Vector3(0f, 90f, 0f); basket.heldPosition = new Vector3(0f, -0.17f, 0f);
            var charred = Item("charred_stick", "Charred stick", ItemCategory.Material, 0.15f, 10, new Color(0.15f, 0.13f, 0.12f));
            charred.fuelMinutes = 30f; charred.damage = 5f;
            charred.heldPosition = new Vector3(0f, 0.1f, 0.07f); charred.heldEuler = new Vector3(-55f, 0f, 0f);
            var torch = Item("torch", "Torch", ItemCategory.Tool, 0.35f, 1, new Color(0.7f, 0.55f, 0.3f));
            // one torch per slot: each keeps its own burn
            torch.damage = 6f; torch.reach = 1.6f; torch.burnMinutes = 90f; torch.burntResult = charred;
            // through the fist's hole (hand X), head to the thumb side, gripped low on the stick (Blender grip study)
            torch.grip = HandGrip.Torch; torch.heldEuler = new Vector3(0f, -110f, 0f); torch.heldPosition = new Vector3(-0.199f, 0f, -0.065f); // fits SM_FP_Arm_R_Torch (wrist cocked 20°)
            // Ember carrier (#96), like the Iceman's: birch bark sewn into a box, the ember kept alive in tinder fungus
            var birchBark = Item("birch_bark", "Birch bark", ItemCategory.Material, 0.03f, 20, new Color(0.85f, 0.83f, 0.78f)); birchBark.fuelMinutes = 4f;
            var tinderFungus = Item("tinder_fungus", "Tinder fungus", ItemCategory.Material, 0.08f, 10, new Color(0.4f, 0.37f, 0.33f)); tinderFungus.fuelMinutes = 10f;
            var emberCarrier = Item("ember_carrier", "Ember carrier", ItemCategory.Tool, 0.15f, 1, new Color(0.8f, 0.78f, 0.72f));
            // one per slot: each keeps its own ember. 8 game hours (more with Hands skill); says it is weak at 75%
            emberCarrier.damage = 1f; emberCarrier.burnMinutes = 480f; emberCarrier.smoulders = true; emberCarrier.refuelItem = tinderFungus;
            emberCarrier.weakAt = 0.75f;
            emberCarrier.heldEuler = new Vector3(45f, 0f, 0f); // stands upright in the fist, lid on top (play-mode pose study)
            var stoneSpear = Item("stone_spear", "Stone spear", ItemCategory.Weapon, 1.4f, 1, new Color(0.55f, 0.5f, 0.45f));
            stoneSpear.toolType = ToolType.Spear; stoneSpear.damage = 34f; stoneSpear.reach = 2.4f; stoneSpear.throwable = true;
            stoneSpear.throwSpeed = 24f; stoneSpear.durability = 60;
            stoneSpear.heldPosition = spear.heldPosition; stoneSpear.heldEuler = spear.heldEuler;
            // Sinew, the stone axe and the logs it cuts (#37, #40, #105)
            var sinew = Item("sinew", "Sinew", ItemCategory.Material, 0.05f, 20, new Color(0.7f, 0.56f, 0.36f));
            sinew.damage = 1f; sinew.heldPosition = Vector3.zero;
            // Fat from butchering, burns well on the fire (#109)
            var fat = Item("fat", "Fat", ItemCategory.Material, 0.15f, 20, new Color(0.88f, 0.82f, 0.64f));
            fat.fuelMinutes = 15f; fat.heldPosition = Vector3.zero;
            // Christmas gift (one a year per world, see Christmas.cs): a carved reindeer on a base with the year
            var figurine = Item(Core.Christmas.FigurineId, "Christmas figurine", ItemCategory.Material, 0.35f, 1, new Color(0.85f, 0.78f, 0.62f));
            figurine.description = "A reindeer and a little fir carved from ivory on a dark wooden base. CHRISTMAS is cut into the front, and under it the year it was given.";
            figurine.standsUpright = true; figurine.flameproof = true; figurine.rarity = Crafting.Rarity.Rare; figurine.damage = 1f; figurine.heldPosition = Vector3.zero;
            var stoneAxe = Item("stone_axe", "Stone axe", ItemCategory.Tool, 1.8f, 1, new Color(0.42f, 0.36f, 0.3f));
            // short, heavy and slow: only a master thrower can throw it
            stoneAxe.throwableWhenMastered = true; stoneAxe.throwSpeed = 16f;
            stoneAxe.toolType = ToolType.Axe; stoneAxe.damage = 48f; stoneAxe.reach = 1.6f; stoneAxe.swingSeconds = 1.3f;
            stoneAxe.staminaFactor = 1.5f; stoneAxe.durability = 90; stoneAxe.iceDamageFactor = 1.5f;
            // upright in the fist like the torch, edge towards the middle of the view (play-mode pose study)
            stoneAxe.grip = HandGrip.Torch; stoneAxe.heldEuler = new Vector3(0f, 70f, 90f); stoneAxe.heldPosition = new Vector3(-0.045f, 0.001f, 0.019f); // the haft runs through the fist
            BuildKnifeData(b);
            var log = Item("log", "Log", ItemCategory.Material, 4f, 3, new Color(0.45f, 0.32f, 0.2f));
            log.damage = 7f; log.fuelMinutes = 540f; log.heldPosition = Vector3.zero;
            foreach (var it in b.items.Values) EditorUtility.SetDirty(it);

            // --- Recipes
            RecipeDefinition Recipe(string id, string name, float seconds, ItemDefinition output, params (ItemDefinition item, int count)[] ingredients)
            {
                var r = BuildUtil.LoadOrCreate<RecipeDefinition>($"{DataDir}/Recipes/Recipe_{id}.asset");
                r.id = id; r.displayName = name; r.tier = 1; r.craftSeconds = seconds; r.output = output; r.outputCount = 1;
                r.ingredients = ingredients.Select(x => new ItemAmount { item = x.item, count = x.count }).ToList();
                r.tools = new List<ItemDefinition>();
                r.buildPrefab = null;
                r.idea = ""; r.certain = false; r.chance = 0.3f; r.delayMinutes = 10f; r.deadlineHours = 36f; r.sleepFactor = 1f;
                r.cues = new List<IdeaCue>();
                r.prerequisites = new List<string>();
                b.recipes[id] = r;
                EditorUtility.SetDirty(r); // without this the asset stays blank on disk (empty rows in Ideas)
                return r;
            }
            // How each idea comes. Cues marked true count only with the materials in the bag.
            // The survival basics are certain: the right sight or act always brings them.
            void Basic(RecipeDefinition r, float minutes, float deadline, params (CueType type, bool materials)[] cues)
            {
                r.certain = true; r.delayMinutes = minutes; r.deadlineHours = deadline;
                r.cues = cues.Select(c => new IdeaCue(c.type, c.materials)).ToList();
            }
            void Bonus(RecipeDefinition r, float chance, float minutes, float deadline, params (CueType type, bool materials)[] cues)
            {
                r.chance = chance; r.delayMinutes = minutes; r.deadlineHours = deadline; r.sleepFactor = 0.5f;
                r.cues = cues.Select(c => new IdeaCue(c.type, c.materials)).ToList();
            }
            var sharpStoneRecipe = Recipe("sharp_stone", "Sharp stone", 4f, sharp, (stone, 2));
            sharpStoneRecipe.tier = 1;
            Basic(sharpStoneRecipe, 5f, 4f,
                (CueType.HoldMaterials, true), (CueType.Combine, true), (CueType.StrikeStone, false),
                (CueType.SeeSharpStone, false), (CueType.Scratch, false), (CueType.SeeScratch, false));

            // The first tools and survival methods form the base of the tree.
            // Prerequisites are ideas the new idea builds on, never its materials: needing rope to make a torch
            // is checked when crafting, not when the idea comes.
            var spearRecipe = Recipe("spear", "Wooden spear", 6f, spear, (stick, 1));
            spearRecipe.tools.Add(sharp);
            spearRecipe.tier = 2;
            Basic(spearRecipe, 8f, 8f, (CueType.HoldMaterials, true), (CueType.Combine, true),
                (CueType.SeeHunter, false), (CueType.SeeOldTool, false));

            var campfireRecipe = Recipe("campfire", "Campfire", 0f, null, (stone, 5), (stick, 3));
            campfireRecipe.tier = 1;
            campfireRecipe.canTakeApart = true;
            Basic(campfireRecipe, 2f, 6f,
                (CueType.SeeFire, false), (CueType.Spark, false), (CueType.RubStick, false),
                (CueType.Combine, true), (CueType.ColdNight, true));

            var stringRecipe = Recipe("string", "String", 2f, str, (grass, 1));
            stringRecipe.tier = 1;
            // certain: grass in the bag always brings it soon, since rope and the rod need string
            Basic(stringRecipe, 5f, 2f, (CueType.Combine, true), (CueType.HoldMaterials, true));

            var splint = Item("splint", "Splint", ItemCategory.Tool, 0.9f, 3, new Color(0.58f, 0.44f, 0.27f));
            splint.splint = true; splint.damage = 5f;
            splint.grip = stick.grip; splint.heldEuler = stick.heldEuler; splint.heldPosition = stick.heldPosition;
            var splintRecipe = Recipe("splint", "Splint", 8f, splint, (stick, 2), (rope, 1));
            splintRecipe.tier = 2;
            splintRecipe.idea = "Two straight sticks bound tight along a broken leg would hold the bone still.";
            Basic(splintRecipe, 1f, 6f, (CueType.BrokenLeg, false), (CueType.HoldMaterials, true), (CueType.Combine, true));

            var ropeRecipe = Recipe("rope", "Rope", 5f, rope, (str, 4));
            ropeRecipe.tier = 1;
            Bonus(ropeRecipe, 0.35f, 20f, 36f,
                (CueType.Combine, true), (CueType.HoldMaterials, true));

            // Insights are also technologies: later knowledge depends on earlier discoveries.
            var cooking = Recipe("cooking", "Cooking", 0f, null, (raw, 1));
            cooking.idea = "Meat held over the fire goes down better.";
            cooking.prerequisites.Add("campfire");
            cooking.tier = 2;
            Basic(cooking, 3f, 12f, (CueType.Hunger, true), (CueType.SeeFire, true), (CueType.Combine, true));

            var rackRecipe = Recipe("smoking_rack", "Smoking rack", 0f, null, (stick, 5), (rope, 2));
            rackRecipe.idea = "Fish hung in the smoke beside the fire dries and keeps for many days.";
            rackRecipe.prerequisites.Add("cooking");
            rackRecipe.tier = 2;
            Bonus(rackRecipe, 0.4f, 20f, 48f, (CueType.SeeFire, true), (CueType.HoldMaterials, true), (CueType.Combine, true));

            var cairnRecipe = Recipe("cairn", "Stone pile", 0f, null, (stone, 5));
            SetUpCairnRecipe(cairnRecipe);
            Basic(cairnRecipe, 3f, 4f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            SetUpFurBedRecipe(Recipe("fur_bed", "Fur bed", 0f, null), hide, grass);
            SetUpLeanToRecipe(Recipe("lean_to", "Branch shelter", 0f, null), stick, leaves);
            foreach (var it in b.items.Values) SetUpLeftover(it, bone);
            var seatRecipe = Recipe("stone_seat", "Stone seat", 0f, null, (stone, 4));
            SetUpSeatRecipe(seatRecipe);
            SetUpSeatCues(seatRecipe);

            var hookRecipe = Recipe("bone_hook", "Bone fish hook", 8f, hook, (bone, 1));
            hookRecipe.tools.Add(sharp);
            hookRecipe.tier = 2;
            hookRecipe.idea = "A sliver of bone, carved into a bent point, would catch in a fish's mouth.";
            Bonus(hookRecipe, 0.4f, 15f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true), (CueType.Hunger, true));

            var rodRecipe = Recipe("fishing_rod", "Fishing rod", 6f, rod, (stick, 1), (str, 1), (hook, 1));
            // Only the hook: a second link to String would cross the whole tree (string is still an ingredient).
            rodRecipe.tier = 2;
            Basic(rodRecipe, 5f, 12f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            var stoneSpearRecipe = Recipe("stone_spear", "Stone spear", 12f, stoneSpear, (stick, 1), (sharp, 1), (rope, 1));
            stoneSpearRecipe.prerequisites.Add("spear");
            stoneSpearRecipe.tier = 4;
            Bonus(stoneSpearRecipe, 0.35f, 20f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true), (CueType.SeeHunter, false));

            var axeRecipe = Recipe("stone_axe", "Stone axe", 20f, stoneAxe, (stick, 1), (sharp, 1), (sinew, 1));
            axeRecipe.tier = 4;
            axeRecipe.idea = "A heavy stone set across a stout handle and bound tight with sinew would bite into a trunk.";
            Bonus(axeRecipe, 0.4f, 20f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            // Bone and antler tools (#82, #137): the idea comes from holding the bone or antler.
            var awlRecipe = Recipe("bone_awl", "Bone awl", 8f, b.items["bone_awl"], (bone, 1));
            awlRecipe.tools.Add(sharp);
            awlRecipe.tier = 2;
            awlRecipe.idea = "A splinter of bone, scraped to a point on a stone, would push holes through hide.";
            Bonus(awlRecipe, 0.4f, 15f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            var needleRecipe = Recipe("bone_needle", "Bone needle", 15f, b.items["bone_needle"], (bone, 1));
            needleRecipe.tools.Add(sharp);
            needleRecipe.tools.Add(b.items["bone_awl"]); // the awl bores the eye
            needleRecipe.prerequisites.Add("bone_awl");
            needleRecipe.tier = 3;
            needleRecipe.idea = "A thin sliver of bone with a hole bored at one end would pull a string through hide behind it.";
            Bonus(needleRecipe, 0.35f, 20f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            // Clothes (#43, #110): sewn with the needle; the idea comes from holding the hides.
            foreach (var cs in Clothes)
            {
                var clothesRecipe = Recipe(cs.id, cs.name, cs.seconds, b.items[cs.id],
                    cs.ingredients.Select(x => (b.items[x.item], x.count)).ToArray());
                ConfigureClothesRecipe(clothesRecipe, cs, b.items);
            }

            var pickRecipe = Recipe("antler_pick", "Antler pick", 12f, b.items["antler_pick"], (b.items["antler"], 1), (stick, 1), (rope, 1));
            pickRecipe.tier = 3;
            pickRecipe.idea = "The hard tine of an antler bound to a stick would bite into ice and frozen ground.";
            Bonus(pickRecipe, 0.4f, 15f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            var basketRecipe = Recipe("basket", "Basket", 25f, basket, (rope, 3));
            basketRecipe.idea = "Rope coiled round and round and sewn to itself would hold many things at once.";
            basketRecipe.tier = 2;
            Bonus(basketRecipe, 0.35f, 20f, 48f, (CueType.HoldMaterials, true), (CueType.Combine, true));

            var torchRecipe = Recipe("torch", "Torch", 10f, torch, (stick, 1), (grass, 3), (rope, 1));
            torchRecipe.idea = "Dry grass bound to the end of a stick would carry the fire away from the pit.";
            torchRecipe.prerequisites.Add("campfire");
            torchRecipe.tier = 2;
            Bonus(torchRecipe, 0.35f, 20f, 48f, (CueType.SeeFire, true), (CueType.HoldMaterials, true), (CueType.Combine, true));

            var emberRecipe = Recipe("ember_carrier", "Ember carrier", 15f, emberCarrier, (birchBark, 2), (tinderFungus, 1));
            emberRecipe.idea = "Birch bark rolled tight with smouldering fungus inside would keep a live ember for the next fire.";
            emberRecipe.prerequisites.Add("campfire");
            emberRecipe.tier = 2;
            Bonus(emberRecipe, 0.35f, 20f, 48f, (CueType.SeeFire, true), (CueType.HoldMaterials, true), (CueType.Combine, true));

            // An understanding, not a craft: unlocks the Cover button in the bag (PlayerVitals.HideCoverTechnologyId).
            var coverRecipe = Recipe(PlayerVitals.HideCoverTechnologyId, "Hide covering", 0f, null, (hide, 1));
            coverRecipe.tier = 2;
            coverRecipe.idea = "A hide can be wrapped around the body to slow the loss and gain of warmth.";
            Basic(coverRecipe, 30f, 24f, (CueType.HoldMaterials, true));

            b.db = BuildUtil.LoadOrCreate<ItemDatabase>(DataDir + "/ItemDatabase.asset");
            b.db.items = b.items.Values.ToList();
            b.db.recipes = b.recipes.Values.ToList();
            var progress = b.progress = BuildUtil.LoadOrCreate<ProgressSettings>(s + "/ProgressSettings.asset");
            progress.stick = stick; progress.stone = stone; progress.sharpStone = sharp;
            progress.pyrite = pyrite; progress.tinder = grass;
            EditorUtility.SetDirty(progress);
            b.db.Progress = progress;
            b.db.Fishing = BuildUtil.LoadOrCreate<FishingSettings>(s + "/FishingSettings.asset");
            EditorUtility.SetDirty(b.db.Fishing);
            EditorUtility.SetDirty(b.db);

            // --- Animals
            var h = b.hare = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Hare.asset");
            h.id = "hare"; h.displayName = "Hare"; h.health = 8f; h.walkSpeed = 1.2f; h.runSpeed = 9.5f; h.turnSpeed = 540f;
            h.sprintSeconds = 5f; h.recoverySeconds = 20f; h.recoveredFraction = 0.5f; h.tiredRunSpeed = 4f;
            h.sightRange = 22f; h.sightAngle = 300f; h.nightSightMultiplier = 0.5f; h.fogSightFactor = 1f; h.hearing = 1.3f; h.smellRange = 12f; h.suspicionSeconds = 0.4f;
            h.wanderRadius = 12f; h.fleeDistance = 40f; h.fleeHealthFraction = 1f; h.predator = false; h.fearsFire = true;
            h.foodIds = new[] { "wild_apple", "wild_pear", "wild_cherries", "rowan_berries" };
            h.drops = new[] { new ItemAmount { item = raw, count = 1 }, new ItemAmount { item = hide, count = 1 }, new ItemAmount { item = bone, count = 1 }, new ItemAmount { item = b.items["sinew"], count = 1 } };
            h.butcherSeconds = 3f; h.attackDamage = 9f;
            EditorUtility.SetDirty(h);

            var w = b.wolf = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_Wolf.asset");
            w.id = "wolf"; w.displayName = "Wolf"; w.health = 60f; // 3 plain spear hits (22 each)
            w.bleedSecondsPerDamage = 2f;
            w.walkSpeed = 1.5f; w.runSpeed = 8.5f; w.turnSpeed = 300f;
            w.preyIds = new[] { "hare", "reindeer" };
            w.sightRange = 30f; w.sightAngle = 200f; w.nightSightMultiplier = 0.9f; w.fogSightFactor = 0.3f; w.hearing = 1.2f; w.smellRange = 30f; w.suspicionSeconds = 0.8f;
            w.wanderRadius = 25f; w.fleeDistance = 60f; w.fleeHealthFraction = 0.4f; w.predator = true;
            w.attackDamage = 7f; w.attackRange = 1.7f; w.attackCooldown = 1.6f; w.circleRadius = 9f; w.fearsFire = true;
            w.drops = new[] { new ItemAmount { item = raw, count = 4 }, new ItemAmount { item = hide, count = 1 }, new ItemAmount { item = bone, count = 2 }, new ItemAmount { item = b.items["sinew"], count = 2 }, new ItemAmount { item = b.items["fat"], count = 1 } };
            w.butcherSeconds = 6f;
            EditorUtility.SetDirty(w);

            var pu = b.pup = BuildUtil.LoadOrCreate<AnimalDefinition>(DataDir + "/Animals/Animal_WolfPup.asset");
            pu.id = "wolf_pup"; pu.displayName = "Wolf pup"; pu.health = 60f; pu.hurtSound = "squeak";
            pu.walkSpeed = 1.5f; pu.runSpeed = 8.5f; pu.turnSpeed = 360f; pu.fearsFire = false;
            pu.attackDamage = 7f; pu.attackRange = 1.7f; pu.attackCooldown = 1.6f;
            pu.foodIds = new[] { "raw_meat", "cooked_meat" };
            pu.sprintSeconds = 12f; pu.recoverySeconds = 20f; pu.tiredRunSpeed = 4.5f;
            pu.preyIds = new[] { "hare" }; pu.huntRange = 40f; pu.huntChaseSeconds = 30f; pu.huntRestHours = 8f;
            EditorUtility.SetDirty(pu);

            // --- Quality profiles (Low must hold 30 FPS at 1080p on an integrated GPU)
            QualityProfile Q(int i, float scale, float shadows, bool post, int aa, int lights, float view, float grass, float grassDist,
                float trees, float billboard, float pixelErr, float basemap, bool vegShadows, float lod, float particles)
            {
                var q = BuildUtil.LoadOrCreate<QualityProfile>($"{DataDir}/Quality/Quality_{i}_{ProjectSetup.Levels[i]}.asset");
                q.levelName = ProjectSetup.Levels[i]; q.renderScale = scale; q.shadowDistance = shadows; q.postProcessing = post; q.antiAliasing = aa;
                q.additionalLights = lights; q.viewDistance = view; q.grassDensity = grass; q.grassDistance = grassDist; q.treeDistance = trees;
                q.treeBillboardStart = billboard; q.terrainPixelError = pixelErr; q.terrainBasemapDistance = basemap; q.vegetationShadows = vegShadows;
                q.lodBias = lod; q.particleAmount = particles;
                q.starMagnitudeLimit = i == 0 ? 5.5f : 6.5f; q.starTwinkle = i > 0; q.waterDetail = i > 0;
                EditorUtility.SetDirty(q);
                return q;
            }
            b.quality = new[]
            {
                Q(0, 0.8f, 25f, false, 0, 2, 250f, 0.25f, 35f, 250f, 50f, 12f, 80f, false, 0.7f, 0.4f),
                Q(1, 1.0f, 50f, true, 0, 4, 350f, 0.5f, 60f, 350f, 80f, 8f, 150f, true, 1.0f, 0.7f),
                Q(2, 1.0f, 80f, true, 2, 6, 450f, 0.8f, 90f, 450f, 120f, 5f, 250f, true, 1.5f, 1f),
                Q(3, 1.0f, 120f, true, 4, 8, 600f, 1f, 120f, 600f, 180f, 3f, 400f, true, 2f, 1f),
            };
        }

        // =====================================================================
        // Textures and materials
        // =====================================================================

        private static void BuildTextures(Build b)
        {
            b.tex["grass"] = ProcTextures.GroundGrass();
            b.tex["dirt"] = ProcTextures.GroundDirt();
            b.tex["groundrock"] = ProcTextures.GroundRock();
            b.tex["gravel"] = ProcTextures.GroundGravel();
            b.tex["rock"] = ProcTextures.Rock();
            b.tex["barkSpruce"] = ProcTextures.BarkSpruce();
            b.tex["barkBirch"] = ProcTextures.BarkBirch();
            b.tex["needles"] = ProcTextures.Needles();
            b.tex["leaves"] = ProcTextures.BirchLeaves();
            b.tex["wood"] = ProcTextures.Wood();
            b.tex["furWolf"] = ProcTextures.Fur("T_Fur_Wolf", new Color(0.22f, 0.21f, 0.2f), new Color(0.62f, 0.6f, 0.56f), 151);
            b.tex["furHare"] = ProcTextures.Fur("T_Fur_Hare", new Color(0.3f, 0.25f, 0.2f), new Color(0.6f, 0.55f, 0.47f), 161);
            b.tex["hide"] = ProcTextures.Fur("T_Hide", new Color(0.28f, 0.2f, 0.13f), new Color(0.5f, 0.4f, 0.28f), 171);
            b.tex["skin"] = ProcTextures.Skin();
            b.tex["grassBlades"] = GrassClumpTexture() ?? ProcTextures.GrassBlades();
            b.tex["particle"] = ProcTextures.SoftParticle();
            b.tex["scratch"] = ProcTextures.Scratch();
        }

        /// <summary>Textures created inside StartAssetEditing are only loadable after the refresh.</summary>
        private static void ReloadTextures(Build b)
        {
            foreach (var k in b.tex.Keys.ToList())
            {
                var t = b.tex[k];
                string path = t != null ? AssetDatabase.GetAssetPath(t) : null;
                if (t == null || string.IsNullOrEmpty(path))
                {
                    string name = k switch
                    {
                        "grass" => "T_Ground_Grass", "dirt" => "T_Ground_Dirt", "groundrock" => "T_Ground_Rock", "gravel" => "T_Ground_Gravel",
                        "rock" => "T_Rock", "barkSpruce" => "T_Bark_Spruce", "barkBirch" => "T_Bark_Birch", "needles" => "T_Needles",
                        "leaves" => "T_Leaves_Birch", "wood" => "T_Wood", "furWolf" => "T_Fur_Wolf", "furHare" => "T_Fur_Hare",
                        "hide" => "T_Hide", "skin" => "T_Skin", "scratch" => "T_Scratch", "grassBlades" => "T_GrassBlades", _ => "T_ParticleSoft"
                    };
                    b.tex[k] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProcTextures.Folder}/{name}.png");
                }
            }
        }

        private static void BuildMaterials(Build b)
        {
            Material L(string name, Color c, string tex = null, float smooth = 0.12f, Color? emission = null, float tile = 1f)
            {
                var m = BuildUtil.LitMaterial($"{MatDir}/M_{name}.mat", c, tex != null ? b.tex[tex] : null, smooth, emission,
                    tile != 1f ? new Vector2(tile, tile) : (Vector2?)null);
                b.mats[name] = m;
                return m;
            }
            L("Bark_Spruce", Color.white, "barkSpruce", 0.05f);
            L("Needles", Color.white, "needles", 0.08f);
            L("Bark_Birch", Color.white, "barkBirch", 0.1f);
            L("Leaves_Birch", Color.white, "leaves", 0.1f);
            L("Rock", Color.white, "rock", 0.18f);
            L("Bush", new Color(0.75f, 0.8f, 0.7f), "needles", 0.1f);
            L("Berries", new Color(0.45f, 0.04f, 0.07f), null, 0.6f);
            L("Wood", Color.white, "wood", 0.1f);
            L("Hide", Color.white, "hide", 0.05f);
            L("Meat_Raw", new Color(0.62f, 0.12f, 0.12f), null, 0.55f);
            L("Meat_Cooked", new Color(0.36f, 0.19f, 0.09f), null, 0.3f);
            L("Ash", new Color(0.12f, 0.11f, 0.1f), null, 0.02f);
            L("Embers", new Color(0.15f, 0.05f, 0.02f), null, 0.1f, new Color(1f, 0.35f, 0.08f) * 2.5f);
            L("Skin", Color.white, "skin", 0.25f);
            L("FurSleeve", Color.white, "hide", 0.03f);
            L("Fur_Wolf", Color.white, "furWolf", 0.05f);
            L("Fur_Hare", Color.white, "furHare", 0.05f);
            L("Eyes", new Color(0.05f, 0.05f, 0.02f), null, 0.9f, new Color(0.9f, 0.8f, 0.3f) * 1.2f);
            L("Ground", Color.white, "dirt", 0.05f, null, 6f);

            b.mats["Water"] = WaterMaterial();
            b.mats["Ghost_Valid"] = BuildUtil.TransparentMaterial(MatDir + "/M_Ghost_Valid.mat", BuildUtil.Unlit, new Color(0.3f, 1f, 0.4f, 0.35f), false);
            b.mats["Ghost_Invalid"] = BuildUtil.TransparentMaterial(MatDir + "/M_Ghost_Invalid.mat", BuildUtil.Unlit, new Color(1f, 0.25f, 0.2f, 0.35f), false);
            b.mats["Flame"] = BuildUtil.TransparentMaterial(MatDir + "/M_Flame.mat", BuildUtil.ParticlesUnlit, Color.white, true, b.tex["particle"]);
            b.mats["FlameSheet"] = BuildUtil.TransparentMaterial(MatDir + "/M_FlameSheet.mat", BuildUtil.ParticlesUnlit, Color.white, true, ProcTextures.FlameSheet());
            b.mats["Smoke"] = BuildUtil.TransparentMaterial(MatDir + "/M_Smoke.mat", BuildUtil.ParticlesUnlit, Color.white, false, b.tex["particle"]);

            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunDisk", 2f);
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 1.1f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.52f, 0.56f));
            sky.SetColor("_GroundColor", new Color(0.33f, 0.32f, 0.3f));
            sky.SetFloat("_Exposure", 1.1f);
            b.sky = b.mats["Sky"] = BuildUtil.SaveAsset(sky, MatDir + "/M_Sky.mat");
        }

        private static Material[] M(Build b, params string[] names) => names.Select(n => b.mats[n]).ToArray();

        private static Mesh SaveMesh(Mesh m) => BuildUtil.SaveAsset(m, $"{MeshDir}/{m.name}.asset");

        // =====================================================================
        // Prefabs
        // =====================================================================

        private static void BuildPrefabs(Build b)
        {
            BuildItemPrefabs(b);
            b.campfire = BuildCampfire(b);
            b.recipes["campfire"].buildPrefab = b.campfire;
            EditorUtility.SetDirty(b.recipes["campfire"]);
            b.treePrefabs = BuildTrees(b);
            b.rockPrefabs = BuildRocks(b);
            b.bushPrefab = BuildBush(b);
            b.hazelnutPrefab = BuildHazelnut(b);
            b.tallGrassPrefab = BuildTallGrass(b);
            b.mudPrefab = BuildMudBank(b);
            b.nettlePrefab = BuildNettle(b);
            b.deadwoodPrefab = BuildDeadwood(b);
            b.harePrefab = BuildHare(b);
            b.birdPrefabs = BuildBirds(b);
            b.wolfPrefab = BuildWolf(b);
            b.pupPrefab = BuildWolf(b, true);
            b.fish = BuildFish(b);
            b.bearPrefab = BuildBear(b);
            b.smilodonPrefab = BuildSmilodon(b);
            b.mammothPrefab = BuildMammoth(b);
            b.legends = BuildLegends(b);
            b.reindeerPrefab = BuildReindeer(b);
            b.recipes["smoking_rack"].buildPrefab = BuildSmokingRack(b);
            EditorUtility.SetDirty(b.recipes["smoking_rack"]);
            b.recipes["cairn"].buildPrefab = BuildCairn();
            EditorUtility.SetDirty(b.recipes["cairn"]);
            b.recipes["fur_bed"].buildPrefab = BuildFurBed();
            EditorUtility.SetDirty(b.recipes["fur_bed"]);
            b.recipes["lean_to"].buildPrefab = BuildLeanTo();
            EditorUtility.SetDirty(b.recipes["lean_to"]);
            b.recipes["stone_seat"].buildPrefab = BuildStoneSeat();
            EditorUtility.SetDirty(b.recipes["stone_seat"]);
            b.fishRipples = BuildRipples(b);
            b.fishSplash = BuildSplash(b);
            b.playerPrefab = BuildPlayer(b);
            BuildProgressPrefabs(b);
        }

        /// <summary>The year on the Christmas figurine: carved-looking text in the sunken panel on the base's front.
        /// The panel is 11.2 x 2.1 cm, 9.5 mm up, on the face at the model's front (local -Z, from Blender -Y).</summary>
        private static void AddYearPlaque(GameObject prefab)
        {
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prefab));
            // which side is the front: the one with the sunken panel (floor 1.5 mm in from the face of a 7.5 cm deep base)
            var part = root.GetComponentInChildren<MeshFilter>();
            int front = 0;
            foreach (var v in part.sharedMesh.vertices)
            {
                var p = part.transform.localRotation * Vector3.Scale(v, part.transform.localScale) + part.transform.localPosition;
                if (Mathf.Abs(p.x) < 0.05f && p.y > 0.004f && p.y < 0.015f && Mathf.Abs(p.z) > 0.0355f && Mathf.Abs(p.z) < 0.0367f)
                    front += p.z < 0f ? -1 : 1;
            }
            if (front == 0) Debug.LogError("Christmas figurine: year panel not found on the model");
            float side = front > 0 ? 1f : -1f;
            var go = new GameObject("Year");
            go.transform.SetParent(root.transform, false);
            // just off the recess floor (z 0.036), the text facing out of it
            go.transform.localPosition = new Vector3(0f, 0.0095f, side * 0.0357f);
            go.transform.localRotation = side > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            Debug.Log($"Christmas figurine: year panel on the {(side > 0f ? "+Z" : "-Z")} side ({front})");
            var text = go.AddComponent<TMPro.TextMeshPro>();
            text.text = "";
            text.fontSize = 0.16f;
            text.alignment = TMPro.TextAlignmentOptions.Center;
            text.fontStyle = TMPro.FontStyles.Bold;
            text.characterSpacing = 8f;
            text.color = new Color(0.5f, 0.1f, 0.05f);          // red ochre like the carved word above
            text.rectTransform.sizeDelta = new Vector2(0.1f, 0.02f);
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            root.AddComponent<World.YearPlaque>().text = text;
            PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(prefab));
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void BuildItemPrefabs(Build b)
        {
            // Meshes and baked textures come from Blender (Blender/tools/le_items.py, Items/SM_Item_*.fbx).
            void Make(string id, string model, string bake, bool longItem, CueType? clue = null, Material mat = null)
            {
                var item = b.items[id];
                var go = new GameObject("PF_Item_" + id);
                var itemMaterials = mat != null ? new[] { mat } : string.IsNullOrEmpty(bake) ? null : new[] { BlenderMaterial(bake) };
                if (id == "hazelnuts") itemMaterials = new[] { HazelnutShellMaterial() };
                var part = BlenderPart($"Items/{model}.fbx", model, "Mesh", go.transform, itemMaterials, false);
                var bounds = LocalBounds(part);
                // Colliders are a little larger than the meshes so small things are easy to aim at.
                var size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
                if (longItem)
                {
                    var c = go.AddComponent<CapsuleCollider>();
                    c.direction = 2; c.center = bounds.center; c.radius = Mathf.Max(size.x, size.y) * 0.5f; c.height = size.z;
                }
                else
                {
                    var c = go.AddComponent<BoxCollider>();
                    c.center = bounds.center; c.size = size;
                }
                var wi = go.AddComponent<WorldItem>();
                wi.item = item; wi.count = 1;
                if (clue.HasValue) AddClue(go, clue.Value, 0.05f);
                item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_{id}.prefab");
                EditorUtility.SetDirty(item);
            }
            Make("stick", "SM_Item_Stick", "Item_Stick", true);
            Make("stone", "SM_Item_Stone", "Item_Stone", false);
            Make("sharp_stone", "SM_Item_SharpStone", "Item_SharpStone", false, CueType.SeeSharpStone);
            Make("pyrite", "SM_Item_Pyrite", "Item_Pyrite", false);
            BlenderMaterial("Item_Pyrite").SetFloat("_Metallic", 0.45f);
            Make("spear", "SM_Item_Spear", "Item_Spear", true);
            Make("berries", "SM_Item_Berries", "Berries_Bilberry", false);
            Make("hazelnuts", "SM_Item_Hazelnut", null, false);
            Make("raw_meat", "SM_Item_Meat", "Meat_Raw", false);
            Make("cooked_meat", "SM_Item_Meat", "Meat_Cooked", false);
            Make("hide", "SM_Item_Hide", "Item_Hide", false);
            // a box, not a capsule: a dropped bundle of grass must not roll down the bank like a log
            Make("grass", "SM_Item_Grass", "TallGrass", false);
            Make("leaves", "SM_Item_Leaves", null, false, mat: ModelMat("Foliage_Birch"));
            Make("rope", "SM_Item_Rope", "Item_Rope", false);
            Make("mud", "SM_Item_Mud", "Item_Mud", false);
            Make("string", "SM_Item_String", "Item_String", false);
            Make("bone", "SM_Item_Bone", "Item_Bone", false);
            Make("bone_hook", "SM_Item_BoneHook", "Item_BoneHook", false);
            Make("fishing_rod", "SM_Item_FishingRod", "Item_FishingRod", true);
            Make("stone_spear", "SM_Item_StoneSpear", "Item_StoneSpear", true);
            Make("basket", "SM_Item_Basket", "Item_Basket", false);
            Make("sinew", "SM_Item_Sinew", "Item_Sinew", false);
            Make("fat", "SM_Item_Fat", "Item_Fat", false);
            BuildKnifePrefab(b.items["stone_knife"]);
            Make("stone_axe", "SM_Item_StoneAxe", "Item_StoneAxe", true);
            Make("log", "SM_Item_Log", "Item_Log", true);
            Make("antler", "SM_Item_Antler", "Item_Antler", true);
            Make("bone_awl", "SM_Item_BoneAwl", "Item_BoneAwl", false);
            Make("bone_needle", "SM_Item_BoneNeedle", "Item_BoneNeedle", false);
            Make("antler_pick", "SM_Item_AntlerPick", "Item_AntlerPick", true);
            b.items["basket"].placedPrefab = BuildPlacedBasket(b);
            Make("charred_stick", "SM_Item_Stick", null, true, mat: Tinted("Item_Stick", "CharredStick", new Color(0.22f, 0.19f, 0.17f)));
            Make("torch", "SM_Item_Torch", "Item_Torch", true);
            AddTorchFlame(b, b.items["torch"].worldPrefab);
            Make("birch_bark", "SM_Item_BirchBark", "Item_BirchBark", false);
            Make("tinder_fungus", "SM_Item_TinderFungus", "Item_TinderFungus", false);
            Make("ember_carrier", "SM_Item_EmberCarrier", "Item_EmberCarrier", false);
            Make(Core.Christmas.FigurineId, "SM_Item_ChristmasFigurine", "Item_ChristmasFigurine", false);
            AddYearPlaque(b.items[Core.Christmas.FigurineId].worldPrefab);
            {
                // 3.5x the carved size so the words read from standing height by the fire (model, year and collider scale together)
                var path = AssetDatabase.GetAssetPath(b.items[Core.Christmas.FigurineId].worldPrefab);
                var root = PrefabUtility.LoadPrefabContents(path);
                root.transform.localScale = Vector3.one * 3.5f;
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AddEmberGlow(b, b.items["ember_carrier"].worldPrefab);
            // no Blender textures for nettle yet: plain colours until they are baked (see PROGRESS.md placeholders)
            Make("nettle_raw", "SM_Item_Nettle_Raw", null, false, mat: PlaceholderMaterial("M_Nettle_Placeholder_Raw", new Color(0.3f, 0.5f, 0.2f)));
            Make("nettle_cooked", "SM_Item_Nettle_Cooked", null, false, mat: PlaceholderMaterial("M_Nettle_Placeholder_Cooked", new Color(0.38f, 0.52f, 0.18f)));
            BuildDryNettleItem(b);
            BuildSplintItem(b);
            // Paler than the baked river cobble, so a stone stands out from the grass.
            BlenderMaterial("Item_Stone").SetColor("_BaseColor", new Color(1.35f, 1.32f, 1.25f));
            BuildFishItemPrefabs(b);
            BuildBearItemPrefab(b);
            BuildSmilodonItemPrefabs(b);
            BuildClothesItemPrefabs(b);
            BuildMammothItemPrefab(b);
            BuildLegendItemPrefabs(b);
            BuildRareItemPrefabs(b);
            BuildBogItemPrefabs(b);
            BuildFruitItemPrefabs(b);
            BuildWolfItemPrefab(b.items["wolf_pup"], b.pupPrefab); // the carried wolf: shown in the hand, and its bag icon is baked from it below
            foreach (var it in b.items.Values) ItemIconBaker.Bake(it);
        }

        /// <summary>Bounds of a child mesh in its parent's space.</summary>
        private static Bounds LocalBounds(GameObject part)
        {
            var mb = part.GetComponent<MeshFilter>().sharedMesh.bounds;
            var m = Matrix4x4.TRS(part.transform.localPosition, part.transform.localRotation, part.transform.localScale);
            var bounds = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                bounds.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return bounds;
        }

        // ---------- Campfire ----------

        private static GameObject BuildCampfire(Build b)
        {
            var root = new GameObject("PF_Campfire");
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.6f; col.height = 0.6f; col.center = new Vector3(0, 0.3f, 0);

            // Stone ring, ash and charred branches from Blender (Blender/tools/le_camp.py). The ember mound is its own
            // mesh: its glow is an emission map whose strength Campfire scales with the fire.
            const string campFbx = "Props/SM_Campfire.fbx";
            var pit = BlenderPart(campFbx, "SM_Campfire", "Pit", root.transform, new[] { BlenderMaterial("Campfire") }, true);
            var emberMat = BlenderMaterial("Campfire_Embers");
            emberMat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_Campfire_Embers_Emission.png"));
            emberMat.EnableKeyword("_EMISSION");
            emberMat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.08f) * 2.5f);
            // Any other flag and URP switches the _EMISSION keyword off again, leaving the embers dark.
            emberMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(emberMat);
            var embers = BlenderPart(campFbx, "SM_Campfire_Embers", "EmberBed", root.transform, new[] { emberMat }, false);

            var lightGo = BuildUtil.Child("FireLight", root.transform, new Vector3(0, 0.7f, 0));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.58f, 0.3f); light.range = 14f; light.intensity = 3.2f;
            light.shadows = LightShadows.None; light.renderMode = LightRenderMode.ForcePixel;

            // Flame tongues: flipbook frames of a torn flame, short-lived so the fire stays about knee high.
            var flames = Particles(root.transform, "Flames", new Vector3(0, 0.06f, 0), b.mats["FlameSheet"], 60, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
                m.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.82f, 1f), new Color(1f, 0.78f, 0.6f, 1f));
                m.gravityModifier = -0.05f;
                var e = ps.emission; e.rateOverTime = 48f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5f; sh.radius = 0.14f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.35f)));
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.72f, 0.5f), 0.6f), new GradientColorKey(new Color(1f, 0.42f, 0.22f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
                var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
                var tsa = ps.textureSheetAnimation; tsa.enabled = true;
                tsa.numTilesX = ProcTextures.FlameTiles; tsa.numTilesY = ProcTextures.FlameTiles;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, ProcTextures.FlameTiles * ProcTextures.FlameTiles - 1);
                tsa.cycleCount = 1;
                var n = ps.noise; n.enabled = true; n.strength = 0.12f; n.frequency = 1.5f; n.quality = ParticleSystemNoiseQuality.Low;
            });
            var sparks = Particles(root.transform, "Sparks", new Vector3(0, 0.25f, 0), b.mats["Flame"], 30, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
                m.startColor = new Color(1f, 0.6f, 0.2f, 1f);
                m.gravityModifier = -0.2f;
                var e = ps.emission; e.rateOverTime = 6f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.1f; sh.rotation = new Vector3(-90f, 0, 0);
                var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(1f, 0.7f, 0.3f), new Color(1f, 0.3f, 0.05f));
                var n = ps.noise; n.enabled = true; n.strength = 0.6f; n.frequency = 0.8f; n.quality = ParticleSystemNoiseQuality.Low;
            });
            var smoke = Particles(root.transform, "Smoke", new Vector3(0, 0.8f, 0), b.mats["Smoke"], 40, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
                m.startColor = new Color(0.3f, 0.3f, 0.3f, 0.28f);
                m.gravityModifier = -0.04f;
                var e = ps.emission; e.rateOverTime = 5f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.6f));
                var c = ps.colorOverLifetime; c.enabled = true; c.color = FadeGradient(new Color(0.4f, 0.4f, 0.4f), new Color(0.6f, 0.6f, 0.62f));
            });

            var audioGo = BuildUtil.Child("Crackle", root.transform, new Vector3(0, 0.3f, 0));
            var src = audioGo.AddComponent<AudioSource>();
            src.loop = true; src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1.5f; src.maxDistance = 25f;
            src.rolloffMode = AudioRolloffMode.Linear; src.volume = 0.5f;

            var heat = root.AddComponent<HeatSource>();
            BuildUtil.Set(heat, "maxHeatC", 45f);
            BuildUtil.Set(heat, "radius", 7f);
            heat.fearRadius = 9f; heat.dryRadius = 3f;

            root.AddComponent<LastEmber.World.GrassClearer>();
            AddClue(root, CueType.SeeFire, 0.3f);
            var fire = root.AddComponent<Campfire>();
            BuildUtil.Set(fire, "stickItem", b.items["stick"]);
            BuildUtil.Set(fire, "rawMeatItem", b.items["raw_meat"]);
            BuildUtil.Set(fire, "fireLight", light);
            BuildUtil.Set(fire, "flames", flames);
            BuildUtil.Set(fire, "embers", sparks);
            BuildUtil.Set(fire, "smoke", smoke);
            BuildUtil.Set(fire, "crackle", src);
            BuildUtil.Set(fire, "emberGlow", embers.GetComponent<Renderer>());
            BuildUtil.Set(fire, "heat", heat);
            BuildUtil.Set(fire, "startFuelMinutes", 180f);
            BuildUtil.Set(fire, "maxFuelMinutes", 480f);
            AddHearthStones(root, pit);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Structures/PF_Campfire.prefab");
        }

        private static ParticleSystem.MinMaxGradient FadeGradient(Color start, Color end)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>Flames over an animal's back while it burns (stopped until a lit torch sets it alight).</summary>
        private static ParticleSystem OnFireFx(Build b, Transform root, float size)
        {
            return Particles(root, "OnFire", new Vector3(0f, size * 1.1f, 0f), b.mats["FlameSheet"], 40, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                m.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size * 0.7f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.82f, 1f), new Color(1f, 0.7f, 0.5f, 1f));
                m.gravityModifier = -0.05f;
                var e = ps.emission; e.rateOverTime = 40f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(size * 0.5f, 0.05f, size * 1.4f);
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.42f, 0.22f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
                var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
                var tsa = ps.textureSheetAnimation; tsa.enabled = true;
                tsa.numTilesX = ProcTextures.FlameTiles; tsa.numTilesY = ProcTextures.FlameTiles;
                tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, ProcTextures.FlameTiles * ProcTextures.FlameTiles - 1);
            });
        }

        private static ParticleSystem Particles(Transform parent, string name, Vector3 pos, Material mat, int max, System.Action<ParticleSystem> cfg)
        {
            var go = BuildUtil.Child(name, parent, pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            cfg(ps);
            return ps;
        }

        // ---------- Trees, rocks, bushes ----------

        private static GameObject LodPrefab(string name, string path, System.Func<int, Mesh> mesh, Material[] mats, float[] heights,
            bool shadowsOnLastLod, System.Action<GameObject> collider)
        {
            var root = new GameObject(name);
            var lods = new Renderer[heights.Length][];
            for (int l = 0; l < heights.Length; l++)
            {
                var go = BuildUtil.MeshObject($"{name}_LOD{l}", root.transform, SaveMesh(mesh(l)), mats, Vector3.zero, null,
                    l < heights.Length - 1 || shadowsOnLastLod);
                lods[l] = new[] { go.GetComponent<Renderer>() };
            }
            BuildUtil.AddLods(root, lods, heights);
            collider?.Invoke(root);
            return BuildUtil.SavePrefab(root, path);
        }

        /// <summary>
        /// Blender trees (Blender/tools/le_plants.py). Order matters: world spawn props index this list.
        /// Materials follow the FBX material slots; trunk = collider radius in metres, the bark's mean radius at eye height
        /// (AgentScripts/TrunkCheck.cs), so carvings and scratches sit on the bark, not inside it.
        /// </summary>
        private static readonly (string key, string[] mats, float trunk)[] TreeModels =
        {
            ("Spruce_A", new[] { "Bark_Spruce", "Foliage_Spruce" }, 0.26f),
            ("Pine_A", new[] { "Bark_PineLower", "Bark_PineUpper", "Foliage_Pine" }, 0.36f),
            ("Birch_A", new[] { "Bark_BirchBase", "Bark_Birch", "Foliage_Birch" }, 0.17f),
            ("Spruce_B", new[] { "Bark_Spruce", "Foliage_Spruce" }, 0.19f),
            ("Pine_B", new[] { "Bark_PineLower", "Bark_PineUpper", "Foliage_Pine" }, 0.24f),
            ("Birch_B", new[] { "Bark_BirchBase", "Bark_Birch", "Foliage_Birch" }, 0.125f),
        };

        private static GameObject[] BuildTrees(Build b)
        {
            var list = new List<GameObject>();
            // LOD0 near, LOD1/2 fewer branches and cards, LOD3 = two crossed billboards.
            float[] h = { 0.3f, 0.12f, 0.05f, 0.006f };
            var cache = new Dictionary<string, Material>();
            Material Mat(string n) => cache.TryGetValue(n, out var m) ? m : cache[n] = BlenderMaterial(n, 1f, n.StartsWith("Foliage_"));
            foreach (var (key, matNames, trunk) in TreeModels)
            {
                var mats = matNames.Select(Mat).ToArray();
                var bbTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelTexDir}/T_Tree_{key}_Billboard_BaseColor.png");
                var bb = new[] { BuildUtil.BakedMaterial($"{ModelMatDir}/M_Tree_{key}_Billboard.mat", bbTex, null, 1f, true, 0.05f) };
                list.Add(BlenderLodPrefab($"Trees/SM_Tree_{key}.fbx", $"{PrefabDir}/World/PF_Tree_{key}.prefab", l => l < 3 ? mats : bb, h, false,
                    (g, bounds) =>
                    {
                        var c = g.AddComponent<CapsuleCollider>();
                        c.radius = trunk;
                        c.height = Mathf.Min(8f, bounds.size.y * 0.5f);
                        c.center = new Vector3(0f, c.height * 0.5f, 0f);
                        AddBarkProfile(g, matNames);
                    }));
            }
            return list.ToArray();
        }

        /// <summary>Blender rocks (Blender/tools/le_rocks.py): six shapes, each with its own baked material.</summary>
        private static readonly string[] RockModels = { "Large_A", "Slab_A", "Tall_A", "Angular_A", "Medium_A", "Small_A" };
        private const string PickableRockModel = "Small_A";

        private static GameObject[] BuildRocks(Build b)
        {
            var list = new List<GameObject>();
            float[] h = { 0.25f, 0.08f, 0.01f };
            foreach (var n in RockModels)
            {
                var mat = BlenderMaterial("Rock_" + n);
                list.Add(BlenderLodPrefab($"Rocks/SM_Rock_{n}.fbx", $"{PrefabDir}/World/PF_Rock_{n}.prefab", new[] { mat }, h, true, (g, bounds) =>
                {
                    // A box a bit inside the rock's outline: the player never bumps into thin air.
                    var c = g.AddComponent<BoxCollider>();
                    c.center = bounds.center;
                    c.size = Vector3.Scale(bounds.size, new Vector3(0.85f, 1f, 0.85f));
                    g.AddComponent<SurfaceTag>().stone = true;
                    if (n != PickableRockModel) return;
                    var wi = g.AddComponent<WorldItem>();
                    wi.item = b.items["stone"]; wi.count = 1;
                }));
            }
            return list.ToArray();
        }

        /// <summary>Bilberry bush from Blender (Blender/tools/le_props.py); the berries are their own mesh so picking hides them.</summary>
        private static GameObject BuildBush(Build b)
        {
            const string fbx = "Plants/SM_Bush_Bilberry.fbx";
            var root = new GameObject("PF_BerryBush");
            var mats = new[] { BlenderMaterial("Bark_Bilberry"), BlenderMaterial("Foliage_Bilberry", 1f, true) };
            var lods = new Renderer[2][];
            for (int l = 0; l < 2; l++)
                lods[l] = new[] { BlenderPart(fbx, $"_LOD{l}", $"SM_Bush_Bilberry_LOD{l}", root.transform, mats, l == 0).GetComponent<Renderer>() };
            var berries = BlenderPart(fbx, "_Berries", "Berries", root.transform, new[] { BlenderMaterial("Berries_Bilberry") }, false);
            lods[0] = new[] { lods[0][0], berries.GetComponent<Renderer>() };
            BuildUtil.AddLods(root, lods, new[] { 0.08f, 0.01f });
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 0.35f, 0); col.size = new Vector3(1.3f, 0.75f, 1.3f);
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Berry bush"; hv.gives = b.items["berries"]; hv.minAmount = 2; hv.maxAmount = 4;
            hv.harvestsBeforeEmpty = 2; hv.regrowDays = 2f; hv.onlySummerAutumn = false; hv.fruitVisual = berries; hv.holdSeconds = 0.8f;
            SetUpBerryBushLeaves(hv, b.items["leaves"]);
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_BerryBush.prefab");
        }

        /// <summary>Hazel shrub from the supplied botanical model, with independent LOD meshes and harvest regrowth.</summary>
        private static GameObject BuildHazelnut(Build b)
        {
            const string fbx = "Plants/Hazelnut/SM_Hazelnut";
            var root = new GameObject("PF_Hazelnut");
            var fruiting = BuildUtil.Child("Fruiting", root.transform, Vector3.zero);
            var bare = BuildUtil.Child("WithoutNuts", root.transform, Vector3.zero);
            var fruitLods = new Renderer[3][];
            var bareLods = new Renderer[3][];
            float[] thresholds = { 0.18f, 0.06f, 0.012f };
            for (int l = 0; l < 3; l++)
            {
                var material = new[] { HazelnutVertexColorMaterial() };
                var fruit = BlenderPart(fbx + $"_WithNuts_LOD{l}.fbx", $"_WithNuts_LOD{l}", $"Hazel_Fruiting_LOD{l}", fruiting.transform, material, l == 0).GetComponent<Renderer>();
                var noNuts = BlenderPart(fbx + $"_WithoutNuts_LOD{l}.fbx", $"_WithoutNuts_LOD{l}", $"Hazel_WithoutNuts_LOD{l}", bare.transform, material, l == 0).GetComponent<Renderer>();
                AssignHazelnutSubmeshMaterials(fruit);
                AssignHazelnutSubmeshMaterials(noNuts);
                fruitLods[l] = new[] { fruit };
                bareLods[l] = new[] { noNuts };
            }
            BuildUtil.AddLods(fruiting, fruitLods, thresholds);
            BuildUtil.AddLods(bare, bareLods, thresholds);
            bare.SetActive(false);
            var col = root.AddComponent<CapsuleCollider>();
            col.isTrigger = true; col.center = new Vector3(0f, 1.2f, 0f); col.radius = 0.9f; col.height = 2.5f;
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Hazelnut shrub"; hv.gives = b.items["hazelnuts"]; hv.minAmount = 2; hv.maxAmount = 5;
            hv.harvestsBeforeEmpty = 2; hv.regrowDays = 2f; hv.onlySummerAutumn = true; hv.fruitVisual = fruiting; hv.emptyVisual = bare; hv.holdSeconds = 0.9f;
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Hazelnut.prefab");
        }

        private static void AssignHazelnutSubmeshMaterials(Renderer renderer)
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            renderer.sharedMaterials = Enumerable.Repeat(renderer.sharedMaterial, mesh.subMeshCount).ToArray();
        }

        /// <summary>Tall grass from Blender (le_fiber.py). Gathering cuts the long blades and leaves the stubble.</summary>
        private static GameObject BuildTallGrass(Build b)
        {
            const string fbx = "Plants/SM_TallGrass.fbx";
            var root = new GameObject("PF_TallGrass");
            var mats = new[] { BlenderMaterial("TallGrass") };
            var blades = BuildUtil.Child("Blades", root.transform, Vector3.zero);
            var stubble = BlenderPart(fbx, "_Stubble", "Stubble", root.transform, mats, false).GetComponent<Renderer>();
            var lods = new Renderer[3][];
            for (int l = 0; l < 3; l++)
            {
                var r = BlenderPart(fbx, $"_LOD{l}", $"SM_TallGrass_LOD{l}", blades.transform, mats, l == 0).GetComponent<Renderer>();
                lods[l] = l < 2 ? new[] { r, stubble } : new[] { r }; // far away the stumps are not worth drawing
            }
            BuildUtil.AddLods(root, lods, new[] { 0.14f, 0.05f, 0.012f });
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 0.4f, 0); col.size = new Vector3(0.8f, 0.8f, 0.8f);
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Tall grass"; hv.gives = b.items["grass"]; hv.minAmount = 2; hv.maxAmount = 3;
            hv.harvestsBeforeEmpty = 1; hv.regrowDays = 3f; hv.onlySummerAutumn = false; hv.fruitVisual = blades; hv.holdSeconds = 1f;
            hv.trodden = true; // walking through flattens it for a while (#97)
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_TallGrass.prefab");
        }

        /// <summary>Nettle patch: green leaves (SM_Nettle.fbx, grown by NettlePatch) and dry stems (SM_Nettle_DryStems).</summary>
        private static GameObject BuildNettle(Build b)
        {
            const string fbx = "Plants/SM_Nettle.fbx";
            var root = new GameObject("PF_Nettle");
            var greenMat = PlaceholderMaterial("M_Nettle_Placeholder_Green", new Color(0.25f, 0.45f, 0.15f));
            var green = BuildUtil.Child("Green", root.transform, Vector3.zero);
            var lods = new Renderer[2][];
            for (int l = 0; l < 2; l++)
            {
                var part = BlenderPart(fbx, $"_LOD{l}", $"SM_Nettle_LOD{l}", green.transform, new[] { greenMat }, l == 0);
                part.transform.localRotation = Quaternion.Euler(180f, 0f, 0f); // the mesh data grows down -Y (the FBX node turned it -90° X, so it lay flat): flip it upright
                lods[l] = new[] { part.GetComponent<Renderer>() };
            }
            BuildUtil.AddLods(root, lods, new[] { 0.1f, 0.015f });
            var dry = BuildUtil.Child("Dry", root.transform, Vector3.zero);
            BuildUtil.MeshObject("DryStems", dry.transform, DryNettleMesh(), new[] { DryNettleMaterial() }, Vector3.zero, null, false);
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 0.4f, 0); col.size = new Vector3(1f, 0.8f, 1f);
            var np = root.AddComponent<LastEmber.World.NettlePatch>();
            np.greenItem = b.items["nettle_raw"]; np.dryItem = b.items["dry_nettle"]; np.greenRoot = green; np.dryRoot = dry;
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Nettle.prefab");
        }

        /// <summary>Dry nettle stems on the ground: a pickup like the sticks, with the stem mesh.</summary>
        private static void BuildDryNettleItem(Build b)
        {
            var item = b.items["dry_nettle"];
            var go = new GameObject("PF_Item_dry_nettle");
            BuildUtil.MeshObject("Mesh", go.transform, DryNettleMesh(), new[] { DryNettleMaterial() }, Vector3.zero, null, false);
            var bounds = DryNettleMesh().bounds;
            var c = go.AddComponent<BoxCollider>();
            c.center = bounds.center; c.size = Vector3.Max(bounds.size + Vector3.one * 0.03f, Vector3.one * 0.08f);
            var wi = go.AddComponent<WorldItem>();
            wi.item = item; wi.count = 1;
            item.worldPrefab = BuildUtil.SavePrefab(go, $"{PrefabDir}/Items/PF_Item_dry_nettle.prefab");
            EditorUtility.SetDirty(item);
        }

        private static Mesh DryNettleMesh() => AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Art/Meshes/SM_Nettle_DryStems.asset");

        private static Material DryNettleMaterial() => AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Nettle_Dead.mat");

        /// <summary>A plain colour material, used until Blender bakes the textures for a model.</summary>
        private static Material PlaceholderMaterial(string name, Color color) => BuildUtil.LitMaterial($"{ModelMatDir}/{name}.mat", color, null, 0.2f);

        /// <summary>Mud on a river bank (le_mud.py). Digging takes the heap away and leaves the churned patch.</summary>
        private static GameObject BuildMudBank(Build b)
        {
            const string fbx = "Props/SM_MudBank.fbx";
            var root = new GameObject("PF_MudBank");
            var mats = new[] { BlenderMaterial("Mud") };
            var heap = BuildUtil.Child("Heap", root.transform, Vector3.zero);
            var patch = BlenderPart(fbx, "_Base", "Patch", root.transform, mats, false).GetComponent<Renderer>();
            var lods = new Renderer[2][];
            for (int l = 0; l < 2; l++)
            {
                var r = BlenderPart(fbx, $"_LOD{l}", $"SM_MudBank_LOD{l}", heap.transform, mats, l == 0).GetComponent<Renderer>();
                lods[l] = new[] { r, patch };
            }
            BuildUtil.AddLods(root, lods, new[] { 0.08f, 0.012f });
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 0.12f, 0); col.size = new Vector3(0.95f, 0.26f, 0.95f);
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Mud"; hv.gives = b.items["mud"]; hv.minAmount = 1; hv.maxAmount = 2;
            hv.harvestsBeforeEmpty = 3; hv.regrowDays = 1f; hv.onlySummerAutumn = false; hv.fruitVisual = heap; hv.holdSeconds = 1.2f;
            // no meadow grass poking through the wet mud
            BuildUtil.Set(root.AddComponent<LastEmber.World.GrassClearer>(), "radius", 0.65f);
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_MudBank.prefab");
        }

        /// <summary>A pile of dead branches under the trees: a renewable source of sticks.</summary>
        private static GameObject BuildDeadwood(Build b)
        {
            const string fbx = "Props/SM_Deadwood.fbx";
            var root = new GameObject("PF_Deadwood");
            var visual = BuildUtil.Child("Visual", root.transform, Vector3.zero);
            var mats = new[] { BlenderMaterial("Bark_Deadwood") };
            var lods = new Renderer[2][];
            for (int l = 0; l < 2; l++)
                lods[l] = new[] { BlenderPart(fbx, $"_LOD{l}", $"SM_Deadwood_LOD{l}", visual.transform, mats, l == 0).GetComponent<Renderer>() };
            BuildUtil.AddLods(root, lods, new[] { 0.04f, 0.008f });
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = true; col.center = new Vector3(0, 0.15f, 0); col.size = new Vector3(1.3f, 0.35f, 1.3f);
            var hv = root.AddComponent<Harvestable>();
            hv.displayName = "Dead branches"; hv.gives = b.items["stick"]; hv.minAmount = 2; hv.maxAmount = 3;
            hv.harvestsBeforeEmpty = 2; hv.regrowDays = 1f; hv.holdSeconds = 1.2f;
            hv.fruitVisual = visual;
            return BuildUtil.SavePrefab(root, PrefabDir + "/World/PF_Deadwood.prefab");
        }

        // ---------- Animals ----------

        private static GameObject Part(string name, Transform parent, Vector3 pos, MeshBuilder mb, Material mat, bool shadows = true)
            => BuildUtil.MeshObject(name, parent, SaveMesh(mb.Build(name)), new[] { mat }, pos, null, shadows);

        private static void VitalSpot(Transform parent, Vector3 pos, float radius)
        {
            var go = BuildUtil.Child("VitalSpot", parent, pos);
            go.tag = "VitalSpot";
            go.AddComponent<SphereCollider>().radius = radius;
        }

        private static void AnimalRoot(GameObject root, float agentRadius, float agentHeight, float accel, float angular, float stopping)
        {
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = agentRadius; agent.height = agentHeight; agent.baseOffset = 0f;
            agent.acceleration = accel; agent.angularSpeed = angular; agent.stoppingDistance = stopping;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.autoBraking = true;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
        }

        private static GameObject BuildHare(Build b)
        {
            var fur = b.mats["Fur_Hare"];
            var root = new GameObject("PF_Hare");
            AnimalRoot(root, 0.2f, 0.45f, 40f, 720f, 0.3f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.13f; col.height = 0.48f; col.center = new Vector3(0, 0.22f, -0.02f);

            // Blender model and clips (le_creatures.py + le_anim.py, #35).
            var bone = AnimalRig(root, "Hare", new[] { BlenderMaterial("Hare") }, 0.9f, 2.2f, 0.1f);
            VitalSpot(bone("SK_Hare_Head"), new Vector3(0, 0, 0.03f), 0.07f);

            var brain = root.AddComponent<HareBrain>();
            BuildUtil.Set(brain, "definition", b.hare);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 0.25f));
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/PF_Hare.prefab");
        }

        // pup: the same model, smaller and without the night eyes
        private static GameObject BuildWolf(Build b, bool pup = false)
        {
            var fur = b.mats["Fur_Wolf"];
            var root = new GameObject(pup ? "PF_WolfPup" : "PF_Wolf");
            AnimalRoot(root, 0.4f, 0.9f, 20f, 360f, 1.2f);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.27f; col.height = 1.1f; col.center = new Vector3(0, 0.62f, -0.06f);

            // Blender model and clips (le_creatures.py + le_anim.py, #35).
            var bone = AnimalRig(root, "Wolf", new[] { BlenderMaterial("Wolf") }, 1.4f, 3.2f, 0.25f);
            var head = bone("SK_Wolf_Head");
            VitalSpot(head, new Vector3(0, 0, 0.05f), 0.13f);

            // Eyes that catch the firelight at night (WolfBrain lights them), set into the sockets of the model.
            var eyes = new List<Renderer>();
            foreach (float x in pup ? new float[0] : new[] { -0.042f, 0.042f })
            {
                var em = new MeshBuilder(1);
                em.Blob(0, Vector3.zero, Vector3.one * 0.012f, 1, 0f, 0f, 0);
                var e = Part(x < 0 ? "Eye_L" : "Eye_R", head, new Vector3(x, 0.032f, 0.122f), em, b.mats["Eyes"], false);
                eyes.Add(e.GetComponent<Renderer>());
            }


            if (!pup) AddClue(root, CueType.SeeHunter, 0.6f);
            var brain = pup ? (AnimalBrain)root.AddComponent<CompanionBrain>() : root.AddComponent<WolfBrain>();
            if (!pup) BuildUtil.Set(brain, "bloodPrefab", BloodPrefab());
            BuildUtil.Set(brain, "definition", pup ? b.pup : b.wolf);
            BuildUtil.Set(brain, "onFire", OnFireFx(b, root.transform, 0.55f));
            if (!pup) BuildUtil.Set(brain, "eyes", eyes.Cast<Object>().ToArray());
            else { BuildUtil.Set(brain, "meat", b.items["raw_meat"]); BuildUtil.Set(brain, "sleepDistance", 100000f); root.transform.localScale = Vector3.one * CompanionBrain.PupScale; }
            BuildUtil.SetLayerRecursive(root, LayerAnimal);
            return BuildUtil.SavePrefab(root, PrefabDir + "/Animals/" + root.name + ".prefab");
        }

        // ---------- Player ----------

        private static GameObject BuildPlayer(Build b)
        {
            var root = new GameObject("PF_Player");
            root.tag = "Player";
            var cc = root.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.75f; cc.center = new Vector3(0, 0.875f, 0); cc.stepOffset = 0.4f; cc.slopeLimit = 48f; cc.skinWidth = 0.04f;
            root.AddComponent<PlayerContext>();

            var camRoot = BuildUtil.Child("CameraRoot", root.transform, new Vector3(0, 1.63f, 0));
            var bob = BuildUtil.Child("Bob", camRoot.transform, Vector3.zero);
            var camGo = BuildUtil.Child("Camera", bob.transform, Vector3.zero);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 350f; cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (camData == null) camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;

            // First-person arms from Blender (Blender/tools/le_arms.py): hand, hide sleeve, fur cuff; one baked 2K set.
            var handsGo = BuildUtil.Child("Hands", camGo.transform, Vector3.zero);
            var armMats = new[] { BlenderMaterial("FP_Arms") };
            const string armFbx = "FP/SM_FP_Arms.fbx";
            var right = BuildUtil.Child("RightArm", handsGo.transform, new Vector3(0.18f, -0.175f, 0.35f), Quaternion.Euler(-4f, -10f, -28f));
            var rightMesh = BlenderPart(armFbx, "SM_FP_Arm_R", "Mesh", right.transform, armMats, false);
            // same arm, posed in Blender round a torch stick (wrist cocked, fingers closed)
            var torchMesh = BlenderPart("FP/SM_FP_Arm_R_Torch.fbx", "SM_FP_Arm_R_Torch", "TorchGripMesh", right.transform, armMats, false);
            torchMesh.SetActive(false);
            // the hollow inside the curled fingers (le_arms.py: palm centre at 0, fingers curl down toward -Y)
            var anchor = BuildUtil.Child("HandAnchor", right.transform, new Vector3(0f, -0.034f, 0.084f));
            var left = BuildUtil.Child("LeftArm", handsGo.transform, new Vector3(-0.2f, -0.205f, 0.32f), Quaternion.Euler(0f, 12f, 24f));
            BlenderPart(armFbx, "SM_FP_Arm_L", "Mesh", left.transform, armMats, false);
            var hands = handsGo.AddComponent<FirstPersonHands>();
            BuildUtil.Set(hands, "rightArm", right.transform);
            BuildUtil.Set(hands, "rightHandMesh", rightMesh); BuildUtil.Set(hands, "rightTorchHandMesh", torchMesh);
            BuildUtil.Set(hands, "leftArm", left.transform);
            var leftAnchor = BuildUtil.Child("LeftHandAnchor", left.transform, LeftHandAnchorPos);
            WireCraftVisual(handsGo, anchor.transform, leftAnchor.transform);
            BuildUtil.SetLayerRecursive(handsGo, LayerFP);

            var oneShot = BuildUtil.Child("Audio_OneShot", root.transform, new Vector3(0, 1.5f, 0)).AddComponent<AudioSource>();
            oneShot.playOnAwake = false; oneShot.spatialBlend = 0f;
            var breath = BuildUtil.Child("Audio_Breath", root.transform, new Vector3(0, 1.6f, 0)).AddComponent<AudioSource>();
            breath.playOnAwake = false; breath.spatialBlend = 0f;

            int notMe = ~((1 << LayerPlayer) | (1 << LayerFP) | (1 << LayerIgnoreRaycast));
            var motor = root.AddComponent<PlayerMotor>();
            BuildUtil.Set(motor, "settings", b.player); BuildUtil.Set(motor, "cameraRoot", camRoot.transform);
            var look = root.AddComponent<PlayerLook>();
            BuildUtil.Set(look, "settings", b.player); BuildUtil.Set(look, "pitchRoot", camRoot.transform); BuildUtil.Set(look, "bobRoot", bob.transform);
            var vitals = root.AddComponent<PlayerVitals>();
            BuildUtil.Set(vitals, "settings", b.survival); BuildUtil.Set(vitals, "temperature", b.temperature);
            var inv = root.AddComponent<PlayerInventory>();
            BuildUtil.Set(inv, "settings", b.player); BuildUtil.Set(inv, "database", b.db);
            var interactor = root.AddComponent<PlayerInteractor>();
            BuildUtil.Set(interactor, "settings", b.player); BuildUtil.Set(interactor, "mask", notMe);
            var equip = root.AddComponent<PlayerEquipment>();
            BuildUtil.Set(equip, "handAnchor", anchor.transform); BuildUtil.Set(equip, "hands", hands);
            BuildUtil.Set(equip, "hitMask", notMe & ~(1 << LayerWater));
            var audio = root.AddComponent<PlayerAudio>();
            BuildUtil.Set(audio, "oneShot", oneShot); BuildUtil.Set(audio, "breathSource", breath);
            var craft = root.AddComponent<CraftingSystem>();
            BuildUtil.Set(craft, "database", b.db);
            var build = root.AddComponent<BuildMode>();
            BuildUtil.Set(build, "ghostValid", b.mats["Ghost_Valid"]); BuildUtil.Set(build, "ghostInvalid", b.mats["Ghost_Invalid"]);
            BuildUtil.Set(build, "groundMask", ~((1 << LayerWater) | (1 << LayerAnimal) | (1 << LayerIgnoreRaycast)));
            var upright = root.AddComponent<UprightPlacer>();
            BuildUtil.Set(upright, "ghostValid", b.mats["Ghost_Valid"]); BuildUtil.Set(upright, "ghostInvalid", b.mats["Ghost_Invalid"]);
            BuildUtil.Set(upright, "groundMask", ~((1 << LayerWater) | (1 << LayerAnimal) | (1 << LayerIgnoreRaycast)));

            root.layer = LayerPlayer;
            camRoot.layer = bob.layer = camGo.layer = LayerPlayer;
            oneShot.gameObject.layer = breath.gameObject.layer = LayerPlayer;
            return BuildUtil.SavePrefab(root, PrefabDir + "/Player/PF_Player.prefab");
        }
    }
}
