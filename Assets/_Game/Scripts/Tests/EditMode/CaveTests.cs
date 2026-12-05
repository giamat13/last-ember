using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class CaveTests
    {
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void SameSeedSameCaves_AndSomeExist_AndNeverWithASpring()
        {
            var a = new WorldNoise(4242, settings);
            var b = new WorldNoise(4242, settings);
            int found = 0;
            for (int z = -15; z < 15; z++)
                for (int x = -15; x < 15; x++)
                {
                    bool ha = Caves.TryGet(a, settings, x, z, out var pa, out var ya);
                    Assert.AreEqual(ha, Caves.TryGet(b, settings, x, z, out var pb, out var yb));
                    if (!ha) continue;
                    found++;
                    Assert.AreEqual(pa, pb);
                    Assert.AreEqual(ya, yb);
                    Assert.IsFalse(HotSprings.TryGet(a, settings, x, z, out _));
                    // the tunnel runs uphill, into the hill
                    var q = Quaternion.Euler(0f, ya, 0f) * Vector3.forward * settings.caveLength * 0.5f;
                    Assert.Greater(a.Height(pa.x + q.x, pa.z + q.z), pa.y);
                    // what the cave changes stays inside its chunk
                    Assert.Greater(pa.x - x * settings.chunkSize, Caves.Reach(settings));
                    Assert.Greater((x + 1) * settings.chunkSize - pa.x, Caves.Reach(settings));
                }
            Assert.Greater(found, 0);
        }

        [Test]
        public void HillCoversTheTunnel_GroundInFrontIsLevel_FarAwayUntouched()
        {
            var m = new Vector3(10f, 50f, 10f);
            var hall = Caves.HallCentre(settings);
            Assert.GreaterOrEqual(Caves.Shape(settings, m, 0f, m.x + hall.x, m.z + hall.z, 40f), 50f + settings.caveHallHeight + settings.caveCover - 1e-3f);
            Assert.AreEqual(70f, Caves.Shape(settings, m, 0f, m.x + hall.x, m.z + hall.z, 70f), 1e-4f); // a real hill is never cut
            Assert.AreEqual(50f, Caves.Shape(settings, m, 0f, m.x, m.z - 2f, 53f), 1e-4f);
            Assert.AreEqual(43f, Caves.Shape(settings, m, 0f, m.x, m.z - Caves.Reach(settings), 43f), 1e-4f);
            Assert.IsTrue(Caves.IsHole(settings, m, 0f, m.x, m.z + 0.5f));
            Assert.IsFalse(Caves.IsHole(settings, m, 0f, m.x + hall.x, m.z + hall.z));
        }

        [Test]
        public void TunnelOpensIntoAHall_ThatClosesAtTheBack()
        {
            Assert.Greater(Caves.HalfWidth(settings, Caves.HallCentre(settings).z), Caves.HalfWidth(settings, 2f));
            Assert.AreEqual(0f, Caves.Height(settings, settings.caveLength), 1e-4f);
            Assert.IsTrue(Caves.Inside(settings, Caves.HallCentre(settings) + Vector3.up, 0f));
            Assert.IsFalse(Caves.Inside(settings, new Vector3(0f, 1f, -1f), 0f));
        }
    }
}
