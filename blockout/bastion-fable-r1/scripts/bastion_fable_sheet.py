"""Sheets for the Bastion line kit, Fable round 1: concept comparisons, per-piece massing sheets, a combined sheet.

Run: python bastion_fable_sheet.py <renders dir> <sheets dir> <concept png> [compare]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

SRC, DST, CONCEPT = Path(sys.argv[1]), Path(sys.argv[2]), Path(sys.argv[3])
ONLY_COMPARE = "compare" in sys.argv[4:]
NAVY = (10, 12, 28)
INK_TEXT = (232, 228, 216)
DIM_TEXT = (128, 134, 160)
RULE = (52, 58, 86)
CELL, PAD, HEAD = 480, 28, 92
VIEWS = [("top", "TOP (GAME CAMERA)"), ("tilt", "TILTED 28°"), ("reverse", "REVERSE"), ("edge", "EDGE-ON"),
         ("side", "SIDE"), ("tumble1", "TUMBLE 1"), ("tumble2", "TUMBLE 2"), ("tumble3", "TUMBLE 3")]
# Crop of each piece on the concept sheet (1536x1024).
CROPS = {"turret": (1110, 30, 1500, 450), "shield-node": (60, 500, 490, 940), "cover-slab": (20, 110, 520, 460),
         "garrison-dock": (510, 60, 1070, 430), "terrain-mine": (550, 530, 940, 920)}
LABELS = {"aim0": "TOP (GAME CAMERA), AIM 0", "aim120": "TOP, AIM 120", "aim235": "TOP, AIM 235"}
LABELS.update(dict(VIEWS))
TAGS = list(CROPS)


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


def load(path, size=None, bg=NAVY):
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32) / 255
    rgb, a = im[..., :3], im[..., 3:]
    comp = rgb * a + (np.array(bg, np.float32) / 255) * (1 - a)
    mask = ((rgb.max(axis=2) > 0.97) & (a[..., 0] > 0.5)).astype(np.float32)[..., None]
    src = rgb * mask
    k = im.shape[1] / 640
    bloom = cv2.GaussianBlur(src, (0, 0), 7 * k) * 0.9 + cv2.GaussianBlur(src, (0, 0), 22 * k) * 0.55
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


def fit(im, box):
    k = min(box[0] / im.width, box[1] / im.height)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def trim(path, margin=40):
    """The render cropped to its alpha bounds plus a margin, over the concept's navy."""
    raw = Image.open(path).convert("RGBA")
    x0, y0, x1, y1 = raw.getbbox()
    box = (max(0, x0 - margin), max(0, y0 - margin), min(raw.width, x1 + margin), min(raw.height, y1 + margin))
    return load(path, bg=(17, 19, 44)).crop(box)


