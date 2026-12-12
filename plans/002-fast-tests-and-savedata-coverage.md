# Plan 002: Add fast CLI `dotnet test` runner and test live `SaveData` & `Campaign` logic

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Tests/Editor/SimTests.cs`,
> `unity/Assets/Game/Scripts/Runtime/SaveData.cs`, and
> `tools/balance/Program.cs` (or run `git diff --stat <001-SHA>..HEAD -- unity/Assets/Game/Tests unity/Assets/Game/Scripts/Runtime/SaveData.cs tools/balance`).

## Status

- **Priority**: P1
- **Effort**: M
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: tests
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Currently, 7 of 9 tests in `SimTests.cs` test `BattleSim` (which is never executed at runtime), two of those tests have vacuous or unused assertions (`TimeoutGoesToDefender` wraps its assertion in an `if`, and `TriageRevivesWounded` never uses `before`), and live progression/persistence logic (`SaveData.Apply`, `Available`, `BuildMarch`, `Campaign` helpers, `Db.TierMult`) has zero automated tests. Furthermore, running tests requires launching headless Unity Editor (`Unity.exe -batchmode -runTests`), which takes seconds and blocks when the Unity GUI is open, even though `Ashfall.Sim` already has `"noEngineReferences": true` and compiles directly on `.NET` in `tools/balance/balance.csproj`.

## Current state

- `unity/Assets/Game/Tests/Editor/Ashfall.Tests.asmdef:1`:
  ```json
  { "name": "Ashfall.Tests", "references": ["Ashfall.Sim", "UnityEngine.TestRunner", "UnityEditor.TestRunner"], "includePlatforms": ["Editor"], "precompiledReferences": ["nunit.framework.dll"], "overrideReferences": true, "defineConstraints": ["UNITY_INCLUDE_TESTS"], "autoReferenced": false }
  ```
- `unity/Assets/Game/Tests/Editor/SimTests.cs:73-100`:
  ```csharp
  [Test]
  public void TriageRevivesWounded()
  {
      var sim = new BattleSim(new[] { S("brawler", 1000, Row.Front, "ilse") }, new[] { S("shambler", 2000, Row.Front) }, 9);
      while (!sim.Squads[0].UltReady && !sim.Finished) sim.Step();
      float before = sim.Squads[0].Alive;
      sim.QueueUltimate(0);
      var ev = sim.Step();
      var ult = ev.First(e => e.Type == EventType.Ultimate);
      Assert.Greater(ult.Amount, 0f);
  }
  ...
  [Test]
  public void TimeoutGoesToDefender()
  {
      var sim = new BattleSim(new[] { S("rig", 1, Row.Front) }, new[] { S("brute", 1, Row.Front) }, 2);
      sim.RunToEnd();
      Assert.LessOrEqual(sim.Round, BattleSim.MaxRounds);
      if (sim.Squads[0].IsAlive && sim.Squads[1].IsAlive) Assert.AreEqual(Side.Enemy, sim.Winner);
  }
  ```
- `tools/balance/balance.csproj:1-4`:
  ```xml
  <Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><Nullable>disable</Nullable><LangVersion>9</LangVersion></PropertyGroup>
    <ItemGroup><Compile Include="../../unity/Assets/Game/Scripts/Sim/*.cs" /></ItemGroup>
  </Project>
  ```
- `tools/balance/Program.cs:26`:
  ```csharp
  if(!won){Console.WriteLine("STUCK"); break;}
  ```
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:15-153` couples pure progression/slot math (`Apply`, `Available`, `BuildMarch`, `Power`, `ResetSlots`) directly to `UnityEngine.PlayerPrefs` and `UnityEngine.JsonUtility`.
- Repo convention: pure C# domain code lives in `unity/Assets/Game/Scripts/Sim/` under namespace `Ashfall.Sim` with **zero** `UnityEngine` imports (C# 9, `Nullable` disabled to stay Unity-compatible).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, all NUnit tests pass in < 3 s |
| Balance sweep | `dotnet run --project tools/balance` | Exit 0, clears L1–L20 without `STUCK` |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` in `logs/tests.xml` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/ProgressionState.cs` (create — pure-C# serializable state + slot/march/reward/power logic extracted from `SaveData.cs`, zero `UnityEngine` references)
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs` (delegate pure logic to `ProgressionState` or inherit/wrap it while preserving the exact `JsonUtility` field layout and public API)
- `unity/Assets/Game/Tests/Editor/SimTests.cs` (tighten vacuous assertions + add `Campaign`/`Db` tests)
- `unity/Assets/Game/Tests/Editor/ProgressionTests.cs` (create — NUnit tests for `ProgressionState` / `Campaign` / `Db`)
- `tools/sim-tests/sim-tests.csproj` (create — standalone .NET NUnit runner compiling `Sim/*.cs` and `Tests/Editor/*.cs`)
- `tools/balance/Program.cs` (return exit code `1` on `STUCK`)

**Out of scope**:
- Do NOT delete `BattleSim.cs` here (handled in `plans/016-retire-dead-autobattler-and-refactor-screens.md`).
- Do NOT change `SaveData` JSON field names (`cleared`, `tier`, `brawler`, `marksman`, `rig`, `heroes`, `slots`, `autoUlts`, `devUnlock`, `speed`) — existing device saves must deserialize identically.
- Do NOT add `SaveData.Load()` corruption hardening yet (handled in `plans/006-harden-savedata-and-reset-confirm.md`).

## Git workflow

- Branch: `advisor/002-fast-tests-and-savedata-coverage`
- Commits: one commit for `tools/sim-tests` + `SimTests` fixes, one commit for pure progression extraction + `ProgressionTests`, one commit for `tools/balance` exit code.

## Steps

### Step 1: Create standalone `tools/sim-tests/sim-tests.csproj`

Create `tools/sim-tests/sim-tests.csproj` targeting `net10.0` (matching `tools/balance/balance.csproj`) with `LangVersion` `9`, `Nullable` `disable`, and PackageReferences `Microsoft.NET.Test.Sdk` (`17.12.0`), `NUnit` (`3.14.0` — NUnit 3 matches Unity Test Framework's `Assert.Greater`/`Assert.LessOrEqual` API!), and `NUnit3TestAdapter` (`4.6.0`). Compile `../../unity/Assets/Game/Scripts/Sim/*.cs` and `../../unity/Assets/Game/Tests/Editor/*.cs`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → exits 0, runs 9 existing tests and passes.

### Step 2: Tighten vacuous assertions in `SimTests.cs` and add `Campaign`/`Db` tests

In `unity/Assets/Game/Tests/Editor/SimTests.cs`:
1. In `TriageRevivesWounded`: assert `Assert.Greater(sim.Squads[0].Wounded, 0f);` before the ult and `Assert.Less(sim.Squads[0].Wounded, woundedBefore);` (or verify `ult.Amount` matches revived share) instead of leaving `float before` unused.
2. In `TimeoutGoesToDefender`: construct a battle guaranteed to reach `BattleSim.MaxRounds` (e.g., high-DEF / low-ATK counts or `rig` 1000 vs `brute` 1000 — verify `Assert.AreEqual(BattleSim.MaxRounds, sim.Round); Assert.IsTrue(sim.Squads[0].IsAlive && sim.Squads[1].IsAlive); Assert.AreEqual(Side.Enemy, sim.Winner);` unconditionally without `if`).
3. Add tests for live `Campaign` & `Db` helpers:
   - `Campaign.Get(1)` .. `Campaign.Get(20)` succeed; `Campaign.Get(0)` and `Campaign.Get(21)` throw `ArgumentOutOfRangeException`.
   - `Campaign.HeroLevelForXp(0) == 1`, `HeroLevelForXp(Campaign.XpForLevel(5)) == 5`, cap at 30.
   - `Campaign.SquadCapacity(0) == 600` and increases monotonically with `levelsCleared`.
   - `Db.TierMult` clamps below 1 and above `Db.MaxTier` (`5`).

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → exits 0 with all new tests passing.

### Step 3: Extract pure-C# progression rules into `Ashfall.Sim`

Create `unity/Assets/Game/Scripts/Sim/ProgressionRules.cs` (pure C#, no `UnityEngine`) containing pure static helpers or a pure state helper used by `SaveData.cs` without breaking Unity `JsonUtility` serialization:
- Move `[Serializable] HeroSave` and `[Serializable] SlotSave` or keep exact field names on `SaveData` and put pure logic methods (`NormalizeSlots`, `Available`, `BuildMarch`, `ApplyBattleResult`, `Power`) into `Ashfall.Sim.ProgressionLogic` taking plain C# fields/lists.
- Update `SaveData.cs` so `Available`, `BuildMarch`, `Apply`, and `Power` delegate to `ProgressionLogic` with identical behavior, while `SaveData.Load()` / `Save()` keep calling `PlayerPrefs` and `JsonUtility`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → compiles cleanly with zero `UnityEngine` references in `Sim/`.

### Step 4: Add characterization tests in `ProgressionTests.cs`

Create `unity/Assets/Game/Tests/Editor/ProgressionTests.cs` covering:
- `Available` subtracts troops committed to other slots and never returns negative.
- `BuildMarch` skips 0-count slots, preserves `Row.Front`/`Front`/`Back`, and attaches correct `HeroLevel`.
- `ApplyBattleResult` on first-clear victory: advances `cleared`, grants full `RewardTroops`, promotes `tier`, unlocks `ilse`/`sable`/`ox` at L5/L10/L15 with XP equal to max existing hero XP, and adds `RewardHeroXp` to participating heroes.
- `ApplyBattleResult` on repeat victory (and dev-unlocked skip where `level != cleared + 1`): does NOT advance `cleared`, grants `RewardTroops / 3` and `RewardHeroXp / 2`.
- `ApplyBattleResult` on defeat: deducts `Dead`, grants `RewardTroops / 4` pity troops, clamps slot counts to `Available`/`Capacity`.
- `Power` increases with tier, count, hero presence, and hero level.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → exits 0, all `SimTests` + `ProgressionTests` pass.

### Step 5: Make `tools/balance/Program.cs` exit non-zero on `STUCK`

In `tools/balance/Program.cs:26`, replace `if(!won){Console.WriteLine("STUCK"); break;}` with `if(!won){Console.WriteLine("STUCK"); return 1;}` and add `return 0;` at the end of top-level statements.

**Verify**: `dotnet run --project tools/balance` → exits 0 (and verify Unity EditMode tests still pass via the Unity command in "Commands you will need").

## Test plan

- Model `ProgressionTests.cs` directly after `unity/Assets/Game/Tests/Editor/SimTests.cs` (NUnit 3 `[Test]` methods, `Ashfall.Sim` namespace).
- Run both `dotnet test tools/sim-tests/sim-tests.csproj` AND Unity EditMode tests to confirm Unity compiles `Ashfall.Runtime` + `Ashfall.Tests` with zero errors.

## Done criteria

- [ ] `dotnet test tools/sim-tests/sim-tests.csproj` exits 0 with ≥ 18 passing tests (9 existing tightened + ≥ 9 new `Campaign`/`Db`/`Progression` tests)
- [ ] Unity EditMode test run exits 0 with `result="Passed"` in `logs/tests.xml`
- [ ] `dotnet run --project tools/balance` exits 0
- [ ] Zero `UnityEngine` references inside `unity/Assets/Game/Scripts/Sim/`
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `dotnet --version` is not installed or NuGet restore fails (no network access in executor sandbox — escalate for unsandboxed restore or offline package cache).
- Unity reports missing `.meta` files or compile errors in `Ashfall.Runtime` after moving helpers to `Ashfall.Sim`.
- Any existing `SaveData` JSON field name would have to change.

## Maintenance notes

- Unity creates `.meta` files for any new `.cs` file in `Assets/` the next time Unity opens/runs batchmode — always run Unity EditMode tests once so `.meta` files are generated and committed.
- Every future bugfix in `SaveData`, `Campaign`, or `Sim` should add a regression test to `ProgressionTests.cs` and verify with `dotnet test tools/sim-tests/sim-tests.csproj` in < 2 seconds.
