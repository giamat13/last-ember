using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class FarLandTests
    {
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void SquaresCoverTheLandOnceAndLeaveShownChunksEmpty()
        {
            const float chunk = 128f, reach = 3000f, detail = 1.8f, chunksReach = 400f;
            var eye = new Vector3(-37f, 10f, 911f);
            float Distance(int x, int z, float size)
            {
                float dx = Mathf.Max(0f, x * size - eye.x, eye.x - (x + 1) * size), dz = Mathf.Max(0f, z * size - eye.z, eye.z - (z + 1) * size);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            bool Shown(Vector2Int c) => Distance(c.x, c.y, chunk) < 300f;   // real chunks are never shown beyond chunksReach

            var squares = new List<Vector3Int>();
            FarLand.PickSquares(eye, chunk, reach, detail, chunksReach, Shown, squares);

            var covered = new Dictionary<Vector2Int, int>();
            foreach (var s in squares)
                for (int z = 0; z < 1 << s.z; z++)
                    for (int x = 0; x < 1 << s.z; x++)
                    {
                        var c = new Vector2Int((s.x << s.z) + x, (s.y << s.z) + z);
                        covered.TryGetValue(c, out int n);
                        covered[c] = n + 1;
                    }

            foreach (var pair in covered)
            {
                Assert.AreEqual(1, pair.Value, $"chunk {pair.Key} is covered twice");
                Assert.IsFalse(Shown(pair.Key), $"chunk {pair.Key} is shown and also drawn far");
            }
            int r = Mathf.CeilToInt(reach / chunk) + 1, cx = Mathf.FloorToInt(eye.x / chunk), cz = Mathf.FloorToInt(eye.z / chunk);
            for (int z = cz - r; z <= cz + r; z++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (Distance(x, z, chunk) <= reach && !Shown(new Vector2Int(x, z)))
                        Assert.IsTrue(covered.ContainsKey(new Vector2Int(x, z)), $"hole at chunk {x},{z}");
        }

        [Test]
        public void SketchHasTheHeightsOfTheRealChunk()
        {
            var noise = new WorldNoise(12345, settings);
            var ctx = new ChunkGenContext { treeKinds = 6, rockKinds = 6, pickableRockVariant = -1, spawn = new Vector3(1e6f, 0f, 1e6f), spawnToWater = Vector3.forward };
            // a sketch leaves out springs and caves, so compare on a chunk that has neither
            ChunkData real = null;
            for (int cx = 3; cx < 20; cx++)
            {
                real = WorldChunkGenerator.Generate(noise, settings, ctx, cx, -2);
                if (!real.hotSpring.HasValue && !real.cave.HasValue) break;
            }
            Assert.IsFalse(real.hotSpring.HasValue || real.cave.HasValue);

            foreach (int chunks in new[] { 1, 4 })
            {
                const int res = 17;
                var sketch = WorldChunkGenerator.Sketch(noise, settings, real.origin, chunks * settings.chunkSize, res);
                int inside = (res - 1) / chunks;    // the samples that fall on the real chunk
                for (int z = 0; z <= inside; z++)
                    for (int x = 0; x <= inside; x++)
                    {
                        float wx = real.origin.x + x * sketch.spacing, wz = real.origin.z + z * sketch.spacing;
                        Assert.AreEqual(real.HeightAt(wx, wz), sketch.heightsExt[z + 1, x + 1], 0.01f, $"{chunks} chunks, sample {x},{z}");
                    }
            }
        }
    }
}
