param([int]$WaitFrames = 300)
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = "C:/Users/furst/code/last-ember"
$s = "C:\Users\furst\code\last-ember\Tools\dev"
function U { param([Parameter(ValueFromRemainingArguments = $true)] $rest) & unity @rest 2>&1 | Out-String }
"open: " + (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\openworld.cs" -- --timeout 60000)
U command editor set_auto_tick --caller plugin --skill unity-cli --project-path $p | Out-Null
U command editor.playmode set_run_in_background --caller plugin --skill unity-cli --project-path $p | Out-Null
"start: " + (U command editor.playmode start --caller plugin --skill unity-cli --project-path $p)
U status --until-ready --project-path $p | Out-Null
$cond = '{\"member\":\"UnityEngine.Time.frameCount\",\"op\":\"greaterThan\",\"value\":' + $WaitFrames + '}'
"frame: " + (U command job wait --caller plugin --skill unity-cli --project-path $p -- --condition $cond --timeout 120)
"probe: " + (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\probe.cs" -- --timeout 60000)
$e = U command console get --caller plugin --skill unity-cli --project-path $p -- --tail 3 --level error
"errors: " + (($e -split "`n") | Where-Object { $_ -match 'consoleErrors|"message"' } | ForEach-Object { $_.Substring(0, [Math]::Min(400, $_.Length)) })
