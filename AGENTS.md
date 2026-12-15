# AGENTS.md — Ashfall Vanguard

## Architecture Map
- **`unity/Assets/Game/Scripts/Sim/` (`Ashfall.Sim`)**: Pure C# 9 (`noEngineReferences: true`, `Nullable: disable`). NEVER import `UnityEngine` here. All game data (`Defs.cs`), campaign generator (`Campaign.cs`), battle DTOs (`BattleModels.cs`), and progression/sanitization rules (`ProgressionRules.cs`) live here so `dotnet test tools/sim-tests/sim-tests.csproj` runs in < 2 seconds without opening Unity.
- **`unity/Assets/Game/Scripts/Runtime/` (`Ashfall`)**: Code-first uGUI & 2D gameplay (`GameBoot` -> `MenuScreen` / `MapScreen` / `FormationScreen` / `LaneScreen` / `ArenaScreen` / `ReportScreen`). Shared HUD/input pieces live in `CombatWidgets.cs` (`HeroUltBar`, `BattleBanner`, `UiInput`), `Airstrike.cs`, `Combo.cs`, `UIKit.cs`, `WorldHelpers.cs`, `Fx.cs`, `Sfx.cs`, `Art.cs`.
- **`unity/Assets/Game/Scripts/Editor/`**: `BuildTool.cs` (scene/material setup, APK/AAB builds) and `ArtPostprocessor.cs` (sprite pivots, ASTC compression).

## Critical Hardware & Platform Constraints (DO NOT BREAK)
1. **Tensor G5 / PowerVR magenta sprite bug**: `Light2D`-lit sprites render magenta on some mobile GPUs. `Art.Lit` MUST remain aliased to `Art.Unlit`; world lighting is faked via additive glow sprites (`Art.Additive` / `Art.AdditiveHot`).
2. **Mobile HDR color grading LUT bug**: `UniversalRenderPipelineAsset.colorGradingMode` MUST remain `ColorGradingMode.LowDynamicRange`, while `urp.supportsHDR = true` stays enabled so `AdditiveGlow.shader` drives Bloom.
3. **Wireless ADB deploys**: Always use the Android SDK `adb.exe` (`$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe`) and `am force-stop com.punchdev.vanguard` before relaunching to avoid Unity init-once crashes.
4. **SaveData JSON compatibility**: Never rename existing serialized fields on `ProgressionState` / `SaveData` (`cleared`, `tier`, `brawler`, `marksman`, `rig`, `heroes`, `slots`, `autoUlts`, `devUnlock`). Always sanitize new fields inside `ProgressionState.Sanitize()`.
5. **Time.timeScale safety**: Always restore `Time.timeScale = 1f` in `GameBoot.Clear()` and never let hit-stop unpause a paused (`timeScale == 0`) game.

## Verification Commands
- Fast tests: `dotnet test tools/sim-tests/sim-tests.csproj`
- Balance sweep: `dotnet run --project tools/balance`
- Unity compile + EditMode tests: pass absolute `-projectPath`, `-testResults`, and `-logFile` paths to `Unity.exe -batchmode -nographics -runTests -testPlatform EditMode`.
- Android APK: `& .\tools\build-android.ps1 -NoInstall`
