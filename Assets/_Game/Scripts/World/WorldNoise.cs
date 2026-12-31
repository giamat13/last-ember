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
    /// The shape of the endless world for one seed: biomes, land height, rivers. Deterministic and thread-safe.
    /// </summary>
    public sealed class WorldNoise
    {
        /// <summary>
        /// Which world generator made the land. Saves remember it; a save from an older generator gets its
        /// player and buildings put back on the new ground (see WorldStreamer). Raise it when the land changes.
        /// </summary>
        public const int Generator = 4;

        private readonly WorldGenSettings s;
        private readonly Perlin2 continental, hills, ridges, detail, river, warpX, warpZ, groves, dirt;

        public int Seed { get; }
        public float WaterLevel => s.waterLevel;
        public float RiverHalfWidth => s.riverHalfWidth;
        public BiomeMap Biomes { get; }
        /// <summary>The far hidden valleys (#87).</summary>
        public Valleys Valleys { get; }

        public WorldNoise(int seed, WorldGenSettings settings)
        {
            Seed = seed;
            s = settings;
            var r = new System.Random(seed);
            continental = new Perlin2(r.Next()); hills = new Perlin2(r.Next()); r.Next();
            ridges = new Perlin2(r.Next()); detail = new Perlin2(r.Next()); river = new Perlin2(r.Next());
            warpX = new Perlin2(r.Next()); warpZ = new Perlin2(r.Next()); groves = new Perlin2(r.Next()); dirt = new Perlin2(r.Next());
            Valleys = new Valleys(seed, settings);
            Biomes = new BiomeMap(seed, settings, this);
        }

        public static float SmoothStep(float e0, float e1, float x)
        {
            float t = (x - e0) / (e1 - e0);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        // ---------- Biomes ----------

        /// <summary>Metres from a river's centre that count as the river biome.</summary>
        public float RiverBiomeReach => s.riverHalfWidth + s.riverBiomeWidth;

        public Biome BiomeAt(float x, float z) => BiomeAt(x, z, RiverDistance(x, z));

        public Biome BiomeAt(float x, float z, float riverDistance) =>
            riverDistance < RiverBiomeReach ? Biome.River : Biomes.LandBiomeAt(x, z);

        /// <summary>
        /// Nearest point of a biome, searched in rings around a point (32 m apart), a few metres inside its edge.
        /// Returns false when none is within maxDistance.
        /// </summary>
        public bool FindNearestBiome(float x, float z, Biome biome, float maxDistance, out Vector2 point)
        {
            const float step = 32f;
            point = new Vector2(x, z);
            if (BiomeAt(x, z) == biome) return true;
            for (float r = step; r <= maxDistance; r += step)
            {
                int n = Math.Max(8, (int)(2f * Math.PI * r / step));
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * (float)Math.PI / n, sx = (float)Math.Sin(a), cz = (float)Math.Cos(a);
                    float px = x + sx * r, pz = z + cz * r;
                    if (BiomeAt(px, pz) != biome) continue;
                    // step a little further in, so you land inside it, not on its edge
                    for (int k = 0; k < 3 && BiomeAt(px + sx * 4f, pz + cz * 4f) == biome; k++) { px += sx * 4f; pz += cz * 4f; }
                    point = new Vector2(px, pz);
                    return true;
                }
            }
            return false;
        }

        // ---------- Land ----------

        /// <summary>Height of the land before rivers cut into it: a gentle base everywhere, shaped by the biomes.</summary>
        public float LandHeight(float x, float z)
        {
            Biomes.Shape(x, z, out float offset, out float hillAmp, out float ridgeAmp, out float rough, out float flatten, out float flatHeight);
            float cont = continental.Fbm(x, z, s.continentalFrequency, 3);
            float hill = hills.Fbm(x + 917f, z - 613f, s.hillFrequency, 4);
            float ridge = 0f;
            if (ridgeAmp > 0.01f)
            {
                ridge = 1f - Math.Abs(ridges.Fbm(x - 211f, z + 377f, s.mountainFrequency, 3));
                ridge *= ridge * (0.5f + 0.5f * Biomes.Elevation(x, z));
            }
            float d = detail.Noise(x * s.detailFrequency, z * s.detailFrequency);
            float h = s.waterLevel + s.baseHeight + offset + cont * s.continentalAmplitude + hill * hillAmp + ridge * ridgeAmp + d * rough;
            if (flatten <= 0f) return h;
            // a bog: the land settles near the water, its small bumps and hollows become tussocks and pools
            float flat = s.waterLevel + flatHeight + hill * hillAmp + d * rough;
            return h + (flat - h) * flatten;
        }

        /// <summary>Approximate distance in metres to the nearest river centre.</summary>
        public float RiverDistance(float x, float z) => Math.Abs(RiverSide(x, z));

        /// <summary>Distance to the river centre with a sign: one bank is negative, the other positive.</summary>
        public float RiverSide(float x, float z)
        {
            float wf = s.riverWarpFrequency;
            float wx = x + warpX.Noise(x * wf, z * wf) * s.riverWarpAmplitude;
            float wz = z + warpZ.Noise(x * wf + 31.7f, z * wf - 12.3f) * s.riverWarpAmplitude;
            float r = river.Noise(wx * s.riverFrequency, wz * s.riverFrequency);
            float side = r / (s.riverFrequency * 1.6f);
            if (Valleys.TryAt(x, z, out _, out float d))
                side += (side < 0f ? -1f : 1f) * 200f * (1f - SmoothStep(Valleys.Reach - 60f, Valleys.Reach, d));
            return side;
        }

        /// <summary>
        /// The river current at a point (m/s on x and z; zero in lakes and on land). The river runs along its own centre
        /// line, always the same way along the whole river (the signed distance never flips along it), fastest in the
        /// middle of deep water and where the valley falls steeply, slow near the banks and in the shallows.
        /// </summary>
        public Vector2 RiverFlow(float x, float z, float groundHeight)
        {
            float side = RiverSide(x, z), d = Math.Abs(side);
            float reach = s.riverHalfWidth + s.riverFlowFade;
            float depth = s.waterLevel - groundHeight;
            if (d >= reach || depth <= 0f) return Vector2.zero;
            const float e = 1f;
            float gx = RiverSide(x + e, z) - RiverSide(x - e, z);
            float gz = RiverSide(x, z + e) - RiverSide(x, z - e);
            float g = (float)Math.Sqrt(gx * gx + gz * gz);
            if (g < 1e-5f) return Vector2.zero;
            var along = new Vector2(-gz / g, gx / g);
            float span = s.riverFlowSlopeSpan;
            float fall = Math.Abs(LandHeight(x + along.x * span, z + along.y * span) - LandHeight(x - along.x * span, z - along.y * span)) / (2f * span);
            float steep = Math.Min(1f, fall / Math.Max(0.001f, s.riverFlowSteepSlope));
            float deep = (float)Math.Pow(Math.Min(1f, depth / Math.Max(0.1f, s.riverDepth)), 0.6);
            float speed = s.riverFlowSpeed * deep * (1f + s.riverFlowSlopeBoost * steep) * (1f - SmoothStep(s.riverHalfWidth, reach, d));
            return along * speed;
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
            if (Valleys.TryAt(x, z, out var hidden, out float away))
                h = Valleys.Shape(hidden, away, x, z, h, detail.Noise(x * s.detailFrequency, z * s.detailFrequency));
            return h < 0.5f ? 0.5f : h > s.terrainHeight - 1f ? s.terrainHeight - 1f : h;
        }

        /// <summary>Roughly -0.7..0.7: where groves stand and clearings open (each biome sets its own threshold).</summary>
        public float Grove(float x, float z) => groves.Fbm(x + 5003f, z - 4001f, s.forestFrequency, 3);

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
        /// Start point: dry, fairly flat ground a short walk from a river, in a mild biome (not mountains or tundra),
        /// searched in a spiral from the origin.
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
                    var land = Biomes.LandBiomeAt(wx, wz);
                    float h = Height(wx, wz, d);
                    if (land != Biome.Mountains && land != Biome.Tundra && land != Biome.Lake && land != Biome.Bog &&
                        h > s.waterLevel + 0.8f && h < s.waterLevel + 12f && SlopeDegrees(wx, wz) < 12f)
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
