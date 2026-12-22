import json, sys, math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
D = json.load(open(sys.argv[1])); D = D[::-1]; fig, ax = plt.subplots(2, 3, figsize=(13.5, 9), facecolor='#0b0e14')
for r, d in enumerate(D):
    for c, dt in enumerate([0.1, 2.5, 5.5]):
        a = ax[r][c]; a.set_facecolor('#0b0e14'); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([]); t = d['came'] + dt; G = [f for f in d['fr'] if t - 2 <= f['t'] <= t]; q = G[-1]['s']
        for x, y, R in d['rocks']: a.add_patch(plt.Circle((x, y), R, color='#2a3140'))
        pts = [p for p in q if p]; L = d['report']
        for i, p in enumerate(q):
            if not p: continue
            T = [f['s'][i] for f in G if f['s'][i]]; col = '#7fd4ff' if i == 0 else '#ff7a5d'
            if abs(T[0][0]-p[0]) + abs(T[0][1]-p[1]) < 200: a.plot([k[0] for k in T], [k[1] for k in T], color=col, lw=1.6, alpha=.6)
            a.arrow(p[0], p[1], -9*math.sin(p[2]), 9*math.cos(p[2]), color=col, width=1.6, head_width=7)
        if r == 1: a.plot([L['x']], [L['y']], 'x', color='#ffd166', ms=11, mew=2.5)
        h0 = q[0]; cx = (min(p[0] for p in pts)+max(p[0] for p in pts))/2; cy = (min(p[1] for p in pts)+max(p[1] for p in pts))/2; S = 115; a.set_xlim(cx-S, cx+S); a.set_ylim(cy-S, cy+S)
        a.set_title(('Today' if r == 0 else 'Where you were last seen (x)') + f', {dt:.1f} s after they arrive', color='#c9d3e0', fontsize=11)
plt.tight_layout(); plt.savefig(sys.argv[2], dpi=80, facecolor='#0b0e14')
