using NUnit.Framework;
using UnityEngine;
using LastEmber.World;

namespace LastEmber.Tests
{
    public class BiomeTests
    {
        public const string SettingsPath = "Assets/_Game/Data/World/WG_Default.asset";
        private WorldGenSettings settings;

        [SetUp] public void SetUp() => settings = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<WorldGenSettings>(SettingsPath));
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        /// <summary>Share of each biome over a big area, averaged over a few seeds.</summary>
        private float[] Shares(float area = 30000f, float step = 150f)
        {
            var s = new float[BiomeMap.Count];
            int n = 0;
            foreach (int seed in new[] { 1, 777, 424242 })
            {
                var noise = new WorldNoise(seed, settings);
                for (float z = -area / 2; z < area / 2; z += step)
                    for (float x = -area / 2; x < area / 2; x += step) { s[(int)noise.BiomeAt(x, z)]++; n++; }
            }
            for (int i = 0; i < s.Length; i++) s[i] /= n;
            return s;
        }

        [Test]
        public void EveryBiomeAppearsInRealisticShares()
        {
            var s = Shares();
            string log = "";
            for (int i = 0; i < s.Length; i++) log += $"{(Biome)i} {s[i]:P0}  ";
            Debug.Log(log);
            Assert.That(s[(int)Biome.Steppe], Is.InRange(0.22f, 0.5f), log);
            Assert.That(s[(int)Biome.Forest], Is.InRange(0.12f, 0.32f), log);
            Assert.That(s[(int)Biome.ForestSteppe], Is.InRange(0.07f, 0.25f), log);
            Assert.That(s[(int)Biome.Tundra], Is.InRange(0.04f, 0.2f), log);
            Assert.That(s[(int)Biome.Mountains], Is.InRange(0.04f, 0.2f), log);
            Assert.That(s[(int)Biome.River], Is.InRange(0.005f, 0.08f), log);
            Assert.That(s[(int)Biome.Bog], Is.InRange(0.02f, 0.15f), log);
        }

        [Test]
        public void ForbiddenNeighboursNeverTouch()
        {
            var noise = new WorldNoise(12345, settings);
            const float step = 16f, area = 12000f;
            for (float z = -area / 2; z < area / 2; z += step)
                for (float x = -area / 2; x < area / 2; x += step)
                {
                    var a = noise.Biomes.LandBiomeAt(x, z);
                    var def = noise.Biomes.Get(a);
                    foreach (var b in new[] { noise.Biomes.LandBiomeAt(x + step, z), noise.Biomes.LandBiomeAt(x, z + step) })
                        Assert.IsFalse(def.Forbids(b) || noise.Biomes.Get(b).Forbids(a), $"{a} touches {b} at {x},{z}");
                }
        }

        [Test]
        public void LakesHoldWater()
        {
            var noise = new WorldNoise(12345, settings);
            int lake = 0, wet = 0;
            for (float z = -6000f; z < 6000f; z += 40f)
                for (float x = -6000f; x < 6000f; x += 40f)
                    if (noise.BiomeAt(x, z) == Biome.Lake) { lake++; if (noise.IsUnderWater(x, z)) wet++; }
            Assert.Greater(lake, 0, "no lake");
            Assert.Greater(wet / (float)lake, 0.4f, $"only {wet} of {lake} lake points are under water");
        }

        [Test]
        public void BogIsFlatWithPools()
        {
            var noise = new WorldNoise(12345, settings);
            int bog = 0, wet = 0, flat = 0;
            for (float z = -6000f; z < 6000f; z += 40f)
                for (float x = -6000f; x < 6000f; x += 40f)
                {
                    if (noise.Biomes.LandBiomeAt(x, z) != Biome.Bog || noise.RiverDistance(x, z) < 60f) continue;
                    bog++;
                    float h = noise.Height(x, z) - settings.waterLevel;
                    if (h < -0.05f) wet++;
                    if (h > -2f && h < 2f) flat++;
                }
            Assert.Greater(bog, 0, "no bog");
            Assert.That(wet / (float)bog, Is.InRange(0.1f, 0.7f), $"{wet} of {bog} bog points under water");
            Assert.Greater(flat / (float)bog, 0.7f, $"only {flat} of {bog} bog points near the water level");
        }

        [Test]
        public void EveryBiomeCanBeFound()
        {
            var noise = new WorldNoise(12345, settings);
            for (int b = 0; b < BiomeMap.Count; b++)
            {
                Assert.IsTrue(noise.FindNearestBiome(0f, 0f, (Biome)b, 20000f, out var p), $"{(Biome)b} not found");
                Assert.AreEqual((Biome)b, noise.BiomeAt(p.x, p.y));
            }
        }

        [Test]
        public void ForestIsFullOfTreesAndSteppeIsOpen()
        {
            var noise = new WorldNoise(12345, settings);
            var ctx = new ChunkGenContext { treeKinds = 6, rockKinds = 6, pickableRockVariant = -1, spawn = new Vector3(1e6f, 0f, 1e6f), spawnToWater = Vector3.forward };
            float Trees(Biome b)
            {
                Assert.IsTrue(noise.FindNearestBiome(0f, 0f, b, 30000f, out var p));
                // a point deep inside: the nearest point plus a step away from where we came from
                float size = settings.chunkSize;
                int cx = Mathf.FloorToInt(p.x / size), cz = Mathf.FloorToInt(p.y / size);
                float best = 0f;
                for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        var d = WorldChunkGenerator.Generate(noise, settings, ctx, cx + dx, cz + dz);
                        bool inside = true; // the whole chunk in this biome, not on a border
                        for (int k = 0; k <= 4; k++) inside &= d.MainBiome(d.origin.x + size * (k == 4 ? 0.5f : k % 2), d.origin.z + size * (k == 4 ? 0.5f : k / 2)) == b;
                        if (inside) best = Mathf.Max(best, d.trees.Length);
                    }
                return best;
            }
            float forest = Trees(Biome.Forest), steppe = Trees(Biome.Steppe);
            Debug.Log($"trees per chunk: forest {forest}, steppe {steppe}");
            Assert.That(forest, Is.GreaterThan(120f));
            Assert.That(steppe, Is.LessThan(25f)); // a few lone trees
        }
    }
}
