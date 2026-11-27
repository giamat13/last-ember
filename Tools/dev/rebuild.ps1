# Stops play mode, recompiles, re-imports the Blender models/textures and rebuilds all prefabs and scenes.
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = "C:/Users/furst/code/last-ember"
$s = "C:\Users\furst\code\last-ember\Tools\dev"
function U { param([Parameter(ValueFromRemainingArguments = $true)] $rest) & unity @rest 2>&1 | Out-String }
U command editor.playmode stop --caller plugin --skill unity-cli --project-path $p | Out-Null
U status --until-ready --project-path $p | Out-Null
$rc = U recompile --project-path $p --format json
"recompile: " + (($rc -split "`n") | Where-Object { $_ -match '"success"|"errors"|"message"|error CS' } | Select-Object -First 12) -join "`n"
"reimport: " + (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\reimport_models.cs" -- --timeout 300000)
"build: " + (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\build.cs" -- --timeout 600000)
$e = U command console get --caller plugin --skill unity-cli --project-path $p -- --tail 5 --level error
"errors: " + ((($e -split "`n") | Where-Object { $_ -match 'consoleErrors|"message"' } | ForEach-Object { $_.Substring(0, [Math]::Min(400, $_.Length)) }) -join "`n")
