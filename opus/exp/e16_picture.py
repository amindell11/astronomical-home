"""python e16_picture.py <frames.json> <out.png>"""
import json, sys, math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
D = json.load(open(sys.argv[1])); BG, YOU, THEM, NOTE = '#0b0e14', '#7fd4ff', '#ff7a5d', '#ffd166'; RING = 55
fig, ax = plt.subplots(2, 3, figsize=(13.5, 9.2), facecolor=BG)
NAME = {'read': 'Read them: wait behind where they will land', 'shove': 'Edit them: ram the marker away, leave the other way'}
for r, d in enumerate(D):
    gap = [f for f in d['fr'] if f['o'] and f['t'] < d['came']]; T0, T1 = gap[0]['t'], gap[-1]['t']; first, last = gap[0]['o'], gap[-1]['o']
    pick = [min(d['fr'], key=lambda f: abs(f['t'] - t)) for t in (T0 + 0.2, T1 - 0.1, d['came'] + 2.2)]
    xs = [p[0] for f in pick for p in f['s'][:1]] + [first['x'], last['x']]; ys = [p[1] for f in pick for p in f['s'][:1]] + [first['y'], last['y']]
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2; S = max(max(xs) - min(xs), max(ys) - min(ys)) / 2 + 68
    for c, f in enumerate(pick):
        a = ax[r][c]; a.set_facecolor(BG); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([]); a.set_xlim(cx - S, cx + S); a.set_ylim(cy - S, cy + S); k = S / 115
        for x, y, R in d['rocks']: a.add_patch(plt.Circle((x, y), R, color='#1d2430'))
        o = f['o'] or last; al = 1 if f['o'] else .35
        a.add_patch(plt.Circle((o['x'], o['y']), 4 * k, color=NOTE, alpha=al))
        for i in range(o['n']):
            t = o['a0'] + (i - (o['n'] - 1) / 2) * 8 / RING; x, y = o['x'] + math.cos(t) * RING, o['y'] + math.sin(t) * RING
            a.plot([x, o['x']], [y, o['y']], ls=(0, (2, 5)), color=NOTE, lw=1.1, alpha=.5 * al)
            if f['o']: a.add_patch(plt.Polygon([(x - math.cos(t) * 8 * k, y - math.sin(t) * 8 * k), (x - math.sin(t) * 3.5 * k, y + math.cos(t) * 3.5 * k), (x + math.sin(t) * 3.5 * k, y - math.cos(t) * 3.5 * k)], fill=False, ec=NOTE, lw=1.6))
        H = [g for g in d['fr'] if (T0 if c < 2 else f['t'] - 2.2) <= g['t'] <= f['t']]
        for i, p in enumerate(f['s']):
            tr = [g['s'][i] for g in H if len(g['s']) == len(f['s'])]; col = YOU if i == 0 else THEM
            if tr: a.plot([q[0] for q in tr], [q[1] for q in tr], color=col, lw=1.8, alpha=.6)
            a.arrow(p[0], p[1], -8 * k * math.sin(p[2]), 8 * k * math.cos(p[2]), color=col, width=1.6 * k, head_width=7 * k)
        for x, y, mine in f['shots']: a.plot([x], [y], '.', color=YOU if mine else THEM, ms=3)
        a.set_title(['The last squad just died', 'A moment before they land', '2 s after they land'][c], color='#c9d3e0', fontsize=11)
    ax[r][0].text(0.02, 0.03, NAME[d['how']], transform=ax[r][0].transAxes, color='#fff', fontsize=11, bbox=dict(fc=BG, ec='none', alpha=.8))
plt.tight_layout(); plt.savefig(sys.argv[2], dpi=80, facecolor=BG)
