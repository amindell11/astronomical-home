"""Render the two judging sheets in the lead's point-test style: fixed 60 u window, ship polygons show noses."""
import json, math, sys
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

BG = '#0b0e14'
src, out = sys.argv[1], sys.argv[2]
P = json.load(open(src))
fig, ax = plt.subplots(4, 6, figsize=(16, 10.8), facecolor=BG)
for i, (a, p) in enumerate(zip(ax.flat, P)):
    C = p['C']; a.set_facecolor(BG); a.set_xlim(C['x'] - 30, C['x'] + 30); a.set_ylim(C['y'] - 30, C['y'] + 30); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
    for s in a.spines.values(): s.set_color('#2a3140')
    for x, y, r in p['rocks']: a.add_patch(Circle((x, y), r, color='#2b3242'))
    n = min(len(f) for f in p['tr'])
    for k in range(n):
        a.plot([f[k][0] for f in p['tr']], [f[k][1] for f in p['tr']], color='#ffb347', lw=1, alpha=.5)
        x, y, yaw, _ = p['tr'][-1][k]; fx, fy = -math.sin(yaw), math.cos(yaw); rx, ry = fy, -fx; s = 1.9
        a.add_patch(Polygon([(x + fx * s * 1.5, y + fy * s * 1.5), (x - fx * s + rx * s * .9, y - fy * s + ry * s * .9), (x - fx * s * .5, y - fy * s * .5), (x - fx * s - rx * s * .9, y - fy * s - ry * s * .9)], color='#ffb347', lw=0, zorder=5))
    a.text(.04, .95, str(i + 1), transform=a.transAxes, color='#e6e9ef', fontsize=13, va='top', weight='bold')
fig.subplots_adjust(left=.004, right=.996, top=.996, bottom=.004, wspace=.02, hspace=.02); fig.savefig(out, dpi=80, facecolor=BG)
print('rendered', out)
