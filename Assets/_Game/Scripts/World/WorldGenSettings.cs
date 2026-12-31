using UnityEngine;

namespace LastEmber.World
{
    /// <summary>A small plant strewn over the land where the ground suits it.</summary>
    [System.Serializable]
    public class WildPlant
    {
        public GameObject prefab;
        [Tooltip("Plants on a square metre in the middle of one of their patches.")]
        public float perSquareMetre = 0.3f;
        [Tooltip("Ground it grows on: from (x) to (y), 0 to 1.")]
        public Vector2 forestFloor = new Vector2(0f, 1f), wetness = new Vector2(0f, 1f), dryness = new Vector2(0f, 1f);
        [Tooltip("Size of its patches: 1 = about ten metres.")]
        public float patchSize = 1f;
        [Tooltip("-0.5 = grows nearly everywhere the ground suits it, 0.4 = only here and there.")]
        [Range(-0.5f, 0.5f)] public float rarity;
        public Vector2 size = new Vector2(0.8f, 1.25f);

        /// <summary>0..1: how well this ground suits the plant.</summary>
        public float Likes(float forest, float wet, float dry) => In(forestFloor, forest) * In(wetness, wet) * In(dryness, dry);

        private static float In(Vector2 range, float v) => Mathf.Clamp01(1f - Mathf.Max(range.x - v, v - range.y) * 8f);
    }

    /// <summary>
    /// Everything that shapes the endless world: chunk sizes, land shape, rivers, vegetation and what lies on the ground.
    /// The world itself comes from a seed, so the same seed always gives the same land.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Ember/World Gen Settings")]
    public class WorldGenSettings : ScriptableObject
    {
        [Header("Chunks")]
        [Tooltip("Side of one terrain chunk in metres.")]
        public float chunkSize = 128f;
        [Tooltip("Height samples per side (2^n + 1). 65 = one sample every 2 m.")]
        public int heightmapResolution = 65;
        public int alphamapResolution = 64;
        public int detailResolution = 128;
        public int detailPatch = 16;
        [Tooltip("Highest point the terrain can reach (m).")]
        public float terrainHeight = 150f;
        [Tooltip("Hidden chunks kept in memory so walking back is instant and picked items stay picked.")]
        public int maxCachedChunks = 40;
        [Tooltip("Chunks generated at the same time on worker threads.")]
        public int maxParallelJobs = 2;
        [Tooltip("Extra metres beyond the view distance before a chunk is hidden (stops flicker at the edge).")]
        public float unloadMargin = 48f;

        [Header("Far away")]
        [Tooltip("The land beyond the chunks: its look, and the look of its trees (pictures made by Bake Far Trees).")]
        public Material farLandMaterial;
        public Material farTreeMaterial;
        [Tooltip("A square of far land stays whole when it is farther away than this many times its own size; closer, it is cut in four.")]
        public float farLandDetail = 1.8f;
        [Tooltip("Per tree prefab: width and height (m) of its picture at scale 1, and how far the picture starts below the ground.")]
        public Vector3[] farTreeFrames = System.Array.Empty<Vector3>();
        [Tooltip("Higher than any tree (m): room for the far trees above the land.")]
        public float farTreeRoom = 35f;

        [Header("Land shape")]
        [Tooltip("Height of all rivers and lakes (m).")]
        public float waterLevel = 20f;
        public float baseHeight = 4f;
        public float continentalFrequency = 0.0016f;
        public float continentalAmplitude = 13f;
        public float hillFrequency = 0.006f;
        [Tooltip("Size of mountain ridges (their height comes from the biome).")]
        public float mountainFrequency = 0.004f;
        public float detailFrequency = 0.05f;
        public float detailAmplitude = 0.7f;

        [Header("Rivers")]
        public float riverFrequency = 0.0008f;
        public float riverWarpFrequency = 0.004f;
        public float riverWarpAmplitude = 60f;
        public float riverHalfWidth = 6f;
        public float riverDepth = 1.8f;
        [Tooltip("How far from the river the land starts easing down into its valley (m).")]
        public float valleyWidth = 70f;
        public float bankHeight = 0.8f;

        [Header("River current (#154)")]
        [Tooltip("Speed of the current (m/s) in the middle of a deep, gently sloping stretch.")]
        public float riverFlowSpeed = 0.9f;
        [Tooltip("Extra speed where the valley falls steeply along the river (x this, at the steep slope below).")]
        public float riverFlowSlopeBoost = 1.2f;
        [Tooltip("Valley fall along the river (m per m) that counts as steep.")]
        public float riverFlowSteepSlope = 0.08f;
        [Tooltip("How far up and down the river (m) the valley fall is measured.")]
        public float riverFlowSlopeSpan = 30f;
        [Tooltip("Metres past the river's edge over which the current dies away into still water (a lake).")]
        public float riverFlowFade = 6f;

