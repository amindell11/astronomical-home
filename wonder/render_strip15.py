"""Six-second strips: six panels, one per second, player omitted. Ships drawn 1.5x round-14 size."""
import json, math, sys
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

BG = '#0b0e14'
for f in ['shoal', 'bastion', 'veil']:
    D = json.load(open(f'strips15/{f}.json'))
    frames = D['frames']
    if not frames:
        print(f, 'no frames'); continue
    # fixed window: centroid of first frame, 80 u wide
    s0 = frames[0]['ships']
    cx = sum(s[1] for s in s0) / len(s0); cy = sum(s[2] for s in s0) / len(s0)
    fig, ax = plt.subplots(1, 6, figsize=(18, 3.2), facecolor=BG)
    picks = []
    t0 = frames[0]['t']
    for sec in range(6):
        cand = [fr for fr in frames if fr['t'] - t0 >= sec - 0.01]
        picks.append(cand[0] if cand else frames[-1])
    # tracks up to each pick
    for k, (a, fr) in enumerate(zip(ax, picks)):
        a.set_facecolor(BG); a.set_xlim(cx - 40, cx + 40); a.set_ylim(cy - 40, cy + 40); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values(): sp.set_color('#2a3140')
        upto = [x for x in frames if x['t'] <= fr['t']]
        for sid in [s[0] for s in fr['ships']]:
            pts = [s for x in upto for s in x['ships'] if s[0] == sid]
            a.plot([p[1] for p in pts], [p[2] for p in pts], color='#ffb347', lw=.7, alpha=.5)
        for x, y in fr['wrecks']:
            a.add_patch(Circle((x, y), 1.7, fill=False, color='#9fb4c8', lw=1.1))
        pos = {s[0]: (s[1], s[2]) for s in fr['ships']}
        wpos = {}
        for sid, x, y, yaw, fire in fr['ships']:
            fx, fy = -math.sin(yaw), math.cos(yaw); rx, ry = fy, -fx; s = 2.85
            col = '#ff5a47' if fire else '#ffb347'
            a.add_patch(Polygon([(x + fx * s * 1.5, y + fy * s * 1.5), (x - fx * s + rx * s * .9, y - fy * s + ry * s * .9), (x - fx * s * .5, y - fy * s * .5), (x - fx * s - rx * s * .9, y - fy * s - ry * s * .9)], color=col, lw=0, zorder=5))
        a.text(.05, .94, f"{fr['t'] - t0:.0f}s", transform=a.transAxes, color='#e6e9ef', fontsize=10, va='top', weight='bold')
    fig.subplots_adjust(left=.01, right=.99, top=.98, bottom=.02, wspace=.03)
    out = f'strip15_{f}.png'
    fig.savefig(out, dpi=90, facecolor=BG); plt.close(fig)
    print('rendered', out)
