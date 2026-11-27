// Re-imports the Blender textures and models so the current ArtImportRules apply to them.
UnityEditor.AssetDatabase.Refresh();
int n = 0;
foreach (var root in new[] { "Assets/_Game/Art/Textures/Models", "Assets/_Game/Art/Models" })
{
    foreach (var guid in UnityEditor.AssetDatabase.FindAssets("", new[] { root }))
    {
        string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
        if (UnityEditor.AssetDatabase.IsValidFolder(path)) continue;
        UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
        n++;
    }
}
return "reimported " + n;