        [Header("Biomes")]
        [Tooltip("One of each biome.")]
        public BiomeDefinition[] biomes = new BiomeDefinition[0];
        [Tooltip("Takes the place of a biome that breaks a neighbour rule. Must touch anything and allow rivers.")]
        public Biome bufferBiome = Biome.Steppe;
        [Tooltip("Average size of one biome region (m). Neighbouring regions of the same biome join into bigger ones.")]
        public float biomeCellSize = 640f;
        [Range(0f, 1f)] public float biomeCellJitter = 0.8f;
        [Tooltip("How much region edges wind (m) and how fine the winding is.")]
        public float biomeWarpAmplitude = 110f;
        public float biomeWarpFrequency = 0.0025f;
        [Tooltip("Width over which the land shape changes from one biome to the next (m).")]
        public float landBlend = 220f;
        [Tooltip("Width over which plants and things change from one biome to the next (m).")]
        public float edgeBlend = 30f;
        [Tooltip("Metres beyond the water's edge that still count as the river biome.")]
        public float riverBiomeWidth = 9f;

        [Header("Climate")]
        [Tooltip("Lower = bigger warm and cold areas.")]
        public float temperatureFrequency = 0.00012f;
        public float moistureFrequency = 0.0002f;
        [Tooltip("Where mountains rise.")]
        public float elevationFrequency = 0.0004f;
        [Tooltip("How much colder (0 to 1) the highest ground is.")]
        public float elevationCooling = 0.35f;
        [Tooltip("Spreads the climate values towards 0 and 1.")]
        public float climateContrast = 1.8f;

        [Header("Start")]
        public float spawnMinRiverDistance = 10f;
        public float spawnMaxRiverDistance = 28f;
        public float spawnSearchRadius = 4000f;

        [Header("Ground look")]
        [Tooltip("Grass, dirt, rock, gravel - in that order.")]
        public TerrainLayer[] terrainLayers = new TerrainLayer[4];
        [Tooltip("Shown in the gravel slot while snow lies (the gravel is under it). Its name must contain \"snow\" (footstep sounds).")]
        public TerrainLayer snowLayer;
        public Material terrainMaterial;
        public Material waterMaterial;
        [Tooltip("Rivers, lakes and bogs in winter: ice you can walk on.")]
        public Material iceMaterial;
        public Texture2D grassTexture;
        [Tooltip("3D grass tuft (detail mesh, GPU instanced). When empty the flat grass texture is used.")]
        public GameObject grassPrefab;
        [Tooltip("Size range of the 3D tufts, as multipliers of the model.")]
        public Vector2 grassTuftWidth = new Vector2(0.8f, 1.3f);
        public Vector2 grassTuftHeight = new Vector2(0.7f, 1.3f);
        public Color grassHealthy = new Color(0.62f, 0.66f, 0.42f);
        public Color grassDry = new Color(0.78f, 0.72f, 0.48f);
        public int maxGrassPerCell = 16;
        [Tooltip("Small plants between the grass, only for the eyes.")]
        public WildPlant[] wildPlants = new WildPlant[0];
        public float rockSlopeDegrees = 30f;
        public float dirtSlopeDegrees = 18f;

        [Header("Trees")]
        [Tooltip("Spruce A, Pine A, Birch A, Spruce B, Pine B, Birch B, Willow A, Willow B. Saves hold trees by place in a chunk: only add at the end.")]
        public GameObject[] treePrefabs = new GameObject[8];
        [Tooltip("Willows (#33) take the place of birches this far (m) from the river bank.")]
        public float willowReach = 16f;
        [Tooltip("Share of the birches there that are willows.")]
        [Range(0f, 1f)] public float willowShare = 0.8f;
        public int maxTreesPerChunk = 90;
        public float treeMinSpacing = 3.6f;
        [Tooltip("Size of groves and clearings.")]
        public float forestFrequency = 0.004f;
        [Tooltip("Metres above the water where trees thin out (tree line).")]
        public float treeLine = 85f;

