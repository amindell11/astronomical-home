# Unlabelled strip, scored maps. Same ink in every row: hulls as nose-triangles,
# every tow rope in the world as a pale line, shots as small pale dots, trails faint.
# Usage: python strip18b.py framesTop.json framesBot.json out.png t1..t6
import json, sys, math
from PIL import Image, ImageDraw

top = json.load(open(sys.argv[1])); bot = json.load(open(sys.argv[2]))
times = [float(v) for v in sys.argv[4:]]
W, H = 560, 460
img = Image.new('RGB', (W * len(times), H * 2), (10, 12, 16))
d = ImageDraw.Draw(img, 'RGBA')
COL = {1: (64, 224, 208), 2: (160, 160, 160), 3: (255, 150, 50), 4: (255, 80, 160)}

def draw_row(frames, row):
    yo = row * H
    def xy(pan, x, y):
        return pan * W + (x + 170) / 340 * W, yo + H - (y + 140) / 280 * H
    for pan, tmax in enumerate(times):
        d.rectangle([pan * W, yo, pan * W + W - 1, yo + H - 1], outline=(45, 50, 60))
        sel = [f for f in frames if f['t'] <= tmax]
        if not sel: continue
        n = len(sel[0]['s'])
        for i in range(n):
            side = sel[0]['s'][i][0]; col = COL.get(side, (200, 200, 200))
            pts = [xy(pan, f['s'][i][1], f['s'][i][2]) for f in sel if len(f['s']) > i]
            if len(pts) > 1: d.line(pts, fill=col + (55,), width=1)
        hp = [xy(pan, f['h'][0], f['h'][1]) for f in sel]
        if len(hp) > 1: d.line(hp, fill=(255, 255, 255, 70), width=1)
        last = sel[-1]
        for (x, y) in last.get('g', []):
            cx, cy = xy(pan, x, y); d.ellipse([cx - 1.5, cy - 1.5, cx + 1.5, cy + 1.5], fill=(255, 240, 180))
        for (ax, ay, bx, by) in last.get('r', []):
            d.line([xy(pan, ax, ay), xy(pan, bx, by)], fill=(230, 230, 220), width=2)
        def tri(cx, cy, yaw, col, R=7):
            # petri heading: nose = (-sin yaw, cos yaw)
            nx, ny = -math.sin(yaw), math.cos(yaw)
            px, py = -ny, nx
            pts = [(cx + nx * R * (H / 280) * 1.6, cy - ny * R * (H / 280) * 1.6),
                   (cx - nx * R + px * R * .55, cy + ny * R - py * R * .55),
                   (cx - nx * R - px * R * .55, cy + ny * R + py * R * .55)]
            # note screen y flips; approximate with direct transform points above
            d.polygon(pts, fill=col, outline=(0, 0, 0))
        for s in last['s']:
            side, x, y, alive, ward = s[0], s[1], s[2], s[3], s[4]
            yaw = s[5] if len(s) > 5 else 0
            col = COL.get(side, (200, 200, 200)); cx, cy = xy(pan, x, y)
            if ward:
                d.rectangle([cx - 7, cy - 7, cx + 7, cy + 7], fill=col, outline=(255, 255, 255), width=2)
            elif alive:
                # triangle in world coords then transform each vertex
                nx, ny = -math.sin(yaw), math.cos(yaw); px, py = -ny, nx; R = 4.2
                vs = [(x + nx * R * 1.7, y + ny * R * 1.7), (x - nx * R + px * R * .6, y - ny * R + py * R * .6), (x - nx * R - px * R * .6, y - ny * R - py * R * .6)]
                d.polygon([xy(pan, vx, vy) for vx, vy in vs], fill=col, outline=(0, 0, 0))
            else:
                d.line([cx - 5, cy - 5, cx + 5, cy + 5], fill=col, width=2)
                d.line([cx - 5, cy + 5, cx + 5, cy - 5], fill=col, width=2)
        if last['h'][2]:
            x, y = last['h'][0], last['h'][1]; yaw = last['h'][3] if len(last['h']) > 3 else 0
            nx, ny = -math.sin(yaw), math.cos(yaw); px, py = -ny, nx; R = 4.6
            vs = [(x + nx * R * 1.7, y + ny * R * 1.7), (x - nx * R + px * R * .6, y - ny * R + py * R * .6), (x - nx * R - px * R * .6, y - ny * R - py * R * .6)]
            d.polygon([xy(pan, vx, vy) for vx, vy in vs], fill=(255, 255, 255), outline=(0, 0, 0))

draw_row(top, 0); draw_row(bot, 1)
img.save(sys.argv[3])
print('wrote', sys.argv[3], img.size)
