// The world's terrain is created at runtime, so Unity cannot see that its instancing shader variants are used.
var graphics = new UnityEditor.SerializedObject(UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
graphics.FindProperty("m_InstancingStripping").intValue = 2; // keep all
graphics.ApplyModifiedPropertiesWithoutUndo();
UnityEditor.AssetDatabase.SaveAssets();

var scenes = new System.Collections.Generic.List<string>();
foreach (var scene in UnityEditor.EditorBuildSettings.scenes)
    if (scene.enabled) scenes.Add(scene.path);
var dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), "Downloads", "Last Ember");
var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions
{
    scenes = scenes.ToArray(),
    locationPathName = System.IO.Path.Combine(dir, "Last Ember.exe"),
    target = UnityEditor.BuildTarget.StandaloneWindows64,
    options = UnityEditor.BuildOptions.None
});
var summary = report.summary;
var problems = "";
foreach (var step in report.steps)
    foreach (var message in step.messages)
        if (message.type == UnityEngine.LogType.Error || message.type == UnityEngine.LogType.Exception)
            problems += "\n[" + step.name + "] " + message.content;
return "result=" + summary.result + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings
    + " sizeMB=" + (summary.totalSize / 1048576) + " seconds=" + (int)summary.totalTime.TotalSeconds + " out=" + summary.outputPath + problems;
