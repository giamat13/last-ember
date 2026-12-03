using UnityEditor;
using UnityEngine;
using LastEmber.Crafting;
public static class StickGrip
{
    /// <summary>heldPosition that puts the stick's own centreline (not its bounds centre) in the fist, gripped like the torch.</summary>
    public static string Run(string id, float gripFromCentre)
    {
        var it = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");
        var mesh = it.worldPrefab.GetComponentInChildren<MeshFilter>().sharedMesh;
        var b = mesh.bounds;
        // torch: the fist sits gripFromCentre toward -Z of the mesh centre (its offset (-0.199,0,-0.065) = 0.21 m along the shaft)
        float z = b.center.z - gripFromCentre;
        Vector2 sum = Vector2.zero; int n = 0;
        foreach (var v in mesh.vertices) if (Mathf.Abs(v.z - z) < 0.03f) { sum += new Vector2(v.x, v.y); n++; }
        var p = new Vector3(sum.x / n, sum.y / n, z);
        var held = -(Quaternion.Euler(it.heldEuler) * (p - b.center)) * it.heldScale;
        it.heldPosition = held;
        EditorUtility.SetDirty(it);
        AssetDatabase.SaveAssets();
        return $"{id} centreline at grip {p} bounds centre {b.center} -> heldPosition {held.ToString("F3")}";
    }
}
