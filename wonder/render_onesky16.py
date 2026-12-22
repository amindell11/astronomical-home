"""Round-16 pictures: whole-ten-minute track overviews + two zoomed strips."""
import json, math
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

BG = '#0b0e14'
COL = {1: '#7dffa8', 3: '#ffb347', 4: '#4fd8ff'}

def load(tag):
    return json.load(open(f'onesky/{tag}.json')), json.load(open(f'onesky/{tag}_frames.json'))

def poly(a, x, y, yaw, s, col):
    fx, fy = -math.sin(yaw), math.cos(yaw); rx, ry = fy, -fx
    a.add_patch(Polygon([(x + fx * s * 1.5, y + fy * s * 1.5), (x - fx * s + rx * s * .9, y - fy * s + ry * s * .9),
                         (x - fx * s * .5, y - fy * s * .5), (x - fx * s - rx * s * .9, y - fy * s - ry * s * .9)], color=col, lw=0, zorder=5))

def overview(tag):
    d, F = load(tag)
    fig, a = plt.subplots(figsize=(9.5, 8), facecolor=BG)
    a.set_facecolor(BG); a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
    for sp in a.spines.values(): sp.set_color('#2a3140')
    ids = {}
    for fr in F:
        for s in fr['ships']:
            ids.setdefault(s[0], []).append(s)
    for sid, pts in ids.items():
        side = pts[0][1]
        a.plot([p[2] for p in pts], [p[3] for p in pts], color='#9fb4c8' if side == 2 else COL[side], lw=.8, alpha=.45 if side == 2 else .8)
    for s in F[-1]['ships']:
        if s[1] == 2:
            a.add_patch(Circle((s[2], s[3]), 2.5, fill=False, color='#9fb4c8', lw=1.1))
        elif s[5]:
            poly(a, s[2], s[3], s[4], 2.85, COL[s[1]])
    for name, c in d['centres'].items():
        a.plot(c['x'], c['y'], 'x', color='white', ms=7)
        a.text(c['x'] + 4, c['y'] + 4, name, color='#e6e9ef', fontsize=10)
    a.text(.02, .97, f"{tag} cfg={d.get('cfg')} seed {d['seed']} {d['seconds']} s nobody flying", transform=a.transAxes, color='#e6e9ef', fontsize=11, va='top', weight='bold')
    fig.tight_layout(); fig.savefig(f'onesky16_{tag}_overview.png', dpi=100, facecolor=BG); plt.close(fig)
    print('overview', tag)

def strip(tag, t0, t1, centre, width, name):
    d, F = load(tag)
    frames = [f for f in F if t0 - .01 <= f['t'] <= t1 + .01]
    fig, ax = plt.subplots(1, 6, figsize=(18, 3.4), facecolor=BG)
    step = (t1 - t0) / 6
    cx, cy = centre
    for k, a in enumerate(ax):
        cand = [f for f in frames if f['t'] >= t0 + k * step - .01]
        fr = cand[0] if cand else frames[-1]
        a.set_facecolor(BG); a.set_xlim(cx - width / 2, cx + width / 2); a.set_ylim(cy - width / 2, cy + width / 2)
        a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values(): sp.set_color('#2a3140')
        upto = [f for f in frames if f['t'] <= fr['t']]
        for sid in [s[0] for s in fr['ships'] if s[1] != 2]:
            pts = [s for f in upto for s in f['ships'] if s[0] == sid]
            a.plot([p[2] for p in pts], [p[3] for p in pts], color=COL[pts[0][1]], lw=.8, alpha=.55)
        pos = {s[0]: (s[2], s[3]) for s in fr['ships']}
        for aid, bid in fr['ropes']:
            if aid in pos and bid in pos:
                a.plot([pos[aid][0], pos[bid][0]], [pos[aid][1], pos[bid][1]], color='#e6e9ef', lw=.9, alpha=.8, zorder=4)
        for s in fr['ships']:
            if s[1] == 2:
                if s[5]: a.add_patch(Circle((s[2], s[3]), 1.9, fill=False, color='#9fb4c8', lw=1.2))
            elif s[5]:
                poly(a, s[2], s[3], s[4], 2.85, '#ff5a47' if s[6] else COL[s[1]])
        a.text(.04, .95, f"{fr['t']:.0f}s", transform=a.transAxes, color='#e6e9ef', fontsize=10, va='top', weight='bold')
    fig.subplots_adjust(left=.01, right=.99, top=.97, bottom=.03, wspace=.03)
    fig.savefig(name, dpi=95, facecolor=BG); plt.close(fig)
    print('strip', name)

overview('s_hood1')
overview('s_base1')
strip('s_hood1', 120, 300, (-25, 0), 190, 'onesky16_hood_rounds.png')
strip('s_brick1', 0, 180, (80, -65), 150, 'onesky16_brick_fetch.png')
