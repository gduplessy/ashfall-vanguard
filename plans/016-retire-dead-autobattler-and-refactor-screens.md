# Plan 016: Retire dead auto-battler code, sync docs & `AGENTS.md`, and extract shared combat widgets

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm Plans `002`, `009`, `010`, `013`, and
> `014` are `DONE` in `plans/README.md` before starting this refactor.

## Status

- **Priority**: P2
- **Effort**: L
- **Risk**: MED
- **Depends on**: `plans/002-fast-tests-and-savedata-coverage.md`, `plans/009-hud-and-transition-bugfixes.md`, `plans/010-eliminate-per-frame-gc-allocations.md`, `plans/013-lane-2d-vertical-movement.md`, `plans/014-mobile-multitouch-and-responsive-layout.md`
- **Category**: tech-debt
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Three sources of structural drag slow down every feature change:
1. ~1,216 LOC (~24% of C# code) of the replaced turn-based auto-battler (`BattleScreen.cs` 628 LOC, `SquadView.cs` 293 LOC, `BattleSim` engine ~295 LOC) remain compiled into Android builds with zero runtime callers (`GameBoot.ShowBattle` dispatches solely to `LaneScreen` and `ArenaScreen`).
2. `docs/DESIGN.md` and `README.md` still document the retired auto-battler, and there is no root `AGENTS.md` or `.editorconfig` capturing live architecture and hardware constraints (Tensor G5/PowerVR magenta Light2D workaround, HDR color grading workaround, wireless ADB SDK path).
3. `LaneScreen` (1,285 LOC) and `ArenaScreen` (1,134 LOC) duplicate hero ult cards, banners, `IsOverUi`, telegraph rings, and `Follow`/`FadeOut` helpers (with `ArenaScreen` silently importing helpers declared at the bottom of `LaneScreen.cs`), while hero unlock milestones (`L5 -> ilse`, `L10 -> sable`, `L15 -> ox`) are hardcoded in 3 files and `"border"` lookups use stringly-typed `transform.Find("border")`.

## Current state

- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:123-128`: routes exclusively to `ArenaScreen` (bosses) and `LaneScreen` (non-bosses).
- `unity/Assets/Game/Scripts/Runtime/BattleScreen.cs` (628 LOC) & `SquadView.cs` (293 LOC): zero external callers anywhere in `Scripts/`.
- `unity/Assets/Game/Scripts/Sim/BattleSim.cs`: only DTOs (`SquadSetup`, `SquadResult`, `BattleResult`) are used by live screens; `BattleSim`, `Squad`, `Buff`, `EventType`, `BattleEvent` are referenced only by dead `BattleScreen`, `SimTests`, and `tools/balance`.
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:115`, `Screens.cs:194`, `tools/balance/Program.cs:23`: hero unlocks hardcoded in 3 places.
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs:54-63`: `UI.Panel` creates `"border"` child without returning it, forcing 7 `transform.Find("border").GetComponent<Image>()` calls across `Screens.cs`, `LaneScreen.cs`, and `ArenaScreen.cs`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:1253-1284`: declares `Follow`, `FollowSquad`, `DeathFade`, `FadeOut` at file bottom (imported by `ArenaScreen.cs`).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, all tests pass |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/BattleModels.cs` (create — `SquadSetup`, `SquadResult`, `BattleResult` moved from `BattleSim.cs`)
- `unity/Assets/Game/Scripts/Sim/Campaign.cs` (add `LevelDef.UnlockHeroId`)
- `unity/Assets/Game/Scripts/Runtime/BattleScreen.cs`, `SquadView.cs` (delete + `.meta`)
- `unity/Assets/Game/Scripts/Runtime/CombatWidgets.cs` (create — `HeroUltBar`, `BattleBanner`, `UiInput.IsOverUi`, `TelegraphRing`)
- `unity/Assets/Game/Scripts/Runtime/WorldHelpers.cs` (create — `Follow`, `FadeOut`, and `DeathFade` if still used)
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs` (add `UI.Panel(..., out Image border)` overload)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`, `ArenaScreen.cs`, `Screens.cs`, `SaveData.cs` (adopt shared widgets, `UnlockHeroId`, `out border`; remove dead `_skip` field)
- `docs/DESIGN.md`, `README.md`, `AGENTS.md` (create), `.editorconfig` (create)

**Out of scope**:
- Keep `BattleSim.cs` temporarily ONLY until `plans/018-direction-combat-qol-and-balance-records.md` replaces `tools/balance/Program.cs` (OR delete `BattleSim.cs` now if Plan 018 is executed immediately after — mark `BattleSim.cs` `[Obsolete]` if kept temporarily so `tools/balance` still compiles!).
- Do NOT change gameplay balance or wire hero passives yet (handled in `plans/017-direction-formation-tactics-and-passives.md`).

## Git workflow

- Branch: `advisor/016-retire-dead-autobattler-and-refactor-screens`
- Commits:
  1. `refactor(runtime): remove dead BattleScreen/SquadView and split BattleModels`
  2. `refactor(combat): extract CombatWidgets, WorldHelpers, UnlockHeroId, and typed UI.Panel border`
  3. `docs: rewrite DESIGN.md and README.md, add AGENTS.md and .editorconfig`

## Steps

### Step 1: Delete unreachable `BattleScreen.cs` & `SquadView.cs` and extract `BattleModels.cs`

1. Verify zero live references: `Select-String -Path unity/Assets/Game/Scripts/**/*.cs -Pattern "BattleScreen|SquadView"` → only inside those two files.
2. Delete `BattleScreen.cs` (+ `.meta`) and `SquadView.cs` (+ `.meta`).
3. Move `SquadSetup`, `SquadResult`, and `BattleResult` from `BattleSim.cs` into `unity/Assets/Game/Scripts/Sim/BattleModels.cs` (same `Ashfall.Sim` namespace, zero API change). Leave `BattleSim` marked `[Obsolete("Retired v1 auto-battler; replaced by LaneScreen/ArenaScreen. Removed in Plan 018.")]` until Plan 018 migrates `tools/balance`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` AND Unity EditMode tests both exit 0.

### Step 2: Single source of truth for `LevelDef.UnlockHeroId` and typed `UI.Panel` border

1. In `unity/Assets/Game/Scripts/Sim/Campaign.cs`: add `public string UnlockHeroId;` to `LevelDef` and set it in `Campaign.Get(level)`:
   `UnlockHeroId = level == 5 ? "ilse" : level == 10 ? "sable" : level == 15 ? "ox" : null;`
2. Update `SaveData.cs` (or `ProgressionRules.cs`), `Screens.cs:194`, and `tools/balance/Program.cs:23` to read `level.UnlockHeroId` instead of duplicating the ternary. Add a test in `SimTests.cs` verifying L5/10/15 unlock IDs.
3. In `UIKit.cs`: add `public static Image Panel(Transform parent, Color c, out Image border)` returning the created `"border"` `Image`, and replace all `transform.Find("border").GetComponent<Image>()` calls across `Screens.cs`, `LaneScreen.cs`, and `ArenaScreen.cs`.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/*.cs -Pattern 'Find\("border"\)'` → zero matches.

### Step 3: Extract shared `CombatWidgets.cs` and `WorldHelpers.cs`

Follow the exact extraction style already used by `Airstrike.cs` and `Combo.cs`:
1. Move `Follow` and `FadeOut` (and `FollowSquad` or keep nested in `LaneScreen`) from the bottom of `LaneScreen.cs` into `unity/Assets/Game/Scripts/Runtime/WorldHelpers.cs`.
2. Create `unity/Assets/Game/Scripts/Runtime/CombatWidgets.cs` containing:
   - `UiInput.IsOverUi(Vector2 pos)` (unified `GetComponentInParent<Selectable>() != null`, replacing the two divergent copies in `LaneScreen` and `ArenaScreen`).
   - `BattleBanner` (owning `_banner` and the `_bannerGen` cancellation counter from Plan 009).
   - `HeroUltBar` (constructing the hero card row with `RectMask2D`, ticking energy/glow/ribbon, firing `Action<HeroDef>`).
3. Rewire `LaneScreen.cs` and `ArenaScreen.cs` to use `UiInput`, `BattleBanner`, `HeroUltBar`, and `WorldHelpers`, and delete unused `LaneScreen._skip` field (`LaneScreen.cs:89`).

**Verify**: Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` exit 0.

### Step 4: Sync `docs/DESIGN.md`, `README.md`, and add `AGENTS.md` + `.editorconfig`

1. Update `docs/DESIGN.md` to accurately document the real **Lane Push + Boss Arena** game loop (2D lane movement, 6 weapons, supply/weapon crates, math gates, Horde Alpha, 4 arena bosses, telegraphed AoEs, Airstrike, Combo, meta-progression) and move v1 auto-battler notes to a brief "History (v1)" note.
2. Update `README.md`: list prerequisites (Unity 6000.6.0f1, .NET 10 SDK, Python 3 with `art/requirements.txt`, Android SDK, Codex CLI), `BuildTool.Setup`, `dotnet test tools/sim-tests/sim-tests.csproj`, `.\tools\build-android.ps1 [-NoInstall] [-Release]`, and `art/key_bg.py` → `art/process.py`.
3. Create root `AGENTS.md` (concise architecture map, `Sim` purity rule, hardware workarounds: Tensor G5/PowerVR unlit sprites, LDR color grading, SDK `adb` path for wireless deploy, exact test/build commands).
4. Create root `.editorconfig` matching existing C# style (4 spaces, LF, UTF-8).

**Verify**: `Test-Path AGENTS.md; Test-Path .editorconfig` → both `True`; `dotnet test tools/sim-tests/sim-tests.csproj` → exit 0.

## Test plan

- `dotnet test tools/sim-tests/sim-tests.csproj` passes including new `LevelDef.UnlockHeroId` test.
- Unity EditMode test suite and Android APK build pass.
- Manual smoke test across Menu → Map → Formation → Lane (Zone 1) → Report → Arena (Zone 5) → Report verifying banners, hero ult cards, and UI hit-testing behave identically.

## Done criteria

- [ ] `BattleScreen.cs` and `SquadView.cs` deleted; `BattleModels.cs` extracted
- [ ] `LevelDef.UnlockHeroId` is the single source of truth; zero `Find("border")` lookups remain
- [ ] `CombatWidgets.cs` (`HeroUltBar`, `BattleBanner`, `UiInput`) and `WorldHelpers.cs` extracted and used by both `LaneScreen` and `ArenaScreen`
- [ ] `docs/DESIGN.md`, `README.md`, `AGENTS.md`, and `.editorconfig` created/updated
- [ ] `dotnet test`, Unity EditMode tests, and Android APK build all exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any scene or asset references `BattleScreen` or `SquadView` by script GUID (check `unity/Assets/Game/Scenes/Main.unity` before deleting).
- Refactoring `HeroUltBar` changes tap hitboxes or sub-canvas hierarchy established in Plan 012.

## Maintenance notes

- With `CombatWidgets.cs` in place, Plans 017 and 018 can add Pause/Mute/Auto-Ult controls and passive badges once in shared code instead of duplicating across screens.
