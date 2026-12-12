# Plan 023: More Juice & Meta Progression — Spendable Scrap Armory, Hit-Stop, Boss Enrage Phases & Weapon Feel

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/002-fast-tests-and-savedata-coverage.md`,
> `plans/016-retire-dead-autobattler-and-refactor-screens.md`, and
> `plans/020-more-guns-and-synergies.md` are `DONE` in `plans/README.md`.

## Status

- **Priority**: P2 (Core Fun & Replay Loop)
- **Effort**: M
- **Risk**: LOW
- **Depends on**: `plans/002-fast-tests-and-savedata-coverage.md`, `plans/016-retire-dead-autobattler-and-refactor-screens.md`, `plans/020-more-guns-and-synergies.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Two things make mobile action shooters genuinely addictive:
1. **Tactile combat juice**: `docs/DESIGN.md:46` promised `"hit-stop on ults"`, which was never built; bosses currently don't visually or dramatically change when enraged at 50% HP; and weapon crits/multi-kills lack visceral punch.
2. **Between-run upgrades**: Right now winning/losing only adjusts troop counts and hero XP—there is no currency you choose how to spend! Adding **Scrap** earned from every kill, crate, elite, and boss plus a snappy **Armory Upgrades** panel on `MapScreen` gives players a constant `"one more run to afford the next upgrade!"` loop.

## Current state

- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:19-26`: stores `cleared`, `tier`, troop counts, `heroes`, `slots` — no spendable currency or permanent meta-upgrades.
- `unity/Assets/Game/Scripts/Runtime/Fx.cs:296-313`: `CameraRig` handles shake and drift, but has no `HitStop(float duration)` freeze-frame helper.
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:670-671`: computes `float enraged = 1 - b.Hp / b.MaxHp;` for attack cooldowns, with no dramatic 50% HP Phase-2 trigger (roar, banner, aura tint, shockwave).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, new Armory upgrade math tests pass |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/ArmoryUpgrades.cs` (create — pure-C# upgrade catalog, costs, level caps, and stat bonuses)
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs` & `ProgressionRules.cs` (persist `scrap` currency and upgrade levels, award Scrap on victory/defeat/Endless)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (add `"Armory"` modal/screen button on `MapScreen` with Scrap balance, upgrade cards, cost pills, and buy SFX)
- `unity/Assets/Game/Scripts/Runtime/Fx.cs` (add safe `HitStop(float unscaledSeconds)` coroutine on `CameraRig` or `Fx` that respects Pause and always restores `Time.timeScale = 1f`, plus ejected brass shell-casing sparks & crit numbers!)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` & `ArenaScreen.cs` (apply Armory bonuses, trigger 45 ms hit-stop on Ults/Boss kills/Barrel blasts, add Boss 50% HP Enrage Phase transition with roar + crimson pulse)
- `unity/Assets/Game/Tests/Editor/ArmoryTests.cs` (create — NUnit tests for Scrap awards, purchase validation, insufficient-scrap rejection, and max-level caps)

**Out of scope**:
- No real-money IAP or microtransactions — Scrap is 100% earned through gameplay.

## Git workflow

- Branch: `advisor/023-more-juice-upgrades-and-gamefeel`
- Commits:
  1. `feat(meta): add Scrap currency and Armory permanent upgrades with unit tests`
  2. `feat(juice): add hit-stop, critical hits, and Boss 50% HP Enrage phase`

## Steps

### Step 1: Implement pure-C# `ArmoryUpgrades` in `Ashfall.Sim` + `SaveData` persistence

Create `unity/Assets/Game/Scripts/Sim/ArmoryUpgrades.cs` with 6 high-fun permanent upgrades (levels 0–5 each, escalating Scrap cost `100 * (lvl + 1)^1.6`):
1. **Firepower** (`+8%` weapon & squad damage per level)
2. **Reinforced Gear** (`+5%` starting armor / max HP per level)
3. **Rapid Deployment** (`+2` starting soldiers in Lane / `+6%` squad size in Arena per level)
4. **Airstrike Readiness** (`-2.5s` airstrike recharge per level)
5. **Lucky Crit** (`+5%` crit chance per level for `2×` yellow-gold impact hits!)
6. **Salvage Crew** (`+15%` Scrap earned per level)

Add `public int scrap;` and `public int[] upgrades = new int[6];` to `SaveData` (sanitized safely to length 6 in `ProgressionRules.Sanitize` so old saves migrate seamlessly). Award Scrap in `ProgressionRules.ApplyBattleResult` based on kills + level reward (even on defeats/Endless so every run moves you closer to an upgrade!).

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` exits 0 with new `ArmoryTests` passing.

