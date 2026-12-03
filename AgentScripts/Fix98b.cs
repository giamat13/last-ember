using UnityEditor;
using LastEmber.Crafting;
public static class Fix98b
{
    /// <summary>Sets the new recipe flags on the existing assets (the builder sets them on a full rebuild).</summary>
    public static string Run()
    {
        string log = "";
        foreach (var guid in AssetDatabase.FindAssets("t:RecipeDefinition"))
        {
            var r = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (r.id == "cairn") { r.drawShape = true; r.canTakeApart = true; }
            else if (r.id == "campfire") r.canTakeApart = true;
            else continue;
            EditorUtility.SetDirty(r); log += r.id + " ";
        }
        AssetDatabase.SaveAssets();
        return log;
    }
}
