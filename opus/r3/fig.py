"""python fig.py <loud.json> <cold.json> <t1> <rack.json> <t2> <out.png>  : three moments. You burn, you drift, you waste a missile."""
import json, sys, math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
A = [(json.load(open(sys.argv[1])), float(sys.argv[2]), 'You burn: they all look at you'), (json.load(open(sys.argv[3])), float(sys.argv[4]), 'You drift: you are junk'), (json.load(open(sys.argv[5])), float(sys.argv[6]), 'You send off a missile: they look at that')]; BG = '#0b0e14'
fig, ax = plt.subplots(1, 3, figsize=(15, 5.4), facecolor=BG)
for a, (D, t, title) in zip(ax, A):
    a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal'); f = min(D['fr'], key=lambda f: abs(f['t'] - t)); H = [g for g in D['fr'] if f['t'] - 2.5 <= g['t'] <= f['t']]; h = f['h']; P = [(s[1], s[2]) for s in f['s']] + [(h[0], h[1])] + [(q[0], q[1]) for q in f.get('m', [])]
    cx = (min(p[0] for p in P) + max(p[0] for p in P)) / 2; cy = (min(p[1] for p in P) + max(p[1] for p in P)) / 2; S = max(48, max(max(p[0] for p in P) - min(p[0] for p in P), max(p[1] for p in P) - min(p[1] for p in P)) / 2 + 12); k = S / 50
    for x, y, R in D['rocks']: a.add_patch(plt.Circle((x, y), R, color='#222a38'))
    for s in f['s']:
        w0 = math.degrees(s[3]) + 90; a.add_patch(matplotlib.patches.Wedge((s[1], s[2]), 30 * k, w0 - 14, w0 + 14, color='#7dffa8', alpha=.13)); tr = [q for g in H for q in g['s'] if q[0] == s[0]]; a.plot([q[1] for q in tr], [q[2] for q in tr], color='#7dffa8', lw=1.4, alpha=.5)
        a.arrow(s[1], s[2], -5 * k * math.sin(s[3]), 5 * k * math.cos(s[3]), color='#7dffa8', width=1.3 * k, head_width=5 * k)
    for g, n in zip(H, H[1:]): a.plot([g['h'][0], n['h'][0]], [g['h'][1], n['h'][1]], color='#ff9f5a' if g['h'][3] else '#4d7fa0', lw=3 if g['h'][3] else 1.4)
    for g in H:
        for q in g.get('m', []): a.plot([q[0]], [q[1]], '.', color='#ffb454', ms=5)
    for q in f.get('m', []): a.plot([q[0]], [q[1]], '*', color='#ffd166', ms=16)
    a.arrow(h[0], h[1], -5 * k * math.sin(h[2]), 5 * k * math.cos(h[2]), color='#7fd4ff', width=1.6 * k, head_width=6 * k)
    a.set_xlim(cx - S, cx + S); a.set_ylim(cy - S, cy + S); a.set_title(title, color='#e6edf6', fontsize=14)
plt.tight_layout(); plt.savefig(sys.argv[-1], dpi=75, facecolor=BG)
