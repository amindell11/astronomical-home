"""Render 6-row x 10-frame blind reader sheet at the game's REAL flight camera (opus/r4/screen.mjs, 16:9).
Usage: python -B neon/r8/render_r8_sheet.py <frames.json> <sheet.png> <key.json> <shuffle_seed> [timestamps_csv]
Design rules:
  - Real game camera (cam.x, cam.y, cam.wide, cam.half) so ships are at true player-seen scale.
  - Dead hulls (both bolted and loose) use the EXACT Valis ship silhouette in charred/dimmed purple-slate
    with a crack line and no flame/bar, unmistakably reading as dead copies of the enemy ship.
  - ONE neutral silver-white cable style for BOTH player harpoon and boss tow ropes (no color-sorting cheat).
  - Loose dead hulls get 1.8 s dotted motion trails so pull direction reads across every frame.
  - Zero text labels except row letters A-F and column timestamps; key written only to JSON."""
import json, math, random, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon, Rectangle

D = json.load(open(sys.argv[1]))
random.Random(int(sys.argv[4])).shuffle(D)
T = [float(x) for x in sys.argv[5].split(',')] if len(sys.argv) > 5 else [1.0, 2.2, 3.5, 5.0, 6.5, 8.2, 10.0, 12.0, 14.2, 16.5]
BG = '#0b0e14'

HERO_PTS = [(0.0, 1.7), (1.3, -1.0), (0.4, -0.6), (-0.4, -0.6), (-1.3, -1.0)]
VAL_PTS  = [(0.0, 1.9), (0.7, -0.2), (1.5, -1.3), (0.0, -0.6), (-1.5, -1.3), (-0.7, -0.2)]


def xform(pts, x, y, yaw, sc):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = math.cos(yaw), math.sin(yaw)
    return [(x + rx * px * sc + fx * py * sc, y + ry * px * sc + fy * py * sc) for px, py in pts]


def flame_poly(x, y, yaw, th, sc):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = math.cos(yaw), math.sin(yaw)
    return [
        (x - fx * sc * 0.75 + rx * sc * 0.42, y - fy * sc * 0.75 + ry * sc * 0.42),
        (x - fx * sc * (1.2 + 1.55 * th), y - fy * sc * (1.2 + 1.55 * th)),
        (x - fx * sc * 0.75 - rx * sc * 0.42, y - fy * sc * 0.75 - ry * sc * 0.42),
    ]


def draw_dead_valis(ax, x, y, yaw, sc, lit=False, alpha=1.0, z=5):
    fill = '#ffffff' if lit else '#7c709e'
    edge = '#ff9e44' if lit else '#d0c2f2'
    ax.add_patch(Polygon(xform(VAL_PTS, x, y, yaw, sc), facecolor=fill, edgecolor=edge, lw=1.15, alpha=alpha, zorder=z))
    # Subtle dark break/crack seam across dead hull so it reads unmistakably as dead/wrecked Valis
    c1, c2 = xform([(-0.72, 0.38), (0.82, -0.58)], x, y, yaw, sc)
    ax.plot([c1[0], c2[0]], [c1[1], c2[1]], color='#120e1c', lw=1.35, alpha=alpha, zorder=z + 0.2)


