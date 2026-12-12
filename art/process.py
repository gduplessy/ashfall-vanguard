"""Trim, resize, and copy Codex art from art/raw into the Unity Resources folder.

Usage: python art/process.py
"""
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "art" / "raw"
OUT = ROOT / "unity" / "Assets" / "Game" / "Resources" / "Art"
ICON_OUT = ROOT / "unity" / "Assets" / "Game" / "Icons"
OUT.mkdir(parents=True, exist_ok=True)
ICON_OUT.mkdir(parents=True, exist_ok=True)

# prefix -> (trim alpha, max longest side)
RULES = {
    "troop_": (True, 768),
    "zombie_": (True, 768),
    "boss_": (True, 1400),
    "hero_": (False, 512),
    "crate_": (True, 512),
    "prop_": (True, 512),
    "icon_": (True, 256),
    "keyart": (False, 2400),
    "map_bg": (False, 2400),
    "lane_": (False, 1536),
    "arena_": (False, 1600),
}

# Backgrounds that scroll vertically and must repeat without a seam.
SEAMLESS = ("lane_", "map_bg")


def brighten_night(img, gamma=0.88, gain=1.02):
    """Gently lift crushed blacks on night-rain maps while keeping them darker/moodier than dusk."""
    import numpy as np
    a = np.asarray(img).astype(np.float32)
    rgb = a[..., :3] / 255.0
    rgb = np.clip((rgb ** gamma) * gain, 0, 1)
    a[..., :3] = rgb * 255.0
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), img.mode)


def make_seamless(img, band=0.12):
    """Crossfade the top band into the bottom so the image tiles vertically.

    Output height is H - B. Rows [0, B) blend img[N + y] -> img[y]; the rest are untouched,
    so the last row (img[N-1]) meets the first row (img[N]) seamlessly when tiled.
    """
    import numpy as np
    a = np.asarray(img).astype(np.float32)
    h = a.shape[0]
    b = int(h * band)
    n = h - b
    out = a[:n].copy()
    w = (np.arange(b, dtype=np.float32) / b)[:, None, None]
    out[:b] = a[n:n + b] * (1 - w) + a[:b] * w
    return Image.fromarray(out.clip(0, 255).astype(np.uint8), img.mode)


def rule_for(name: str):
    for prefix, rule in RULES.items():
        if name.startswith(prefix):
            return rule
    return (False, 2048)


def process(src: Path):
    if src.stem.startswith("bg_") or src.stem == "app_icon":
        return
    trim, max_side = rule_for(src.stem)
    img = Image.open(src).convert("RGBA")
    if trim:
        alpha = img.getchannel("A").point(lambda a: 255 if a > 12 else 0)
        bbox = alpha.getbbox()
        if bbox:
            pad = 6
            l, t, r, b = bbox
            img = img.crop((max(0, l - pad), max(0, t - pad), min(img.width, r + pad), min(img.height, b + 2)))
    if src.stem.startswith(SEAMLESS):
        img = make_seamless(img)
    if src.stem.endswith("_b") and src.stem.startswith(("lane_", "arena_")):
        img = brighten_night(img)
    scale = min(1.0, max_side / max(img.size))
    if scale < 1.0:
        img = img.resize((round(img.width * scale), round(img.height * scale)), Image.LANCZOS)
    dst = OUT / f"{src.stem}.png"
    img.save(dst, optimize=True)
    print(f"{src.name:28s} -> {img.width}x{img.height}")


def make_icon():
    bespoke = RAW / "app_icon.png"
    src = bespoke if bespoke.exists() else RAW / "hero_vex.png"
    if not src.exists():
        return
    img = Image.open(src).convert("RGBA")
    s = min(img.size)
    if bespoke.exists():
        img = img.crop(((img.width - s) // 2, (img.height - s) // 2, (img.width - s) // 2 + s, (img.height - s) // 2 + s))
    else:
        img = img.crop(((img.width - s) // 2, 0, (img.width - s) // 2 + s, s))
    img = img.resize((512, 512), Image.LANCZOS)
    img.save(ICON_OUT / "app_icon.png")
    print(f"app_icon.png -> Icons/ (from {src.name})")


if __name__ == "__main__":
    for f in sorted(RAW.glob("*.png")):
        process(f)
    make_icon()
