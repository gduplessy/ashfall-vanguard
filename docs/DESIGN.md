# Ashfall Vanguard — Combat Design (v1)

Original post-apocalyptic auto-battler. Genre mechanics only (formation → march → round-based auto-resolve → report). No names, characters, or art from any existing game.

## Core loop (v1)
1. Pick a PvE target on the Horde Map (levels 1–20; boss every 5th).
2. Build a march in the Formation screen: 3 squads (2 front, 1 back), each = 1 hero + 1 troop type + count.
3. Battle plays out as an animated auto-battle. Heroes charge energy; player taps hero portraits to fire ultimates (Auto toggle available).
4. Battle report: kills, wounded, dead, per-squad damage, MVP.
5. Rewards: troops recruited, hero XP. Wounded auto-heal before the next fight; dead are lost.

## Troops
| Type | Role | Beats (x1.25 dmg) | Row |
|---|---|---|---|
| Brawler | melee shock | Marksman | front |
| Marksman | ranged | Rig | back preferred |
| Rig | armored vehicle | Brawler | front |

Tiers T1–T5. Stats per unit (T1 base, ×1.35 per tier): ATK, DEF, HP, LETH.

| Type | ATK | DEF | HP | LETH |
|---|---|---|---|---|
| Brawler | 10 | 12 | 30 | 2 |
| Marksman | 14 | 6 | 20 | 4 |
| Rig | 12 | 16 | 45 | 3 |

## Zombies (PvE)
- Shambler (melee swarm), Spitter (ranged), Brute (heavy). Same counter triangle as Brawler/Marksman/Rig.
- Bosses (L5/10/15/20): Bloat Matriarch, Ironhide, The Choir, Leviathan — each a single huge-HP unit with a telegraphed special.

## Resolution (per round, simultaneous, max 30 rounds)
- Targeting: front squads are hit first; back row is hit only when front row is empty (Spitter/Marksman-type ranged attackers can hit back row at 50% weight).
- `dmg = alive × ATK × counter × buffs × (ATK / (ATK + targetDEF)) × fatigue`, fatigue = `1 − 0.01·round`.
- `losses = dmg / targetHP`. Of losses, `deadShare = clamp(0.2 + LETH/(LETH+targetDEF)·0.5, 0.2, 0.7)`; rest are wounded. Zombies have no wounded.
- Battle ends when one side has 0 alive or round 30 (defender wins ties).
- Deterministic given a seed (±5% per-round variance from seeded RNG) → testable and replayable.

## Heroes
- Each hero: passive (applies to own squad) + ultimate (energy 0–100; +20/round, +5 per hit taken).
- v1 roster (6): Vex "Rust" Marlow (Brawler, Warcry: +40% ATK 3 rounds), Juno Kade (Marksman, Overwatch: 3× volley now), Brick Halvorsen (Rig, Ram: stun target 1 round + dmg), Dr. Ilse Varga (any, Triage: revive 30% of this battle's wounded), Sable (Marksman, Incendiary: DoT 3 rounds), Ox (Brawler, Bulwark: −50% dmg taken 2 rounds).
- Ultimates apply at the start of the next round.

## Presentation
- Unity 6 URP 2D, isometric 2.5D battlefield, HD Codex-generated sprites.
- Each squad = cluster of 6–14 representative sprites, thinned as troop count drops.
- Procedural animation (idle bob, advance, attack lunge/recoil, hit flash, death fade) + VFX (muzzle flash, tracers, blood, explosions, floating numbers, camera shake, hit-stop on ults).
- Post: bloom, color grading (teal shadows / sodium-orange highlights), vignette. 2D lights.
- Target: Pixel 11 Pro at 120 fps, Vulkan, native resolution, MSAA off (2D), max quality tier.
