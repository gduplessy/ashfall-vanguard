# Plan 014: Fix mobile multi-touch input, stuck Arena drags, responsive 16:9/18:9 layouts, and dynamic `SafeArea`

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `ArenaScreen.cs`, `LaneScreen.cs` (after Plan 013), `Screens.cs`,
> `UIKit.cs`, and `GameBoot.cs`.

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: MED
- **Depends on**: `plans/013-lane-2d-vertical-movement.md`
- **Category**: bug
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Four mobile-specific UX bugs break playability on real Android phones:
1. In `ArenaScreen`, `_drag`, `_pendingTap`, and `DrawPath` are only cleared on `wasReleasedThisFrame` — so if `_over` triggers mid-drag or Android cancels a gesture, `_dragDots` and `_dragRing` stay frozen on screen, and release handling issues move/focus orders to a squad that died mid-drag.
2. Both `LaneScreen` and `ArenaScreen` read `Pointer.current` only, so tapping an Ultimate or Airstrike button with a second thumb while steering/dragging interrupts or jerks the primary drag.
3. `FormationScreen` requires `1926 px` vertically (`Slot 2` at `-1714`, footer up to `+212`) and `ReportScreen` requires `2150 px` (`panel` down to `-1490`, `rew` up to `+660`), causing panels and sliders to overlap on 16:9 / 18:9 phones and phones with punch-holes + 3-button navigation bars.
4. `UI.SafeArea(UiRoot)` is called only once in `GameBoot.Awake()`, so display cutout / immersive bar changes after launch are never applied.

## Current state

- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:219,236-277`:
  - `if (_over) return;` skips `HandleInput()`, leaving active drag visuals visible.
  - `HandleInput()` uses `Pointer.current`, never checks `if (!p.press.isPressed)` cleanup, and line 258 never checks `!actor.Dead`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:438-455`: reads `Pointer.current` only (single primary pointer).
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:259,262` (`FormationScreen`): hardcodes 3 cards down to `-1714` above a `196+16`-tall footer.
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:417,442` (`ReportScreen`): hardcodes `panel` (`1180` tall at `-310`) above `rew` (`420` tall at `+240`).
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:96-97` & `UIKit.cs:199-205`: `UI.SafeArea(UiRoot);` runs once in `Awake()`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs` (add `SafeAreaFitter` `MonoBehaviour`)
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs` (attach `SafeAreaFitter` on `UiRoot`)
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (fix stuck drag/dead-squad orders + `EnhancedTouch` finger-ID tracking with mouse fallback)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (`EnhancedTouch` finger-ID tracking with mouse fallback for 2D steering)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (make `FormationScreen` and `ReportScreen` middle regions vertically flexible/scrollable between header and footer)

**Out of scope**:
- Do NOT alter `MapScreen` scrolling (already uses a `ScrollRect`).
- Do NOT change combat rules or visuals.

## Git workflow

- Branch: `advisor/014-mobile-multitouch-and-responsive-layout`
- Commits: one for multi-touch & drag fixes (`LaneScreen`, `ArenaScreen`), one for `SafeAreaFitter` + responsive `FormationScreen`/`ReportScreen`.

## Steps

### Step 1: Fix `ArenaScreen` stuck drag visuals, dead-squad orders, and add multi-touch finger tracking

In `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs`:
1. Add `void CancelDrag()` that clears `_drag = null; _pendingTap = false; _dragFingerId = -1; DrawPath(null, Vector2.zero, false);`.
2. Call `CancelDrag();` at the start of `End(bool won)` and inside `Update()` whenever `_over` is true or `(_drag != null && _drag.Dead)`.
3. Remove unused `_pressPos` field (`69, 245`).
4. Enable `EnhancedTouchSupport.Enable()` in `OnEnable()` (from `UnityEngine.InputSystem.EnhancedTouch`) and track `int _dragFingerId = -1;`:
   - On touch devices (`Touch.activeTouches.Count > 0` or `_dragFingerId >= 0`):
     - If `_dragFingerId < 0`, scan `Touch.activeTouches` for a `Began` touch where `!IsOverUi(t.screenPosition)` and bind `_dragFingerId = t.touchId`.
     - Track ONLY that `touchId` through `Moved`/`Stationary` until `Ended`/`Canceled` (or missing from `activeTouches`) so tapping a Hero Ult or Airstrike with a second thumb never interrupts the squad drag!
     - On `Ended` (NOT `Canceled`): verify `actor != null && !actor.Dead` before issuing focus/move orders. Always call `CancelDrag()` on `Ended`/`Canceled`/missing.
   - When no touches are active, fall back cleanly to `Mouse.current` (or `Pointer.current`) so Editor testing keeps working identically.

**Verify**: Inspect `ArenaScreen.HandleInput()` and `CancelDrag()`; confirm `_dragDots` and `_dragRing` can never remain active when `_over == true` or a touch is canceled.

### Step 2: Add matching multi-touch finger tracking to `LaneScreen.HandleInput`

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. Enable `EnhancedTouchSupport.Enable()` in `OnEnable()` and track `int _steerFingerId = -1;`.
2. Bind `_steerFingerId` to the first `TouchPhase.Began` touch where `!IsOverUi(t.screenPosition)` (ignoring any UI taps on Hero Ult / Airstrike / Retreat buttons by a second thumb!).
3. Update the 2D `_targetPos` (from Plan 013) from that tracked finger until `Ended`/`Canceled`/missing, with mouse fallback in Editor. Clear `_dragging = false; _steerFingerId = -1;` whenever `_over` becomes true.

**Verify**: Inspect `LaneScreen.HandleInput()`.

### Step 3: Attach `SafeAreaFitter` and make `FormationScreen` & `ReportScreen` responsive

1. In `unity/Assets/Game/Scripts/Runtime/UIKit.cs`:
   - Add a lightweight `public class SafeAreaFitter : MonoBehaviour` caching `Rect _lastSa; int _lastW, _lastH;` and calling `UI.SafeArea((RectTransform)transform)` in `Awake()` and `Update()` ONLY when `Screen.safeArea != _lastSa || Screen.width != _lastW || Screen.height != _lastH`.
2. In `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:96-97`:
   - Attach `UiRoot.gameObject.AddComponent<SafeAreaFitter>();` instead of calling `UI.SafeArea(UiRoot)` once.
3. In `unity/Assets/Game/Scripts/Runtime/Screens.cs`:
   - **`FormationScreen.Build()`**: anchor a `ScrollRect` + `RectMask2D` region using `.Fill(0, 224, 0, 384)` (filling the exact gap between the counter-triangle hint at `-384` and the `March!` footer at `+224`), placing the 3 `SlotCard`s inside its `content` (`height = 3 * 446 + 16`)! On 20:9 phones all 3 cards fit cleanly without scrolling; on 16:9 / 18:9 phones the player scrolls smoothly with zero overlap over the footer!
   - **`ReportScreen.Init()`**: anchor a `ScrollRect` + `RectMask2D` region using `.Fill(0, 220, 0, 290)` (between the header at `-290` and the `Continue`/`Retry` buttons at `+220`), placing `YOUR MARCH` + `HORDE` (`panel`) and `REWARDS / AFTERMATH` (`rew`) stacked vertically inside `content` with clean spacing! Zero overlap at any aspect ratio from 16:9 to 22:9!

**Verify**: Run Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` → both exit 0.

