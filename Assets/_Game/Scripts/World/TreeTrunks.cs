using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Pure questions about the trees of one chunk, so they can be unit tested.</summary>
    public static class TreeTrunks
    {
        /// <summary>Index of the tree whose trunk a world point lies on (the nearest one), or -1.</summary>
        public static int IndexAt(TreeInstance[] trees, Vector3 origin, float chunkSize, float[] radii, Vector3 point, float slack,
            ICollection<int> felled = null)
        {
            int best = -1;
            float bestGap = slack;
            for (int i = 0; i < trees.Length; i++)
            {
                if (felled != null && felled.Contains(i)) continue;
                var t = trees[i];
                float dx = origin.x + t.position.x * chunkSize - point.x, dz = origin.z + t.position.z * chunkSize - point.z;
                float gap = Mathf.Sqrt(dx * dx + dz * dz) - radii[t.prototypeIndex] * t.widthScale;
                if (gap > bestGap) continue;
                best = i;
                bestGap = gap;
            }
            return best;
        }

        /// <summary>0 for the thinnest trunk worth the name, 1 for the thickest: what felling it takes and gives.</summary>
        public static float Size01(float radius, Vector2 radiusRange) => Mathf.InverseLerp(radiusRange.x, radiusRange.y, radius);

        /// <summary>How many branches one tree offers. Always the same for the same tree in the same world.</summary>
        public static int BranchCount(int seed, Vector2Int chunk, int tree, int min, int max)
        {
            if (max <= min) return min;
            unchecked
            {
                uint h = (uint)seed;
                h = (h ^ (uint)chunk.x) * 16777619u;
                h = (h ^ (uint)chunk.y) * 16777619u;
                h = (h ^ (uint)tree) * 16777619u;
                h ^= h >> 15;
                return min + (int)(h % (uint)(max - min + 1));
            }
        }
    }
}
