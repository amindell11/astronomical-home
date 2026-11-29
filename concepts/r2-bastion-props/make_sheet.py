"""Contact sheets for the Bastion small-props concept round: the r3 baseline render(s) beside each concept.

Run: python make_sheet.py   (after the images are in out/)
"""
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
NAVY, TEXT, DIM = (10, 12, 28), (232, 228, 216), (128, 134, 160)
MANIFEST = json.loads((HERE / "prompts.json").read_text())
TITLES = {"p1-approach-buoys": "APPROACH BUOYS", "p2-clan-standard": "CLAN STANDARD", "p3-caltrops": "CALTROPS",
          "p4-power-conduit": "POWER CONDUIT", "p5-generator-pod": "GENERATOR POD", "p6-fuel-tanks": "FUEL TANKS",
          "p7-slab-bits-relay": "SLAB BITS AND RELAY PYLON", "p8-vignette": "VIGNETTE"}


def font(size):
    try:
        f = ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", size)
        f.set_variation_by_name("SemiBold Condensed")
        return f
    except Exception:
        return ImageFont.load_default()


def fit(im, w, h):
    k = min(w / im.width, h / im.height)
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)


def pair(pid, cw=1152, ch=768, bw=400):
    """Baseline column on the left, the concept on the right."""
    s = Image.new("RGB", (bw + cw + 36, ch + 52), NAVY)
    d = ImageDraw.Draw(s)
    d.text((12, 10), f"{TITLES[pid]}   /   left: round 3 baseline render   right: concept", font=font(24), fill=TEXT)
    bases = [Image.open(HERE / r).convert("RGB") for r in MANIFEST[pid]["refs"][2:]]
    y = 46
    for im in bases:
        im = fit(im, bw, (ch - 8 * (len(bases) - 1)) // len(bases))
        s.paste(im, (12 + (bw - im.width) // 2, y))
        y += im.height + 8
    s.paste(fit(Image.open(HERE / f"out/{pid}.png").convert("RGB"), cw, ch), (bw + 24, 46))
    return s


(HERE / "sheets").mkdir(exist_ok=True)
pairs = {}
for pid in MANIFEST:
    pairs[pid] = pair(pid)
    pairs[pid].save(HERE / f"sheets/{pid}-vs-baseline.png")
small = [fit(p, 1100, 600) for p in pairs.values()]
w, h = small[0].size
overall = Image.new("RGB", (w * 2 + 12, (h + 12) * 4), NAVY)
for i, im in enumerate(small):
    overall.paste(im, ((i % 2) * (w + 12), (i // 2) * (h + 12)))
overall.save(HERE / "sheets/r2-bastion-props-overall-sheet.png")
print("sheets", len(pairs) + 1)
