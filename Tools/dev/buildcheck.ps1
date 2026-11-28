# In-game check: places a campfire with a simulated left click, picks up a small rock,
# counts loose sticks and stones around the player and takes screenshots.
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = "C:/Users/furst/code/last-ember"
$s = "C:\Users\furst\code\last-ember\Tools\dev"
function U { param([Parameter(ValueFromRemainingArguments = $true)] $rest) & unity @rest 2>&1 | Out-String }
function E($f) { (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\$f" -- --timeout 60000) }
function Frames($n) {
    $r = E "framecount.cs"
    if ($r -notmatch 'frame=(\d+)') { throw "no frame count: $r" }
    $target = [int]$Matches[1] + $n
    $cond = '{\"member\":\"UnityEngine.Time.frameCount\",\"op\":\"greaterThan\",\"value\":' + $target + '}'
    U command job wait --caller plugin --skill unity-cli --project-path $p -- --condition $cond --timeout 120 | Out-Null
}
& "$s\play.ps1" -WaitFrames 300
"begin: " + (E "build_begin.cs"); Frames 20
"press: " + (E "build_press.cs"); Frames 10
"result: " + (E "build_result.cs"); Frames 30
"items: " + (E "looseshot.cs")
$e = U command console get --caller plugin --skill unity-cli --project-path $p -- --tail 8 --level error
"errors: " + (($e -split "`n") | Where-Object { $_ -match 'consoleErrors|"message"' } | ForEach-Object { $_.Substring(0, [Math]::Min(400, $_.Length)) })
