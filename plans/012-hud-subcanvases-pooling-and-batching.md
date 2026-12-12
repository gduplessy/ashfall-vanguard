# Plan 012: Isolate dynamic HUD sub-canvases, fix shadow batching, pool entities, and optimize `Fx`/bullet loops

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `GameBoot.cs`, `LaneScreen.cs`, `ArenaScreen.cs`, `UIKit.cs`,
> `Fx.cs`, and `ArtPostprocessor.cs` (after Plans 010 and 011).

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: MED
- **Depends on**: `plans/010-eliminate-per-frame-gc-allocations.md`, `plans/011-shrink-apk-textures-and-sfx-leak.md`
- **Category**: perf
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Even after eliminating per-frame GC allocations (Plan 010), four main-thread/GPU bottlenecks remain at 120 fps:
1. All static and animated UI shares a single root `Canvas` (`GameBoot.cs:86-98`), so every `fillAmount`, `_flash.color`, `FadeOut`, and `Pulse` write dirties and rebuilds the entire UI mesh batch at 120 Hz; plus 6 stencil `Mask` components on hero cards add 6 stencil draw calls.
2. Interleaving every soldier/zombie's ground shadow at `sortingOrder - 1` alternates textures every single sprite (shattering 2D batching into 150–250+ draw calls), and `SpriteMeshType.FullRect` causes heavy transparent fragment overdraw on units/icons.
3. `Fx.Decal` calls `new GameObject` + `Destroy(_decals[0])` + `RemoveAt(0)`, and zombies/crates/gates/telegraphs churn `GameObject` creation and `AddComponent<DeathFade>()` during waves and airstrikes.
4. `Fx.Update()` iterates all 900 particle slots every frame (and dead `_ls` `Light2D` list) while calling `SetActive` on every spawn/expire, and `LaneScreen.UpdateBullets()` does O(B × Z) marshaled `Transform.position` reads + `HashSet.Contains` even on non-piercing bullets.

## Current state

- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:86-98`: single root `Canvas`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:1164` & `ArenaScreen.cs:1062`: `mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;`.
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs:230-241` (`Pulse`) & `LaneScreen.cs:1279-1284` (`FadeOut`): keep mutating `localScale` / `_g.color` every frame even when the graphic is disabled or alpha reached `0`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:515-516,790-791` & `ArenaScreen.cs:448-449,552-553`: sets shadow `sortingOrder = sr.sortingOrder - 1` interleaved per character.
- `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs:28`: `s.spriteMeshType = SpriteMeshType.FullRect;`.
- `unity/Assets/Game/Scripts/Runtime/Fx.cs:20,25,75,89-120,203-213`: `_ps` (900 slots scanned every frame with `SetActive`), unused `_ls` (`Light2D`), and unpooled `_decals` list with `Destroy`/`RemoveAt(0)`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:626-673`: `UpdateBullets` reads `z.T.position` and checks `b.Hit.Contains(z)` inside nested `O(B × Z)` loop even when `b.Pierce == 0`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/UIKit.cs` (add `UI.SubCanvas` helper + gate idle `Pulse`)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (sub-canvases, `RectMask2D`, constant shadow sorting order, idle `FadeOut`/`_flash`, cached `Pos` + bullet collision fast-path, zombie pool)
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (sub-canvases, `RectMask2D`, constant shadow sorting order, idle `_flash`, zombie add pool)
- `unity/Assets/Game/Scripts/Runtime/Fx.cs` (ring-buffer decal pool, swap-back active particle list using `Sr.enabled`, delete dead `Light2D` `_ls`)
- `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs` (`SpriteMeshType.Tight` for units/zombies/bosses/crates/icons)

**Out of scope**:
- Do NOT break 9-sliced UI sprites (`Art.Rounded`, `Art.RoundedBorder` are generated in `Art.cs` as `FullRect` — leave them untouched).
- Do NOT alter gameplay balance or movement mechanics.

## Git workflow

- Branch: `advisor/012-hud-subcanvases-pooling-and-batching`
- Commits: one for HUD sub-canvases/`RectMask2D`/idle animations, one for shadow sorting + `Tight` mesh, one for `Fx.cs` + bullet/zombie pooling.

## Steps

### Step 1: Isolate dynamic HUD into sub-canvases, swap `Mask` → `RectMask2D`, and stop idle UI writes

1. In `unity/Assets/Game/Scripts/Runtime/UIKit.cs`:
   - Add `public static Canvas SubCanvas(RectTransform rt, bool raycast = false)` adding a `Canvas` (plus `GraphicRaycaster` if `raycast == true`).
   - In `Pulse.Update()`: early-out if `_g != null && !_g.enabled` so disabled hero card glows don't dirty transforms at 120 Hz.
