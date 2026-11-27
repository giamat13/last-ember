using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Reads the terrain splat map to tell what the player stands on.</summary>
    public static class TerrainSurface
    {
        /// <summary>Index of the rock and gravel layers in the terrain's layer list (set by the world builder).</summary>
        public const int RockLayer = 2;
        public const int GravelLayer = 3;

        public static bool IsRocky(Terrain t, Vector3 worldPos)
        {
            if (t == null) return false;
            var data = t.terrainData;
            Vector3 local = worldPos - t.transform.position;
            int x = Mathf.Clamp((int)(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
            int z = Mathf.Clamp((int)(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
            var a = data.GetAlphamaps(x, z, 1, 1);
            int layers = a.GetLength(2);
            float rock = 0f;
            if (layers > RockLayer) rock += a[0, 0, RockLayer];
            if (layers > GravelLayer) rock += a[0, 0, GravelLayer];
            return rock > 0.5f;
        }
    }
}
