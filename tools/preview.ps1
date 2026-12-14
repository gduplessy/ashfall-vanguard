# Windows portrait preview and optional replay. Requires ffmpeg on PATH for capture.
param(
    [ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Capture,
    [switch]$SkipBuild,
    [string]$UnityExe = $env:UNITY_EXE,
    [ValidateSet(864,960,1066)][int]$Height = 960
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$player = Join-Path $root 'Builds\Preview\Vanguard.exe'
$logDir = Join-Path $root 'logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
if (!$SkipBuild) {
    if (!$UnityExe) { $UnityExe = 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' }
    $log = Join-Path $logDir 'preview-build.log'
    $p = Start-Process -FilePath $UnityExe -WindowStyle Hidden -Wait -PassThru -ArgumentList @(
        '-batchmode', '-quit', '-nographics', '-buildTarget', 'Win64',
        '-projectPath', "`"$root\unity`"", '-executeMethod', 'PreviewBuild.Windows', '-logFile', "`"$log`"")
    if ($p.ExitCode -ne 0 -or !(Test-Path $player)) { throw "Preview build failed. See $log" }
}
$arguments = "-screen-fullscreen 0 -screen-width 480 -screen-height $Height"
if ($Capture) {
    $ffmpeg = (Get-Command ffmpeg.exe).Source
    $dir = Join-Path $logDir $Capture
    New-Item -ItemType Directory $dir | Out-Null
}
$prior = $env:ASHFALL_CAPTURE
try {
    if (!$Capture) {
        $env:ASHFALL_CAPTURE = $null
        Start-Process -FilePath $player -ArgumentList $arguments
        return
    }
    $env:ASHFALL_CAPTURE = $dir
    $p = Start-Process -FilePath $player -WindowStyle Hidden -PassThru -ArgumentList "-batchmode $arguments -logFile `"$dir\player.log`""
} finally {
    $env:ASHFALL_CAPTURE = $prior
}
if (!$p.WaitForExit(150000)) { $p.Kill(); throw "Capture timeout. See $dir\player.log" }
if ($p.ExitCode -ne 0 -or (Select-String -LiteralPath "$dir\player.log" -Pattern 'Exception:|Shader error|Failed to load')) {
    throw "Player error. See $dir\player.log"
}

# Decode the staged MP4. Drop frames with >=99% near-black pixels and count without duplicating gaps.
$visible = 'blackframe=amount=0:threshold=24,metadata=mode=select:key=lavfi.blackframe.pblack:value=99:function=less'
$modes = 'lane','arena'
foreach ($mode in $modes) {
    if (@(Get-ChildItem -LiteralPath $dir -Filter "$mode*.jpg").Count -ne 450) { throw "Incomplete $mode trace" }
    $staged = Join-Path $dir "$mode.mp4.partial"
    & $ffmpeg -nostdin -v error -xerror -framerate 30 -start_number_range 1 -i "$dir\$mode%04d.jpg" `
        -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p -movflags +faststart -f mp4 $staged
    if ($LASTEXITCODE) { throw "Encoding $mode failed" }
    $decoded = & $ffmpeg -nostdin -v error -xerror -i $staged -vf $visible -fps_mode passthrough -f framecrc -
    if ($LASTEXITCODE -or @($decoded -match '^\s*0,').Count -ne 450) {
        throw "Invalid $mode replay. Expected 450 decodable, non-black frames."
    }
}
foreach ($mode in $modes) {
    Rename-Item -LiteralPath "$dir\$mode.mp4.partial" -NewName "$mode.mp4"
}
Write-Host "Captured $dir"
