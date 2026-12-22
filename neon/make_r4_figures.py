"""Render Round 4 figures and 200-px unlabelled visual strips:
  - thumbnail_r4_endless_boss.png: organic 0 -> 1 -> 2 -> 3-weld growth in continuous reinforced combat
  - thumbnail_r4_home_escape.png:  continuous eHome drop-off escape (kite49 vs cut_dock, same seed)
  - thumbnail_r4_trophy.png:       Your Last Hull (red Shoal wearing your cyan Vanguard prow, kite49 vs strip_flank)
  - fig6_r4_summary.png:           Blocks 1, 2, and 3+4 held-out summary chart
"""
import json, math, os
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

DIR = os.path.dirname(os.path.abspath(__file__))
BG = '#0b0e14'
PANEL = '#111622'
FG = '#e6edf3'
MUTED = '#8b949e'

VAL_HULL = np.array([[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]])
HERO_HULL = np.array([[0, 1.7], [1.3, -1.0], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1.0]])

def load(name):
    with open(os.path.join(DIR, name), 'r', encoding='utf-8') as f:
        return json.load(f)

def hull_poly(cx, cy, yaw, scale, shape):
    c, s = math.cos(yaw), math.sin(yaw)
    return [[cx + (px * c - py * s) * scale, cy + (px * s + py * c) * scale] for px, py in shape]

def draw_endless_boss_strip(fname='trace_r4_endless_boss.json', out_name='thumbnail_r4_endless_boss.png', frame_px=200, view_r=38):
    """4 unlabelled 200-px snapshots of a single survivor organically reaching 0 -> 1 -> 2 -> 3 welds."""
    d = load(fname)
    F = d['frames']
    if not F:
        return
    # Find the ship ID that reached 3 welds
    boss_id = None
    for f in F:
        for foe in f['foes']:
            if len(foe[5]) >= 3:
                boss_id = foe[0]
                break
        if boss_id is not None:
            break
    if boss_id is None:
        return

    # Pick 4 milestone frame indices: first time boss_id has 0 (near fight), 1, 2, and 3 welds (plus a few frames into 3)
    idxs = []
    for target_w in [0, 1, 2, 3]:
        cand = [i for i, f in enumerate(F) if any(x[0] == boss_id and len(x[5]) == target_w for x in f['foes'])]
        if cand:
            idxs.append(cand[min(len(cand) - 1, 4 if target_w == 3 else 1)])
        else:
            idxs.append(min(len(F) - 1, int(len(F) * (target_w + 1) / 4)))

    dpi = 100
    fig, axes = plt.subplots(1, 4, figsize=(4 * frame_px / dpi, frame_px / dpi), dpi=dpi, facecolor=BG)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.99, bottom=0.01, wspace=0.04)

    for c_idx, f_idx in enumerate(idxs):
        ax = axes[c_idx]
        ax.set_facecolor(PANEL)
        ax.set_aspect('equal')
        ax.set_xticks([]); ax.set_yticks([])
        for sp in ax.spines.values(): sp.set_color('#252d3d')

        G = F[max(0, f_idx - 22):f_idx + 1]
        cur = F[f_idx]
        boss_q = next((x for x in cur['foes'] if x[0] == boss_id), None)
        hq = cur['hero']
        cx, cy = (boss_q[1], boss_q[2]) if boss_q else (hq[0], hq[1])

        for k in d.get('rocks', []):
            if abs(k['x'] - cx) < view_r + 6 and abs(k['y'] - cy) < view_r + 6:
                ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#232b3b', edgecolor='none'))

        # Trails for hero & boss
        ax.plot([g['hero'][0] for g in G], [g['hero'][1] for g in G], color='#58d5ff', lw=1.8, alpha=0.85)
        btrail = [next((x for x in g['foes'] if x[0] == boss_id), None) for g in G]
        btrail = [x for x in btrail if x]
        if btrail:
            ax.plot([x[1] for x in btrail], [x[2] for x in btrail], color='#ff5d6c', lw=1.6, alpha=0.85)

        for c in cur.get('cousins', []):
            ax.scatter([c[0]], [c[1]], s=36, color='#8e78b8', edgecolor='#181c28', zorder=6)
        for teth in cur.get('tethers', []):
            ax.plot([teth[0], teth[2]], [teth[1], teth[3]], color='#7ee787', lw=2.2, zorder=5)

        # Draw hero
        ax.add_patch(Polygon(hull_poly(hq[0], hq[1], hq[2], 1.15, HERO_HULL), closed=True,
                             facecolor='#58d5ff', edgecolor='#0b0e14', linewidth=0.9, zorder=9))
        # Draw all alive foes + welds
        for foe in cur['foes']:
            fid, fx, fy, fyaw, is_riv, welds = foe
            col = '#ff5d6c' if (fid == boss_id or is_riv) else '#ffb454'
            for wld in welds:
                wx, wy, fl = wld[0], wld[1], wld[2]
                ax.plot([fx, wx], [fy, wy], color='#ffb454', lw=2.0, zorder=7)
                ax.add_patch(Polygon(hull_poly(wx, wy, fyaw, 1.0, VAL_HULL), closed=True,
                                     facecolor='#e6fdff' if fl else '#7c6a9c',
                                     edgecolor='#ffffff' if fl else '#ffb454', linewidth=1.5, zorder=8))
                if fl:
                    ax.scatter([wx], [wy], s=65, marker='*', color='#ffffff', zorder=10)
            ax.add_patch(Polygon(hull_poly(fx, fy, fyaw, 1.15 if is_riv else 0.95, VAL_HULL), closed=True,
                                 facecolor=col, edgecolor='#0b0e14', linewidth=0.9, zorder=9))

        ax.set_xlim(cx - view_r, cx + view_r)
        ax.set_ylim(cy - view_r, cy + view_r)

    plt.savefig(os.path.join(DIR, out_name), dpi=dpi, facecolor=BG)
    plt.close(fig)
    print(f'Wrote {out_name} ({4*frame_px}x{frame_px}px)')

