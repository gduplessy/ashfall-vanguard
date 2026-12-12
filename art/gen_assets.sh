#!/usr/bin/env bash
# Generates game art via Codex image generation. Usage: bash art/gen_assets.sh [name...]
# Skips assets that already exist. Runs 4 in parallel.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="art/raw"
mkdir -p "$ROOT/$OUT" "$ROOT/art/logs"

STYLE="Style: high-end painterly realism, premium AAA mobile strategy game art, crisp readable silhouette, warm sodium-orange rim light from upper right, cool teal ambient shadows, gritty post-apocalyptic, highly detailed textures. No text, no watermark, no UI."
SPRITE="Transparent background, single subject centered with generous padding, full body fully in frame, no ground, no cast shadow, no background."
BACKVIEW="Viewed from behind at a 3/4 isometric angle (camera above and behind, about 35 degree elevation), facing up and away from the camera into the distance."
FRONTVIEW="Viewed from the front at a 3/4 isometric angle (camera above, about 35 degree elevation), advancing toward the camera, slightly down-left."

declare -A P
# Player troops (seen from behind, marching up the screen)
P[troop_brawler]="Video game unit sprite. $SPRITE A post-apocalyptic melee survivor fighter, muscular, scavenged riveted scrap-metal shoulder armor over a torn leather jacket, gas mask hanging at neck, wielding a sledgehammer with welded rebar. $BACKVIEW Mid-stride. $STYLE"
P[troop_marksman]="Video game unit sprite. $SPRITE A post-apocalyptic ranged survivor marksman in a hooded olive duster coat with patched kevlar plates, scoped bolt-action rifle shouldered and aiming forward, ammo bandolier, goggles on hood. $BACKVIEW Kneeling aim stance. $STYLE"
P[troop_rig]="Video game vehicle sprite. $SPRITE A post-apocalyptic armored war rig: a heavy pickup truck welded with scrap armor plates, spiked ram plow on front, roof-mounted heavy machine gun with gunner shield, rusted orange and gunmetal paint with hazard stripes. $BACKVIEW Driving forward. $STYLE"
# Zombies (seen from front, advancing down the screen)
P[zombie_shambler]="Video game enemy sprite. $SPRITE A rotting shambling zombie in torn office clothes, grey-green mottled skin, exposed ribs, arms reaching forward, glowing pale yellow eyes. $FRONTVIEW Lurching. $STYLE"
P[zombie_spitter]="Video game enemy sprite. $SPRITE A mutated spitter zombie with a swollen bioluminescent acid-green throat sac, elongated jaw dripping glowing acid, hunched thin body with pustules. $FRONTVIEW Rearing back to spit. $STYLE"
P[zombie_brute]="Video game enemy sprite. $SPRITE A hulking brute zombie mutant three times human size, overgrown asymmetrical muscle, one arm a massive bone club, broken riot-police armor fused into its flesh. $FRONTVIEW Stomping. $STYLE"
# Bosses
P[boss_matriarch]="Video game boss sprite. $SPRITE The Bloat Matriarch: an enormous bloated zombie mother mass, translucent belly glowing toxic green with silhouettes of crawling spawn inside, many grasping arms, crown of rebar and wires. $FRONTVIEW Menacing. $STYLE"
P[boss_ironhide]="Video game boss sprite. $SPRITE Ironhide: a gigantic armored zombie juggernaut whose body has fused with a wrecked tank's armor plates and treads, glowing orange furnace core in its chest, smoke venting from back. $FRONTVIEW Charging. $STYLE"
P[boss_choir]="Video game boss sprite. $SPRITE The Choir: a towering horror made of many fused zombie bodies, multiple screaming mouths in a vertical column, long spindly limbs, eerie violet bioluminescence pulsing from its mouths. $FRONTVIEW Screaming. $STYLE"
P[boss_leviathan]="Video game boss sprite. $SPRITE Leviathan: a colossal worm-like mutant bursting upward from cracked asphalt, ring of jagged teeth, armored chitin segments with embedded car wrecks and debris, glowing red throat. $FRONTVIEW Rearing up. $STYLE"
# Hero portraits (square bust portraits)
PORTRAIT="Square character portrait, head and shoulders bust, three-quarter view, dramatic cinematic lighting, dark smoky ember-lit background vignette. $STYLE"
P[hero_vex]="$PORTRAIT Vex 'Rust' Marlow: a fierce woman in her 30s, shaved sides with a red mohawk, scar across the lips, rusted scrap-metal pauldron, war paint, confident grin. Melee brawler leader."
P[hero_juno]="$PORTRAIT Juno Kade: a calm, focused sniper, young woman with dark braided hair under a hood, one eye behind a monocular rangefinder, cloth scarf over the neck, rifle strap across chest."
P[hero_brick]="$PORTRAIT Brick Halvorsen: a huge bearded Nordic mechanic in his 50s, welding goggles on forehead, grease-stained face, heavy leather apron over armored overalls, cigar in mouth."
P[hero_ilse]="$PORTRAIT Dr. Ilse Varga: a sharp-featured field medic in her 40s, silver-streaked hair tied back, cracked surgical mask lowered, blood-flecked white coat over tactical vest, teal-and-white field medic emblem armband (no red cross symbol)."
P[hero_sable]="$PORTRAIT Sable: a mysterious androgynous pyromaniac marksman, burn scars on one cheek, black respirator half-mask, slicked-back hair, flames reflected in their eyes, incendiary rounds on a bandolier."
P[hero_ox]="$PORTRAIT Ox: a massive gentle-faced giant of a man, shaved head, tribal scar tattoos, holding a door-sized riot shield made of a car door, chain mail of bottle caps."
# Key art / UI
P[keyart]="Vertical 9:19 game title key art. A small squad of post-apocalyptic survivors (a sledgehammer brawler woman with a red mohawk, a hooded sniper, and an armored war rig behind them) standing on a rubble hill facing a massive zombie horde in a burning ruined city at sunset, epic scale, volumetric god rays and smoke, empty sky space at the top third for a logo. $STYLE"
P[map_bg]="Vertical 9:19 top-down illustrated tactical map of a ruined post-apocalyptic city region, roads, rivers, collapsed districts, toxic zones in green, fire zones in orange, aged paper and holographic HUD hybrid look, no text, no labels. $STYLE"

