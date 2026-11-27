# Measure the averaged FPS of every quality level in Play mode (Editor, rough guide). Play mode must be running.
$env:UNITY_NO_CONSENT_PROMPT = 1
$proj = "C:/Users/furst/code/last-ember"
$tmp = Join-Path $env:TEMP "le_fpsset.cs"
foreach ($q in 0..3) {
    (Get-Content "$proj/Tools/dev/fpsset.cs" -Raw).Replace('int.Parse(System.Environment.GetEnvironmentVariable("LE_Q") ?? "0")', "$q") |
        Set-Content -Encoding utf8 $tmp
    unity command script eval --caller plugin --skill unity-cli --project-path $proj --file $tmp -- --timeout 60000 | Out-Null
    Start-Sleep 12
    unity command script eval --caller plugin --skill unity-cli --project-path $proj --file "$proj/Tools/dev/fpsread.cs" -- --timeout 60000
}
