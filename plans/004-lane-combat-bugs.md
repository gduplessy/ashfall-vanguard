# Plan 004: Fix `LaneScreen` combat bugs (Ram one-shot, unreachable weapons, NaN badge, boss race & drift, bullet starvation)

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (or run
> `git diff --stat <001-SHA>..HEAD -- unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`).

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: bug
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Six concrete bugs degrade every non-boss level (16 of 20 campaign zones):
1. Brick's `UltType.Ram` has no hit-tracking `HashSet`, so at 120 fps it hits the Horde Alpha ~16 consecutive frames (~192% max HP one-shot!), whereas at 30 fps it deals ~48% HP.
2. Only 3 `"weapon"` crate rows exist in `BuildScript()`, so weapons 4 (`Rocket Launcher`) and 5 (`Flamethrower`) are completely unreachable; if reached, Flamethrower leaves `_reticle` frozen.
3. Lethal hits let `_soldiers` drop below `0`, causing `Mathf.Sqrt(_soldiers)` in `CrowdRadius` to produce `NaN` and break `_countBadge.position` during the Overrun banner.
4. `Update()` checks defeat before `_bossDead`, `Slam` doesn't check `_bossDead`/`_boss.T != null`, `AirstrikeRoutine` doesn't check `!_over` on the boss hit, and every `Slam` shifts `_boss` down by `0.15f` forever without recovery.
5. `Fire()` divides volley DPS by `rounds` (up to 40) even when the 220-bullet pool runs dry under Machine Gun + Warcry, silently destroying player DPS; and `p.y > 13f` despawns bullets below the crate/wave/range ceiling (`13.5..18f`).

## Current state

File: `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`

- `BuildScript()` (`LaneScreen.cs:220-221`):
  ```csharp
  int weaponCrates = 0, waveIdx = 0;
  string[] pattern = { "wave", "crates", "gate", "wave", "weapon", "wave", "gate", "crates", "wave", "weapon", "gate", "wave", "crates", "wave", "weapon", "gate", "wave" };
  ```
- `Update()` end-state order (`LaneScreen.cs:434-435`):
  ```csharp
  if (_soldiers < 1 && !_over) StartCoroutine(End(false));
  else if (_bossDead && !_over) StartCoroutine(End(true));
  ```
- `CrowdRadius` (`LaneScreen.cs:475`) & `LoseSoldiers` (`LaneScreen.cs:764-771`):
  ```csharp
  float CrowdRadius => 0.45f + 0.34f * Mathf.Sqrt(Mathf.Min(_soldiers, MaxFigures));
  ...
  _soldiers -= n;
  ```
- `Fire()` (`LaneScreen.cs:530-563`) & `UpdateBullets` (`LaneScreen.cs:671`):
  ```csharp
  if (w.Flame) { ... return; } // never hides _reticle
  ...
  _fireAcc += w.Shots * fr * dt;
  if (_fireAcc < 1) return;
  _fireAcc -= 1;
  ...
  float dmg = dps / (w.Shots * fr) / rounds;
  for (int r = 0; r < rounds; r++)
  {
      var b = _bullets.FirstOrDefault(x => !x.Active);
      if (b == null) break;
  ...
  if (consumed || b.Life <= 0 || p.y > 13f) { b.Active = false; b.T.gameObject.SetActive(false); }
  ```
- `UpdateBoss` (`LaneScreen.cs:820-836`) & `Slam` (`LaneScreen.cs:865-871`):
  ```csharp
  if (p.y > 3.6f) p.y -= (ScrollSpeed + z.Walk) * dt;
  ...
  if (_over) yield break;
  ...
  if (_boss != null) { var bp = _boss.T.position; _boss.T.position = bp + Vector3.down * 0.15f; }
  ```