def compare(tag, title):
    side = 860
    s, d = blank(PAD * 3 + side * 2, HEAD + 40 + side + PAD, f"{title}  /  CONCEPT VS MODEL",
                 "Left: the crop of concepts/r1/p6-bastion-line-kit-1.png. Right: the model from a matching "
                 "three-quarter angle, station clay and ink.")
    concept = fit(Image.open(CONCEPT).convert("RGB").crop(CROPS[tag]), (side, side))
    model = fit(trim(SRC / f"{tag}-concept-view.png"), (side, side))
    for i, (im, text, bg) in enumerate(((concept, "CONCEPT", (17, 19, 44)), (model, "MODEL", (17, 19, 44)))):
        x, y = PAD + i * (side + PAD), HEAD + 34
        d.rectangle([x, y, x + side - 1, y + side - 1], fill=bg)
        s.paste(im, (x + (side - im.width) // 2, y + (side - im.height) // 2))
        label(d, (x + 4, HEAD + 6), text, 18, INK_TEXT)
    s.save(DST / f"{tag}-vs-concept.png")


def piece_sheet(tag, f):
    width = PAD * 2 + CELL * 4
    gw = (width - PAD * 3) // 2
    gh = round(gw * 720 / 1280)
    s, d = blank(width, HEAD + CELL * 2 + 64 + gh + PAD, f["title"], f["sub"])
    order = [v for v in ("aim0", "top", "tilt", "aim120", "aim235", "reverse", "edge", "side", "tumble1", "tumble2",
                         "tumble3") if v in f["views"]]
    for i, (view, text) in enumerate((v, LABELS[v]) for v in order):
        x, y = PAD + (i % 4) * CELL, HEAD + (i // 4) * CELL
        s.paste(load(SRC / f"{tag}-{view}.png", (CELL, CELL)), (x, y))
        if view in ("top", "aim0") and f["cover"]:
            text += ", CYAN = COLLIDER FOOTPRINT"
        label(d, (x + 8, y + 8), text)
    y = HEAD + CELL * 2
    d.line([(PAD, y + 8), (width - PAD, y + 8)], fill=RULE, width=1)
    sx, sy, sz = f["size_u"]
    label(d, (PAD, y + 20), f"GAME SIZE: 1280x720 frames shown at {gw / 1280:.0%}. Left: camera size 25 (widest), "
          f"placed flat. Right: size 15, tilted. Beside it the armory blockout in Bastion red (29 u) and the player ship "
          f"(teal, 2 u). Piece {sx:g} x {sy:g} x {sz:g} u, {f['tris']} tris.", 16)
    y += 56
    for i, name in enumerate(("game-z25", "game-z15-tilt")):
        s.paste(load(SRC / f"{tag}-{name}.png", (gw, gh)), (PAD + i * (gw + PAD), y))
    s.save(DST / f"{tag}-sheet.png")


def combined(facts):
    big, ch = 400, 400
    width = PAD * 2 + big * 5
    s, d = blank(width, HEAD + (big + 30) * 2 + 50 + ch + PAD, "BASTION LINE KIT  /  FABLE ROUND 1",
                 "Row 1: the nearest piece on concept sheet P6-1. Row 2: the model, re-cut for the rulings (floating or on "
                 "an asteroid, flat turret, no walls). Row 3: true game size (camera size 25, 1:1 pixels).")
    sheet = Image.open(CONCEPT).convert("RGB")
    for i, tag in enumerate(TAGS):
        x = PAD + i * big
        for row, im in enumerate((sheet.crop(CROPS[tag]), trim(SRC / f"{tag}-concept-view.png"))):
            y = HEAD + row * (big + 30)
            d.rectangle([x, y + 26, x + big - 9, y + 26 + big - 1], fill=(17, 19, 44))
            im = fit(im, (big - 8, big))
            s.paste(im, (x + (big - 8 - im.width) // 2, y + 26 + (big - im.height) // 2))
        label(d, (x + 4, HEAD + 4), facts[tag]["title"].replace("  /  ", " / ") + "  (concept)", 15, INK_TEXT)
        label(d, (x + 4, HEAD + big + 34), "model", 15, INK_TEXT)
    y = HEAD + (big + 30) * 2 + 10
    d.line([(PAD, y), (width - PAD, y)], fill=RULE, width=1)
    label(d, (PAD, y + 10), "TRUE GAME SIZE AT THE WIDEST ZOOM (crops of the size-25 frames, 1:1 pixels)", 16)
    y += 40
    cw = (width - PAD * 2) // 5
    for i, tag in enumerate(TAGS):
        im = load(SRC / f"{tag}-game-z25.png")
        crop = im.crop((640 - cw // 2 - 190, 360 - ch // 2, 640 + cw // 2 - 190, 360 + ch // 2))
        x = PAD + i * cw
        s.paste(crop, (x, y))
        d.rectangle([x, y, x + cw - 1, y + ch - 1], outline=RULE)
        label(d, (x + 6, y + 6), tag, 14)
    s.save(DST / "bastion-fable-r1-combined-sheet.png")


DST.mkdir(parents=True, exist_ok=True)
TITLES = {"turret": "ASTEROID TURRET (concept: turret tower)", "shield-node": "SHIELD-LINK NODE (concept: emitter)",
          "cover-slab": "COVER SLAB (concept: wall segment)", "garrison-dock": "GARRISON DOCK (concept: gate)",
          "terrain-mine": "TERRAIN MINE (concept: spiked mine)"}
for t in TAGS:
    compare(t, TITLES[t])
if not ONLY_COMPARE:
    FACTS = json.loads((SRC / "facts.json").read_text())
    for t in TAGS:
        piece_sheet(t, FACTS[t])
    combined(FACTS)
print("SHEETS", sorted(p.name for p in DST.glob("*.png")))
