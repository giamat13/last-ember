using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class HotSpringTests
    {
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
            RiverWater.Level = float.NegativeInfinity;
            RiverWater.FreezeOverride = null;
            IceHoles.Clear();
        }

        [Test]
        public void SameSeedSameSprings_AndSomeExist()
        {
            var a = new WorldNoise(4242, settings);
            var b = new WorldNoise(4242, settings);
            int found = 0;
            for (int z = -15; z < 15; z++)
                for (int x = -15; x < 15; x++)
                {
                    bool ha = HotSprings.TryGet(a, settings, x, z, out var pa);
                    Assert.AreEqual(ha, HotSprings.TryGet(b, settings, x, z, out var pb));
                    if (!ha) continue;
                    found++;
                    Assert.AreEqual(pa, pb);
                    // inside its own chunk, on dry ground
                    Assert.AreEqual(x, Mathf.FloorToInt(pa.x / settings.chunkSize));
                    Assert.AreEqual(z, Mathf.FloorToInt(pa.z / settings.chunkSize));
                    Assert.Greater(pa.y, settings.waterLevel);
                }
            Assert.Greater(found, 0, "no hot spring in 900 chunks");
        }

        [Test]
        public void Dig_MakesBowl_NeverRaises()
        {
            var c = new Vector3(10f, 50f, 10f);
            Assert.AreEqual(50f - settings.hotSpringDepth, HotSprings.Dig(settings, c, 10f, 10f, 50f), 1e-4f);
            Assert.AreEqual(40f, HotSprings.Dig(settings, c, 10f, 10f, 40f), 1e-4f);
            Assert.AreEqual(55f, HotSprings.Dig(settings, c, 10f + settings.hotSpringRadius + 0.1f, 10f, 55f), 1e-4f);
        }

        [Test]
        public void InWater_OnlyBelowTheSurfaceAndInsideThePool()
        {
            var c = new Vector3(10f, 50f, 10f);
            var bottom = new Vector3(10f, 50f - settings.hotSpringDepth, 10f);
            Assert.IsTrue(HotSprings.InWater(settings, c, bottom, 0.15f));
            Assert.IsFalse(HotSprings.InWater(settings, c, c, 0.15f), "standing above the water");
            Assert.IsFalse(HotSprings.InWater(settings, c, bottom + new Vector3(settings.hotSpringRadius, 0f, 0f), 0.15f));
        }

        [Test]
        public void FrozenWater_NoDepth_ButBedStillUnderWater()
        {
            RiverWater.Level = 20f;
            var feet = new Vector3(0f, 18.5f, 0f);
            RiverWater.FreezeOverride = false;
            Assert.AreEqual(1.5f, RiverWater.DepthAt(feet), 1e-4f);
            RiverWater.FreezeOverride = true;
            Assert.IsTrue(RiverWater.Frozen);
            Assert.AreEqual(0f, RiverWater.DepthAt(feet));
            Assert.AreEqual(1.5f, RiverWater.BedDepthAt(feet), 1e-4f);
        }

        [Test]
        public void BlowsBreakAHole_YouFallInThere_ItFreezesOver()
        {
            RiverWater.Level = 20f;
            RiverWater.FreezeOverride = true;
            IceHoles.Radius = 0.8f;
            var spot = new Vector3(5f, 20f, 5f);
            Assert.IsFalse(IceHoles.Hit(spot, 8f, 20f));
            Assert.IsFalse(IceHoles.Hit(spot + new Vector3(3f, 0f, 0f), 8f, 20f), "a blow far away is another crack");
            Assert.IsFalse(IceHoles.Hit(spot + new Vector3(0.3f, 0f, 0f), 8f, 20f));
            Assert.IsTrue(IceHoles.Hit(spot, 8f, 20f));
            IceHoles.Add(spot, 10.0);
            var feet = new Vector3(5.2f, 18.5f, 5f);
            Assert.IsFalse(RiverWater.FrozenAt(feet));
            Assert.AreEqual(1.5f, RiverWater.DepthAt(feet), 1e-4f);
            Assert.IsTrue(RiverWater.FrozenAt(new Vector3(7f, 18.5f, 5f)));
            IceHoles.Prune(9.0);
            Assert.AreEqual(1, IceHoles.Count);
            IceHoles.Prune(10.0);
            Assert.AreEqual(0, IceHoles.Count);
            Assert.IsTrue(RiverWater.FrozenAt(feet));
        }
    }
}
