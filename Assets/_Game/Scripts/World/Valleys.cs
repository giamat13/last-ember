using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>One hidden valley (#87): a flat floor, a ring of mountains, one pass through it, a hot spring in the middle.</summary>
    public struct Valley
    {
        public Vector2 centre;
        public float passAngle; // radians, the way out (x = cos, z = sin)
        public long cell;
    }

    /// <summary>
    /// Far mountain valleys, at most one per large cell, from the seed alone (worker threads and every player agree).
    /// A world from before them keeps its own land wherever something was built: those cells are blocked.
    /// </summary>
    public sealed class Valleys
    {
        private readonly int seed;
        private readonly WorldGenSettings s;
        private readonly ConcurrentDictionary<long, Valley?> cache = new ConcurrentDictionary<long, Valley?>();
        private readonly HashSet<long> blocked = new HashSet<long>();

        public Valleys(int seed, WorldGenSettings settings) { this.seed = seed; s = settings; }

        /// <summary>Metres from the centre where the valley no longer changes the land.</summary>
        public float Reach => s.valleyRadius + s.valleyRimWidth * 2.2f;

        public static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

        public Valley? InCell(int i, int j)
        {
            long key = Key(i, j);
            if (blocked.Contains(key)) return null;
            return cache.GetOrAdd(key, _ => Make(i, j));
        }

        private Valley? Make(int i, int j)
        {
            var r = new System.Random(WorldChunkGenerator.Hash(seed, i, j, 87));
            if (r.NextDouble() >= s.valleyChance) return null;
            float cell = s.valleyCellSize, margin = Reach + 50f;
            var c = new Vector2(i * cell + margin + (float)r.NextDouble() * (cell - 2f * margin),
                                j * cell + margin + (float)r.NextDouble() * (cell - 2f * margin));
            if (c.magnitude < s.valleyMinFromStart) return null;
            return new Valley { centre = c, passAngle = (float)(r.NextDouble() * Math.PI * 2.0), cell = Key(i, j) };
        }

        /// <summary>The valley whose land reaches this point, if any.</summary>
        public bool TryAt(float x, float z, out Valley valley, out float distance)
        {
            valley = default;
            distance = 0f;
            if (s.valleyChance <= 0f) return false;
            var v = InCell(Mathf.FloorToInt(x / s.valleyCellSize), Mathf.FloorToInt(z / s.valleyCellSize));
            if (v == null) return false;
            float dx = x - v.Value.centre.x, dz = z - v.Value.centre.y;
            distance = Mathf.Sqrt(dx * dx + dz * dz);
            valley = v.Value;
            return distance < Reach;
        }

        public bool TryFindNearest(Vector3 from, out Valley valley)
        {
            valley = default;
            int ci = Mathf.FloorToInt(from.x / s.valleyCellSize), cj = Mathf.FloorToInt(from.z / s.valleyCellSize);
            float best = float.MaxValue;
            for (int j = cj - 2; j <= cj + 2; j++)
                for (int i = ci - 2; i <= ci + 2; i++)
                {
                    var v = InCell(i, j);
                    if (v == null) continue;
                    float d = (v.Value.centre - new Vector2(from.x, from.z)).sqrMagnitude;
                    if (d < best) { best = d; valley = v.Value; }
                }
            return best < float.MaxValue;
        }

        /// <summary>No valley may rise here: something of the player's stands on this land.</summary>
        public void BlockNear(Vector3 built)
        {
            int ci = Mathf.FloorToInt(built.x / s.valleyCellSize), cj = Mathf.FloorToInt(built.z / s.valleyCellSize);
            if (TryAt(built.x, built.z, out var v, out float d) || (InCell(ci, cj) != null && d < Reach + s.valleyBuildClearance))
                blocked.Add(Key(ci, cj));
        }

        public void Block(long cell) => blocked.Add(cell);
        public IEnumerable<long> Blocked => blocked;

        /// <summary>0..1: how far into the cut of the pass a point is (1 on its middle line).</summary>
        public float Pass(in Valley v, float x, float z)
        {
            float dx = x - v.centre.x, dz = z - v.centre.y;
            float cos = Mathf.Cos(v.passAngle), sin = Mathf.Sin(v.passAngle);
            if (dx * cos + dz * sin <= 0f) return 0f;
            float side = Mathf.Abs(dz * cos - dx * sin);
            return 1f - WorldNoise.SmoothStep(s.valleyPassHalfWidth, s.valleyPassHalfWidth * 3f, side);
        }

        /// <summary>The ground inside a valley's reach: floor, rising rim (low at the pass), then back to the land.</summary>
        public float Shape(in Valley v, float distance, float x, float z, float land, float bumps)
        {
            float floor = s.waterLevel + s.valleyFloorHeight + bumps;
            float rimTop = Mathf.Lerp(s.waterLevel + s.valleyRimHeight + bumps * 4f, floor + s.valleyPassHeight, Pass(v, x, z));
            float crest = s.valleyRadius + s.valleyRimWidth, outer = crest + 20f;
            if (distance < outer) return Mathf.Lerp(floor, rimTop, WorldNoise.SmoothStep(s.valleyRadius, crest, distance));
            return Mathf.Lerp(rimTop, land, WorldNoise.SmoothStep(outer, Reach, distance));
        }

        /// <summary>The frozen pass: 0..1, how hard it blows at this point (only between the rim's foot and its far side).</summary>
        public float StormAt(Vector3 p)
        {
            if (!TryAt(p.x, p.z, out var v, out float d)) return 0f;
            float inRim = WorldNoise.SmoothStep(s.valleyRadius - 20f, s.valleyRadius + 20f, d)
                          * (1f - WorldNoise.SmoothStep(Reach - 40f, Reach, d));
            return inRim * Pass(v, p.x, p.z);
        }
    }
}
