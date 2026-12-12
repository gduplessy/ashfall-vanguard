# Ashfall Vanguard

Original post-apocalyptic auto-battler for Android (portrait, 120 fps target). Design: [docs/DESIGN.md](docs/DESIGN.md).

## Layout
| Path | What |
|---|---|
| `unity/` | Unity 6000.6.0f1 project (URP 2D) |
| `unity/Assets/Game/Scripts/Sim` | Pure C# combat sim (no UnityEngine), deterministic per seed |
| `unity/Assets/Game/Scripts/Runtime` | Boot, screens, battle presentation, FX, procedural SFX |
| `unity/Assets/Game/Scripts/Editor` | `BuildTool` (setup/build), art import rules |
| `unity/Assets/Game/Tests/Editor` | EditMode tests for the sim |
| `art/gen_assets.sh` | Codex image generation manifest (skips existing files) |
| `art/process.py` | Trim/resize raw art into `Resources/Art` |
| `tools/balance` | .NET console harness simulating a full campaign for tuning |

## Commands (Git Bash)
```bash
U="/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe"
bash art/gen_assets.sh            # generate missing art via codex
python art/process.py             # import art
"$U" -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml
"$U" -batchmode -quit -nographics -projectPath unity -buildTarget Android -executeMethod BuildTool.BuildAndroid -logFile logs/build.log
adb install -r Builds/AshfallVanguard.apk
dotnet run --project tools/balance  # balance sweep
```
To regenerate one asset: delete `art/raw/<name>.png`, then `bash art/gen_assets.sh <name>`.
