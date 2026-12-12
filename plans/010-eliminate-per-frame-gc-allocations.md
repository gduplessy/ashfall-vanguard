# Plan 010: Eliminate per-frame GC allocations and `GetChild(0).GetComponent` in 120 fps combat loops

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `LaneScreen.cs`, `ArenaScreen.cs`, `Airstrike.cs`, and `Combo.cs`
> (especially after Plans 003, 004, and 009).

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: LOW
- **Depends on**: `plans/003-arena-focus-freeze-and-coroutines.md`, `plans/004-lane-combat-bugs.md`
- **Category**: perf
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

At 120 fps (8.33 ms budget), managed allocations and redundant native interop calls directly trigger GC pauses and main-thread spikes:
- Both `LaneScreen` and `ArenaScreen` call `sr.transform.GetChild(0).GetComponent<SpriteRenderer>()` for every visible soldier every frame (up to 7,200 `GetComponent` calls/second in Lane).
- `ArenaScreen` runs `_squads.Where(q => !q.Dead).OrderBy(q => Vector2.Distance(...)).FirstOrDefault()` **twice per enemy every frame** (`UpdateEnemies` and `UpdateEnemyVisuals`), allocating closures, iterators, and sort buffers 20–40×/frame.
- `LaneScreen` allocates `new[] { _bgA, _bgB }` and `new[] { g.L, g.R }` every frame, does linear `_bullets.FirstOrDefault(x => !x.Active)` scans up to 640×/sec, and formats TMP strings (`ToUpperInvariant()`, `ToHtmlStringRGB()`, `new List<string>()` + `string.Join`) every frame even when unchanged.

## Current state

- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
  - `468`: `foreach (var bg in new[] { _bgA, _bgB })`
  - `516`: `sr.transform.GetChild(0).GetComponent<SpriteRenderer>().sortingOrder = sr.sortingOrder - 1;`
  - `520`: `_countLbl.text = Mathf.CeilToInt(Mathf.Max(0, _soldiers)).ToString();` (every frame)
  - `561`: `var b = _bullets.FirstOrDefault(x => !x.Active);` (inside per-round fire loop)
  - `911, 929`: `foreach (var h in new[] { g.L, g.R })`
  - `1201-1209`: every-frame `_progressLbl.text`, `_weaponIcon.sprite`, `_weaponLbl.text`, `SetBuff` string formatting.
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`:
  - `232`: `else if (_squads.All(q => q.Dead))`
  - `322`: `_enemies.Where(...).OrderBy(...).FirstOrDefault()`
  - `449`: `sr.transform.GetChild(0).GetComponent<SpriteRenderer>().sortingOrder = sr.sortingOrder - 1;`
  - `463`: `q.Count.text = $"<color=#{ColorUtility.ToHtmlStringRGB(rc)}>{q.Def.Name.ToUpperInvariant()}</color> {alive}";`
  - `517, 556`: `_squads.Where(q => !q.Dead).OrderBy(q => Vector2.Distance(q.Center, e.Center)).FirstOrDefault()`
  - `963, 994`: `_enemies.ToList()` every frame during `Ram` and `FireField`
  - `1095-1102`: every-frame `_bossHpTxt.text` and `new List<string>()` + `string.Join("   ", parts)`.
- `unity/Assets/Game/Scripts/Runtime/Airstrike.cs:61`: `_state.text = ready ? "TAP!" : $"{Mathf.FloorToInt(Charge)}%";` every frame.
- `unity/Assets/Game/Scripts/Runtime/Combo.cs:93,99`: `_num.text = $"x{Count}";` and `_bonus.text = $"KILL REWARDS x{Mult:0.0#}";` every frame while visible.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Check hot-loop LINQ/GetComponent | `Select-String -Path unity/Assets/Game/Scripts/Runtime/LaneScreen.cs,unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs -Pattern "GetChild\(0\)\.GetComponent|new\[\] \{|OrderBy\("` | Zero matches in `Update*`/`ScrollBg`/`Fire` |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`
- `unity/Assets/Game/Scripts/Runtime/Airstrike.cs`
- `unity/Assets/Game/Scripts/Runtime/Combo.cs`

**Out of scope**:
- Do NOT introduce sub-canvases or entity pooling here (handled in `plans/012-hud-subcanvases-pooling-and-batching.md`).
- Do NOT alter combat balance formulas or visuals.

## Git workflow

- Branch: `advisor/010-eliminate-per-frame-gc-allocations`
- Commits: one for `LaneScreen.cs`, one for `ArenaScreen.cs`, one for `Airstrike.cs`/`Combo.cs`.

## Steps

### Step 1: Cache soldier shadow `SpriteRenderer`s and remove per-frame allocations in `LaneScreen.cs`

