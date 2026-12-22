"""Render 6-row x 10-frame blind reader sheet (neon/r7_boss_sheet.png) matching Opus's meet_sheet.py clarity.
Usage: python -B neon/r7/render_boss_sheet.py neon/r7/boss_sheet_frames.json neon/r7_boss_sheet.png neon/r7/boss_sheet_key.json 707
Zero text labels except row letters A-F and column timestamps. Key is written to JSON, NEVER printed."""
import json, math, random, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon, Rectangle

D = json.load(open(sys.argv[1]))
random.Random(int(sys.argv[4])).shuffle(D)
T = [2, 5, 8, 12, 16, 20, 25, 30, 36, 44]
BG = '#0b0e14'


def ship_poly(x, y, yaw, sc=2.0):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = fy, -fx
    return [
        (x + fx * sc * 1.9, y + fy * sc * 1.9),
        (x - fx * sc * 1.0 + rx * sc * 1.05, y - fy * sc * 1.0 + ry * sc * 1.05),
        (x - fx * sc * 0.5, y - fy * sc * 0.5),
        (x - fx * sc * 1.0 - rx * sc * 1.05, y - fy * sc * 1.0 - ry * sc * 1.05),
    ]


def flame_poly(x, y, yaw, th, sc=2.0):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = fy, -fx
    return [
        (x - fx * sc * 1.0 + rx * sc * 0.5, y - fy * sc * 1.0 + ry * sc * 0.5),
        (x - fx * sc * (2.0 + 1.5 * th), y - fy * sc * (2.0 + 1.5 * th)),
        (x - fx * sc * 1.0 - rx * sc * 0.5, y - fy * sc * 1.0 - ry * sc * 0.5),
    ]


def hull_poly(x, y, yaw, sc=1.5):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = fy, -fx
    pts = [(1.7, 0.4), (0.7, 1.3), (-1.2, 1.1), (-0.6, 0.1), (-1.5, -0.8), (0.2, -1.3)]
    return [(x + fx * a * sc + rx * b * sc, y + fy * a * sc + ry * b * sc) for a, b in pts]


