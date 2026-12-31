using System;
using System.Collections.Concurrent;

namespace LastEmber.World
{
    /// <summary>
    /// Where each biome lies in the endless world. The land is cut into irregular regions (a jittered grid, edges bent by noise).
    /// Each region reads its climate (temperature, moisture, elevation) and whether a river runs through it, and picks a
    /// biome that fits. Then the neighbour rules are applied: biomes that may not touch are kept apart, and biomes that
    /// must touch one of a list are replaced when they don't. The river itself is its own biome along the water.
    /// Pure C# and thread-safe (chunks are generated on worker threads).
    /// </summary>
    public sealed class BiomeMap
    {
        public const int Count = 8;

        private readonly WorldGenSettings s;
        private readonly WorldNoise noise;
        private readonly int seed;
        private readonly BiomeDefinition[] defs = new BiomeDefinition[Count];
        private readonly Perlin2 temperature, moisture, elevation, warpX, warpZ;
        private readonly ConcurrentDictionary<long, Biome> baseCache = new ConcurrentDictionary<long, Biome>();
        private readonly ConcurrentDictionary<long, Biome> ruleCache = new ConcurrentDictionary<long, Biome>();
        private readonly ConcurrentDictionary<long, Biome> finalCache = new ConcurrentDictionary<long, Biome>();
        private const int MaxCached = 60000;

        [ThreadStatic] private static float[] scratch;

        public BiomeMap(int seed, WorldGenSettings settings, WorldNoise noise)
        {
            this.seed = seed;
            s = settings;
            this.noise = noise;
            if (settings.biomes != null)
                foreach (var d in settings.biomes)
                    if (d != null) defs[(int)d.biome] = d;
            for (int i = 0; i < Count; i++)
                if (defs[i] == null) throw new InvalidOperationException($"World gen settings miss the {(Biome)i} biome.");
            var buffer = defs[(int)s.bufferBiome];
            if (buffer.cannotTouch.Length > 0 || buffer.mustTouchOneOf.Length > 0 || buffer.riverChance <= 0f)
                throw new InvalidOperationException("The buffer biome must touch anything, need nothing and allow rivers.");

            // Own random stream, so the land noise of a seed stays the same.
            var r = new Random(seed ^ 0x5bd1e995);
            temperature = new Perlin2(r.Next()); moisture = new Perlin2(r.Next()); elevation = new Perlin2(r.Next());
            warpX = new Perlin2(r.Next()); warpZ = new Perlin2(r.Next());
        }

        public BiomeDefinition Get(Biome b) => defs[(int)b];

        // ---------- Climate (0..1) ----------