## Test plan

- Unity EditMode test suite and Android APK build pass.
- Manual Editor / Device simulator checks:
  1. Preview `FormationScreen` and `ReportScreen` at **1080×1920 (16:9)**, **1080×2160 (18:9)**, and **1080×2400 (20:9)** → zero overlapping panels or clipped sliders.
  2. In `LaneScreen` and `ArenaScreen` on Android: hold and move/drag with thumb 1 while tapping a Hero Ult or Airstrike with thumb 2 → steering/drag continues uninterrupted.
  3. Hold a squad drag in `ArenaScreen` while boss dies or squad wipes → `_dragDots`/`_dragRing` clear immediately.

## Done criteria

- [ ] `ArenaScreen` clears drag visuals on `_over`, dead squad, and touch cancel; never issues orders to dead squads
- [ ] Both `LaneScreen` and `ArenaScreen` use `EnhancedTouch` finger-ID tracking with mouse fallback
- [ ] `SafeAreaFitter` reacts dynamically to `Screen.safeArea` / resolution changes on `UiRoot`
- [ ] `FormationScreen` and `ReportScreen` place middle content inside `.Fill(...)` `ScrollRect`s between header and footer with zero overlap at 16:9
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `EnhancedTouchSupport` conflicts with `InputSystemUIInputModule` clicks (verify UI buttons still fire `onClick` while a world finger is held).
- Unity EditMode tests or Android build fail.

## Maintenance notes

- `plans/016-retire-dead-autobattler-and-refactor-screens.md` will deduplicate `IsOverUi` into a shared helper — keep the `EnhancedTouch` finger-tracking logic cleanly separated from UI hit-testing.