# Lane-mode props and pickup icons
ICON="Game pickup icon, $SPRITE Single object, bold readable silhouette at small size, slight 3/4 angle, glossy highlights, thick dark outline. $STYLE"
P[crate_supply]="Video game prop sprite. $SPRITE A battered wooden military supply crate with metal corner brackets, stenciled markings (no readable text), rope handles, viewed from a 3/4 top-down isometric angle. $STYLE"
P[crate_weapon]="Video game prop sprite. $SPRITE A heavy olive-green steel weapons case with yellow hazard stripes, glowing orange status light, reinforced latches, viewed from a 3/4 top-down isometric angle. $STYLE"
P[icon_pistol]="$ICON Battle-worn tactical sidearm pistol, brushed gunmetal and orange accents."
P[icon_rifle]="$ICON A battle-worn assault rifle with taped grip."
P[icon_smg]="$ICON Compact tactical submachine gun with extended magazine and riveted receiver."
P[icon_mg]="$ICON Heavy belt-fed squad machine gun with perforated barrel shroud and ammo box."
P[icon_rocket]="$ICON Olive-drab steel rocket launcher tube with a warhead tip (no text or lettering)."
P[icon_flame]="$ICON Industrial flamethrower nozzle with brass pressure tank and glowing orange pilot flame."
P[icon_firerate]="$ICON A cluster of three brass bullets with motion streaks, symbolizing fire rate."
P[icon_damage]="$ICON A glowing red-hot bullet with sparks, symbolizing damage."
P[icon_armor]="$ICON A dented steel riot shield with rivets, symbolizing armor."
P[icon_range]="$ICON A rifle scope crosshair lens, symbolizing range."
P[icon_soldiers]="$ICON A group of three survivor helmets stacked, symbolizing more soldiers."
P[icon_energy]="$ICON A glowing orange lightning bolt battery cell, symbolizing hero energy."

