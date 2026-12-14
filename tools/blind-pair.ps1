# Prepare two unlabeled clips for a fresh judge. The answer is printed only to the caller.
param(
    [Parameter(Mandatory)][string]$Candidate,
    [Parameter(Mandatory)][string]$Reference,
    [ValidateRange(0,3600)][double]$Start = 0,
    [ValidateRange(0,3600)][double]$ReferenceStart = 0,
    [ValidateRange(2,60)][int]$Seconds = 8,
    [switch]$ArenaSquare
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root ("logs\blind\" + [guid]::NewGuid().ToString('N'))
$ffmpeg = (Get-Command ffmpeg.exe).Source
$ffprobe = (Get-Command ffprobe.exe).Source
$width = if ($ArenaSquare) { 960 } else { 480 }
$filter = "fps=30,scale=${width}:960:force_original_aspect_ratio=decrease:force_divisible_by=2,pad=${width}:960:(ow-iw)/2:(oh-ih)/2,setsar=1"
New-Item -ItemType Directory $dir | Out-Null
$first = Get-Random -Maximum 2
$inputs = @($Candidate, $Reference)
$offsets = @($Start, $ReferenceStart)
foreach ($label in 'A','B') {
    $index = if ($label -eq 'A') { $first } else { 1 - $first }
    $path = Join-Path $dir "$label.mp4"
    # Preserve source timing and the full field of play. Remove audio, chapters and identifying tags.
    & $ffmpeg -nostdin -v error -xerror -ss $offsets[$index] -i $inputs[$index] -t $Seconds `
        -map 0:v:0 -map_metadata -1 -map_metadata:s:v -1 -map_chapters -1 -an -vf $filter `
        -c:v libx264 -crf 17 -pix_fmt yuv420p $path
    if ($LASTEXITCODE) { throw "Failed encoding $label" }
    $probe = & $ffprobe -v error -select_streams v:0 -count_frames -show_entries stream=avg_frame_rate,nb_read_frames -of default=nw=1 $path
    if ($LASTEXITCODE -or $probe -notcontains 'avg_frame_rate=30/1' -or $probe -notcontains "nb_read_frames=$($Seconds * 30)") {
        throw "Invalid 30 fps clip for $label. Check the selected window."
    }
}
Write-Output $dir
Write-Output ("Candidate is " + @('A','B')[$first])
