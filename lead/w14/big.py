"""Round-14 sheets: 60 u window, nose polygons, wreck circles, rope lines at the final frame,
and strobe dots every 10 frames (0.2 s) over the track so speed reads as dot spacing."""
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
    tr = p['tr']
    if not tr: continue
    last = tr[-1]
    for sid in [s[0] for s in last['ships']]:
        pts = [s for f in tr for s in f['ships'] if s[0] == sid]
        xs = [s[1] for s in pts]; ys = [s[2] for s in pts]
        a.plot(xs, ys, color='#ffb347', lw=.6, alpha=.35)
        a.plot(xs[::10], ys[::10], '.', color='#ffd9a0', ms=2.2, alpha=.9)
    wpos = {v[0]: (v[1], v[2]) for v in last.get('wrecks', [])}
    for vid, (x, y) in wpos.items():
        a.add_patch(Circle((x, y), 1.7, fill=False, color='#9fb4c8', lw=1.2))
    spos = {s[0]: (s[1], s[2]) for s in last['ships']}
    for a_id, b_id in last.get('ropes', []):
        if a_id in spos and b_id in wpos:
            a.plot([spos[a_id][0], wpos[b_id][0]], [spos[a_id][1], wpos[b_id][1]], color='#7fe0c3', lw=1.1, alpha=.95, zorder=4)
    for sid, x, y, yaw, spd in last['ships']:
        fx, fy = -math.sin(yaw), math.cos(yaw); rx, ry = fy, -fx; s = 3.0
        a.add_patch(Polygon([(x + fx * s * 1.5, y + fy * s * 1.5), (x - fx * s + rx * s * .6, y - fy * s + ry * s * .6), (x - fx * s * .5, y - fy * s * .5), (x - fx * s - rx * s * .6, y - fy * s - ry * s * .6)], color='#ffb347', lw=0, zorder=5))
    a.text(.04, .95, str(i + 1), transform=a.transAxes, color='#e6e9ef', fontsize=13, va='top', weight='bold')
fig.subplots_adjust(left=.004, right=.996, top=.996, bottom=.004, wspace=.02, hspace=.02); fig.savefig(out, dpi=200, facecolor=BG)
print('rendered', out)
