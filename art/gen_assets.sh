#!/usr/bin/env bash
# Generates game art via Codex image generation. Usage: bash art/gen_assets.sh [name...]
# Skips assets that already exist. Runs 4 in parallel.
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="art/raw"
mkdir -p "$ROOT/$OUT" "$ROOT/art/logs"

CODEX_MODEL="${CODEX_MODEL:-gpt-6.3-astra}"
if [[ -z "${CODEX_BIN:-}" ]]; then
  app_dir="$(powershell.exe -NoProfile -Command '(Get-AppxPackage OpenAI.Codex | Select-Object -First 1 -ExpandProperty InstallLocation)' 2>/dev/null | tr -d '\r' || true)"
  if [[ -n "$app_dir" ]]; then
    app_codex="$(cygpath -u "$app_dir/app/resources/codex.exe" 2>/dev/null || echo "$app_dir/app/resources/codex.exe")"
    if [[ -f "$app_codex" ]]; then CODEX_BIN="$app_codex"; fi
  fi
  CODEX_BIN="${CODEX_BIN:-codex}"
fi

STYLE="Style: high-end painterly 3D-rendered mobile game asset, realistic sculpted 3D form, deep ambient occlusion in crevices, crisp specular metal and wetness highlights, warm sodium-orange rim light from upper right, cool teal ambient bounce light, gritty post-apocalyptic, zero flat 2D cartoon look. No text, no letters, no numbers, no watermark, no UI."
SPRITE="Native transparent RGBA background (zero baked checkerboard pattern, zero grey backdrop), single subject centered with generous padding, full body fully in frame, no ground, no cast shadow, no background."
BACKVIEW="Sculpted 3D-rendered painterly miniature game unit, viewed from behind at a steep 50-degree high-angle top-down 3/4 view, facing STRAIGHT UP the screen (vertical axis aligned, not sideways), crisp warm amber-white shoulder and helmet rim highlight with deep ambient occlusion for instant 3D readability over dark asphalt."
FRONTVIEW="Sculpted 3D-rendered painterly miniature game creature, viewed from the front at a steep 50-degree high-angle top-down 3/4 view, advancing STRAIGHT DOWN toward the bottom of the screen, sickly pale acid-green and bone rim highlight separating sculpted 3D form from dark asphalt."

declare -A P
# Player troops (seen from behind, marching straight up the road)
P[troop_brawler]="Video game unit sprite. $SPRITE A post-apocalyptic melee survivor fighter, muscular, scavenged riveted steel shoulder armor over dark leather jacket, gas mask hanging at neck, wielding a heavy sledgehammer with welded rebar. $BACKVIEW Mid-stride advancing straight up. $STYLE"
P[troop_marksman]="Video game unit sprite. $SPRITE A post-apocalyptic ranged survivor marksman in a hooded olive-drab duster coat with riveted kevlar shoulder plates, scoped bolt-action rifle shouldered and aimed STRAIGHT UP forward, brass ammo bandolier, amber goggles on hood. $BACKVIEW Focused aim stance facing straight up. $STYLE"
P[troop_rig]="Video game vehicle sprite. $SPRITE A post-apocalyptic armored war rig: a heavy tactical pickup truck welded with angled steel armor plates, spiked ram plow at front, roof-mounted heavy machine gun turret with gunner shield, weathered gunmetal and sodium-orange hazard stripes. $BACKVIEW Aligned straight vertically driving straight up the road. $STYLE"

# Original zombies (seen from front, advancing straight down the road)
P[zombie_shambler]="Video game enemy sprite. $SPRITE A rotting shambling zombie in torn office clothes, grey-green mottled skin, exposed ribs, arms reaching forward, glowing pale yellow eyes. $FRONTVIEW Lurching straight down. $STYLE"
P[zombie_spitter]="Video game enemy sprite. $SPRITE A mutated spitter zombie with a swollen bioluminescent acid-green throat sac, elongated jaw dripping glowing acid, hunched sinewy body with glowing pustules. $FRONTVIEW Rearing back facing straight down. $STYLE"
P[zombie_brute]="Video game enemy sprite. $SPRITE A hulking brute zombie mutant three times human size, overgrown asymmetrical muscle, one arm a massive bone club, broken riot-police armor fused into its flesh. $FRONTVIEW Stomping straight down. $STYLE"