- `AirstrikeRoutine` (`LaneScreen.cs:986`) & `UltRoutine` (`LaneScreen.cs:1008-1042`):
  ```csharp
  if (_boss != null && _boss.T != null && _boss.Hp > 0 && _boss.T.position.y < 15f)
  ...
  case UltType.Ram:
  {
      ...
      while (y < 13)
      {
          y += 18 * Time.deltaTime;
          ...
          foreach (var z in _zombies) if (z.Hp > 0 && Mathf.Abs(z.T.position.x - x) < 1.6f && Mathf.Abs(z.T.position.y - y) < 1.2f)
              { Damage(z, z.Boss ? z.MaxHp * 0.12f : z.MaxHp * 5, false); Fx.I.Explosion(z.T.position, 0.6f, new Color(1, 0.5f, 0.2f)); }
  ```

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity compile + EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, zero CS errors, `result="Passed"` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`

**Out of scope**:
- Do NOT add vertical 2D squad movement here (handled cleanly in `plans/013-lane-2d-vertical-movement.md`).
- Do NOT rewrite LINQ/GC allocation patterns yet (handled in `plans/010-eliminate-per-frame-gc-allocations.md`).
- Do NOT modify `ArenaScreen.cs`.

## Git workflow

- Branch: `advisor/004-lane-combat-bugs`
- Commit: `fix(lane): fix Ram multi-hit, unreachable weapons, NaN badge, boss drift, and bullet pool`

## Steps

### Step 1: Fix `UltType.Ram` single-hit-per-enemy and `_over` guards in `UltRoutine` & `AirstrikeRoutine`

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. In `UltType.Ram` (`1022-1042`):
   - Add `var hit = new HashSet<Zombie>();` before the `while (y < 13 && !_over)` loop (matching `ArenaScreen.cs:955`).
   - Only hit each zombie if `z.Hp > 0 && z.T != null && !hit.Contains(z)` and add `hit.Add(z);` before calling `Damage(...)` (use `_zombies.ToList()` or reverse index if needed).
   - Also check `if (c.T != null && c.Hp > 0 ...)` in the crate loop.
   - Always `Destroy(rig.gameObject);` on exit; skip `CameraRig.I.Shake(0.4f)` if `_over`.
2. In `UltType.Volley` (`1008-1021`): check `if (_over) yield break;` at the top of the `foreach` loop.
3. In `AirstrikeRoutine` (`986`): change condition to `if (!_over && !_bossDead && _boss != null && _boss.T != null && _boss.Hp > 0 && _boss.T.position.y < 15f)`.

**Verify**: Inspect `LaneScreen.cs` around lines 985–1045 to confirm `HashSet<Zombie>` is present and `_over` guards exist in `AirstrikeRoutine`, `Volley`, and `Ram`.

### Step 2: Make all 6 weapons reachable and hide `_reticle` on Flamethrower

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. In `BuildScript()` (`220-221`):
   - Remove the unused `int weaponCrates = 0` local.
   - Update `pattern` to include 5 `"weapon"` crate rows (replacing two `"crates"` slots or inserting two `"weapon"` slots evenly across the run) so players who break every weapon crate can progress through Pistol (0) → Rifle (1) → SMG (2) → Machine Gun (3) → Rocket Launcher (4) → Flamethrower (5). Example:
     `{ "wave", "weapon", "gate", "wave", "crates", "weapon", "wave", "gate", "weapon", "wave", "crates", "wave", "weapon", "gate", "wave", "weapon", "wave" }`
2. In `Fire()` (`530-550`):
   - At the start of `if (w.Flame)`, disable the targeting reticle: `if (_reticle) _reticle.enabled = false;`.
   - At the start of the non-flame branch (or inside `PickFocus` at line 618), re-enable it: `if (_reticle) _reticle.enabled = true;`.

**Verify**: Count `"weapon"` occurrences in `BuildScript()` `pattern` → equals `5` (`Weapons.Length - 1`).

### Step 3: Clamp `_soldiers >= 0`, fix victory-vs-defeat priority, guard `Slam`, and stop boss downward drift

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. In `LoseSoldiers` (`768`): change `_soldiers -= n;` to `_soldiers = Mathf.Max(0f, _soldiers - n);`.
2. In `CrowdRadius` (`475`): change to `0.45f + 0.34f * Mathf.Sqrt(Mathf.Clamp(_soldiers, 0f, MaxFigures));`.
3. In `Update()` (`434-435`): prioritize victory on same-frame tie (matching `ArenaScreen.cs:231-232`):
   ```csharp
   if (_bossDead && !_over) StartCoroutine(End(true));
   else if (_soldiers < 1 && !_over) StartCoroutine(End(false));
   ```
4. In `Slam()` (`865-870`):
   - Change line 865 to `if (_over || _bossDead || _boss == null || _boss.Hp <= 0 || _boss.T == null) yield break;`.
   - Keep the recoil bump visual, and in `UpdateBoss` (`823`), smoothly spring `p.y` back toward `3.6f` when `p.y < 3.6f`:
     ```csharp
     if (p.y > 3.6f) p.y = Mathf.Max(3.6f, p.y - (ScrollSpeed + z.Walk) * dt);
     else
     {
         if (p.y < 3.6f) p.y = Mathf.MoveTowards(p.y, 3.6f, 0.8f * dt);
     ```

**Verify**: Inspect `CrowdRadius`, `LoseSoldiers`, `Update`, `UpdateBoss`, and `Slam` in `LaneScreen.cs`.

### Step 4: Prevent bullet-pool DPS starvation and fix `p.y > 13f` despawn ceiling

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. In `Fire()` (`552-562`):
   - Cap `_fireAcc = Mathf.Min(_fireAcc, 2f);` after incrementing so frame hitches don't queue unbounded volleys.
   - Cap visual bullets per volley to `int rounds = w.Splash > 0 ? Mathf.Max(1, vis / 4) : Mathf.Min(vis, 18);` (or count available inactive bullets first so `int spawned = Mathf.Min(rounds, freeCount)` and divide volley damage by `Mathf.Max(1, spawned)` — never drop damage when pool is tight!). Also increase pool size at line 186 from `220` to `360` so rapid-fire Machine Gun + Warcry never starves.
2. In `UpdateBullets` (`671`):
   - Compute `float maxY = Mathf.Max(16f, SquadY + Weapons[_weapon].Range * _range + 2f);` before the loop and replace `p.y > 13f` with `p.y > maxY`.

**Verify**: Run Unity EditMode tests (`Unity.exe -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml`) → exits 0 with zero compile errors.

## Test plan

- Unity batchmode compile + EditMode tests pass.
- Manual PlayMode / Android smoke test on Zone 1:
  1. Fire Brick's Ram into the Horde Alpha → boss takes ~12% HP once, NOT an instant one-shot.
  2. Break all 5 weapon crates → reach Rocket Launcher and Flamethrower; verify `_reticle` hides on Flamethrower.
  3. Stand in a Slam or minus gate to die → verify `_countBadge` stays positioned cleanly on screen with zero `NaN` console errors.
  4. Fight Alpha through 6+ Slams → verify Alpha stays anchored around `y = 3.6f` instead of creeping down the screen.

## Done criteria

- [ ] `UltType.Ram` uses `HashSet<Zombie>` so each enemy is hit at most once per ram
- [ ] `BuildScript()` spawns 5 `"weapon"` crate rows; Flamethrower hides `_reticle`
- [ ] `_soldiers` is clamped `>= 0` in `LoseSoldiers` and `CrowdRadius`
- [ ] `_bossDead` is checked before `_soldiers < 1`; `Slam` checks `!_bossDead && _boss.Hp > 0 && _boss.T != null`; `UpdateBoss` recovers `p.y` to `3.6f`
- [ ] Bullet pool preserves 100% volley DPS and despawn ceiling scales with weapon range (`>= 16f`)
- [ ] Unity EditMode tests exit 0 with zero compile errors
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any excerpt in "Current state" does not match `LaneScreen.cs`.
- Unity batchmode fails to compile `Ashfall.Runtime`.

## Maintenance notes

- `plans/013-lane-2d-vertical-movement.md` will replace the `SquadY` constant with `_squadY` — keep `maxY` in `UpdateBullets` using `SquadPos.y` (or `_squadY`) when Plan 013 lands.
- Changing `BuildScript()` to 5 weapon crates slightly shifts DPS scaling late in Lane zones; verify feel during Plan 018's balance pass.
