using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// Gives each streamed terrain tile its own TerrainLayer instances, with UV offsets
    /// derived from the tile's world origin. This keeps repeated ground textures continuous
    /// when adjacent TerrainData objects meet.
    /// </summary>
    public static class TerrainLayerTiling
    {
        public static TerrainLayer[] CreateAlignedLayers(TerrainLayer[] source, Vector3 worldOrigin)
        {
            if (source == null) return System.Array.Empty<TerrainLayer>();

            var layers = new TerrainLayer[source.Length];
            var origin = new Vector2(worldOrigin.x, worldOrigin.z);
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == null) continue;

                var layer = Object.Instantiate(source[i]);
                layer.name = source[i].name + $"_Chunk_{Mathf.RoundToInt(worldOrigin.x)}_{Mathf.RoundToInt(worldOrigin.z)}";
                layer.tileOffset = GetAlignedOffset(origin, layer.tileSize, layer.tileOffset);
                layers[i] = layer;
            }

            return layers;
        }

        /// <summary>
        /// Converts the world-space origin into a wrapped UV offset. Wrapping keeps the
        /// offset small even in an effectively endless world and preserves any authored offset.
        /// </summary>
        public static Vector2 GetAlignedOffset(Vector2 worldOrigin, Vector2 tileSize, Vector2 baseOffset)
        {
            float x = Mathf.Abs(tileSize.x) > 0.0001f ? WrappedUv(worldOrigin.x, tileSize.x) : 0f;
            float y = Mathf.Abs(tileSize.y) > 0.0001f ? WrappedUv(worldOrigin.y, tileSize.y) : 0f;
            return baseOffset + new Vector2(x, y);
        }

        private static float WrappedUv(float worldPosition, float tileSize)
        {
            // Use double for the division/modulo so the phase does not lose precision
            // as chunk coordinates grow farther from the origin.
            double phase = (double)worldPosition / tileSize;
            return (float)(phase - System.Math.Floor(phase));
        }
    }
}