# New Tier 4 monsters (Plan 021)
P[zombie_runner]="Video game enemy sprite. $SPRITE A gaunt feral sprinter zombie in shredded athletic hoodie, wiry exposed tendons, blood-streaked hands, glowing fiery amber eyes, leaning low in a ferocious sprint. $FRONTVIEW Sprinting straight down. $STYLE"
P[zombie_bloater]="Video game enemy sprite. $SPRITE A grotesquely swollen bloated volatile zombie with a stretched translucent belly pulsing with bright toxic lime-green bioluminescent gas and rupturing boils. $FRONTVIEW Waddling straight down. $STYLE"
P[zombie_shielder]="Video game enemy sprite. $SPRITE An armored riot-police zombie wearing cracked ballistic helmet and shoulder pads, holding a heavy dented steel tactical riot shield with glowing scratch marks in front of its torso. $FRONTVIEW Advancing straight down behind shield. $STYLE"
P[zombie_howler]="Video game enemy sprite. $SPRITE An emaciated screeching mutant zombie with an unnaturally distended unhinged jaw, glowing violet-purple bioluminescent throat veins and spines along its shoulders. $FRONTVIEW Shrieking straight down. $STYLE"
P[zombie_stalker]="Video game enemy sprite. $SPRITE A crouching predatory hunter mutant zombie draped in tattered dark rags, elongated razor-sharp bone claws on both hands, glowing crimson eyes, muscular coiled legs ready to pounce. $FRONTVIEW Prowling straight down. $STYLE"

# Original Bosses
P[boss_matriarch]="Video game boss sprite. $SPRITE The Bloat Matriarch: an enormous bloated zombie mother mass, translucent belly glowing toxic green with silhouettes of crawling spawn inside, many grasping arms, crown of rebar and wires. $FRONTVIEW Menacing. $STYLE"
P[boss_ironhide]="Video game boss sprite. $SPRITE Ironhide: a gigantic armored zombie juggernaut whose body has fused with a wrecked tank's armor plates and treads, glowing orange furnace core in its chest, smoke venting from back. $FRONTVIEW Charging. $STYLE"
P[boss_choir]="Video game boss sprite. $SPRITE The Choir: a towering horror made of many fused zombie bodies, multiple screaming mouths in a vertical column, long spindly limbs, eerie violet bioluminescence pulsing from its mouths. $FRONTVIEW Screaming. $STYLE"
P[boss_leviathan]="Video game boss sprite. $SPRITE Leviathan: a colossal worm-like mutant bursting upward from cracked asphalt, ring of jagged teeth, armored chitin segments with embedded car wrecks and debris, glowing red throat. $FRONTVIEW Rearing up. $STYLE"

# New Tier 4 Bosses (Plan 022)
P[boss_frostjaw]="Video game boss sprite. $SPRITE Frostjaw: a colossal frost-encrusted arctic zombie behemoth with jagged glacial-blue ice crystals erupting from its shoulders, frost-rimmed jaws glowing intense cyan, frozen ship anchor chains wrapped around massive fists. $FRONTVIEW Roaring straight down. $STYLE"
P[boss_wyrm]="Video game boss sprite. $SPRITE Subterranean Tunnel Wyrm: a monstrous armored subterranean worm-boss bursting upward through rusted subway rail steel, segmented gunmetal chitin plates, glowing acid-emerald mandibles and tendrils. $FRONTVIEW Coiling and lunging forward. $STYLE"
P[boss_helios]="Video game boss sprite. $SPRITE Helios Construct: a towering sun-scorched biomechanical colossus fused with shattered golden solar mirror panels, blazing molten-amber plasma core in its ribcage, arcs of radiant heat. $FRONTVIEW Looming straight down. $STYLE"
P[boss_sovereign]="Video game boss sprite. $SPRITE The Ash Sovereign: a crowning apex hive overlord twice human height in fused blackened obsidian-and-steel armor, jagged bone-and-rebar crown, blazing crimson reactor heart, twin colossal bone-blade arms. $FRONTVIEW Commanding straight down. $STYLE"

