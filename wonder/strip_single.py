# Stranger strip for the single-crew let-go: new crew above, today's below;
# left = just before let-go, right = seconds after. Drawn through the game's
# own camera (opus/r4/screen.mjs centres/half-widths recorded in the frames).
# No text. Same ink in both rows.
# Usage: python strip_single.py framesNew.json framesToday.json out.png tBefore tAfter faction
import json, sys, math
from PIL import Image, ImageDraw

new = json.load(open(sys.argv[1])); tod = json.load(open(sys.argv[2]))
tBN, tAN, tBT, tAT = (float(v) for v in sys.argv[4:8])
faction = sys.argv[8] if len(sys.argv) > 8 else 'bastion'
CREW = (255, 150, 50) if faction == 'bastion' else (255, 80, 160)
W, H = 640, 360
img = Image.new('RGB', (W * 2, H * 2), (10, 12, 16))
d = ImageDraw.Draw(img, 'RGBA')

def panel(frames, t, px0, py0):
    f = min(frames, key=lambda f: abs(f['t'] - t))
    cam = f['cam']
    def xy(x, y):
        return px0 + (x - (cam['x'] - cam['wide'])) / (2 * cam['wide']) * W, py0 + H - (y - (cam['y'] - cam['half'])) / (2 * cam['half']) * H
    d.rectangle([px0, py0, px0 + W - 1, py0 + H - 1], outline=(45, 50, 60))
    def tri(x, y, yaw, col, R=1.6):
        nx, ny = -math.sin(yaw), math.cos(yaw); px, py = -ny, nx
        vs = [(x + nx * R * 1.7, y + ny * R * 1.7), (x - nx * R + px * R * .6, y - ny * R + py * R * .6), (x - nx * R - px * R * .6, y - ny * R - py * R * .6)]
        d.polygon([xy(vx, vy) for vx, vy in vs], fill=col, outline=(0, 0, 0))
    for (x, y) in f.get('g', []):
        cx, cy = xy(x, y); d.ellipse([cx - 2, cy - 2, cx + 2, cy + 2], fill=(255, 240, 180))
    for (ax, ay, bx, by) in f.get('r', []):
        d.line([xy(ax, ay), xy(bx, by)], fill=(235, 235, 225), width=3)
    for s in f['s']:
        side, x, y, alive, ward = s[0], s[1], s[2], s[3], s[4]; yaw = s[5] if len(s) > 5 else 0
        cx, cy = xy(x, y)
        if side == 2:
            d.rectangle([cx - 7, cy - 7, cx + 7, cy + 7], fill=(165, 165, 165), outline=(240, 240, 240), width=2)
        elif alive:
            tri(x, y, yaw, CREW)
        else:
            d.line([cx - 7, cy - 7, cx + 7, cy + 7], fill=CREW, width=2); d.line([cx - 7, cy + 7, cx + 7, cy - 7], fill=CREW, width=2)
    if f['h'][2]: tri(f['h'][0], f['h'][1], f['h'][3] if len(f['h']) > 3 else 0, (255, 255, 255), 1.8)

panel(new, tBN, 0, 0); panel(new, tAN, W, 0)
panel(tod, tBT, 0, H); panel(tod, tAT, W, H)
img.save(sys.argv[3])
print('wrote', sys.argv[3], img.size)