        private float Unit(Perlin2 p, float x, float z, float frequency)
        {
            float v = 0.5f + 0.5f * p.Fbm(x, z, frequency, 3) * s.climateContrast;
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        /// <summary>0 = lowland, 1 = high mountains.</summary>
        public float Elevation(float x, float z) => WorldNoise.SmoothStep(0.1f, 0.9f, Unit(elevation, x + 3100f, z - 2700f, s.elevationFrequency));

        /// <summary>0 = coldest, 1 = warmest; high ground is colder.</summary>
        public float Temperature(float x, float z)
        {
            float t = Unit(temperature, x - 1200f, z + 800f, s.temperatureFrequency) - Elevation(x, z) * s.elevationCooling;
            return t < 0f ? 0f : t;
        }

        public float Moisture(float x, float z) => Unit(moisture, x + 450f, z + 9100f, s.moistureFrequency);

        // ---------- Regions ----------

        private static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        private float Hash01(int i, int j, int salt) =>
            (WorldChunkGenerator.Hash(seed, i, j, salt) & 0xFFFFFF) / (float)0x1000000;

        private void Center(int i, int j, out float x, out float z)
        {
            float c = s.biomeCellSize, jit = s.biomeCellJitter;
            x = (i + 0.5f + (Hash01(i, j, 101) - 0.5f) * jit) * c;
            z = (j + 0.5f + (Hash01(i, j, 102) - 0.5f) * jit) * c;
        }

        /// <summary>Does a river run through (or right beside) this region?</summary>
        private bool Riverside(float cx, float cz)
        {
            float reach = s.riverHalfWidth + s.riverBiomeWidth + 10f;
            if (noise.RiverDistance(cx, cz) < reach) return true;
            float c = s.biomeCellSize;
            for (int ring = 1; ring <= 2; ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = (k + ring * 0.5f) * (float)Math.PI / 4f, rad = c * 0.38f * ring;
                    if (noise.RiverDistance(cx + (float)Math.Cos(a) * rad, cz + (float)Math.Sin(a) * rad) < reach) return true;
                }
            return false;
        }

        /// <summary>The biome the region's climate picks, before neighbour rules.</summary>
        private Biome Base(int i, int j)
        {
            long key = Key(i, j);
            if (baseCache.TryGetValue(key, out var b)) return b;
            Center(i, j, out float x, out float z);
            float t = Temperature(x, z), m = Moisture(x, z), e = Elevation(x, z);
            bool river = Riverside(x, z);
            float total = 0f;
            var w = new float[Count];
            for (int k = 0; k < Count; k++)
            {
                var d = defs[k];
                if (k == (int)Biome.River || !d.Fits(t, m, e)) continue;
                w[k] = d.weight * (river ? d.riverChance : 1f);
                if (w[k] > 0f) total += w[k];
                else w[k] = 0f;
            }
            b = s.bufferBiome;
            if (total > 0f)
            {
                float pick = Hash01(i, j, 103) * total;
                for (int k = 0; k < Count; k++)
                {
                    if (w[k] <= 0f) continue;
                    b = (Biome)k;
                    pick -= w[k];
                    if (pick < 0f) break;
                }
            }
            Store(baseCache, key, b);
            return b;
        }

        private bool Conflict(Biome a, Biome b) => defs[(int)a].Forbids(b) || defs[(int)b].Forbids(a);

        private bool Outranks(int i, int j, int ni, int nj)
        {
            int p = WorldChunkGenerator.Hash(seed, i, j, 104), q = WorldChunkGenerator.Hash(seed, ni, nj, 104);
            return p != q ? p > q : Key(i, j) > Key(ni, nj);
        }

        /// <summary>
        /// "Cannot touch": of two neighbours that may not touch, the lower-ranked one becomes the buffer biome
        /// (which touches anything), so no forbidden pair is ever left.
        /// </summary>
        private Biome Ruled(int i, int j)
        {
            long key = Key(i, j);
            if (ruleCache.TryGetValue(key, out var b)) return b;
            b = Base(i, j);
            for (int dj = -1; dj <= 1 && b != s.bufferBiome; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    if (Conflict(b, Base(i + di, j + dj)) && Outranks(i + di, j + dj, i, j)) { b = s.bufferBiome; break; }
                }
            Store(ruleCache, key, b);
            return b;
        }

        /// <summary>"Must touch one of": a region without such a neighbour becomes the buffer biome.</summary>
        public Biome Region(int i, int j)
        {
            long key = Key(i, j);
            if (finalCache.TryGetValue(key, out var b)) return b;
            b = Ruled(i, j);
            var need = defs[(int)b].mustTouchOneOf;
            if (need.Length > 0)
            {
                bool met = false;
                for (int dj = -1; dj <= 1 && !met; dj++)
                    for (int di = -1; di <= 1 && !met; di++)
                        if ((di != 0 || dj != 0) && Array.IndexOf(need, Ruled(i + di, j + dj)) >= 0) met = true;
                if (!met) b = s.bufferBiome;
            }
            Store(finalCache, key, b);
            return b;
        }

        private static void Store(ConcurrentDictionary<long, Biome> cache, long key, Biome b)
        {
            // shortcut: dropping the whole cache is crude but rare (a long walk); the values are simply worked out again
            if (cache.Count > MaxCached) cache.Clear();
            cache[key] = b;
        }

        // ---------- Points ----------

        private void Warp(ref float x, ref float z)
        {
            float f = s.biomeWarpFrequency, a = s.biomeWarpAmplitude;
            float wx = warpX.Fbm(x, z, f, 2) * a, wz = warpZ.Fbm(x + 77.7f, z - 33.3f, f, 2) * a;
            x += wx; z += wz;
        }

        /// <summary>A hidden valley is tundra inside and bare mountain around, then an apron of the biome that may touch anything.</summary>
        private bool InValley(float x, float z, out Biome biome)
        {
            biome = Biome.Tundra;
            if (!noise.Valleys.TryAt(x, z, out _, out float d) || d > noise.Valleys.Reach) return false;
            if (d > s.valleyRadius) biome = d < s.valleyRadius + s.valleyRimWidth + 20f ? Biome.Mountains : s.bufferBiome;
            return true;
        }

        /// <summary>The land biome at a point (rivers ignored).</summary>
        public Biome LandBiomeAt(float x, float z)
        {
            if (InValley(x, z, out var cold)) return cold;
            Warp(ref x, ref z);
            float c = s.biomeCellSize;
            int ci = (int)Math.Floor(x / c), cj = (int)Math.Floor(z / c);
            float best = float.MaxValue; int bi = ci, bj = cj;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    Center(ci + di, cj + dj, out float px, out float pz);
                    float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                    if (d < best) { best = d; bi = ci + di; bj = cj + dj; }
                }
            return Region(bi, bj);
        }