# Hero portraits (square bust portraits)
PORTRAIT="Square character portrait, head and shoulders bust, three-quarter view, dramatic cinematic lighting, dark smoky ember-lit background vignette. $STYLE"
P[hero_vex]="$PORTRAIT Vex 'Rust' Marlow: a fierce woman in her 30s, shaved sides with a red mohawk, scar across the lips, rusted scrap-metal pauldron, war paint, confident grin. Melee brawler leader."
P[hero_juno]="$PORTRAIT Juno Kade: a calm, focused sniper, young woman with dark braided hair under a hood, one eye behind a monocular rangefinder, cloth scarf over the neck, rifle strap across chest."
P[hero_brick]="$PORTRAIT Brick Halvorsen: a huge bearded Nordic mechanic in his 50s, welding goggles on forehead, grease-stained face, heavy leather apron over armored overalls, cigar in mouth."
P[hero_ilse]="$PORTRAIT Dr. Ilse Varga: a sharp-featured field medic in her 40s, silver-streaked hair tied back, cracked surgical mask lowered around neck, blood-flecked white field coat over dark tactical vest, teal-and-white stylized caduceus chevron armband (strictly NO red cross symbol anywhere)."
P[hero_sable]="$PORTRAIT Sable: a mysterious androgynous pyromaniac marksman, burn scars on one cheek, black respirator half-mask, slicked-back hair, flames reflected in their eyes, incendiary rounds on a bandolier."
P[hero_ox]="$PORTRAIT Ox: a massive gentle-faced giant of a man, shaved head, tribal scar tattoos, holding a door-sized riot shield made of a car door, chain mail of bottle caps."
P[hero_volt]="$PORTRAIT Volt Reyes: a fierce cybernetic combat engineer woman in her 30s, shaved temple with glowing cyan tactical visor over one eye, copper electromagnetic coil rig on her shoulder crackling with tiny blue sparks, dark armored coat."
P[hero_kestrel]="$PORTRAIT Kestrel Vance: a sharp-eyed weathered recon drone specialist man in his 40s, tactical comms headset with glowing teal monocle lens, worn dark leather flight jacket with steel collar plates, calm confident expression."

# Key art / UI / App Icon
P[keyart]="Vertical 9:19 game title key art. A small squad of post-apocalyptic survivors (a sledgehammer brawler woman with a red mohawk, a hooded sniper, and an armored war rig behind them) standing on a rubble hill facing a massive zombie horde in a burning ruined city at sunset, epic scale, volumetric god rays and smoke, empty sky space at the top third for a logo. $STYLE"
P[map_bg]="Vertical 9:19 seamless full-bleed top-down dark tactical satellite map of a ruined post-apocalyptic city region, dark slate roads, sunken river, collapsed districts, subtle toxic teal zones and ember orange heat zones, strictly edge-to-edge full bleed with NO paper border, NO torn frame, NO vignette edges, NO text, NO labels. $STYLE"
P[app_icon]="Square 1:1 mobile game app icon designed for instant readability at small Android launcher size. Centered sculpted 3D armored post-apocalyptic vanguard helmet skull crest with glowing sodium-orange visor eyes and crossed welded rebar sledgehammer and rifle behind it, framed against dark smoky teal-and-ember radial glow, bold high-contrast silhouette, polished 3D metallic render, strictly NO text, NO letters, NO border frame. $STYLE"

