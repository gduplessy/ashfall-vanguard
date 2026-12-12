# Plan 015: Configure Android Play Store release signing (AAB, R8, SemVer/versionCode) and harden build/art scripts

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `BuildTool.cs`, `ProjectSettings.asset`, `tools/build-android.ps1`,
> `art/gen_assets.sh`, and `VERSION` (from Plan 001).

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`, `plans/007-prune-unity-packages-and-stripping.md`
- **Category**: security
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`BuildTool.BuildAndroid()` currently hardcodes `buildAppBundle = false` (APK only), overwrites `bundleVersion = "0.1.0"` and `bundleVersionCode = 1` on every build, leaves custom keystore signing disabled (debug keystore), and keeps `AndroidMinifyRelease: 0` (no R8 shrinking/obfuscation) — making artifacts ineligible for Google Play upload. Meanwhile, `tools/build-android.ps1` hardcodes machine-specific Unity/ADB paths and prints `INSTALL DONE` even when `adb install` fails or no device is attached, and `art/gen_assets.sh` fails to validate CLI asset names, ignores background job failures, and duplicates 40 `_b`/`_c` prompt suffixes.

## Current state

- `unity/Assets/Game/Scripts/Editor/BuildTool.cs:35-53,98-99`:
  ```csharp
  EditorUserBuildSettings.buildAppBundle = false;
  ...
  PlayerSettings.bundleVersion = "0.1.0";
  PlayerSettings.Android.bundleVersionCode = 1;
  ```
- `unity/ProjectSettings/ProjectSettings.asset:278-279,291,297`:
  ```yaml
  AndroidKeystoreName: 
  AndroidKeyaliasName: 
  androidUseCustomKeystore: 0
  AndroidMinifyRelease: 0
  ```
- `tools/build-android.ps1:6,26-33`: hardcodes Unity Hub/ADB paths, doesn't abort when device wait times out, ignores `$LASTEXITCODE` on `adb install`.
- `art/gen_assets.sh:86-146`: duplicates 40 variant prompts, doesn't check `[[ -v P[$n] ]]`, and ignores subshell failures (`echo "ALL DONE"` exits `0`).
- `art/key_bg.py` & `art/process.py`: depend on `pillow`, `numpy`, `scipy` with no `art/requirements.txt`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Dev APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0, APK built with version read from `VERSION` |
| Bash syntax check | `bash -n art/gen_assets.sh` | Exit 0 |
| Test invalid art key rejection | `bash art/gen_assets.sh __nonexistent_key__` | Exits non-zero with clear error, creates no log file |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs` (read `VERSION`, support `ANDROID_VERSION_CODE` env var, add `BuildAndroidRelease` AAB + R8 + env-var keystore signing)
- `tools/build-android.ps1` (parameterize paths with env-var fallbacks, `-Release` switch for AAB, device-wait + `$LASTEXITCODE` checks)
- `art/gen_assets.sh` (validate keys against `P`, fail non-zero if any generation fails, generate `_b`/`_c` prompts programmatically from base map)
- `art/requirements.txt` (create — pin `pillow`, `numpy`, `scipy`)

**Out of scope**:
- NEVER create, hardcode, or commit any `.keystore`, `.jks`, or keystore passwords in the repository! Keystore path/alias/passwords are read exclusively from environment variables at release build time.
- Do NOT invoke Codex image generation here (that is `plans/019-codex-graphics-refresh.md`).

## Git workflow

- Branch: `advisor/015-android-release-signing-and-scripts`
- Commits: one for `BuildTool.cs` + `tools/build-android.ps1`, one for `art/gen_assets.sh` + `art/requirements.txt`.

## Steps

### Step 1: Read `VERSION` and add `BuildTool.BuildAndroidRelease` (AAB + R8 + env-var signing)

In `unity/Assets/Game/Scripts/Editor/BuildTool.cs`:
1. Add `static void ApplyVersioning()`:
   - Read `../VERSION` (trimmed) if present, else fallback `"0.1.0"`, and set `PlayerSettings.bundleVersion`.
   - Read `Environment.GetEnvironmentVariable("ANDROID_VERSION_CODE")`; if parsed as positive `int`, set `PlayerSettings.Android.bundleVersionCode` (otherwise preserve existing `ProjectSettings` value instead of resetting to `1`!).
