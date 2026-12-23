using System.Linq; using System.Text; using UnityEditor; using UnityEngine; using LastEmber.World;
public static class Info
{
    public static string Trees()
    {
        var s = AssetDatabase.LoadAssetAtPath<WorldGenSettings>("Assets/_Game/Data/World/WG_Default.asset");
        var b = new StringBuilder();
        foreach (var p in s.treePrefabs)
        {
            var g = p.GetComponent<LODGroup>();
            b.Append(p.name).Append(" fade ").Append(g != null ? g.fadeMode.ToString() : "-").Append(" size ").Append(g != null ? g.size.ToString("0.0") : "").Append('\n');
            if (g != null) foreach (var l in g.GetLODs())
                b.Append("  ").Append(l.screenRelativeTransitionHeight.ToString("0.000")).Append(": ").Append(string.Join(", ", l.renderers.Where(r => r != null).Select(r => { var m = r.GetComponent<MeshFilter>()?.sharedMesh; return r.name + " " + (m != null ? m.triangles.Length / 3 + "t/" + m.vertexCount + "v" : "?") + " [" + string.Join(",", r.sharedMaterials.Select(x => x != null ? x.name : "null")) + "] sh " + r.shadowCastingMode; }))).Append('\n');
        }
        b.Append("chunk ").Append(s.chunkSize).Append(" cell ").Append(s.biomeCellSize).Append(" water ").Append(s.waterLevel).Append(" terrainH ").Append(s.terrainHeight).Append(" treeLine ").Append(s.treeLine).Append(" base ").Append(s.baseHeight).Append(" cont ").Append(s.continentalAmplitude).Append(" jobs ").Append(s.maxParallelJobs).Append(" cache ").Append(s.maxCachedChunks).Append('\n');
        foreach (var d in s.biomes) b.Append(d.biome).Append(" off ").Append(d.heightOffset).Append(" hills ").Append(d.hillAmplitude).Append(" ridge ").Append(d.ridgeAmplitude).Append(" trees ").Append(d.treeDensity).Append(" sp ").Append(d.treeSpecies).Append(" scale ").Append(d.treeScale).Append(" grass ").Append(d.grass).Append(" dens ").Append(d.grassDensity).Append(" dry ").Append(d.Dryness.ToString("0.00")).Append(" w ").Append(d.weight).Append('\n');
        return b.ToString();
    }
}
