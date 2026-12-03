using UnityEngine;
public static class Probe
{
    public static string Run()
    {
        var st = Object.FindAnyObjectByType<LastEmber.World.WorldStreamer>();
        int n = 0, all = 0;
        foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
        { if (!g.name.StartsWith("PF_Tree")) continue; all++; var x = g.transform.eulerAngles.x; if (x > 60 && x < 100) n++; }
        return $"fallenSetting={st.Settings.fallenTreesPerChunk} trees={all} fallen={n}";
    }
}
