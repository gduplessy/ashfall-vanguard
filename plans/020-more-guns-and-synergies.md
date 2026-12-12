# Plan 020: Double the Arsenal — 12 Distinct Weapons, Choice Crates, Special Gates & Combo Overdrive

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/004-lane-combat-bugs.md` and
> `plans/013-lane-2d-vertical-movement.md` are `DONE` in `plans/README.md`
> before editing `LaneScreen.cs`.

## Status

- **Priority**: P1 (Core Fun)
- **Effort**: M
- **Risk**: MED
- **Depends on**: `plans/004-lane-combat-bugs.md`, `plans/013-lane-2d-vertical-movement.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Right now `LaneScreen.cs` has 6 weapons (Pistol, Rifle, SMG, Machine Gun, Rocket Launcher, Flamethrower), and 4 of them are straight bullet streams differing mostly in ROF/speed. Expanding to **12 mechanically distinct weapons** (spread shotgun, piercing railgun, arcing grenade launcher, chain-lightning arc coil, spinning-up minigun, sweeping plasma beam) plus **side-by-side weapon choice crates**, **special modifier gates**, and **Combo Overdrive** makes every single lane run feel wildly different and exciting to replay.

## Current state

- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:26-39`:
  ```csharp
  public struct Weapon
  {
      public string Name, Icon; public float Dps, Speed, Range, Splash, Shots; public int Pierce; public Color Col; public bool Flame;
  }
  public static readonly Weapon[] Weapons = { Pistol, Rifle, SMG, Machine Gun, Rocket Launcher, Flamethrower };
  ```
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:288-299`: `SpawnCrateRow(int L, bool weapon)` spawns only 1 weapon crate that increments `_weapon++`.
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:333-349`: `SpawnGate(int L)` spawns only `+`, `-`, `x` soldier gates.
- `unity/Assets/Game/Scripts/Runtime/Combo.cs:19-25`: tracks `SPREE` (10), `RAMPAGE` (25), `MASSACRE` (50), `APOCALYPSE` (100), scaling only hero energy / airstrike charge (`Mult`), with no combat firepower overdrive.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (12 weapons with distinct firing behaviors, choice weapon crates, special gates, Overdrive multiplier)
- `unity/Assets/Game/Scripts/Runtime/Combo.cs` (expose `IsOverdrive => Count >= 25` and `OverdriveMult` for fire-rate/damage rush + visual pulse)
- `unity/Assets/Game/Scripts/Runtime/Fx.cs` (add lightweight `LightningArc(Vector2 from, Vector2 to, Color c)` and `Beam(Vector2 from, float height, float width, Color c)` using the existing sprite/particle pool)
- `unity/Assets/Game/Scripts/Runtime/Sfx.cs` (add procedural SFX clips for `"shotgun"`, `"arc"`, `"laser"` matching existing `Make(...)` pattern)

**Out of scope**:
- New PNG icon art for the 6 new weapons is generated in `plans/019-codex-graphics-refresh.md`; until Plan 019 runs, fall back cleanly to existing weapon icons (`Art.Get(w.Icon) ?? Art.Get(w.FallbackIcon)`) so every new weapon works and renders cleanly immediately!

## Git workflow

- Branch: `advisor/020-more-guns-and-synergies`
- Commits:
  1. `feat(weapons): expand LaneScreen to 12 mechanically distinct weapons with Fx/Sfx`
  2. `feat(lane): add weapon choice crates, special gates, and Combo Overdrive`

## Steps

### Step 1: Add `WeaponMode` enum and 6 new weapons (12 total)

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
1. Add `public enum WeaponMode { Standard, Shotgun, Rail, Grenade, Arc, Flame, Minigun, Beam }` and fields `Mode`, `Pellets`, `SpreadDeg`, `ChainCount`, `FallbackIcon` to `Weapon`.
2. Define 12 weapons arranged into 6 power tiers (2 archetypes per tier so Choice Crates let players pick their build!):
   - Tier 0 (Start): **Pistol** (`Standard`)
   - Tier 1: **Rifle** (`Standard`, crisp range) OR **Trench Shotgun** (`Shotgun`, 5-pellet cone, high close DPS, knocks zombies back slightly)
   - Tier 2: **SMG** (`Standard`, rapid) OR **Rail Carbine** (`Rail`, high-velocity blue-white slug, `Pierce = 4`, shreds lines)
   - Tier 3: **Machine Gun** (`Standard`, `Pierce = 1`) OR **Grenade Launcher** (`Grenade`, lobs arcing clusters via `Fx.I.Lob` that explode on landing with `Splash = 2.1f`)
   - Tier 4: **Rocket Launcher** (`Standard`, `Splash = 2.2f`) OR **Arc Coil** (`Arc`, zaps focus target and chains teal lightning to 3 nearby zombies via `Fx.I.LightningArc`)
   - Tier 5: **Flamethrower** (`Flame`, wide close cone) OR **Rotary Minigun** (`Minigun`, ramps fire rate up to `1.8×` while zombies are in range!)
   - Tier 6 (Apex drop late in run / Elite drop): **Plasma Beam** (`Beam`, continuous piercing amber-white energy column scorching straight up the lane!)
3. Implement each `WeaponMode` cleanly inside `Fire(float dt)` and `UpdateBullets(float dt)`, adding `Fx.I.LightningArc` and `Fx.I.Beam` in `Fx.cs` and `"shotgun"`, `"arc"`, `"laser"` procedural sounds in `Sfx.cs`.
4. Ensure icon lookup uses `Art.Get(w.Icon) ?? Art.Get(w.FallbackIcon)` so zero null-sprite errors happen before Plan 019 generates bespoke icons (`icon_shotgun`, `icon_rail`, `icon_grenade`, `icon_arc`, `icon_minigun`, `icon_beam`).

**Verify**: Unity EditMode tests compile and pass (`exit 0`).

### Step 2: Add Weapon Choice Crates & Special Gates

1. In `LaneScreen.SpawnCrateRow(int L, bool weapon)`:
   - When `weapon == true`, spawn **2 side-by-side weapon crates** offering the two archetypes of the next weapon tier (e.g., left = Trench Shotgun, right = Rail Carbine; or next-tier pair), each showing its weapon icon and short name label on the crate! Breaking one grants that exact weapon (store `int WeaponIndex` on `Crate`); if the player has enough DPS to break both, the second converts into `+20% DAMAGE` so high DPS is still rewarded!
2. In `LaneScreen.SpawnGate(int L)`:
   - Add 2 rare positive special gate types (`~20%` chance on one side):
     - **FRENZY** (`Op = 'F'`): `+45%` fire rate for 8 seconds (gold gate)
     - **SHIELD** (`Op = 'S'`): grants 4 seconds of Bulwark shield (cyan gate)
   - Keep existing `+`, `-`, `x` math gates as the core mechanic.

**Verify**: Inspect `SpawnCrateRow`, `SpawnGate`, `RefreshHalf`, and `UpdateGates` in `LaneScreen.cs`.

### Step 3: Wire Combo Overdrive (`RAMPAGE` 25+ streak)

1. In `unity/Assets/Game/Scripts/Runtime/Combo.cs`:
   - Add `public bool Overdrive => Count >= 25;` and `public float FireRateBonus => Count >= 50 ? 1.35f : Count >= 25 ? 1.20f : 1f;`.
   - When `Count == 25` or `Count == 50` is crossed, trigger a brief HUD banner/pop (`"OVERDRIVE! +20% ROF"` / `"MASSACRE! +35% ROF"`).
2. In `LaneScreen.Fire(float dt)`: multiply `fr` by `_combo?.FireRateBonus ?? 1f`.
3. Update HUD weapon tier pips (`LaneScreen.cs:1130`) to display current weapon tier (0–6) cleanly without overflowing the 520px weapon panel.

**Verify**: Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` both exit 0.

