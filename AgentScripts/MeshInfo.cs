using UnityEngine; using UnityEditor; using System.Linq;
// what a model really holds after import: vertices, colour ranges, normals, bounds
public static class MeshInfo
{
    public static string Run(string paths)
    {
        string s = "";
        foreach (var path in paths.Split(','))
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
            {
                var c = m.colors; var v = m.vertices;
                s += $"{m.name}: v {m.vertexCount} t {m.triangles.Length / 3} sub {m.subMeshCount} bounds {m.bounds.min:F2}..{m.bounds.max:F2} colours {c.Length}";
                if (c.Length > 0)
                {
                    s += $" r {c.Min(q => q.r):F2}-{c.Max(q => q.r):F2} g {c.Min(q => q.g):F2}-{c.Max(q => q.g):F2} b {c.Min(q => q.b):F2}-{c.Max(q => q.b):F2}";
                    float top = m.bounds.max.y;
                    foreach (float f in new[] { 0.05f, 0.15f, 0.5f })
                    {
                        int k = Enumerable.Range(0, v.Length).OrderBy(i => Mathf.Abs(v[i].y - f * top)).First();
                        s += $" [y {v[k].y / top:F2} -> g {c[k].g:F2}]";
                    }
                }
                s += "\n";
            }
        return s;
    }
}
