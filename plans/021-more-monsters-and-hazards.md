# Plan 021: Double the Horde — 5 New Monster Archetypes, Mutated Elites & Explosive Barrels

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/003-arena-focus-freeze-and-coroutines.md`,
> `plans/004-lane-combat-bugs.md`, and `plans/013-lane-2d-vertical-movement.md`
> are `DONE` in `plans/README.md`.

## Status

- **Priority**: P1 (Core Fun)
- **Effort**: M
- **Risk**: MED
- **Depends on**: `plans/003-arena-focus-freeze-and-coroutines.md`, `plans/004-lane-combat-bugs.md`, `plans/013-lane-2d-vertical-movement.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Currently every wave across all 20 zones uses only 3 zombie types (`shambler`, `spitter`, `brute`). Adding **5 mechanically distinct monsters**—Sprinters, chain-exploding Bloaters, armored Riot Walkers, summoning Howlers, and leaping Stalkers—plus **Mutated Elites** (mini-bounties that drop buffs) and **Explosive Fuel Barrels** on the road transforms every wave into a dynamic tactical playground that rewards 2D movement, target prioritization, and weapon choice.

## Current state

- `unity/Assets/Game/Scripts/Sim/Defs.cs:76-78`: defines only `shambler`, `spitter`, `brute` (plus 4 bosses).
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:250-286,774-818`: `SpawnWave`, `SpawnZombie`, and `UpdateZombies` handle only `"shambler"`, `"spitter"`, `"brute"`.
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs:474-543`: `SpawnAdd`, `Spawning`, and `UpdateEnemies` spawn only `"shambler"`, `"spitter"`, `"brute"`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0 |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/Defs.cs` (add 5 new enemy `UnitDef`s: `runner`, `bloater`, `shielder`, `howler`, `stalker`)
- `unity/Assets/Game/Scripts/Runtime/Art.cs` (graceful fallback tint/sprite mapping for new monster IDs until Plan 019 generates bespoke sprites)
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (new monster behaviors, Mutated Elites, Explosive Road Barrels, wave unlock progression across zones)
- `unity/Assets/Game/Scripts/Runtime/ArenaScreen.cs` (mix new monster adds into Boss Arena waves)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (`ReportScreen` HORDE summary includes kills of all new monster types automatically via loop instead of hardcoded 3-kind `Z(...)`)

**Out of scope**:
- Bespoke PNG sprites for the 5 new monsters and explosive barrel are generated in `plans/019-codex-graphics-refresh.md`; until Plan 019 runs, each new monster uses an existing zombie sprite with a distinct tint/scale (`Art.UnitSprite` fallback) so all 5 play and look distinct right away!

## Git workflow

- Branch: `advisor/021-more-monsters-and-hazards`
- Commits:
  1. `feat(sim): add 5 new monster UnitDefs (runner, bloater, shielder, howler, stalker)`
  2. `feat(combat): implement new monster AI, Mutated Elites, and Explosive Road Barrels`

## Steps

### Step 1: Register 5 new monsters in `Defs.cs` and fallback visuals in `Art.cs`

1. In `unity/Assets/Game/Scripts/Sim/Defs.cs`:
   - `["runner"]`: `"Sprinter"`, `UnitClass.Melee`, fast glass cannon.
   - `["bloater"]`: `"Bloater"`, `UnitClass.Heavy`, swollen acid bomb (explodes on death damaging nearby zombies AND player if too close!).
   - `["shielder"]`: `"Riot Walker"`, `UnitClass.Heavy`, front armor (`60%` damage reduction vs non-piercing/non-splash/non-flame hits).
   - `["howler"]`: `"Howler"`, `UnitClass.Ranged`, hangs back and summons 2 Shamblers every 4.5 s until killed.
   - `["stalker"]`: `"Stalker"`, `UnitClass.Melee`, stops briefly to telegraph a red leap line and lunges at the squad's 2D position (dodgeable up/down/left/right!).
2. In `Art.cs`: add a helper `Art.GetWithFallback(string name, string fallback)` so `zombie_runner`..`zombie_stalker` and `prop_barrel` automatically use bespoke art once Plan 019 generates it, and cleanly fall back to tinted existing sprites (`zombie_shambler`, `zombie_spitter`, `zombie_brute`, `crate_supply`) until then.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` exits 0.

### Step 2: Implement monster behaviors & Mutated Elites in `LaneScreen.cs` and `ArenaScreen.cs`

