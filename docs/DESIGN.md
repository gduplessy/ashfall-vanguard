# Ashfall Vanguard — Game Design

Original post-apocalyptic mobile action-shooter & squad tactics game for Android (portrait, 120 fps target). No names, characters, or art from any existing game.

## Core Loop
1. **Horde Map**: Pick a PvE zone along the campaign route (every 5th zone is a Boss Arena) or enter Endless Horde Mode.
2. **Prepare March (Formation)**: Assemble 3 squads (2 front, 1 back) by assigning heroes, troop types (Brawler / Marksman / War Rig), and squad counts against hostile intel.
3. **Real-Time Combat**:
   - **Lane Push (regular zones)**: Full 2D squad movement (up/down + left/right) up a scrolling highway. Auto-fire converges on threats/crates/barrels; break side-by-side **weapon choice crates** to climb 12 distinct weapons across 7 tiers; shoot & cross **math and special gates** (`+`, `-`, `x`, `FRENZY`, `SHIELD`); chain-detonate **Explosive Barrels** and **Bloaters**; build **Combo Overdrive** streaks (`25+` / `50+`); fire **Hero Ultimates** and **Airstrikes**; defeat the **Horde Alpha**.
   - **Boss Arena (every 5th zone)**: Direct real-time 2D squad control — drag squads to dodge telegraphed slams, charges, screams, quakes, frost barrages, burrows, and laser sweeps; drag onto targets to focus-fire; open supply drops mid-fight.
4. **Battle Report & Meta Progression**: Review survivors, wounded, permanent dead, kills by monster archetype, and MVP. Earn troops, hero XP, and Scrap for permanent Armory upgrades. Wounded troops heal between battles.

## Troops & Counter Triangle
| Type | Class | Beats (+25% dmg) | Role |
|---|---|---|---|
| Brawler | Melee | Ranged | High-armor frontliner |
| Marksman | Ranged | Heavy | Long-range high-DPS gunner |
| War Rig | Heavy | Melee | Armored splash artillery |

## Arsenal (12 Weapons across 7 Tiers)
- **T0**: Pistol
- **T1**: Rifle / Trench Shotgun (5-pellet cone + knockback)
- **T2**: SMG / Rail Carbine (high-velocity 4-pierce slug)
- **T3**: Machine Gun (1-pierce) / Grenade Launcher (arcing splash clusters)
- **T4**: Rocket Launcher (heavy splash) / Arc Coil (3-target chain lightning)
- **T5**: Flamethrower (wide close cone) / Rotary Minigun (spin-up up to 1.8x ROF)
- **T6 (Apex)**: Plasma Beam (continuous piercing column)

## Horde & Bosses
- **8 Monster Archetypes**: Shambler, Sprinter (zigzag flanker), Spitter (acid lob), Bloater (chain-explodes on death), Brute, Riot Walker (frontal armor vs non-pierce/non-splash), Howler (summons Shamblers), Stalker (telegraphed 2D leap) + mid-run **Mutated Elites** and **Explosive Fuel Barrels**.
- **Bosses**: Bloat Matriarch, Ironhide, The Choir, Leviathan (plus Sectors 5–8 bosses in Plan 022).

## Presentation & Target Hardware
- Unity 6 URP 2D, 3D-like sculpted painterly sprites + top-down scrolling roads & open boss arenas.
- Post-processing: Bloom, ACES Tonemapping, Color Grading (teal shadows / sodium-orange highlights), Vignette.
- Target: Pixel 11 Pro at 120 fps, Vulkan, native resolution, MSAA off (2D), unlit sprites with additive glow lighting (Tensor G5/PowerVR workaround) and LDR color grading.

## History (v1)
v1 prototyped a turn-based round auto-battler (`BattleScreen` / `SquadView` / `BattleSim`). Live gameplay replaced it with real-time `LaneScreen` and `ArenaScreen` while keeping `Ashfall.Sim` pure C# for campaign, progression, and combat tuning.
