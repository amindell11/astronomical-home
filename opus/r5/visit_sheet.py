"""python visit_sheet.py <frames.json> <sheet.png> <key.json> <shuffle seed>. Each panel is the game's own screen. Two fights, A and B, three visits each, seconds counted from the first ship on the screen. The key is written, not printed."""
import json, sys, math, random
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt; from matplotlib.patches import Polygon, Circle, Rectangle
D = json.load(open(sys.argv[1])); random.Random(int(sys.argv[4])).shuffle(D); T = [0.5, 2.5, 4.5, 6.5, 8.5, 11, 14]; BG = '#0b0e14'; C = {'you': '#7fd4ff', 'them': '#7dffa8', 'hull': '#9aa3b2'}
fig, ax = plt.subplots(6, len(T), figsize=(3.3 * len(T), 1.95 * 6 + .5), facecolor=BG)
for i, d in enumerate(D):
    for v, o in enumerate(d['V']):
        row = i * 3 + v
        for a, t in zip(ax[row], T):
            a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal'); [s.set_color('#2a3344') for s in a.spines.values()]
            if row == 0: a.set_title(f'{t:g} s', color='#8a97a8', fontsize=11)
            if not o['fr'] or t > o['fr'][-1]['t'] + .3: a.text(.5, .5, 'over', transform=a.transAxes, color='#ff7a5d', ha='center', va='center', fontsize=12); a.set_xlim(0, 16); a.set_ylim(0, 9); continue
            f = min(o['fr'], key=lambda f: abs(f['t'] - t)); past = [g for g in o['fr'] if f['t'] - 1 <= g['t'] <= f['t']]; cx, cy, H = f['c']; W = H * 16 / 9; a.set_xlim(cx - W, cx + W); a.set_ylim(cy - H, cy + H)
            for x, y, r in d['rocks']: a.add_patch(Circle((x, y), r, color='#222a38'))
            for id, k, x, y, yaw, th in f['s']:
                tr = [q for g in past for q in g['s'] if q[0] == id]; a.plot([q[2] for q in tr], [q[3] for q in tr], color=C[k], lw=.9, alpha=.45); n = (-math.sin(yaw), math.cos(yaw)); p = (n[1], -n[0]); at = lambda f, s: (x + n[0] * f + p[0] * s, y + n[1] * f + p[1] * s)
                if k == 'hull': a.add_patch(Polygon([at(2.4, .6), at(1.1, 1.9), at(-1.7, 1.6), at(-.8, .2), at(-2.3, -1.2), at(.3, -1.9)], color=C[k])); continue
                if th > .08: a.add_patch(Polygon([at(-1.6, .9), at(-3.2 - 2.6 * th, 0), at(-1.6, -.9)], color='#ffa63d'))
                a.add_patch(Polygon([at(3.2, 0), at(-1.6, 1.6), at(-.9, 0), at(-1.6, -1.6)], color=C[k]))
            for x, y, vx, vy in f['f']: L = math.hypot(vx, vy) or 1; a.plot([x, x - vx / L * 2.5], [y, y - vy / L * 2.5], color='#ffb454', lw=2)
            for x, y, vx, vy, s in f['q']: L = math.hypot(vx, vy); a.plot([x, x - vx / L * 2.5], [y, y - vy / L * 2.5], color={0: '#7fd4ff', 1: '#7dffa8'}[s], lw=1.6)
            me = [q for q in f['s'] if q[0] == 0]
            if me and f['t'] - f['hit'] <= 1 and f['t'] >= f['hit']: a.add_patch(Circle((me[0][2], me[0][3]), 4.5, fill=False, color='#ff5a4d', lw=1.6))
        ax[row][0].text(-.03, .5, f"{'AB'[i]}{v + 1}", transform=ax[row][0].transAxes, color='#e6edf6', fontsize=15, ha='right', va='center')
plt.subplots_adjust(left=.022, right=.998, top=.965, bottom=.005, wspace=.02, hspace=.04); plt.savefig(sys.argv[2], dpi=80, facecolor=BG); json.dump({'AB'[i]: {'crew': d['who'], 'map': d['seed'], 'visits': d['r']} for i, d in enumerate(D)}, open(sys.argv[3], 'w'), indent=1)
