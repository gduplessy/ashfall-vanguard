"""Remove flat-gray or baked-checkerboard backgrounds from user-supplied JPG icons.

Usage: python art/key_bg.py   (reads art/source_user/*.jpg, writes art/raw/<name>.png)
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC, DST = ROOT / "art" / "source_user", ROOT / "art" / "raw"

def key(path: Path):
    rgb = np.asarray(Image.open(path).convert("RGB")).astype(np.int16)
    h, w, _ = rgb.shape
    # Background palette: distinct colors along the border (1 for flat gray, 2 for checkerboard).
    border = np.concatenate([rgb[:8].reshape(-1, 3), rgb[-8:].reshape(-1, 3), rgb[:, :8].reshape(-1, 3), rgb[:, -8:].reshape(-1, 3)])
    lum = border.mean(1)
    lo, hi = np.percentile(lum, 10), np.percentile(lum, 90)
    palette = [border[lum <= (lo + hi) / 2].mean(0)]
    if hi - lo > 18:
        palette.append(border[lum > (lo + hi) / 2].mean(0))
    sat = rgb.max(2) - rgb.min(2)
    dist = np.min([np.abs(rgb - p).max(2) for p in palette], axis=0)
    bglike = (dist < 22) & (sat < 22)
    labels, n = ndimage.label(bglike)
    sizes = ndimage.sum(np.ones_like(labels), labels, range(n + 1))
    edge_ids = set(np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]])))
    remove = np.isin(labels, [i for i in edge_ids if i != 0])
    # Enclosed holes (trigger guard, belt loop): must match the background tightly and be smooth, unlike painted metal.
    lumf = rgb.mean(2).astype(np.float32)
    var = ndimage.uniform_filter(lumf ** 2, 7) - ndimage.uniform_filter(lumf, 7) ** 2
    tight = (dist < 7) & (sat < 10) & (var < 6)
    tl, tn = ndimage.label(tight)
    tsizes = ndimage.sum(np.ones_like(tl), tl, range(tn + 1))
    big = [i for i in range(1, tn + 1) if tsizes[i] > 700]
    remove |= ndimage.binary_dilation(np.isin(tl, big), iterations=2) & bglike
    if len(palette) == 2:
        # Baked checkerboard: an enclosed region is background if it contains both checker tones.
        d0 = np.abs(rgb - palette[0]).max(2) < 12
        d1 = np.abs(rgb - palette[1]).max(2) < 12
        for i in range(1, n + 1):
            if i in edge_ids or sizes[i] < 120: continue
            m = labels == i
            a, b = (d0 & m).sum(), (d1 & m).sum()
            if a > 25 and b > 25 and (a + b) > 0.6 * m.sum() and min(a, b) > 0.2 * (a + b):
                remove |= m
    # Grow slightly into the anti-aliased fringe, then feather.
    remove = ndimage.binary_dilation(remove, iterations=1) & (sat < 30) & (np.abs(rgb.mean(2) - np.mean([p.mean() for p in palette])) < 45)
    alpha = Image.fromarray(np.where(remove, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    out = Image.fromarray(rgb.astype(np.uint8)).convert("RGBA")
    out.putalpha(alpha)
    out.save(DST / f"{path.stem}.png")
    print(path.stem, "palette", [tuple(int(c) for c in p) for p in palette])

if __name__ == "__main__":
    for f in sorted(SRC.glob("*.jpg")):
        key(f)
