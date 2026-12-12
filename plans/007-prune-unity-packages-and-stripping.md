# Plan 007: Prune unused/deprecated UPM packages, built-in modules, `BillingMode.json`, and enable IL2CPP stripping

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare `unity/Packages/manifest.json`,
> `unity/Assets/Resources/BillingMode.json`,
> `unity/ProjectSettings/ProjectSettings.asset`, and
> `unity/Assets/Game/Scripts/Editor/BuildTool.cs` against the excerpts below.

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: migration
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`unity/Packages/manifest.json` bundles 11 unused packages — including `com.unity.purchasing`, deprecated `com.unity.analytics`, deprecated `com.unity.xr.legacyinputhelpers`, `com.unity.ai.navigation`, `com.unity.multiplayer.center`, `com.unity.timeline`, `com.unity.collab-proxy`, `com.unity.2d.animation`, `com.unity.2d.spriteshape`, `com.unity.2d.tilemap`, and `com.unity.2d.tilemap.extras` — plus ~20 unused built-in modules (`physics`, `physics2d`, `terrain`, `cloth`, `vehicles`, `video`, `wind`, `particlesystem`, `xr`, `unitywebrequest*`, etc.) and `Assets/Resources/BillingMode.json`. Meanwhile, `submitAnalytics: 1` and `usePlayerLog: 1` remain enabled and `managedStrippingLevel` is unset. Pruning these trims APK size, IL2CPP compile time, startup SDK overhead, and unnecessary Play Data Safety disclosures.

## Current state

- `unity/Assets/Game/Scripts/Runtime/Ashfall.Runtime.asmdef:1` (the complete runtime dependency list):
  ```json
  { "name": "Ashfall.Runtime", "rootNamespace": "Ashfall", "references": ["Ashfall.Sim", "Unity.RenderPipelines.Universal.Runtime", "Unity.RenderPipelines.Universal.2D.Runtime", "Unity.RenderPipelines.Core.Runtime", "Unity.InputSystem", "UnityEngine.UI", "Unity.TextMeshPro"], "autoReferenced": true }
  ```
- `unity/Packages/manifest.json:2-58` currently includes 21 packages + 36 built-in modules.
- `unity/Assets/Resources/BillingMode.json:1` contains `{"androidStore":"GooglePlay"}`.
- `unity/ProjectSettings/ProjectSettings.asset:98-99,649`:
  ```yaml
  submitAnalytics: 1
  usePlayerLog: 1
  ...
  managedStrippingLevel: {}
  ```
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs:92-122` configures IL2CPP Release + ARM64 + Vulkan, but never sets `ManagedStrippingLevel`, `Il2CppCodeGeneration`, `submitAnalytics`, or `usePlayerLog`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Verify zero script refs | `Select-String -Path unity/Assets/Game/Scripts/**/*.cs -Pattern "Purchasing|Analytics|NavMesh|Tilemap|SpriteShape|Playables|Physics2D|ParticleSystem"` | Zero matches |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0, smaller APK size vs baseline (~119.7 MB) |

## Scope

**In scope**:
- `unity/Packages/manifest.json` (and Unity-regenerated `unity/Packages/packages-lock.json`)
- `unity/Assets/Resources/BillingMode.json` (delete along with its `.meta`)
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs`
- `unity/ProjectSettings/ProjectSettings.asset`

**Out of scope**:
- Do NOT touch `unity/Assets/TextMesh Pro/` or `com.unity.ugui` / `com.unity.render-pipelines.universal` / `com.unity.inputsystem` / `com.unity.2d.sprite` / `com.unity.test-framework`.
- Do NOT touch `unity/Assets/Settings/InputSystem_Actions.inputactions` or URP assets.

## Git workflow

- Branch: `advisor/007-prune-unity-packages-and-stripping`
- Commit: `chore(deps): prune unused Unity packages/modules and enable IL2CPP stripping`

## Steps

### Step 1: Delete `BillingMode.json` and prune `unity/Packages/manifest.json`

