using UnityEngine;

namespace LastEmber.World
{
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

        [Header("Land shape")]
        [Tooltip("Height of all rivers and lakes (m).")]
        public float waterLevel = 20f;
        public float baseHeight = 4f;
        public float continentalFrequency = 0.0016f;
        public float continentalAmplitude = 13f;
        public float hillFrequency = 0.006f;
        public float hillAmplitude = 8f;
        public float mountainMaskFrequency = 0.0008f;
        public float mountainFrequency = 0.004f;
        public float mountainAmplitude = 60f;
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

        [Header("Biomes")]
        [Tooltip("Size of forest and steppe regions: lower = bigger (0.0005 = about 2 km across).")]
        public float biomeFrequency = 0.0005f;
        [Tooltip("Higher = less forest, more steppe. Tuned so the steppe is the biggest biome, as at the end of the Ice Age.")]
        public float forestRegionThreshold = 0.06f;
        [Tooltip("How soft the edge between forest and steppe is.")]
        public float biomeBlend = 0.06f;
        [Tooltip("Where the mountain mask passes this, the land counts as the mountains biome.")]
        [Range(0f, 1f)] public float mountainBiomeMask = 0.5f;
        [Tooltip("Metres from the river's edge that count as the river valley biome.")]
        public float riverValleyWidth = 45f;
        [Tooltip("Added to the tree noise: forest, steppe, near a river.")]
        public float forestTreeBias = 0.15f;
        public float steppeTreeBias = -0.4f;
        public float riverTreeBias = 0.25f;
        [Tooltip("Lone trees between the groves: on the steppe, in the forest.")]
        public Vector2 loneTreeChance = new Vector2(0.004f, 0.03f);

        [Header("Start")]
        public float spawnMinRiverDistance = 10f;
        public float spawnMaxRiverDistance = 28f;
        public float spawnSearchRadius = 4000f;

        [Header("Ground look")]
        [Tooltip("Grass, dirt, rock, gravel - in that order.")]
        public TerrainLayer[] terrainLayers = new TerrainLayer[4];
        public Material terrainMaterial;
        public Material waterMaterial;
        public Texture2D grassTexture;
        [Tooltip("3D grass tuft (detail mesh, GPU instanced). When empty the flat grass texture is used.")]
        public GameObject grassPrefab;
        [Tooltip("Size range of the 3D tufts, as multipliers of the model.")]
        public Vector2 grassTuftWidth = new Vector2(0.8f, 1.3f);
        public Vector2 grassTuftHeight = new Vector2(0.7f, 1.3f);
        public Color grassHealthy = new Color(0.62f, 0.66f, 0.42f);
        public Color grassDry = new Color(0.78f, 0.72f, 0.48f);
        public int maxGrassPerCell = 6;
        public float rockSlopeDegrees = 30f;
        public float dirtSlopeDegrees = 18f;

        [Header("Trees")]
        [Tooltip("Spruce A, Pine A, Birch A, Spruce B, Pine B, Birch B.")]
        public GameObject[] treePrefabs = new GameObject[6];
        public int maxTreesPerChunk = 90;
        public float treeMinSpacing = 3.6f;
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
        public GameObject deadwoodPrefab;
        public GameObject stickPrefab;
        public GameObject stonePrefab;
        public int rocksPerChunk = 7;
        public int bushesPerChunk = 3;
        public int hazelnutsPerChunk = 3;
        public int deadwoodPerChunk = 2;
        [Tooltip("Patches of tall grass to gather, in open ground.")]
        public int tallGrassPatchesPerChunk = 5;
        [Tooltip("Nettle patches per chunk on the river banks. Set to half the mud count.")]
        public int nettlePatchesPerChunk = 3;
        [Tooltip("Fallen trees in the forest per chunk (fractions are a chance).")]
        public float fallenTreesPerChunk = 0.6f;
        public Vector2Int tallGrassPerPatch = new Vector2Int(3, 6);
        public float tallGrassPatchRadius = 3f;
        public float tallGrassMaxSlope = 25f;
        [Tooltip("No tall grass where the forest is denser than this (0 to 1).")]
        public float tallGrassMaxForest = 0.2f;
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
        public float branchHoldSeconds = 1.5f;
        [Tooltip("How far outside a trunk (m) the aim still counts as that tree.")]
        public float trunkAimSlack = 0.25f;
        [Tooltip("Aim lower than this above the ground (m) is the ground, not the trunk.")]
        public float trunkAimMinHeight = 0.2f;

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
    }
}
