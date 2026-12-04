param(
    [string]$OutputRoot
)

$ErrorActionPreference = 'Stop'

$workspace = Split-Path -Parent $PSScriptRoot
$project = Join-Path $workspace 'src\WindowPortal\WindowPortal.csproj'
$version = (Get-Content -LiteralPath (Join-Path $workspace 'VERSION') -Raw).Trim()
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $workspace "artifacts\release-v$version"
}

Write-Host "==> 1/4 Running non-GUI tests & security static audit..." -ForegroundColor Cyan
& (Join-Path $workspace 'tests\run-non-gui-tests.ps1')
if ($LASTEXITCODE -ne 0) {
    throw 'Non-GUI test suite failed.'
}

Write-Host "==> 2/4 Publishing compressed self-contained single-file GPU edition..." -ForegroundColor Cyan
if (Test-Path -LiteralPath $OutputRoot) {
    Remove-Item -LiteralPath $OutputRoot -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null

$stageDir = Join-Path $OutputRoot 'stage'
dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -o $stageDir
if ($LASTEXITCODE -ne 0) {
    throw 'Single-file publish failed.'
}

$exeName = "PierceView-v$version-gpu-win-x64.exe"
$zipName = "PierceView-v$version-gpu-win-x64.zip"
$finalExe = Join-Path $OutputRoot $exeName
$finalZip = Join-Path $OutputRoot $zipName
Move-Item -LiteralPath (Join-Path $stageDir 'PierceView.exe') -Destination $finalExe -Force
Remove-Item -LiteralPath $stageDir -Recurse -Force

Write-Host "==> 3/4 Building portable ZIP package & SHA256SUMS.txt..." -ForegroundColor Cyan
$zipStage = Join-Path $OutputRoot 'zip-stage'
New-Item -ItemType Directory -Force -Path $zipStage | Out-Null
Copy-Item -LiteralPath $finalExe -Destination (Join-Path $zipStage 'PierceView.exe')
Copy-Item -LiteralPath (Join-Path $workspace 'README.md') -Destination (Join-Path $zipStage 'README.md')
Copy-Item -LiteralPath (Join-Path $workspace 'LICENSE') -Destination (Join-Path $zipStage 'LICENSE')
Compress-Archive -Path (Join-Path $zipStage '*') -DestinationPath $finalZip -Force
Remove-Item -LiteralPath $zipStage -Recurse -Force

$exeHash = (Get-FileHash -LiteralPath $finalExe -Algorithm SHA256).Hash
$zipHash = (Get-FileHash -LiteralPath $finalZip -Algorithm SHA256).Hash
@(
    "$exeHash  $exeName"
    "$zipHash  $zipName"
) | Set-Content -LiteralPath (Join-Path $OutputRoot 'SHA256SUMS.txt') -Encoding utf8NoBOM

Write-Host "==> 4/4 Verifying published single-file EXE self-test..." -ForegroundColor Cyan
& $finalExe --self-test | Out-String | Write-Host
if ($LASTEXITCODE -ne 0) {
    throw 'Published EXE self-test failed.'
}

Get-Item $finalExe, $finalZip, (Join-Path $OutputRoot 'SHA256SUMS.txt') |
    Select-Object Name, @{N='SizeMB';E={[math]::Round($_.Length/1MB,2)}} |
    Format-Table -AutoSize
Write-Host "RELEASE_READY=$OutputRoot" -ForegroundColor Green
