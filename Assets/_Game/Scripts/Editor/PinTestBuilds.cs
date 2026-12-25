using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace LastEmber.EditorTools
{
    /// <summary>A build to try out stays itself: without this it would open the installed game instead, or update itself away.</summary>
    public class PinTestBuilds : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            string path = report.summary.outputPath.Replace('\\', '/');
            if (report.summary.platform == BuildTarget.StandaloneWindows64 && !path.Contains("/Release/"))
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), "pinned.txt"), "");
        }
    }
}