1. Add `readonly List<SpriteRenderer> _figShadows = new List<SpriteRenderer>();` alongside `_figs` (`LaneScreen.cs:71`); populate `_figShadows.Add(sh);` in `BuildWorld` (`161-164`); replace line 516's `GetChild(0).GetComponent<SpriteRenderer>()` with `_figShadows[i].sortingOrder = sr.sortingOrder - 1;` (and cache `GateHalf.Frame` on `GateHalf` to remove line 378's `GetChild(0).GetComponent`).
2. Add `int _bulletCursor;` and replace `_bullets.FirstOrDefault(x => !x.Active)` (line 561) with a ring-buffer `NextBullet()` `for` loop starting from `_bulletCursor`.
3. In `ScrollBg` (`468`): update `_bgA` and `_bgB` directly (helper method `ScrollOne(SpriteRenderer bg, float dy)`) instead of `new[] { _bgA, _bgB }`.
4. In `UpdateGates` (`911, 929`): process `g.L` and `g.R` directly via a small helper instead of `new[] { g.L, g.R }`.
5. Dirty-check all TMP text / sprite updates:
   - Cache `int _lastShownSoldiers = -1;` before setting `_countLbl.text` (`520`).
   - Cache `int _lastShownWeapon = -1, _lastProgPct = -1; bool _lastBossSpawned, _lastBossDead;` in `UpdateHud()` so `_weaponIcon.sprite`, `_weaponLbl.text`, `_pips` colors, and `_progressLbl.text` only write when changed.
   - Cache `float _lastRof, _lastDmg, _lastRng, _lastArm;` in `UpdateHud()` before calling `SetBuff(...)` with formatted strings.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/LaneScreen.cs -Pattern "GetChild\(0\)\.GetComponent|new\[\] \{ _bgA|new\[\] \{ g\.L|_bullets\.FirstOrDefault"` → zero matches.

### Step 2: Cache shadow refs and eliminate per-frame LINQ/strings in `ArenaScreen.cs`

1. Add `public readonly List<SpriteRenderer> FigShadows = new List<SpriteRenderer>();` and `public string CountPrefix;` (precomputed `$"<color=#{ColorUtility.ToHtmlStringRGB(rc)}>{q.Def.Name.ToUpperInvariant()}</color> "` once in `BuildSquads`) plus `public int LastShownAlive = -1;` to `ASquad`.
2. Replace `ArenaScreen.cs:449` `GetChild(0).GetComponent<SpriteRenderer>()` with `q.FigShadows[i].sortingOrder = sr.sortingOrder - 1;`.
3. Only update `q.Count.text` (`463`) when `alive != q.LastShownAlive`.
4. Add a zero-alloc helper `ASquad NearestLiveSquad(Vector2 pos)` using a `for` loop with `sqrMagnitude`, and use it in `UpdateEnemies` (`517`) and `UpdateEnemyVisuals` (`556`), plus a zero-alloc `bool AllSquadsDead()` for line `232`, and a zero-alloc nearest-enemy `for` loop in `MoveSquad` (`322`).
5. Replace `_enemies.ToList()` in `FireField` (`994`) and `Ram` (`963`) with reverse `for (int i = _enemies.Count - 1; i >= 0; i--)` loops.
6. In `UpdateHud` (`1095-1102`):
   - Cache `int _lastBossHpInt = -1;` before formatting `_bossHpTxt.text`.
   - Reuse a `readonly System.Text.StringBuilder _buffSb = new System.Text.StringBuilder(64);` and only rebuild/assign `_buffTxt.text` when buff values/active flags actually change.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs -Pattern "GetChild\(0\)\.GetComponent|OrderBy\(|new List<string>\(\)"` → only non-per-frame input/crate/ult setup sites (zero in `Update`, `UpdateSquadVisuals`, `UpdateEnemies`, `UpdateEnemyVisuals`, `UpdateHud`, `FireField`, `MoveSquad`).

### Step 3: Dirty-check per-frame TMP strings in `Airstrike.cs` and `Combo.cs`

1. In `Airstrike.cs`: cache `int _lastPct = -1; bool _lastReady;` and only write `_state.text` (`61`) when `ready != _lastReady || pct != _lastPct`.
2. In `Combo.cs`: cache `int _lastShownCount = -1, _lastShownTier = -2;` and only write `_num.text`, `_label.text`, and `_bonus.text` (`93, 95, 99`) when `Count` or `_tier` changes.

**Verify**: Run Unity EditMode tests → exits 0 with zero compile errors.

## Test plan

- Unity EditMode test suite exits 0.
- Optional Profiler check in Unity Editor (Deep Profile / GC.Alloc column during Lane Zone 1 and Arena Zone 5) confirming per-frame managed allocations drop near 0 B/frame during steady combat.

## Done criteria

- [ ] Zero `GetChild(0).GetComponent` calls in `LaneScreen.cs` and `ArenaScreen.cs`
- [ ] Zero per-frame LINQ (`Where`/`OrderBy`/`FirstOrDefault`/`All`/`ToList`) or `new[]` / `new List<string>` allocations in `Update*`, `ScrollBg`, `Fire`, `MoveSquad`, and `FireField`
- [ ] All HUD TMP `.text` assignments in `LaneScreen`, `ArenaScreen`, `Airstrike`, and `Combo` are dirty-checked
- [ ] Unity EditMode tests exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any `for`-loop replacement mutates `_enemies` or `_zombies` mid-iteration in a way that skips elements (use reverse `for (int i = list.Count - 1; i >= 0; i--)` whenever removal can occur).
- Unity EditMode tests fail to compile.

## Maintenance notes

- When adding new HUD counters in `LaneScreen` or `ArenaScreen`, always store a `_lastShown*` field before assigning `TMP.text` so 120 Hz updates don't re-allocate strings or dirty TMP meshes.
