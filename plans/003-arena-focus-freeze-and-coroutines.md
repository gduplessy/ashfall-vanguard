# Plan 003: Fix `ArenaScreen` permanent freeze on destroyed `q.Focus` and post-death coroutine crashes

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (or run
> `git diff --stat <001-SHA>..HEAD -- unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`).

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: bug
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

In Boss Arena zones (Zones 5, 10, 15, 20), dragging a squad onto a supply crate and destroying it causes a 100% reproducible permanent game freeze: `OpenCrate` destroys the crate GameObject without clearing `q.Focus`, and on the very next frame `UpdateSquadVisuals` runs before `MoveSquad` and dereferences the destroyed `Transform` in `TargetPos`, throwing `MissingReferenceException` every frame forever and halting `Update()`. In addition, several coroutines (`Brood`, `AirstrikeRoutine`, `OpenCrate(..., null)`, `Delayed`, `Charge`, `Quake`, `DropCrate`, `Ult`) resume after `_over == true` or entity death and either crash with `MissingReferenceException` / `InvalidOperationException` or deal unfair post-victory casualties during the 2.2 s victory banner.

## Current state

File: `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`

1. `Update()` (`ArenaScreen.cs:213-225`) calls `UpdateSquadVisuals(dt)` before `MoveSquad` clears dead `q.Focus`, and keeps calling it when `_over == true`:
   ```csharp
   void Update()
   {
       float dt = Time.deltaTime;
       UpdateSquadVisuals(dt);
       UpdateEnemyVisuals(dt);
       UpdateHud(dt);
       if (_over) return;
   ```
2. `UpdateSquadVisuals` (`ArenaScreen.cs:424-426`) passes unvalidated `q.Focus` to `TargetPos` (`ArenaScreen.cs:313`):
   ```csharp
   static Vector2 TargetPos(object t) => t is AEnemy e ? e.Center : (Vector2)((ACrate)t).T.position + Vector2.up * 0.4f;
   static bool TargetAlive(object t) => t is AEnemy e ? e.Hp > 0 && e.T != null : t is ACrate c && c.T != null && c.Hp > 0;
   ...
   object face = q.Focus ?? (object)PickTargetSafe(q);
   Vector2 faceAt = face != null ? TargetPos(face) : q.Center + Vector2.up;
   ```
3. `OpenCrate` (`ArenaScreen.cs:894-910`) calls `Destroy(c.T.gameObject)` without clearing `q.Focus`, and calls `.First()` on `_squads.Where(q => !q.Dead)` when `by == null` (from `AirstrikeRoutine` at line 581):
   ```csharp
   case "weapon":
       var tq = by ?? _squads.Where(q => !q.Dead).OrderByDescending(q => q.Dps).First();
   ...
   case "reinforce":
       var rq = by ?? _squads.Where(q => !q.Dead).OrderBy(q => q.Hp / q.MaxHp).First();
   ...
   Destroy(c.T.gameObject);
   ```
4. `Delayed` (`ArenaScreen.cs:418`) allows enemy acid attacks (`533`, `739`) to run during the 2.2 s victory banner before `End()` computes permanent losses (`1004-1017`):
   ```csharp
   IEnumerator Delayed(float t, System.Action a) { yield return new WaitForSeconds(t); if (!_over || _boss.Hp <= 0) a(); }
   ```
5. Coroutines missing `_over` / `T != null` / `Hp > 0` checks after `yield`:
   - `AirstrikeRoutine` (`574-596`): yields `0.04s` per add without checking `_over || e.T == null || e.Hp <= 0`; line 581 opens crates even if `_over`; line 592 checks `_boss.Hp > 0` without `!_over && _boss.T != null`.
   - `Brood` (`725-741`): yields 0.9 s `Banner` then reads `_boss.Pos` / `_boss.Center` without checking `_over || _boss.Hp <= 0 || _boss.T == null` (if boss died during banner, `DeathFade` destroys `_boss.T` at 0.8 s).
   - `Charge` (`761-779`): after `while (t < 1.35f && !_over)` and `while (t < 0.45f && !_over)`, still shakes camera/plays boom and waits 1.8 s when `_over` is true.
   - `Quake` (`801-807`): loops spawning `QuakeHit` without breaking on `_over`.
   - `DropCrate` (`864-871`): yields 0.9 s fall without aborting/cleaning up `go` & `mark` if `_over` turns true mid-drop.
   - `Ult` (`934-973`): `Volley` checks `e.T == null` but not `e.Hp <= 0` or `_over`; `Ram` never checks `_over` or cleans up `rig` early on `_over`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity compile + EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, zero CS errors, `result="Passed"` |
