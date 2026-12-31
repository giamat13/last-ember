using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Where hot springs are: at most one per chunk, found from the seed and the noise alone,
    /// so the chunk generator (worker thread), the streamer and debug commands all agree.
    /// </summary>
    public static class HotSprings
    {
        private const int Salt = 77;

        /// <summary>Centre of the spring in a chunk, on the ground before the bowl is dug. False when the chunk has none.</summary>
        public static bool TryGet(WorldNoise noise, WorldGenSettings s, int cx, int cz, out Vector3 centre)
        {
            centre = default;
            // a hidden valley has one warm spring, in its middle: its steam is what gives it away
            float mx = (cx + 0.5f) * s.chunkSize, mz = (cz + 0.5f) * s.chunkSize;
            if (noise.Valleys.TryAt(mx, mz, out var v, out float away))
            {
                if (Mathf.FloorToInt(v.centre.x / s.chunkSize) == cx && Mathf.FloorToInt(v.centre.y / s.chunkSize) == cz)
                {
                    // kept inside its chunk, like any spring
                    float m = s.hotSpringRadius + s.chunkSize / Mathf.Max(1, s.heightmapResolution - 1) + 1f;
                    float sx = Mathf.Clamp(v.centre.x, cx * s.chunkSize + m, (cx + 1) * s.chunkSize - m);
                    float sz = Mathf.Clamp(v.centre.y, cz * s.chunkSize + m, (cz + 1) * s.chunkSize - m);
                    centre = new Vector3(sx, noise.Height(sx, sz), sz);
                    return true;
                }
                if (away < noise.Valleys.Reach) return false;
            }
            var r = new System.Random(WorldChunkGenerator.Hash(noise.Seed, cx, cz, Salt));
            if (r.NextDouble() >= s.hotSpringChance) return false;
            // keep the bowl inside the chunk (plus one height sample), so neighbours never need to dig it
            float margin = s.hotSpringRadius + s.chunkSize / Mathf.Max(1, s.heightmapResolution - 1) + 1f;
            float x = cx * s.chunkSize + margin + (float)r.NextDouble() * (s.chunkSize - 2f * margin);
            float z = cz * s.chunkSize + margin + (float)r.NextDouble() * (s.chunkSize - 2f * margin);
            float rd = noise.RiverDistance(x, z);
            if (rd < s.riverHalfWidth + s.hotSpringMinRiverDistance) return false;
            float h = noise.Height(x, z, rd);
            if (h < s.waterLevel + s.hotSpringMinAboveWater) return false;
            float rim = s.hotSpringRadius + 2f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (Mathf.Abs(noise.Height(x + Mathf.Cos(a) * rim, z + Mathf.Sin(a) * rim) - h) > s.hotSpringMaxRelief) return false;
            }
            centre = new Vector3(x, h, z);
            return true;
        }

        /// <summary>Ground height with the spring's bowl dug in (never raises the ground).</summary>
        public static float Dig(WorldGenSettings s, Vector3 centre, float wx, float wz, float h)
        {
            float dx = wx - centre.x, dz = wz - centre.z, k = (dx * dx + dz * dz) / (s.hotSpringRadius * s.hotSpringRadius);
            return k >= 1f ? h : Mathf.Min(h, centre.y - s.hotSpringDepth * (1f - k));
        }

        /// <summary>Feet at least this deep in the spring's hot water.</summary>
        public static bool InWater(WorldGenSettings s, Vector3 centre, Vector3 feet, float depth)
        {
            float dx = feet.x - centre.x, dz = feet.z - centre.z;
            return dx * dx + dz * dz < s.hotSpringRadius * s.hotSpringRadius && centre.y - s.hotSpringWaterDrop - feet.y > depth;
        }

        /// <summary>Nearest spring within some chunks of a point (debug "hotspring").</summary>
        public static bool TryFindNearest(WorldNoise noise, WorldGenSettings s, Vector3 from, int maxChunks, out Vector3 centre)
        {
            centre = default;
            int fx = Mathf.FloorToInt(from.x / s.chunkSize), fz = Mathf.FloorToInt(from.z / s.chunkSize);
            float best = float.MaxValue;
            for (int ring = 0; ring <= maxChunks; ring++)
            {
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        if (!TryGet(noise, s, fx + x, fz + z, out var c)) continue;
                        float d = (c - from).sqrMagnitude;
                        if (d < best) { best = d; centre = c; }
                    }
                // a nearer spring can still be one ring further out, never two
                if (best < float.MaxValue && ring * s.chunkSize > Mathf.Sqrt(best) + s.chunkSize) return true;
            }
            return best < float.MaxValue;
        }
    }
}
