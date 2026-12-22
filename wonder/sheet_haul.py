# One haul, six moments, each panel drawn as its own image and pasted (no bleed between panels).
# Camera/panel/at/wide copied from lead/steal/film.py. No text.
# Usage: python sheet_haul.py frames.json out.png t0 t1 ... t5
import json, math, sys
import numpy as np
from PIL import Image, ImageDraw

v = json.load(open(sys.argv[1])); times = [float(x) for x in sys.argv[3:]]
W, H, SS = 800, 450, 1
wrap = lambda a: (a + math.pi) % (2 * math.pi) - math.pi
C = {'you': (127, 212, 255), 'them': (255, 110, 170), 'hull': (214, 220, 230)}

def lerp(a, b, u):
    B = {s[0]: s for s in b['s']}; S = []
    for s in a['s']:
        q = B.get(s[0], s); S.append([s[0], s[1], s[2] + (q[2] - s[2]) * u, s[3] + (q[3] - s[3]) * u, s[4] + wrap(q[4] - s[4]) * u, s[5]])
    dt = (b['t'] - a['t']) * u; g = []
    for r in a['r']:
        n = lambda x, y: min(S, key=lambda s: (s[2] - x) ** 2 + (s[3] - y) ** 2); i, j = n(r[0], r[1]), n(r[2], r[3]); g.append([i[2], i[3], j[2], j[3]])
    return dict(t=a['t'] + dt, hit=-99, s=S, r=g, q=[[x + vx * dt, y + vy * dt, vx, vy, c] for x, y, vx, vy, c in a['q']])

def at(fr, t):
    k = max(0, min(len(fr) - 2, int(np.searchsorted([f['t'] for f in fr], t)) - 1)); a, b = fr[k], fr[k + 1]
    return lerp(a, b, min(1, max(0, (t - a['t']) / (b['t'] - a['t']))))

def wide(v, t):
    X = []
    for u in np.linspace(-.8, .8, 9):
        fr = v['frames']; f = at(fr, min(max(t + u, fr[0]['t']), fr[-1]['t'] - .001))
        hulls = [s for s in f['s'] if s[1] == 'hull']
        h = hulls[0] if hulls else f['s'][0]; me = next((s for s in f['s'] if s[0] == 0), h)
        dx, dy = abs(h[2] - me[2]), abs(h[3] - me[3]); X.append([(h[2] + me[2]) / 2, (h[3] + me[3]) / 2, max(34, dy / 2 + 17, (dx / 2 + 17) * 9 / 16)])
    return list(np.mean(X, 0))

def panel(f, rocks):
    im = Image.new('RGB', (W * SS, H * SS), '#0b0e14'); d = ImageDraw.Draw(im); cx, cy, h = f['c']; k = H * SS / 2 / h
    X = lambda x: (x - cx) * k + W * SS / 2; Y = lambda y: (cy - y) * k + H * SS / 2
    for x, y, r in rocks:
        if abs(x - cx) < h * 2 + r and abs(y - cy) < h + r + 2: d.ellipse([X(x - r), Y(y + r), X(x + r), Y(y - r)], fill='#222a38')
    for a, b, c, e in f['r']: d.line([X(a), Y(b), X(c), Y(e)], fill='#8a97a8', width=2 * SS)
    for id, kd, x, y, yaw, th in f['s']:
        n = (-math.sin(yaw), math.cos(yaw)); p = (n[1], -n[0]); A = lambda q, s: (X(x + n[0] * q + p[0] * s), Y(y + n[1] * q + p[1] * s))
        if kd == 'hull': d.polygon([A(2.4, .6), A(1.1, 1.9), A(-1.7, 1.6), A(-.8, .2), A(-2.3, -1.2), A(.3, -1.9)], fill=C[kd]); continue
        if th > .08: d.polygon([A(-1.6, .9), A(-3.2 - 2.6 * th, 0), A(-1.6, -.9)], fill='#ffe08a')
        d.polygon([A(3.9, 0), A(-2, 2), A(-1.1, 0), A(-2, -2)], fill=C[kd])
    for x, y, vx, vy, s in f['q']:
        L = math.hypot(vx, vy) or 1; d.line([X(x), Y(y), X(x - vx / L * 2.5), Y(y - vy / L * 2.5)], fill=C['them'] if s else C['you'], width=2 * SS)
    return im

fr = v['frames']; G = 8; w2, h2 = 640, 360
o = Image.new('RGB', (w2 * 3 + G * 2, h2 * 2 + G), '#3a4456')
for i, t in enumerate(times):
    tt = min(t, fr[-1]['t'] - .05); f = at(fr, tt); f['c'] = wide(v, min(tt, fr[-1]['t'] - 1))
    im = panel(f, v['rocks']).resize((w2, h2), Image.LANCZOS)
    o.paste(im, ((i % 3) * (w2 + G), (i // 3) * (h2 + G)))
o.save(sys.argv[2]); print('wrote', sys.argv[2], o.size)