# Props & Pickup Icons (Unified 3D-rendered sculpted hardware, NO cartoon outlines, NO text!)
ICON="Sculpted 3D-rendered painterly game pickup icon. $SPRITE Single realistic weathered metal military hardware object centered at a clean 3/4 hero angle, crisp specular highlights, deep ambient occlusion, subtle dark silhouette separation, strictly NO thick black comic sticker outline, strictly NO text, NO letters, NO numbers, NO checkerboard background. $STYLE"
PROP="Sculpted 3D-rendered painterly game prop sprite. $SPRITE Viewed from a steep 50-degree high-angle top-down 3/4 isometric camera, strong volumetric specular highlights and bright top-face rim contrast over dark asphalt. $STYLE"
P[crate_supply]="$PROP A battered wooden military supply crate reinforced with riveted steel corner brackets, rope side handles, warm amber-lit top planks, stenciled stripes (no readable letters or numbers)."
P[crate_weapon]="$PROP A heavy olive-drab steel weapons case with high-contrast yellow-and-black hazard stripes, glowing sodium-orange status strip on the lid, heavy metallic latches, crisp specular top edge."
P[prop_barrel]="$PROP A dented crimson-red industrial hazard fuel drum barrel with bright yellow warning stripes around the middle, riveted steel rim, slight orange glow leaking from cap seam, no text."
P[prop_turret]="$PROP A compact armored tripod-mounted automated twin-barrel sentry turret gun in gunmetal steel with glowing teal targeting sensor lens and brass ammo feed box, facing straight up."

# Original 6 weapon icons (Tier 1 unified 3D sculpted dieselpunk game props)
P[icon_pistol]="$ICON Dieselpunk post-apocalyptic video game salvage sidearm blaster in weathered brushed gunmetal steel with glowing sodium-orange energy rail sights, riveted scrap-metal housing, and wrapped cloth grip."
P[icon_rifle]="$ICON Battle-worn tactical assault rifle in dark parkerized steel with worn polymer stock, taped magazine, and amber reflex sight."
P[icon_smg]="$ICON Sci-fi dieselpunk video game pickup icon: a compact futuristic salvage rapid-fire pulse blaster in weathered gunmetal and bronze with vented barrel shroud, glowing sodium-orange energy magazine cell, and glowing amber holo-optic."
P[icon_mg]="$ICON Heavy belt-fed squad machine gun in riveted dark steel with vented cooling barrel, brass ammunition belt draping out, and olive ammo drum."
P[icon_rocket]="$ICON Sci-fi dieselpunk video game pickup icon: a chunky futuristic olive-and-brass energy-pod cannon cylinder with glowing sodium-orange reactor coils, copper vents, and a bright glowing amber energy sphere core visible at the front nozzle (strictly no text or markings)."
P[icon_flame]="$ICON Dieselpunk post-apocalyptic video game industrial thermal torch projector with weathered brass pressure canister, coiled copper tubing, steel igniter nozzle, and a bright realistic glowing orange flame jet at the tip (clean transparent edges, zero checkerboard)."

# New 6 weapon icons (Tier 4 - Plan 020)
P[icon_shotgun]="$ICON Sci-fi dieselpunk video game pickup icon: a chunky wide-bore futuristic brass-and-steel pulse-scatter emitter with glowing orange energy crystal chambers, vented bronze shroud, and cloth-wrapped handle."
P[icon_rail]="$ICON Sci-fi video game pickup icon: a sleek futuristic titanium electromagnetic energy accelerator prism emitter with twin glowing cyan-blue magnetic rails, coiled copper inductors, and glowing blue energy core cell."
P[icon_grenade]="$ICON Sci-fi dieselpunk video game pickup icon: a chunky futuristic six-chamber rotary plasma-orb launcher in weathered gunmetal and brass with glowing sodium-orange energy orbs seated in the revolving drum and cloth-wrapped grip."
P[icon_arc]="$ICON Experimental post-apocalyptic Tesla arc coil emitter rifle with wound copper coils, insulated ceramic rings, and crackling bright cyan electric arcs at the pronged muzzle."
P[icon_minigun]="$ICON Sci-fi dieselpunk video game pickup icon: a heavy futuristic six-tube rotating industrial bronze-and-steel plasma turbine projector with glowing orange power core rings, copper cooling manifolds, and top carry handle."
P[icon_beam]="$ICON Heavy sci-fi-salvage plasma beam focus cannon in dark armored casing with exposed golden-amber energy core chamber and precision focusing rings."