        /// <summary>
        /// Share of each land biome at a point, soft over <paramref name="blend"/> metres from each edge (sums to 1).
        /// Rivers ignored. Returns the biome of the nearest region.
        /// </summary>
        public Biome LandWeights(float x, float z, float blend, float[] weights)
        {
            if (InValley(x, z, out var cold))
            {
                Array.Clear(weights, 0, Count);
                weights[(int)cold] = 1f;
                return cold;
            }
            Warp(ref x, ref z);
            float c = s.biomeCellSize;
            int ci = (int)Math.Floor(x / c), cj = (int)Math.Floor(z / c);
            Span<float> dist = stackalloc float[9];
            float min = float.MaxValue; int near = 0;
            for (int n = 0; n < 9; n++)
            {
                Center(ci + n % 3 - 1, cj + n / 3 - 1, out float px, out float pz);
                dist[n] = (float)Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z));
                if (dist[n] < min) { min = dist[n]; near = n; }
            }
            Array.Clear(weights, 0, Count);
            float total = 0f;
            for (int n = 0; n < 9; n++)
            {
                // half the gap between two distances is the distance to their shared edge
                float edge = (dist[n] - min) * 0.5f;
                if (edge >= blend) continue;
                float w = 1f - edge / blend;
                w *= w;
                weights[(int)Region(ci + n % 3 - 1, cj + n / 3 - 1)] += w;
                total += w;
            }
            for (int k = 0; k < Count; k++) weights[k] /= total;
            return Region(ci + near % 3 - 1, cj + near / 3 - 1);
        }

        /// <summary>A land-shape value mixed over the biomes at a point.</summary>
        public void Shape(float x, float z, out float offset, out float hills, out float ridges, out float rough, out float flatten, out float flatHeight)
        {
            var w = scratch ??= new float[Count];
            LandWeights(x, z, s.landBlend, w);
            offset = hills = ridges = rough = flatten = flatHeight = 0f;
            for (int k = 0; k < Count; k++)
            {
                if (w[k] <= 0f) continue;
                var d = defs[k];
                offset += d.heightOffset * w[k]; hills += d.hillAmplitude * w[k];
                ridges += d.ridgeAmplitude * w[k]; rough += d.roughness * w[k];
                flatten += d.flatten * w[k]; flatHeight += d.flatHeight * d.flatten * w[k];
            }
            if (flatten > 0f) flatHeight /= flatten;
        }
    }
}
