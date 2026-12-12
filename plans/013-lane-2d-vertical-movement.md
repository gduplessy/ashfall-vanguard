# Plan 013: Enable 2D squad movement (up/down + left/right) in `LaneScreen`

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (after Plan 004
> and Plan 009).

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: MED
- **Depends on**: `plans/004-lane-combat-bugs.md`, `plans/009-hud-and-transition-bugfixes.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Currently `LaneScreen` locks the player squad onto a single horizontal rail (`const float SquadY = -5.4f`), so the player can only slide left and right. Allowing full 2D movement (up/down as well as left/right) within the road lets players step forward aggressively to burn crates/waves with short-range weapons like the Flamethrower, advance into gates earlier, or retreat backward to dodge Horde Alpha Slams and Spitter acid pools in 2D space.

## Current state

File: `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`

Key constants and state (`21-22, 82, 476`):
```csharp
const float RoadHalf = 3.4f; // matches the painted road: middle ~60% of the map width
const float SquadY = -5.4f;
...
float _squadX, _targetX, _dragStartPointer, _dragStartSquad; bool _dragging;
...
public Vector2 SquadPos => new Vector2(_squadX, SquadY);
```

Every location in `LaneScreen.cs` coupled to fixed `SquadY`:
- `164`: initial figure spawn (`SquadY - 12`)
- `406`: intro reset (`_squadX = _targetX = 0`)
- `446-454`: `HandleInput` reads only `.x` from `ScreenToWorldPoint`, lerps `_squadX` toward `_targetX`
- `499, 510, 519, 521`: `UpdateFigures` positions figures, `_countBadge`, and shield ring using `SquadY`
- `534, 545-547`: `Fire()` Flamethrower cone bounds use `SquadY`
- `588, 594-595, 603-604, 612-613, 616`: `PickFocus()` uses `SquadY`
- `769`: `LoseSoldiers` damage number spawns at `SquadY + 1.6f`
- `793, 800, 807, 816`: `UpdateZombies` — Spitter firing threshold (`p.y > SquadY + 2`), Spitter target (`SquadY + 0.3f`), contact box (`p.y < SquadY + ... && p.y > SquadY - cr`), and off-screen despawn (`p.y < SquadY - 4`)
- `831, 870`: Boss `Slam` targets `new Vector2(_squadX, SquadY)` and currently checks 1D `Mathf.Abs(_squadX - at.x) < r` (ignoring Y!)
- `884`: `UpdateSpits` currently checks 1D `Mathf.Abs(s.To.x - _squadX) < CrowdRadius * 0.9f` (ignoring Y!)
- `901, 913, 935`: `UpdateCrates` despawn (`SquadY - 3`), `UpdateGates` trigger line (`g.T.position.y < SquadY + 0.2f`) and despawn (`SquadY - 4`)
- `941`: `Firewall` spawns at `SquadY + 4.5f`
- `966-970`: `AirstrikeRoutine` jet tracers & bomb sweep start relative to `SquadY`
- `1028`: `UltType.Ram` starts at `y = SquadY`
- `1182`: HUD hint says `"DRAG TO STEER  ·  SHOOT CRATES  ·  PICK YOUR GATE"`

Camera & HUD geometry (`GameBoot.cs:46,92`):
- Orthographic camera: `orthographicSize = 11.5f` (visible world Y is `-11.5 .. +11.5`).
- Bottom hero cards occupy bottom ~300px of 2400px (`y ≈ -8.6`), top HUD extends to ~412px (`y ≈ +7.5`), and the Horde Alpha anchors at `y = 3.6f` (radius `1.6f`, front edge at `y ≈ 2.0f`).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Verify zero stale `SquadY` refs | `Select-String -Path unity/Assets/Game/Scripts/Runtime/LaneScreen.cs -Pattern "\bSquadY\b"` | Zero matches (replaced by `_squadY` / `DefaultSquadY` / `MinSquadY` / `MaxSquadY` / `DespawnY`) |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`

**Out of scope**:
- Do NOT change `ArenaScreen.cs` (Arena already has full 2D movement).
- Do NOT rewrite touch input to `EnhancedTouch` yet (handled in `plans/014-mobile-multitouch-and-responsive-layout.md`, which builds directly on the 2D `_targetPos` added here).

## Git workflow

- Branch: `advisor/013-lane-2d-vertical-movement`
- Commit: `feat(lane): enable 2D vertical and horizontal squad movement`

## Steps

