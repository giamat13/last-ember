using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class TerrainLayerTilingTests
    {
        private static void AssertSamePhase(float a, float b)
        {
            float difference = Mathf.Abs(Mathf.Repeat(a, 1f) - Mathf.Repeat(b, 1f));
            difference = Mathf.Min(difference, 1f - difference);
            Assert.LessOrEqual(difference, 0.0001f);
        }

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

            AssertSamePhase(rightStartU, leftEdgeU);
            AssertSamePhase(upperStartV, lowerEdgeV);
        }

        [Test]
        public void NegativeChunkCoordinatesKeepTheSameWorldTexturePhase()
        {
            var tileSize = new Vector2(9f, 4f);
            var negative = TerrainLayerTiling.GetAlignedOffset(new Vector2(-128f, -256f), tileSize, Vector2.zero);
            var next = TerrainLayerTiling.GetAlignedOffset(new Vector2(0f, -256f), tileSize, Vector2.zero);

            AssertSamePhase(
                Mathf.Repeat(negative.x + 128f / tileSize.x, 1f),
                next.x);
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
        public void TexturePhaseStaysContinuousAcrossManyPositiveAndNegativeChunkBorders()
        {
            var tileSizes = new[]
            {
                new Vector2(7f, 7f),
                new Vector2(5f, 5f),
                new Vector2(9f, 9f),
                new Vector2(4f, 4f)
            };

            foreach (var tileSize in tileSizes)
                for (int chunk = -100; chunk < 100; chunk++)
                {
                    float x = chunk * 128f;
                    var left = TerrainLayerTiling.GetAlignedOffset(new Vector2(x, x), tileSize, Vector2.zero);
                    var right = TerrainLayerTiling.GetAlignedOffset(new Vector2(x + 128f, x), tileSize, Vector2.zero);
                    var nextZ = TerrainLayerTiling.GetAlignedOffset(new Vector2(x, x + 128f), tileSize, Vector2.zero);

                    AssertSamePhase(left.x + 128f / tileSize.x, right.x);
                    AssertSamePhase(left.y + 128f / tileSize.y, nextZ.y);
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
