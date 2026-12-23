using UnityEngine; using System.Linq;
// how much grass really stands round the player (within 20 m), per layer
public static class GrassInfo
{
    public static string Run()
    {
        var me = Camera.main.transform.position; string s = $"me {me:F1} density scale {Terrain.activeTerrains.First().detailObjectDensity} dist {Terrain.activeTerrains.First().detailObjectDistance}\n";
        foreach (var t in Terrain.activeTerrains)
        {
            var d = t.terrainData; var o = t.transform.position;
            if (me.x < o.x - 20 || me.z < o.z - 20 || me.x > o.x + 148 || me.z > o.z + 148) continue;
            s += $"{t.name} detailRes {d.detailResolution} mode {d.detailScatterMode}";
            for (int l = 0; l < d.detailPrototypes.Length; l++)
            {
                var a = d.GetDetailLayer(0, 0, d.detailWidth, d.detailHeight, l); int n = 0, cells = 0, inside = 0;
                for (int y = 0; y < d.detailHeight; y++) for (int x = 0; x < d.detailWidth; x++)
                {
                    float dx = o.x + (x + .5f) * 128f / d.detailWidth - me.x, dz = o.z + (y + .5f) * 128f / d.detailHeight - me.z;
                    if (dx * dx + dz * dz > 400) continue; inside++; n += a[y, x]; if (a[y, x] > 0) cells++;
                }
                if (n > 0) s += $" | {l} {d.detailPrototypes[l].prototype.name}: {n} in {cells}/{inside} cells";
            }
            s += "\n";
        }
        return s;
    }
}
