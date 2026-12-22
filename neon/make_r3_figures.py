"""Render Round 3 figures and 200-px unlabelled visual strips for physical scrap welding, stall fix, corpse-baiting, and the 3-weld boss."""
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
    # Petri forward = (-sin yaw, cos yaw), right = (cos yaw, sin yaw)
    pts = []
    for px, py in shape:
        wx = cx + (px * c - py * s) * scale
        wy = cy + (px * s + py * c) * scale
        pts.append([wx, wy])
    return pts

def draw_unlabelled_weld_strip(traces, out_name, frame_px=200, view_r=44, windows=None, center_on='hero'):
    """Render 2 rows x 4 unlabelled 200-px frames showing physical bolted dead-hull geometry, weld struts, and shield impact flashes."""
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
        span = min(max_t, 36.0)
        win = max(2.0, span / cols)
        for c_idx in range(cols):
            ax = axes[r_idx][c_idx]
            ax.set_facecolor(PANEL)
            ax.set_aspect('equal')
            ax.set_xticks([]); ax.set_yticks([])
            for sp in ax.spines.values(): sp.set_color('#252d3d')

            t0, t1 = windows[c_idx] if windows else (c_idx * win, (c_idx + 1) * win)
            G = [x for x in F if t0 <= x['t'] < t1]
            if not G:
                continue
            pts = [g['s'][0] for g in G if g['s'][0]]
            if not pts:
                continue
            if center_on == 'mid':
                # Center midway between hero and the most active enemy (welded > towing > nearest alive)
                h_q = G[-1]['s'][0]
                foes_q = [x for x in G[-1]['s'][1:] if x]
                e_q = next((x for x in foes_q if len(x) > 4 and len(x[4]) > 0), None)
                if e_q is None and foes_q:
                    e_q = min(foes_q, key=lambda x: math.hypot(x[0] - h_q[0], x[1] - h_q[1]))
                if e_q is None:
                    e_q = h_q
                cx = 0.5 * (h_q[0] + e_q[0])
                cy = 0.5 * (h_q[1] + e_q[1])
            else:
                cx, cy = float(pts[-1][0]), float(pts[-1][1])

            for k in d.get('rocks', []):
                if abs(k['x'] - cx) < view_r + 6 and abs(k['y'] - cy) < view_r + 6:
                    ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#232b3b', edgecolor='none'))

            # Loose dead cousins
            if 'cousins' in G[0]:
                max_c = max((len(g.get('cousins', [])) for g in G), default=0)
                for ci in range(max_c):
                    cpts = [g['cousins'][ci] for g in G if ci < len(g.get('cousins', [])) and g['cousins'][ci]]
                    if cpts:
                        ax.plot([p[0] for p in cpts], [p[1] for p in cpts], color='#9b84c7', ls='--', lw=1.3, alpha=0.8)
                        fl = cpts[-1][2] if len(cpts[-1]) > 2 else 0
                        ax.scatter([cpts[-1][0]], [cpts[-1][1]], s=38, marker='o',
                                   color='#d8fbff' if fl else '#8e78b8', edgecolor='#181c28', zorder=6)

            for teth in G[-1].get('tethers', []):
                x1, y1, x2, y2 = teth[:4]
                ax.plot([x1, x2], [y1, y2], color='#7ee787', lw=2.2, zorder=5)

            # Live shots if recorded (boss closeup!)
            for sh in G[-1].get('shots', []):
                ax.scatter([sh[0]], [sh[1]], s=8, color='#ff9d6b' if sh[2] == 1 else '#9fe3ff', zorder=6)

            n_ships = len(G[0]['s'])
            for i in range(n_ships):
                P = [g['s'][i] for g in G if g['s'][i]]
                if not P: continue
                is_hero = (i == 0)
                is_rival = (d['ranks'][i] == 'rival')
                col = '#58d5ff' if is_hero else ('#ff5d6c' if is_rival else '#ffb454')
                ax.plot([p[0] for p in P], [p[1] for p in P], color=col, lw=1.9 if is_hero else 1.3, alpha=0.85)
                q = P[-1]
                # Draw bolted dead-hull bodies FIRST behind/around ship with bright orange weld struts!
                welds = q[4] if len(q) > 4 and isinstance(q[4], list) else []
                for wld in welds:
                    wx, wy, fl, sh_on, gn_on = wld
                    ax.plot([q[0], wx], [q[1], wy], color='#ffb454', lw=2.0, zorder=7)
                    wpoly = hull_poly(wx, wy, q[2], 0.95, VAL_HULL)
                    ax.add_patch(Polygon(wpoly, closed=True,
                                         facecolor='#e6fdff' if fl else '#7c6a9c',
                                         edgecolor='#ffffff' if fl else '#ffb454',
                                         linewidth=1.8 if fl else 1.2, zorder=8))
                    if fl:
                        # Bright shield-block spark star!
                        ax.scatter([wx], [wy], s=70, marker='*', color='#ffffff', zorder=10)

                spoly = hull_poly(q[0], q[1], q[2], 1.15 if (is_hero or is_rival) else 0.95, HERO_HULL if is_hero else VAL_HULL)
                ax.add_patch(Polygon(spoly, closed=True, facecolor=col, edgecolor='#0b0e14', linewidth=0.9, zorder=9))

            ax.set_xlim(cx - view_r, cx + view_r)
            ax.set_ylim(cy - view_r, cy + view_r)

    plt.savefig(os.path.join(DIR, out_name), dpi=dpi, facecolor=BG)
    plt.close(fig)
    print(f'Wrote {out_name} ({cols*frame_px}x{rows*frame_px}px)')