| Android build check (optional final gate) | `& .\tools\build-android.ps1 -NoInstall` | Exit 0, APK generated |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`

**Out of scope**:
- Do NOT refactor `ArenaScreen` into separate classes (handled in `plans/016-retire-dead-autobattler-and-refactor-screens.md`).
- Do NOT rewrite LINQ or performance patterns (handled in `plans/010-eliminate-per-frame-gc-allocations.md`).
- Do NOT modify `LaneScreen.cs` or `SaveData.cs`.

## Git workflow

- Branch: `advisor/003-arena-focus-freeze-and-coroutines`
- Single focused commit: `fix(arena): guard stale focus targets and post-death coroutines`

## Steps

### Step 1: Guard `q.Focus` in `UpdateSquadVisuals`, `OpenCrate`, and `DamageEnemy`

In `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`:
1. Add a tiny helper `void ClearFocus(object target)` that iterates `_squads` and sets `if (q.Focus == target) q.Focus = null;`.
2. Call `ClearFocus(c);` inside `OpenCrate` before `Destroy(c.T.gameObject)`.
3. Call `ClearFocus(e);` inside `DamageEnemy` right after `if (e.Hp > 0) return;` (when the enemy dies).
4. In `UpdateSquadVisuals` (lines 425–426), validate `q.Focus` before passing to `TargetPos`:
   ```csharp
   if (q.Focus != null && !TargetAlive(q.Focus)) q.Focus = null;
   object face = q.Focus ?? (object)PickTargetSafe(q);
   Vector2 faceAt = (face != null && TargetAlive(face)) ? TargetPos(face) : q.Center + Vector2.up;
   ```
5. In `OpenCrate` (lines 894 and 898), replace `.First()` with `.FirstOrDefault()` and guard `if (tq != null)` / `if (rq != null)` before dereferencing.

**Verify**: Search `ArenaScreen.cs` for `\.First\(` — only line 84 (`_level.Enemy.First(...)` in `Init`, guaranteed by `SimTests.BossLevelsHaveBoss`) should remain.

### Step 2: Stop `Delayed` gameplay callbacks from firing when `_over == true`

In `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:418`:
- Change `Delayed(float t, System.Action a, bool allowAfterVictory = false)`:
  ```csharp
  IEnumerator Delayed(float t, System.Action a, bool allowAfterVictory = false)
  {
      yield return new WaitForSeconds(t);
      if (!_over || (allowAfterVictory && _boss != null && _boss.Hp <= 0)) a();
  }
  ```
- Pass `allowAfterVictory: true` ONLY on the visual-only shell explosion at line 394 (`Fx.I.Explosion` + `Sfx.I.Play("boom")`).
- Keep default `allowAfterVictory: false` on all gameplay damage callbacks (line 401 rig splash, line 533 spitter acid, line 739 brood acid) so no squad takes damage after victory or defeat.

**Verify**: Inspect all `StartCoroutine(Delayed(` call sites in `ArenaScreen.cs` (`394`, `401`, `533`, `739`) and confirm only line 394 allows post-victory execution.

### Step 3: Add `_over` and `T != null` / `Hp > 0` guards across Arena coroutines

In `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`:
1. `AirstrikeRoutine` (`572-598`):
   - After `yield return new WaitForSeconds(0.25f);`, if `_over` then `_striking = false; yield break;`.
   - Inside the add loop (`574-580`), check `if (_over) break;` and `if (e.T == null || e.Hp <= 0) continue;` before `Fx.I.Explosion(e.Center, ...)`.
   - Before crate loop (`581`), check `if (!_over)`.
   - Before line 592 stun block, check `if (!_over && _boss != null && _boss.T != null && _boss.Hp > 0)`.
2. `Brood` (`721-742`):
   - After `yield return Banner(...)` (line 725) and inside the spawn loop (`726-732`) after each yield: check `if (_over || _boss == null || _boss.Hp <= 0 || _boss.T == null) { _bossBusy = false; yield break; }`.
3. `Charge` (`761-779`):
   - After `Destroy(lane.gameObject);` (line 762), if `_over || _boss == null || _boss.Hp <= 0 || _boss.T == null`, set `_bossBusy = false; yield break;`.
   - Inside the charge loop (`765-774`), also condition on `_boss.Hp > 0 && _boss.T != null`.
   - After the loop (line 775), if `_over || _boss.Hp <= 0`, set `_bossBusy = false; yield break;`.
4. `Quake` (`795-808`):
   - Inside `foreach (var at in spots)`, check `if (_over || _boss == null || _boss.Hp <= 0) break;`.
5. `DropCrate` (`864-871`):
   - Exit early if `_over` during or after the 0.9 s fall loop, destroying `mark` and `go` cleanly.
6. `Ult` (`934-973`):
   - In `Volley`: check `if (_over) yield break;` and `if (e == null || e.T == null || e.Hp <= 0) continue;`.
   - In `Ram`: check `if (_boss == null || _boss.T == null) yield break;` before reading `_boss.Center`, break the `while` loop on `_over`, destroy `rig.gameObject` unconditionally before exiting, and skip final explosion/shake/boom if `_over`.

**Verify**: Run Unity EditMode test suite (`Unity.exe -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml`) → exits 0 with zero compile errors.

## Test plan

- Automated compile + EditMode verification via Unity batchmode.
- Manual PlayMode / Android smoke test on Zone 5 (Bloat Matriarch):
  1. Drag a squad directly onto a landed supply crate to focus-fire and destroy it → verify zero `MissingReferenceException` and battle continues smoothly.
  2. Kill the boss while Spitter acid is mid-air → verify zero squad HP drop during the 2.2 s victory banner.
  3. Trigger Airstrike as the boss dies or as the last squad falls → verify clean transition to `ReportScreen` with zero exceptions in logcat.

## Done criteria

- [ ] `UpdateSquadVisuals` validates `TargetAlive(q.Focus)` before calling `TargetPos`
- [ ] `OpenCrate` and `DamageEnemy` clear stale `q.Focus` references; `OpenCrate` uses `FirstOrDefault()` with null checks
- [ ] `Delayed` blocks gameplay damage callbacks when `_over == true`
- [ ] `AirstrikeRoutine`, `Brood`, `Charge`, `Quake`, `DropCrate`, and `Ult` (`Volley`/`Ram`) all abort cleanly on `_over` or destroyed targets
- [ ] Unity EditMode tests exit 0 with zero compile errors
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any excerpt in "Current state" does not match `ArenaScreen.cs`.
- Unity batchmode reports compile errors in `Ashfall.Runtime`.

## Maintenance notes

- Any new boss ability coroutine added to `ArenaScreen` must check `_over || _boss == null || _boss.Hp <= 0 || _boss.T == null` after every `yield` and reset `_bossBusy = false` before `yield break` (or use `try { ... } finally { _bossBusy = false; }`).
