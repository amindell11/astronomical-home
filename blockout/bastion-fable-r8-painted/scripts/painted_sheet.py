"""Sheets for round 8: round 6 beside the painted props, game size, and the two vignettes.

Run: python painted_sheet.py <round 8 renders dir> <round 6 renders dir> <round 6 vignette png> <sheets dir>
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

R8, R6, V6, DST = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3]), Path(sys.argv[4])
NAVY, PANEL, TEXT, DIM = (10, 12, 28), (17, 19, 44), (232, 228, 216), (128, 134, 160)
TAGS = (("buoy-a", "APPROACH BUOY A"), ("buoy-b", "APPROACH BUOY B"), ("clan-standard", "CLAN STANDARD"),
        ("caltrops", "CHAINED CALTROPS"), ("conduit-run", "CONDUIT RUN"), ("generator", "GENERATOR POD"),
        ("half-slab", "HALF SLAB"), ("relay", "RELAY"))


def font(size, bold=True):
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name("SemiBold Condensed" if bold else "Light Condensed")
        return f
    except Exception:
        return ImageFont.load_default()


def render(path, bg=PANEL, crop=None, margin=30):
    raw = Image.open(path).convert("RGBA")
    im = np.asarray(raw).astype(np.float32) / 255
    rgb, a = im[..., :3], im[..., 3:]
    comp = rgb * a + (np.array(bg, np.float32) / 255) * (1 - a)
    src = rgb * ((rgb.max(axis=2) > 0.97) & (a[..., 0] > 0.5)).astype(np.float32)[..., None]
    k = im.shape[1] / 640
    bloom = cv2.GaussianBlur(src, (0, 0), 6 * k) * 0.8 + cv2.GaussianBlur(src, (0, 0), 20 * k) * 0.45
    out = Image.fromarray((np.clip(1 - (1 - comp) * (1 - np.clip(bloom, 0, 1)), 0, 1) * 255).astype(np.uint8))
    if crop:
        return out.crop(crop)
    x0, y0, x1, y1 = raw.getbbox()
    return out.crop((max(0, x0 - margin), max(0, y0 - margin), min(out.width, x1 + margin), min(out.height, y1 + margin)))


def panel(s, im, x, y, w, h, bg=PANEL):
    ImageDraw.Draw(s).rectangle([x, y, x + w - 1, y + h - 1], fill=bg)
    k = min((w - 12) / im.width, (h - 12) / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    s.paste(im, (x + (w - im.width) // 2, y + (h - im.height) // 2))


DST.mkdir(parents=True, exist_ok=True)
w, pad = 420, 12
rows = (("ROUND 6: stand-in look, projected paint and wear", lambda t: render(R6 / f"{t}-hero.png")),
        ("ROUND 8: station paint layers, livery as a region, no scorches", lambda t: render(R8 / f"{t}-hero.png")),
        ("ROUND 8, tilted as placed", lambda t: render(R8 / f"{t}-placed.png")),
        ("ROUND 8, true game size: camera 25, 1:1 pixels, beside the ship and the gun buoy",
         lambda t: render(R8 / f"{t}-game-z25.png", NAVY, (640 - 250, 360 - 130, 640 + 300, 360 + 130))),
        ("ROUND 8, true game size: camera 15, 1:1 pixels",
         lambda t: render(R8 / f"{t}-game-z15.png", NAVY, (640 - 420, 360 - 190, 640 + 130, 360 + 190))))
heights = (w, w, 300, 220, 300)
for half, tags in enumerate((TAGS[:4], TAGS[4:])):
    s = Image.new("RGB", (pad * 2 + (w + 6) * 4, 96 + sum(h + 26 for h in heights) + pad), NAVY)
    d = ImageDraw.Draw(s)
    d.text((pad, 12), f"BASTION PROPS, PAINTED  /  FABLE ROUND 8  ({half + 1} of 2)", font=font(32), fill=TEXT)
    d.text((pad, 54), "Flat palette colour per part; the only textures are the brush, hatching and livery masks from the station paint tools. "
           "Blender preview, not the game's shader.", font=font(17, False), fill=DIM)
    y = 96
    for (text, get), h in zip(rows, heights):
        d.text((pad + 2, y + 2), text, font=font(15, False), fill=DIM)
        for i, (tag, title) in enumerate(tags):
            panel(s, get(tag), pad + i * (w + 6), y + 24, w, h, NAVY if "game size" in text else PANEL)
            if h == w and text.startswith("ROUND 6"):
                d.text((pad + i * (w + 6) + 6, y + 28), title, font=font(15), fill=TEXT)
        y += h + 26
    s.save(DST / f"bastion-fable-r8-combined-sheet-{half + 1}.png")

a = Image.open(V6).convert("RGB")
b = render(R8 / "vignette.png", (13, 15, 34), crop=(0, 0, 1536, 1024)).resize(a.size, Image.LANCZOS)
s = Image.new("RGB", (a.width * 2 + 36, a.height + 60), NAVY)
ImageDraw.Draw(s).text((12, 12), "VIGNETTE  /  left: round 6   right: round 8, props with the station paint layers", font=font(26), fill=TEXT)
s.paste(a, (12, 52))
s.paste(b, (a.width + 24, 52))
s.save(DST / "bastion-fable-r8-vignette-vs-r6.png")
b.save(DST / "bastion-fable-r8-vignette.png")
print("SHEETS", sorted(p.name for p in DST.glob("*.png")))
