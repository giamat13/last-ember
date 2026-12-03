using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class BiomeTests
    {
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<WorldGenSettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        /// <summary>Share of land per biome over a 12 km square, averaged over a few seeds.</summary>
        private float[] Shares()
        {
            var count = new float[4];
            int total = 0;
            foreach (int seed in new[] { 1, 777, 12345, 98765 })
            {
                var noise = new WorldNoise(seed, settings);
                for (float z = -6000f; z < 6000f; z += 60f)
                    for (float x = -6000f; x < 6000f; x += 60f) { count[(int)noise.BiomeAt(x, z)]++; total++; }
            }
            for (int i = 0; i < 4; i++) count[i] /= total;
            return count;
        }

        [Test]
        public void BiomeSharesFollowTheLateIceAge()
        {
            var s = Shares();
            Debug.Log($"RiverValley {s[0]:P0}  Steppe {s[1]:P0}  Forest {s[2]:P0}  Mountains {s[3]:P0}");
            Assert.That(s[(int)Biome.Steppe], Is.InRange(0.37f, 0.53f));
            Assert.That(s[(int)Biome.Forest], Is.InRange(0.18f, 0.32f));
            Assert.That(s[(int)Biome.Mountains], Is.InRange(0.09f, 0.21f));
            Assert.That(s[(int)Biome.RiverValley], Is.InRange(0.09f, 0.21f));
        }

        [Test]
        public void SteppeHasFarFewerTreesThanForest()
        {
            var noise = new WorldNoise(12345, settings);
            float steppe = 0f, forest = 0f; int ns = 0, nf = 0;
            for (float z = -4000f; z < 4000f; z += 40f)
                for (float x = -4000f; x < 4000f; x += 40f)
                {
                    var b = noise.BiomeAt(x, z);
                    float trees = noise.Forest(x, z) > 0.05f ? 1f : 0f;
                    if (b == Biome.Steppe) { steppe += trees; ns++; }
                    else if (b == Biome.Forest) { forest += trees; nf++; }
                }
            Assert.That(steppe / ns, Is.LessThan(0.1f));
            Assert.That(forest / nf, Is.GreaterThan(0.6f));
        }

        [Test]
        public void FindsEveryBiomeAndThePointIsThatBiome()
        {
            var noise = new WorldNoise(12345, settings);
            foreach (Biome b in System.Enum.GetValues(typeof(Biome)))
            {
                Assert.That(noise.FindNearestBiome(0f, 0f, b, 12000f, out var p), Is.True, b.ToString());
                Assert.That(noise.BiomeAt(p.x, p.y), Is.EqualTo(b));
            }
        }
    }
}
