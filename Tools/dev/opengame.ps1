# Open the game for playing: main menu in the running Unity editor, Play mode, Game view maximized, window in front.
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = "C:/Users/furst/code/last-ember"
Set-Location $p
$d = $env:TEMP
@'
UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity");
return "opened menu";
'@ | Set-Content -Encoding utf8 "$d\le_openmenu.cs"
@'
var qm = LastEmber.Core.QualityManager.Instance;
qm.Adaptive = true;
var t = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
var w = UnityEditor.EditorWindow.GetWindow(t);
w.maximized = true; w.Focus();
return "quality=" + qm.Level + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
'@ | Set-Content -Encoding utf8 "$d\le_ready.cs"
function E($f) { unity command script eval --caller plugin --skill unity-cli --project-path $p --file $f -- --timeout 60000 }
unity command editor.playmode stop --caller plugin --skill unity-cli --project-path $p
Start-Sleep 4
E "$d\le_openmenu.cs"
unity command editor.playmode start --caller plugin --skill unity-cli --project-path $p
Start-Sleep 10
E "$d\le_ready.cs"
$u = Get-Process Unity | Where-Object { $_.MainWindowTitle -like "last-ember*" } | Select-Object -First 1
if ($u) { (New-Object -ComObject WScript.Shell).AppActivate($u.Id) }
