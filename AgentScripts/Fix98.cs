using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
public static class Fix98
{
    public static string Run()
    {
        var radii = new System.Collections.Generic.Dictionary<string, float>
            { { "Pine_A", 0.36f }, { "Birch_A", 0.17f }, { "Pine_B", 0.24f }, { "Birch_B", 0.125f } };
        foreach (var kv in radii)
        {
            string path = $"Assets/_Game/Prefabs/World/PF_Tree_{kv.Key}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            root.GetComponent<CapsuleCollider>().radius = kv.Value;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        var stick = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Game/Data/Items/Item_stick.asset");
        stick.grip = HandGrip.Torch; stick.heldEuler = new Vector3(0f, -110f, 0f); stick.heldPosition = new Vector3(-0.199f, 0f, -0.065f);
        EditorUtility.SetDirty(stick);
        AssetDatabase.SaveAssets();
        return "ok";
    }
}
