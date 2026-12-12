# Plan 022: Double the World — 40 Campaign Zones (4 New Sectors, 4 New Bosses, 2 New Heroes) + Endless Horde Mode

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/002-fast-tests-and-savedata-coverage.md`,
> `plans/016-retire-dead-autobattler-and-refactor-screens.md`, and
> `plans/021-more-monsters-and-hazards.md` are `DONE` in `plans/README.md`.

## Status

- **Priority**: P1 (Core Fun)
- **Effort**: L
- **Risk**: MED
- **Depends on**: `plans/002-fast-tests-and-savedata-coverage.md`, `plans/016-retire-dead-autobattler-and-refactor-screens.md`, `plans/021-more-monsters-and-hazards.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Right now the campaign caps out at 20 zones, 4 bosses, and 6 heroes, with nothing to do once Zone 20 is cleared. Doubling the map to **40 zones across 8 distinct Sectors** with **4 brand-new Boss fights**, **2 new unlockable Heroes** (with brand-new ultimates), and an **Endless Horde Mode** gives players tons of fresh environments, boss mechanics, team combos, and infinite replayability.

## Current state

- `unity/Assets/Game/Scripts/Sim/Campaign.cs:22-71`: `LevelCount = 20`, 4 `Bosses` (`boss_matriarch`, `boss_ironhide`, `boss_choir`, `boss_leviathan`), 20 `Names`.
- `unity/Assets/Game/Scripts/Sim/Defs.cs:80-109`: 4 boss `UnitDef`s, 6 playable `HeroDef`s (`vex`, `juno`, `brick`, `ilse`, `sable`, `ox`), `MaxTier = 5`.
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:85`: `string[] sectors = { "The Outskirts", "Iron Corridor", "The Burn", "The Maw" };` (4 sectors).
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:674-680`: switches on 4 `_bossId`s (`Brood`, `Charge`, `Scream`, `Quake`).
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:1001-1058` & `ArenaScreen.cs:927-988`: switches on 6 player `UltType`s.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, all 40 zones & 8 bosses/heroes verified |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/Defs.cs` (add 4 new Bosses, 2 new Heroes + 2 new `UltType`s: `EmpStorm` & `TurretDrop`, raise `MaxTier` to `7`)
- `unity/Assets/Game/Scripts/Sim/Campaign.cs` (expand `LevelCount` to `40`, 40 zone names, 8 boss zones at L5..L40, hero unlocks at L5/10/15/25/35, smooth late-game scaling so L21–40 don't explode exponentially)
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (implement 4 brand-new boss signature attacks + 2 new hero ults)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (implement 2 new hero ults + **Endless Mode** loop with infinite escalating waves, rotating weapon/gate/crate drops, and a mini-boss every 60 seconds!)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (`MapScreen`: render all 8 sectors + add prominent `"ENDLESS HORDE"` button on the top bar/header showing personal best wave & kills)
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs` & `ProgressionRules.cs` (persist `bestEndlessSeconds`, `bestEndlessKills`, `bestEndlessBosses`)
- `unity/Assets/Game/Scripts/Runtime/Art.cs` (stage map fallback so `lane_21..39` / `arena_25..40` seamlessly fall back to tinted existing maps until Plan 019 generates their bespoke art!)
- `unity/Assets/Game/Tests/Editor/SimTests.cs` & `ProgressionTests.cs` (test all 40 zones, 8 bosses, 8 heroes, hero unlock milestones, Endless record saving)

**Out of scope**:
- Bespoke Codex art for `lane_21..39`, `arena_25..40`, `boss_frostjaw`..`boss_sovereign`, and `hero_volt`/`hero_kestrel` is generated in `plans/019-codex-graphics-refresh.md`; fallback visuals make all 40 zones & new bosses/heroes playable immediately.

## Git workflow

- Branch: `advisor/022-more-maps-biomes-and-endless-mode`
- Commits:
  1. `feat(sim): expand campaign to 40 zones, 8 bosses, 8 heroes, and Tier 7`
  2. `feat(combat): implement 4 new boss abilities and 2 new hero ultimates`
  3. `feat(endless): add Endless Horde Mode and 8-sector MapScreen`

## Steps

### Step 1: Expand `Defs.cs` & `Campaign.cs` to 40 zones, 8 bosses, 8 heroes, and Tier 7

1. In `Defs.cs`:
   - Raise `MaxTier = 7` (promoting every ~6 zones across 40 zones).
   - Add 4 new bosses:
     - `boss_frostjaw` (**Frostjaw**, Melee, L25 — Sector 5: Frozen Harbor)
     - `boss_wyrm` (**Tunnel Wyrm**, Heavy, L30 — Sector 6: Sunken Subway)
     - `boss_helios` (**Helios Hulk**, Ranged, L35 — Sector 7: Dead Solar)
     - `boss_sovereign` (**Apex Sovereign**, Heavy, L40 — Sector 8: Ground Zero)
   - Add 2 new `UltType`s (`EmpStorm`, `TurretDrop`) and 2 new playable heroes:
     - `volt` (**Volt** — Ranged affinity, `+20% Atk`, Ult `"EMP Storm"`: stuns all enemies/boss for 2.5 s + chain-shocks the whole screen!)
     - `kestrel` (**Kestrel** — Heavy affinity, `+20% Hp`, Ult `"Auto-Turret"`: drops an armed twin-gun sentry turret on the field for 10 seconds that fires nonstop!)
2. In `Campaign.cs`:
   - Expand `LevelCount = 40` with 20 evocative new zone names across Sectors 5–8 (Frozen Harbor, Sunken Subway, Dead Solar, Ground Zero).
   - Assign `UnlockHeroId` at L5 (`ilse`), L10 (`sable`), L15 (`ox`), L25 (`volt`), L35 (`kestrel`).
   - Add gentle late-game scaling dampening above L20 (`Math.Pow(1.13, Math.Min(L - 1, 19)) * Math.Pow(1.09, Math.Max(0, L - 20))`) so L21–40 stay thrilling without integer overflow or runaway HP!

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` passes with tests validating `Campaign.Get(1..40)` and all 8 boss zones (`5, 10, 15, 20, 25, 30, 35, 40`).

### Step 2: Implement 4 new Boss abilities & 2 new Hero Ultimates

1. In `ArenaScreen.cs`:
   - `boss_frostjaw` → `FrostBarrage()`: fires 4 staggered radial frost-ring telegraphs that slow/damage squads caught inside.
   - `boss_wyrm` → `Burrow()`: sinks into the ground (untargetable 1.2 s), shows a pulsing eruption telegraph under a live squad, erupts with massive AoE + rocks, then stays stunned 1.5 s.
   - `boss_helios` → `SolarSweep()`: telegraphs an arc beam across the arena and sweeps a glowing orange laser across 120°—players drag squads behind or around the sweep!
   - `boss_sovereign` → `SovereignPhase()`: cycles between `Brood`, `SolarSweep`, and `Quake` (faster below 50% HP!).
2. In both `LaneScreen.cs` and `ArenaScreen.cs`:
   - `UltType.EmpStorm`: flashes cyan lightning arcs across all live enemies (`Fx.I.LightningArc`), deals AoE shock damage, and freezes enemy movement/boss attack timer for 2.5 s.
   - `UltType.TurretDrop`: spawns a visible sentry turret sprite on the battlefield for 10 seconds that auto-fires rapid tracer volleys at the nearest zombie/boss every 0.18 s!
3. In `Art.cs`: add deterministic fallback inside `StageMap` so missing `lane_21..39` / `arena_25..40` reuse an existing stage map with a biome color tint (cool ice-blue for Frozen Harbor, dim cyan-slate for Subway, burnt amber for Dead Solar, crimson-ash for Ground Zero) until Plan 019 generates unique art!

**Verify**: Unity EditMode tests exit 0.

### Step 3: Add Endless Horde Mode + 8-sector `MapScreen`

1. In `Screens.cs` (`MapScreen`):
   - Expand `sectors[]` to all 8 sector names (`The Outskirts`, `Iron Corridor`, `The Burn`, `The Maw`, `Frozen Harbor`, `Sunken Subway`, `Dead Solar`, `Ground Zero`).
   - Add an `"ENDLESS"` button on the `MapScreen` top bar launching `GameBoot.I.ShowEndless()` (opens `FormationScreen` in endless mode → launches `LaneScreen.InitEndless()`).
2. In `LaneScreen.cs`:
   - Support `bool _endless` mode: instead of stopping at `_length`, loop the procedural wave/crate/gate generator indefinitely with smoothly escalating `HpMult`, swapping biome tint every 60 s and spawning a **Mini-Boss Alpha** every 60 s (with guaranteed weapon/buff shower when slain!).
   - On overrun, record `bestEndlessSeconds`, `bestEndlessKills`, and `bestEndlessBosses` in `SaveData`, award troops/hero XP scaled to survival time, and show a celebratory Endless summary on `ReportScreen`.

**Verify**: `dotnet test`, Unity EditMode tests, and `& .\tools\build-android.ps1 -NoInstall` all exit 0.

## Test plan

- Automated NUnit tests for `Campaign.Get(1..40)`, all 8 boss levels, 5 hero unlock levels, Tier 7 scaling, and `SaveData` Endless record persistence.
- Manual PlayMode / Android test:
  - Scroll `MapScreen` across all 8 sectors; enter Endless Mode and survive past the first 60 s Alpha mini-boss.
  - Test `Volt` (`EMP Storm`) and `Kestrel` (`Auto-Turret`) ults in both Lane and Arena.
  - Test at least one new boss (L25 Frostjaw or L30 Tunnel Wyrm) in Arena.

## Done criteria

- [ ] 40 campaign zones across 8 sectors, 8 bosses, 8 playable heroes, and Tier 7 implemented in `Ashfall.Sim`
- [ ] All 4 new boss abilities (`FrostBarrage`, `Burrow`, `SolarSweep`, `SovereignPhase`) and 2 new hero ults (`EmpStorm`, `TurretDrop`) playable with fallback art
- [ ] Endless Horde Mode playable from `MapScreen` with escalating waves, 60 s Alpha bosses, and persisted personal bests
- [ ] `dotnet test`, Unity EditMode tests, and Android APK build all exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `MapScreen` scroll content height (`40 * 300 + 500 = 12500 px`) causes UI mesh vertex limits (`65,535` vertices per Canvas) with the Catmull-Rom road pieces—reduce road segments per node from 10 to 6 or split `MapScreen` content cleanly!
- Late-game `Campaign` numbers overflow `int` (keep counts safely capped below `10_000_000`).

## Maintenance notes

- `plans/019-codex-graphics-refresh.md` lists the Codex prompts for the 4 new bosses, 2 new heroes, and new biome maps (`lane_21..39`, `arena_25..40`); until generated, biome-tinted fallbacks ensure zero broken textures.