### Step 2: Build the `"Armory"` upgrade modal on `MapScreen`

In `unity/Assets/Game/Scripts/Runtime/Screens.cs`:
- Display current Scrap balance (`"SCRAP 1,240"`) and an `"Armory"` button on the `MapScreen` top bar.
- Tapping `"Armory"` opens a clean modal (following `MapScreen.ShowSheet`'s dim-overlay pattern) listing the 6 upgrade cards with icon, level pips (`●●○○○`), current → next stat bonus, and a tactile `"UPGRADE · 240"` button (`UI.Style.Primary` when affordable, disabled when short or `MAX`).
- Buying plays `Sfx.I.Play("combo")` + refreshes Scrap & card state immediately and saves.

**Verify**: Unity EditMode tests exit 0.

### Step 3: Add Hit-Stop, Critical Hits, and Boss 50% HP Enrage Phase

1. In `Fx.cs` (`CameraRig`):
   - Add `public void HitStop(float unscaledSeconds = 0.045f)` (uses `Time.timeScale = 0.08f` for `unscaledSeconds` via `WaitForSecondsRealtime`, skips if game is paused at `Time.timeScale == 0f`, and restores `Time.timeScale = 1f` cleanly in `finally` / `OnDisable`).
2. In `LaneScreen.cs` and `ArenaScreen.cs`:
   - Apply all 6 `ArmoryUpgrades` bonuses at battle init.
   - Roll `Lucky Crit` on damage hits (`2×` damage + bright gold floating number `"CRIT!"` + extra sparks).
   - Call `CameraRig.I.HitStop(0.05f)` on Hero Ult activation, Boss death, and Explosive Barrel blasts.
   - In `ArenaScreen.BossBrain` and `LaneScreen.UpdateBoss`: track `bool _bossEnraged;`. When `_boss.Hp <= _boss.MaxHp * 0.5f && !_bossEnraged`, trigger `"ENRAGED!"` banner, `Sfx.I.Play("growl", 1f, 0)`, shockwave ring, subtle red rim-tint on boss sprite, and `20%` faster boss attack cadence!

**Verify**: `dotnet test`, Unity EditMode tests, and `& .\tools\build-android.ps1 -NoInstall` all exit 0.

## Test plan

- Automated NUnit tests in `ArmoryTests.cs` covering purchase deductions, insufficient Scrap rejection, max-level bounds, and stat multiplier stacking.
- Manual PlayMode / Android test: earn Scrap in Zone 1 → buy Firepower & Lucky Crit in Armory → verify gold `CRIT!` popups, snappy hit-stop on Ults/Boss kill, and Boss Enrage trigger at 50% HP.

## Done criteria

- [ ] `ArmoryUpgrades.cs` in `Ashfall.Sim` with 6 permanent upgrades and full unit test coverage
- [ ] Scrap currency awarded after runs and spendable in `MapScreen`'s `"Armory"` modal
- [ ] `CameraRig.HitStop` implemented safely without interfering with Pause (`Time.timeScale == 0`)
- [ ] Critical hits and Boss 50% HP Enrage phase active in both `LaneScreen` and `ArenaScreen`
- [ ] `dotnet test`, Unity EditMode tests, and Android APK build all exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `HitStop` unpauses a paused game (`Time.timeScale == 0f`) — guard strictly with `if (Time.timeScale <= 0.01f) return;` before starting and before restoring `1f`!

## Maintenance notes

- If you later add daily challenges or achievement rewards, awarding Scrap plugs straight into the Armory loop with zero new currencies needed.
