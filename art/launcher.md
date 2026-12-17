# Ashfall Vanguard launcher artwork

The shipped files live in `unity/Assets/Game/Icons`, outside the runtime Resources bundle. The older helmet in `app_icon.png` is retained as artwork. The launcher uses the Vex set.

- `vex.png` is the opaque 1024 × 1024 default icon, including iOS.
- Android uses `ash_background.png`, `vex_foreground.png` and `vanguard_mono.png` in that order. Each layer is 864 × 864. The themed mask combines Vex’s cog tattoo with the Vanguard initial.
- For the color composition, fit the background to a 1536 × 1536 canvas. Place the 1152 × 1152 portrait at (166, 222). Export the center 1024 × 1024 of the composite as RGB. Downsample both full layers separately for Android. Keep adaptive masks out of the artwork. See [Android adaptive icon sizing](https://developer.android.com/develop/ui/compose/system/icon_design_adaptive).
- Run `python art/audit_assets.py` after preparing the PNGs.

## Built-in imagegen prompts

Foreground reference used the existing `unity/Assets/Game/Resources/Art/hero_vex.png`.

> Use case: stylized-concept. Create the transparent foreground artwork of a premium mobile game launcher icon for Ashfall Vanguard. Reference image is the game's own portrait of Vex Marlow. Redraw her as an original bold, graphic, unforgettable closeup. Preserve her likeness, adult woman, tan skin, crimson swept high mohawk with shaved temple to viewer's left and a small dark cog tattoo there, red diagonal warpaint across the cheek, hoop earring, red scarf and rusted shoulder armor. Intensely charismatic confident half-smile, looking right at the viewer, head in a slight three-quarter turn to viewer's right. Exaggerated strong silhouette, an elegant sweep of brilliant vermilion hair like a flame, expressive sharply lit eyes, one eyebrow slightly raised. Chunky hand-painted cinematic game illustration with beautifully controlled edges, sculpted planes and decisive shadow shapes, dark ink accents, warm golden sunlight along the right with icy turquoise rim lighting on left. Simplify fiercely to read at 48 pixels. Square composition, face centered, eyes on horizontal centerline, hair crest entirely in frame near top, chin at 75%, scarf and top of armored shoulders filling bottom and bleeding off bottom edge. Isolated cutout on true transparency. Only the hero, no background, no scenery, no particles, no props or weapons, no typography, no frame, no border, no glow outside silhouette, no rounded corners.

Background

> Use case: stylized-concept. Square, opaque, full-bleed abstract sky background layer for a painted post-apocalyptic mobile game icon. An atmospheric swirl of bright luminous turquoise ash clouds with wisps of pale mint, dark marine teal at the very top and bottom, transitioning to a single bright golden yellow streak of sunlight at the right edge, a handful of tiny orange flying fire sparks. Dramatic painterly brushstrokes, broad clean shapes, strong luminosity halfway up, soft focus, evocative of a burning sky, sophisticated game key art. This is ONLY a background plate, no characters, no focal objects, no sun disc, no landscape, no horizon, no buildings, no text, no border, no graphic symbols, no corner rounding.
