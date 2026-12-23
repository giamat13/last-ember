using UnityEngine;

namespace LastEmber.World
{
    /// <summary>The kinds of land. New ones go at the end (the number is used in the world map cache).</summary>
    public enum Biome { River, Steppe, Forest, Mountains, ForestSteppe, Tundra, Lake, Bog }

    /// <summary>
    /// One biome: where it may appear (climate), what it may border, the shape of its land, and what grows and lies in it.
    /// Counts "per chunk" in <see cref="WorldGenSettings"/> are multiplied by the numbers here.
    /// </summary>
    [CreateAssetMenu(menuName = "Last Ember/Biome")]
    public class BiomeDefinition : ScriptableObject
    {
        public Biome biome;

        [Header("Climate where it may appear (0 to 1)")]
        [Tooltip("0 = coldest, 1 = warmest. Height makes it colder.")]
        public Vector2 temperature = new Vector2(0f, 1f);
        [Tooltip("0 = driest, 1 = wettest.")]
        public Vector2 moisture = new Vector2(0f, 1f);
        [Tooltip("0 = lowland, 1 = high mountain.")]
        public Vector2 elevation = new Vector2(0f, 1f);
        [Tooltip("How often it is picked where its climate fits (against the others that fit too).")]
        public float weight = 1f;

        [Header("Neighbours")]
        [Tooltip("Pick weight multiplier where a river runs through. 0 = never beside a river.")]
        public float riverChance = 1f;
        [Tooltip("Biomes it may never touch (works both ways).")]
        public Biome[] cannotTouch = new Biome[0];
        [Tooltip("When not empty: it only appears touching at least one of these.")]
        public Biome[] mustTouchOneOf = new Biome[0];

        [Header("Land shape (m)")]
        public float heightOffset;
        public float hillAmplitude = 6f;
        [Tooltip("Sharp ridges and peaks (mountains).")]
        public float ridgeAmplitude;
        [Tooltip("Small bumps.")]
        public float roughness = 0.7f;
        [Tooltip("0 to 1: how strongly the land is pressed flat near the water level (a bog). Hills and bumps stay on top.")]
        [Range(0f, 1f)] public float flatten;
        [Tooltip("Height above the water the flattened land settles at (m). Bumps below it become pools.")]
        public float flatHeight;

        [Header("Ground (share of each layer before slope and water rules)")]
        public float grass = 1f;
        public float dirt = 0.15f;
        public float gravel;
        public float rock;
        [Tooltip("Gravel at still water's edge, 0 to 1 (a bog's pools are edged with grass and mud instead).")]
        [Range(0f, 1f)] public float shoreGravel = 1f;
        [Tooltip("Short grass tufts, 0 to 1.")]
        [Range(0f, 1f)] public float grassDensity = 1f;
        [Tooltip("Tint on the grass tufts (white = as painted). Each tuft is somewhere between these two.")]
        public Color grassHealthy = Color.white;
        public Color grassDry = Color.white;
        [Tooltip("The grass that grows here. Empty = the grass of the world settings.")]
        public GameObject grassPrefab;

        /// <summary>0 = lush green ground, 1 = dry straw, read from the tint of its grass.</summary>
        public float Dryness => Mathf.InverseLerp(0.8f, 1.15f, grassHealthy.r / Mathf.Max(0.01f, grassHealthy.g));

        [Header("Trees")]
        [Tooltip("Chance of a tree on each tree spot inside groves (0 to 1).")]
        [Range(0f, 1f)] public float treeDensity;
        [Tooltip("Trees only where the grove noise (-0.7..0.7) passes this. -1 = everywhere, higher = smaller, rarer groves.")]
        public float groveThreshold = -1f;
        [Tooltip("Share of spruce, pine, birch.")]
        public Vector3 treeSpecies = new Vector3(1f, 1f, 1f);
        public Vector2 treeScale = new Vector2(0.75f, 1.25f);

        [Header("On the ground (multiplies the per-chunk counts)")]
        public float rocks = 1f;
        public float smallRocks = 1f;
        public float stones = 1f;
        public float sticks = 1f;
        public float berryBushes;
        public float hazelnuts;
        public float deadwood;
        public float fallenTrees;
        public float tallGrass;
        [Tooltip("Mud and nettle on the water's edge.")]
        public float riverBank;

        [Header("In the water (multiplies the per-chunk counts)")]
        public float reeds;
        public float waterWeed;
        public float lakeBedRocks;
        [Tooltip("Cattail clumps in still shallow water (roots are food).")]
        public float cattails;
        [Tooltip("Junk more likely to come up on a fishing hook in or near this biome (bonus on top of the fishing list).")]
        public LastEmber.Survival.JunkCatch[] waterJunk = new LastEmber.Survival.JunkCatch[0];

        [Header("Wild fruit (multiplies the per-chunk counts)")]
        public float wildApple;
        public float wildPear;
        public float wildCherry;
        public float rowan;
        [Tooltip("Blackthorn: sloes on the steppe edge.")]
        public float sloe;
        public float raspberry;
        public float blackberry;
        public float wildStrawberry;
        [Tooltip("Juniper: dry, open, stony ground.")]
        public float juniper;

        [Header("Flowers to pick (multiplies the per-chunk counts)")]
        public float yarrow;
        [Tooltip("Mountain avens: cold, stony ground.")]
        public float dryas;
        [Tooltip("Marsh marigold: wet ground beside still water.")]
        public float marigold;
        [Tooltip("Fly agaric: under birch and spruce, late summer and autumn.")]
        public float agaric;
        [Tooltip("Heather: poor open ground.")]
        public float heather;

        [Header("Animals (chance, 0 to 1, that one may appear here)")]
        [Range(0f, 1f)] public float hares = 1f;
        [Range(0f, 1f)] public float wolves = 1f;
        [Range(0f, 1f)] public float bears = 1f;
        [Tooltip("Sabre-tooth cat: a lone stalker; old assets get this default.")]
        [Range(0f, 1f)] public float sabretooth = 1f;
        [Tooltip("Woolly mammoth herds: open steppe and tundra.")]
        [Range(0f, 1f)] public float mammoths;
        [Tooltip("Reindeer herds: forest edge, steppe and tundra.")]
        [Range(0f, 1f)] public float reindeer;

        public bool Fits(float t, float m, float e) =>
            t >= temperature.x && t <= temperature.y && m >= moisture.x && m <= moisture.y && e >= elevation.x && e <= elevation.y;

        public bool Forbids(Biome other)
        {
            foreach (var b in cannotTouch) if (b == other) return true;
            return false;
        }
    }
}