# Buff icons
P[icon_firerate]="$ICON A cluster of three gleaming brass bullets with glowing amber motion streaks, symbolizing fire rate."
P[icon_damage]="$ICON A glowing red-hot heavy armor-piercing bullet with molten sparks, symbolizing damage."
P[icon_armor]="$ICON A dented riveted steel tactical riot shield with glowing teal rim, symbolizing armor."
P[icon_range]="$ICON A precision steel rifle scope crosshair optical lens with subtle teal glass reflection, symbolizing range."
P[icon_soldiers]="$ICON Three weathered steel survivor combat helmets stacked neatly, symbolizing troop reinforcements."
P[icon_energy]="$ICON A heavy industrial energy battery cell crackling with glowing sodium-orange lightning energy, symbolizing hero ultimate charge."

# Per-stage lane and arena maps (Strict 65% clear center road, border-safe top/bottom 15% shoulders!)
LANE="Top-down orthographic game level background: camera looking STRAIGHT DOWN at 90 degrees, no perspective, no horizon, no sky. Portrait 2:3. A perfectly straight flat road runs vertically through the exact center of the image from the bottom edge to the top edge: EXACTLY the center 65 percent of the image width is completely flat open unobstructed road surface with NO vehicles, barricades, rubble, or buildings intruding into that middle 65 percent. Keep the top 15 percent and bottom 15 percent of both outer shoulders low-profile flat ground and curb (NO tall buildings, canopies, or parked cars crossing the top or bottom edge) so vertical tiling never ghosts. Grounded believable real-world scale, dusk lighting with warm sodium-orange highlights and cool teal shadows. High-end painterly 3D-lit realism, AAA mobile game art. No text, no signs with words, no UI, no people, no characters, no zombies, no creatures."
ARENA="Top-down orthographic boss arena game background: camera looking STRAIGHT DOWN at 90 degrees, no perspective, no horizon, no sky. Portrait 2:3. A large open, mostly flat battle bowl fills the middle 75 percent of the image so squads can maneuver freely; scenic obstacles only along the outer perimeter edges. The bottom edge is the entry path where survivors arrive. Grounded believable real-world scale, dusk lighting with warm sodium-orange highlights and cool teal shadows. High-end painterly 3D-lit realism, AAA mobile game art. No text, no UI, no people, no characters, no monsters or creatures."

STAGE_KEYS=(
  lane_01 lane_02 lane_03 lane_04
  lane_06 lane_07 lane_08 lane_09
  lane_11 lane_12 lane_13 lane_14
  lane_16 lane_17 lane_18 lane_19
  arena_05 arena_10 arena_15 arena_20
  lane_21 lane_26 lane_31 lane_36
  arena_25 arena_30 arena_35 arena_40
)

