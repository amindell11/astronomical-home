"""Before/after sheets for round 4b: concept, round 4, round 4b.

Run: python bastion_fable_r4b_sheet.py <r4b renders dir> <sheets dir> <concepts/r2-bastion-props/out dir> <r4 renders dir>
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SRC, DST, CONCEPTS, OLD = (Path(a) for a in sys.argv[1:5])
NAVY, PANEL, TEXT, DIM = (10, 12, 28), (17, 19, 44), (232, 228, 216), (128, 134, 160)
PICKS = {"buoy-a": ("p1-approach-buoys", (120, 10, 760, 470), "APPROACH BUOY A: THE PENNANT"),
         "half-slab": ("p7-slab-bits-relay", (110, 20, 770, 350), "HALF SLAB")}


def font(size, bold=True):
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name("SemiBold Condensed" if bold else "Light Condensed")
        return f
    except Exception:
        return ImageFont.load_default()


def trim(path, bg=PANEL, margin=30):
    raw = Image.open(path).convert("RGBA")
    im = np.asarray(raw).astype(np.float32) / 255
    rgb, a = im[..., :3], im[..., 3:]
    comp = rgb * a + (np.array(bg, np.float32) / 255) * (1 - a)
    src = rgb * ((rgb.max(axis=2) > 0.97) & (a[..., 0] > 0.5)).astype(np.float32)[..., None]
    k = im.shape[1] / 640
    bloom = cv2.GaussianBlur(src, (0, 0), 6 * k) * 0.8 + cv2.GaussianBlur(src, (0, 0), 20 * k) * 0.45
    out = Image.fromarray((np.clip(1 - (1 - comp) * (1 - np.clip(bloom, 0, 1)), 0, 1) * 255).astype(np.uint8))
    x0, y0, x1, y1 = raw.getbbox()
    return out.crop((max(0, x0 - margin), max(0, y0 - margin), min(out.width, x1 + margin), min(out.height, y1 + margin)))


def panel(s, im, x, y, w, h):
    ImageDraw.Draw(s).rectangle([x, y, x + w - 1, y + h - 1], fill=PANEL)
    k = min((w - 16) / im.width, (h - 16) / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    s.paste(im, (x + (w - im.width) // 2, y + (h - im.height) // 2))


DST.mkdir(parents=True, exist_ok=True)
for tag, (name, box, title) in PICKS.items():
    big, small, pad = 620, 462, 14
    s = Image.new("RGB", (pad * 4 + big * 3, 70 + 26 + big + 34 + small + pad), NAVY)
    d = ImageDraw.Draw(s)
    d.text((pad, 14), f"{title}  /  CONCEPT, ROUND 4 (BEFORE), ROUND 4b (AFTER)", font=font(30), fill=TEXT)
    cells = (("CONCEPT", Image.open(CONCEPTS / f"{name}.png").convert("RGB").crop(box)),
             ("BEFORE: ROUND 4", trim(OLD / f"{tag}-hero.png")), ("AFTER: ROUND 4b", trim(SRC / f"{tag}-hero.png")))
    for i, (text, im) in enumerate(cells):
        x = pad + i * (big + pad)
        d.text((x + 4, 70), text, font=font(18, False), fill=DIM)
        panel(s, im, x, 96, big, big)
    y = 96 + big + 34
    game = trim(SRC / f"{tag}-game-z25.png", NAVY, 0)
    after = (("AFTER, STRAIGHT DOWN", trim(SRC / f"{tag}-top.png")), ("AFTER, UNDERSIDE", trim(SRC / f"{tag}-underside.png")),
             ("AFTER, TILTED AS PLACED", trim(SRC / f"{tag}-placed.png")), ("AFTER, GAME SIZE (CAMERA 25) WITH SHIP AND GUN BUOY", game))
    for i, (text, im) in enumerate(after):
        x = pad + i * (small + pad + 3)
        d.text((x + 4, y - 24), text, font=font(16, False), fill=DIM)
        panel(s, im, x, y, small, small)
    s.save(DST / f"{tag}-before-after.png")
print("SHEETS", sorted(p.name for p in DST.glob("*.png")))