fig, ax = plt.subplots(len(D), len(T), figsize=(2.1 * len(T), 2.15 * len(D)), facecolor=BG)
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
        past = [g for g in fr if f['t'] - 2.6 <= g['t'] <= f['t']]
        hx, hy, hyaw, hth = f['hero']
        cx, cy = hx, hy
        a.set_xlim(cx - 38, cx + 38)
        a.set_ylim(cy - 38, cy + 38)

        for rx, ry, rr in d['rocks']:
            if abs(rx - cx) < 46 and abs(ry - cy) < 46:
                a.add_patch(Circle((rx, ry), rr, color='#1c2330', zorder=1))

        alpha_all = 0.35 if after_end else 1.0

        # Loose dead hulls (ALL neutral silver-grey so no visual cheat!)
        for lx, ly, lyaw in f['hulls']:
            a.add_patch(Polygon(hull_poly(lx, ly, lyaw, 1.35), facecolor='#b4becd', edgecolor='#4c566a', lw=0.9, alpha=alpha_all, zorder=4))

        # Ropes drawn cleanly ON TOP of ships/flames: cyan = player harpoon, bright gold = enemy tow rope
        for x1, y1, x2, y2, is_trawl in f['ropes']:
            col = '#5ce1ff' if is_trawl else '#ffe066'
            a.plot([x1, x2], [y1, y2], color='#0b0e14', lw=4.2, alpha=0.85 * alpha_all, zorder=7)
            a.plot([x1, x2], [y1, y2], color=col, lw=2.4, alpha=alpha_all, zorder=8)

        # Hero trail + flame + ship
        if d['heroAlive'] or not after_end:
            a.plot([g['hero'][0] for g in past], [g['hero'][1] for g in past], color='#7fd4ff', lw=1.1, alpha=0.55 * alpha_all, zorder=3)
            if hth > 0.08 and not after_end:
                a.add_patch(Polygon(flame_poly(hx, hy, hyaw, hth, 1.55), color='#f28b3c', alpha=0.85 * alpha_all, zorder=4))
            a.add_patch(Polygon(ship_poly(hx, hy, hyaw, 1.65), color='#7fd4ff', alpha=alpha_all, zorder=6))
            if not after_end and f['hHit'] <= 0.8:
                a.add_patch(Circle((hx, hy), 5.6, fill=False, edgecolor='#ff5a4d', lw=1.7, zorder=9))
        else:
            a.add_patch(Circle((hx, hy), 5.4, fill=False, edgecolor='#ff5a4d', lw=1.8, ls='--', alpha=0.8, zorder=9))

        # Boss trail + bolted plates (drawn slightly expanded radially so 3/2/1/0 count reads cleanly) + core
        if f['boss']:
            bx, by, byaw, bth, wlds = f['boss']
            b_past = [g['boss'] for g in past if g['boss']]
            if b_past:
                a.plot([q[0] for q in b_past], [q[1] for q in b_past], color='#c9a3ff', lw=1.2, alpha=0.65 * alpha_all, zorder=3)
            if d['bossAlive'] or not after_end:
                if bth > 0.08 and not after_end:
                    a.add_patch(Polygon(flame_poly(bx, by, byaw, bth, 1.55), color='#c97852', alpha=0.75 * alpha_all, zorder=4))
                for wx, wy, fl in wlds:
                    # Visual separation 1.55x from center so bolted plates don't blur into the core triangle at 200 px
                    vx, vy = bx + (wx - bx) * 1.55, by + (wy - by) * 1.55
                    a.plot([bx, vx], [by, vy], color='#ff9e44', lw=1.6, alpha=alpha_all, zorder=4)
                    lit = (fl == 1 or f['pBlk'] <= 0.35) and not after_end
                    a.add_patch(Polygon(hull_poly(vx, vy, byaw, 1.05), facecolor='#ffffff' if lit else '#8b79b8', edgecolor='#ff9e44', lw=1.15, alpha=alpha_all, zorder=5))
                a.add_patch(Polygon(ship_poly(bx, by, byaw, 1.75), facecolor='#c9a3ff', edgecolor='#ffffff', lw=0.75, alpha=alpha_all, zorder=6))
                if not after_end and f['bHit'] <= 0.6:
                    a.add_patch(Circle((bx, by), 5.8, fill=False, edgecolor='#ffffff', lw=1.35, zorder=9))
                a.add_patch(Rectangle((bx - 5.5, by + 6.0), 11.0, 1.25, color='#1b2230', alpha=alpha_all, zorder=8))
                a.add_patch(Rectangle((bx - 5.5, by + 6.0), 11.0 * max(0.0, f['bHp']), 1.25, color='#c9a3ff', alpha=alpha_all, zorder=9))
            else:
                a.add_patch(Circle((bx, by), 5.8, fill=False, edgecolor='#ffb454', lw=1.8, ls='--', alpha=0.85, zorder=9))

        # Shots colored by shooter
        if not after_end:
            for qx, qy, qvx, qvy, qs in f['shots']:
                L = math.hypot(qvx, qvy) or 1.0
                a.plot([qx, qx - qvx / L * 2.4], [qy, qy - qvy / L * 2.4], color='#7fd4ff' if qs == 0 else '#ff9d6b', lw=1.6, zorder=7)

        # Player shield + hull bars bottom-left
        for j, (v, m, c) in enumerate(((f['sh'], f['shM'], '#7fd4ff'), (f['hl'], f['hlM'], '#c9d3df'))):
            a.add_patch(Rectangle((cx - 35, cy - 33.5 - 2.6 * j), 20, 1.4, color='#1b2230', zorder=9))
            a.add_patch(Rectangle((cx - 35, cy - 33.5 - 2.6 * j), 20 * max(0.0, v) / max(1.0, m), 1.4, color=c, zorder=10))

    ax[row][0].text(-0.04, 0.5, 'ABCDEF'[row], transform=ax[row][0].transAxes, color='#e6edf6', fontsize=15, ha='right', va='center', weight='bold')

plt.subplots_adjust(left=0.02, right=0.998, top=0.96, bottom=0.006, wspace=0.03, hspace=0.03)
plt.savefig(sys.argv[2], dpi=100, facecolor=BG)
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
