using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class TerrainLayerTilingTests
    {
        [Test]
        public void AdjacentChunksHaveTheSameTexturePhaseAtTheirSharedEdge()
        {
            var tileSize = new Vector2(7f, 5f);
            var baseOffset = new Vector2(0.13f, 0.27f);
            var left = TerrainLayerTiling.GetAlignedOffset(new Vector2(0f, -128f), tileSize, baseOffset);
            var right = TerrainLayerTiling.GetAlignedOffset(new Vector2(128f, -128f), tileSize, baseOffset);

            float leftEdgeU = Mathf.Repeat(left.x + 128f / tileSize.x, 1f);
            float rightStartU = Mathf.Repeat(right.x, 1f);
            var lower = TerrainLayerTiling.GetAlignedOffset(new Vector2(0f, -128f), tileSize, baseOffset);
            var upper = TerrainLayerTiling.GetAlignedOffset(new Vector2(0f, 0f), tileSize, baseOffset);
            float lowerEdgeV = Mathf.Repeat(lower.y + 128f / tileSize.y, 1f);
            float upperStartV = Mathf.Repeat(upper.y, 1f);

            Assert.AreEqual(rightStartU, leftEdgeU, 0.0001f);
            Assert.AreEqual(upperStartV, lowerEdgeV, 0.0001f);
        }

        [Test]
        public void NegativeChunkCoordinatesKeepTheSameWorldTexturePhase()
        {
            var tileSize = new Vector2(9f, 4f);
            var negative = TerrainLayerTiling.GetAlignedOffset(new Vector2(-128f, -256f), tileSize, Vector2.zero);
            var next = TerrainLayerTiling.GetAlignedOffset(new Vector2(0f, -256f), tileSize, Vector2.zero);

            Assert.AreEqual(
                Mathf.Repeat(negative.x + 128f / tileSize.x, 1f),
                next.x,
                0.0001f);
        }

        [Test]
        public void ClonedLayersKeepTheirSettingsWithoutMutatingSharedAssets()
        {
            var source = new TerrainLayer
            {
                name = "TestGround",
                tileSize = new Vector2(7f, 5f),
                tileOffset = new Vector2(0.2f, 0.3f),
                metallic = 0.15f,
                smoothness = 0.4f
            };

            try
            {
                var clones = TerrainLayerTiling.CreateAlignedLayers(
                    new[] { source }, new Vector3(128f, 0f, -64f));

                try
                {
                    Assert.AreEqual(1, clones.Length);
                    Assert.IsNotNull(clones[0]);
                    Assert.AreNotSame(source, clones[0]);
                    Assert.AreEqual(source.tileSize, clones[0].tileSize);
                    Assert.AreEqual(source.metallic, clones[0].metallic);
                    Assert.AreEqual(source.smoothness, clones[0].smoothness);
                    Assert.AreEqual(new Vector2(0.2f, 0.3f), source.tileOffset);
                    Assert.AreNotEqual(source.tileOffset, clones[0].tileOffset);
                }
                finally
                {
                    foreach (var layer in clones)
                        if (layer != null) Object.DestroyImmediate(layer);
                }
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void ZeroTileSizeDoesNotCreateInvalidOffsets()
        {
            var offset = TerrainLayerTiling.GetAlignedOffset(
                new Vector2(128f, -64f), Vector2.zero, new Vector2(0.25f, 0.75f));

            Assert.AreEqual(new Vector2(0.25f, 0.75f), offset);
        }
    }
}
