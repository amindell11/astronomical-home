"""python meet_sheet.py <frames.json> <sheet.png> <key.json> <shuffle seed>. The camera sits on you, 45 u each way. Shots are the colour of whoever fired them. A red ring means you were hit in the last second. Rows are shuffled; the key is written, not printed."""
import json, sys, math, random
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt; from matplotlib.patches import Polygon, Circle, Rectangle
D = json.load(open(sys.argv[1])); random.Random(int(sys.argv[4])).shuffle(D); T = [2.5, 3.5, 6.5, 7.5, 8.2, 9, 10, 11.5, 13, 16, 19.5, 21]; BG = '#0b0e14'; C = {'you': '#7fd4ff', 'them': '#7dffa8', 'other': '#ff8fc7', 'left': '#8f7a86', 'hull': '#9aa3b2'}
fig, ax = plt.subplots(len(D), len(T), figsize=(2.05 * len(T), 2.1 * len(D)), facecolor=BG)
for row, d in enumerate(D):
    end = d['fr'][-1]['t']; top = (d['fr'][0]['sh'], d['fr'][0]['hl'])
    for a, t in zip(ax[row], T):
        a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal'); [s.set_color('#2a3344') for s in a.spines.values()]
        if row == 0: a.set_title(f'{t:g} s', color='#8a97a8', fontsize=10)
        if t > end + .2: a.text(.5, .5, 'dead', transform=a.transAxes, color='#ff7a5d', ha='center', va='center', fontsize=12); continue
        f = min(d['fr'], key=lambda f: abs(f['t'] - t)); past = [g for g in d['fr'] if f['t'] - 1 <= g['t'] <= f['t']]; me = [q for q in f['s'] if q[0] == 0]; cx, cy = (me[0][2], me[0][3]) if me else (0, 0); a.set_xlim(cx - 45, cx + 45); a.set_ylim(cy - 45, cy + 45)
        for x, y, r in d['rocks']: a.add_patch(Circle((x, y), r, color='#222a38'))
        for i, k, x, y, yaw, th in f['s']:
            tr = [q for g in past for q in g['s'] if q[0] == i]; a.plot([q[2] for q in tr], [q[3] for q in tr], color=C[k], lw=.8, alpha=.45)
            n = (-math.sin(yaw), math.cos(yaw)); p = (n[1], -n[0]); at = lambda f, s: (x + n[0] * f + p[0] * s, y + n[1] * f + p[1] * s)
            if k == 'hull': a.add_patch(Polygon([at(3.4, .8), at(1.5, 2.6), at(-2.4, 2.2), at(-1.2, .3), at(-3.2, -1.6), at(.4, -2.6)], color=C[k])); continue
            if th > .08: a.add_patch(Polygon([at(-2.2, 1.2), at(-4.4 - 3.5 * th, 0), at(-2.2, -1.1)], color='#ffa63d'))
            a.add_patch(Polygon([at(4.4, 0), at(-2.2, 2.2), at(-1.2, 0), at(-2.2, -2.2)], color=C[k]))
        for x, y, vx, vy, s in f['q']: L = math.hypot(vx, vy); a.plot([x, x - vx / L * 2.5], [y, y - vy / L * 2.5], color={0: '#7fd4ff', 1: '#7dffa8', 3: '#ff8fc7'}[s], lw=1.6)
        if me and f['t'] - f['hit'] <= 1: a.add_patch(Circle((cx, cy), 7, fill=False, color='#ff5a4d', lw=1.6))
        for j, (v, m, c) in enumerate(((f['sh'], top[0], '#7fd4ff'), (f['hl'], top[1], '#c9d3df'))): a.add_patch(Rectangle((cx - 42, cy - 40 - 3 * j), 24, 1.6, color='#1b2230')); a.add_patch(Rectangle((cx - 42, cy - 40 - 3 * j), 24 * max(0, v) / m, 1.6, color=c))
    ax[row][0].text(-.04, .5, 'ABCDEFGHIJ'[row], transform=ax[row][0].transAxes, color='#e6edf6', fontsize=15, ha='right', va='center')
plt.subplots_adjust(left=.016, right=.998, top=.965, bottom=.005, wspace=.03, hspace=.03); plt.savefig(sys.argv[2], dpi=100, facecolor=BG); json.dump({'ABCDEFGHIJ'[i]: {'crew': d['crew'], 'map': d['seed'], **d['r']} for i, d in enumerate(D)}, open(sys.argv[3], 'w'), indent=1)
