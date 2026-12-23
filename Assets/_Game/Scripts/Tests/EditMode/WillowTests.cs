using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class WillowTests
    {
        /// <summary>Willows stand by rivers only, and older worlds keep every tree at its place in the list (saves use the index).</summary>
        [Test]
        public void WillowsReplaceRiverBirchesWithoutMovingAnyTree()
        {
            var s = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
            Assert.AreEqual(8, s.treePrefabs.Length);
            var noise = new WorldNoise(12345, s);
            ChunkGenContext Context(int kinds) => new ChunkGenContext { treeKinds = kinds, rockKinds = 6, pickableRockVariant = -1, spawn = new Vector3(1e6f, 0f, 1e6f), spawnToWater = Vector3.forward };
            Assert.IsTrue(noise.FindNearestBiome(0f, 0f, Biome.River, 20000f, out var p));
            int cx = Mathf.FloorToInt(p.x / s.chunkSize), cz = Mathf.FloorToInt(p.y / s.chunkSize), willows = 0;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var before = WorldChunkGenerator.Generate(noise, s, Context(6), cx + dx, cz + dz);
                    var now = WorldChunkGenerator.Generate(noise, s, Context(8), cx + dx, cz + dz);
                    Assert.AreEqual(before.trees.Length, now.trees.Length);
                    for (int i = 0; i < now.trees.Length; i++)
                    {
                        var t = now.trees[i];
                        Assert.AreEqual(before.trees[i].position, t.position);
                        if (t.prototypeIndex < WorldChunkGenerator.FirstWillow) { Assert.AreEqual(before.trees[i].prototypeIndex, t.prototypeIndex); continue; }
                        willows++;
                        Assert.AreEqual(2, before.trees[i].prototypeIndex % 3, "only birches turn into willows");
                        Assert.LessOrEqual(now.RiverDistanceAt(now.origin.x + t.position.x * s.chunkSize, now.origin.z + t.position.z * s.chunkSize), s.riverHalfWidth + s.willowReach + 0.1f);
                    }
                }
            Debug.Log($"willows in 9 chunks: {willows}");
            Assert.Greater(willows, 5);
            Object.DestroyImmediate(s);
        }
    }
}
