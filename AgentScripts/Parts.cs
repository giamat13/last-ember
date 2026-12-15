using UnityEditor; using UnityEngine; using System.Text; using System.Linq; using System.Collections.Generic;
public static class Parts {
  public static List<List<int>> Components(Mesh m) {
    var v = m.vertices; var t = m.triangles; int n = v.Length;
    var par = Enumerable.Range(0, n).ToArray();
    System.Func<int,int> find = null; find = x => par[x] == x ? x : (par[x] = find(par[x]));
    var weld = new Dictionary<Vector3Int,int>();
    for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] * 20000f); if (weld.TryGetValue(k, out int j)) par[find(i)] = find(j); else weld[k] = i; }
    for (int i = 0; i < t.Length; i += 3) { par[find(t[i])] = find(t[i+1]); par[find(t[i])] = find(t[i+2]); }
    var g = new Dictionary<int, List<int>>();
    for (int i = 0; i < t.Length; i += 3) { int r = find(t[i]); if (!g.TryGetValue(r, out var l)) g[r] = l = new List<int>(); l.Add(i / 3); }
    return g.Values.ToList();
  }
  public static string Run(string ids) {
    var sb = new StringBuilder();
    foreach (var id in ids.Split(',')) {
      var it = AssetDatabase.LoadAssetAtPath<LastEmber.Crafting.ItemDefinition>($"Assets/_Game/Data/Items/Item_{id}.asset");
      var m = it.worldPrefab.GetComponentInChildren<MeshFilter>().sharedMesh; var v = m.vertices; var t = m.triangles;
      var comps = Components(m);
      sb.AppendLine($"{id} comps={comps.Count} bounds c{m.bounds.center.ToString("F3")} s{m.bounds.size.ToString("F3")}");
      foreach (var c in comps.OrderByDescending(c => c.Count).Take(40)) {
        var b = new Bounds(v[t[c[0]*3]], Vector3.zero); foreach (var f in c) for (int k = 0; k < 3; k++) b.Encapsulate(v[t[f*3+k]]);
        sb.AppendLine($"   tri{c.Count} c{b.center.ToString("F3")} s{b.size.ToString("F3")}");
      }
    }
    return sb.ToString();
  }
}
