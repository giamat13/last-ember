using System.Text;
using UnityEditor;
using UnityEngine;
public static class TrunkCheck
{
    /// <summary>Tree collider radius vs. the bark mesh radius at eye height (1.2-1.8 m), bark submeshes only.</summary>
    public static string Run()
    {
        var sb = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("PF_Tree_ t:Prefab"))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var cap = go.GetComponent<CapsuleCollider>();
            var mf = go.GetComponentInChildren<MeshFilter>();
            if (cap == null || mf == null) continue;
            var m = mf.sharedMesh; var v = m.vertices; var t = mf.transform;
            float maxR = 0f, minR = 9f, sum = 0f; int n = 0;
            for (int sm = 0; sm < m.subMeshCount - 1; sm++)
                foreach (int i in m.GetIndices(sm))
                {
                    var w = go.transform.InverseTransformPoint(t.TransformPoint(v[i]));
                    if (w.y < 1.2f || w.y > 1.8f) continue;
                    float r = new Vector2(w.x, w.z).magnitude;
                    if (r > 0.8f) continue;
                    maxR = Mathf.Max(maxR, r); minR = Mathf.Min(minR, r); sum += r; n++;
                }
            sb.AppendLine($"{go.name} cap={cap.radius:F3} bark min={minR:F3} avg={(n > 0 ? sum / n : 0f):F3} max={maxR:F3}");
        }
        return sb.ToString();
    }
}
