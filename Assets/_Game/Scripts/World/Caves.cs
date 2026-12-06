using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Deep caves (#85), part of the land itself: found from the seed and the noise alone (like <see cref="HotSprings"/>),
    /// at most one per chunk, on a hillside. The tunnel runs into the hill; the terrain covers it (raised a little where
    /// the hill is too thin), the ground in front is levelled, and the terrain gets a hole only at the mouth.
    /// Local space: mouth at the origin, on the floor; the tunnel runs along +Z.
    /// The shape is shared by the chunk generator, the prefab builder and the runtime (darkness, the bear's bed).
    /// </summary>
    public static class Caves
    {
        private const int Salt = 85, BearSalt = 86, ArtSalt = 87;
        /// <summary>The tunnel mesh starts this far out in front of the hillside (a rock porch over the hole's edge).</summary>
        public const float PorchDepth = 3.2f;
        /// <summary>Levelled ground in front of the mouth (m).</summary>
        private const float ApproachLength = 6f;

        /// <summary>Mouth (on the floor) and the direction the tunnel runs (degrees). False when the chunk has none.</summary>
        public static bool TryGet(WorldNoise noise, WorldGenSettings s, int cx, int cz, out Vector3 mouth, out float yaw)
        {
            mouth = default; yaw = 0f;
            var r = new System.Random(WorldChunkGenerator.Hash(noise.Seed, cx, cz, Salt));
            if (r.NextDouble() >= s.caveChance) return false;
            if (HotSprings.TryGet(noise, s, cx, cz, out _)) return false; // one place per chunk
            // everything the cave changes stays inside the chunk (plus one height sample), so neighbours never need it
            float margin = Reach(s) + s.chunkSize / Mathf.Max(1, s.heightmapResolution - 1) + 1f;
            if (s.chunkSize <= 2f * margin) return false;
            float x = cx * s.chunkSize + margin + (float)r.NextDouble() * (s.chunkSize - 2f * margin);
            float z = cz * s.chunkSize + margin + (float)r.NextDouble() * (s.chunkSize - 2f * margin);
            float rd = noise.RiverDistance(x, z);
            if (rd < s.riverHalfWidth + s.caveMinRiverDistance) return false;
            float h = noise.Height(x, z, rd);
            if (h < s.waterLevel + s.caveMinAboveWater) return false;

            // the tunnel goes straight up the slope, into the hill
            const float e = 4f;
            float gx = noise.Height(x + e, z) - noise.Height(x - e, z), gz = noise.Height(x, z + e) - noise.Height(x, z - e);
            if (new Vector2(gx, gz).magnitude / (2f * e) < Mathf.Tan(s.caveMinSlopeDegrees * Mathf.Deg2Rad)) return false;
            yaw = Mathf.Atan2(gx, gz) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 1; i <= 4; i++)
            {
                float lz = i / 4f * s.caveLength;
                Vector3 p = new Vector3(x, 0f, z) + rot * new Vector3(PathX(s, lz), 0f, lz);
                float need = h + OpenHeight(s, lz) + s.caveCover;
                // a real hill: it already stands over most of the tunnel, so little is raised
                if (noise.Height(p.x, p.z) < need - s.caveMaxRaise) return false;
                if (noise.RiverDistance(p.x, p.z) < s.riverHalfWidth + s.caveMinRiverDistance) return false;
            }
            mouth = new Vector3(x, h, z);
            return true;
        }

        /// <summary>Whether this cave is a bear's winter den (still needs the season and no bear killed there this year).</summary>
        public static bool IsDen(int seed, WorldGenSettings s, int cx, int cz) =>
            (WorldChunkGenerator.Hash(seed, cx, cz, BearSalt) & 0xFFFF) / 65536f < s.caveBearChance;

        /// <summary>Whether this cave has old paintings on its walls (#141); never a bear's den. Same for every player.</summary>
        public static bool HasArt(int seed, WorldGenSettings s, int cx, int cz) =>
            !IsDen(seed, s, cx, cz) && (WorldChunkGenerator.Hash(seed, cx, cz, ArtSalt) & 0xFFFF) / 65536f < s.caveArtChance;

        /// <summary>Nearest cave with paintings (for the debug "find").</summary>
        public static bool TryFindNearestArt(WorldNoise noise, WorldGenSettings s, Vector3 from, int maxChunks, out Vector3 mouth, out float yaw)
        {
            mouth = default; yaw = 0f;
            int fx = Mathf.FloorToInt(from.x / s.chunkSize), fz = Mathf.FloorToInt(from.z / s.chunkSize);
            float best = float.MaxValue;
            for (int ring = 0; ring <= maxChunks; ring++)
            {
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        if (!HasArt(noise.Seed, s, fx + x, fz + z) || !TryGet(noise, s, fx + x, fz + z, out var c, out var y)) continue;
                        float d = (c - from).sqrMagnitude;
                        if (d < best) { best = d; mouth = c; yaw = y; }
                    }
                if (best < float.MaxValue && ring * s.chunkSize > Mathf.Sqrt(best) + s.chunkSize) return true;
            }
            return best < float.MaxValue;
        }

        // ---------- Shape (local metres) ----------

        /// <summary>Side offset of the tunnel's middle: one bend, so the hall is out of sight of the mouth.</summary>
        public static float PathX(WorldGenSettings s, float z) => s.caveBend * Mathf.Sin(Mathf.PI * Mathf.Clamp01(z / s.caveLength));

        private static float Hall(WorldGenSettings s, float z) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.78f, z / s.caveLength));

        /// <summary>Closes the far end as a dome over the last few metres (1 = open, 0 = closed at <paramref name="end"/>).</summary>
        public static float Closing(float z, float end, float span)
        {
            float k = (z - (end - span)) / span;
            return k <= 0f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
        }

        /// <summary>Half the width of the open space inside, before the far end closes.</summary>
        public static float OpenHalfWidth(WorldGenSettings s, float z) => Mathf.Lerp(s.caveTunnelWidth, s.caveHallWidth, Hall(s, z)) * 0.5f;
        public static float OpenHeight(WorldGenSettings s, float z) => Mathf.Lerp(s.caveTunnelHeight, s.caveHallHeight, Hall(s, z));

        public static float HalfWidth(WorldGenSettings s, float z) => OpenHalfWidth(s, z) * Closing(z, s.caveLength, s.caveEndSpan);
        public static float Height(WorldGenSettings s, float z) => OpenHeight(s, z) * Closing(z, s.caveLength, s.caveEndSpan);

        private static float MaxHalfWidth(WorldGenSettings s) => Mathf.Max(s.caveTunnelWidth, s.caveHallWidth) * 0.5f;

        /// <summary>Where the hall is: the bear's bed and the warmest spot.</summary>
        public static Vector3 HallCentre(WorldGenSettings s)
        {
            float z = s.caveLength - s.caveEndSpan - 1f;
            return new Vector3(PathX(s, z), 0f, z);
        }

        /// <summary>A local point inside the open space (with some slack).</summary>
        public static bool Inside(WorldGenSettings s, Vector3 local, float slack)
        {
            if (local.z < 0f || local.z > s.caveLength) return false;
            return Mathf.Abs(local.x - PathX(s, local.z)) < HalfWidth(s, local.z) + slack && local.y < Height(s, local.z) + slack && local.y > -2f;
        }

        // ---------- Ground ----------

        /// <summary>Furthest the cave changes the land from its mouth (m).</summary>
        public static float Reach(WorldGenSettings s) =>
            new Vector2(MaxHalfWidth(s) + s.caveWallThickness + s.caveBend + s.caveBlend, s.caveLength + s.caveBlend).magnitude + ApproachLength;

        private static Vector3 Local(Vector3 mouth, float yaw, float wx, float wz) =>
            Quaternion.Euler(0f, -yaw, 0f) * new Vector3(wx - mouth.x, 0f, wz - mouth.z);

        /// <summary>How far a local point lies outside the ground over the tunnel (0 = over it).</summary>
        private static float OutsideCover(WorldGenSettings s, Vector3 l)
        {
            float zc = Mathf.Clamp(l.z, 0f, s.caveLength);
            float dx = Mathf.Max(Mathf.Abs(l.x - PathX(s, zc)) - (HalfWidth(s, zc) + s.caveWallThickness), 0f);
            float dz = Mathf.Max(l.z - s.caveLength, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>How far a local point lies outside the levelled ground in front of the mouth (0 = on it).</summary>
        private static float OutsideApproach(WorldGenSettings s, Vector3 l)
        {
            float dx = Mathf.Max(Mathf.Abs(l.x) - (OpenHalfWidth(s, 0f) + 1.5f), 0f);
            float dz = Mathf.Max(-ApproachLength - l.z, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Ground height with the cave worked in: the hill over the tunnel is at least roof + cover high (blending out
        /// around it), and the ground in front of the mouth is levelled to the floor. The step between the two is the
        /// hillside the mouth opens in (cut by <see cref="IsHole"/>).
        /// </summary>
        public static float Shape(WorldGenSettings s, Vector3 mouth, float yaw, float wx, float wz, float h)
        {
            Vector3 l = Local(mouth, yaw, wx, wz);
            if (l.z >= 0f)
            {
                float need = mouth.y + OpenHeight(s, Mathf.Min(l.z, s.caveLength)) + s.caveCover;
                float k = 1f - Mathf.SmoothStep(0f, 1f, OutsideCover(s, l) / s.caveBlend);
                return Mathf.Max(h, Mathf.Lerp(h, need, k));
            }
            float a = 1f - Mathf.SmoothStep(0f, 1f, OutsideApproach(s, l) / s.caveBlend);
            return Mathf.Lerp(h, mouth.y, a);
        }

        /// <summary>Terrain cells to cut out at the mouth (cell centre, world).</summary>
        public static bool IsHole(WorldGenSettings s, Vector3 mouth, float yaw, float wx, float wz)
        {
            Vector3 l = Local(mouth, yaw, wx, wz);
            return l.z > -1.5f && l.z < 2.5f && Mathf.Abs(l.x) < OpenHalfWidth(s, 0f) + 0.5f;
        }

        /// <summary>Bare rock on the ground around the mouth and over the tunnel (0..1).</summary>
        public static float Rockiness(WorldGenSettings s, Vector3 mouth, float yaw, float wx, float wz)
        {
            Vector3 l = Local(mouth, yaw, wx, wz);
            float d = l.z >= 0f ? OutsideCover(s, l) : Mathf.Max(OutsideApproach(s, l), -l.z - 2f);
            return 1f - Mathf.SmoothStep(0f, 1f, d / s.caveBlend);
        }

        /// <summary>Where nothing may grow or lie: the mouth and the ground right in front of it.</summary>
        public static bool KeepClear(WorldGenSettings s, Vector3 mouth, float yaw, float wx, float wz)
        {
            Vector3 l = Local(mouth, yaw, wx, wz);
            return l.z > -ApproachLength && l.z < 4f && Mathf.Abs(l.x) < OpenHalfWidth(s, 0f) + 4f;
        }

        /// <summary>Nearest cave mouth within some chunks of a point (debug "find cave").</summary>
        public static bool TryFindNearest(WorldNoise noise, WorldGenSettings s, Vector3 from, int maxChunks, out Vector3 mouth, out float yaw)
        {
            mouth = default; yaw = 0f;
            int fx = Mathf.FloorToInt(from.x / s.chunkSize), fz = Mathf.FloorToInt(from.z / s.chunkSize);
            float best = float.MaxValue;
            for (int ring = 0; ring <= maxChunks; ring++)
            {
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                        if (!TryGet(noise, s, fx + x, fz + z, out var c, out var y)) continue;
                        float d = (c - from).sqrMagnitude;
                        if (d < best) { best = d; mouth = c; yaw = y; }
                    }
                // a nearer cave can still be one ring further out, never two
                if (best < float.MaxValue && ring * s.chunkSize > Mathf.Sqrt(best) + s.chunkSize) return true;
            }
            return best < float.MaxValue;
        }
    }
}