        [Header("On the ground")]
        public GameObject[] rockPrefabs = new GameObject[6];
        public GameObject bushPrefab;
        public GameObject hazelnutPrefab;
        public GameObject tallGrassPrefab;
        public GameObject mudPrefab;
        public GameObject nettlePrefab;
        public GameObject reedsPrefab;
        public GameObject pondweedPrefab;
        public GameObject cattailPrefab;
        [Tooltip("Flowers by kind: yarrow, mountain avens, marsh marigold, fly agaric.")]
        public GameObject[] flowerPrefabs = new GameObject[4];
        [Tooltip("Where each flower kind grows (same order as flowerPrefabs). Kinds from 3 on are mushrooms.")]
        public FlowerHabitat[] flowerHabitats = new FlowerHabitat[0];
        [Tooltip("Wild fruit by kind (see FruitKinds): apple, pear, cherry, rowan trees, then sloe, raspberry, blackberry, strawberry.")]
        public GameObject[] fruitPrefabs = new GameObject[FruitKinds.Count];
        public GameObject deadwoodPrefab;
        public GameObject stickPrefab;
        public GameObject stonePrefab;
        public GameObject flintPrefab;
        [Tooltip("Share of the stones by water / in the mountains that are flint (#104).")]
        [Range(0f, 1f)] public float flintShareWater = 0.3f;
        [Range(0f, 1f)] public float flintShareMountain = 0.35f;
        public int rocksPerChunk = 7;
        public int bushesPerChunk = 3;
        public int hazelnutsPerChunk = 3;
        public int deadwoodPerChunk = 2;
        [Tooltip("Fruit trees of each kind per chunk (times the biome's value; fractions are a chance).")]
        public float fruitTreesPerChunk = 0.8f;
        [Tooltip("Fruit shrubs and strawberry patches of each kind per chunk (times the biome's value).")]
        public float fruitShrubsPerChunk = 2f;
        [Tooltip("Patches of tall grass to gather, in open ground.")]
        public int tallGrassPatchesPerChunk = 5;
        [Tooltip("Nettle patches per chunk on the river banks. Set to half the mud count.")]
        public int nettlePatchesPerChunk = 3;
        [Tooltip("Fallen trees in the forest per chunk (fractions are a chance).")]
        public float fallenTreesPerChunk = 0.6f;
        [Tooltip("Length (m) of a fallen tree at scale 1, so the whole trunk is kept on dry land.")]
        public float fallenTreeLength = 20f;
        public Vector2Int tallGrassPerPatch = new Vector2Int(3, 6);
        public float tallGrassPatchRadius = 3f;
        public float tallGrassMaxSlope = 25f;
        [Tooltip("No tall grass where the chance of a tree is higher than this (0 to 1).")]
        public float tallGrassMaxTrees = 0.25f;
        [Tooltip("Reed clumps in the shallows per chunk (times the biome's reeds).")]
        public float reedsPerChunk = 90f;
        [Tooltip("Cattail clumps per chunk (times the biome's cattails).")]
        public float cattailsPerChunk = 70f;
        [Tooltip("Water depth (m) where cattails stand: from (negative = on the wet shore), to.")]
        public Vector2 cattailDepth = new Vector2(-0.1f, 0.5f);
        [Tooltip("Flower clumps per chunk of each kind (times the biome's yarrow, dryas, marigold).")]
        public float flowersPerChunk = 6f;
        [Tooltip("Marsh marigold grows only this close above still water (m).")]
        public float marigoldMaxAboveWater = 0.6f;
        [Tooltip("Fly agaric grows only where the tree chance is at least this (it lives on tree roots).")]
        [Range(0f, 1f)] public float agaricMinTrees = 0.2f;
        [Tooltip("Mushroom clumps per chunk of each kind other than the fly agaric (times the biome weight).")]
        public float mushroomsPerChunk = 1.5f;
        [Tooltip("Water depth (m) where reeds stand: from (negative = on the wet shore), to.")]
        public Vector2 reedDepth = new Vector2(-0.15f, 0.8f);
        [Tooltip("Pondweed clumps on the lake floor per chunk (times the biome's water weed).")]
        public float pondweedPerChunk = 240f;
        public Vector2 pondweedDepth = new Vector2(0.5f, 4f);
        [Tooltip("Boulders on the lake floor per chunk (times the biome's lake-bed rocks).")]
        public float lakeBedRocksPerChunk = 10f;
        [Tooltip("Mud that can be dug, only on river banks.")]
        public int mudPerChunk = 6;
        [Tooltip("How far from the river's edge (m) mud lies: from, to.")]
        public Vector2 mudBankDistance = new Vector2(0.5f, 3.5f);
        [Tooltip("Highest above the water (m) mud still lies.")]
        public float mudMaxHeight = 1.3f;
        public float mudMaxSlope = 22f;
        public float mudSpacing = 3f;
        [Tooltip("Extra rocks of the smallest kind, which can be picked up as stones.")]
        public int smallRocksPerChunk = 12;
        public Vector2 pickableRockScale = new Vector2(0.25f, 0.45f);

