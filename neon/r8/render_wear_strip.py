"""Render 6-panel real-camera strip of player wearing a dead Shoal and Shoal ripping it back (neon/r8_wear_strip.png).
Usage: python -B neon/r8/render_wear_strip.py"""
import json, math
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

D = json.load(open('neon/r8/wear_strip_frames.json'))
fr = D['fr']
tw, th, tr = D['tWear'], D['tShoalHook'], D['tShoalRip']
pull_cands = [
    (max((math.hypot(x2 - x1, y2 - y1) for x1, y1, x2, y2, k in g['ropes'] if k == 2), default=0.0), g['t'])
    for g in fr if tw <= g['t'] <= tr
]
t_pull = max(pull_cands)[1] if pull_cands and max(pull_cands)[0] > 1.0 else th + 0.35
blk_cands = [g['t'] for g in fr if tw + 0.3 <= g['t'] <= t_pull - 1.0 and any(fl == 1 for _, _, fl in g['hero'][4])]
t_blk = blk_cands[0] if blk_cands else min(t_pull - 0.5, tw + 1.2)
T = [max(0.2, tw - 0.6), tw + 0.2, t_blk, t_pull, tr + 0.25, tr + 1.6]
BG = '#0b0e14'

HERO_PTS = [(0.0, 1.7), (1.3, -1.0), (0.4, -0.6), (-0.4, -0.6), (-1.3, -1.0)]
VAL_PTS  = [(0.0, 1.9), (0.7, -0.2), (1.5, -1.3), (0.0, -0.6), (-1.5, -1.3), (-0.7, -0.2)]


def xform(pts, x, y, yaw, sc):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = math.cos(yaw), math.sin(yaw)
    return [(x + rx * px * sc + fx * py * sc, y + ry * px * sc + fy * py * sc) for px, py in pts]


def draw_dead_valis(ax, x, y, yaw, sc, lit=False, z=5):
    ax.add_patch(Polygon(xform(VAL_PTS, x, y, yaw, sc), facecolor='#ffffff' if lit else '#7c709e', edgecolor='#ff9e44' if lit else '#d0c2f2', lw=1.15, zorder=z))
    c1, c2 = xform([(-0.72, 0.38), (0.82, -0.58)], x, y, yaw, sc)
    ax.plot([c1[0], c2[0]], [c1[1], c2[1]], color='#120e1c', lw=1.35, zorder=z + 0.2)


fig, axes = plt.subplots(1, len(T), figsize=(3.0 * len(T), 2.15), facecolor=BG)
for a, t in zip(axes, T):
    a.set_facecolor(BG)
    a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal')
    for sp in a.spines.values():
        sp.set_color('#2a3344')
    f = min(fr, key=lambda g: abs(g['t'] - t))
    past = [g for g in fr if f['t'] - 1.4 <= g['t'] <= f['t']]
    hx, hy, hyaw, hth, hwlds = f['hero']
    # Zoom tightly on player + nearby Shoal (26 x 15 u, 16:9 real-camera combat close-up)
    cw, ch = 26.0, 15.0
    a.set_xlim(hx - cw, hx + cw)
    a.set_ylim(hy - ch, hy + ch)
    a.set_title(f"{f['t']:.1f} s", color='#8a97a8', fontsize=10)

    for rx, ry, rr in D['rocks']:
        if abs(rx - hx) < cw + rr + 2 and abs(ry - hy) < ch + rr + 2:
            a.add_patch(Circle((rx, ry), rr, facecolor='#1c2330', edgecolor='#2d3748', lw=0.6, zorder=1))

    for hid, lx, ly, lyaw, _arm in f['hulls']:
        htr = [q for g in past for q in g['hulls'] if q[0] == hid]
        if len(htr) >= 2:
            a.plot([q[1] for q in htr], [q[2] for q in htr], color='#a696c9', lw=1.2, ls=':', alpha=0.85, zorder=3)
        draw_dead_valis(a, lx, ly, lyaw, sc=1.05, lit=False, z=5)

    for x1, y1, x2, y2, kind in f['ropes']:
        col = '#7fd4ff' if kind == 1 else ('#ffd166' if kind == 2 else '#eef2f7')
        a.plot([x1, x2], [y1, y2], color='#0b0e14', lw=3.8, zorder=7)
        a.plot([x1, x2], [y1, y2], color=col, lw=2.0, zorder=8)

    # Player trail + bolted nose hull + Vanguard
    a.plot([g['hero'][0] for g in past], [g['hero'][1] for g in past], color='#7fd4ff', lw=1.1, alpha=0.55, zorder=3)
    for wx, wy, fl in hwlds:
        vx, vy = hx + (wx - hx) * 1.32, hy + (wy - hy) * 1.32
        a.plot([hx, vx], [hy, vy], color='#7fd4ff', lw=1.8, zorder=4.5)
        draw_dead_valis(a, vx, vy, hyaw, sc=1.08, lit=(fl == 1), z=5.5)
    a.add_patch(Polygon(xform(HERO_PTS, hx, hy, hyaw, 1.25), facecolor='#7fd4ff', edgecolor='#ffffff', lw=0.8, zorder=6))

    # Shoal ships + their welds
    for sid, sx, sy, syaw, _sth, is_riv, swlds in f['foes']:
        ftr = [q for g in past for q in g['foes'] if q[0] == sid]
        if len(ftr) >= 2:
            a.plot([q[1] for q in ftr], [q[2] for q in ftr], color='#c9a3ff', lw=1.0, alpha=0.55, zorder=3)
        for wx, wy, fl in swlds:
            vx, vy = sx + (wx - sx) * 1.32, sy + (wy - sy) * 1.32
            a.plot([sx, vx], [sy, vy], color='#d6a15c', lw=1.4, zorder=4.5)
            draw_dead_valis(a, vx, vy, syaw, sc=0.98, lit=(fl == 1), z=5.2)
        a.add_patch(Polygon(xform(VAL_PTS, sx, sy, syaw, 1.28 if is_riv else 1.05), facecolor='#c9a3ff', edgecolor='#ffffff' if is_riv else '#0b0e14', lw=0.8, zorder=6))

    for qx, qy, qvx, qvy, qs in f['shots']:
        L = math.hypot(qvx, qvy) or 1.0
        a.plot([qx, qx - qvx / L * 2.0], [qy, qy - qvy / L * 2.0], color='#7fd4ff' if qs == 0 else '#ff7b47', lw=1.5, zorder=7)

fig.tight_layout(pad=0.3)
fig.savefig('neon/r8_wear_strip.png', dpi=120, facecolor=BG)
plt.close(fig)
print('Saved neon/r8_wear_strip.png')