### Step 1: Replace fixed `SquadY` with clamped 2D `_squadPos` / `_targetPos`

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. Replace `const float SquadY = -5.4f;` with explicit vertical play-area bounds:
   ```csharp
   const float DefaultSquadY = -5.4f;
   const float MinSquadY = -6.8f;   // stays safely above bottom hero-card HUD
   const float MaxSquadY = 1.6f;    // allows aggressive push while staying below Horde Alpha (y=3.6, r=1.6)
   const float DespawnY = -12.5f;   // anchored to screen bottom, NOT relative to _squadY!
   ```
2. Replace `float _squadX, _targetX, _dragStartPointer, _dragStartSquad;` with:
   ```csharp
   float _squadX, _squadY = DefaultSquadY;
   Vector2 _targetPos, _dragStartPointer, _dragStartSquad;
   ```
   Keep `public Vector2 SquadPos => new Vector2(_squadX, _squadY);` so `FollowSquad` (`1263`) automatically follows both X and Y!
3. In `Intro()` (`406`): initialize `_squadX = 0f; _squadY = DefaultSquadY; _targetPos = new Vector2(0f, DefaultSquadY);`.
4. In `HandleInput(float dt)` (`438-455`):
   - Capture 2D world pointer delta on press (`_dragStartPointer = cam.ScreenToWorldPoint(p.position.ReadValue()); _dragStartSquad = _targetPos;`).
   - While dragging:
     ```csharp
     Vector2 wp = cam.ScreenToWorldPoint(p.position.ReadValue());
     float maxY = MaxSquadY;
     if (_bossSpawned && _boss != null && _boss.Hp > 0 && _boss.T != null)
         maxY = Mathf.Min(maxY, _boss.T.position.y - _boss.Radius - CrowdRadius * 0.6f);
     _targetPos = new Vector2(
         Mathf.Clamp(_dragStartSquad.x + (wp.x - _dragStartPointer.x) * 1.35f, -RoadHalf + 0.6f, RoadHalf - 0.6f),
         Mathf.Clamp(_dragStartSquad.y + (wp.y - _dragStartPointer.y) * 1.25f, MinSquadY, maxY));
     ```
   - Smoothly lerp both axes:
     ```csharp
     float k = 1 - Mathf.Exp(-dt * 14f);
     _squadX = Mathf.Lerp(_squadX, _targetPos.x, k);
     _squadY = Mathf.Lerp(_squadY, _targetPos.y, k);
     ```
   - Also clamp `_targetPos.y` and `_squadY` if the boss walks down into the squad (`if (_bossSpawned && ...)`), so the squad is smoothly pushed back rather than overlapping the boss.

**Verify**: Inspect `HandleInput` and `SquadPos` in `LaneScreen.cs`.

### Step 2: Update visuals, firing, and targeting to use `_squadY`

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. `BuildWorld` (`164`): `_figPos.Add(new Vector2(0, DefaultSquadY - 12));`.
2. `UpdateFigures` (`499, 510, 519`): use `_squadY` for reinforcement entry (`_squadY - 3f`), phyllotaxis target Y (`_squadY + Mathf.Sin(a) * r * 0.62f`), and `_countBadge.position` (`_squadY - CrowdRadius * 0.62f - 0.8f`).
3. `Fire()` (`534-547`) & `UpdateBullets` (`maxY` from Plan 004):
   - Flamethrower `top = _squadY + range`, check `y > _squadY - 0.6f && y < top` so zombies right at the squad's flank still burn.
   - `UpdateBullets` `maxY = Mathf.Max(16f, _squadY + Weapons[_weapon].Range * _range + 2f)`.
4. `PickFocus(float range)` (`588-616`):
   - `float top = _squadY + range;`
   - For zombies (`594`): allow `p.y >= _squadY - 1.0f && p.y <= top` (so a zombie slightly beside/behind when you step up can still be targeted!) and score `dy = Mathf.Max(0f, p.y - _squadY)`.
   - For crates (`603`) and gates (`612`): keep `p.y >= _squadY && p.y <= top` and `dy = p.y - _squadY`.
   - Default aim fallback (`616`): `new Vector2(_squadX, _squadY + range * 0.85f)`.

**Verify**: Inspect `UpdateFigures`, `Fire`, and `PickFocus` in `LaneScreen.cs`.

### Step 3: Upgrade enemies, Slams, Spits, Gates, Crates, and Ults to true 2D interaction

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. `LoseSoldiers` (`769`): spawn number at `new Vector3(_squadX, _squadY + 1.6f)`.
2. `UpdateZombies` (`793-816`):
   - Spitter firing window (`793`): `p.y < 10.5f && p.y > _squadY + 1.8f`; aim `to = new Vector2(_squadX, _squadY + 0.3f);`.
   - Contact check (`807`): `p.y < _squadY + cr * 0.6f + 0.2f && p.y > _squadY - cr && Mathf.Abs(p.x - _squadX) < cr + z.Radius`.
   - Off-screen despawn (`816`): `if (p.y < DespawnY)` (NEVER `_squadY - 4`, which would despawn live zombies on screen when the player pushes forward!).
