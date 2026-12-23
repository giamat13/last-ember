using UnityEditor;
using LastEmber.Core;
// the same distances and amounts as in PrototypeBuilder (without rebuilding all the game data)
public static class GfxLevels
{
    public static string Run()
    {
        string s = ""; float[] trees = { 130f, 200f, 280f, 400f }, grass = { 0.5f, 0.65f, 0.85f, 1f }, grassEnd = { 38f, 60f, 90f, 120f }; string[] n = { "Low", "Medium", "High", "Ultra" };
        for (int i = 0; i < 4; i++)
        {
            var q = AssetDatabase.LoadAssetAtPath<QualityProfile>($"Assets/_Game/Data/Quality/Quality_{i}_{n[i]}.asset");
            q.treeDistance = trees[i]; q.grassDensity = grass[i]; q.grassDistance = grassEnd[i]; EditorUtility.SetDirty(q); s += q.name + " " + q.treeDistance + "; ";
        }
        AssetDatabase.SaveAssets();
        return s;
    }
}