def make_fig5():
    bA = load('r3_blockA_stall.json')['out']
    bB = load('r3_blockB_weld.json')['out']
    bC = load('r3_blockC_break.json')['out']
    bD = load('r3_blockD_boss.json')['out']

    fig = plt.figure(figsize=(20.6, 6.2), facecolor=BG)
    gs = fig.add_gridspec(1, 3, width_ratios=[1.0, 1.35, 1.2], wspace=0.26)

    # Panel 1: Block A Stall Fix (% time > 60 u & unfinished % on kite49 and kite38, seeds 11101..11124)
    ax1 = fig.add_subplot(gs[0, 0], facecolor=PANEL)
    armsA = ['today:shoal', 'r2_old_combat', 'r2_old_graft', 'r3_combat_only', 'r3_weld']
    lblA = ['Shipped\nShoal', 'R2 Old\nCombat', 'R2 Old\nGraft', 'R3 Fixed\nCombat', 'R3 Phys\nWeld']
    x1 = np.arange(len(armsA))
    w1 = 0.34
    far49 = [bA[a]['kite49']['far60'] * 100 for a in armsA]
    unf49 = [bA[a]['kite49']['unfinished'] * 100 for a in armsA]
    ax1.bar(x1 - w1/2, far49, width=w1, color='#ff7b72', label='% Time Enemies > 60 u (vs kite49)')
    ax1.bar(x1 + w1/2, unf49, width=w1, color='#f2cc60', label='% Unfinished Fights at 90 s')
    for i in range(len(armsA)):
        ax1.text(i - w1/2, far49[i] + 2, f"{far49[i]:.0f}%", ha='center', color='#ff7b72', fontsize=8.0, fontweight='bold')
        ax1.text(i + w1/2, unf49[i] + 2, f"{unf49[i]:.0f}%", ha='center', color='#f2cc60', fontsize=8.0, fontweight='bold')
    ax1.set_xticks(x1); ax1.set_xticklabels(lblA, color=FG, fontsize=8.0, fontweight='bold')
    ax1.set_ylabel('Percent (%)', color=FG, fontsize=9)
    ax1.set_ylim(0, 102); ax1.grid(axis='y', color='#21262d', lw=0.7)
    ax1.set_title('Block A: Killing the >60 u Stall (24 Seeds 11501..11524)\nFixed L_threat < L_approach in Phi(q), Zero Leash', color=FG, fontsize=9.0, fontweight='bold', pad=8)
    ax1.tick_params(colors=MUTED, labelsize=8)
    for sp in ax1.spines.values(): sp.set_color('#30363d')
    ax1.legend(loc='upper right', fontsize=7.6, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 2: Block B Physical Weld & 6 Controls (Cleared % across 6 players, seeds 11201..11224)
    ax2 = fig.add_subplot(gs[0, 1], facecolor=PANEL)
    pB = ['kite49', 'kite38', 'slash', 'circle', 'rush', 'deny_tow']
    plB = ['Kite49', 'Kite38', 'Slash', 'Circle', 'Rush', 'DenyTow']
    x2 = np.arange(len(pB))
    w2 = 0.145
    arm_specs = [
        ('neither',     '#8b949e', 'Neither (Haul Only)'),
        ('gun_only',    '#d2a8ff', 'Gun Only (No Shield)'),
        ('shield_only', '#58a6ff', 'Shield Only (No Gun)'),
        ('weld',        '#7ee787', 'Full Physical Weld'),
        ('gift_free',   '#ff7b72', 'Free Gift (No Haul)'),
    ]
    for idx, (ak, col, lbl) in enumerate(arm_specs):
        vals = [bB[ak][p]['cleared'] * 100 for p in pB]
        off = (idx - 2) * w2
        ax2.bar(x2 + off, vals, width=w2, color=col, label=lbl)
        if ak == 'weld':
            for j, v in enumerate(vals):
                ax2.text(j + off + 0.03, v + 2.8, f"{v:.0f}%", ha='center', color='#7ee787', fontsize=6.9, fontweight='bold')
    ax2.set_xticks(x2); ax2.set_xticklabels(plB, color=FG, fontsize=8.3, fontweight='bold')
    ax2.set_ylabel('Player Cleared % (90 s)', color=FG, fontsize=9)
    ax2.set_ylim(0, 118); ax2.grid(axis='y', color='#21262d', lw=0.7)
    ax2.set_title('Block B: Physical Weld Controls (24 Seeds 11601..11624)\nShield + Bolted Gun + Mass/Inertia (Zero Stat Buffs)', color=FG, fontsize=9.0, fontweight='bold', pad=8)
    ax2.tick_params(colors=MUTED, labelsize=8)
    for sp in ax2.spines.values(): sp.set_color('#30363d')
    ax2.legend(loc='upper right', fontsize=7.2, ncol=2, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 3: Block C Breaking Our Work (Corpse-Bait & Flank) + Block D 3-Weld Boss Duel
    ax3 = fig.add_subplot(gs[0, 2], facecolor=PANEL)
    cats = ['Bait\n(1v4)', 'Deny\n(1v4)', 'Kite49\n(1v4)', 'Circle\n(1v4)', 'Boss vs\nKite49', 'Boss vs\nCircle', 'Boss vs\nFlank']
    vals_ctrl = [
        bC['combat_only']['corpse_bait']['cleared'] * 100,
        bC['combat_only']['deny_tow']['cleared'] * 100,
        bC['combat_only']['kite49']['cleared'] * 100,
        bC['combat_only']['circle']['cleared'] * 100,
        bD['boss_unwelded_1v1']['kite49']['cleared'] * 100,
        bD['boss_unwelded_1v1']['circle']['cleared'] * 100,
        bD['boss_unwelded_1v1']['flank_behind']['cleared'] * 100,
    ]
    vals_weld = [
        bC['weld']['corpse_bait']['cleared'] * 100,
        bC['weld']['deny_tow']['cleared'] * 100,
        bC['weld']['kite49']['cleared'] * 100,
        bC['weld']['circle']['cleared'] * 100,
        bD['boss_3weld_full']['kite49']['cleared'] * 100,
        bD['boss_3weld_full']['circle']['cleared'] * 100,
        bD['boss_3weld_full']['flank_behind']['cleared'] * 100,
    ]
    x3 = np.arange(len(cats))
    w3 = 0.34
    ax3.bar(x3 - w3/2, vals_ctrl, width=w3, color='#8b949e', label='Control (No Corpses / Unwelded 1v1)')
    ax3.bar(x3 + w3/2, vals_weld, width=w3, color='#ff7b72', label='Physical Scrap Weld / 3-Weld Boss')
    ax3.axvline(3.5, color='#58a6ff', ls='--', lw=1.2)
    for i in range(len(cats)):
        ax3.text(i + w3/2, vals_weld[i] + 2, f"{vals_weld[i]:.0f}%", ha='center', color='#ff7b72', fontsize=7.6, fontweight='bold')
    ax3.set_xticks(x3); ax3.set_xticklabels(cats, color=FG, fontsize=7.7, fontweight='bold')
    ax3.set_ylabel('Player Cleared % (90 s)', color=FG, fontsize=9)
    ax3.set_ylim(0, 118); ax3.grid(axis='y', color='#21262d', lw=0.7)
    ax3.set_title('Block C (11701..24) Farming + Block D (11801..24) 3-Weld Boss\nCorpse-Baiting Farms Haulers; Flank Breaks the 3-Weld Boss', color=FG, fontsize=8.8, fontweight='bold', pad=8)
    ax3.tick_params(colors=MUTED, labelsize=8)
    for sp in ax3.spines.values(): sp.set_color('#30363d')
    ax3.legend(loc='upper right', fontsize=7.3, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    fig.suptitle('Neon Round 3 — Stall Fix, Physical Dead-Hull Welding (Zero Stat Buffs), Corpse-Bait Farming & 3-Weld Boss', color=FG, fontsize=11.8, fontweight='bold', y=0.99)
    plt.savefig(os.path.join(DIR, 'fig5_r3_physical_weld.png'), dpi=130, bbox_inches='tight', facecolor=BG)
    plt.close(fig)
    print('Wrote fig5_r3_physical_weld.png')

if __name__ == '__main__':
    if os.path.exists(os.path.join(DIR, 'trace_r3_weld_kite49.json')) and os.path.exists(os.path.join(DIR, 'trace_r3_combat_kite49.json')):
        draw_unlabelled_weld_strip(['trace_r3_weld_kite49.json', 'trace_r3_combat_kite49.json'], 'thumbnail_r3_weld.png', frame_px=200, view_r=38, center_on='mid')
    if os.path.exists(os.path.join(DIR, 'trace_r3_weld_bait.json')) and os.path.exists(os.path.join(DIR, 'trace_r3_weld_kite49.json')):
        draw_unlabelled_weld_strip(['trace_r3_weld_bait.json', 'trace_r3_weld_kite49.json'], 'thumbnail_r3_corpse_bait.png', frame_px=200, view_r=38, center_on='mid')
    if os.path.exists(os.path.join(DIR, 'trace_r3_boss_kite49.json')) and os.path.exists(os.path.join(DIR, 'trace_r3_boss_flank.json')):
        draw_unlabelled_weld_strip(['trace_r3_boss_kite49.json', 'trace_r3_boss_flank.json'], 'thumbnail_r3_boss.png', frame_px=200, view_r=30, center_on='mid')
    make_fig5()
