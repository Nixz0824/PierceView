param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

$sourceDirectory = Join-Path $ProjectRoot 'src\WindowPortal'
$manifestPath = Join-Path $sourceDirectory 'app.manifest'
$sourceFiles = Get-ChildItem -LiteralPath $sourceDirectory -Filter '*.cs' -File -Recurse
$sourceText = [string]::Join("`n", @($sourceFiles | ForEach-Object {
    Get-Content -LiteralPath $_.FullName -Raw
}))
$manifestText = Get-Content -LiteralPath $manifestPath -Raw

$forbiddenCapabilities = [ordered]@{
    'process-memory-read' = '\bReadProcessMemory\b'
    'process-memory-write' = '\bWriteProcessMemory\b'
    'remote-thread' = '\bCreateRemoteThread\b'
    'remote-allocation' = '\bVirtualAllocEx\b'
    'dll-injection' = '\bLoadLibrary(?:A|W)?\b'
    'keyboard-hook' = '\bWH_KEYBOARD(?:_LL)?\b'
    'low-level-mouse-hook' = '\bWH_MOUSE_LL\b|\bSetWindowsHookEx(?:W|A)?\b'
    'synthetic-input' = '\bSendInput\b|\bmouse_event\b|\bkeybd_event\b'
    'raw-network-sockets' = '\bWebRequest\b|\bWebClient\b|\bSocket\b|\bTcpClient\b|\bUdpClient\b|\bWinHttp\b|\bInternetOpen(?:A|W)?\b'
    'registry-persistence' = '\bRegistryKey\b|CurrentVersion\\Run'
    'service-installation' = '\bCreateService\b|\bServiceInstaller\b'
    'scheduled-task' = '\bTaskScheduler\b|\bschtasks\b'
}

$failures = [System.Collections.Generic.List[string]]::new()
foreach ($entry in $forbiddenCapabilities.GetEnumerator()) {
    if ($sourceText -match $entry.Value) {
        $failures.Add("Forbidden capability detected: $($entry.Key)")
    }
}

# Strict file-scoped allowlist for read-only GitHub Releases update check:
# Only UpdateChecker.cs may use HttpClient, only against the official endpoint,
# and never with upload or remote-binary download verbs.
foreach ($file in $sourceFiles) {
    $fileText = Get-Content -LiteralPath $file.FullName -Raw
    if ($file.Name -ne 'UpdateChecker.cs' -and $fileText -match '\bHttpClient\b') {
        $failures.Add("HttpClient is only permitted in UpdateChecker.cs; found in $($file.Name).")
    }

    if ($file.Name -eq 'UpdateChecker.cs') {
        if ($fileText -notmatch 'https://api\.github\.com/repos/Nixz0824/PierceView/releases/latest') {
            $failures.Add('UpdateChecker.cs must pin the official PierceView GitHub Releases API URL.')
        }
        if ($fileText -match '\b(PostAsync|PutAsync|PatchAsync|DeleteAsync|SendAsync|DownloadFile)\b') {
            $failures.Add('UpdateChecker.cs must remain strictly read-only GET without uploads or binary downloads.')
        }
    }

    if ($file.Name -ne 'FeedbackHelper.cs' -and $fileText -match '\bProcess\.Start\b') {
        $failures.Add("Process.Start is restricted to FeedbackHelper.cs official URL launcher; found in $($file.Name).")
    }

    if ($file.Name -eq 'FeedbackHelper.cs' -and
        $fileText -notmatch 'https://github\.com/Nixz0824/PierceView') {
        $failures.Add('FeedbackHelper.cs must validate the official PierceView GitHub URL prefix.')
    }
}

if ($manifestText -notmatch 'requestedExecutionLevel\s+level="asInvoker"') {
    $failures.Add('Manifest must request asInvoker.')
}

if ($manifestText -notmatch 'uiAccess="false"') {
    $failures.Add('Manifest must keep uiAccess disabled.')
}

$requiredSafetyMechanisms = [ordered]@{
    'normal-restoration' = 'WindowRegionController'
    'non-activating-style-restoration' = 'NonActivatingWindowGuard'
    'foreground-restoration' = 'ForegroundZOrderGuard'
    'crash-recovery-ledger' = 'SessionRecoveryLedger'
    'game-safety-guard' = 'GameSafetyGuard'
}
foreach ($entry in $requiredSafetyMechanisms.GetEnumerator()) {
    if ($sourceText -notmatch [regex]::Escape($entry.Value)) {
        $failures.Add("Required safety mechanism missing: $($entry.Key)")
    }
}

Write-Output 'STATIC_SECURITY_AUDIT=PierceView'
Write-Output 'ELEVATION=asInvoker'
Write-Output 'UI_ACCESS=false'
Write-Output 'PROCESS_INJECTION=false'
Write-Output 'PROCESS_MEMORY_ACCESS=false'
Write-Output 'SYNTHETIC_INPUT=false'
Write-Output 'NETWORK_SCOPE=read-only-github-releases-allowlist'
Write-Output 'TELEMETRY=false'
Write-Output 'AUTOSTART_PERSISTENCE=false'
Write-Output 'LOCAL_SETTINGS=%LOCALAPPDATA%\PierceView\settings.json'
Write-Output 'GLOBAL_HOOK=false'
Write-Output "FAILURE_COUNT=$($failures.Count)"

if ($failures.Count -gt 0) {
    $failures | ForEach-Object { Write-Error $_ }
    exit 1
}

Write-Output 'RESULT=PASS'
