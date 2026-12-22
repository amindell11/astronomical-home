"""python shot.py <frames.json> <out.png> t1,t2,... [hide]  : hide leaves the player out"""
import json, sys, math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
D = json.load(open(sys.argv[1])); T = [float(x) for x in sys.argv[3].split(',')]; hide = len(sys.argv) > 4; BG = '#0b0e14'; n = len(T); c = min(4, n); rws = math.ceil(n / c)
fig, ax = plt.subplots(rws, c, figsize=(4.4 * c, 4.6 * rws), facecolor=BG, squeeze=False)
for i in range(rws * c):
    a = ax[i // c][i % c]; a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal')
    if i >= n: a.axis('off'); continue
    f = min(D['fr'], key=lambda f: abs(f['t'] - T[i])); H = [g for g in D['fr'] if f['t'] - 3 <= g['t'] <= f['t']]
    for x, y, R in D['rocks']: a.add_patch(plt.Circle((x, y), R, color='#222a38'))
    for x, y in D['stops']: a.add_patch(plt.Circle((x, y), 7, fill=False, ec='#ffd166', lw=1, ls=':'))
    for s in f['s']:
        tr = [[q[1], q[2]] for g in H for q in g['s'] if q[0] == s[0]]; a.plot([p[0] for p in tr], [p[1] for p in tr], color='#7dffa8', lw=1.2, alpha=.5)
        w0 = math.degrees(s[3]) + 90; a.add_patch(matplotlib.patches.Wedge((s[1], s[2]), 26, w0 - 60, w0 + 60, color='#7dffa8', alpha=.07))
        a.arrow(s[1], s[2], -6 * math.sin(s[3]), 6 * math.cos(s[3]), color='#7dffa8', width=1.2, head_width=5)
    for x, y, side in f['q']: a.plot([x], [y], '.', color='#ff7a5d' if side else '#7fd4ff', ms=3)
    if not hide:
        for g, k in zip(H, H[1:]): a.plot([g['h'][0], k['h'][0]], [g['h'][1], k['h'][1]], color='#ff9f5a' if g['h'][3] else '#4d7fa0', lw=2.2 if g['h'][3] else 1.2)
        h = f['h']; a.arrow(h[0], h[1], -6 * math.sin(h[2]), 6 * math.cos(h[2]), color='#7fd4ff', width=1.4, head_width=5.5)
    a.set_xlim(-75, 75); a.set_ylim(-75, 75); a.set_title(f"{f['t']:.0f} s   doubt {f['d']:.0f} m", color='#c9d3e0', fontsize=10)
plt.tight_layout(); plt.savefig(sys.argv[2], dpi=62, facecolor=BG)