        [Header("Breaking branches off trees")]
        public int minBranchesPerTree = 1;
        public int maxBranchesPerTree = 3;
        [Tooltip("Leaves (or needles) that come with each branch, min and max.")]
        public Vector2Int leavesPerBranch = new Vector2Int(1, 2);
        [Tooltip("Birch bark peeled with each birch branch, min and max.")]
        public Vector2Int birchBarkPerBranch = new Vector2Int(1, 2);
        [Tooltip("Willow bark peeled with each willow branch, min and max.")]
        public Vector2Int willowBarkPerBranch = new Vector2Int(1, 2);
        [Tooltip("Chance a birch branch also gives a tinder fungus from its trunk.")]
        [Range(0f, 1f)] public float tinderFungusChance = 0.25f;
        public float branchHoldSeconds = 1.5f;
        [Tooltip("How far outside a trunk (m) the aim still counts as that tree.")]
        public float trunkAimSlack = 0.25f;
        [Tooltip("Aim lower than this above the ground (m) is the ground, not the trunk.")]
        public float trunkAimMinHeight = 0.2f;
        [Header("Felling with an axe")]
        [Tooltip("Trunk radius (m) of the smallest and the biggest tree.")]
        public Vector2 trunkRadiusRange = new Vector2(0.12f, 0.42f);
        [Tooltip("Blows an average unskilled person needs: smallest to biggest trunk.")]
        public Vector2 chopHits = new Vector2(6f, 20f);
        [Tooltip("Logs a felled tree gives: smallest to biggest trunk.")]
        public Vector2 logsPerTree = new Vector2(1f, 6f);

        [Header("Loose sticks and stones")]
        [Tooltip("Only this close to the player (m) do loose sticks and stones exist as objects.")]
        public float looseItemRadius = 45f;
        [Tooltip("How many may appear per check, so walking never stutters.")]
        public int looseItemsPerRefresh = 80;
        public int minSticksPerTree = 1;
        public int maxSticksPerTree = 5;
        [Tooltip("Farthest a fallen branch lies from its trunk (m).")]
        public float stickSpread = 4f;
        public float openStickCell = 8f;
        [Range(0f, 1f)] public float openStickChance = 0.2f;
        public Vector2 stickScale = new Vector2(0.8f, 1.3f);
        [Tooltip("One possible stone per square of this size (m).")]
        public float stoneCell = 3f;
        [Range(0f, 1f)] public float stoneChanceWater = 0.55f;
        [Range(0f, 1f)] public float stoneChanceSlope = 0.3f;
        [Range(0f, 1f)] public float stoneChanceOpen = 0.08f;
        public Vector2 stoneScale = new Vector2(1.5f, 2.3f);

        [Header("Winter ice")]
        [Tooltip("Blows (summed damage) that break a hole in the ice. Bare hand 4, stone tools more.")]
        public float iceBreakDamage = 20f;
        [Tooltip("Radius of a broken hole (m).")]
        public float iceHoleRadius = 0.8f;
        [Tooltip("Game hours until a hole freezes over again.")]
        public float iceHoleRefreezeHours = 8f;

        [Header("Hot springs")]
        [Tooltip("Warm pool with rocks, steam, heat and drinkable water. Its water never freezes.")]
        public GameObject hotSpringPrefab;
        [Range(0f, 1f), Tooltip("Chance that a chunk has a hot spring (if the ground there suits one).")]
        public float hotSpringChance = 0.06f;
        [Tooltip("Radius of the bowl dug into the ground (m).")]
        public float hotSpringRadius = 4f;
        [Tooltip("Depth of the bowl at its centre (m).")]
        public float hotSpringDepth = 1.2f;
        [Tooltip("Water surface below the rim (m).")]
        public float hotSpringWaterDrop = 0.3f;
        [Tooltip("Most the ground may rise or fall around the spot (m): springs sit on fairly flat ground.")]
        public float hotSpringMaxRelief = 1.2f;
        [Tooltip("At least this far from a river (m) and this high above the water level (m).")]
        public float hotSpringMinRiverDistance = 20f;
        public float hotSpringMinAboveWater = 2f;

