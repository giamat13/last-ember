using UnityEditor;
public static class Reimport { public static string Folder(string path) { AssetDatabase.Refresh(); AssetDatabase.ImportAsset(path, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); return "imported " + path; } }
