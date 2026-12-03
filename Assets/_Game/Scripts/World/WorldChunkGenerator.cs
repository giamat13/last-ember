using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>The kinds of land in the world.</summary>
    public enum Biome : byte { RiverValley, Steppe, Forest, Mountains }

    /// <summary>What can lie on the ground of a chunk.</summary>
    public enum GroundObjectKind : byte { Rock, Bush, Deadwood, Stick, Stone, TallGrass, Mud, Nettle, Hazelnut, FallenTree }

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
        public float[,] heights01;
        public float[,,] alpha;
        public int[,] detail;
        public TreeInstance[] trees;
        public readonly List<GroundObject> objects = new List<GroundObject>();
        public float minHeight, maxHeight;

        /// <summary>Ground height (m) at a world point inside the chunk, matching the terrain closely.</summary>
        public float HeightAt(float wx, float wz) => Bilinear(heightsExt, wx, wz);

        public float RiverDistanceAt(float wx, float wz) => Bilinear(riverExt, wx, wz);

        public float SlopeAt(float wx, float wz)
        {
            float d = spacing;
            float dx = HeightAt(wx + d, wz) - HeightAt(wx - d, wz);
            float dz = HeightAt(wx, wz + d) - HeightAt(wx, wz - d);
            return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz) / (2f * d)) * Mathf.Rad2Deg;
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

    /// <summary>
    /// Builds the data of one terrain chunk from the world noise: heights, ground layers, grass, trees and
    /// things on the ground. Pure C#: safe to run on a worker thread. The same seed and chunk always give the same result.
    /// </summary>
    public static class WorldChunkGenerator
    {
        private const int Grass = 0, Dirt = 1, Rock = 2, Gravel = 3;

        public static ChunkData Generate(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, int cx, int cz)
        {
            int res = s.heightmapResolution;
            float size = s.chunkSize;
            var d = new ChunkData
            {
                cx = cx, cz = cz, res = res,
                origin = new Vector3(cx * size, 0f, cz * size),
                spacing = size / (res - 1),
            };

            Heights(noise, s, d);
            Splat(noise, s, d);
            Details(noise, s, d);
            Trees(noise, s, ctx, d);
            Objects(noise, s, ctx, d);
            return d;
        }

        public static int Hash(int seed, int x, int z, int salt)
        {
            unchecked
            {
                int h = seed * 73856093 ^ x * 19349663 ^ z * 83492791 ^ salt * 2654435;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return h;
            }
        }

        private static float Next(System.Random r) => (float)r.NextDouble();
        private static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ---------- Heights ----------

        private static void Heights(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            int res = d.res, ext = res + 2;
            d.heightsExt = new float[ext, ext];
            d.riverExt = new float[ext, ext];
            d.heights01 = new float[res, res];
            d.minHeight = float.MaxValue; d.maxHeight = float.MinValue;
            for (int z = 0; z < ext; z++)
                for (int x = 0; x < ext; x++)
                {
                    float wx = d.origin.x + (x - 1) * d.spacing, wz = d.origin.z + (z - 1) * d.spacing;
                    float rd = noise.RiverDistance(wx, wz);
                    float h = noise.Height(wx, wz, rd);
                    d.heightsExt[z, x] = h;
                    d.riverExt[z, x] = rd;
                    if (x >= 1 && x <= res && z >= 1 && z <= res)
                    {
                        d.heights01[z - 1, x - 1] = h / s.terrainHeight;
                        if (h < d.minHeight) d.minHeight = h;
                        if (h > d.maxHeight) d.maxHeight = h;
                    }
                }
        }

        // ---------- Ground layers ----------

        private static void Splat(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            int ar = s.alphamapResolution;
            d.alpha = new float[ar, ar, 4];
            float size = s.chunkSize, half = s.riverHalfWidth, water = s.waterLevel;
            for (int y = 0; y < ar; y++)
                for (int x = 0; x < ar; x++)
                {
                    float wx = d.origin.x + (x + 0.5f) / ar * size, wz = d.origin.z + (y + 0.5f) / ar * size;
                    float h = d.HeightAt(wx, wz);
                    float slope = d.SlopeAt(wx, wz);
                    float rd = d.RiverDistanceAt(wx, wz);

                    float rock = WorldNoise.SmoothStep(s.rockSlopeDegrees - 6f, s.rockSlopeDegrees + 6f, slope)
                                 + WorldNoise.SmoothStep(water + 70f, water + 100f, h) * 0.7f;
                    rock = Mathf.Clamp01(rock);
                    float shore = 1f - WorldNoise.SmoothStep(water + 0.2f, water + 1.2f, h);
                    float bank = 1f - WorldNoise.SmoothStep(half + 1f, half + 4.5f, rd);
                    float gravel = Mathf.Max(shore, bank) * (1f - rock);
                    float dirt = WorldNoise.SmoothStep(0.25f, 0.45f, noise.Dirt(wx, wz)) * (1f - rock) * (1f - gravel)
                                 + WorldNoise.SmoothStep(s.dirtSlopeDegrees - 4f, s.dirtSlopeDegrees + 6f, slope) * (1f - rock) * 0.6f;
                    dirt = Mathf.Clamp01(dirt);
                    float grass = Mathf.Max(0f, 1f - rock - gravel - dirt);
                    float sum = grass + dirt + rock + gravel;
                    if (sum <= 0.0001f) { grass = 1f; sum = 1f; }
                    d.alpha[y, x, Grass] = grass / sum;
                    d.alpha[y, x, Dirt] = dirt / sum;
                    d.alpha[y, x, Rock] = rock / sum;
                    d.alpha[y, x, Gravel] = gravel / sum;
                }
        }

        // ---------- Grass ----------

        private static void Details(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            int dr = s.detailResolution, ar = s.alphamapResolution;
            d.detail = new int[dr, dr];
            float size = s.chunkSize;
            for (int y = 0; y < dr; y++)
                for (int x = 0; x < dr; x++)
                {
                    float g = d.alpha[Mathf.Min(ar - 1, y * ar / dr), Mathf.Min(ar - 1, x * ar / dr), Grass];
                    if (g < 0.55f) continue;
                    float wx = d.origin.x + (x + 0.5f) / dr * size, wz = d.origin.z + (y + 0.5f) / dr * size;
                    float n = noise.GrassPatch(wx, wz);
                    d.detail[y, x] = Mathf.RoundToInt(Mathf.Lerp(0f, s.maxGrassPerCell, n) * g);
                }
        }

        // ---------- Trees ----------

        private static void Trees(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            var list = new List<TreeInstance>();
            float size = s.chunkSize, cell = Mathf.Max(2f, s.treeMinSpacing * 1.4f);
            float water = s.waterLevel, half = s.riverHalfWidth, treeLine = water + s.treeLine;
            int gx0 = (int)Math.Floor(d.origin.x / cell), gz0 = (int)Math.Floor(d.origin.z / cell);
            int gx1 = (int)Math.Floor((d.origin.x + size) / cell), gz1 = (int)Math.Floor((d.origin.z + size) / cell);
            int kinds = Math.Max(1, ctx.treeKinds);

            for (int gz = gz0; gz <= gz1; gz++)
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    var r = new System.Random(Hash(noise.Seed, gx, gz, 7));
                    float wx = (gx + Range(r, 0.2f, 0.8f)) * cell, wz = (gz + Range(r, 0.2f, 0.8f)) * cell;
                    // Each cell belongs to the chunk its tree stands in, so chunk edges join without gaps or doubles.
                    if (wx < d.origin.x || wx >= d.origin.x + size || wz < d.origin.z || wz >= d.origin.z + size) continue;

                    float h = d.HeightAt(wx, wz);
                    if (h < water + 0.6f) continue;
                    float rd = d.RiverDistanceAt(wx, wz);
                    if (rd < half + 4f) continue;
                    if (d.SlopeAt(wx, wz) > 32f) continue;
                    if (Near(ctx.spawn, wx, wz, ctx.clearRadius)) continue;

                    float forest = noise.Forest(wx, wz);
                    float p = WorldNoise.SmoothStep(-0.05f, 0.2f, forest) * 0.85f
                              + Mathf.Lerp(s.loneTreeChance.x, s.loneTreeChance.y, noise.ForestRegion(wx, wz));
                    p *= 1f - WorldNoise.SmoothStep(treeLine - 25f, treeLine, h);
                    if (Next(r) > p) continue;

                    // Spruce up the slopes, pine on dry ground, birch in the lowland near water.
                    float high = Mathf.InverseLerp(water, water + 60f, h);
                    bool wet = rd < half + 30f || h < water + 3f;
                    int species = wet && Next(r) < 0.6f ? 2 : Next(r) < 0.35f + high * 0.5f ? 0 : (Next(r) < 0.55f ? 1 : 2);
                    int proto = (species + (Next(r) < 0.5f ? 0 : 3)) % kinds;
                    float sc = Range(r, 0.75f, 1.25f);
                    list.Add(new TreeInstance
                    {
                        position = new Vector3((wx - d.origin.x) / size, h / s.terrainHeight, (wz - d.origin.z) / size),
                        prototypeIndex = proto,
                        widthScale = sc * Range(r, 0.9f, 1.1f),
                        heightScale = sc,
                        rotation = Range(r, 0f, Mathf.PI * 2f),
                        color = Color.Lerp(Color.white, new Color(0.85f, 0.9f, 0.8f), Next(r)),
                        lightmapColor = Color.white,
                    });
                    if (list.Count >= s.maxTreesPerChunk) { d.trees = list.ToArray(); return; }
                }
            d.trees = list.ToArray();
        }

        private static bool Near(Vector3 p, float x, float z, float r)
        {
            float dx = p.x - x, dz = p.z - z;
            return dx * dx + dz * dz < r * r;
        }

        // ---------- Rocks, bushes, pickups ----------

        private static void Objects(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 11));
            float size = s.chunkSize, water = s.waterLevel, half = s.riverHalfWidth;
            int id = 0;

            void Add(GroundObjectKind kind, int variant, float x, float z, float lift, float yaw, float scale, float tilt)
            {
                d.objects.Add(new GroundObject
                {
                    kind = kind, variant = variant, id = id++,
                    position = new Vector3(x, d.HeightAt(x, z) + lift, z),
                    yaw = yaw, scale = scale, tiltX = Range(r, -tilt, tilt), tiltZ = Range(r, -tilt, tilt),
                });
            }
            Vector2 Point() => new Vector2(d.origin.x + Range(r, 1f, size - 1f), d.origin.z + Range(r, 1f, size - 1f));
            bool Dry(float x, float z) => d.HeightAt(x, z) > water + 0.25f;

            // Rocks: boulders on slopes and in the mountains, smaller ones everywhere.
            float mountains = noise.MountainMask(d.origin.x + size * 0.5f, d.origin.z + size * 0.5f);
            int want = Mathf.RoundToInt(s.rocksPerChunk * (1f + mountains * 2f));
            for (int i = 0, placed = 0; i < want * 8 && placed < want; i++)
            {
                var p = Point();
                if (!Dry(p.x, p.y) || Near(ctx.spawn, p.x, p.y, 6f)) continue;
                bool slope = d.SlopeAt(p.x, p.y) > 14f;
                if (!slope && Next(r) > 0.25f) continue;
                float sc = slope ? Range(r, 0.8f, 3.6f) : Range(r, 0.35f, 1.4f);
                int variant = r.Next(Math.Max(1, ctx.rockKinds));
                // The smallest kind is carried off as a stone, so it never grows past what a person can lift.
                bool loose = variant == ctx.pickableRockVariant;
                if (loose) sc = Range(r, s.pickableRockScale.x, s.pickableRockScale.y);
                // Big rocks sit sunk into the ground; one that can be lifted lies on top, where it is seen.
                Add(GroundObjectKind.Rock, variant, p.x, p.y, loose ? 0f : -0.2f * sc, Range(r, 0f, 360f), sc, 8f);
                placed++;
            }

            // Extra small rocks that can be picked up.
            if (ctx.pickableRockVariant >= 0)
                for (int i = 0, placed = 0; i < s.smallRocksPerChunk * 6 && placed < s.smallRocksPerChunk; i++)
                {
                    var p = Point();
                    if (!Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 35f) continue;
                    float sc = Range(r, s.pickableRockScale.x, s.pickableRockScale.y);
                    Add(GroundObjectKind.Rock, ctx.pickableRockVariant, p.x, p.y, 0f, Range(r, 0f, 360f), sc, 8f);
                    placed++;
                }

            // Berry bushes in meadows and at forest edges, not too far from water.
            for (int i = 0, placed = 0; i < s.bushesPerChunk * 12 && placed < s.bushesPerChunk; i++)
            {
                var p = Point();
                float rd = d.RiverDistanceAt(p.x, p.y);
                if (rd < half + 3f || rd > 220f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 18f) continue;
                Add(GroundObjectKind.Bush, 0, p.x, p.y, 0f, Range(r, 0f, 360f), Range(r, 0.8f, 1.2f), 0f);
                placed++;
            }

            // Dead branch piles in the forest.
            for (int i = 0, placed = 0; i < s.deadwoodPerChunk * 12 && placed < s.deadwoodPerChunk; i++)
            {
                var p = Point();
                if (noise.Forest(p.x, p.y) < 0.05f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 25f) continue;
                Add(GroundObjectKind.Deadwood, 0, p.x, p.y, 0f, Range(r, 0f, 360f), 1f, 0f);
                placed++;
            }

            // Fallen branches: a few around every tree, now and then one in the open.
            void Stick(float x, float z)
            {
                x = Mathf.Clamp(x, d.origin.x + 0.3f, d.origin.x + size - 0.3f);
                z = Mathf.Clamp(z, d.origin.z + 0.3f, d.origin.z + size - 0.3f);
                if (!Dry(x, z) || d.SlopeAt(x, z) > 35f) return;
                Add(GroundObjectKind.Stick, 0, x, z, 0.03f, Range(r, 0f, 360f), Range(r, s.stickScale.x, s.stickScale.y), 0f);
            }
            foreach (var tree in d.trees)
            {
                float tx = d.origin.x + tree.position.x * size, tz = d.origin.z + tree.position.z * size;
                int n = r.Next(s.minSticksPerTree, s.maxSticksPerTree + 1);
                for (int i = 0; i < n; i++)
                {
                    float angle = Range(r, 0f, Mathf.PI * 2f), dist = Range(r, 0.7f, s.stickSpread);
                    Stick(tx + Mathf.Cos(angle) * dist, tz + Mathf.Sin(angle) * dist);
                }
            }
            Grid(s.openStickCell, (x, z) => { if (Next(r) < s.openStickChance) Stick(x, z); });

            // Stones everywhere: thick on river banks and shores, common on slopes and in the mountains, scattered elsewhere.
            float openStones = Mathf.Lerp(s.stoneChanceOpen, s.stoneChanceSlope, mountains);
            Grid(s.stoneCell, (x, z) =>
            {
                if (!Dry(x, z)) return;
                float rd = d.RiverDistanceAt(x, z);
                bool wet = (rd > half + 0.8f && rd < half + 6f) || d.HeightAt(x, z) < water + 1.2f;
                float chance = wet ? s.stoneChanceWater : d.SlopeAt(x, z) > 16f ? s.stoneChanceSlope : openStones;
                if (Next(r) >= chance) return;
                float sc = Range(r, s.stoneScale.x, s.stoneScale.y);
                Add(GroundObjectKind.Stone, 0, x, z, 0.03f * sc, Range(r, 0f, 360f), sc, 0f);
            });

            // One random point in every square of a grid over the chunk.
            void Grid(float cell, Action<float, float> visit)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(size / Mathf.Max(1f, cell)));
                float step = size / n;
                for (int gz = 0; gz < n; gz++)
                    for (int gx = 0; gx < n; gx++)
                        visit(d.origin.x + (gx + Range(r, 0.05f, 0.95f)) * step, d.origin.z + (gz + Range(r, 0.05f, 0.95f)) * step);
            }

            StarterKit(s, ctx, d, r);
            TallGrass(noise, s, ctx, d);
            Nettle(noise, s, ctx, d);
            FallenTrees(noise, s, d);
            MudBanks(noise, s, d);

            // Append new object kinds after the old scatter so existing saved chunk object IDs stay stable.
            for (int i = 0, placed = 0; i < s.hazelnutsPerChunk * 12 && placed < s.hazelnutsPerChunk; i++)
            {
                var p = Point();
                float rd = d.RiverDistanceAt(p.x, p.y);
                if (rd < half + 3f || rd > 220f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 18f) continue;
                Add(GroundObjectKind.Hazelnut, 0, p.x, p.y, 0f, Range(r, 0f, 360f), Range(r, 0.8f, 1.2f), 0f);
                placed++;
            }
        }

        /// <summary>Mud along the river, lying on the slope of the bank. Own random stream and id range, like the grass.</summary>
        private static void MudBanks(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 14));
            float size = s.chunkSize, half = s.riverHalfWidth, spacing = s.mudSpacing * s.mudSpacing;
            int id = 3000000;
            var placed = new List<Vector2>();

            // the bank is a thin strip, so most random points miss it
            for (int i = 0; i < s.mudPerChunk * 80 && placed.Count < s.mudPerChunk; i++)
            {
                float x = d.origin.x + Range(r, 1f, size - 1f), z = d.origin.z + Range(r, 1f, size - 1f);
                float rd = d.RiverDistanceAt(x, z) - half, h = d.HeightAt(x, z);
                if (rd < s.mudBankDistance.x || rd > s.mudBankDistance.y) continue;
                if (h < s.waterLevel + 0.05f || h > s.waterLevel + s.mudMaxHeight || d.SlopeAt(x, z) > s.mudMaxSlope) continue;
                var p = new Vector2(x, z);
                if (placed.Exists(q => (q - p).sqrMagnitude < spacing)) continue;
                placed.Add(p);

                const float e = 0.5f;
                var normal = new Vector3(d.HeightAt(x - e, z) - d.HeightAt(x + e, z), 2f * e,
                    d.HeightAt(x, z - e) - d.HeightAt(x, z + e)).normalized;
                float yaw = Range(r, 0f, 360f);
                var local = Quaternion.Euler(0f, -yaw, 0f) * normal;
                d.objects.Add(new GroundObject
                {
                    kind = GroundObjectKind.Mud, id = id++, position = new Vector3(x, h, z), yaw = yaw,
                    scale = Range(r, 0.75f, 1.2f),
                    tiltX = Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg, tiltZ = -Mathf.Asin(local.x) * Mathf.Rad2Deg,
                });
            }
        }

        /// <summary>
        /// Tall grass in open ground, a few tufts together, and some within sight of the start. It has its own random
        /// stream and id range and comes after everything else, so worlds saved before it keep their object ids.
        /// </summary>
        /// <summary>
        /// Trees blown down in the forest, lying on the ground from their roots. Own random stream and id range,
        /// so older worlds keep their object ids (and get the new fallen trees too).
        /// </summary>
        private static void FallenTrees(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            if (s.fallenTreesPerChunk <= 0f) return;
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 23));
            // a fraction per chunk: e.g. 0.6 means a fallen tree in about 3 chunks of 5
            int count = (int)s.fallenTreesPerChunk + (r.NextDouble() < s.fallenTreesPerChunk % 1f ? 1 : 0);
            float size = s.chunkSize, half = s.riverHalfWidth;
            int id = 5000000;
            for (int i = 0, placed = 0; i < count * 30 && placed < count; i++)
            {
                float x = d.origin.x + Range(r, 4f, size - 4f), z = d.origin.z + Range(r, 4f, size - 4f);
                if (noise.Forest(x, z) < 0.1f || d.RiverDistanceAt(x, z) < half + 6f || d.SlopeAt(x, z) > 12f) continue;
                if (d.HeightAt(x, z) < s.waterLevel + 0.5f) continue;
                d.objects.Add(new GroundObject
                {
                    kind = GroundObjectKind.FallenTree, variant = r.Next(64), id = id++,
                    position = new Vector3(x, d.HeightAt(x, z) + 0.1f, z),
                    yaw = Range(r, 0f, 360f), tiltX = Range(r, 84f, 88f), tiltZ = 0f, scale = Range(r, 0.7f, 1f),
                });
                placed++;
            }
        }

        /// <summary>
        /// Nettle on the river banks, a few patches per chunk, with its own random stream and id range
        /// (like tall grass), so older worlds keep their object ids.
        /// </summary>
        private static void Nettle(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            if (s.nettlePatchesPerChunk <= 0) return;
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 17));
            float size = s.chunkSize, half = s.riverHalfWidth, spacing = s.mudSpacing * s.mudSpacing;
            int id = 4000000;
            var placed = new List<Vector2>();
            for (int i = 0; i < s.nettlePatchesPerChunk * 80 && placed.Count < s.nettlePatchesPerChunk; i++)
            {
                float x = d.origin.x + Range(r, 1f, size - 1f), z = d.origin.z + Range(r, 1f, size - 1f);
                float rd = d.RiverDistanceAt(x, z) - half, h = d.HeightAt(x, z);
                if (rd < s.mudBankDistance.x || rd > s.mudBankDistance.y) continue;
                if (h < s.waterLevel + 0.05f || h > s.waterLevel + s.mudMaxHeight || d.SlopeAt(x, z) > s.mudMaxSlope) continue;
                var p = new Vector2(x, z);
                if (placed.Exists(q => (q - p).sqrMagnitude < spacing)) continue;
                placed.Add(p);
                d.objects.Add(new GroundObject
                {
                    kind = GroundObjectKind.Nettle, id = id++, position = new Vector3(x, h, z),
                    yaw = Range(r, 0f, 360f), scale = Range(r, 0.9f, 1.1f),
                });
            }
        }

        private static void TallGrass(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 13));
            float size = s.chunkSize;
            int id = 2000000;

            void Patch(float x, float z)
            {
                int n = r.Next(s.tallGrassPerPatch.x, s.tallGrassPerPatch.y + 1);
                for (int i = 0; i < n; i++)
                {
                    float angle = Range(r, 0f, Mathf.PI * 2f), dist = Mathf.Sqrt(Next(r)) * s.tallGrassPatchRadius;
                    float px = x + Mathf.Cos(angle) * dist, pz = z + Mathf.Sin(angle) * dist;
                    if (px < d.origin.x + 0.5f || px > d.origin.x + size - 0.5f || pz < d.origin.z + 0.5f || pz > d.origin.z + size - 0.5f) continue;
                    if (d.HeightAt(px, pz) <= s.waterLevel + 0.25f || d.SlopeAt(px, pz) > s.tallGrassMaxSlope) continue;
                    d.objects.Add(new GroundObject
                    {
                        kind = GroundObjectKind.TallGrass, id = id++, position = new Vector3(px, d.HeightAt(px, pz), pz),
                        yaw = Range(r, 0f, 360f), scale = Range(r, 0.8f, 1.15f),
                    });
                }
            }

            for (int i = 0, placed = 0; i < s.tallGrassPatchesPerChunk * 8 && placed < s.tallGrassPatchesPerChunk; i++)
            {
                float x = d.origin.x + Range(r, 1f, size - 1f), z = d.origin.z + Range(r, 1f, size - 1f);
                if (noise.Forest(x, z) > s.tallGrassMaxForest || d.HeightAt(x, z) <= s.waterLevel + 0.25f) continue;
                Patch(x, z);
                placed++;
            }

            Vector3 sp = ctx.spawn;
            if (s.tallGrassPatchesPerChunk <= 0 || sp.x < d.origin.x || sp.x >= d.origin.x + size || sp.z < d.origin.z || sp.z >= d.origin.z + size) return;
            var fwd = new Vector2(ctx.spawnToWater.x, ctx.spawnToWater.z);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector2.up;
            fwd.Normalize();
            var side = new Vector2(fwd.y, -fwd.x);
            var at = new Vector2(sp.x, sp.z) + fwd * 5f - side * 6f;
            Patch(at.x, at.y);
        }

        /// <summary>Within sight of the start: enough for a first fire and a sharp stone.</summary>
        private static void StarterKit(WorldGenSettings s, ChunkGenContext ctx, ChunkData d, System.Random r)
        {
            int id = 1000000; // starter items get their own ids so they never clash with the normal scatter
            float size = s.chunkSize;
            Vector3 sp = ctx.spawn;
            if (sp.x < d.origin.x || sp.x >= d.origin.x + size || sp.z < d.origin.z || sp.z >= d.origin.z + size) return;

            var fwd = new Vector2(ctx.spawnToWater.x, ctx.spawnToWater.z);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector2.up;
            fwd.Normalize();
            var side = new Vector2(fwd.y, -fwd.x);
            var start = new Vector2(sp.x, sp.z);

            void Put(GroundObjectKind kind, Vector2 p, float lift, float yaw, float scale)
            {
                p.x = Mathf.Clamp(p.x, d.origin.x + 0.5f, d.origin.x + size - 0.5f);
                p.y = Mathf.Clamp(p.y, d.origin.z + 0.5f, d.origin.z + size - 0.5f);
                if (d.HeightAt(p.x, p.y) < s.waterLevel + 0.25f) return;
                d.objects.Add(new GroundObject
                {
                    kind = kind, id = id++, position = new Vector3(p.x, d.HeightAt(p.x, p.y) + lift, p.y),
                    yaw = yaw, scale = scale,
                });
            }

            for (int i = 0; i < 4; i++)
                Put(GroundObjectKind.Stick, start + fwd * Range(r, 3f, 8f) + side * Range(r, -6f, 6f), 0.03f, Range(r, 0f, 360f), 1f);
            for (int i = 0; i < 7; i++)
                Put(GroundObjectKind.Stone, start + fwd * Range(r, 6f, 11f) + side * Range(r, -8f, 8f), 0.05f, Range(r, 0f, 360f), s.stoneScale.y);
            Put(GroundObjectKind.Bush, start + fwd * 6f + side * 9f, 0f, 30f, 1.1f);
            Put(GroundObjectKind.Deadwood, start - fwd * 2f - side * 8f, 0f, 80f, 1f);
        }
    }
}
