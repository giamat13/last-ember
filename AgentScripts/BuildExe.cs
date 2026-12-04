using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class BuildExe
{
    public static string Run(string outDir)
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = outDir + "/Last Ember.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var s = r.summary;
        return $"{s.result} {s.totalSize / 1048576} MB {s.totalTime.TotalSeconds:F0}s errors={s.totalErrors}";
    }
}
