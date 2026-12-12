# Plan 009: Fix combat HUD & screen-transition bugs (Airstrike intro wipe, Report labels, Banner overlap, PressScale conflict, Clear race)

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `Airstrike.cs`, `ArenaScreen.cs`, `LaneScreen.cs`, `Screens.cs`,
> `UIKit.cs`, and `GameBoot.cs`.

## Status

- **Priority**: P2
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/003-arena-focus-freeze-and-coroutines.md`, `plans/004-lane-combat-bugs.md`
- **Category**: bug
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Five small, player-visible bugs hurt polish across every battle:
1. Tapping the visible Airstrike button during the 1.3–2.8 s intro banner zeroes out 100% charge with no strike because `AirstrikeButton.Fire()` ignores `_over`.
2. Every boss defeat displays `"1%"` boss HP in the HORDE line of `ReportScreen` (contradicting the true percentage in AFTERMATH below it), and every report labels elapsed seconds as `"rounds"`.
3. Overlapping banners (e.g., Airstrike during Brood or right before Victory) run two coroutines on the same `_banner` object, letting the first disable `_banner` mid-display of the second.
4. `PressScale.Update()` overwrites `localScale` every frame on the same GameObjects that `Pulse` (`March!` button) and `AirstrikeButton.Tick` animate, damping/jittering their scale animations.
5. `GameBoot.Clear()` relies on deferred `Destroy(_screen)` while immediately creating the next screen, so a same-frame double-tap causes the old battle screen's end-of-frame `OnDestroy()` to turn off `CameraRig.Drift` and `Sfx.Ambience` for the new screen.

## Current state

- `unity/Assets/Game/Scripts/Runtime/Airstrike.cs:46-56,63-64`:
  ```csharp
  void Fire()
  {
      if (!Ready) { Sfx.I.Play("ui", 0.4f); return; }
      Charge = 0; _pop = 1;
      _onFire();
  }
  public void Tick(float dt, bool over)
  ...
  _rt.localScale = Vector3.one * s;
  ```
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:1005,1018`:
  ```csharp
  var r = new BattleResult { Winner = won ? Side.Player : Side.Enemy, Rounds = Mathf.RoundToInt(_time) };
  ...
  r.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = _bossId, Initial = 1, Dead = won ? 1 : 0, Survivors = won ? 0 : 1 });
  ```
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:268-274,415,438-439`:
  ```csharp
  march.gameObject.AddComponent<Pulse>().Amount = 0.02f;
  ...
  UI.Txt(root, $"{level.Name}  ·  {r.Rounds} rounds", 34, Art.TextDim).rectTransform.HStretch(1, 50, -230);
  ...
  Db.Units[s.UnitId].IsBoss ? $"{Db.Units[s.UnitId].Name} {(s.Survivors == 0 ? "<color=#6ee08a>SLAIN</color>" : $"{s.Survivors}%")}"
  ```
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:1235-1249` & `ArenaScreen.cs:1118-1132`: `BannerRoutine` / `Banner` mutate shared `_banner` concurrently with no cancellation.
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs:216-227`: `PressScale.Update()` writes `transform.localScale` unconditionally every frame.
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:104-118`: `Clear()` calls `Destroy(_screen)` without deactivating/tracking active screen identity, while `LaneScreen.OnDestroy` (`126-131`) and `ArenaScreen.OnDestroy` (`93-98`) unconditionally reset `CameraRig.I.Drift = false` and `Sfx.I.Ambience(0)`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/Airstrike.cs`
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`
- `unity/Assets/Game/Scripts/Runtime/Screens.cs`
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs`
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs`

**Out of scope**:
- Do NOT extract a shared `BattleBanner` class yet (handled in `plans/016-retire-dead-autobattler-and-refactor-screens.md`).

## Git workflow

- Branch: `advisor/009-hud-and-transition-bugfixes`
- Commit: `fix(hud): prevent airstrike intro wipe, report label/HP bugs, banner overlap, and transition races`

## Steps

### Step 1: Guard `AirstrikeButton.Fire()` against `_over` and remove `PressScale` conflict

1. In `unity/Assets/Game/Scripts/Runtime/Airstrike.cs`:
   - Add `bool _over = true;` field; set `_over = over;` at the start of `Tick(float dt, bool over)`.
   - In `Fire()`: `if (_over || !Ready) { Sfx.I.Play("ui", 0.4f); return; }` (before zeroing `Charge`).
   - On line 41, attach `Button` directly (or pass a `pressScale: false` optional parameter to `UI.Clickable`) so `PressScale` does not fight `Tick()`'s `_rt.localScale` animation.
2. In `unity/Assets/Game/Scripts/Runtime/UIKit.cs`:
   - Add optional `bool pressScale = true` to `UI.Clickable(Graphic g, Action onClick, bool pressScale = true)`.
   - Make `PressScale.Update()` early-out when idle (`if (!_active) return;`) and stop overwriting `localScale` once it settles back to `1f` (`if (!_pressed && Mathf.Abs(s - 1f) < 0.001f) { transform.localScale = Vector3.one; _active = false; }`).
