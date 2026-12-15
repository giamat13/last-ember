using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
public static class BuildExe
{
    public static string RunMac(string outDir) => Build(outDir + "/Last Ember.app", BuildTarget.StandaloneOSX);
    public static string Run(string outDir) => Build(outDir + "/Last Ember.exe", BuildTarget.StandaloneWindows64);
    private static string Build(string path, BuildTarget target)
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            options = BuildOptions.None,
        });
        var s = r.summary;
        return $"{s.result} {s.totalSize / 1048576} MB {s.totalTime.TotalSeconds:F0}s errors={s.totalErrors}";
    }
}
