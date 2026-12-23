using System.Linq; using UnityEditor; using UnityEditor.Rendering; using UnityEngine;
// compile errors and warnings of the game's own shaders, for the variants the editor has compiled so far
public static class ShaderCheck
{
    public static string All()
    {
        string s = "";
        foreach (var path in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game/Art/Shaders" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            AssetDatabase.ImportAsset(path);
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
            var data = ShaderUtil.GetShaderData(sh);
            var sub = data.GetSubshader(0);
            for (int p = 0; p < sub.PassCount; p++)
            {
                foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    var r = sub.GetPass(p).CompileVariant(stage, new string[0], ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                    foreach (var m in r.Messages) s += $"{path.Split('/').Last()} {sub.GetPass(p).Name} {stage} {m.severity} {m.message} {m.file}:{m.line}\n";
                }
            }
        }
        return s == "" ? "all clean" : s;
    }
}
