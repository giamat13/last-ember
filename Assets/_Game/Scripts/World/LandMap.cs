using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// A picture of the land from above that the ground, grass and tree shaders read (LEGround.hlsl): forest floor, wetness,
    /// dryness and how much snow a place holds. Each chunk fills its own square; the picture repeats, so it covers the
    /// land around the player wherever they walk.
    /// </summary>
    public static class LandMap
    {
        /// <summary>Chunks along one side of the picture: more than twice the farthest view distance.</summary>
        private const int Chunks = 16;

        private static readonly int LandId = Shader.PropertyToID("_LE_Land"), ScaleId = Shader.PropertyToID("_LE_LandScale");
        private static Texture2D map, square;

        public static void Put(ChunkData d, int resolution, float chunkSize)
        {
            if (d.land == null) return;
            if (map == null || map.width != resolution * Chunks)
            {
                Release();
                map = new Texture2D(resolution * Chunks, resolution * Chunks, TextureFormat.RGBA32, false, true) { name = "Land map", wrapMode = TextureWrapMode.Repeat };
                map.Apply(false, true);
                square = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
            }
            square.SetPixels32(d.land);
            square.Apply(false);
            Graphics.CopyTexture(square, 0, 0, 0, 0, resolution, resolution, map, 0, 0, Mod(d.cx) * resolution, Mod(d.cz) * resolution);
            Shader.SetGlobalTexture(LandId, map);
            Shader.SetGlobalVector(ScaleId, new Vector4(1f / (Chunks * chunkSize), 0f));
        }

        public static void Release()
        {
            if (map != null) Object.Destroy(map);
            if (square != null) Object.Destroy(square);
            map = square = null;
        }

        private static int Mod(int c) => (c % Chunks + Chunks) % Chunks;
    }
}
