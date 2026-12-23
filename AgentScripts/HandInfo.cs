using UnityEngine; using LastEmber.Player;
public static class HandInfo { public static string Run() { string s = "";
 foreach (var r in PlayerContext.Local.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.enabled) s += $"{r.name} {r.sharedMesh.name} tris {r.sharedMesh.triangles.Length/3} vis {r.isVisible} mats {string.Join(",", System.Array.ConvertAll(r.sharedMaterials, m => m.name + "/" + m.shader.name + "/" + (m.mainTexture ? m.mainTexture.name + m.mainTexture.width : "-")))}\n"; return s; } }