def draw_pair_strip(traces, out_name, frame_px=200, view_r=44, show_dock=False, trophy_mode=False):
    """2 rows x 4 unlabelled 200-px frames comparing two player policies on the same seed."""
    cols = 4
    rows = len(traces)
    dpi = 100
    fig, axes = plt.subplots(rows, cols, figsize=(cols * frame_px / dpi, rows * frame_px / dpi),
                             dpi=dpi, facecolor=BG, squeeze=False)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.99, bottom=0.01, wspace=0.04, hspace=0.06)

    for r_idx, fname in enumerate(traces):
        d = load(fname)
        F = d['frames']
        max_t = F[-1]['t'] if F else 12
        span = min(max_t, 52.0 if show_dock else 40.0)
        win = max(1.5, span / cols)
        dock = d.get('homeDock')

        for c_idx in range(cols):
            ax = axes[r_idx][c_idx]
            ax.set_facecolor(PANEL)
            ax.set_aspect('equal')
            ax.set_xticks([]); ax.set_yticks([])
            for sp in ax.spines.values(): sp.set_color('#252d3d')

            t0, t1 = c_idx * win, (c_idx + 1) * win
            G = [x for x in F if t0 <= x['t'] <= t1 + 0.2]
            if not G:
                G = [F[-1]]
            hq = G[-1]['s'][0] or next((g['s'][0] for g in reversed(G) if g['s'][0]), None)
            if not hq:
                continue
            foes_q = [x for x in G[-1]['s'][1:] if x]
            # Focus on trophy carrier / welded ship / dock midpoint
            if show_dock and dock and c_idx >= 2:
                e_q = next((x for x in foes_q if len(x) > 4 and len(x[4]) > 0), None)
                if e_q is not None:
                    cx = 0.55 * dock['x'] + 0.45 * e_q[0]
                    cy = 0.55 * dock['y'] + 0.45 * e_q[1]
                else:
                    cx = 0.65 * dock['x'] + 0.35 * hq[0]
                    cy = 0.65 * dock['y'] + 0.35 * hq[1]
            else:
                e_q = next((x for x in foes_q if len(x) > 4 and len(x[4]) > 0), None)
                if e_q is None and foes_q:
                    e_q = min(foes_q, key=lambda x: math.hypot(x[0] - hq[0], x[1] - hq[1]))
                cx = 0.5 * (hq[0] + (e_q[0] if e_q else hq[0]))
                cy = 0.5 * (hq[1] + (e_q[1] if e_q else hq[1]))

            for k in d.get('rocks', []):
                if abs(k['x'] - cx) < view_r + 8 and abs(k['y'] - cy) < view_r + 8:
                    ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#232b3b', edgecolor='none'))

            if show_dock and dock:
                ax.add_patch(Circle((dock['x'], dock['y']), dock['r'], facecolor='#ffb45418',
                                    edgecolor='#ffb454', lw=1.8, ls='--', zorder=3))

            # Loose dead cousins
            max_c = max((len(g.get('cousins', [])) for g in G), default=0)
            for ci in range(max_c):
                cpts = [g['cousins'][ci] for g in G if ci < len(g.get('cousins', [])) and g['cousins'][ci]]
                if cpts:
                    is_tr = len(cpts[-1]) > 2 and cpts[-1][2] == 1
                    ax.plot([p[0] for p in cpts], [p[1] for p in cpts], color='#58d5ff' if is_tr else '#9b84c7', ls='--', lw=1.2, alpha=0.8)
                    ax.scatter([cpts[-1][0]], [cpts[-1][1]], s=42, color='#58d5ff' if is_tr else '#8e78b8', edgecolor='#181c28', zorder=6)

            for teth in G[-1].get('tethers', []):
                ax.plot([teth[0], teth[2]], [teth[1], teth[3]], color='#7ee787', lw=2.2, zorder=5)

            for sh in G[-1].get('shots', []):
                is_tr_shot = len(sh) > 3 and sh[3] == 1
                scol = '#58d5ff' if is_tr_shot else ('#ff9d6b' if sh[2] == 1 else '#9fe3ff')
                ax.scatter([sh[0]], [sh[1]], s=18 if is_tr_shot else 9, color=scol, zorder=7)

            n_ships = len(G[0]['s'])
            for i in range(n_ships):
                P = [g['s'][i] for g in G if g['s'][i]]
                if not P:
                    continue
                is_hero = (i == 0)
                is_rival = (d['ranks'][i] == 'rival')
                col = '#58d5ff' if is_hero else ('#ff5d6c' if is_rival else '#ffb454')
                ax.plot([p[0] for p in P], [p[1] for p in P], color=col, lw=1.9 if is_hero else 1.3, alpha=0.85)
                q = P[-1]
                welds = q[4] if len(q) > 4 and isinstance(q[4], list) else []
                for wld in welds:
                    wx, wy, fl = wld[0], wld[1], wld[2]
                    is_tr = (len(wld) > 3 and wld[3] == 1)
                    ax.plot([q[0], wx], [q[1], wy], color='#ffb454', lw=2.2, zorder=7)
                    shape = HERO_HULL if is_tr else VAL_HULL
                    fcol = '#ffffff' if fl else ('#38e8ff' if is_tr else '#7c6a9c')
                    ax.add_patch(Polygon(hull_poly(wx, wy, q[2], 1.45 if is_tr else 0.98, shape), closed=True,
                                         facecolor=fcol, edgecolor='#ffffff' if fl else '#ffb454',
                                         linewidth=1.1 if is_tr else 1.2, zorder=8))
                    if fl:
                        ax.scatter([wx], [wy], s=72, marker='*', color='#ffffff', zorder=10)
                spoly = hull_poly(q[0], q[1], q[2], 1.15 if (is_hero or is_rival) else 0.95, HERO_HULL if is_hero else VAL_HULL)
                ax.add_patch(Polygon(spoly, closed=True, facecolor=col, edgecolor='#0b0e14', linewidth=0.9, zorder=9))

            ax.set_xlim(cx - view_r, cx + view_r)
            ax.set_ylim(cy - view_r, cy + view_r)

    plt.savefig(os.path.join(DIR, out_name), dpi=dpi, facecolor=BG)
    plt.close(fig)
    print(f'Wrote {out_name} ({cols*frame_px}x{rows*frame_px}px)')