# Per-stage lane and arena maps
LANE="Top-down orthographic game level background: camera looking STRAIGHT DOWN at 90 degrees, no perspective, no horizon, no sky. Portrait 2:3. A perfectly straight road runs vertically through the exact center of the image from the bottom edge to the top edge, occupying the middle 70 percent of the width with a constant width; the road center is clear and walkable, debris only on the shoulders. The scene continues identically off the top and bottom edges so the image can tile vertically. Grounded, believable real-world scale and layout. Dusk lighting with warm sodium-orange highlights and cool teal shadows. High-end painterly realism, premium AAA mobile game art, highly detailed. No text, no signs with words, no UI, no people, no characters, no zombies, no creatures."
ARENA="Top-down orthographic boss arena game background: camera looking STRAIGHT DOWN at 90 degrees, no perspective, no horizon, no sky. Portrait 2:3. A large open, mostly flat battle area fills the middle of the image so squads can maneuver; obstacles only near the edges. The bottom edge is the entry path where survivors arrive. Grounded, believable real-world scale. Dusk lighting with warm sodium-orange highlights and cool teal shadows. High-end painterly realism, premium AAA mobile game art, highly detailed. No text, no UI, no people, no characters, no monsters or creatures."

STAGE_KEYS=(
  lane_01 lane_02 lane_03 lane_04
  lane_06 lane_07 lane_08 lane_09
  lane_11 lane_12 lane_13 lane_14
  lane_16 lane_17 lane_18 lane_19
  arena_05 arena_10 arena_15 arena_20
)

P[lane_01]="$LANE Setting: a desert highway gas station outpost: cracked two-lane asphalt, an abandoned gas station canopy and pumps on one shoulder, sandbag barricades, oil stains, tumbleweeds and dry scrub on the edges."
P[lane_02]="$LANE Setting: a road running through a gutted shopping mall concourse: shattered glass storefronts lining both sides, toppled kiosks, fallen signs, broken skylight debris and scattered shopping carts on the edges."
P[lane_03]="$LANE Setting: Route 9 highway pileup: a four-lane interstate with dashed lane markings, wrecked and burned cars shoved to both shoulders, concrete median barriers, scattered luggage and tire marks."
P[lane_04]="$LANE Setting: a flooded underpass: a road under a concrete overpass with shallow murky water pooling on the asphalt, graffiti-covered concrete walls on both sides, drainage grates, floating debris near the walls."
P[lane_06]="$LANE Setting: a rail yard: a service road running beside parallel railway tracks, rusted boxcars and container stacks on both sides, gravel ballast, signal posts and switch levers."
P[lane_07]="$LANE Setting: a city street past an old police precinct: police barricades and abandoned patrol cars on the curbs, an overturned riot van at the edge, scattered evidence boxes and paper, brick buildings on both sides."
P[lane_08]="$LANE Setting: a street through brutalist housing blocks: cinder-block apartment towers on both sides with collapsed balconies, burned dumpsters, chain-link fences, rubble piles at the curbs."
P[lane_09]="$LANE Setting: a mountain road approaching a tunnel gate: an asphalt road between steep rock cliffs, a military checkpoint gate with spikes pushed open, floodlights, razor wire along the edges."
P[lane_11]="$LANE Setting: a road through a chemical plant: pipes and storage tanks on both sides, leaking green-glowing puddles near the edges, hazard-striped barriers, toxic barrels."
P[lane_12]="$LANE Setting: a hilltop road to a radio tower: a winding-free straight access road, the steel lattice base of a radio tower and a generator shack at one side, power cables, dead pine trees."
P[lane_13]="$LANE Setting: a burnt suburban street: charred houses and blackened lawns on both sides, burned-out minivans in driveways, smoldering embers, broken picket fences, ash on the asphalt."
P[lane_14]="$LANE Setting: a road through stadium ruins: a parking-lot access road beside a collapsed stadium wall, toppled floodlight towers, rows of ruined seats visible at one side, ticket booths."
P[lane_16]="$LANE Setting: a road along the top of a dam spillway: concrete dam crest road with railings on both sides, rushing water visible far below at one edge, control houses, cracked concrete."
P[lane_17]="$LANE Setting: a road along a quarantine wall: a tall concrete quarantine barrier with watchtowers on one side, containment tents and biohazard signs on the other, barbed wire, abandoned checkpoints."
P[lane_18]="$LANE Setting: an airfield taxiway: a wide concrete taxiway with yellow center line and edge lights, a crashed cargo plane wing and wreckage on one side, hangars and fuel trucks on the edges."
P[lane_19]="$LANE Setting: a road through a sinkhole district: cracked collapsing asphalt with deep crevasses at the edges, buildings tilting into sinkholes on both sides, exposed pipes and rebar."
P[arena_05]="$ARENA Setting (Brood Nest): a ruined city square overrun by an organic hive: pulsing fleshy egg sacs and slime-covered growths; the boss lair at the top is a huge nest of bone, webbing and egg clusters."
P[arena_10]="$ARENA Setting (Iron Graveyard): a scrapyard of crushed cars and rusted machinery; the boss lair at the top is a towering heap of mangled vehicles and a crane."
P[arena_15]="$ARENA Setting (Cathedral of Teeth): the plaza and broken nave of a ruined gothic cathedral; the boss lair at the top is a grotesque altar of teeth and bone under shattered stained glass."
P[arena_20]="$ARENA Setting (The Maw): a cratered wasteland at the edge of a colossal glowing chasm; the boss lair at the top is the chasm lip with jagged rock and molten orange light below."

