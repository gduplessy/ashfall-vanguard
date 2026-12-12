# Plan 005: Gate `"All zones"` `devUnlock` progression bypass out of release builds

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Scripts/Runtime/SaveData.cs` and
> `unity/Assets/Game/Scripts/Runtime/Screens.cs` (or run
> `git diff --stat <001-SHA>..HEAD -- unity/Assets/Game/Scripts/Runtime/SaveData.cs unity/Assets/Game/Scripts/Runtime/Screens.cs`).

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: security
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`MapScreen` unconditionally renders an `"All zones: ON/OFF"` debug toggle button in release Android builds (`BuildTool.BuildAndroid` uses `BuildOptions.None` and IL2CPP Release). Any player can tap it to enter Zone 20 immediately and farm Zone 20 defeat pity rewards (+512 of every troop type per instant Retreat) or repeat-win XP/troops, completely breaking campaign progression.

## Current state

- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:25`:
  ```csharp
  public bool devUnlock;                      // TEMP testing: every zone selectable; progression unchanged
  ```
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:137-141,151`:
  ```csharp
  var dev = UI.Btn(bar.transform, s.devUnlock ? "All zones: ON" : "All zones: OFF", () =>
  {
      s.devUnlock = !s.devUnlock; s.Save(); Sfx.I.Play("ui"); GameBoot.I.ShowMap();
  }, s.devUnlock ? UI.Style.Primary : UI.Style.Ghost, 20);
  dev.GetComponent<RectTransform>().At(1, 1, 230, 56, -20, -24);
  ...
  bool cleared = lvl <= s.cleared, current = lvl == s.cleared + 1, locked = !s.devUnlock && lvl > s.cleared + 1;
  ```

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Check preprocessor guards | `Select-String -Path unity/Assets/Game/Scripts/Runtime/Screens.cs,unity/Assets/Game/Scripts/Runtime/SaveData.cs -Pattern "devUnlock|UNITY_EDITOR"` | All UI & unlock uses gated by `UNITY_EDITOR \|\| DEVELOPMENT_BUILD` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/Screens.cs`
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs`

**Out of scope**:
- Do NOT remove `public bool devUnlock;` from `SaveData` JSON schema (keeping the serialized field preserves backward compatibility for developer saves in Editor/Dev builds, while forcing it `false` in release builds).

## Git workflow

- Branch: `advisor/005-gate-dev-unlock-cheat`
- Commit: `fix(security): gate devUnlock toggle to Editor and Development builds`

## Steps

### Step 1: Force `devUnlock = false` in release builds inside `SaveData`

In `unity/Assets/Game/Scripts/Runtime/SaveData.cs`:
1. Add a helper property:
   ```csharp
   public bool IsDevUnlocked =>
   #if UNITY_EDITOR || DEVELOPMENT_BUILD
       devUnlock;
   #else
       false;
   #endif
   ```
2. Inside `SaveData.Load()`, add:
   ```csharp
   #if !(UNITY_EDITOR || DEVELOPMENT_BUILD)
   Current.devUnlock = false;
   #endif
   ```

**Verify**: Inspect `SaveData.cs` to confirm `IsDevUnlocked` evaluates to `false` in non-dev builds even if a tampered save has `"devUnlock":true`.

### Step 2: Wrap the `"All zones"` button in `MapScreen` with `#if UNITY_EDITOR || DEVELOPMENT_BUILD`

In `unity/Assets/Game/Scripts/Runtime/Screens.cs`:
1. Wrap lines 137–141 (`var dev = UI.Btn(...)`) in `#if UNITY_EDITOR || DEVELOPMENT_BUILD` ... `#endif`.
2. At line 151, change `locked = !s.devUnlock && lvl > s.cleared + 1;` to `locked = !s.IsDevUnlocked && lvl > s.cleared + 1;`.

**Verify**: Run Unity EditMode tests → exits 0 with zero compile errors.

## Test plan

- Verify Editor/Development builds still compile cleanly and retain `"All zones"` for developer testing.
- Verify Release Android build (`& .\tools\build-android.ps1 -NoInstall`) compiles cleanly with `UNITY_EDITOR` and `DEVELOPMENT_BUILD` undefined (catches any `#if` syntax/variable errors in the release branch!).

## Done criteria

- [ ] `"All zones"` button in `Screens.cs` is wrapped in `#if UNITY_EDITOR || DEVELOPMENT_BUILD`
- [ ] `SaveData.IsDevUnlocked` returns `false` and `SaveData.Load()` clears `devUnlock` in release builds
- [ ] Unity EditMode tests exit 0
- [ ] Release Android build (`tools/build-android.ps1 -NoInstall`) exits 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `Screens.cs` or `SaveData.cs` no longer matches the excerpts in "Current state".
- A release Android build fails to compile due to a preprocessor branch error.

## Maintenance notes

- If a QA/staging Android build needs the zone-skip button, build with `BuildOptions.Development` so `DEVELOPMENT_BUILD` is defined rather than re-exposing the toggle in Release builds.
