using UnityEditor;
// renews the graphics assets (materials, prefabs); trees = true also takes the pictures of the far trees again
public static class GfxBuild
{
    public static string Run(bool trees)
    {
        var w = System.Diagnostics.Stopwatch.StartNew();
        AssetDatabase.Refresh();
        LastEmber.EditorTools.PrototypeBuilder.UpdateGraphics();
        string s = "updated " + w.Elapsed.TotalSeconds.ToString("F0") + " s";
        if (trees) { LastEmber.EditorTools.FarTreeBaker.Bake(); s += ", trees " + w.Elapsed.TotalSeconds.ToString("F0") + " s"; }
        return s;
    }
}