NIGHT_VAR="Variation: a different stretch of the same location with a different arrangement of props and wreckage; deep night with wet reflective surfaces, puddles, scattered fires and flickering emergency lights providing warm pools of light against cold blue darkness, NO falling rain streaks drawn in the texture."
DAWN_VAR="Variation: a different stretch of the same location with a different arrangement of props and wreckage; early dawn with low drifting fog and falling ash, pale cold light with soft pink-orange sunrise glow, long soft shadows."
for k in "${STAGE_KEYS[@]}"; do
  P["${k}_b"]="${P[$k]} $NIGHT_VAR"
  P["${k}_c"]="${P[$k]} $DAWN_VAR"
done

gen() {
  local name="$1"; local file="$OUT/$name.png"
  if [[ -f "$ROOT/$file" ]]; then echo "skip $name"; return 0; fi
  echo "gen  $name"
  local model_args=()
  if [[ -n "${CODEX_MODEL:-}" ]]; then model_args=(-m "$CODEX_MODEL"); fi
  ( cd "$ROOT" && timeout 900 codex exec "${model_args[@]}" --skip-git-repo-check -s workspace-write -C "$(pwd -W)" \
    "Use your image generation tool to create ONE image and save it as a PNG at $file (overwrite if present). Do not create any other files. Image prompt: ${P[$name]} After saving, print the path and pixel dimensions." \
    > "art/logs/$name.log" 2>&1 )
  if [[ -f "$ROOT/$file" ]]; then echo "done $name"; return 0; else echo "FAIL $name" >&2; return 1; fi
}

names=("$@"); [[ ${#names[@]} -eq 0 ]] && names=("${!P[@]}")
for n in "${names[@]}"; do
  if [[ -z "${P[$n]+x}" ]]; then
    echo "ERROR: unknown asset key '$n'" >&2
    exit 1
  fi
done

pids=()
running=0
failed=0
for n in "${names[@]}"; do
  gen "$n" &
  pids+=($!)
  running=$((running+1))
  if (( running >= 4 )); then
    if ! wait -n; then failed=$((failed+1)); fi
    running=$((running-1))
  fi
done
for pid in "${pids[@]}"; do
  if ! wait "$pid"; then failed=$((failed+1)); fi
done
if (( failed > 0 )); then
  echo "FAILED: $failed asset(s)" >&2
  exit 1
fi
echo "ALL DONE"