2. Keep `BuildAndroid()` as the local unsigned/debug APK workflow (`Builds/AshfallVanguard.apk`), calling `ApplyVersioning()`.
3. Add `[MenuItem("Ashfall/Build Android Release AAB")] public static void BuildAndroidRelease()`:
   - Read required env vars: `ANDROID_KEYSTORE_PATH`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS`. If any is missing or the keystore file doesn't exist, log `[Ashfall] Missing release signing env vars` and exit `1` in batchmode (NEVER fall back to debug keystore silently!).
   - Configure `PlayerSettings.Android.useCustomKeystore = true`, keystore/alias/passwords (never logged!), `PlayerSettings.Android.minifyRelease = true`, `EditorUserBuildSettings.buildAppBundle = true`, output `../Builds/AshfallVanguard.aab`.
   - Clear `keystorePass`/`keyaliasPass` in a `finally` block so credentials are never written to `ProjectSettings.asset`.

**Verify**: Run `& .\tools\build-android.ps1 -NoInstall` → exits 0; inspect `git diff unity/ProjectSettings/ProjectSettings.asset` to confirm zero secrets/passwords appear.

### Step 2: Harden `tools/build-android.ps1`

In `tools/build-android.ps1`:
1. Add `param([switch]$NoInstall, [switch]$Release)` and optional `$UnityExe = $env:UNITY_EXE`, `$AndroidSdk = $env:ANDROID_SDK_ROOT`.
2. Fall back to current default paths when env vars are unset, and validate `if (-not (Test-Path $unity)) { throw "Unity not found at $unity (set UNITY_EXE)" }`.
3. When `-Release` is passed, execute `BuildTool.BuildAndroidRelease`, check `Builds\AshfallVanguard.aab`, and skip `adb install` (AABs install via `bundletool`, not `adb install`).
4. In the device install block:
   - Track `$found = $false` in the wait loop; if `-not $found`, write `"No Android device detected"` and `exit 1`.
   - Check `if ($LASTEXITCODE -ne 0) { throw "adb install failed ($LASTEXITCODE)" }` right after `& $adb install -r $apk`.

**Verify**: `& .\tools\build-android.ps1 -NoInstall` → exits 0 cleanly.

### Step 3: Harden `art/gen_assets.sh` and add `art/requirements.txt`

1. In `art/gen_assets.sh`:
   - Remove the 3 dead `bg_street`/`bg_highway`/`bg_plant` entries (deleted in Plan 011).
   - Replace the 40 duplicated `_b`/`_c` prompt lines (`87-126`) with a short loop over base `lane_*`/`arena_*` keys appending `NIGHT_VAR` and `DAWN_VAR` suffixes.
   - Before spawning subshells, validate every requested name:
     ```bash
     for n in "${names[@]}"; do
       if [[ -z "${P[$n]+x}" ]]; then
         echo "ERROR: unknown asset key '$n'" >&2
         exit 1
       fi
     done
     ```
   - Track subshell exit codes (`failed=0`; return `1` from `gen()` if output file wasn't created; collect statuses on `wait`) and exit `1` if `failed > 0`.
2. Create `art/requirements.txt`:
   ```txt
   pillow>=10.0.0
   numpy>=1.26.0
   scipy>=1.11.0
   ```

**Verify**: `bash -n art/gen_assets.sh` → exit 0; `bash art/gen_assets.sh __invalid__` → exits 1 and creates zero files in `art/logs/`.

## Test plan

- `bash -n art/gen_assets.sh` exits 0; unknown asset key exits 1.
- `& .\tools\build-android.ps1 -NoInstall` exits 0 and builds `Builds/AshfallVanguard.apk` using `VERSION`.
- Verify `BuildAndroidRelease` without env vars fails fast with exit 1 instead of producing an unsigned AAB.

## Done criteria

- [ ] `BuildTool` reads `VERSION` + optional `ANDROID_VERSION_CODE`, and provides `BuildAndroidRelease` (AAB + R8 + env-var keystore, zero secrets persisted)
- [ ] `tools/build-android.ps1` parameterizes Unity/ADB paths, supports `-Release`, and checks device presence + `$LASTEXITCODE`
- [ ] `art/gen_assets.sh` validates keys, deduplicates `_b`/`_c` prompts, removes dead `bg_*`, and exits non-zero on failure
- [ ] `art/requirements.txt` exists
- [ ] Zero secret values or keystore passwords in `git diff`
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `PlayerSettings.Android.keystorePass` gets serialized into `ProjectSettings.asset` (ensure `AssetDatabase.SaveAssets()` is NOT called while passwords are set, and clear them in `finally`).
- `tools/build-android.ps1 -NoInstall` fails to build.

## Maintenance notes

- To release a new Play Store version: bump `VERSION` (e.g., `0.2.0`), update `CHANGELOG.md`, tag `v0.2.0`, set `ANDROID_VERSION_CODE=<N>` + keystore env vars in your local shell or CI secrets, and run `.\tools\build-android.ps1 -Release`.
