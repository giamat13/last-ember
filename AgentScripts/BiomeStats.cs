using System.Text;
using UnityEngine;
using LastEmber.World;
public static class BiomeStats
{
    public static string Run()
    {
        var w = WorldStreamer.Instance; var noise = w.Noise; var s = w.Settings;
        var ctx = new ChunkGenContext { treeKinds = 6, rockKinds = 6, pickableRockVariant = -1, spawn = new Vector3(1e7f, 0, 1e7f), spawnToWater = Vector3.forward };
        var trees = new float[BiomeMap.Count]; var n = new int[BiomeMap.Count]; var spruce = new float[BiomeMap.Count];
        for (int cz = -40; cz < 40; cz += 3)
            for (int cx = -40; cx < 40; cx += 3)
            {
                var d = WorldChunkGenerator.Generate(noise, s, ctx, cx, cz);
                var b = d.MainBiome(d.origin.x + 64, d.origin.z + 64); bool inside = true;
                for (int k = 0; k < 4; k++) inside &= d.MainBiome(d.origin.x + 128 * (k % 2), d.origin.z + 128 * (k / 2)) == b;
                if (!inside) continue;
                n[(int)b]++; trees[(int)b] += d.trees.Length;
                foreach (var t in d.trees) if (t.prototypeIndex % 3 == 0) spruce[(int)b]++;
            }
        var sb = new StringBuilder();
        for (int i = 0; i < n.Length; i++) sb.Append($"{(Biome)i}: chunks {n[i]} trees/chunk {(n[i] > 0 ? trees[i] / n[i] : 0):0} spruce% {(trees[i] > 0 ? 100 * spruce[i] / trees[i] : 0):0}\n");
        return sb.ToString();
    }
}