        [Header("Caves (#85, #128)")]
        [Tooltip("The tunnel under a hillside: rock walls, floor and a porch at the mouth. Dark inside, warm, out of the wind. Some are a bear's winter den.")]
        public GameObject cavePrefab;
        [Range(0f, 1f), Tooltip("Chance that a chunk has a cave (if the ground there suits one).")]
        public float caveChance = 0.15f;
        [Range(0f, 1f), Tooltip("Share of caves where a brown bear sleeps through the winter.")]
        public float caveBearChance = 0.35f;
        [Tooltip("Tunnel length from the entrance to the back wall of the hall (m).")]
        public float caveLength = 24f;
        [Tooltip("How far the tunnel swings to the side (m): enough that no daylight reaches the hall.")]
        public float caveBend = 4f;
        public float caveTunnelWidth = 3.2f;
        public float caveTunnelHeight = 2.4f;
        public float caveHallWidth = 8f;
        public float caveHallHeight = 4.2f;
        [Tooltip("The far end closes as a dome over this many metres.")]
        public float caveEndSpan = 4f;
        [Tooltip("Rock thickness of the walls (m): the hill is shaped this much wider than the tunnel.")]
        public float caveWallThickness = 2.5f;
        [Tooltip("Ground over the roof at least this thick (m), also against the terrain's distance detail.")]
        public float caveCover = 3.5f;
        [Tooltip("Where the cave changes the land, it blends back over this many metres.")]
        public float caveBlend = 6f;
        [Tooltip("Caves open in hillsides at least this steep (degrees); the tunnel runs up the slope.")]
        public float caveMinSlopeDegrees = 10f;
        [Tooltip("Most the hill may be raised anywhere over the tunnel to cover it (m): caves only where the hill is real.")]
        public float caveMaxRaise = 4f;
        [Tooltip("At least this far from a river (m) and this high above the water level (m).")]
        public float caveMinRiverDistance = 25f;
        public float caveMinAboveWater = 2f;
        [Range(0f, 1f), Tooltip("Daylight left in the hall (0 = black). Only a torch or a fire lights it.")]
        public float caveDeepLight = 0.01f;
        [Tooltip("Daylight fades from the entrance until this many metres in.")]
        public float caveDarkDepth = 12f;
        [Range(0f, 1f), Tooltip("Share of caves (without a bear) with old paintings of a tribe long gone on the hall walls (#141).")]
        public float caveArtChance = 0.7f;
        [Tooltip("Walking this close to the middle of the hall, you notice the paintings (m).")]
        public float caveArtNoticeDistance = 6f;
        [Tooltip("Seconds one of your own paintings takes to appear (#77).")]
        public float caveDrawSeconds = 6f;
        [Tooltip("Seconds E is held on a wall to make the cave yours (#77).")]
        public float caveMarkHoldSeconds = 1.5f;

        [Header("Hidden valleys (#87)")]
        public float valleyCellSize = 4000f;
        [Range(0f, 1f)] public float valleyChance = 0.8f;
        [Tooltip("No valley closer than this to where the world starts (m).")]
        public float valleyMinFromStart = 1500f;
        [Tooltip("Radius of the flat floor (m).")]
        public float valleyRadius = 160f;
        [Tooltip("Width of the slope from the floor up to the crest (m).")]
        public float valleyRimWidth = 75f;
        public float valleyFloorHeight = 6f;
        [Tooltip("Crest of the ring above the water (m).")]
        public float valleyRimHeight = 62f;
        [Tooltip("The pass above the valley floor (m).")]
        public float valleyPassHeight = 9f;
        public float valleyPassHalfWidth = 12f;
        [Tooltip("In a save from before the valleys, none rises within this distance of anything built (m).")]
        public float valleyBuildClearance = 100f;
        [Range(0f, 1f), Tooltip("Share of a valley's loose stones that are obsidian.")]
        public float obsidianShare = 0.3f;
        public GameObject obsidianPrefab;
        [Tooltip("Mussel shells left on river banks and lake shores (#84): tries per chunk.")]
        public float shellsPerChunk = 4f;
        public GameObject shellPrefab;
        [Tooltip("Steam and birds over a valley are seen from ground this high above the water (m), this far off (m).")]
        public float valleySightHeight = 18f;
        public float valleySightDistance = 3500f;
    }

    /// <summary>Where a flower or mushroom kind grows.</summary>
    public enum FlowerHabitat { Dry, Wet, UnderTrees, Meadow, Heath }

}
