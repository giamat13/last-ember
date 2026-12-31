using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>What can lie on the ground of a chunk.</summary>
    public enum GroundObjectKind : byte { Rock, Bush, Deadwood, Stick, Stone, TallGrass, Mud, Nettle, Hazelnut, FallenTree, Reeds, Pondweed, Cattail, Flower, FruitPlant, Flint, Obsidian, Shell }

    /// <summary>One thing to place in a chunk. Plain data, made on a worker thread.</summary>
    public struct GroundObject
    {
        public GroundObjectKind kind;
        public int variant;
        public int id;
        public Vector3 position;
        public float yaw, tiltX, tiltZ, scale;
    }

    /// <summary>Main-thread values the generator needs (it must not touch Unity objects itself).</summary>
    public struct ChunkGenContext
    {
        public int treeKinds;
        public int rockKinds;
        /// <summary>Rock variant small enough to pick up as a stone, or -1.</summary>
        public int pickableRockVariant;
        public Vector3 spawn;
        public Vector3 spawnToWater;
        public float clearRadius;
    }

    /// <summary>Everything one chunk needs, ready to hand to a TerrainData on the main thread.</summary>
    public sealed class ChunkData
    {
        public int cx, cz;
        public Vector3 origin;
        public int res;
        public float spacing;
        /// <summary>Heights in metres, [z, x], with one extra sample around the edge (index 0 and res+1 are outside).</summary>
        public float[,] heightsExt;
        /// <summary>Distance to the nearest river centre at each height sample, [z, x], same layout.</summary>
        public float[,] riverExt;
        /// <summary>River current (m/s) at each height sample, [z, x], same layout; null when no river runs through.</summary>
        public float[,] flowXExt, flowZExt;
        public float[,] heights01;
        public float[,,] alpha;
        /// <summary>0..1 how much snow each ground cell holds (flat open ground 1, steep rock and warm springs little), [z, x] like alpha.</summary>
        public float[,] snowCatch;
        /// <summary>What plants and the ground look like here, row by row like alpha: r = forest floor, g = wet, b = dry, a = snowCatch (see LandMap).</summary>
        public Color32[] land;
        /// <summary>Grass tufts per biome (one detail layer each, so each biome has its own grass colour), [biome][z, x].</summary>
        public int[][,] details;
        public TreeInstance[] trees;
        public readonly List<GroundObject> objects = new List<GroundObject>();
        /// <summary>Centre of this chunk's hot spring (rim height), if it has one.</summary>
        public Vector3? hotSpring;
        /// <summary>Entrance of this chunk's cave (on the levelled ground) and the way its tunnel runs (degrees), if it has one.</summary>
        public Vector3? cave;
        public float caveYaw;
        /// <summary>Terrain holes (true = solid ground), [z, x] per heightmap cell; null when the chunk has none.</summary>
        public bool[,] holes;
        public float minHeight, maxHeight;
        /// <summary>Share of each biome on a coarse grid over the chunk, [z, x, biome], edge to edge.</summary>
        public float[,,] biomes;
        public int biomeRes;
        public BiomeDefinition[] defs;

        /// <summary>Ground height (m) at a world point inside the chunk, matching the terrain closely.</summary>
        public float HeightAt(float wx, float wz) => Bilinear(heightsExt, wx, wz);

        public float RiverDistanceAt(float wx, float wz) => Bilinear(riverExt, wx, wz);

        /// <summary>The river current at a world point inside the chunk (m/s, y = 0).</summary>
        public Vector3 FlowAt(float wx, float wz) =>
            flowXExt == null ? Vector3.zero : new Vector3(Bilinear(flowXExt, wx, wz), 0f, Bilinear(flowZExt, wx, wz));

        public float SlopeAt(float wx, float wz)
        {
            float d = spacing;
            float dx = HeightAt(wx + d, wz) - HeightAt(wx - d, wz);
            float dz = HeightAt(wx, wz + d) - HeightAt(wx, wz - d);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz) / (2f * d)) * Mathf.Rad2Deg;
        }

        /// <summary>A biome value (density, multiplier...) mixed over the biomes at a point.</summary>
        public float Biome(float wx, float wz, Func<BiomeDefinition, float> value)
        {
            float step = spacing * (res - 1) / (biomeRes - 1);
            float fx = Mathf.Clamp((wx - origin.x) / step, 0f, biomeRes - 1.001f), fz = Mathf.Clamp((wz - origin.z) / step, 0f, biomeRes - 1.001f);
            int x0 = (int)fx, z0 = (int)fz;
            float tx = fx - x0, tz = fz - z0, sum = 0f;
            for (int b = 0; b < BiomeMap.Count; b++)
            {
                float w = (biomes[z0, x0, b] * (1f - tx) + biomes[z0, x0 + 1, b] * tx) * (1f - tz)
                          + (biomes[z0 + 1, x0, b] * (1f - tx) + biomes[z0 + 1, x0 + 1, b] * tx) * tz;
                if (w > 0.0001f) sum += w * value(defs[b]);
            }
            return sum;
        }

        /// <summary>A biome picked at a point by its share there (u = random 0..1), so borders mix gradually.</summary>
        public int PickBiome(float wx, float wz, float u)
        {
            float step = spacing * (res - 1) / (biomeRes - 1);
            float fx = Mathf.Clamp((wx - origin.x) / step, 0f, biomeRes - 1.001f), fz = Mathf.Clamp((wz - origin.z) / step, 0f, biomeRes - 1.001f);
            int x0 = (int)fx, z0 = (int)fz, last = 0;
            float tx = fx - x0, tz = fz - z0;
            for (int b = 0; b < BiomeMap.Count; b++)
            {
                float w = (biomes[z0, x0, b] * (1f - tx) + biomes[z0, x0 + 1, b] * tx) * (1f - tz)
                          + (biomes[z0 + 1, x0, b] * (1f - tx) + biomes[z0 + 1, x0 + 1, b] * tx) * tz;
                if (w <= 0f) continue;
                last = b;
                u -= w;
                if (u < 0f) return b;
            }
            return last;
        }

        /// <summary>The biome with the biggest share at a point.</summary>
        public Biome MainBiome(float wx, float wz)
        {
            float step = spacing * (res - 1) / (biomeRes - 1);
            int x = Mathf.Clamp(Mathf.RoundToInt((wx - origin.x) / step), 0, biomeRes - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((wz - origin.z) / step), 0, biomeRes - 1);
            int best = 0;
            for (int b = 1; b < BiomeMap.Count; b++) if (biomes[z, x, b] > biomes[z, x, best]) best = b;
            return (Biome)best;
        }

        private float Bilinear(float[,] g, float wx, float wz)
        {
            float fx = (wx - origin.x) / spacing + 1f, fz = (wz - origin.z) / spacing + 1f;
            int max = res; // highest valid index for the lower corner is res (array is res + 2 wide)
            int x0 = Mathf.Clamp((int)Math.Floor(fx), 0, max), z0 = Mathf.Clamp((int)Math.Floor(fz), 0, max);
            float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
            float a = g[z0, x0] + (g[z0, x0 + 1] - g[z0, x0]) * tx;
            float b = g[z0 + 1, x0] + (g[z0 + 1, x0 + 1] - g[z0 + 1, x0]) * tx;
            return a + (b - a) * tz;
        }
    }
}
