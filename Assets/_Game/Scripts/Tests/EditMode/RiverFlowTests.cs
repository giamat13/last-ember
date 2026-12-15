using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class RiverFlowTests
    {
        private WorldGenSettings settings;
        private WorldNoise noise;

        [SetUp] public void SetUp()
        {
            settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
            noise = new WorldNoise(12345, settings);
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        private Vector2 Flow(Vector2 p) => noise.RiverFlow(p.x, p.y, noise.Height(p.x, p.y));

        private Vector2 RiverMiddle()
        {
            for (float r = 0; r < 6000; r += 8)
                for (int a = 0; a < 32; a++)
                {
                    var p = new Vector2(Mathf.Cos(a * Mathf.PI / 16), Mathf.Sin(a * Mathf.PI / 16)) * r;
                    if (noise.RiverDistance(p.x, p.y) < 0.8f && Flow(p).magnitude > 0.2f) return p;
                }
            Assert.Fail("no river found");
            return default;
        }

        [Test] public void Flow_KeepsOneDirectionDownTheRiver()
        {
            var p = RiverMiddle();
            var dir = Flow(p).normalized;
            for (int i = 0; i < 60; i++)
            {
                p += dir * 3f;
                var f = Flow(p);
                if (f.sqrMagnitude < 1e-4f) break;   // the river widened into a lake
                Assert.Greater(Vector2.Dot(f.normalized, dir), 0.5f, $"the current turned back at step {i}");
                dir = f.normalized;
            }
        }

        [Test] public void Flow_IsFasterInTheMiddleThanAtTheBank()
        {
            var p = RiverMiddle();
            var f = Flow(p);
            var across = new Vector2(-f.y, f.x).normalized;
            float half = settings.riverHalfWidth;
            // walk across until the river is near its bank
            var bank = p;
            for (float s = 0; s < half * 3 && noise.RiverDistance(bank.x, bank.y) < half * 0.9f; s += 0.25f) bank = p + across * s;
            Assert.Less(Flow(bank).magnitude, f.magnitude);
        }

        [Test] public void Flow_IsStillAwayFromRivers()
        {
            for (float x = -3000; x < 3000; x += 97)
            {
                float z = x * 0.37f;
                if (noise.RiverDistance(x, z) > settings.riverHalfWidth + settings.riverFlowFade + 0.5f)
                    Assert.AreEqual(Vector2.zero, noise.RiverFlow(x, z, settings.waterLevel - 1f));
            }
        }
    }
}