3. `UpdateBoss` (`831`) & `Slam` (`870`):
   - Aim `Slam` at `new Vector2(_squadX, _squadY)`.
   - **Critical 2D dodge fix** (`870`): replace 1D `if (Mathf.Abs(_squadX - at.x) < r)` with 2D ellipse/circle check matching the telegraph visual (`new Vector3(r * 2, r * 1.2f, 1)`):
     ```csharp
     Vector2 delta = SquadPos - at;
     float normDistSq = (delta.x / r) * (delta.x / r) + (delta.y / (r * 0.65f)) * (delta.y / (r * 0.65f));
     if (normDistSq < 1f) LoseSoldiers(Mathf.Max(3, _soldiers * 0.14f), at);
     ```
4. `UpdateSpits` (`884`):
   - **Critical 2D dodge fix**: replace 1D `if (Mathf.Abs(s.To.x - _squadX) < CrowdRadius * 0.9f)` with `if (Vector2.Distance(SquadPos, s.To) < CrowdRadius * 0.95f + 0.45f)`.
5. `UpdateCrates` (`901`): despawn at `c.T.position.y < DespawnY`.
6. `UpdateGates` (`913, 935`):
   - Trigger gate when `!g.Used && g.T.position.y <= _squadY + 0.3f && g.T.position.y >= _squadY - 0.9f` (crossing the gate in either direction triggers it once!).
   - Despawn at `g.T.position.y < DespawnY`.
7. `Firewall` (`941`): place wall at `Mathf.Min(3.0f, _squadY + 4.5f)` (or capture `_firewallY = Mathf.Clamp(_squadY + 4.5f, -3f, 6f)` when `UltType.Incendiary` is cast so the firewall stays planted on the road while the squad moves!).
8. `AirstrikeRoutine` (`966-970`) & `UltType.Ram` (`1028`):
   - Start jet tracers at `MinSquadY - 4` and bomb sweep from `Mathf.Max(MinSquadY + 1.5f, _squadY + 1.8f)` up to `14f`.
   - Start `Ram` at `x = _squadX, y = _squadY`.
9. HUD hint (`1182`): update text to `"DRAG TO MOVE  ·  SHOOT CRATES  ·  PICK YOUR GATE"`.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/LaneScreen.cs -Pattern "\bSquadY\b"` → zero matches; run Unity EditMode tests → exits 0.

## Test plan

- Unity EditMode tests and Android APK build succeed.
- Manual PlayMode / Android test on Zone 1:
  1. Drag up, down, left, right → squad moves smoothly inside road bounds without entering the bottom hero-card HUD or clipping into the Horde Alpha.
  2. Push upward to `MaxSquadY` while zombies/crates pass behind you → entities stay visible until off the bottom of the screen (`DespawnY`), never popping out prematurely.
  3. Stand under a Horde Alpha Slam or Spitter acid target and move **straight down or up** (keeping X constant) → cleanly dodges the attack with zero damage!
  4. Walk forward into a gate early → gate triggers accurately at the squad's current Y.
  5. Cast Incendiary / Ram / Airstrike from forward and rear positions → VFX and hitboxes align with `SquadPos`.

## Done criteria

- [ ] Fixed `SquadY` replaced with clamped 2D movement (`MinSquadY`..`MaxSquadY`) in `LaneScreen.cs`
- [ ] `Slam` and `UpdateSpits` use 2D distance checks so vertical dodging works
- [ ] Zombie, crate, and gate despawns use fixed `DespawnY` (screen bottom), not relative to `_squadY`
- [ ] `PickFocus`, `Fire`, `UpdateGates`, `Firewall`, `AirstrikeRoutine`, and `UltType.Ram` all honor `_squadY`
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `SquadY` is still referenced anywhere after Step 3.
- Stepping forward into a crate collides awkwardly with the crate visual (crates are shot, not walked into — confirm `UpdateCrates` never blocks or damages the squad).

## Maintenance notes

- `plans/014-mobile-multitouch-and-responsive-layout.md` will upgrade `HandleInput` to track a dedicated finger ID via `EnhancedTouch` — preserve the exact 2D clamping (`MinSquadY..MaxSquadY` + boss ceiling) added here.
- If the road scroll speed feels too slow/fast when moving vertically, consider subtle speed feedback later (e.g., visual thruster/dust), without coupling `_dist` progression speed to `_squadY` (keeping level pacing predictable).
