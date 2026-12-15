# Builds the Android APK (or Release AAB with -Release) via Unity batchmode, then optionally installs the APK.
# Usage: & .\tools\build-android.ps1 [-NoInstall] [-Release]
param(
    [switch]$NoInstall,
    [switch]$Release,
    [string]$UnityExe = $env:UNITY_EXE,
    [string]$AndroidSdk = $env:ANDROID_SDK_ROOT
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$unity = if ($UnityExe) { $UnityExe } else { 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' }
if (-not (Test-Path $unity)) { throw "Unity not found at $unity (set UNITY_EXE)" }
$log = Join-Path $root 'logs\build.log'
New-Item -ItemType Directory -Force (Join-Path $root 'logs') | Out-Null

$method = if ($Release) { 'BuildTool.BuildAndroidRelease' } else { 'BuildTool.BuildAndroid' }
Write-Host "Building ($method)... (log: $log)"
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $unity -Wait -PassThru -NoNewWindow -ArgumentList @(
    '-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$root\unity`"",
    '-buildTarget', 'Android',
    '-executeMethod', $method,
    '-logFile', "`"$log`"")
Select-String -Path $log -Pattern '\[Ashfall\]|What went wrong|error CS' -Context 0,1 | ForEach-Object { $_.ToString() }
Write-Host ("Unity exit {0} after {1:mm\:ss}" -f $p.ExitCode, $sw.Elapsed)

if ($Release) {
    $aab = Join-Path $root 'Builds\AshfallVanguard.aab'
    if ($p.ExitCode -ne 0 -or -not (Test-Path $aab)) { Write-Host 'RELEASE BUILD FAILED'; exit 1 }
    Write-Host ("AAB: {0:N1} MB" -f ((Get-Item $aab).Length / 1MB))
    exit 0
}

$apk = Join-Path $root 'Builds\AshfallVanguard.apk'
if ($p.ExitCode -ne 0 -or -not (Test-Path $apk)) { Write-Host 'BUILD FAILED'; exit 1 }
Write-Host ("APK: {0:N1} MB" -f ((Get-Item $apk).Length / 1MB))
if (-not $NoInstall) {
    # Use the SDK adb explicitly: a different adb version on PATH restarts the server and drops wireless devices.
    $sdkRoot = if ($AndroidSdk) { $AndroidSdk } else { Join-Path $env:LOCALAPPDATA 'Android\Sdk' }
    $adb = Join-Path $sdkRoot 'platform-tools\adb.exe'
    if (-not (Test-Path $adb)) { throw "adb.exe not found at $adb (set ANDROID_SDK_ROOT)" }
    & $adb mdns services | Out-Null
    $found = $false
    for ($i = 0; $i -lt 12; $i++) {
        if ((& $adb devices) -match '\tdevice$') { $found = $true; break }
        Start-Sleep -Seconds 5
    }
    if (-not $found) { Write-Error 'No Android device detected'; exit 1 }
    & $adb install -r $apk
    if ($LASTEXITCODE -ne 0) { throw "adb install failed ($LASTEXITCODE)" }
    # Force-stop first: relaunching into a live process trips a Unity init-once crash.
    & $adb shell am force-stop com.punchdev.vanguard
    & $adb shell am start -n com.punchdev.vanguard/com.unity3d.player.UnityPlayerActivity | Out-Null
    Write-Host 'INSTALL DONE'
}