1. Delete `unity/Assets/Resources/BillingMode.json` and `unity/Assets/Resources/BillingMode.json.meta`.
2. Remove from `unity/Packages/manifest.json`:
   - Packages: `com.unity.2d.animation`, `com.unity.2d.spriteshape`, `com.unity.2d.tilemap`, `com.unity.2d.tilemap.extras`, `com.unity.2d.tooling`, `com.unity.ai.navigation`, `com.unity.analytics`, `com.unity.collab-proxy`, `com.unity.multiplayer.center`, `com.unity.purchasing`, `com.unity.timeline`, `com.unity.xr.legacyinputhelpers`.
   - Keep packages: `com.unity.2d.sprite`, `com.unity.ide.rider`, `com.unity.ide.visualstudio`, `com.unity.inputsystem`, `com.unity.render-pipelines.universal`, `com.unity.test-framework`, `com.unity.ugui`.
   - Remove unused built-in modules: `ai`, `assetbundle`, `cloth`, `director`, `particlesystem`, `physics`, `physics2d`, `physicscore2d`, `terrain`, `terrainphysics`, `tetgen`, `tilemap`, `timelinefoundation`, `umbra`, `unityanalytics`, `unitywebrequest`, `unitywebrequestassetbundle`, `unitywebrequestaudio`, `unitywebrequesttexture`, `unitywebrequestwww`, `vehicles`, `video`, `wind`, `xr`.
   - Keep built-in modules required by URP/uGUI/TMP/InputSystem/Audio/JSON/Android: `accessibility`, `adaptiveperformance`, `androidjni`, `animation`, `audio`, `imageconversion`, `imgui`, `jsonserialize`, `screencapture`, `ui`, `uielements`, `vectorgraphics`.
   - Note: if Unity's UPM solver requires any of `physics2d`/`particlesystem`/`unitywebrequest` as a transitive dependency of URP/uGUI/TestFramework, re-add ONLY the specific module flagged in `logs/build.log`!

**Verify**: Run Unity EditMode tests (`Unity.exe -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml`) → exits 0 with zero package resolution or compile errors (and regenerates `packages-lock.json`).

### Step 2: Configure IL2CPP stripping and disable release telemetry/player logs in `BuildTool.cs`

In `unity/Assets/Game/Scripts/Editor/BuildTool.cs` inside `ConfigurePlayer()`:
```csharp
PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
PlayerSettings.SetIl2CppCodeGeneration(android, Il2CppCodeGeneration.OptimizeSize);
PlayerSettings.submitAnalytics = false;
PlayerSettings.usePlayerLog = false;
```
Also ensure a `unity/Assets/Game/link.xml` exists ONLY if IL2CPP stripping removes any reflection-serialized `SaveData`/`HeroSave`/`SlotSave` type (verify via `JsonUtility` fields — `[Serializable]` fields directly referenced by `SaveData` are normally preserved, and test on device or check build log).

**Verify**: Run `& .\tools\build-android.ps1 -NoInstall` → exits 0; record before/after APK size in commit message.

## Test plan

- Unity EditMode test suite exits 0.
- Full Android IL2CPP release APK build (`& .\tools\build-android.ps1 -NoInstall`) succeeds cleanly with zero missing-assembly or stripping linker errors.
- If a device is attached, install and launch to verify `SaveData` load/save, Menu → Map → Formation → Lane → Arena → Report all work without `MissingMethodException` or `TypeLoadException`.

## Done criteria

- [ ] `unity/Assets/Resources/BillingMode.json` removed
- [ ] All 11 unused UPM packages removed from `unity/Packages/manifest.json` and `packages-lock.json` updated
- [ ] `BuildTool.ConfigurePlayer()` sets `ManagedStrippingLevel.Medium`, `Il2CppCodeGeneration.OptimizeSize`, `submitAnalytics = false`, `usePlayerLog = false`
- [ ] Unity EditMode tests exit 0 and `tools/build-android.ps1 -NoInstall` exits 0 with smaller APK
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Unity UPM fails to resolve `manifest.json` after re-adding any required transitive module.
- IL2CPP stripping breaks runtime `JsonUtility` serialization or URP shaders and cannot be resolved with a minimal `link.xml`.

## Maintenance notes

- If you later add Google Play Billing, Firebase, or Unity Ads, re-add only the specific package needed and update Play Data Safety disclosures accordingly.
- Note that `unity/Assets/Scenes/SampleScene.unity` and `Assets/Settings/Scenes/URP2DSceneTemplate.unity` are not in `EditorBuildSettings.scenes`, so pruning `2d.tilemap`/`2d.spriteshape` won't affect builds.