# 16:9 panels matching real game camera aspect ratio!
fig, ax = plt.subplots(len(D), len(T), figsize=(2.65 * len(T), 1.62 * len(D)), facecolor=BG)
for row, d in enumerate(D):
    end = d['endT']
    fr = d['fr']
    for col, (a, t) in enumerate(zip(ax[row], T)):
        a.set_facecolor(BG)
        a.set_xticks([]); a.set_yticks([]); a.set_aspect('equal')
        for sp in a.spines.values():
            sp.set_color('#2a3344')
        if row == 0:
            a.set_title(f'{t:g} s', color='#8a97a8', fontsize=10.5)
        after_end = t > end + 0.35
        f = fr[-1] if after_end else min(fr, key=lambda g: abs(g['t'] - t))
        past = [g for g in fr if f['t'] - 1.8 <= g['t'] <= f['t']]
        cx, cy, cw, ch = f['cam']
        a.set_xlim(cx - cw, cx + cw)
        a.set_ylim(cy - ch, cy + ch)

        for rx, ry, rr in d['rocks']:
            if abs(rx - cx) < cw + rr + 2 and abs(ry - cy) < ch + rr + 2:
                a.add_patch(Circle((rx, ry), rr, facecolor='#1c2330', edgecolor='#2d3748', lw=0.6, zorder=1))

        alpha_all = 0.35 if after_end else 1.0

        # Loose dead Valis hulls + their 1.8 s dotted motion trails!
        for hid, lx, ly, lyaw in f['hulls']:
            htr = [q for g in past for q in g['hulls'] if q[0] == hid]
            if len(htr) >= 2:
                a.plot([q[1] for q in htr], [q[2] for q in htr], color='#a696c9', lw=1.35, ls=':', alpha=0.85 * alpha_all, zorder=3)
            draw_dead_valis(a, lx, ly, lyaw, sc=1.08, lit=False, alpha=alpha_all, z=5)

        # ALL ropes (player harpoon AND boss tow rope) share ONE identical neutral silver-white cable style!
        for x1, y1, x2, y2, _is_trawl in f['ropes']:
            a.plot([x1, x2], [y1, y2], color='#0b0e14', lw=3.8, alpha=0.85 * alpha_all, zorder=7)
            a.plot([x1, x2], [y1, y2], color='#eef2f7', lw=1.9, alpha=alpha_all, zorder=8)
            a.scatter([x1, x2], [y1, y2], s=14, color='#eef2f7', edgecolor='#0b0e14', linewidth=0.5, alpha=alpha_all, zorder=8.5)

        # Player trail + flame + ship (real Vanguard scale ~1.25x)
        hx, hy, hyaw, hth = f['hero']
        if d['heroAlive'] or not after_end:
            a.plot([g['hero'][0] for g in past], [g['hero'][1] for g in past], color='#7fd4ff', lw=1.1, alpha=0.55 * alpha_all, zorder=3)
            if hth > 0.08 and not after_end:
                a.add_patch(Polygon(flame_poly(hx, hy, hyaw, hth, 1.25), color='#f28b3c', alpha=0.9 * alpha_all, zorder=4))
            a.add_patch(Polygon(xform(HERO_PTS, hx, hy, hyaw, 1.25), facecolor='#7fd4ff', edgecolor='#0b0e14', lw=0.7, alpha=alpha_all, zorder=6))
            if not after_end and f['hHit'] <= 0.7:
                a.add_patch(Circle((hx, hy), 3.8, fill=False, edgecolor='#ff5a4d', lw=1.6, zorder=9))
        else:
            a.add_patch(Circle((hx, hy), 3.6, fill=False, edgecolor='#ff5a4d', lw=1.7, ls='--', alpha=0.85, zorder=9))

        # Boss trail + bolted dead Valis hulls (EXACT same Valis silhouette!) + live purple core
        if f['boss']:
            bx, by, byaw, bth, wlds = f['boss']
            b_past = [g['boss'] for g in past if g['boss']]
            if b_past:
                a.plot([q[0] for q in b_past], [q[1] for q in b_past], color='#c9a3ff', lw=1.2, alpha=0.65 * alpha_all, zorder=3)
            if d['bossAlive'] or not after_end:
                if bth > 0.08 and not after_end:
                    a.add_patch(Polygon(flame_poly(bx, by, byaw, bth, 1.32), color='#ff9e44', alpha=0.85 * alpha_all, zorder=4))
                for wx, wy, fl in wlds:
                    # Drawn at 1.38x radial offset so 3/2/1 dead Valis hulls read cleanly beside the bright leader
                    vx, vy = bx + (wx - bx) * 1.38, by + (wy - by) * 1.38
                    a.plot([bx, vx], [by, vy], color='#d6a15c', lw=1.6, alpha=alpha_all, zorder=4.5)
                    lit = (fl == 1 or f['pBlk'] <= 0.30) and not after_end
                    draw_dead_valis(a, vx, vy, byaw, sc=1.06, lit=lit, alpha=alpha_all, z=5.2)
                a.add_patch(Polygon(xform(VAL_PTS, bx, by, byaw, 1.32), facecolor='#c9a3ff', edgecolor='#ffffff', lw=0.85, alpha=alpha_all, zorder=6))
                if not after_end and f['bHit'] <= 0.5:
                    a.add_patch(Circle((bx, by), 4.0, fill=False, edgecolor='#ffffff', lw=1.3, zorder=9))
                a.add_patch(Rectangle((bx - 4.2, by + 4.4), 8.4, 0.9, color='#1b2230', alpha=alpha_all, zorder=8))
                a.add_patch(Rectangle((bx - 4.2, by + 4.4), 8.4 * max(0.0, f['bHp']), 0.9, color='#c9a3ff', alpha=alpha_all, zorder=9))
            else:
                a.add_patch(Circle((bx, by), 4.0, fill=False, edgecolor='#ffb454', lw=1.7, ls='--', alpha=0.85, zorder=9))

        # Shots (cyan = player, orange-red = boss; distinct from neutral white cable)
        if not after_end:
            for qx, qy, qvx, qvy, qs in f['shots']:
                L = math.hypot(qvx, qvy) or 1.0
                a.plot([qx, qx - qvx / L * 2.0], [qy, qy - qvy / L * 2.0], color='#7fd4ff' if qs == 0 else '#ff7b47', lw=1.5, zorder=7)

        # Player shield + hull bars bottom-left of real camera view
        bar_w = cw * 0.42
        bar_h = ch * 0.055
        for j, (v, m, c) in enumerate(((f['sh'], f['shM'], '#7fd4ff'), (f['hl'], f['hlM'], '#c9d3df'))):
            a.add_patch(Rectangle((cx - cw * 0.94, cy - ch * 0.88 - bar_h * 1.65 * j), bar_w, bar_h, color='#1b2230', zorder=9))
            a.add_patch(Rectangle((cx - cw * 0.94, cy - ch * 0.88 - bar_h * 1.65 * j), bar_w * max(0.0, v) / max(1.0, m), bar_h, color=c, zorder=10))

    ax[row][0].text(-0.03, 0.5, 'ABCDEF'[row], transform=ax[row][0].transAxes, color='#e6edf6', fontsize=15, ha='right', va='center', weight='bold')

plt.subplots_adjust(left=0.018, right=0.998, top=0.955, bottom=0.008, wspace=0.025, hspace=0.03)
plt.savefig(sys.argv[2], dpi=110, facecolor=BG)
plt.close(fig)
key = {
    'ABCDEF'[i]: {
        'crew': d['crew'], 'seed': d['seed'], 'endT': d['endT'],
        'heroAlive': d['heroAlive'], 'bossAlive': d['bossAlive'],
        'rips': d['rips'], 'bossRopes': d['bossRopes'], 'rewelds': d['rewelds'],
    }
    for i, d in enumerate(D)
}
json.dump(key, open(sys.argv[3], 'w'), indent=2)
print('rendered', sys.argv[2], 'and wrote key to', sys.argv[3])
