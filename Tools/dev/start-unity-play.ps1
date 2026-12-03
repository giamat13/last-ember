$ErrorActionPreference = 'Stop'

$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$unityCli = Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe'
if (-not (Test-Path -LiteralPath $unityCli)) {
    $unityCli = (Get-Command unity -ErrorAction Stop).Source
}

function Get-UnityStatus {
    $output = & $unityCli status --format json --project-path $projectPath 2>&1
    $json = $output -join [Environment]::NewLine
    if (-not $json.TrimStart().StartsWith('{')) {
        throw "Unity CLI did not return status JSON: $($output -join [Environment]::NewLine)"
    }
    return $json | ConvertFrom-Json
}

$status = Get-UnityStatus
$matchingEditor = @($status.data.instances | Where-Object {
    $_.project -and ([IO.Path]::GetFullPath($_.project).TrimEnd('\') -ieq $projectPath.TrimEnd('\'))
})

if ($matchingEditor.Count -eq 0) {
    Write-Host "Opening Unity for $projectPath..."
    & $unityCli open $projectPath
    if ($LASTEXITCODE -ne 0) {
        throw "Unity CLI could not open the project (exit code $LASTEXITCODE)."
    }
}

Write-Host 'Waiting for the Unity Editor to finish opening...'
& $unityCli status --until-ready --project-path $projectPath --timeout 300 --format json
if ($LASTEXITCODE -ne 0) {
    throw "Unity Editor did not become ready (exit code $LASTEXITCODE). Check the Unity Editor window for import or compile errors."
}

Write-Host 'Opening the main menu scene...'
& $unityCli command editor.playmode stop --project-path $projectPath
if ($LASTEXITCODE -ne 0) {
    throw "Unity could not leave Play Mode before changing scenes (exit code $LASTEXITCODE)."
}

& $unityCli command scene open Assets/_Game/Scenes/MainMenu.unity --project-path $projectPath
if ($LASTEXITCODE -ne 0) {
    throw "Unity could not open the main menu scene (exit code $LASTEXITCODE)."
}

Write-Host 'Starting Play Mode...'
& $unityCli command editor.playmode start --project-path $projectPath --timeout 300
if ($LASTEXITCODE -ne 0) {
    throw "Unity could not enter Play Mode (exit code $LASTEXITCODE)."
}
