using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace LastEmber.EditorTools
{
    /// <summary>Puts our own launcher in every Windows build: with Unity's, the game may never open from a shortcut (see Tools/launcher/Main.cpp).</summary>
    public class WindowsLauncher : IPostprocessBuildWithReport
    {
        private const string Launcher = "Tools/launcher/Last Ember.exe";
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
            string game = report.summary.outputPath;
            string ours = FileVersionInfo.GetVersionInfo(Path.GetFullPath(Launcher)).ProductVersion, unity = FileVersionInfo.GetVersionInfo(Path.GetFullPath(game)).ProductVersion;
            if (ours != unity) throw new BuildFailedException($"{Launcher} is for Unity {ours}, this is {unity}: run Tools/launcher/build.cmd.");
            File.Copy(Launcher, game, true);
        }
    }
}