P[lane_01]="$LANE Setting: a desert highway gas station outpost: dark cracked two-lane asphalt road in the clear center 65%, weathered gas pump island and sandbag barricades tucked strictly on the far outer shoulders, oil stains and dry scrub on the outer edges."
P[lane_02]="$LANE Setting: a wide concourse avenue through a gutted shopping mall: dark cracked tile promenade in the clear center 65%, shattered glass storefronts and toppled carts tucked strictly along the outer edges."
P[lane_03]="$LANE Setting: Route 9 highway pileup: wide dark interstate asphalt in the clear center 65%, wrecked burned cars shoved tightly against the outer concrete shoulder walls."
P[lane_04]="$LANE Setting: a flooded underpass: dark wet asphalt road in the clear center 65% with shallow dark puddles, graffiti-stained concrete retaining walls and drainage grates strictly on the outer edges."
P[lane_06]="$LANE Setting: a rail yard service road: wide dark asphalt service lane in the clear center 65%, parallel rusty railway tracks and shipping container edges strictly along the outer shoulders."
P[lane_07]="$LANE Setting: a city avenue past an abandoned police precinct: wide unobstructed dark asphalt street in the clear center 65%, low curb police barricades, abandoned patrol car hoods, and brick sidewalks strictly tucked into the outer 17% edges."
P[lane_08]="$LANE Setting: a street through brutalist housing blocks: wide dark asphalt boulevard in the clear center 65%, chain-link fences, burned dumpsters, and concrete sidewalks strictly along the outer edges."
P[lane_09]="$LANE Setting: a mountain tunnel approach road: wide dark asphalt road in the clear center 65%, rocky cliff shoulders, floodlights, and razor wire strictly along the outer edges."
P[lane_11]="$LANE Setting: a chemical plant roadway: wide dark stained concrete lane in the clear center 65%, industrial pipes, hazard barriers, and green-glowing puddles strictly on the outer shoulders."
P[lane_12]="$LANE Setting: a hilltop access road to a radio tower: wide dark asphalt road in the clear center 65%, dead pine needles, power cables, and generator shack edges strictly on the outer shoulders."
P[lane_13]="$LANE Setting: a burnt suburban avenue: wide ash-dusted dark asphalt street in the clear center 65%, charred picket fences, smoldering embers, and blackened lawns strictly on the outer edges."
P[lane_14]="$LANE Setting: a stadium ruins access boulevard: wide dark asphalt parking-lot road in the clear center 65%, collapsed stadium concrete wall segments and ticket booth debris strictly on the outer edges."
P[lane_16]="$LANE Setting: a concrete dam spillway crest road: wide clean unobstructed dark concrete roadway in the clear center 65%, low steel guardrails and dark rushing spillway water visible strictly beyond the far outer 17% edges."
P[lane_17]="$LANE Setting: a quarantine wall corridor: wide dark asphalt checkpoint road in the clear center 65%, tall concrete barrier wall on one outer edge and barbed wire containment tents on the other outer edge."
P[lane_18]="$LANE Setting: an airfield taxiway: wide dark concrete taxiway in the clear center 65% with faded center stripes, broken cargo plane wing debris and hangar aprons strictly on the outer edges."
P[lane_19]="$LANE Setting: a sinkhole district avenue: wide cracked dark asphalt road in the clear center 65%, deep crumbling sinkhole fissures and exposed pipes strictly along the outer shoulders."
P[arena_05]="$ARENA Setting (Brood Nest): a ruined city square overrun by an organic hive: pulsing fleshy egg sacs and slime-covered growths around the perimeter; the boss lair at the top is a huge nest of bone, webbing and egg clusters."
P[arena_10]="$ARENA Setting (Iron Graveyard): a scrapyard of crushed cars and rusted machinery around the outer ring; the boss lair at the top is a towering heap of mangled vehicles and a crane."
P[arena_15]="$ARENA Setting (Cathedral of Teeth): the plaza and broken nave of a ruined gothic cathedral; the boss lair at the top is a grotesque altar of teeth and bone under shattered stained glass."
P[arena_20]="$ARENA Setting (The Maw): a cratered wasteland at the edge of a colossal glowing chasm; the boss lair at the top is the chasm lip with jagged rock and molten orange light below."

