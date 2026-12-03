using System;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Seeded gradient noise. Plain C# (no Unity calls) so chunks can be generated on worker threads.
    /// </summary>
    public sealed class Perlin2
    {
        private readonly int[] p = new int[512];

        public Perlin2(int seed)
        {
            var rng = new System.Random(seed);
            var perm = new int[256];
            for (int i = 0; i < 256; i++) perm[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (perm[i], perm[j]) = (perm[j], perm[i]);
            }
            for (int i = 0; i < 512; i++) p[i] = perm[i & 255];
        }

        /// <summary>Noise in roughly [-1, 1].</summary>
        public float Noise(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float xf = x - xi, yf = y - yi;
            int X = xi & 255, Y = yi & 255;
            float u = xf * xf * xf * (xf * (xf * 6f - 15f) + 10f);
            float v = yf * yf * yf * (yf * (yf * 6f - 15f) + 10f);
            int aa = p[p[X] + Y], ab = p[p[X] + Y + 1], ba = p[p[X + 1] + Y], bb = p[p[X + 1] + Y + 1];
            float x1 = Lerp(Grad(aa, xf, yf), Grad(ba, xf - 1f, yf), u);
            float x2 = Lerp(Grad(ab, xf, yf - 1f), Grad(bb, xf - 1f, yf - 1f), u);
            return Lerp(x1, x2, v);
        }

        public float Fbm(float x, float y, float frequency, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(x * frequency, y * frequency) * amp;
                norm += amp;
                amp *= 0.5f;
                frequency *= 2.03f;
            }
            return sum / norm;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Grad(int h, float x, float y)
        {
            switch (h & 7)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x;
                case 5: return -x;
                case 6: return y;
                default: return -y;
            }
        }
    }

    /// <summary>
    /// The shape of the endless world for one seed: land height, rivers, forests. Deterministic and thread-safe.
    /// </summary>
    public sealed class WorldNoise
    {
        private readonly WorldGenSettings s;
        private readonly Perlin2 continental, hills, mountainMask, ridges, detail, river, warpX, warpZ, forest, dirt, region;

        public int Seed { get; }
        public float WaterLevel => s.waterLevel;
        public float RiverHalfWidth => s.riverHalfWidth;

        public WorldNoise(int seed, WorldGenSettings settings)
        {
            Seed = seed;
            s = settings;
            var r = new System.Random(seed);
            continental = new Perlin2(r.Next()); hills = new Perlin2(r.Next()); mountainMask = new Perlin2(r.Next());
            ridges = new Perlin2(r.Next()); detail = new Perlin2(r.Next()); river = new Perlin2(r.Next());
            warpX = new Perlin2(r.Next()); warpZ = new Perlin2(r.Next()); forest = new Perlin2(r.Next()); dirt = new Perlin2(r.Next());
            region = new Perlin2(r.Next()); // after the others, so old seeds keep their land
        }

        public static float SmoothStep(float e0, float e1, float x)
        {
            float t = (x - e0) / (e1 - e0);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        /// <summary>0..1 where mountains rise.</summary>
        public float MountainMask(float x, float z) =>
            SmoothStep(0.08f, 0.38f, mountainMask.Fbm(x + 3100f, z - 2700f, s.mountainMaskFrequency, 2));

        /// <summary>Height of the land before rivers cut into it.</summary>
        public float LandHeight(float x, float z)
        {
            float cont = continental.Fbm(x, z, s.continentalFrequency, 3);
            float hill = hills.Fbm(x + 917f, z - 613f, s.hillFrequency, 4);
            float m = MountainMask(x, z);
            float ridge = 1f - Math.Abs(ridges.Fbm(x - 211f, z + 377f, s.mountainFrequency, 3));
            ridge *= ridge;
            float d = detail.Noise(x * s.detailFrequency, z * s.detailFrequency);
            return s.waterLevel + s.baseHeight + cont * s.continentalAmplitude + hill * s.hillAmplitude * (1f + m)
                   + m * ridge * s.mountainAmplitude + d * s.detailAmplitude;
        }

        /// <summary>Approximate distance in metres to the nearest river centre.</summary>
        public float RiverDistance(float x, float z)
        {
            float wf = s.riverWarpFrequency;
            float wx = x + warpX.Noise(x * wf, z * wf) * s.riverWarpAmplitude;
            float wz = z + warpZ.Noise(x * wf + 31.7f, z * wf - 12.3f) * s.riverWarpAmplitude;
            float r = river.Noise(wx * s.riverFrequency, wz * s.riverFrequency);
            return Math.Abs(r) / (s.riverFrequency * 1.6f);
        }

        /// <summary>Final ground height in metres.</summary>
        public float Height(float x, float z) => Height(x, z, RiverDistance(x, z));

        public float Height(float x, float z, float riverDistance)
        {
            float land = LandHeight(x, z);
            float half = s.riverHalfWidth, d = riverDistance;
            float bank = s.waterLevel + s.bankHeight;

            // The land eases down into the river valley.
            float valley = SmoothStep(half + s.valleyWidth, half + 2f, d);
            float target = bank + SmoothStep(half + 2f, half + s.valleyWidth, d) * 2f;
            float h = land > target ? land + (target - land) * valley : land;

            // The channel itself.
            float channel = 1f - SmoothStep(half * 0.5f, half + 2.5f, d);
            float bed = s.waterLevel - s.riverDepth;
            if (h > bed) h += (bed - h) * channel;
            return h < 0.5f ? 0.5f : h > s.terrainHeight - 1f ? s.terrainHeight - 1f : h;
        }

        /// <summary>0 = open steppe, 1 = forest: wide regions with soft edges between them.</summary>
        public float ForestRegion(float x, float z) =>
            SmoothStep(s.forestRegionThreshold - s.biomeBlend, s.forestRegionThreshold + s.biomeBlend,
                region.Fbm(x - 7919f, z + 6271f, s.biomeFrequency, 3));

        /// <summary>The biome at a point: mountains first, then the valley along a river, then forest or steppe.</summary>
        public Biome BiomeAt(float x, float z) => BiomeAt(x, z, RiverDistance(x, z));

        public Biome BiomeAt(float x, float z, float riverDistance)
        {
            if (MountainMask(x, z) >= s.mountainBiomeMask) return Biome.Mountains;
            if (riverDistance < s.riverHalfWidth + s.riverValleyWidth) return Biome.RiverValley;
            return ForestRegion(x, z) >= 0.5f ? Biome.Forest : Biome.Steppe;
        }

        /// <summary>
        /// Nearest point of a biome, searched in rings around a point (64 m apart), then stepped a little
        /// inside it so the point is not on the very edge. Returns false when none is within maxDistance.
        /// </summary>
        public bool FindNearestBiome(float x, float z, Biome biome, float maxDistance, out Vector2 point)
        {
            const float step = 64f;
            point = new Vector2(x, z);
            if (BiomeAt(x, z) == biome) return true;
            for (float r = step; r <= maxDistance; r += step)
            {
                int n = Math.Max(8, (int)(2f * Math.PI * r / step));
                float best = -1f;
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * (float)Math.PI / n;
                    float px = x + (float)Math.Sin(a) * r, pz = z + (float)Math.Cos(a) * r;
                    if (BiomeAt(px, pz) != biome) continue;
                    // of the hits on this ring, take the one deepest inside (the next point out is the biome too)
                    float depth = BiomeAt(px + (float)Math.Sin(a) * step, pz + (float)Math.Cos(a) * step) == biome ? 1f : 0f;
                    if (depth > best) { best = depth; point = new Vector2(px, pz); }
                    if (best >= 1f) break;
                }
                if (best >= 0f) return true;
            }
            return false;
        }

        /// <summary>
        /// Roughly -0.7..0.7; trees grow where this is high. Small groves and clearings on top of the biome:
        /// thick in the forest, a strip of trees along rivers, almost none on the steppe.
        /// </summary>
        public float Forest(float x, float z)
        {
            float local = forest.Fbm(x + 5003f, z - 4001f, s.forestFrequency, 3);
            float bias = s.steppeTreeBias + (s.forestTreeBias - s.steppeTreeBias) * ForestRegion(x, z);
            float valley = 1f - SmoothStep(s.riverHalfWidth + 8f, s.riverHalfWidth + s.riverValleyWidth, RiverDistance(x, z));
            return local * 0.5f + bias + valley * s.riverTreeBias;
        }

        public float Dirt(float x, float z) => dirt.Fbm(x, z, 0.05f, 2);

        /// <summary>0..1: thick and thin patches of grass.</summary>
        public float GrassPatch(float x, float z)
        {
            float n = detail.Noise(x * 0.08f + 517.3f, z * 0.08f - 211.9f) * 0.7f + detail.Noise(x * 0.31f - 91.1f, z * 0.31f + 37.7f) * 0.3f;
            return n * 0.5f + 0.5f;
        }

        public bool IsUnderWater(float x, float z) => Height(x, z) < s.waterLevel - 0.05f;

        /// <summary>Slope in degrees from height differences over 2 m.</summary>
        public float SlopeDegrees(float x, float z)
        {
            float dx = Height(x + 1f, z) - Height(x - 1f, z);
            float dz = Height(x, z + 1f) - Height(x, z - 1f);
            return (float)(Math.Atan(Math.Sqrt(dx * dx + dz * dz) / 2f) * 180.0 / Math.PI);
        }

        /// <summary>
        /// Start point: dry, fairly flat ground a short walk from a river, searched in a spiral from the origin.
        /// </summary>
        public Vector3 FindSpawn()
        {
            const float step = 24f;
            float min = s.riverHalfWidth + s.spawnMinRiverDistance, max = s.riverHalfWidth + s.spawnMaxRiverDistance;
            int x = 0, z = 0, dx = 1, dz = 0, segLen = 1, segPassed = 0, turns = 0;
            int maxSteps = (int)((s.spawnSearchRadius / step) * (s.spawnSearchRadius / step) * 4f);
            for (int i = 0; i < maxSteps; i++)
            {
                float wx = x * step, wz = z * step;
                float d = RiverDistance(wx, wz);
                if (d > min && d < max)
                {
                    float h = Height(wx, wz, d);
                    if (h > s.waterLevel + 0.8f && h < s.waterLevel + 12f && SlopeDegrees(wx, wz) < 12f && MountainMask(wx, wz) < 0.3f)
                        return new Vector3(wx, h, wz);
                }
                x += dx; z += dz;
                if (++segPassed == segLen)
                {
                    segPassed = 0;
                    (dx, dz) = (-dz, dx);
                    if (++turns % 2 == 0) segLen++;
                }
            }
            return new Vector3(0f, Height(0f, 0f), 0f);
        }
    }
}