2. In `LaneScreen.cs` and `ArenaScreen.cs`:
   - Wrap high-frequency HUD regions in `UI.SubCanvas(...)`: top progress/boss bar (`raycast: false`), combo widget (`raycast: false`), hero cards row (`raycast: true`), airstrike button (`raycast: true`), and `_flash`/`_banner` overlay (`raycast: false`).
   - Replace `mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;` (`LaneScreen.cs:1164`, `ArenaScreen.cs:1062`) with `mask.gameObject.AddComponent<RectMask2D>();` (and remove the unnecessary `Image` mask graphic or set `mask.enabled = false`).
   - Only write `_flash.color` when `_flash.color.a > 0f`.
   - In `FadeOut.Update()` (`LaneScreen.cs:1283`): once `c.a <= 0f`, set `enabled = false;` (or `gameObject.SetActive(false)`).

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/LaneScreen.cs,unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs -Pattern "AddComponent<Mask>"` → zero matches.

### Step 2: Fix interleaved ground-shadow batch breaks and switch sprites to `SpriteMeshType.Tight`

1. In `LaneScreen.cs` and `ArenaScreen.cs`:
   - Set every ground shadow `SpriteRenderer.sortingOrder = -28000;` ONCE at creation (below all characters, above `-32000` background and `-29000` decals) instead of updating `shadow.sortingOrder = sr.sortingOrder - 1` every frame. All ground shadows now render in a single uninterrupted batch!
2. In `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs:28`:
   - Set `s.spriteMeshType = (unit || name.StartsWith("icon_")) ? SpriteMeshType.Tight : SpriteMeshType.FullRect;` (keeps backgrounds full-rect while cutting transparent fragment overdraw on troops, zombies, bosses, crates, and icons by 30–60%).

**Verify**: Run Unity EditMode tests → exits 0.

### Step 3: Pool `Fx` decals, switch `Fx` particles to swap-back active list, and delete dead `Light2D` code

In `unity/Assets/Game/Scripts/Runtime/Fx.cs`:
1. Delete dead `class L`, `_ls`, `using UnityEngine.Rendering.Universal;`, and the `foreach (var l in _ls)` loop (`Fx.cs:4,20,25,113-120`).
2. Preallocate 160 decal `SpriteRenderer`s in `Awake()` (under `_root`, disabled with `sr.enabled = false`) and index them with a ring cursor `int _decalCursor;` so `Decal()` reuses slots in O(1) with zero `new GameObject`, `Destroy`, or `RemoveAt(0)`. In `ClearAll()`, simply disable all 160 renderers.
3. Cache `public Vector2 Pos;` on `P` (writing `p.T.position` once per frame), toggle `p.Sr.enabled` instead of `p.T.gameObject.SetActive(...)` (keep particle GameObjects active under `_root` with `Sr.enabled = false` initially), and maintain a compact `readonly List<P> _activePs = new List<P>(PoolSize);` using swap-with-last removal in `Update()` so idle frames iterate 0 particles instead of 900.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/Fx.cs -Pattern "Destroy\(|new GameObject\(\"decal\"|Light2D"` → zero matches.

### Step 4: Optimize `LaneScreen.UpdateBullets` and pool zombies (replacing `AddComponent<DeathFade>`)

1. In `LaneScreen.cs`:
   - Add cached `public Vector2 Pos;` on `Zombie`, `Crate`, and `Bullet` (syncing `T.position` once per frame in `UpdateZombies`/`UpdateCrates`/`UpdateBullets`) to avoid thousands of C#→C++ `Transform.position` marshaling calls inside `UpdateBullets`.
   - In `UpdateBullets`: skip `b.Hit.Contains(z)` / `b.Hit.Add(z)` completely when `b.Pierce == 0` (non-piercing bullets are consumed on first hit anyway), and early-reject zombies whose `Mathf.Abs(p.y - z.Pos.y) > z.Height` before further checks.
   - Add a simple `Stack<Zombie>` pool (cap ~120) in `LaneScreen` and `Stack<AEnemy>` pool (cap ~40) in `ArenaScreen`: drive the 0.8 s death rotation + alpha fade inside `UpdateZombies`/`UpdateEnemies` via a `Dying`/`DeathT` state instead of `AddComponent<DeathFade>()` + `Destroy`, returning the entity cleanly to the pool (resetting `rotation = Quaternion.identity`, `color = Color.white`, `Flash = 0`, `Dying = false`, `Sr.enabled = false`, `Shadow.enabled = false`) when finished or off-screen.

**Verify**: Run Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` → both exit 0.

## Test plan

- Unity EditMode test suite and Android APK build succeed.
- Manual visual & smoothness check on Zone 1 (dense waves + Airstrike) and Zone 5 (Boss Arena):
  - Hero portraits stay clipped cleanly inside rounded frames with `RectMask2D`.
  - Ground shadows render cleanly beneath troops and zombies without overlapping characters.
  - Pooled zombies reset rotation, scale, tint, flipX, and shadow cleanly on reuse across waves.
  - Decals cycle cleanly after 160 kills with zero hitching.

## Done criteria

- [ ] Dynamic HUD groups sit on isolated sub-canvases; zero stencil `Mask` components remain in `LaneScreen`/`ArenaScreen`
- [ ] All ground shadows use constant `sortingOrder = -28000`; units/icons use `SpriteMeshType.Tight`
- [ ] `Fx.cs` uses a 160-slot ring buffer for decals, swap-back active list with `Sr.enabled` for particles, and removes dead `Light2D` code
- [ ] `LaneScreen.UpdateBullets` caches `Pos` and skips `HashSet` on non-piercing bullets; zombies are pooled without `AddComponent<DeathFade>()` churn
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Any pooled zombie reappears rotated, translucent, or with wrong `Height`/`Radius`/`Boss` flag (reset EVERY field of `Zombie`/`AEnemy` in a dedicated `Reset()` method!).
- `RectMask2D` fails to clip because a parent `RectTransform` has zero size.

## Maintenance notes

- If you later enable `SpriteAtlas` packing for `troop_*`/`zombie_*`/`icon_*`, the constant `-28000` shadow sorting order established here will let all units collapse into ~2–4 total draw calls per frame.
