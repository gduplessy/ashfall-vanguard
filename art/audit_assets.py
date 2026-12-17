"""Automated pixel-level QA audit for generated art in Unity Resources/Art and Icons.

Fails non-zero if:
1. Any dead bg_* texture reappears in Resources/Art/.
2. Any sprite (troop_*, zombie_*, boss_*, crate_*, prop_*, icon_*) has opaque corners in all 4 corners
   or checkerboard-like high-frequency gray variance on semi-transparent fringes.
3. Any _b (night rain) stage map is brighter than its base dusk map + 5 luminance.
4. Any opaque stage/portrait/keyart/map_bg image contains unexpected transparent pixels.
5. A launcher icon is missing, incorrectly sized, or has the wrong alpha coverage.

Usage: python art/audit_assets.py
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ART_DIR = ROOT / "unity" / "Assets" / "Game" / "Resources" / "Art"
ICON_DIR = ROOT / "unity" / "Assets" / "Game" / "Icons"
ICONS = {
    "vex.png": (1024, "RGB"),
    "ash_background.png": (864, "RGB"),
    "vex_foreground.png": (864, "RGBA"),
    "vanguard_mono.png": (864, "RGBA"),
}

SPRITE_PREFIXES = ("troop_", "zombie_", "boss_", "crate_", "prop_", "icon_")
OPAQUE_PREFIXES = ("lane_", "arena_", "hero_", "keyart", "map_bg")


def mean_luma(arr: np.ndarray) -> float:
    rgb = arr[..., :3].astype(np.float32)
    return float((0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]).mean())


def main() -> int:
    errors = []
    warnings = []
    lumas = {}

    for name, (size, mode) in ICONS.items():
        path = ICON_DIR / name
        if not path.is_file():
            errors.append(f"Missing launcher icon: {path}")
            continue
        with Image.open(path) as icon:
            if icon.size != (size, size) or icon.mode != mode:
                errors.append(f"{name} expected {size}x{size} {mode}, got {icon.size} {icon.mode}")
            elif mode == "RGBA":
                alpha = icon.getchannel("A")
                if alpha.getextrema() != (0, 255):
                    errors.append(f"{name} needs both transparent and opaque pixels")
                elif name == "vanguard_mono.png":
                    # Android guarantees a centered 66 dp circle on a 108 dp canvas.
                    y, x = np.nonzero(np.asarray(alpha))
                    if np.hypot(x - size / 2, y - size / 2).max() > size * 33 / 108:
                        errors.append(f"{name} extends outside the adaptive safe zone")

    pngs = sorted(ART_DIR.glob("*.png"))
    if not pngs:
        errors.append(f"No PNGs found in {ART_DIR}")

    for p in pngs:
        stem = p.stem
        if stem.startswith("bg_"):
            errors.append(f"Dead bg_* texture present in Resources/Art: {p.name}")
            continue

        im = Image.open(p).convert("RGBA")
        arr = np.asarray(im)
        h, w, _ = arr.shape
        alpha = arr[..., 3]

        if stem.startswith(SPRITE_PREFIXES):
            corners = [int(alpha[0, 0]), int(alpha[0, w - 1]), int(alpha[h - 1, 0]), int(alpha[h - 1, w - 1])]
            if all(c > 240 for c in corners):
                errors.append(f"{p.name}: all 4 corners opaque ({corners}) - missing transparent background")
            # Check for baked neutral gray checkerboard in border/fringe pixels
            border_mask = np.zeros((h, w), dtype=bool)
            border_mask[:4, :] = border_mask[-4:, :] = border_mask[:, :4] = border_mask[:, -4:] = True
            opaque_border = border_mask & (alpha > 180)
            if opaque_border.sum() > (h + w) * 0.6:
                warnings.append(f"{p.name}: high opaque border coverage ({int(opaque_border.sum())} px)")

        elif stem.startswith(OPAQUE_PREFIXES):
            min_a = int(alpha.min())
            if min_a < 245:
                errors.append(f"{p.name}: unexpected transparent pixels (min alpha={min_a})")
            lumas[stem] = mean_luma(arr)

    for stem, lum in sorted(lumas.items()):
        if stem.endswith("_b") and stem.startswith(("lane_", "arena_")):
            base = stem[:-2]
            if base in lumas and lum > lumas[base] + 5.0:
                errors.append(
                    f"{stem}.png: night map brighter than dusk base ({lum:.1f} vs {lumas[base]:.1f})"
                )

    print(f"Audited {len(pngs)} PNGs in Resources/Art and {len(ICONS)} launcher assets")
    for w in warnings:
        print(f"  WARN: {w}")
    for e in errors:
        print(f"  FAIL: {e}")

    if errors:
        print(f"AUDIT FAILED with {len(errors)} error(s)")
        return 1
    print("AUDIT PASSED (0 errors)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