3. In `unity/Assets/Game/Scripts/Runtime/Screens.cs:274`:
   - Attach `Pulse` to a child border glow on the `March!` button (matching `MenuScreen`'s `Deploy` button at `Screens.cs:32-33`) instead of directly on `march.gameObject`.

**Verify**: Inspect `Airstrike.cs`, `UIKit.cs`, and `Screens.cs:268-276`.

### Step 2: Fix `ReportScreen` boss HP percentage and duration formatting

1. In `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:1018`:
   ```csharp
   int hpPct = won ? 0 : Mathf.Clamp(Mathf.CeilToInt(100f * _boss.Hp / _boss.MaxHp), 1, 100);
   r.Squads.Add(new SquadResult { SquadId = id++, Side = Side.Enemy, UnitId = _bossId, Initial = 100, Dead = 100 - hpPct, Survivors = hpPct });
   ```
   Also update line 1022 to reuse `hpPct` so HORDE and AFTERMATH always agree.
2. In `unity/Assets/Game/Scripts/Runtime/Screens.cs:415`:
   - Format `r.Rounds` as duration in seconds (`$"{level.Name}  ·  {r.Rounds}s"`, or `mm:ss` when `>= 60`).

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/Screens.cs -Pattern "rounds"` → zero matches.

### Step 3: Cancel prior banner coroutines in `LaneScreen` and `ArenaScreen`

In both `LaneScreen.cs` (`1235-1249`) and `ArenaScreen.cs` (`1118-1132`):
- Add `int _bannerGen;` (or `Coroutine _bannerCo;`).
- At the start of `BannerRoutine` / `Banner`, increment `int myGen = ++_bannerGen;`.
- Inside the animation `while (t < time && _bannerGen == myGen)` loop, yield while still the active banner.
- Only call `_banner.gameObject.SetActive(false);` if `_bannerGen == myGen`.

**Verify**: Inspect `BannerRoutine` in `LaneScreen.cs` and `Banner` in `ArenaScreen.cs`.

### Step 4: Eliminate deferred-`Destroy` screen-transition race in `GameBoot.Clear()`

1. In `unity/Assets/Game/Scripts/Runtime/GameBoot.cs`:
   - Add `public bool IsActiveScreen(Component screen) => _screen != null && screen != null && _screen == screen.gameObject;`.
   - In `Clear()`:
     - Immediately deactivate `_screen` (`_screen.SetActive(false);`) and old `UiFull`/`UiRoot` children before `Destroy(...)`, and explicitly reset global combat state (`if (CameraRig.I) { CameraRig.I.Drift = false; CameraRig.I.ResetPos(); } if (Sfx.I) Sfx.I.Ambience(0);`) synchronously inside `Clear()` BEFORE `NewScreen<T>()` creates the new screen.
2. In `LaneScreen.OnDestroy()` (`126-131`) and `ArenaScreen.OnDestroy()` (`93-98`):
   - Keep `if (_world) Destroy(_world.gameObject);`.
   - Guard global resets with `if (GameBoot.I && GameBoot.I.IsActiveScreen(this))` so a superseded screen's deferred `OnDestroy` can NEVER turn off `Drift` or `Ambience` for the newly created screen.

**Verify**: Run Unity EditMode tests → exits 0 with zero compile errors.

## Test plan

- Unity EditMode test run exits 0.
- Manual PlayMode / Android check:
  1. Spam-tap Airstrike during Lane/Arena intro banner → charge stays at `100%` until banner finishes.
  2. Lose to Zone 5 boss at ~50% HP → `ReportScreen` shows `50%` (not `1%`) and elapsed seconds (`42s`, not `42 rounds`).
  3. Trigger Airstrike right before killing boss → `"VICTORY"` / `"BOSS SLAIN"` banner plays cleanly without disappearing early.

## Done criteria

- [ ] `AirstrikeButton.Fire()` ignores clicks while `_over == true`
- [ ] Boss defeat `SquadResult.Survivors` reports actual clamped remaining HP% (`1..100`) and `ReportScreen` formats duration in seconds
- [ ] Banner coroutines in `LaneScreen` and `ArenaScreen` invalidate older banners via generation counter
- [ ] `PressScale` idles cleanly and no longer fights `AirstrikeButton` or `March!` `Pulse`
- [ ] `GameBoot.Clear()` synchronously resets `CameraRig`/`Sfx` and deactivates old screens; `OnDestroy` guards prevent stale teardown
- [ ] Unity EditMode tests exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any excerpt in "Current state" does not match the live files.
- Unity EditMode tests fail to compile.

## Maintenance notes

- `plans/016-retire-dead-autobattler-and-refactor-screens.md` will consolidate the duplicated `BannerRoutine`/`Banner` into a shared `BattleBanner` widget — preserve the `_bannerGen` cancellation semantics during that refactor.
