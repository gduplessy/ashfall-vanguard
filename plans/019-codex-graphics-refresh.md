# Plan 019: Final Art Pass — Codex graphics refresh guided by the visual asset audit

> **Executor instructions**: Follow this plan step by step. This is the final
> story in the queue and invokes the Codex CLI with its latest image-generation
> model to upgrade the game's art assets based on concrete defects found in the
> visual audit. Run every verification command and confirm visual quality
> before committing. When done, update the status row for this plan in
> `plans/README.md`.
>
> **Drift check (run first)**: Confirm `plans/011-shrink-apk-textures-and-sfx-leak.md`,
> `plans/015-android-release-signing-and-scripts.md`, and
> `plans/016-retire-dead-autobattler-and-refactor-screens.md` are `DONE` so
> `art/gen_assets.sh`, `art/process.py`, and `ArtPostprocessor.cs` reflect the
> latest pipeline and ASTC rules.

## Status

- **Priority**: P2 (Final art story at the VERY END of the queue — covers existing art audit fixes PLUS all new guns, monsters, bosses, heroes, and maps from Plans `020`–`022`)
- **Effort**: L
- **Risk**: LOW
- **Depends on**: `plans/011-shrink-apk-textures-and-sfx-leak.md`, `plans/015-android-release-signing-and-scripts.md`, `plans/016-retire-dead-autobattler-and-refactor-screens.md`, `plans/020-more-guns-and-synergies.md`, `plans/021-more-monsters-and-hazards.md`, `plans/022-more-maps-biomes-and-endless-mode.md`
- **Category**: direction
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Direct visual inspection of the PNG assets in `unity/Assets/Game/Resources/Art/` revealed that while the hero portraits, bosses, and title key art already look strong, several high-impact visual and policy defects hurt in-game clarity, polish, and Play Store compliance:

1. **Baked checkerboard artifact on `icon_flame.png`**: The top-right flame tip has a visible gray/white checkerboard halo burned into its alpha (left over from `art/source_user/icon_flame.jpg` through `key_bg.py`).
2. **Play Store / Geneva Conventions compliance risk on `hero_ilse.png`**: `hero_ilse.png` displays a prominent **Red Cross on white armband** (`gen_assets.sh:33`), which Google Play regularly flags/rejects in games.
3. **Garbled AI text & jarring outline style clash on weapon icons**: `icon_rocket.png` has garbled text (`"WARHEAD / MAIL..."`) on the warhead; the 5 user-keyed icons (`icon_pistol`, `icon_smg`, `icon_mg`, `icon_rocket`, `icon_flame`) have thick black comic/sticker borders while `icon_rifle` and all 6 buff icons (`icon_damage`, `icon_armor`, `icon_firerate`, `icon_range`, `icon_soldiers`, `icon_energy`) are painterly without heavy comic strokes; and `gen_assets.sh:49-54` still prompts for *"chunky cartoon ... toy-like proportions"* weapons.
4. **Camera-angle & facing mismatch on troops/zombies vs top-down roads**: `lane_*` maps are ~80–90° straight-down orthographic, whereas `troop_brawler`, `troop_marksman`, `troop_rig`, `zombie_*`, and `crate_*` are ~30–35° elevation — and `troop_marksman` / `troop_rig` aim strongly ~45° to the right, so `flipX` mirrors sideways trucks/snipers instead of advancing straight up the road.
5. **Dark-on-dark silhouette compression at mobile combat scale**: Troop luminance (`62–65`) matches road asphalt (`63–71`) and zombies (`70–78`), making ~100px mobile sprites blend into the ground during 120 fps chaos.
6. **Visible 20% crossfade ghosting seams & inconsistent road widths on `lane_*` maps (plus `map_bg.png` parchment borders)**: `process.py`'s `make_seamless()` blends the top 20% over the bottom 20%, creating ghosted double-exposed buildings, police barricades (`lane_07`), roofs (`lane_16`), and yellow dashes (`lane_01`); road clear width varies from ~42% (`lane_16`, `lane_07`) to ~60% (`lane_01`), causing squads to walk through parked patrol cars and buildings; `map_bg.png` has torn parchment side strips that repeat awkwardly.
7. **Inverted night-rain `_b` brightness & baked scrolling rain streaks**: `process.py`'s `brighten_night(gamma=0.62, gain=1.12)` over-lifted `_b` night maps to **lum 93–106** — noticeably *brighter* than dusk base maps (`lum 57–80`) — and static rain streaks painted on `_b` textures scroll downward at road speed.
8. **Generic cropped `app_icon.png`**: `process.py:88-96` simply crops `hero_vex.png` instead of generating a bold, readable app icon designed for small Android launcher sizes.