def make_fig6():
    b1 = load('r4_block1_endless.json')['out']
    b2 = load('r4_block2_home.json')['out']
    b3 = load('r4_block3_trophy.json')['out']

    fig = plt.figure(figsize=(21.2, 6.4), facecolor=BG)
    gs = fig.add_gridspec(1, 3, width_ratios=[1.15, 1.25, 1.3], wspace=0.25)

    # Panel 1: Block 1 Continuous Fights (3-weld boss share at 90s and 180s across players, 31001..31032)
    ax1 = fig.add_subplot(gs[0, 0], facecolor=PANEL)
    p1 = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'human_pace']
    pl1 = ['Kite49', 'Kite38', 'Circle', 'Orb14\nLag', 'Rush', 'Deny\nTow', 'Human\nPace']
    x1 = np.arange(len(p1))
    w1 = 0.26
    b3_90 = [b1['weld_endless'][p]['boss3_90'] * 100 for p in p1]
    b3_180 = [b1['weld_endless'][p]['boss3_180'] * 100 for p in p1]
    b3_home = [b1['weld_home_endless'][p]['boss3_180'] * 100 for p in p1]
    ax1.bar(x1 - w1, b3_90, width=w1, color='#58a6ff', label='3-Weld Boss by 90 s (No Dock)')
    ax1.bar(x1, b3_180, width=w1, color='#ff7b72', label='3-Weld Boss by 180 s (No Dock)')
    ax1.bar(x1 + w1, b3_home, width=w1, color='#7ee787', label='3-Weld Boss by 180 s (With Dock)')
    for i in range(len(p1)):
        if b3_180[i] >= 3:
            ax1.text(i, b3_180[i] + 2, f"{b3_180[i]:.0f}%", ha='center', color='#ff7b72', fontsize=7.2, fontweight='bold')
    ax1.set_xticks(x1); ax1.set_xticklabels(pl1, color=FG, fontsize=7.6, fontweight='bold')
    ax1.set_ylabel('Fights Forming a 3-Weld Boss (%)', color=FG, fontsize=9)
    ax1.set_ylim(0, 112); ax1.grid(axis='y', color='#21262d', lw=0.7)
    ax1.set_title('Block 1: Organic 3-Weld Boss in Continuous Waves\n32 Fresh Seeds (31001..31032), petri/more.mjs', color=FG, fontsize=8.8, fontweight='bold', pad=8)
    ax1.tick_params(colors=MUTED, labelsize=8)
    for sp in ax1.spines.values(): sp.set_color('#30363d')
    ax1.legend(loc='upper right', fontsize=7.2, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 2: Block 2 Continuous eHome Standoff Break (48 fresh seeds 32001..32048)
    ax2 = fig.add_subplot(gs[0, 1], facecolor=PANEL)
    p2 = ['kite49', 'kite38', 'circle', 'orbit14lag', 'rush', 'deny_tow', 'cut_dock', 'flank_behind']
    pl2 = ['K49', 'K38', 'Circ', 'Orb14', 'Rush', 'Deny', 'Cut\nDock', 'Flank']
    x2 = np.arange(len(p2))
    w2 = 0.22
    clr_nd = [b2['weld_nodock'][p]['pureClr'] * 100 for p in p2]
    unf_nd = [b2['weld_nodock'][p]['unfinished'] * 100 for p in p2]
    clr_hm = [b2['weld_home'][p]['pureClr'] * 100 for p in p2]
    bnk_hm = [b2['weld_home'][p]['bankExit'] * 100 for p in p2]
    ax2.bar(x2 - 1.5*w2, clr_nd, width=w2, color='#8b949e', label='No-Dock: Pure Clear %')
    ax2.bar(x2 - 0.5*w2, unf_nd, width=w2, color='#f2cc60', label='No-Dock: Unfinished 90s %')
    ax2.bar(x2 + 0.5*w2, clr_hm, width=w2, color='#7ee787', label='Home-Dock: Pure Clear %')
    ax2.bar(x2 + 1.5*w2, bnk_hm, width=w2, color='#ff7b72', label='Home-Dock: Hauled Out %')
    ax2.set_xticks(x2); ax2.set_xticklabels(pl2, color=FG, fontsize=7.8, fontweight='bold')
    ax2.set_ylabel('Share of Fights (%)', color=FG, fontsize=9)
    ax2.set_ylim(0, 118); ax2.grid(axis='y', color='#21262d', lw=0.7)
    ax2.set_title('Block 2: Continuous eHome Breaks the Standoff\n48 Fresh Seeds (32001..32048), Frozen wHome=5.2', color=FG, fontsize=8.8, fontweight='bold', pad=8)
    ax2.tick_params(colors=MUTED, labelsize=8)
    for sp in ax2.spines.values(): sp.set_color('#30363d')
    ax2.legend(loc='upper right', fontsize=7.1, ncol=2, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 3: Block 3 Your Last Hull + Controls (48 fresh seeds 33001..33048)
    ax3 = fig.add_subplot(gs[0, 2], facecolor=PANEL)
    p3 = ['kite49', 'kite38', 'circle', 'rush', 'cover', 'orbit14lag', 'deny_tow', 'strip_flank']
    pl3 = ['K49', 'K38', 'Circ', 'Rush', 'Cover', 'Orb14', 'Deny', 'Strip\nFlank']
    x3 = np.arange(len(p3))
    w3 = 0.17
    specs = [
        ('trophy_minion',      '#8b949e', 'Dead Mate Prow (Control)'),
        ('trophy_shield_only', '#58a6ff', 'Your Shield Only'),
        ('trophy_gun_only',    '#d2a8ff', 'Your Gun Only'),
        ('trophy_worn',        '#ff7b72', 'Wearing Your Last Hull'),
        ('trophy_race',        '#f2cc60', 'Racing for Your Hull'),
    ]
    for idx, (ak, col, lbl) in enumerate(specs):
        vals = [b3[ak][p]['cleared'] * 100 for p in p3]
        off = (idx - 2) * w3
        ax3.bar(x3 + off, vals, width=w3, color=col, label=lbl)
    ax3.set_xticks(x3); ax3.set_xticklabels(pl3, color=FG, fontsize=7.6, fontweight='bold')
    ax3.set_ylabel('Player Cleared % (90 s)', color=FG, fontsize=9)
    ax3.set_ylim(0, 120); ax3.grid(axis='y', color='#21262d', lw=0.7)
    ax3.set_title('Block 3: Your Last Hull vs Paired Controls\n48 Fresh Seeds (33001..33048), Hero Gun = Lasers', color=FG, fontsize=8.8, fontweight='bold', pad=8)
    ax3.tick_params(colors=MUTED, labelsize=8)
    for sp in ax3.spines.values(): sp.set_color('#30363d')
    ax3.legend(loc='upper right', fontsize=6.9, ncol=2, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    fig.suptitle('Neon Round 4 — Continuous-Wave Boss Emergence, Continuous Home Pull & Your Last Hull', color=FG, fontsize=11.8, fontweight='bold', y=0.99)
    plt.savefig(os.path.join(DIR, 'fig6_r4_summary.png'), dpi=130, bbox_inches='tight', facecolor=BG)
    plt.close(fig)
    print('Wrote fig6_r4_summary.png')

if __name__ == '__main__':
    if os.path.exists(os.path.join(DIR, 'trace_r4_endless_boss.json')):
        draw_endless_boss_strip()
    if os.path.exists(os.path.join(DIR, 'trace_r4_home_kite49.json')) and os.path.exists(os.path.join(DIR, 'trace_r4_home_cutdock.json')):
        draw_pair_strip(['trace_r4_home_kite49.json', 'trace_r4_home_cutdock.json'], 'thumbnail_r4_home_escape.png', frame_px=200, view_r=44, show_dock=True)
    if os.path.exists(os.path.join(DIR, 'trace_r4_trophy_kite49.json')) and os.path.exists(os.path.join(DIR, 'trace_r4_trophy_strip.json')):
        draw_pair_strip(['trace_r4_trophy_kite49.json', 'trace_r4_trophy_strip.json'], 'thumbnail_r4_trophy.png', frame_px=200, view_r=38, trophy_mode=True)
    make_fig6()