# New Sector 5-8 Biomes (Plan 022)
P[lane_21]="$LANE Setting (Sector 5 Frozen Harbor): a snow-dusted dark harbor dockside asphalt road in the clear center 65%, frost-rimmed shipping containers, coiled frozen mooring ropes, and icy harbor water strictly on the outer 17% edges, crisp glacial-blue moonlight and warm amber dock floodlights."
P[lane_26]="$LANE Setting (Sector 6 Sunken Subway): a wide subterranean concrete metro maintenance roadway in the clear center 65% with shallow reflective drainage puddles, rusted derailed subway car roofs and cracked tiled tunnel pillars strictly along the outer 17% edges, eerie teal emergency lamps and amber sparks."
P[lane_31]="$LANE Setting (Sector 7 Dead Solar): a scorched desert maintenance highway in the clear center 65% of dark sun-cracked tarmac, shattered photovoltaic solar mirror arrays and burnt power conduits strictly on the outer 17% edges, blazing golden-orange desert sunset highlights and deep slate shadows."
P[lane_36]="$LANE Setting (Sector 8 Ground Zero): an obsidian-cracked ash-covered military causeway in the clear center 65%, shattered concrete bunker battlements, scorched tank treads, and glowing crimson molten ground fissures strictly on the outer 17% edges, dramatic volcanic red-orange rim lighting and cold ash shadows."
P[arena_25]="$ARENA Setting (Frozen Dockyard): a wide frozen harbor concrete pier plaza with frost-cracked dark pavement across the open center, rimmed by iced-over cargo cranes and glacial ice ridges; at the top edge lies a jagged frozen ship hull lair glowing icy cyan."
P[arena_30]="$ARENA Setting (Subterranean Vault): a cavernous collapsed underground metro junction with an open flat concrete floor in the center, wrecked train cars and concrete columns around the perimeter; at the top edge yawn dark shattered subway tunnel mouths with acid-green slime."
P[arena_35]="$ARENA Setting (Helios Array): a vast circular desert solar-collector courtyard with scorched flat tarmac across the open middle, ringed by shattered mirror heliostats and high-voltage pylons; at the top edge sits a blazing cracked golden solar receiver tower base."
P[arena_40]="$ARENA Setting (The Epicenter): a colossal obsidian-and-steel blast crater citadel plaza with scorched dark rock across the open middle, ringed by ruined blast walls; at the top edge splits a jagged glowing crimson-molten hive fissure."

NIGHT_VAR="Variation: a different stretch of the same location with a different arrangement of edge props; deep moody night with wet dark blue-black reflective asphalt, crisp sodium-orange puddle reflections and flickering emergency beacons, strictly NO falling rain streaks drawn anywhere in the image (rain is rendered in-engine)."
DAWN_VAR="Variation: a different stretch of the same location with a different arrangement of edge props; early dawn with cool slate-blue shadows, subtle low drifting ground mist, and soft muted amber-pink sunrise highlights."
for k in "${STAGE_KEYS[@]}"; do
  P["${k}_b"]="${P[$k]} $NIGHT_VAR"
  P["${k}_c"]="${P[$k]} $DAWN_VAR"
done

WIN_ROOT="$(cd "$ROOT" && (pwd -W 2>/dev/null || cygpath -w "$ROOT" 2>/dev/null || pwd))"

gen() {
  local name="$1"; local file="$OUT/$name.png"
  if [[ -f "$ROOT/$file" ]]; then echo "skip $name"; return 0; fi
  echo "gen  $name (model=$CODEX_MODEL)"
  local model_args=()
  if [[ -n "${CODEX_MODEL:-}" ]]; then model_args=(-m "$CODEX_MODEL"); fi
  ( cd "$ROOT" && timeout 900 "$CODEX_BIN" exec "${model_args[@]}" -c 'model_reasoning_effort="low"' --skip-git-repo-check -s workspace-write -C "$WIN_ROOT" \
    "Use your built-in image_gen tool to create ONE high-detail image and copy/save the resulting PNG to $file (overwrite if present). Do not create any other files in the workspace. Image prompt: ${P[$name]} After saving, print the path and pixel dimensions." \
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

running=0
failed=0
for n in "${names[@]}"; do
  gen "$n" &
  running=$((running+1))
  if (( running >= 4 )); then
    if ! wait -n; then failed=$((failed+1)); fi
    running=$((running-1))
  fi
done
while (( running > 0 )); do
  if ! wait -n; then failed=$((failed+1)); fi
  running=$((running-1))
done
if (( failed > 0 )); then
  echo "FAILED: $failed asset(s)" >&2
  exit 1
fi
echo "ALL DONE"