## Test plan

- Unity EditMode tests and Android APK build pass.
- Manual PlayMode / Android smoke test on Zone 1 & Zone 8:
  - Shoot left vs right weapon choice crates → verify Shotgun spread, Rail pierce, Grenade lob+splash, Arc chain lightning, Minigun spin-up, and Plasma Beam all fire, deal damage, play distinct SFX, and display clean icons/names.
  - Hit 25+ combo → verify Overdrive fire-rate boost kicks in cleanly.

## Done criteria

- [ ] 12 distinct weapons across 7 `WeaponMode` behaviors implemented with fallback icons
- [ ] Weapon rows spawn 2 side-by-side archetype choice crates
- [ ] Special `FRENZY` / `SHIELD` gates spawn occasionally alongside `+`/`-`/`x` gates
- [ ] Combo Overdrive (25+ / 50+ streak) boosts fire rate in live combat
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `Art.Get(w.Icon)` logs missing-sprite warnings for new weapons (add a `bool silent = false` parameter or check `FallbackIcon` cleanly before Plan 019 creates the new icon PNGs).
- Minigun or Shotgun bullets overwhelm the bullet pool (ensure Plan 004's pool scaling handles high-pellet volleys without dropping DPS).

## Maintenance notes

- `plans/019-codex-graphics-refresh.md` includes prompts for the 6 new weapon icons (`icon_shotgun`, `icon_rail`, `icon_grenade`, `icon_arc`, `icon_minigun`, `icon_beam`). Once generated, they light up automatically via `w.Icon`.