1. In `LaneScreen.cs`:
   - Introduce monsters progressively across zones so players keep meeting new threats as they advance:
     - Zone 1+: `shambler`, `runner` (fast zigzag wave flankers)
     - Zone 2+: `spitter`, `bloater` (on death: `Explosion` + deals `1.4 * bloater.MaxHp` splash to nearby zombies within `2.4f`—enabling awesome chain-detonations!—and `LoseSoldiers(4)` if player is within `2.0f`)
     - Zone 3+: `brute`, `shielder` (front riot-armor reduces direct non-pierce/non-splash/non-flame damage by `60%` with metallic spark feedback!)
     - Zone 4+: `howler` (stops at `y = 6.5..8.5`, pulses purple ring, spawns 2 Shamblers every 4.5 s)
     - Zone 6+: `stalker` (when `y < 8.5`, telegraphs a 0.9 s leap circle on `SquadPos`, then pounces fast—dodging vertically or horizontally avoids it cleanly!)
   - **Mutated Elites**: once per lane run (mid-run wave), spawn an Elite (`1.35×` scale, glowing orange outline/aura, `3×` HP) that pops a free instant buff (`+15% DMG` or `+40 Hero Energy`) + big `"ELITE DOWN!"` floating text on death.
   - Replace hardcoded `_killsShambler`/`_killsSpitter`/`_killsBrute` counters with a `Dictionary<string, int> _killsByKind` so `ReportScreen` shows kills for every monster type!
2. In `ArenaScreen.cs`:
   - Mix `runner` (L5+), `bloater` (L5+), `shielder` (L10+), `howler` (L15+), and `stalker` (L15+) into `Spawning()` adds, implementing Bloater death-blast, Shielder armor, and Stalker pounce in `UpdateEnemies()` / `DamageEnemy()`. Use `_killsByKind` for `ReportScreen`.

**Verify**: Unity EditMode tests exit 0.

### Step 3: Add Explosive Red Fuel Barrels on the road in `LaneScreen.cs`

1. Spawn 1–2 **Explosive Barrels** alongside dense waves (`~50%` of waves, positioned amid or just ahead of zombies).
2. Low HP (`~30 * HpMult`), glowing red-orange tint + warning shimmer. When shot to 0 HP:
   - Huge `Fx.I.Explosion(pos, 2.2f, Art.Orange)`, `CameraRig.I.Shake(0.45f)`, `Sfx.I.Play("boom", 0.9f)`, and blasts EVERY zombie within `3.6f` for `350 * HpMult` damage (triggering Bloater chain reactions and massive combo spikes!).
   - Also detonates adjacent barrels within `3.6f` after a 0.12 s stagger for cinematic chain explosions!

**Verify**: Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` exit 0.

## Test plan

- `dotnet test tools/sim-tests/sim-tests.csproj` and Unity EditMode tests pass.
- Manual PlayMode / Android smoke test on Zones 1, 4, and 8:
  - Shoot a Bloater inside a pack → chain-wipes surrounding shamblers with big combo jump.
  - Shoot an Explosive Barrel → huge blast clears nearby wave and chains to adjacent barrels/bloaters.
  - Dodge a Stalker leap by moving up/down or left/right.
  - Check `ReportScreen` lists kills for all new monster kinds cleanly.

## Done criteria

- [ ] 5 new monsters (`runner`, `bloater`, `shielder`, `howler`, `stalker`) defined in `Defs.cs` and active in `LaneScreen` & `ArenaScreen`
- [ ] Bloater death explosion damages nearby zombies (chain reactions!) and punishes close melee
- [ ] Shielder reduces frontal non-pierce/non-splash/non-flame hits; Howler summons; Stalker telegraphs & pounces
- [ ] Mutated Elite spawns mid-run and drops an instant combat reward
- [ ] Explosive Fuel Barrels spawn in waves and chain-detonate zombies
- [ ] `ReportScreen` displays kills across all monster kinds via `_killsByKind`
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Bloater chain-detonation causes infinite recursion (guard `if (z.Hp <= 0) return;` BEFORE triggering death splash so two adjacent bloaters each explode strictly once!).
- `Campaign.Get` or `FormationScreen` throws `KeyNotFoundException` for any new `UnitId`.

## Maintenance notes

- `plans/019-codex-graphics-refresh.md` includes Codex prompts for `zombie_runner`, `zombie_bloater`, `zombie_shielder`, `zombie_howler`, `zombie_stalker`, and `prop_barrel`. Once generated, `Art.GetWithFallback` automatically swaps from tinted fallbacks to the bespoke sprites.
