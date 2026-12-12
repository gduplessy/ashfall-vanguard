# Plan 017: Direction — Honor Formation troop classes, counters, and hero passives/affinity in live combat

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/016-retire-dead-autobattler-and-refactor-screens.md`
> is `DONE`. Read `Defs.cs`, `Screens.cs` (`FormationScreen`), `LaneScreen.cs`,
> and `ArenaScreen.cs` before beginning.

## Status

- **Priority**: P3
- **Effort**: L (coarse estimate — design spike + implementation + tuning)
- **Risk**: MED
- **Depends on**: `plans/016-retire-dead-autobattler-and-refactor-screens.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`FormationScreen` prominently teaches the counter triangle (`MELEE > RANGED > HEAVY > MELEE`, `+25%` damage) with per-slot `STRONG VS` / `WEAK VS` badges (`Screens.cs:255,388-399`), and `Defs.cs:88-101` defines distinct `Passive` (`Atk`, `Def`, `Hp`, `Leth`), `PassiveValue`, and `Affinity` (`x1.5` passive bonus when leading matching troop class) for all 6 heroes. Yet in live gameplay, `LaneScreen` collapses all 3 squads into one class-agnostic `_soldiers` pool (troop type only controls whether every 9th figure renders as a Rig), and neither `LaneScreen` nor `ArenaScreen` applies hero passives or affinity. Wiring these mechanics into real-time combat makes squad composition, counter-picking, and hero unlocks meaningfully pay off.

## Current state

