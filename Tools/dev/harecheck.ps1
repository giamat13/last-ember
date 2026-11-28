# Recompiles, runs the edit-mode tests, then chases a hare in play mode.
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = "C:/Users/furst/code/last-ember"
$s = "C:\Users\furst\code\last-ember\Tools\dev"
function U { param([Parameter(ValueFromRemainingArguments = $true)] $rest) & unity @rest 2>&1 | Out-String }
U command editor.playmode stop --caller plugin --skill unity-cli --project-path $p | Out-Null
$rc = U recompile --project-path $p --format json
"recompile: " + ((($rc -split "`n") | Where-Object { $_ -match '"success"|"errors"|error CS' } | Select-Object -First 8) -join " ")
if ($rc -match 'error CS') { exit 1 }
U status --until-ready --project-path $p | Out-Null
$t = U command test run --caller plugin --skill unity-cli --project-path $p --format json
"tests: passed=$(([regex]::Matches($t, '"status":\s*"Passed"')).Count) failed=$(([regex]::Matches($t, '"status":\s*"Failed"')).Count)"
& "$s\play.ps1" -WaitFrames 300
"chase: " + (U command script eval --caller plugin --skill unity-cli --project-path $p --file "$s\harechase.cs" -- --timeout 60000)
$log = "$env:TEMP\le_chase.txt"
foreach ($i in 1..45) {
    Start-Sleep 2
    if ((Test-Path $log) -and ((Get-Content $log -Raw) -match "CAUGHT")) { break }
}
Get-Content $log -ErrorAction SilentlyContinue
$e = U command console get --caller plugin --skill unity-cli --project-path $p -- --tail 8 --level error
"errors: " + ((($e -split "`n") | Where-Object { $_ -match 'consoleErrors|"message"' } | ForEach-Object { $_.Substring(0, [Math]::Min(300, $_.Length)) }) -join "`n")
U command editor.playmode stop --caller plugin --skill unity-cli --project-path $p | Out-Null
"--- git"; git -C $p status --short
