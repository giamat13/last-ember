using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Builds the data of one terrain chunk from the world noise and the biome map: heights, ground layers, grass, trees
    /// and things on the ground. Every biome brings its own land shape, ground, trees and scatter (see BiomeDefinition).
    /// Pure C#: safe to run on a worker thread. The same seed and chunk always give the same result.
    /// </summary>
    public static class WorldChunkGenerator
    {
        private const int Grass = 0, Dirt = 1, Rock = 2, Gravel = 3;
        /// <summary>Biome samples per chunk side (every 8 m on a 128 m chunk).</summary>
        private const int BiomeRes = 17;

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

            if (HotSprings.TryGet(noise, s, cx, cz, out var spring)) d.hotSpring = spring;
            if (!noise.Valleys.TryAt((cx + 0.5f) * size, (cz + 0.5f) * size, out _, out _) && Caves.TryGet(noise, s, cx, cz, out var cave, out var caveYaw)) { d.cave = cave; d.caveYaw = caveYaw; }
            Heights(noise, s, d);
            BiomeShares(noise, s, d);
            Splat(noise, s, d, s.alphamapResolution, 0.5f / s.alphamapResolution * s.chunkSize, s.chunkSize / s.alphamapResolution);
            Details(noise, s, d);
            Trees(noise, s, ctx, d);
            Objects(noise, s, ctx, d);
            if (d.hotSpring.HasValue) ClearSpring(s, d, d.hotSpring.Value);
            if (d.cave.HasValue) ClearCave(s, d);
            return d;
        }

        /// <summary>
        /// The same land in less detail, for what is seen from afar: any square of the world with res samples a side.
        /// Only its shape, its ground and its biomes (no springs and caves).
        /// </summary>
        public static ChunkData Sketch(WorldNoise noise, WorldGenSettings s, Vector3 origin, float size, int res)
        {
            var d = new ChunkData { origin = origin, res = res, spacing = size / (res - 1) };
            Heights(noise, s, d);
            BiomeShares(noise, s, d);
            Splat(noise, s, d, res, 0f, d.spacing);
            return d;
        }

        /// <summary>The trees of a chunk without building it. A few may differ from the real ones (coarser ground).</summary>
        public static TreeInstance[] TreesFromAfar(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, int cx, int cz)
        {
            var d = new ChunkData { cx = cx, cz = cz, origin = new Vector3(cx * s.chunkSize, 0f, cz * s.chunkSize), res = BiomeRes, spacing = s.chunkSize / (BiomeRes - 1) };
            Heights(noise, s, d);
            BiomeShares(noise, s, d);
            Trees(noise, s, ctx, d);
            return d.trees;
        }

        /// <summary>Nothing grows or lies in the spring's pool or on its rim stones.</summary>
        private static void ClearSpring(WorldGenSettings s, ChunkData d, Vector3 c)
        {
            float r = s.hotSpringRadius + 1.5f, size = s.chunkSize;
            bool In(float x, float z) => (x - c.x) * (x - c.x) + (z - c.z) * (z - c.z) < r * r;
            d.objects.RemoveAll(o => In(o.position.x, o.position.z));
            if (d.trees != null)
                d.trees = System.Array.FindAll(d.trees, t => !In(d.origin.x + t.position.x * size, d.origin.z + t.position.z * size));
        }

        /// <summary>The terrain's hole at the cave mouth, and nothing growing or lying in front of it.</summary>
        private static void ClearCave(WorldGenSettings s, ChunkData d)
        {
            Vector3 c = d.cave.Value;
            float size = s.chunkSize;
            int cells = d.res - 1;
            d.holes = new bool[cells, cells];
            for (int z = 0; z < cells; z++)
                for (int x = 0; x < cells; x++)
                    d.holes[z, x] = !Caves.IsHole(s, c, d.caveYaw, d.origin.x + (x + 0.5f) * d.spacing, d.origin.z + (z + 0.5f) * d.spacing);
            bool In(float x, float z) => Caves.KeepClear(s, c, d.caveYaw, x, z);
            d.objects.RemoveAll(o => In(o.position.x, o.position.z));
            if (d.trees != null)
                d.trees = System.Array.FindAll(d.trees, t => !In(d.origin.x + t.position.x * size, d.origin.z + t.position.z * size));
            int dr = s.detailResolution;
            for (int y = 0; y < dr; y++)
                for (int x = 0; x < dr; x++)
                    if (In(d.origin.x + (x + 0.5f) / dr * size, d.origin.z + (y + 0.5f) / dr * size))
                        foreach (var layer in d.details) if (layer != null) layer[y, x] = 0;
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

        private static bool Near(Vector3 p, float x, float z, float r)
        {
            float dx = p.x - x, dz = p.z - z;
            return dx * dx + dz * dz < r * r;
        }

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
                    if (d.hotSpring.HasValue) h = HotSprings.Dig(s, d.hotSpring.Value, wx, wz, h);
                    if (d.cave.HasValue) h = Caves.Shape(s, d.cave.Value, d.caveYaw, wx, wz, h);
                    d.heightsExt[z, x] = h;
                    d.riverExt[z, x] = rd;
                    if (rd < s.riverHalfWidth + s.riverFlowFade && h < s.waterLevel)
                    {
                        var f = noise.RiverFlow(wx, wz, h);
                        if (f.sqrMagnitude > 0f)
                        {
                            if (d.flowXExt == null) { d.flowXExt = new float[ext, ext]; d.flowZExt = new float[ext, ext]; }
                            d.flowXExt[z, x] = f.x; d.flowZExt[z, x] = f.y;
                        }
                    }
                    if (x >= 1 && x <= res && z >= 1 && z <= res)
                    {
                        d.heights01[z - 1, x - 1] = h / s.terrainHeight;
                        if (h < d.minHeight) d.minHeight = h;
                        if (h > d.maxHeight) d.maxHeight = h;
                    }
                }
        }

        // ---------- Biomes ----------

        private static void BiomeShares(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            d.biomeRes = BiomeRes;
            d.biomes = new float[BiomeRes, BiomeRes, BiomeMap.Count];
            d.defs = new BiomeDefinition[BiomeMap.Count];
            for (int b = 0; b < BiomeMap.Count; b++) d.defs[b] = noise.Biomes.Get((Biome)b);
            var w = new float[BiomeMap.Count];
            float step = d.spacing * (d.res - 1) / (BiomeRes - 1), reach = noise.RiverBiomeReach;
            for (int z = 0; z < BiomeRes; z++)
                for (int x = 0; x < BiomeRes; x++)
                {
                    float wx = d.origin.x + x * step, wz = d.origin.z + z * step;
                    noise.Biomes.LandWeights(wx, wz, s.edgeBlend, w);
                    // the river biome follows the water, softly over a few metres
                    float river = 1f - WorldNoise.SmoothStep(reach - 3f, reach + 3f, d.RiverDistanceAt(wx, wz));
                    for (int b = 0; b < BiomeMap.Count; b++) d.biomes[z, x, b] = w[b] * (1f - river);
                    d.biomes[z, x, (int)Biome.River] += river;
                }
        }

        // ---------- Ground layers ----------

        /// <param name="ar">Samples per side, the first one <paramref name="first"/> metres in, then every <paramref name="step"/> metres.</param>
        private static void Splat(WorldNoise noise, WorldGenSettings s, ChunkData d, int ar, float first, float step)
        {
            d.alpha = new float[ar, ar, 4];
            d.snowCatch = new float[ar, ar];
            d.land = new Color32[ar * ar];
            float springR = s.hotSpringRadius + 4f;
            float half = s.riverHalfWidth, water = s.waterLevel;
            for (int y = 0; y < ar; y++)
                for (int x = 0; x < ar; x++)
                {
                    float wx = d.origin.x + first + x * step, wz = d.origin.z + first + y * step;
                    float h = d.HeightAt(wx, wz);
                    float slope = d.SlopeAt(wx, wz);
                    float rd = d.RiverDistanceAt(wx, wz);

                    // the biome's own ground, broken into patches...
                    float grass = d.Biome(wx, wz, b => b.grass), dirt = d.Biome(wx, wz, b => b.dirt);
                    float gravel = d.Biome(wx, wz, b => b.gravel), rock = d.Biome(wx, wz, b => b.rock);
                    dirt *= 0.4f + 1.2f * WorldNoise.SmoothStep(-0.2f, 0.4f, noise.Dirt(wx, wz));
                    gravel *= 0.4f + 1.2f * WorldNoise.SmoothStep(0.4f, -0.2f, noise.Dirt(wx + 91f, wz - 57f));
                    float sum = grass + dirt + gravel + rock;
                    if (sum <= 0.0001f) { grass = 1f; sum = 1f; }
                    float g = grass / sum, di = dirt / sum, gr = gravel / sum, ro = rock / sum;

                    // ...then rock on steep and high ground, gravel at the water, bare earth on slopes
                    float steep = WorldNoise.SmoothStep(s.rockSlopeDegrees - 6f, s.rockSlopeDegrees + 6f, slope)
                                  + WorldNoise.SmoothStep(water + 70f, water + 100f, h) * 0.7f;
                    float stillShore = 1f - WorldNoise.SmoothStep(water + 0.2f, water + 1.2f, h);
                    float shoreGravel = d.Biome(wx, wz, b => b.shoreGravel);
                    float shore = Mathf.Max(stillShore * shoreGravel, 1f - WorldNoise.SmoothStep(half + 1f, half + 4.5f, rd));
                    di += stillShore * (1f - shoreGravel) * 0.35f; // wet mud between the tussocks
                    float bare = WorldNoise.SmoothStep(s.dirtSlopeDegrees - 4f, s.dirtSlopeDegrees + 6f, slope) * 0.6f;
                    ro = Mathf.Clamp01(ro + steep);
                    if (d.cave.HasValue) ro = Mathf.Max(ro, Caves.Rockiness(s, d.cave.Value, d.caveYaw, wx, wz));
                    gr = Mathf.Lerp(gr, 1f, shore) * (1f - ro);
                    di = Mathf.Clamp01(di + bare) * (1f - ro) * (1f - shore);
                    g = Mathf.Max(0f, g * (1f - ro) * (1f - shore) * (1f - bare));
                    sum = g + di + ro + gr;
                    if (sum <= 0.0001f) { g = 1f; sum = 1f; }
                    d.alpha[y, x, Grass] = g / sum;
                    d.alpha[y, x, Dirt] = di / sum;
                    d.alpha[y, x, Rock] = ro / sum;
                    d.alpha[y, x, Gravel] = gr / sum;

                    // snow slides off steep ground and lies in drifts; the warm spring melts it around its pool
                    float flat = 1f - WorldNoise.SmoothStep(s.rockSlopeDegrees - 10f, s.rockSlopeDegrees + 8f, slope);
                    float drift = WorldNoise.SmoothStep(-0.4f, 0.4f, noise.Dirt(wx + 311f, wz - 173f));
                    float warm = 1f;
                    if (d.hotSpring.HasValue)
                    {
                        var c = d.hotSpring.Value;
                        float dist = Mathf.Sqrt((wx - c.x) * (wx - c.x) + (wz - c.z) * (wz - c.z));
                        warm = WorldNoise.SmoothStep(springR * 0.6f, springR * 1.4f, dist);
                    }
                    d.snowCatch[y, x] = flat * (0.7f + 0.3f * drift) * warm;

                    float forest = WorldNoise.SmoothStep(0.15f, 0.5f, TreeChance(noise, s, d, wx, wz));
                    float wet = Mathf.Max(1f - WorldNoise.SmoothStep(water + 0.1f, water + 1.1f, h), d.Biome(wx, wz, b => b.flatten) * 0.5f);
                    d.land[y * ar + x] = new Color(forest, wet, d.Biome(wx, wz, b => b.Dryness), d.snowCatch[y, x]);
                }
        }

        /// <summary>
        /// The ground layers with snow laid over them, written to <paramref name="into"/>. The gravel goes under the
        /// snow and its layer slot shows snow (a fifth layer would draw the whole terrain twice).
        /// </summary>
        /// <param name="cover">0..1 how white flat open ground is (see Weather.GroundCover).</param>
        public static void Snowed(float[,,] alpha, float[,] snowCatch, float cover, float[,,] into)
        {
            int h = alpha.GetLength(0), w = alpha.GetLength(1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float c = snowCatch[y, x];
                    float from = (1f - c) * 0.8f; // ground that holds less turns white later, and never fully
                    float snow = WorldNoise.SmoothStep(from, from + 0.2f, cover) * Mathf.Lerp(0.35f, 1f, c);
                    float keep = 1f - snow;
                    into[y, x, Grass] = alpha[y, x, Grass] * keep;
                    into[y, x, Dirt] = (alpha[y, x, Dirt] + alpha[y, x, Gravel]) * keep;
                    into[y, x, Rock] = alpha[y, x, Rock] * keep;
                    into[y, x, Gravel] = snow;
                }
        }

        // ---------- Grass ----------

        private static void Details(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            int dr = s.detailResolution, ar = s.alphamapResolution;
            d.details = new int[BiomeMap.Count + s.wildPlants.Length][,];
            void Put(int layer, int y, int x, int n) => (d.details[layer] ??= new int[dr, dr])[y, x] = n;   // most kinds do not grow here at all
            float size = s.chunkSize;
            for (int y = 0; y < dr; y++)
                for (int x = 0; x < dr; x++)
                {
                    float g = d.alpha[Mathf.Min(ar - 1, y * ar / dr), Mathf.Min(ar - 1, x * ar / dr), Grass];
                    if (g < 0.4f) continue;
                    float wx = d.origin.x + (x + 0.5f) / dr * size, wz = d.origin.z + (y + 0.5f) / dr * size;
                    WildPlants(noise, s, d, x, y, wx, wz, g, Put);
                    float n = noise.GrassPatch(wx, wz) * d.Biome(wx, wz, b => b.grassDensity);
                    // the cell's tufts belong to one biome, picked by its share: borders blend tuft by tuft
                    uint h = (uint)Hash(noise.Seed, d.cx * dr + x, d.cz * dr + y, 9);
                    int count = (int)(Mathf.Clamp01(n) * s.maxGrassPerCell * g + (h >> 16) / 65536f);
                    if (count == 0) continue;
                    Put(d.PickBiome(wx, wz, (h & 0xFFFF) / 65536f), y, x, count);
                }
        }

        /// <summary>Ferns, herbs and dwarf shrubs, in patches where the ground suits them.</summary>
        private static void WildPlants(WorldNoise noise, WorldGenSettings s, ChunkData d, int x, int y, float wx, float wz, float grass, System.Action<int, int, int, int> put)
        {
            int dr = s.detailResolution, ar = s.alphamapResolution;
            Color land = d.land[Mathf.Min(ar - 1, y * ar / dr) * ar + Mathf.Min(ar - 1, x * ar / dr)];
            float cell = s.chunkSize / dr;
            for (int i = 0; i < s.wildPlants.Length; i++)
            {
                var p = s.wildPlants[i];
                float likes = p.Likes(land.r, land.g, land.b);
                if (likes <= 0f) continue;
                float patch = WorldNoise.SmoothStep(p.rarity - 0.1f, p.rarity + 0.15f, noise.Dirt((wx + 733f * (i + 1)) / p.patchSize, (wz - 419f * (i + 1)) / p.patchSize));
                float want = p.perSquareMetre * cell * cell * likes * patch * grass;
                float luck = ((uint)Hash(noise.Seed, d.cx * dr + x, d.cz * dr + y, 40 + i) & 0xFFFF) / 65536f;
                if (want + luck >= 1f) put(BiomeMap.Count + i, y, x, (int)(want + luck));
            }
        }

        // ---------- Trees ----------

        /// <summary>Chance (0..1) of a tree on a tree spot: the biome's density inside its groves, none above the tree line.</summary>
        public static float TreeChance(WorldNoise noise, WorldGenSettings s, ChunkData d, float wx, float wz)
        {
            float grove = noise.Grove(wx, wz);
            float p = d.Biome(wx, wz, b => b.treeDensity * (b.groveThreshold <= -1f ? 1f
                : WorldNoise.SmoothStep(b.groveThreshold - 0.06f, b.groveThreshold + 0.06f, grove)));
            float treeLine = s.waterLevel + s.treeLine;
            return p * (1f - WorldNoise.SmoothStep(treeLine - 25f, treeLine, d.HeightAt(wx, wz)));
        }

        private static void Trees(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            var list = new List<TreeInstance>();
            float size = s.chunkSize, cell = Mathf.Max(2f, s.treeMinSpacing * 1.4f);
            float water = s.waterLevel, half = s.riverHalfWidth;
            int gx0 = (int)Math.Floor(d.origin.x / cell), gz0 = (int)Math.Floor(d.origin.z / cell);
            int gx1 = (int)Math.Floor((d.origin.x + size) / cell), gz1 = (int)Math.Floor((d.origin.z + size) / cell);
            int kinds = Math.Max(1, ctx.treeKinds);

            for (int gz = gz0; gz <= gz1; gz++)
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    var r = new System.Random(Hash(noise.Seed, gx, gz, 7));
                    float wx = (gx + Range(r, 0.15f, 0.85f)) * cell, wz = (gz + Range(r, 0.15f, 0.85f)) * cell;
                    // Each cell belongs to the chunk its tree stands in, so chunk edges join without gaps or doubles.
                    if (wx < d.origin.x || wx >= d.origin.x + size || wz < d.origin.z || wz >= d.origin.z + size) continue;

                    float h = d.HeightAt(wx, wz);
                    if (h < water + 0.6f) continue;
                    if (d.RiverDistanceAt(wx, wz) < half + 4f) continue;
                    if (d.SlopeAt(wx, wz) > 32f) continue;
                    if (Near(ctx.spawn, wx, wz, ctx.clearRadius)) continue;
                    if (Next(r) > TreeChance(noise, s, d, wx, wz)) continue;

                    var biome = d.defs[(int)d.MainBiome(wx, wz)];
                    // species mix blended over the border, so forests change gradually
                    var sp = new Vector3(d.Biome(wx, wz, b => b.treeSpecies.x), d.Biome(wx, wz, b => b.treeSpecies.y), d.Biome(wx, wz, b => b.treeSpecies.z));
                    float pick = Next(r) * Mathf.Max(0.001f, sp.x + sp.y + sp.z);
                    int species = pick < sp.x ? 0 : pick < sp.x + sp.y ? 1 : 2;
                    int proto = (species + (Next(r) < 0.5f ? 0 : 3)) % kinds;
                    float sc = Range(r, biome.treeScale.x, biome.treeScale.y);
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
                }

            // Over the budget: thin evenly over the whole chunk (never cut off one side).
            if (list.Count > s.maxTreesPerChunk)
            {
                var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 8));
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = r.Next(i + 1);
                    (list[i], list[j]) = (list[j], list[i]);
                }
                list.RemoveRange(s.maxTreesPerChunk, list.Count - s.maxTreesPerChunk);
            }
            d.trees = list.ToArray();
            PlantWillows(noise.Seed, s, ctx, d);
        }

        public const int FirstWillow = 6;

        /// <summary>Birches by the river become willows (#33). Same place, order and trunk, so saves of older worlds still fit.</summary>
        private static void PlantWillows(int seed, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            if (ctx.treeKinds < FirstWillow + 2) return;
            for (int i = 0; i < d.trees.Length; i++)
            {
                var t = d.trees[i];
                if (t.prototypeIndex % 3 != 2) continue;
                float wx = d.origin.x + t.position.x * s.chunkSize, wz = d.origin.z + t.position.z * s.chunkSize;
                if (d.RiverDistanceAt(wx, wz) > s.riverHalfWidth + s.willowReach) continue;
                var r = new System.Random(Hash(seed, Mathf.RoundToInt(wx * 10f), Mathf.RoundToInt(wz * 10f), 33));
                if (Next(r) >= s.willowShare) continue;
                t.prototypeIndex = FirstWillow + t.prototypeIndex / 3;
                d.trees[i] = t;
            }
        }

        // ---------- Things on the ground ----------

        /// <summary>Average of a biome value over the chunk (and its highest value).</summary>
        private static float ChunkAverage(ChunkData d, Func<BiomeDefinition, float> value, out float max)
        {
            float step = (d.spacing * (d.res - 1)) / (d.biomeRes - 1), sum = 0f;
            int n = 0;
            max = 0f;
            for (int z = 0; z < d.biomeRes; z += 2)
                for (int x = 0; x < d.biomeRes; x += 2)
                {
                    float m = d.Biome(d.origin.x + x * step, d.origin.z + z * step, value);
                    sum += m; n++;
                    if (m > max) max = m;
                }
            return sum / n;
        }

        /// <summary>
        /// Puts down about baseCount x the biome multiplier (averaged over the chunk) of one kind, more where the
        /// multiplier is high. Each kind has its own random stream and id range, so adding a kind never moves the others.
        /// </summary>
        private static void Scatter(WorldNoise noise, WorldGenSettings s, ChunkData d, int salt, int firstId, float baseCount,
            Func<BiomeDefinition, float> multiplier, Func<System.Random, Vector2, GroundObject?> make, int triesPerItem = 12)
        {
            if (baseCount <= 0f) return;
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, salt));
            float size = s.chunkSize;
            float want = baseCount * ChunkAverage(d, multiplier, out float max);
            if (max <= 0f) return;
            int count = (int)want + (Next(r) < want % 1f ? 1 : 0);
            int id = firstId;
            for (int i = 0, placed = 0; i < count * triesPerItem && placed < count; i++)
            {
                var p = new Vector2(d.origin.x + Range(r, 1f, size - 1f), d.origin.z + Range(r, 1f, size - 1f));
                if (Next(r) * max > d.Biome(p.x, p.y, multiplier)) continue;
                var o = make(r, p);
                if (o == null) continue;
                var g = o.Value;
                g.id = id++;
                d.objects.Add(g);
                placed++;
            }
        }

        private static void Objects(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            float water = s.waterLevel, half = s.riverHalfWidth;
            bool Dry(float x, float z) => d.HeightAt(x, z) > water + 0.25f;
            GroundObject On(GroundObjectKind kind, int variant, float x, float z, float lift, float yaw, float scale, float tiltX = 0f, float tiltZ = 0f) =>
                new GroundObject { kind = kind, variant = variant, position = new Vector3(x, d.HeightAt(x, z) + lift, z), yaw = yaw, scale = scale, tiltX = tiltX, tiltZ = tiltZ };

            // Boulders on slopes, smaller ones on the flat; the smallest kind can be carried off as a stone.
            Scatter(noise, s, d, 11, 0, s.rocksPerChunk, b => b.rocks, (r, p) =>
            {
                if (!Dry(p.x, p.y) || Near(ctx.spawn, p.x, p.y, 6f)) return null;
                bool slope = d.SlopeAt(p.x, p.y) > 14f;
                if (!slope && Next(r) > 0.35f) return null;
                float sc = slope ? Range(r, 0.8f, 3.6f) : Range(r, 0.35f, 1.4f);
                int variant = r.Next(Math.Max(1, ctx.rockKinds));
                bool loose = variant == ctx.pickableRockVariant;
                if (loose) sc = Range(r, s.pickableRockScale.x, s.pickableRockScale.y);
                // Big rocks sit sunk into the ground; one that can be lifted lies on top, where it is seen.
                return On(GroundObjectKind.Rock, variant, p.x, p.y, loose ? 0f : -0.2f * sc, Range(r, 0f, 360f), sc, Range(r, -8f, 8f), Range(r, -8f, 8f));
            }, 8);

            if (ctx.pickableRockVariant >= 0)
                Scatter(noise, s, d, 12, 100000, s.smallRocksPerChunk, b => b.smallRocks, (r, p) =>
                {
                    if (!Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 35f) return null;
                    return On(GroundObjectKind.Rock, ctx.pickableRockVariant, p.x, p.y, 0f, Range(r, 0f, 360f),
                        Range(r, s.pickableRockScale.x, s.pickableRockScale.y), Range(r, -8f, 8f), Range(r, -8f, 8f));
                }, 6);

            // Berry bushes and hazel on dry, fairly flat ground.
            GroundObject? Shrub(System.Random r, Vector2 p, GroundObjectKind kind)
            {
                if (d.RiverDistanceAt(p.x, p.y) < half + 3f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 18f) return null;
                return On(kind, 0, p.x, p.y, 0f, Range(r, 0f, 360f), Range(r, 0.8f, 1.2f));
            }
            Scatter(noise, s, d, 15, 200000, s.bushesPerChunk, b => b.berryBushes, (r, p) => Shrub(r, p, GroundObjectKind.Bush));
            Scatter(noise, s, d, 16, 300000, s.hazelnutsPerChunk, b => b.hazelnuts, (r, p) => Shrub(r, p, GroundObjectKind.Hazelnut));

            // Wild fruit: trees and shrubs on dry, fairly flat ground. Each kind has its own stream and id range.
            for (int k = 0; k < FruitKinds.Count; k++)
            {
                int kind = k;
                bool tree = FruitKinds.IsTree(kind);
                Scatter(noise, s, d, 40 + kind, 7000000 + kind * 100000, tree ? s.fruitTreesPerChunk : s.fruitShrubsPerChunk,
                    b => FruitKinds.Biome(b, kind), (r, p) =>
                    {
                        if (d.RiverDistanceAt(p.x, p.y) < half + 3f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 18f || Near(ctx.spawn, p.x, p.y, 6f)) return null;
                        return On(GroundObjectKind.FruitPlant, kind, p.x, p.y, 0f, Range(r, 0f, 360f), Range(r, 0.85f, 1.15f));
                    });
            }

            // Flowers to pick: yarrow and mountain avens on dry ground, marsh marigold just above still water.
            GroundObject? Flower(System.Random r, Vector2 p, int kind)
            {
                float h = d.HeightAt(p.x, p.y);
                bool wet = kind == 2;
                if (d.RiverDistanceAt(p.x, p.y) < half + 3f || d.SlopeAt(p.x, p.y) > 25f) return null;
                if (wet ? h < water + 0.05f || h > water + s.marigoldMaxAboveWater : !Dry(p.x, p.y)) return null;
                return On(GroundObjectKind.Flower, kind, p.x, p.y, 0f, Range(r, 0f, 360f), Range(r, 0.8f, 1.2f));
            }
            Scatter(noise, s, d, 24, 6400000, s.flowersPerChunk, b => b.yarrow, (r, p) => Flower(r, p, 0));
            Scatter(noise, s, d, 25, 6500000, s.flowersPerChunk, b => b.dryas, (r, p) => Flower(r, p, 1));
            Scatter(noise, s, d, 26, 6600000, s.flowersPerChunk, b => b.marigold, (r, p) => Flower(r, p, 2), 30);
            // fly agaric lives with the roots of birch and spruce: only where trees stand
            Scatter(noise, s, d, 27, 6700000, s.flowersPerChunk, b => b.agaric, (r, p) =>
                TreeChance(noise, s, d, p.x, p.y) < s.agaricMinTrees ? null : Flower(r, p, 3));
            // the other mushrooms: forest kinds under trees, meadow kinds out in the open grass
            for (int k = 4; k < s.flowerPrefabs.Length && k < s.flowerHabitats.Length; k++)
            {
                int kind = k;
                bool heath = s.flowerHabitats[k] == FlowerHabitat.Heath, meadow = heath || s.flowerHabitats[k] == FlowerHabitat.Meadow;
                Scatter(noise, s, d, 200 + k, 30000000 + k * 100000, heath ? s.flowersPerChunk : s.mushroomsPerChunk, b => heath ? b.heather : meadow ? b.yarrow : b.agaric, (r, p) =>
                {
                    bool trees = TreeChance(noise, s, d, p.x, p.y) >= s.agaricMinTrees;
                    return trees == meadow ? null : Flower(r, p, kind);
                });
            }

            // Dead branch piles and blown-down trees: only where trees stand.
            Scatter(noise, s, d, 18, 400000, s.deadwoodPerChunk, b => b.deadwood, (r, p) =>
            {
                if (TreeChance(noise, s, d, p.x, p.y) < 0.15f || !Dry(p.x, p.y) || d.SlopeAt(p.x, p.y) > 25f) return null;
                return On(GroundObjectKind.Deadwood, 0, p.x, p.y, 0f, Range(r, 0f, 360f), 1f);
            });
            Scatter(noise, s, d, 23, 5000000, s.fallenTreesPerChunk, b => b.fallenTrees, (r, p) =>
            {
                if (TreeChance(noise, s, d, p.x, p.y) < 0.2f || d.RiverDistanceAt(p.x, p.y) < half + 6f || d.SlopeAt(p.x, p.y) > 12f) return null;
                // lying on the ground from its roots, along yaw; the whole trunk must lie on dry land
                float yaw = Range(r, 0f, 360f), sc = Range(r, 0.7f, 1f);
                var along = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
                for (float k = 0f; k <= s.fallenTreeLength * sc; k += 3f)
                {
                    var q = p + along * k;
                    if (noise.Height(q.x, q.y) < water + 0.5f) return null;
                }
                return On(GroundObjectKind.FallenTree, r.Next(64), p.x, p.y, 0.1f, yaw, sc, Range(r, 84f, 88f));
            }, 30);

            Sticks(noise, s, d);
            Stones(noise, s, d);
            StarterKit(s, ctx, d, new System.Random(Hash(noise.Seed, d.cx, d.cz, 19)));
            TallGrass(noise, s, ctx, d);
            BankPlants(noise, s, d, 14, 3000000, GroundObjectKind.Mud, s.mudPerChunk, true);
            BankPlants(noise, s, d, 17, 4000000, GroundObjectKind.Nettle, s.nettlePatchesPerChunk, false);
            LakeBed(noise, s, ctx, d);
            Shells(noise, s, d);
        }

        /// <summary>Mussel shells just above the waterline.</summary>
        private static void Shells(WorldNoise noise, WorldGenSettings s, ChunkData d) =>
            Scatter(noise, s, d, 35, 8000000, s.shellsPerChunk, b => 1f, (r, p) =>
            {
                float h = d.HeightAt(p.x, p.y);
                if (h < s.waterLevel + 0.02f || h > s.waterLevel + 0.6f) return null;
                return new GroundObject { kind = GroundObjectKind.Shell, position = new Vector3(p.x, h + 0.01f, p.y), yaw = Range(r, 0f, 360f), scale = Range(r, 0.8f, 1.3f) };
            }, 40);

        /// <summary>Reeds in the shallows; pondweed and boulders on the lake floor.</summary>
        private static void LakeBed(WorldNoise noise, WorldGenSettings s, ChunkGenContext ctx, ChunkData d)
        {
            if (d.minHeight > s.waterLevel + s.reedDepth.x) return;
            float half = s.riverHalfWidth;
            float Depth(Vector2 p) => s.waterLevel - d.HeightAt(p.x, p.y);
            bool InLake(Vector2 p) => d.RiverDistanceAt(p.x, p.y) > half + 2f; // still water only, not the river's current
            GroundObject Put(GroundObjectKind kind, int variant, Vector2 p, float lift, float yaw, float scale, float tiltX = 0f, float tiltZ = 0f) =>
                new GroundObject { kind = kind, variant = variant, position = new Vector3(p.x, d.HeightAt(p.x, p.y) + lift, p.y), yaw = yaw, scale = scale, tiltX = tiltX, tiltZ = tiltZ };

            Scatter(noise, s, d, 31, 6000000, s.reedsPerChunk, b => b.reeds, (r, p) =>
            {
                float dep = Depth(p);
                if (dep < s.reedDepth.x || dep > s.reedDepth.y || !InLake(p)) return null;
                return Put(GroundObjectKind.Reeds, 0, p, -0.05f, Range(r, 0f, 360f), Range(r, 0.75f, 1.2f), Range(r, -4f, 4f), Range(r, -4f, 4f));
            }, 60);
            Scatter(noise, s, d, 32, 6100000, s.pondweedPerChunk, b => b.waterWeed, (r, p) =>
            {
                float dep = Depth(p);
                if (dep < s.pondweedDepth.x || dep > s.pondweedDepth.y || !InLake(p)) return null;
                // never taller than the water above it
                float sc = Mathf.Min(Range(r, 0.6f, 1.4f), (dep - 0.15f) / 1.3f);
                return Put(GroundObjectKind.Pondweed, 0, p, -0.05f, Range(r, 0f, 360f), Mathf.Max(0.3f, sc));
            }, 40);
            Scatter(noise, s, d, 33, 6200000, s.lakeBedRocksPerChunk, b => b.lakeBedRocks, (r, p) =>
            {
                if (Depth(p) < 0.3f || !InLake(p)) return null;
                float sc = Range(r, 0.5f, 2.2f);
                int variant = r.Next(Math.Max(1, ctx.rockKinds));
                if (variant == ctx.pickableRockVariant) variant = (variant + 1) % Math.Max(1, ctx.rockKinds);
                return Put(GroundObjectKind.Rock, variant, p, -0.25f * sc, Range(r, 0f, 360f), sc, Range(r, -10f, 10f), Range(r, -10f, 10f));
            }, 10);
            Scatter(noise, s, d, 34, 6300000, s.cattailsPerChunk, b => b.cattails, (r, p) =>
            {
                float dep = Depth(p);
                if (dep < s.cattailDepth.x || dep > s.cattailDepth.y || !InLake(p)) return null;
                return Put(GroundObjectKind.Cattail, 0, p, -0.05f, Range(r, 0f, 360f), Range(r, 0.8f, 1.15f), Range(r, -3f, 3f), Range(r, -3f, 3f));
            }, 40);
        }

        /// <summary>Fallen branches: a few around every tree, now and then one in the open.</summary>
        private static void Sticks(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 20));
            float size = s.chunkSize;
            int id = 600000;
            void Stick(float x, float z)
            {
                x = Mathf.Clamp(x, d.origin.x + 0.3f, d.origin.x + size - 0.3f);
                z = Mathf.Clamp(z, d.origin.z + 0.3f, d.origin.z + size - 0.3f);
                if (d.HeightAt(x, z) <= s.waterLevel + 0.25f || d.SlopeAt(x, z) > 35f) return;
                d.objects.Add(new GroundObject
                {
                    kind = GroundObjectKind.Stick, id = id++, position = new Vector3(x, d.HeightAt(x, z) + 0.03f, z),
                    yaw = Range(r, 0f, 360f), scale = Range(r, s.stickScale.x, s.stickScale.y),
                });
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
            Grid(s, d, r, s.openStickCell, (x, z) => { if (Next(r) < s.openStickChance * d.Biome(x, z, b => b.sticks)) Stick(x, z); });
        }

        /// <summary>Stones: thick on river banks and shores, then as many as the biome has (more on slopes).</summary>
        private static void Stones(WorldNoise noise, WorldGenSettings s, ChunkData d)
        {
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, 21));
            float half = s.riverHalfWidth, water = s.waterLevel;
            int id = 700000;
            Grid(s, d, r, s.stoneCell, (x, z) =>
            {
                if (d.HeightAt(x, z) <= water + 0.25f) return;
                float rd = d.RiverDistanceAt(x, z);
                bool wet = (rd > half + 0.8f && rd < half + 6f) || d.HeightAt(x, z) < water + 1.2f;
                float biome = d.Biome(x, z, b => b.stones);
                bool glass = noise.Valleys.TryAt(x, z, out _, out float away) && away < s.valleyRadius + s.valleyRimWidth * 0.6f;
                float chance = wet ? s.stoneChanceWater : (d.SlopeAt(x, z) > 16f ? s.stoneChanceSlope : s.stoneChanceOpen) * biome;
                if (Next(r) >= chance) return;
                float sc = Range(r, s.stoneScale.x, s.stoneScale.y);
                d.objects.Add(new GroundObject
                {
                    // some river and mountain stones are flint; picked by place, so the stones keep their saved ids
                    kind = glass && IsObsidian(noise, s, x, z) ? GroundObjectKind.Obsidian
                        : IsFlint(noise, s, x, z, wet) ? GroundObjectKind.Flint : GroundObjectKind.Stone,
                    id = id++, position = new Vector3(x, d.HeightAt(x, z) + 0.03f * sc, z),
                    yaw = Range(r, 0f, 360f), scale = sc,
                });
            });
        }

        private static bool IsObsidian(WorldNoise noise, WorldGenSettings s, float x, float z) =>
            new System.Random(Hash(noise.Seed, Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(z * 10f), 187)).NextDouble() < s.obsidianShare;

        private static bool IsFlint(WorldNoise noise, WorldGenSettings s, float x, float z, bool wet)
        {
            float share = noise.BiomeAt(x, z) == Biome.Mountains ? s.flintShareMountain : wet ? s.flintShareWater : 0f;
            if (share <= 0f) return false;
            var r = new System.Random(Hash(noise.Seed, Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(z * 10f), 106));
            return r.NextDouble() < share;
        }

        /// <summary>One random point in every square of a grid over the chunk.</summary>
        private static void Grid(WorldGenSettings s, ChunkData d, System.Random r, float cell, Action<float, float> visit)
        {
            float size = s.chunkSize;
            int n = Mathf.Max(1, Mathf.RoundToInt(size / Mathf.Max(1f, cell)));
            float step = size / n;
            for (int gz = 0; gz < n; gz++)
                for (int gx = 0; gx < n; gx++)
                    visit(d.origin.x + (gx + Range(r, 0.05f, 0.95f)) * step, d.origin.z + (gz + Range(r, 0.05f, 0.95f)) * step);
        }

        /// <summary>Mud or nettle along the water's edge, as much as the river biome asks for.</summary>
        private static void BankPlants(WorldNoise noise, WorldGenSettings s, ChunkData d, int salt, int firstId,
            GroundObjectKind kind, int perChunk, bool lieOnSlope)
        {
            int want = Mathf.RoundToInt(perChunk * d.defs[(int)Biome.River].riverBank);
            if (want <= 0) return;
            var r = new System.Random(Hash(noise.Seed, d.cx, d.cz, salt));
            float size = s.chunkSize, half = s.riverHalfWidth, spacing = s.mudSpacing * s.mudSpacing;
            int id = firstId;
            var placed = new List<Vector2>();
            // the bank is a thin strip, so most random points miss it
            for (int i = 0; i < want * 80 && placed.Count < want; i++)
            {
                float x = d.origin.x + Range(r, 1f, size - 1f), z = d.origin.z + Range(r, 1f, size - 1f);
                float rd = d.RiverDistanceAt(x, z) - half, h = d.HeightAt(x, z);
                if (rd < s.mudBankDistance.x || rd > s.mudBankDistance.y) continue;
                if (h < s.waterLevel + 0.05f || h > s.waterLevel + s.mudMaxHeight || d.SlopeAt(x, z) > s.mudMaxSlope) continue;
                var p = new Vector2(x, z);
                if (placed.Exists(q => (q - p).sqrMagnitude < spacing)) continue;
                placed.Add(p);

                float yaw = Range(r, 0f, 360f), tiltX = 0f, tiltZ = 0f, scale;
                if (lieOnSlope)
                {
                    // mud lies on the slope of the bank
                    const float e = 0.5f;
                    var normal = new Vector3(d.HeightAt(x - e, z) - d.HeightAt(x + e, z), 2f * e,
                        d.HeightAt(x, z - e) - d.HeightAt(x, z + e)).normalized;
                    var local = Quaternion.Euler(0f, -yaw, 0f) * normal;
                    tiltX = Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg;
                    tiltZ = -Mathf.Asin(local.x) * Mathf.Rad2Deg;
                    scale = Range(r, 0.75f, 1.2f);
                }
                else scale = Range(r, 0.9f, 1.1f);
                d.objects.Add(new GroundObject
                {
                    kind = kind, id = id++, position = new Vector3(x, h, z), yaw = yaw, scale = scale, tiltX = tiltX, tiltZ = tiltZ,
                });
            }
        }

        /// <summary>Tall grass in open ground, a few tufts together, and one patch within sight of the start.</summary>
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

            // patches as the biomes ask (like Scatter, but each one is a cluster), only out of the trees
            float want = s.tallGrassPatchesPerChunk * ChunkAverage(d, b => b.tallGrass, out float max);
            if (max > 0f)
            {
                int count = (int)want + (Next(r) < want % 1f ? 1 : 0);
                for (int i = 0, placed = 0; i < count * 10 && placed < count; i++)
                {
                    float x = d.origin.x + Range(r, 1f, size - 1f), z = d.origin.z + Range(r, 1f, size - 1f);
                    if (Next(r) * max > d.Biome(x, z, b => b.tallGrass)) continue;
                    if (TreeChance(noise, s, d, x, z) > s.tallGrassMaxTrees || d.HeightAt(x, z) <= s.waterLevel + 0.25f) continue;
                    Patch(x, z);
                    placed++;
                }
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
