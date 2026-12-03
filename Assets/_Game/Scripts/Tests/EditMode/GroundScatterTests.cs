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
            settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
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
        public void NettleGrowsOnTheRiverBanks()
        {
            int band = 0, total = 0;
            foreach (var d in Chunks())
                for (float x = 1f; x < settings.chunkSize - 1f; x += 4f)
                    for (float z = 1f; z < settings.chunkSize - 1f; z += 4f)
                    {
                        float wx = d.origin.x + x, wz = d.origin.z + z;
                        total++;
                        float h = d.HeightAt(wx, wz);
                        if (h > settings.waterLevel + 0.1f && h <= settings.waterLevel + 4f && d.SlopeAt(wx, wz) <= settings.tallGrassMaxSlope) band++;
                    }
            Debug.Log($"NETTLE-DIAG band={band} total={total}");
            Assert.IsTrue(Chunks().Any(d => d.objects.Any(o => o.kind == GroundObjectKind.Nettle)));
        }

        [Test]
        public void NettleIsHalfAsCommonAsMud()
        {
            Assert.AreEqual(6, settings.mudPerChunk);
            Assert.AreEqual(3, settings.nettlePatchesPerChunk);
        }

        [Test]
        public void NettleUsesTheMudRiverBankRules()
        {
            foreach (var d in Chunks())
            {
                foreach (var o in d.objects.Where(o => o.kind == GroundObjectKind.Nettle))
                {
                    float rd = d.RiverDistanceAt(o.position.x, o.position.z) - settings.riverHalfWidth;
                    float h = d.HeightAt(o.position.x, o.position.z);
                    Assert.GreaterOrEqual(rd, settings.mudBankDistance.x);
                    Assert.LessOrEqual(rd, settings.mudBankDistance.y);
                    Assert.GreaterOrEqual(h, settings.waterLevel + 0.05f);
                    Assert.LessOrEqual(h, settings.waterLevel + settings.mudMaxHeight);
                    Assert.LessOrEqual(d.SlopeAt(o.position.x, o.position.z), settings.mudMaxSlope);
                }
            }
        }

        [Test]
        public void TallGrassGrowsInTheWorld()
        {
            Assert.IsTrue(Chunks().Any(d => d.objects.Any(o => o.kind == GroundObjectKind.TallGrass)));
        }

        [Test]
        public void NewScatterDoesNotShiftTheIdsOfOtherThings()
        {
            List<(int, GroundObjectKind, Vector3)> Others() => Chunks().SelectMany(d => d.objects)
                .Where(o => o.kind != GroundObjectKind.TallGrass && o.kind != GroundObjectKind.Mud).Select(o => (o.id, o.kind, o.position)).ToList();
            var with = Others();
            settings.tallGrassPatchesPerChunk = 0;
            settings.mudPerChunk = 0;
            CollectionAssert.AreEqual(Others(), with);
        }

        [Test]
        public void MudLiesOnlyOnRiverBanks()
        {
            int found = 0;
            foreach (var d in Chunks())
                foreach (var o in d.objects.Where(o => o.kind == GroundObjectKind.Mud))
                {
                    found++;
                    float fromEdge = d.RiverDistanceAt(o.position.x, o.position.z) - settings.riverHalfWidth;
                    Assert.That(fromEdge, Is.InRange(settings.mudBankDistance.x, settings.mudBankDistance.y));
                    Assert.Greater(o.position.y, settings.waterLevel);
                    // it lies along the ground, not level in the air
                    var up = Quaternion.Euler(o.tiltX, o.yaw, o.tiltZ) * Vector3.up;
                    Assert.Less(Vector3.Angle(up, Vector3.up), settings.mudMaxSlope + 8f);
                }
            Assert.Greater(found, 0);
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

        [Test]
        public void LakeFloorHasWeedRocksAndReeds()
        {
            Assert.IsTrue(noise.FindNearestBiome(0f, 0f, Biome.Lake, 20000f, out var lake), "no lake");
            var ctx = new ChunkGenContext { treeKinds = 6, rockKinds = 6, pickableRockVariant = PickableRock,
                spawn = new Vector3(-100000f, 0f, -100000f), spawnToWater = Vector3.forward };
            int cx = Mathf.FloorToInt(lake.x / settings.chunkSize), cz = Mathf.FloorToInt(lake.y / settings.chunkSize);
            var objs = new List<GroundObject>();
            for (int z = -3; z <= 3; z++)
                for (int x = -3; x <= 3; x++)
                    objs.AddRange(WorldChunkGenerator.Generate(noise, settings, ctx, cx + x, cz + z).objects);
            float water = settings.waterLevel;
            var weed = objs.Where(o => o.kind == GroundObjectKind.Pondweed).ToList();
            Assert.Greater(weed.Count, 20, "pondweed");
            Assert.IsTrue(weed.All(o => o.position.y < water), "pondweed above water");
            Assert.Greater(objs.Count(o => o.kind == GroundObjectKind.Reeds), 5, "reeds");
            Assert.Greater(objs.Count(o => o.kind == GroundObjectKind.Rock && o.position.y < water - 0.3f), 5, "lake-bed rocks");
        }
    }
}
