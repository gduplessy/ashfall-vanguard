# Ashfall Vanguard

Original post-apocalyptic mobile action-shooter & squad tactics game for Android (portrait, 120 fps Vulkan target). See [docs/DESIGN.md](docs/DESIGN.md) for full gameplay design and [AGENTS.md](AGENTS.md) for architecture notes.

## Playtest

The Windows preview opens in portrait. Choose **Prepare March**, select a hero portrait to swap leaders, then choose **March**. Drag on the road or use WASD or arrow keys to steer. In the arena, drag a squad out of a marked area or drop it on a target to focus its attacks.

[Gameplay comparison procedure](docs/PLAYTEST.md) covers the capture harness, reference windows and scoring criteria.

## Prerequisites
- **Unity 6000.6.0f1** (with Android Build Support / IL2CPP / NDK / SDK)
- **.NET 10 SDK** (`dotnet test`, `tools/balance`)
- **Python 3.10+** with `pip install -r art/requirements.txt` (`pillow`, `numpy`, `scipy`)
- **Codex CLI** (`codex exec`) for generating/refreshing art assets

## Layout
| Path | Purpose |
|---|---|
| `unity/` | Unity 6000.6.0f1 project (URP 2D, Android ARM64 Vulkan) |
| `unity/Assets/Game/Scripts/Sim` | Pure C# domain logic (`Ashfall.Sim`, zero `UnityEngine` references) |
| `unity/Assets/Game/Scripts/Runtime` | `GameBoot`, `LaneScreen`, `ArenaScreen`, `Screens`, `CombatWidgets`, `Fx`, `Sfx`, `Art`, `SaveData` |
| `unity/Assets/Game/Scripts/Editor` | `BuildTool` (project setup, APK/AAB builds), `ArtPostprocessor` |
| `unity/Assets/Game/Tests/Editor` | NUnit 3 tests runnable via both `dotnet test` and Unity EditMode |
| `tools/sim-tests` | Standalone fast CLI NUnit test runner (< 2 s) |
| `tools/balance` | .NET campaign balance sweep harness |
| `tools/build-android.ps1` | Android APK/AAB build & wireless ADB install script |
| `art/` | `gen_assets.sh` (Codex art manifest), `key_bg.py`, `process.py` |

## Common Commands

```powershell
# Fast pure-C# unit tests (< 2s)
dotnet test tools/sim-tests/sim-tests.csproj

# Campaign balance sweep
dotnet run --project tools/balance

# Play the portrait Windows preview, or capture fixed input traces with ffmpeg
& .\tools\preview.ps1
& .\tools\preview.ps1 -SkipBuild -Capture round01

# Pair a trace with a local gameplay excerpt. Keep the answer out of the judge's context.
& .\tools\blind-pair.ps1 -Candidate logs/round01/lane.mp4 -Reference logs/references/lane.mp4

& .\tools\blind-pair.ps1 -Candidate logs/round01/arena.mp4 -Start 1.5 -Reference logs/references/arena.mp4 -ArenaSquare

# Unity EditMode tests
& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath "$PWD\unity" -runTests -testPlatform EditMode -testResults "$PWD\logs\tests.xml" -logFile "$PWD\logs\tests.log"

# Setup Unity scene/materials (first time)
& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -quit -nographics -projectPath "$PWD\unity" -executeMethod BuildTool.Setup

# Build Android APK (add -NoInstall to skip adb deploy; -Release for Play Store AAB)
& .\tools\build-android.ps1 -NoInstall

# Art pipeline (Git Bash)
bash art/gen_assets.sh            # generate missing art via codex
python art/process.py             # trim/resize into unity/Assets/Game/Resources/Art/
```