**Assets that ALREADY look great and should NOT be needlessly churned** (preserve unless specifically requested):
- `keyart.png` (strong epic composition, clean top sky space for title)
- `hero_vex.png`, `hero_juno.png`, `hero_brick.png`, `hero_sable.png`, `hero_ox.png` (cohesive AAA painterly portraits)
- `boss_matriarch.png`, `boss_ironhide.png`, `boss_choir.png`, `boss_leviathan.png` (strong distinct silhouettes; only optionally clean up `boss_ironhide`'s US star emblem or faint smoke alpha if desired)
- `arena_05.png`, `arena_10.png`, `arena_15.png`, `arena_20.png` (clean open battle bowls — only fix `_b` night-rain brightness/rain streaks!)

## Current state

- `art/gen_assets.sh`: runs `codex exec --skip-git-repo-check -s workspace-write ...` without pinning or selecting the latest Codex model (inherits default from `~/.codex/config.toml`).
- `art/process.py`:
  - `brighten_night(img, gamma=0.62, gain=1.12)` (`32-39`) over-brightens `_b` maps.
  - `make_seamless(img, band=0.2)` (`42-56`) ghost-blends tall edge buildings/vehicles across top/bottom.
  - `make_icon()` (`88-96`) overwrites `app_icon.png` with a crop of `hero_vex.png`.
- `art/source_user/*.jpg`: legacy source JPGs for 5 weapon icons (`icon_flame`, `icon_mg`, `icon_pistol`, `icon_rocket`, `icon_smg`).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Check Codex CLI & latest model | `codex --version` | Prints Codex CLI version, exit 0 |
| Generate selected assets | `CODEX_MODEL=<latest> bash art/gen_assets.sh <asset_keys...>` | Exit 0, all requested PNGs written to `art/raw/` |
| Process art into Unity | `python art/process.py` | Exit 0, prints resized dimensions |
| Run automated PNG quality audit | `python art/audit_assets.py` (created in Step 3) | Exit 0, zero checkerboard/opaque-corner/brightness-inversion failures |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0 |

## Scope

**In scope**:
- `art/gen_assets.sh` (add optional `-m "$CODEX_MODEL"` support so the latest Codex model is used explicitly; update prompts per Tier 1/2/3 below)
- `art/process.py` (fix `brighten_night` curve so `_b` stays moodier than dusk while keeping asphalt readable; tighten `make_seamless` band + add center-road alignment check; allow bespoke `art/raw/app_icon.png` instead of overwriting with `hero_vex` crop)
- `art/audit_assets.py` (create — automated pixel-level QA script checking dimensions, alpha corners, luminance balance across base/`_b`/`_c`, and seam discontinuity)
- Regenerated assets in `unity/Assets/Game/Resources/Art/` and `unity/Assets/Game/Icons/app_icon.png` (prioritized in Tiers below)

**Out of scope**:
- Do NOT overwrite `keyart.png` or `hero_vex`/`hero_juno`/`hero_brick`/`hero_sable`/`hero_ox` unless explicitly approved by the operator after viewing previews.
- Do NOT re-add deleted `bg_street`/`bg_highway`/`bg_plant` assets.

## Git workflow

- Branch: `advisor/019-codex-graphics-refresh`
- Commit in waves (Tier 1 critical fixes first, then Tier 2 gameplay readability, then Tier 3 map polish) so the operator can visually review diffs per tier.

## Steps

### Step 1: Verify latest Codex model and wire `CODEX_MODEL` into `art/gen_assets.sh`

1. Check installed Codex CLI (`codex --version` and `codex exec --help` for the `-m` / `--model` flag) and identify the current latest Codex model available to the operator's account.
2. In `art/gen_assets.sh`:
   - Support `CODEX_MODEL="${CODEX_MODEL:-}"` and pass `${CODEX_MODEL:+-m "$CODEX_MODEL"}` to `codex exec`.
   - Upgrade prompts to enforce consistent art direction across all regenerated assets:
     - **Art style direction (3D-like sculpted realism via Codex)**: Use **Codex** (`codex exec`) for ALL generated graphics—especially the 3D-like subjects (troops, war rig, zombies, bosses, crates, explosive barrels, turret, and weapon/buff pickups). Emphasize **sculpted 3D-render depth and volumetric lighting** ("high-end painterly 3D-rendered mobile game asset, realistic sculpted form, ambient occlusion in crevices, crisp specular metal/wetness highlights, warm sodium-orange rim light from upper right, cool teal ambient bounce light, zero flat 2D cartoon look").
     - **Tier 1 (Must-Fix Defects & Policy)**:
       - `hero_ilse`: replace `"red cross armband"` with `"teal-and-white field medic emblem armband (NO red cross symbol)"` so it complies with Geneva/Google Play policy.
       - `icon_pistol`, `icon_rifle`, `icon_smg`, `icon_mg`, `icon_rocket`, `icon_flame` (plus Tier 4's 6 new weapon icons): remove `"chunky cartoon ... toy-like proportions"` and unify ALL 12 weapon icons + 6 buff icons into ONE cohesive **3D-like sculpted painterly metal/hardware style** via Codex (matching the sculpted 3D depth of `icon_damage`, `icon_armor`, and `crate_weapon` — subtle dark rim-separation, NO thick comic black sticker outlines, NO text/letters anywhere, clean native transparent background with zero baked checkerboard!).
       - `app_icon`: add a dedicated `P[app_icon]` prompt — bold 1:1 square mobile app icon featuring Vex's silhouettes/emblem or burning skull-and-vanguard insignia against teal/sodium-orange smoke, high contrast at 48dp launcher size, no text.
     - **Tier 2 (Gameplay Readability & Perspective Alignment)**:
       - `troop_brawler`, `troop_marksman`, `troop_rig`: adjust `$BACKVIEW` to `"Sculpted 3D-rendered painterly miniature game unit, viewed from behind at a steep 50-degree high-angle top-down 3/4 view, facing STRAIGHT UP the screen (vertical axis aligned, not sideways), crisp warm amber-white shoulder/helmet rim highlight and deep ambient occlusion for instant 3D readability over dark asphalt"`.
       - `zombie_shambler`, `zombie_spitter`, `zombie_brute` (plus Tier 4's 5 new monsters): adjust `$FRONTVIEW` to `"Sculpted 3D-rendered painterly miniature game creature, viewed from the front at a steep 50-degree high-angle top-down 3/4 view, advancing STRAIGHT DOWN toward the bottom of the screen, sickly pale acid-green/bone rim highlight separating 3D form from dark asphalt"`.
       - `crate_supply`, `crate_weapon`, `prop_barrel`: steepen camera to matching ~50° 3D top-down isometric render with strong volumetric specular highlights and brighter amber/teal top-face contrast.
     - **Tier 3 (Map & Seamless Tiling Polish)**:
       - `map_bg`: remove `"aged paper"` torn border look so edges tile cleanly full-bleed into the dark map UI.
       - `lane_*` (prioritizing narrow-road / ghosted maps first: `lane_07`, `lane_16`, `lane_01`, and `_b` night variants): enforce `"EXACTLY the center 65% of image width is flat open unobstructed road with NO vehicles, barricades, or buildings intruding into the middle 65%; keep the top 15% and bottom 15% of both shoulders low-profile flat ground/curb (no tall buildings or parked vehicles crossing the top/bottom border) so vertical tiling never ghosts"`.
       - `_b` (night rain) suffix: specify `"NO falling rain streaks drawn in the texture (rain is rendered in-engine); dark wet moody blue-black asphalt with crisp sodium-orange puddle reflections"`.

**Verify**: `bash -n art/gen_assets.sh` → exit 0.

### Step 2: Fix `art/process.py` night brightness curve, seam blending, and bespoke `app_icon` handling

In `art/process.py`:
1. In `brighten_night`: tone down the lift from `(gamma=0.62, gain=1.12)` to `(gamma=0.88, gain=1.02)` (or only lift deep shadows `< 0.15` gently) so `_b` night-rain maps stay **darker and moodier** than dusk base maps (target mean lum ~55–68 instead of 93–106!).
2. In `make_seamless`: reduce default crossfade `band` from `0.2` to `0.12` (when assets obey the Step 1 border-clear rule, a narrow 12% asphalt blend is virtually invisible!).
3. In `make_icon()`: if `RAW / "app_icon.png"` exists, resize it to 512×512 directly instead of overwriting with a crop of `hero_vex.png`.

**Verify**: `python -m py_compile art/process.py` → exit 0.

### Step 3: Create automated art QA script `art/audit_assets.py`

Write a small read-only Python script `art/audit_assets.py` that inspects every PNG in `unity/Assets/Game/Resources/Art/` and `unity/Assets/Game/Icons/app_icon.png` and fails non-zero if:
- Any sprite (`troop_*`, `zombie_*`, `boss_*`, `crate_*`, `icon_*`) has opaque pixels in all 4 corners (missed background transparency) or high checkerboard variance in semi-transparent fringes.
- Any `_b` (night rain) map has higher mean luminance than its corresponding base dusk map + 5.
- Any `lane_*`/`arena_*`/`hero_*`/`keyart`/`map_bg` has unexpected transparent pixels.
- Any dead `bg_*` file reappears in `Resources/Art/`.

**Verify**: `python -m py_compile art/audit_assets.py` → exit 0.

### Step 4: Run Codex regeneration in controlled tiers and visually inspect each tier

1. **Tier 1 (8 assets — fast, highest impact)**: delete old `art/raw/{hero_ilse,icon_pistol,icon_rifle,icon_smg,icon_mg,icon_rocket,icon_flame,app_icon}.png` (and retire `art/source_user/*.jpg` once replaced cleanly), then run:
   ```bash
   CODEX_MODEL=<latest> bash art/gen_assets.sh hero_ilse icon_pistol icon_rifle icon_smg icon_mg icon_rocket icon_flame app_icon
   python art/process.py
   ```
   Visually inspect ALL 8 generated PNGs! Confirm zero Red Cross on `hero_ilse`, zero checkerboard on `icon_flame`, zero text on `icon_rocket`, cohesive painterly style across all 6 weapon icons, and crisp `app_icon`.
2. **Tier 2 (8 assets — combat readability & camera alignment)**: delete old `art/raw/{troop_brawler,troop_marksman,troop_rig,zombie_shambler,zombie_spitter,zombie_brute,crate_supply,crate_weapon}.png`, run `gen_assets.sh` + `process.py`, and visually inspect all 8 PNGs for 50° top-down alignment, vertical road facing, and silhouette pop.
3. **Tier 3 (Maps — start with `map_bg`, `lane_01`, `lane_07`, `lane_16`, and `_b` night variants; expand to remaining `lane_*`/`arena_*` once Tier 3 pilot passes visual review)**:
   - Run `gen_assets.sh` on the pilot maps + `python art/process.py` + `python art/audit_assets.py`.
   - Visually inspect seam continuity (tile top-to-bottom preview) and 65% road width clearance before regenerating the remaining lane variants.
4. **Tier 4 (New Content from Plans 020–022 — More Guns, More Monsters, More Bosses/Heroes, More Maps!)**:
   - Add prompts to `art/gen_assets.sh` (using the upgraded painterly icon / 50° top-down unit / 65%-clear-road map templates from Step 1) and generate:
     - **6 new weapon icons** (`Plan 020`): `icon_shotgun`, `icon_rail`, `icon_grenade`, `icon_arc`, `icon_minigun`, `icon_beam`
     - **5 new monsters + barrel prop** (`Plan 021`): `zombie_runner`, `zombie_bloater`, `zombie_shielder`, `zombie_howler`, `zombie_stalker`, `prop_barrel`
     - **4 new Bosses + 2 new Heroes** (`Plan 022`): `boss_frostjaw`, `boss_wyrm`, `boss_helios`, `boss_sovereign`, `hero_volt`, `hero_kestrel`
     - **New Sector 5–8 biome maps** (`Plan 022`): `lane_21`..`lane_39` (Frozen Harbor, Sunken Subway, Dead Solar, Ground Zero — start with 1 base map per new sector + 4 new boss arenas `arena_25`, `arena_30`, `arena_35`, `arena_40` first so APK size stays lean, then expand variants selectively!)
   - Run `python art/process.py` and `python art/audit_assets.py`.
5. Reimport assets in Unity (`BuildTool` / EditMode test run) and build Android APK to verify ASTC compression and APK size.

**Verify**: `python art/audit_assets.py` exits 0; Unity EditMode tests and `& .\tools\build-android.ps1 -NoInstall` exit 0.

## Test plan

- `python art/audit_assets.py` passes with zero errors across all PNGs.
- Visual side-by-side review of Tier 1, Tier 2, and Tier 3 assets before merging.
- On-device Android test across Zone 1 (`lane_01`), Zone 7 (`lane_07`), Zone 16 (`lane_16`), a Night Rain (`_b`) run, and Zone 5 (`arena_05`) confirming crisp unit-vs-asphalt silhouette separation, clean weapon icons, seamless road scrolling, and compliant `hero_ilse` portrait.

## Done criteria

- [ ] `hero_ilse.png` has no Red Cross emblem (Play Store / Geneva compliant)
- [ ] `icon_flame.png` has zero baked checkerboard artifacts; `icon_rocket.png` has zero garbled text; all 6 weapon icons share one cohesive painterly style
- [ ] Bespoke `unity/Assets/Game/Icons/app_icon.png` generated and wired
- [ ] Tier 2 troops/zombies/crates share consistent ~50° top-down vertical alignment with clear rim-light contrast against dark roads
- [ ] `lane_*` pilot & `_b` night maps pass `art/audit_assets.py` (no inverted night brightness, clean 65% road clearance, minimal seam ghosting) and `map_bg.png` has no repeating parchment edge strips
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `codex` CLI is unavailable, unauthenticated, or image-generation tool errors out repeatedly (do not silently fall back to broken images).
- Any generated weapon icon still contains text, checkerboard artifacts, or content-filter refusals — refine the prompt and regenerate only the failing key(s).
- A regenerated troop/zombie sprite has an opaque background (do not ship opaque unit sprites — either regenerate with stricter transparency instructions or key cleanly and verify with `art/audit_assets.py`).

## Maintenance notes

- Keep `art/audit_assets.py` in the repo and run it after every future `python art/process.py` pass so checkerboard halos, bright night maps, or opaque sprite corners can never regress.
- Once Tier 1–3 assets are verified in-game, consider deleting unused `art/source_user/*.jpg` if no longer referenced.
