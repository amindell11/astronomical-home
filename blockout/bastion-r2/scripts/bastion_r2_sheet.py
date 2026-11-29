"""Massing sheets for the Bastion line pilot.

Run: python bastion_sheet.py <renders dir> <sheets dir>
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SRC, DST = Path(sys.argv[1]), Path(sys.argv[2])
NAVY = (10, 12, 28)
INK_TEXT = (232, 228, 216)
DIM_TEXT = (128, 134, 160)
RULE = (52, 58, 86)
CELL, PAD, HEAD = 480, 28, 92
VIEWS = [("aim0", "TOP, AIM 0°"), ("aim120", "TOP, AIM 120°"), ("aim235", "TOP, AIM 235°"), ("tilt", "TILTED 28°"),
         ("reverse", "REVERSE"), ("edge", "EDGE-ON (PLAY PLANE IS THE HEAD'S BASE)"), ("tumble1", "TUMBLE 1"), ("tumble2", "TUMBLE 2")]
FACTS = json.loads((SRC / "facts.json").read_text())


def font(size, bold=False):
    for name in ("bahnschrift.ttf", "segoeui.ttf", "arial.ttf"):
        try:
            f = ImageFont.truetype(f"C:/Windows/Fonts/{name}", size)
        except OSError:
            continue
        if name == "bahnschrift.ttf":
            try:
                f.set_variation_by_name("SemiBold Condensed" if bold else "Light Condensed")
            except Exception:
                pass
        return f
    return ImageFont.load_default()


def load(path, size=None):
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    rgb, a = im[..., :3], im[..., 3:]
    comp = rgb * a + (np.array(NAVY, np.float32) / 255) * (1 - a)
    mask = ((rgb.max(axis=2) > 0.97) & (a[..., 0] > 0.5)).astype(np.float32)[..., None]
    src = rgb * mask
    bloom = cv2.GaussianBlur(src, (0, 0), 7) * 0.9 + cv2.GaussianBlur(src, (0, 0), 22) * 0.55
    comp = 1 - (1 - comp) * (1 - np.clip(bloom, 0, 1))
    out = Image.fromarray((np.clip(comp, 0, 1) * 255).astype(np.uint8))
    return out.resize(size, Image.LANCZOS) if size else out


def label(d, xy, text, size=17, fill=DIM_TEXT, bold=False):
    d.text(xy, text, font=font(size, bold), fill=fill)


def blank(w, h, title, sub):
    s = Image.new("RGB", (w, h), NAVY)
    d = ImageDraw.Draw(s)
    label(d, (PAD, 20), title, 34, INK_TEXT, bold=True)
    label(d, (PAD, 60), sub, 19)
    d.line([(PAD, HEAD - 4), (w - PAD, HEAD - 4)], fill=RULE, width=1)
    return s, d


def piece_sheet(tag):
    f = FACTS[tag]
    width = PAD * 2 + CELL * 4
    gw = (width - PAD * 3) // 2
    gh = round(gw * 720 / 1280)
    s, d = blank(width, HEAD + CELL * 2 + 64 + gh + PAD, f["title"], f["sub"])
    for i, (view, text) in enumerate(VIEWS):
        x, y = PAD + (i % 4) * CELL, HEAD + (i // 4) * CELL
        s.paste(load(SRC / f"{tag}-{view}.png", (CELL, CELL)), (x, y))
        label(d, (x + 8, y + 8), text)
    y = HEAD + CELL * 2
    d.line([(PAD, y + 8), (width - PAD, y + 8)], fill=RULE, width=1)
    sx, sy, sz = f["size_u"]
    label(d, (PAD, y + 20), f"GAME SIZE: 1280x720 frames shown at {gw / 1280:.0%}. Left: camera size 25 (widest), "
          f"placed flat. Right: size 15, tilted. Beside it the armory blockout (29 u, in the same clay) and the player ship (teal, 2 u). "
          f"Piece {sx:g} x {sy:g} x {sz:g} u, {f['tris']} tris.", 16)
    y += 56
    for i, name in enumerate(("game-z25", "game-z15-tilt")):
        s.paste(load(SRC / f"{tag}-{name}.png", (gw, gh)), (PAD + i * (gw + PAD), y))
    s.save(DST / f"{tag}-sheet.png")


def combined(tags):
    big = 420
    cols = 4
    rows = -(-len(tags) // cols)
    width = PAD * 2 + big * cols
    s, d = blank(width, HEAD + rows * (big + 30) + 40 + 2 * 380 + PAD, "BASTION ASTEROID TURRET  /  MASSING ROUND 2",
                 "Bastion red clay, no dress. Three rocks, the same flat swivel head. Below, true game size "
                 "(camera size 25, 1280x720) beside the ship.")
    for i, tag in enumerate(tags):
        x, y = PAD + (i % cols) * big, HEAD + (i // cols) * (big + 30)
        s.paste(load(SRC / f"{tag}-tilt.png", (big, big)), (x, y + 26))
        label(d, (x + 4, y + 4), FACTS[tag]["title"].replace("  /  ", " / "), 15, INK_TEXT)
    y = HEAD + rows * (big + 30) + 10
    d.line([(PAD, y), (width - PAD, y)], fill=RULE, width=1)
    label(d, (PAD, y + 10), "TRUE GAME SIZE AT THE WIDEST ZOOM (crops of the size-25 frames, 1:1 pixels)", 16)
    y += 40
    cw, ch = (width - PAD * 2) // 4, 380
    for i, tag in enumerate(tags):
        im = load(SRC / f"{tag}-game-z25.png")
        crop = im.crop((640 - cw // 2 - 200, 360 - ch // 2, 640 + cw // 2 - 200, 360 + ch // 2))
        x, yy = PAD + (i % 4) * cw, y + (i // 4) * ch
        s.paste(crop, (x, yy))
        d.rectangle([x, yy, x + cw - 1, yy + ch - 1], outline=RULE)
        label(d, (x + 6, yy + 6), tag, 14)
    s.save(DST / "bastion-r2-combined-sheet.png")


DST.mkdir(parents=True, exist_ok=True)
tags = list(FACTS)
for t in tags:
    piece_sheet(t)
combined(tags)
print("SHEETS", [p.name for p in DST.glob("*.png")])
