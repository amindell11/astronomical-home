# Unlabelled strip from a match18 FRAMES json. Usage:
#   python strip18.py frames.json out.png t1 t2 ... t6
# Ships tuple in frames: [side, x, y, alive, ward]. No text anywhere.
import json, sys
from PIL import Image, ImageDraw

frames = json.load(open(sys.argv[1]))
times = [float(v) for v in sys.argv[3:]] or [10, 30, 50, 70, 90, 120]
W, H = 340, 280
img = Image.new('RGB', (W * len(times), H), (10, 12, 16))
d = ImageDraw.Draw(img, 'RGBA')
COL = {1: (64, 224, 208), 2: (150, 150, 150), 3: (255, 150, 50), 4: (255, 80, 160)}
def xy(pan, x, y):
    return pan * W + (x + 170) / 340 * W, H - (y + 140) / 280 * H

for pan, tmax in enumerate(times):
    d.rectangle([pan * W, 0, pan * W + W - 1, H - 1], outline=(45, 50, 60))
    sel = [f for f in frames if f['t'] <= tmax]
    if not sel: continue
    # trails: connect consecutive positions of each ship index
    n = len(sel[0]['s'])
    for i in range(n):
        side = sel[0]['s'][i][0]
        col = COL.get(side, (200, 200, 200))
        pts = [xy(pan, f['s'][i][1], f['s'][i][2]) for f in sel if len(f['s']) > i]
        if len(pts) > 1: d.line(pts, fill=col + (70,), width=1)
    hpts = [xy(pan, f['h'][0], f['h'][1]) for f in sel]
    if len(hpts) > 1: d.line(hpts, fill=(255, 255, 255, 90), width=1)
    last = sel[-1]
    for s in last['s']:
        side, x, y, alive, ward = s
        col = COL.get(side, (200, 200, 200))
        cx, cy = xy(pan, x, y)
        r = 4 if ward else 3
        if alive:
            d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col, outline=(0, 0, 0))
        else:
            d.line([cx - r, cy - r, cx + r, cy + r], fill=col, width=1)
            d.line([cx - r, cy + r, cx + r, cy - r], fill=col, width=1)
    if last['h'][2]:
        cx, cy = xy(pan, last['h'][0], last['h'][1])
        d.ellipse([cx - 3, cy - 3, cx + 3, cy + 3], fill=(255, 255, 255), outline=(0, 0, 0))
img.save(sys.argv[2])
print('wrote', sys.argv[2], img.size)