- `unity/Assets/Game/Scripts/Sim/Defs.cs:48-50,88-101`:
  - `vex`: Melee affinity, `+15% Atk`
  - `juno`: Ranged affinity, `+30% Leth` (in real-time combat, map `Leth` to critical/bonus damage or armor-piercing multiplier!)
  - `brick`: Heavy affinity, `+20% Def`
  - `ilse`: Any (`null`) affinity, `+15% Hp`
  - `sable`: Ranged affinity, `+10% Atk`
  - `ox`: Melee affinity, `+25% Def`
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:115-118,491`: merges `_march` into scalar `_soldiers`, `_baseDmg`, and cosmetic `_rigShare`; ignores `UnitClass`, `Counter.Mult`, `HeroDef.Passive`, and `Affinity`.
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:139-148,350,367`: applies `Counter.Mult` per squad, but ignores `HeroDef.Passive` and `Affinity` (uses flat `1f + 0.03f * HeroLevel`).
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:373`: shows `"LV X · ULTNAME"` on hero cards without displaying passive or affinity match bonus.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, new passive/composition tests pass |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/MarchModifiers.cs` (create — pure-C# computation of per-squad and lane-aggregate stats from `List<SquadSetup>`, applying `HeroDef.Passive` + `Affinity` x1.5 + troop-class shares + counter multiplier)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (apply `MarchModifiers` to starting armor/damage/counter-vs-zombie-class/splash & visual composition)
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (apply per-squad `MarchModifiers` to `Dps`, `SoldierHp`, `Armor`, and crit/lethality bonus)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (`FormationScreen`: display hero passive & `"AFFINITY x1.5"` indicator when hero matches slot troop class)
- `unity/Assets/Game/Tests/Editor/MarchModifiersTests.cs` (create — unit tests for passive, affinity x1.5, and counter weighting)

**Out of scope**:
- Do NOT add new hero characters or new troop types beyond the existing 6 heroes and 3 troop types.
- Do NOT rewrite `LaneScreen` into 3 separately draggable squads (keep Lane's signature unified mob-control feel while making the march composition mechanically impactful!).

## Git workflow

- Branch: `advisor/017-direction-formation-tactics-and-passives`
- Commits: one for pure `MarchModifiers` + tests, one for `LaneScreen`/`ArenaScreen` integration, one for `FormationScreen` passive/affinity UI.

## Steps

### Step 1: Design & implement pure-C# `MarchModifiers` in `Ashfall.Sim`

Create `unity/Assets/Game/Scripts/Sim/MarchModifiers.cs` (zero `UnityEngine` imports):
1. Per-squad helper `SquadBonus ForSquad(SquadSetup s)`:
   - Reads `HeroDef` if `s.HeroId != null`; computes `float mult = (h.Affinity == null || h.Affinity == u.Class) ? 1.5f : 1f;` (or `1.5f` only when `h.Affinity == u.Class`, matching `Defs.cs:48` `"bonus passive x1.5 when leading this class"` — `ilse` with `Affinity == null` applies `1.0f` to any class cleanly!).
   - Scales `AtkMult`, `DefBonus`, `HpMult`, `CritBonus` (from `PassiveType.Leth`, e.g. `+30% Leth` → `+15%` bonus damage / crit chance) + hero-level scaling.
2. Lane-aggregate helper `LaneMarchStats ForLane(List<SquadSetup> march)`:
   - Computes troop-class shares (`MeleeShare`, `RangedShare`, `HeavyShare`) from `march` counts.
   - `CounterMultAgainst(UnitClass enemyClass)`: weighted counter multiplier `1f + 0.25f * shareOfClassThatBeats(enemyClass)` (so bringing all Rigs deals `+25%` vs Shamblers, bringing Marksmen deals `+25%` vs Brutes/Alpha, bringing Brawlers deals `+25%` vs Spitters!).
   - Composition bonuses: Brawler share adds base damage reduction (`_armor`), Marksman share boosts range/fire-rate slightly, Rig share adds armor + small explosive splash chance.
   - Aggregate hero passive bonuses averaged/summed across assigned heroes (capped reasonably so stacked heroes feel rewarding without breaking curves).

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` compiles cleanly.

### Step 2: Unit test `MarchModifiers` in `MarchModifiersTests.cs`

Write NUnit tests covering:
- Affinity match (`vex` on `brawler`) yields `1.5×` passive value vs mismatch (`vex` on `marksman`).
- `ilse` (`Affinity == null`) gives exact `1.0×` passive on all 3 troop types.
- `LaneMarchStats.CounterMultAgainst` returns `1.25f` for 100% counter composition, `1.0f` for 0% counter composition, and proportional intermediate values for mixed marches.
- Empty march returns safe neutral defaults (`1f` multipliers, `0f` armor).

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → exits 0 with all new tests passing.

### Step 3: Wire `MarchModifiers` into `LaneScreen.cs`, `ArenaScreen.cs`, and `FormationScreen`

1. In `LaneScreen.cs`:
   - Compute `_marchStats = MarchModifiers.ForLane(_march)` in `Init()`.
   - Apply `_marchStats.DamageMult` into `_baseDmg`, `_marchStats.StartArmor` into `_armor`, `_marchStats.RangeMult` into `_range`, and `_marchStats.HpMult` into starting `_soldiers` / incoming damage mitigation.
   - In `Damage(Zombie z, ...)`: multiply incoming damage by `_marchStats.CounterMultAgainst(Db.Units[z.Kind].Class)` (show a bright yellow/orange tint on floating numbers or subtle feedback when counter bonus applies).
   - Also render visual troop sprites proportionally to actual `MeleeShare`/`RangedShare`/`HeavyShare` instead of hardcoded `i % 3 == 0`!
2. In `ArenaScreen.cs`:
   - In `BuildSquads()`, compute `var bonus = MarchModifiers.ForSquad(m)` and apply `bonus.AtkMult`, `bonus.HpMult`, `bonus.DefBonus` (clamped `Armor <= 0.70f`), and `bonus.LethBonus` to each `ASquad`.
3. In `Screens.cs` (`FormationScreen`):
   - Display each assigned hero's passive summary and highlight `"AFFINITY +50%"` in `UI.Good` when `h.Affinity == u.Class`.
   - Also update `LaneScreen`'s enemy spawn mix in `SpawnWave` to weight against `_level.Enemy` composition so `FormationScreen`'s `HOSTILE INTEL` accurately predicts what you'll fight on the road!

**Verify**: Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` exit 0.

## Test plan

- Automated NUnit tests in `MarchModifiersTests.cs` pass under `dotnet test` and Unity EditMode.
- Manual PlayMode test: compare all-Marksman vs all-Brawler march against Zone 1 (Shamblers) and Brute-heavy zones; verify matching hero affinity shows `"AFFINITY +50%"` on `FormationScreen` and visibly changes squad damage/survivability.

## Done criteria

- [ ] `MarchModifiers.cs` in `Ashfall.Sim` computes troop-class shares, counter multipliers, and hero passives/affinities with zero `UnityEngine` refs
- [ ] `LaneScreen` and `ArenaScreen` both consume `MarchModifiers`
- [ ] `LaneScreen` wave composition respects `_level.Enemy` intel shown on `FormationScreen`
- [ ] `FormationScreen` displays hero passive and affinity match indicator
- [ ] `dotnet test`, Unity EditMode tests, and Android APK build all exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Stacking all 3 passives makes early zones trivially easy or late bosses unkillable without adjusting base HP multipliers (note any tuning deltas for Plan 018's live balance harness).

## Maintenance notes

- Any change to `HeroDef.Passive` or `Counter.Bonus` in `Defs.cs` now flows automatically into `FormationScreen`, `LaneScreen`, and `ArenaScreen` via `MarchModifiers`.
