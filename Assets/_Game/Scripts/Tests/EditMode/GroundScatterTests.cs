using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class GroundScatterTests
    {
        private const int PickableRock = 5;
        private WorldGenSettings settings;
        private WorldNoise noise;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WorldGenSettings>();
            noise = new WorldNoise(12345, settings);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        private List<ChunkData> Chunks()
        {
            var ctx = new ChunkGenContext
            {
                treeKinds = 6, rockKinds = 6, pickableRockVariant = PickableRock,
                spawn = new Vector3(-100000f, 0f, -100000f), spawnToWater = Vector3.forward, clearRadius = 14f,
            };
            var list = new List<ChunkData>();
            for (int z = -3; z <= 3; z++)
                for (int x = -3; x <= 3; x++)
                    list.Add(WorldChunkGenerator.Generate(noise, settings, ctx, x * 2, z * 2));
            return list;
        }

        private bool IsLand(ChunkData d) => d.minHeight > settings.waterLevel + 1f;

        [Test]
        public void EveryDryChunkHasPlentyOfStones()
        {
            var land = Chunks().Where(IsLand).ToList();
            Assert.IsNotEmpty(land);
            foreach (var d in land)
                Assert.Greater(d.objects.Count(o => o.kind == GroundObjectKind.Stone), 60, $"chunk {d.cx},{d.cz}");
        }

        [Test]
        public void SticksFollowTheTrees()
        {
            foreach (var d in Chunks().Where(c => c.trees.Length > 20))
                Assert.Greater(d.objects.Count(o => o.kind == GroundObjectKind.Stick), d.trees.Length, $"chunk {d.cx},{d.cz}");
        }

        [Test]
        public void IdsAreUniqueInsideAChunk()
        {
            foreach (var d in Chunks())
                Assert.AreEqual(d.objects.Count, d.objects.Select(o => o.id).Distinct().Count());
        }

        [Test]
        public void PickableRocksLieOnTheGroundNotInIt()
        {
            foreach (var d in Chunks())
                foreach (var o in d.objects.Where(o => o.kind == GroundObjectKind.Rock && o.variant == PickableRock))
                    Assert.GreaterOrEqual(o.position.y, d.HeightAt(o.position.x, o.position.z) - 0.01f);
        }

        [Test]
        public void PickableRocksAreSmallEnoughToCarry()
        {
            var small = Chunks().SelectMany(d => d.objects)
                .Where(o => o.kind == GroundObjectKind.Rock && o.variant == PickableRock).ToList();
            Assert.IsNotEmpty(small);
            foreach (var o in small) Assert.LessOrEqual(o.scale, settings.pickableRockScale.y);
        }
    }
}
