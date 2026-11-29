"""Paint pilot sheet: round 6 beside the generator with the station paint layers, clean and worn.

Run: python pilot_sheet.py <pilot dir> <round 6 renders dir> <out png>
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

PILOT, R6, OUT = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
NAVY, PANEL, TEXT, DIM = (10, 12, 28), (17, 19, 44), (232, 228, 216), (128, 134, 160)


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


def panel(s, im, x, y, w, h, bg=PANEL, resample=Image.LANCZOS):
    ImageDraw.Draw(s).rectangle([x, y, x + w - 1, y + h - 1], fill=bg)
    k = min((w - 16) / im.width, (h - 16) / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), resample)
    s.paste(im, (x + (w - im.width) // 2, y + (h - im.height) // 2))


W, pad, small = 640, 14, 300
cols = (("ROUND 6: STAND-IN LOOK, PROJECTED PAINT AND WEAR", R6 / "generator-{}.png"),
        ("ROUND 7: STATION PAINT LAYERS, NO ADDED WEAR", PILOT / "renders/generator-clean-{}.png"),
        ("ROUND 7: STATION PAINT LAYERS PLUS WEAR IN THE INK MASK", PILOT / "renders/generator-worn-{}.png"))
game = (640 - 240, 360 - 120, 640 + 60, 360 + 120)
height = 70 + (26 + W) + (26 + 420) + (26 + 300) + (30 + small) + pad
s = Image.new("RGB", (pad * 4 + W * 3, height), NAVY)
d = ImageDraw.Draw(s)
d.text((pad, 14), "GENERATOR POD  /  PAINT PILOT: ROUND 6 BESIDE THE STATION PAINT LAYERS", font=font(32), fill=TEXT)
for i, (title, pattern) in enumerate(cols):
    x, y = pad + i * (W + pad), 70
    d.text((x + 4, y), title, font=font(17, False), fill=TEXT)
    panel(s, render(str(pattern).format("hero")), x, y + 26, W, W)
    y += 26 + W
    d.text((x + 4, y + 4), "TILTED AS PLACED", font=font(15, False), fill=DIM)
    panel(s, render(str(pattern).format("placed")), x, y + 26, W, 420)
    y += 26 + 420
    d.text((x + 4, y + 4), "GAME SIZE, CAMERA 25, 2x ENLARGED", font=font(15, False), fill=DIM)
    panel(s, render(str(pattern).format("game-z25"), NAVY, game), x, y + 26, W, 300, NAVY, Image.NEAREST)
y = 70 + (26 + W) + (26 + 420) + (26 + 300)
d.text((pad + 4, y + 6), "THE TEXTURES: flat colour comes from the mesh's palette region; only these four masks are images", font=font(15, False), fill=DIM)
masks = (("Region (livery in bone)", PILOT / "region/layers/Ink.png"), ("Shadow (brush)", PILOT / "worn/layers/Shadow.png"),
         ("Light (brush)", PILOT / "worn/layers/Light.png"), ("Ink, clean (hatching, bolts)", PILOT / "clean/layers/Ink.png"),
         ("Ink, worn (plus scorches, pocks, edges)", PILOT / "worn/layers/Ink.png"))
for i, (text, path) in enumerate(masks):
    x = pad + i * (small + 96)
    im = Image.open(path).convert("L")
    im = Image.eval(im, lambda v: min(255, v * 3)).convert("RGB")
    panel(s, im, x, y + 30, small, small, (0, 0, 0))
    d.text((x + small + 6, y + 34), "\n".join(text.replace(" (", "\n(").split("\n")), font=font(14, False), fill=DIM)
OUT.parent.mkdir(parents=True, exist_ok=True)
s.save(OUT)
print("SHEET", OUT)
