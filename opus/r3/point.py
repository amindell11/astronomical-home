"""python point.py <in.json> <out.png> : frozen moments, player left out, centred on the crew, no labels but a number. 1.5 s of their trail."""
import json, sys, math
import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
P = json.load(open(sys.argv[1])); BG = '#0b0e14'; c = 6; r = math.ceil(len(P) / c); fig, ax = plt.subplots(r, c, figsize=(3.3 * c, 3.45 * r), facecolor=BG, squeeze=False)
for i in range(r * c):
    a = ax[i // c][i % c]; a.set_facecolor(BG); a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal')
    if i >= len(P): a.axis('off'); continue
    p = P[i]; cx = sum(s[1] for s in p['s']) / len(p['s']); cy = sum(s[2] for s in p['s']) / len(p['s'])
    for x, y, R in p['rocks']: a.add_patch(plt.Circle((x, y), R, color='#242c3a'))
    for s in p['s']:
        tr = [q for g in p['hist'] for q in g if q[0] == s[0]]; a.plot([q[1] for q in tr], [q[2] for q in tr], color='#7dffa8', lw=1, alpha=.5)
        a.arrow(s[1], s[2], -7 * math.sin(s[3]), 7 * math.cos(s[3]), color='#7dffa8', width=1.5, head_width=6)
    a.set_xlim(cx - 60, cx + 60); a.set_ylim(cy - 60, cy + 60); a.text(cx - 56, cy + 48, str(i + 1), color='#ffd166', fontsize=13)
plt.tight_layout(); plt.savefig(sys.argv[2], dpi=55, facecolor=BG)
