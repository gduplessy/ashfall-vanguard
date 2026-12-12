# Plan 018: Direction — Combat QoL (Pause/Mute/Auto-Ult/Retreat confirm), live balance harness, and per-zone records

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/016-retire-dead-autobattler-and-refactor-screens.md`
> is `DONE` (and `017` if executed). Inspect `CombatWidgets.cs`, `Sfx.cs`,
> `SaveData.cs`, `LaneScreen.cs`, `ArenaScreen.cs`, and `tools/balance/Program.cs`.

## Status

- **Priority**: P3
- **Effort**: M (coarse estimate — 1–2 days)
- **Risk**: LOW
- **Depends on**: `plans/016-retire-dead-autobattler-and-refactor-screens.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Three high-value polish & tooling gaps sit right next to already-built assets:
1. Mobile battles lack Pause and Audio Mute controls (`Sfx.cs` has no mute flag), `"Retreat"` wipes the entire march in one unconfirmed tap, and `SaveData.autoUlts` is already persisted on disk without being wired to live combat.
2. `tools/balance/Program.cs` still simulates the retired `BattleSim` (and drifts from `SaveData`'s defeat pity divisor `1/4` vs `1/3`), giving zero real balance telemetry for `LaneScreen`/`ArenaScreen`.
3. `SaveData` discards best clear time, best combo, and star ratings after `ReportScreen`, and the 60 bundled weather stage variants (`_b` night rain, `_c` foggy dawn) are randomized silently with no ambient rain/ash feel or map record progression.

## Current state

- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:24,26`: persists `public bool autoUlts;` and `public int speed = 1;`.
- `unity/Assets/Game/Scripts/Runtime/Sfx.cs:41-51`: `Play(...)` and `Ambience(...)` have no mute toggle.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:1186` & `ArenaScreen.cs:1049`: `"Retreat"` button immediately zeroes squad HP/soldiers on single tap.
- `tools/balance/Program.cs:1-27`: simulates `BattleSim` (retired) instead of real-time Lane/Arena scaling curves.
- `unity/Assets/Game/Scripts/Runtime/Art.cs:107-120`: picks base / `_b` / `_c` stage map variant without exposing which weather variant was chosen.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Live balance sweep | `dotnet run --project tools/balance` | Exit 0, prints L1–L20 DPS/HP clear-time & casualty report |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/Sfx.cs` (add `Muted` toggle persisting via `SaveData.muted`, muting both SFX and `_amb`)
- `unity/Assets/Game/Scripts/Runtime/CombatWidgets.cs` (add shared `CombatPauseOverlay`: Pause button replacing raw `"Retreat"`, Resume, Mute toggle, Auto-Ult toggle, and Confirm Retreat)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` & `ArenaScreen.cs` (wire `CombatPauseOverlay`, Auto-Ult firing when `SaveData.Current.autoUlts` is enabled, read shared scaling tables from `Ashfall.Sim`, pass weather variant to `Fx` for light rain/ash ambience)
- `unity/Assets/Game/Scripts/Runtime/Art.cs` (expose `CurrentStageVariant` enum: `Dusk`, `NightRain`, `FoggyDawn`)
- `unity/Assets/Game/Scripts/Runtime/Fx.cs` (lightweight pooled rain-streak / ash-drift ambient mode driven by `CurrentStageVariant`)
- `unity/Assets/Game/Scripts/Sim/CombatTuning.cs` (create — pure-C# weapon/enemy/boss HP & DPS scaling tables shared by Runtime & `tools/balance`)
- `unity/Assets/Game/Scripts/Sim/BattleSim.cs` (delete once `tools/balance` & `SimTests` no longer depend on it!)
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs`, `ProgressionRules.cs`, & `Screens.cs` (persist `muted`, per-zone `ZoneRecord` best time/combo/stars, display stars on `MapScreen`)
- `tools/balance/Program.cs` (rewrite to simulate real-time `CombatTuning` DPS vs HP clear time across L1–L20)

**Out of scope**:
- Do NOT add monetized stores, cloud saves, or leaderboards.

## Git workflow

- Branch: `advisor/018-direction-combat-qol-and-balance-records`
- Commits:
  1. `feat(combat): add shared Pause/Mute/Auto-Ult/Retreat-confirm overlay`
  2. `feat(sim): extract CombatTuning, migrate tools/balance to live combat, and retire BattleSim`
  3. `feat(meta): persist per-zone best records/stars and weather ambient FX`

## Steps

### Step 1: Add `Sfx.Muted` and shared `CombatPauseOverlay` + Auto-Ult support

1. In `SaveData.cs`: add `public bool muted;` (defaults `false` on older saves). Remove dead `public int speed = 1;` if unused.
2. In `Sfx.cs`: add `public bool Muted { get; set; }` controlling `_amb.mute` and early-returning from `Play(...)`; initialize from `SaveData.Current.muted` in `GameBoot.Awake()`.
3. In `CombatWidgets.cs`: build `CombatPauseOverlay`:
   - Top-right `"||"` Pause button (replaces the unconfirmed `"Retreat"` button in both `LaneScreen` and `ArenaScreen`).
   - Opening Pause sets `Time.timeScale = 0f` (and ALWAYS restores `Time.timeScale = 1f` on Resume, Retreat, `OnDestroy`, and `GameBoot.Clear()`!).
   - Overlay buttons: **Resume**, **Sound: ON/OFF**, **Auto-Ults: ON/OFF** (persisted via `SaveData.Current.Save()`), and **Retreat** (with inline `"Confirm Retreat?"` two-tap guard).
   - Also auto-pause on Android `OnApplicationPause(true)` during active combat (`!_over`).
4. In `LaneScreen` and `ArenaScreen`: when `SaveData.Current.autoUlts && !_over`, automatically trigger ready hero cards inside `HeroUltBar` tick (with a brief 0.5 s stagger so all 3 ults don't stack on the exact same frame).

**Verify**: Inspect `GameBoot.Clear()` and `CombatPauseOverlay` to confirm `Time.timeScale` is unconditionally restored to `1f` on every exit path.

### Step 2: Extract `CombatTuning` into `Ashfall.Sim`, update `tools/balance`, and delete retired `BattleSim.cs`

1. Create `unity/Assets/Game/Scripts/Sim/CombatTuning.cs` holding the real-time weapon stats (`Pistol`..`Flamethrower`), zone HP multiplier (`Math.Pow(1.13, level - 1)`), zombie/boss base HP & damage, and alpha HP formulas.
2. Point `LaneScreen.cs` and `ArenaScreen.cs` at `CombatTuning` so runtime and balance tool share ONE source of truth.
3. Rewrite `tools/balance/Program.cs` to simulate a 20-level campaign using `CombatTuning` + `ProgressionRules` (using the exact same `RewardTroops / 4` pity rule!) and print expected clear time, peak DPS vs Boss HP, and troop pool trajectory per level; exit `1` if any level is mathematically unwinnable.
4. Delete retired `unity/Assets/Game/Scripts/Sim/BattleSim.cs` (and `.meta`) and migrate `SimTests.cs` to test `CombatTuning`, `Counter`, `Campaign`, `Db`, and `ProgressionRules`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` AND `dotnet run --project tools/balance` both exit 0!

### Step 3: Persist per-zone records/stars and add lightweight weather ambient FX

1. Add `[Serializable] public class ZoneRecord { public int level; public int bestSeconds; public int bestCombo; public int stars; }` and `public List<ZoneRecord> records = new List<ZoneRecord>();` to `SaveData` (sanitized safely on load for old saves where `records == null`).
2. Compute 1–3 stars on victory (e.g., 1★ clear, 2★ ≥ 50% survivors or best combo ≥ 15, 3★ ≥ 80% survivors and no wiped squads), record best time/combo/stars in `ProgressionRules`, show stars beneath cleared nodes on `MapScreen`, and display `"NEW BEST!"` on `ReportScreen`.
3. Expose `Art.CurrentVariant` (`Dusk`, `NightRain`, `FoggyDawn`) from `Art.StageMap` and let `Fx.AmbientTick` spawn subtle diagonal rain streaks on `NightRain` and pale drifting ash on `FoggyDawn` (reusing the existing `Fx` particle pool with zero extra GameObjects).

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj`, Unity EditMode tests, and `& .\tools\build-android.ps1 -NoInstall` all exit 0.

## Test plan

- Automated NUnit tests for `CombatTuning`, `ZoneRecord` star calculation/persistence, and `ProgressionRules` pass under `dotnet test` and Unity EditMode.
- `dotnet run --project tools/balance` completes L1–L20 with exit 0.
- Manual check: pause mid-fight, background app on Android, resume, toggle Mute and Auto-Ults, confirm Retreat restores `Time.timeScale = 1f`, verify stars show on `MapScreen`.

## Done criteria

- [ ] Shared `CombatPauseOverlay` (Pause, Resume, Mute, Auto-Ult, confirmed Retreat, `OnApplicationPause`) active in both `LaneScreen` and `ArenaScreen`; `Time.timeScale` always restored to `1f`
- [ ] `CombatTuning.cs` shared by `LaneScreen`, `ArenaScreen`, and `tools/balance`; retired `BattleSim.cs` removed
- [ ] Per-zone best time, combo, and 1–3 stars persisted in `SaveData` and displayed on `MapScreen` / `ReportScreen`
- [ ] Weather ambient FX (`NightRain` / `FoggyDawn`) driven by `Art.CurrentVariant` via existing `Fx` pool
- [ ] `dotnet test`, `dotnet run --project tools/balance`, Unity EditMode tests, and Android APK build all exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `Time.timeScale = 0f` freezes UI button hover/press feedback (`PressScale` already uses `Time.unscaledDeltaTime`, verify `CombatPauseOverlay` uses unscaled time only).
- `tools/balance` discovers an unwinnable level curve after Plan 017 — report the exact level numbers and DPS/HP gap before tuning.

## Maintenance notes

- `Time.timeScale = 1f` MUST remain in `GameBoot.Clear()` so no screen transition can ever leave the app frozen at `timeScale = 0`.
