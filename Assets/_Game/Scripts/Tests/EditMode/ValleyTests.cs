using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class ValleyTests
    {
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(BiomeTests.SettingsPath));
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void SameSeedSameValley_PassLowerThanRim_GoneWhereSomethingWasBuilt()
        {
            var valleys = new WorldNoise(4242, settings).Valleys;
            Assert.IsTrue(valleys.TryFindNearest(Vector3.zero, out var v));
            Assert.IsTrue(new WorldNoise(4242, settings).Valleys.TryFindNearest(Vector3.zero, out var same));
            Assert.AreEqual(v.centre, same.centre);
            Assert.GreaterOrEqual(v.centre.magnitude, settings.valleyMinFromStart);

            float d = settings.valleyRadius + settings.valleyRimWidth;
            var dir = new Vector2(Mathf.Cos(v.passAngle), Mathf.Sin(v.passAngle));
            Vector2 pass = v.centre + dir * d, wall = v.centre - dir * d;
            Assert.Less(valleys.Shape(v, d, pass.x, pass.y, 0f, 0f), valleys.Shape(v, d, wall.x, wall.y, 0f, 0f) - 20f);
            Assert.Greater(valleys.StormAt(new Vector3(pass.x, 0f, pass.y)), 0.9f);

            valleys.BlockNear(new Vector3(v.centre.x, 0f, v.centre.y));
            Assert.IsFalse(valleys.TryAt(v.centre.x, v.centre.y, out _, out _));
        }
    }
}
