# Runs the Unity tests and prints only the counts and the failed tests (the full list is long).
# Usage: powershell -File Tools/dev/test.ps1 [-Mode editmode|playmode] [-LogFile <saved output to parse>]
param([string]$Mode = "editmode", [string]$LogFile = "")
$env:UNITY_NO_CONSENT_PROMPT = 1
$p = (Resolve-Path "$PSScriptRoot\..\..").Path
if ($LogFile) {
    $raw = Get-Content -Raw -Encoding UTF8 $LogFile
} else {
    $raw = & unity command test run --caller plugin --skill unity-cli --project-path $p --format json -- --mode $Mode --timeout 300000 2>&1 | Out-String
    $LogFile = Join-Path $env:TEMP "le_tests.log"
    $raw | Out-File -Encoding utf8 $LogFile
}
$pattern = '"fullName"\s*:\s*"(?<name>(?:[^"\\]|\\.)*)"\s*,\s*"status"\s*:\s*"(?<status>\w+)"[^{}]*?"message"\s*:\s*(?:null|"(?<msg>(?:[^"\\]|\\.)*)")'
# The same test can appear twice (nested JSON), so keep one entry per name.
$tests = @{}
foreach ($m in [regex]::Matches($raw, $pattern)) { $tests[$m.Groups["name"].Value] = $m }
if ($tests.Count -eq 0) {
    "no test results found. End of output (full: $LogFile):"
    $raw.Substring([Math]::Max(0, $raw.Length - 1500))
    exit 2
}
$passed = @($tests.Values | Where-Object { $_.Groups["status"].Value -eq "Passed" }).Count
$bad = @($tests.Values | Where-Object { $_.Groups["status"].Value -ne "Passed" })
"tests: $($tests.Count) total, $passed passed, $($bad.Count) not passed (full log: $LogFile)"
foreach ($m in ($bad | Select-Object -First 20)) {
    $msg = $m.Groups["msg"].Value
    "$($m.Groups['status'].Value) $($m.Groups['name'].Value): $($msg.Substring(0, [Math]::Min(400, $msg.Length)))"
}
if (@($bad | Where-Object { $_.Groups["status"].Value -eq "Failed" }).Count) { exit 1 }
