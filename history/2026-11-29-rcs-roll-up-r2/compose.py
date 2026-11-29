"""Compose RCS roll-up stills and clips from capture frame dirs.

usage: compose.py <close_dir> <close_marks> <game_dir> <out_dir>
"""
import csv, os, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg

close_dir, close_marks, game_dir, out = sys.argv[1:5]
os.makedirs(out, exist_ok=True)
FF = imageio_ffmpeg.get_ffmpeg_exe()
COLS = ["today", "round 1: flame + small glow", "round 2: puff plume"]
try:
    FONT = ImageFont.truetype("arial.ttf", 28)
    SMALL = ImageFont.truetype("arial.ttf", 22)
except OSError:
    FONT = SMALL = ImageFont.load_default()

marks = {}
for line in open(close_marks):
    k, v = line.strip().split(",")
    marks.setdefault(k, int(v))


def frames(d):
    return sorted(f for f in os.listdir(d) if f.startswith("f_") and f.endswith(".png"))


def load(d, name):
    im = Image.open(os.path.join(d, name)).convert("RGB")
    a = np.asarray(im).copy()
    a[:140, :330] = a[200, 5]  # hide the FMOD debug box
    return Image.fromarray(a)


def bbox(d, names):
    lo = [10 ** 9, 10 ** 9]; hi = [0, 0]
    for n in names:
        a = np.asarray(load(d, n)).astype(int).sum(axis=2)
        ys, xs = np.nonzero(a > 90)
        if len(xs) == 0: continue
        lo = [min(lo[0], xs.min()), min(lo[1], ys.min())]
        hi = [max(hi[0], xs.max()), max(hi[1], ys.max())]
    pad = 30
    return (max(0, lo[0] - pad), max(0, lo[1] - pad), min(1920, hi[0] + pad), min(1080, hi[1] + pad))


def label(im, box_w, top=46, extra=None, cols=True):
    w, h = im.size
    canvas = Image.new("RGB", (w, h + top), (8, 8, 14))
    canvas.paste(im, (0, top))
    dr = ImageDraw.Draw(canvas)
    for i, c in enumerate(COLS if cols else []):
        cx = (i + 0.5) * w / 3
        tw = dr.textlength(c, font=FONT)
        dr.text((cx - tw / 2, 8), c, fill=(230, 230, 230), font=FONT)
    if extra:
        dr.text((10, top + 6), extra, fill=(200, 200, 120), font=SMALL)
    return canvas


# Stills: posed close-ups.
all_close = frames(close_dir)
poses = [("pose0", "level (0°), roll-in pair lit"), ("pose17", "mid-bank (17.5°), roll-in pair lit"),
         ("pose35", "max bank (35°), roll-in pair lit"), ("brake35", "max bank (35°), roll-back pair lit")]
pose_names = [all_close[marks[p] ] for p, _ in poses]
box = bbox(close_dir, pose_names)
tiles = []
for (p, text), n in zip(poses, pose_names):
    im = label(load(close_dir, n).crop(box), box[2] - box[0], extra=text)
    im.save(os.path.join(out, f"rcs-rollup-r2-{p}.png"))
    tiles.append(im)
sheet = Image.new("RGB", (tiles[0].width, sum(t.height for t in tiles)), (8, 8, 14))
y = 0
for t in tiles:
    sheet.paste(t, (0, y)); y += t.height
sheet.save(os.path.join(out, "rcs-rollup-r2-poses-sheet.png"))


def encode(d, names, crop, path, fps, scale=1.0, text=None, cols=True):
    tmp = path + ".frames"
    os.makedirs(tmp, exist_ok=True)
    for i, n in enumerate(names):
        im = load(d, n).crop(crop)
        if scale != 1.0:
            im = im.resize((int(im.width * scale) // 2 * 2, int(im.height * scale) // 2 * 2), Image.LANCZOS)
        im = label(im, im.width, extra=text, cols=cols)
        if im.height % 2: im = im.crop((0, 0, im.width, im.height - 1))
        if im.width % 2: im = im.crop((0, 0, im.width - 1, im.height))
        im.save(os.path.join(tmp, f"{i:05d}.png"))
    subprocess.run([FF, "-y", "-loglevel", "error", "-framerate", str(fps), "-i", os.path.join(tmp, "%05d.png"),
                    "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20", path], check=True)
    for f in os.listdir(tmp): os.remove(os.path.join(tmp, f))
    os.rmdir(tmp)


# Slow posed bank sweep, 0 to 35 degrees (roll-in pair) and back (roll-back pair).
sw = all_close[marks["sweep"]:marks["sweepEnd"]]
encode(close_dir, sw, bbox(close_dir, sw[::10]), os.path.join(out, "rcs-rollup-r2-sweep.mp4"), 30,
       text="posed bank sweep 0 to 35 deg (roll-in pair lit), then 35 to 0 (roll-back pair lit)")

# Close-up live flying (sim runs at 50 Hz: one frame per 0.02 s of game time).
live = all_close[marks["live"]:]
lbox = bbox(close_dir, live[::10])
encode(close_dir, live, lbox, os.path.join(out, "rcs-rollup-r2-closeup.mp4"), 50,
       text="strafe hold right, release, hold left, release, hard rolling, release (real time)")
encode(close_dir, live, lbox, os.path.join(out, "rcs-rollup-r2-closeup-half-speed.mp4"), 25, text="half speed")

# Game zoom.
g = frames(game_dir)
gbox = bbox(game_dir, g[::10])
encode(game_dir, g, gbox, os.path.join(out, "rcs-rollup-r2-game-zoom-crop.mp4"), 50,
       text="flight camera base zoom (ortho half-height 15), cropped, 1:1 pixels")
encode(game_dir, g, (0, 0, 1920, 1080), os.path.join(out, "rcs-rollup-r2-game-zoom-full.mp4"), 50, scale=0.5,
       text="full 1080p frame at half size; columns: today | flame + glow | flame + puff", cols=False)
print("done", out)
