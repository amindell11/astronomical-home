"""Sheets for the Bastion props wear pass, Fable round 6.

Run: python bastion_fable_r6_sheet.py <renders dir> <sheets dir> <concepts/r2-bastion-props/out dir> <r5 renders dir> <r5 renders dir>
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SRC, DST, CONCEPTS, R4, R4B = (Path(a) for a in sys.argv[1:6])
NAVY, PANEL, TEXT, DIM, RULE = (10, 12, 28), (17, 19, 44), (232, 228, 216), (128, 134, 160), (52, 58, 86)
# Each prop's concept: file and the crop of the picked variant (1536x1024).
PICKS = {
    "buoy-a": ("p1-approach-buoys", (120, 10, 660, 470)),
    "buoy-b": ("p1-approach-buoys", (920, 430, 1450, 910)),
    "clan-standard": ("p2-clan-standard", (30, 20, 800, 490)),
    "caltrops": ("p3-caltrops", (10, 560, 800, 1015)),
    "conduit-run": ("p4-power-conduit", (10, 10, 800, 400)),
    "generator": ("p5-generator-pod", (10, 10, 630, 570)),
    "half-slab": ("p7-slab-bits-relay", (110, 20, 770, 350)),
    "relay": ("p7-slab-bits-relay", (840, 490, 1460, 1010)),
}
FACTS = json.loads((SRC / "facts.json").read_text())


def font(size, bold=True):
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name("SemiBold Condensed" if bold else "Light Condensed")
        return f
    except Exception:
        return ImageFont.load_default()


def load(path, bg=PANEL):
    """Composite a render over the panel colour and bloom its lamps."""
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    rgb, a = im[..., :3], im[..., 3:]
    comp = rgb * a + (np.array(bg, np.float32) / 255) * (1 - a)
    src = rgb * ((rgb.max(axis=2) > 0.97) & (a[..., 0] > 0.5)).astype(np.float32)[..., None]
    k = im.shape[1] / 640
    bloom = cv2.GaussianBlur(src, (0, 0), 6 * k) * 0.8 + cv2.GaussianBlur(src, (0, 0), 20 * k) * 0.45
    return Image.fromarray((np.clip(1 - (1 - comp) * (1 - np.clip(bloom, 0, 1)), 0, 1) * 255).astype(np.uint8))


def trim(path, margin=30):
    box = Image.open(path).convert("RGBA").getbbox()
    im = load(path)
    return im.crop((max(0, box[0] - margin), max(0, box[1] - margin), min(im.width, box[2] + margin),
                    min(im.height, box[3] + margin)))


def fit(im, w, h):
    k = min(w / im.width, h / im.height)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def concept(tag):
    name, box = PICKS[tag]
    return Image.open(CONCEPTS / f"{name}.png").convert("RGB").crop(box)


def panel(s, im, x, y, w, h):
    ImageDraw.Draw(s).rectangle([x, y, x + w - 1, y + h - 1], fill=PANEL)
    im = fit(im, w - 16, h - 16)
    s.paste(im, (x + (w - im.width) // 2, y + (h - im.height) // 2))


def compare(tag):
    """Concept, the unworn model, the worn and baked model; below, top, underside, as placed, and true game size."""
    big, small, pad = 620, 462, 14
    f = FACTS[tag]
    s = Image.new("RGB", (pad * 4 + big * 3, 96 + big + 30 + small + pad), NAVY)
    d = ImageDraw.Draw(s)
    d.text((pad, 14), f["title"] + "  /  CONCEPT, ROUND 5, ROUND 6 BOLD (FROM THE BAKED TEXTURE)", font=font(32), fill=TEXT)
    sx, sy, sz = f["size_u"]
    d.text((pad, 56), f"{f['sub']}  {sx:g} x {sy:g} x {sz:g} u, {f['tris']} tris, {f['paints']} painted parts.",
           font=font(18, False), fill=DIM)
    before = (R4B if (R4B / f"{tag}-hero.png").exists() else R4) / f"{tag}-hero.png"
    for i, im in enumerate((concept(tag), trim(before), trim(SRC / f"{tag}-hero.png"))):
        panel(s, im, pad + i * (big + pad), 96, big, big)
    y = 96 + big + 30
    game = load(SRC / f"{tag}-game-z25.png", NAVY).crop((640 - 320, 360 - 180, 640 + 240, 360 + 180))
    cells = (("STRAIGHT DOWN", trim(SRC / f"{tag}-top.png")), ("UNDERSIDE", trim(SRC / f"{tag}-underside.png")),
             ("AS PLACED, TILTED", trim(SRC / f"{tag}-placed.png")), ("GAME SIZE, CAMERA 25, 1:1", game))
    for i, (text, im) in enumerate(cells):
        x = pad + i * (small + pad + 3)
        panel(s, im, x, y, small, small)
        d.text((x + 6, y - 22), text, font=font(16, False), fill=DIM)
    s.save(DST / f"{tag}-vs-concept.png")


def combined():
    w, pad, tags = 300, 14, list(PICKS)
    s = Image.new("RGB", (pad * 2 + (w + 6) * len(tags), 90 + 3 * (w + 26) + pad), NAVY)
    d = ImageDraw.Draw(s)
    d.text((pad, 12), "BASTION PROPS, BOLD WEAR  /  FABLE ROUND 6", font=font(32), fill=TEXT)
    d.text((pad, 54), "Row 1: the picked concept variant. Row 2: the worn model, rendered from its baked texture. Row 3: true game size "
           "(camera 25, 1:1 pixels), tilted as placed, beside the ship.", font=font(18, False), fill=DIM)
    for i, tag in enumerate(tags):
        x = pad + i * (w + 6)
        game = load(SRC / f"{tag}-game-z25.png", NAVY).crop((640 - 280, 360 - 150, 640 + 20, 360 + 150))
        for row, im in enumerate((concept(tag), trim(SRC / f"{tag}-hero.png"), game)):
            panel(s, im, x, 90 + 22 + row * (w + 26), w, w)
        d.text((x + 4, 92), FACTS[tag]["title"].replace("BASTION PROP  /  ", ""), font=font(15), fill=TEXT)
    s.save(DST / "bastion-fable-r6-combined-sheet.png")


def vignette():
    a = Image.open(CONCEPTS / "p8-vignette.png").convert("RGB")
    b = load(SRC / "vignette.png", (13, 15, 34)).resize(a.size, Image.LANCZOS)
    s = Image.new("RGB", (a.width * 2 + 36, a.height + 60), NAVY)
    d = ImageDraw.Draw(s)
    d.text((12, 12), "VIGNETTE  /  left: concept p8   right: the round 6 worn models, from a baked mesh, and the round 2 gun buoy and dock, "
           "high three-quarter camera", font=font(26), fill=TEXT)
    s.paste(a, (12, 52))
    s.paste(b, (a.width + 24, 52))
    s.save(DST / "bastion-fable-r6-vignette-vs-concept.png")
    b.save(DST / "bastion-fable-r6-vignette.png")


DST.mkdir(parents=True, exist_ok=True)
for t in PICKS:
    compare(t)
combined()
if (SRC / "vignette.png").exists():
    vignette()
print("SHEETS", sorted(p.name for p in DST.glob("*.png")))
