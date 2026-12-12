# Builds the Android APK via Unity batchmode, then installs it on the connected device.
# Usage: & .\tools\build-android.ps1 [-NoInstall]
param([switch]$NoInstall)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe'
$log = Join-Path $root 'logs\build.log'
New-Item -ItemType Directory -Force (Join-Path $root 'logs') | Out-Null

Write-Host "Building... (log: $log)"
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $unity -Wait -PassThru -NoNewWindow -ArgumentList @(
    '-batchmode', '-quit', '-nographics',
    '-projectPath', "`"$root\unity`"",
    '-buildTarget', 'Android',
    '-executeMethod', 'BuildTool.BuildAndroid',
    '-logFile', "`"$log`"")
Select-String -Path $log -Pattern '\[Ashfall\]|What went wrong|error CS' -Context 0,1 | ForEach-Object { $_.ToString() }
Write-Host ("Unity exit {0} after {1:mm\:ss}" -f $p.ExitCode, $sw.Elapsed)

$apk = Join-Path $root 'Builds\AshfallVanguard.apk'
if ($p.ExitCode -ne 0 -or -not (Test-Path $apk)) { Write-Host 'BUILD FAILED'; exit 1 }
Write-Host ("APK: {0:N1} MB" -f ((Get-Item $apk).Length / 1MB))
if (-not $NoInstall) {
    # Use the SDK adb explicitly: a different adb version on PATH restarts the server and drops wireless devices.
    $adb = Join-Path $env:LOCALAPPDATA 'Android\Sdk\platform-tools\adb.exe'
    & $adb mdns services | Out-Null
    for ($i = 0; $i -lt 12 -and -not ((& $adb devices) -match '\tdevice$'); $i++) { Start-Sleep -Seconds 5 }
    & $adb install -r $apk
    # Force-stop first: relaunching into a live process trips a Unity init-once crash.
    & $adb shell am force-stop com.punchdev.vanguard
    & $adb shell am start -n com.punchdev.vanguard/com.unity3d.player.UnityPlayerActivity | Out-Null
    Write-Host 'INSTALL DONE'
}
