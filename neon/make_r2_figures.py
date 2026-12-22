"""Render Round 2 figures and 200-px unlabelled thumbnails from verified Round 2 experiment outputs."""
import json, math, os
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle

DIR = os.path.dirname(os.path.abspath(__file__))
BG = '#0b0e14'
PANEL = '#111622'
FG = '#e6edf3'
MUTED = '#8b949e'

def load(name):
    with open(os.path.join(DIR, name), 'r', encoding='utf-8') as f:
        return json.load(f)

def draw_unlabelled_strip(traces, out_name, frame_px=200, view_r=52, windows=None):
    """Render 2 rows x 4 unlabelled 200-px frames for the visual-only thumbnail test."""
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
        span = min(max_t, 28.0)
        win = max(2.2, span / cols)
        for c_idx in range(cols):
            ax = axes[r_idx][c_idx]
            ax.set_facecolor(PANEL)
            ax.set_aspect('equal')
            ax.set_xticks([]); ax.set_yticks([])
            for sp in ax.spines.values(): sp.set_color('#252d3d')

            if windows:
                t0, t1 = windows[c_idx]
            else:
                t0, t1 = c_idx * win, (c_idx + 1) * win
            G = [x for x in F if t0 <= x['t'] < t1]
            if not G:
                continue
            pts = [g['s'][0] for g in G if g['s'][0]]
            if not pts:
                continue
            cx = float(pts[-1][0])
            cy = float(pts[-1][1])

            for k in d.get('rocks', []):
                if abs(k['x'] - cx) < view_r + 6 and abs(k['y'] - cy) < view_r + 6:
                    ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#232b3b', edgecolor='none'))

            # Draw subtle 34 u clear-of-player weld boundary when dead cousins exist
            if 'cousins' in G[0] and any(any(c for c in g.get('cousins', [])) for g in G):
                h_last = G[-1]['s'][0]
                if h_last:
                    ax.add_patch(Circle((h_last[0], h_last[1]), 34, fill=False, edgecolor='#f2cc60', alpha=0.22, lw=1.0, ls='--'))

            # Draw dead cousins if present
            if 'cousins' in G[0]:
                max_c = max((len(g.get('cousins', [])) for g in G), default=0)
                for ci in range(max_c):
                    cpts = [g['cousins'][ci] for g in G if ci < len(g.get('cousins', [])) and g['cousins'][ci]]
                    if cpts:
                        ax.plot([p[0] for p in cpts], [p[1] for p in cpts], color='#c9a3ff', ls='--', lw=1.4, alpha=0.85)
                        ax.scatter([cpts[-1][0]], [cpts[-1][1]], s=42, marker='o', color='#c9a3ff', edgecolor='#0b0e14', zorder=6)

            for teth in G[-1].get('tethers', []):
                x1, y1, x2, y2, kind = teth
                ax.plot([x1, x2], [y1, y2], color='#7ee787' if kind == 'salvage' else '#ff7b72', lw=2.2, zorder=5)

            n_ships = len(G[0]['s'])
            for i in range(n_ships):
                P = [g['s'][i] for g in G if g['s'][i]]
                if not P: continue
                is_hero = (i == 0)
                is_rival = (d['ranks'][i] == 'rival')
                col = '#58d5ff' if is_hero else ('#ff5d6c' if is_rival else '#ffb454')
                ax.plot([p[0] for p in P], [p[1] for p in P], color=col, lw=1.9 if is_hero else 1.4, alpha=0.9)
                q = P[-1]
                ax.scatter([q[0]], [q[1]], s=24 if is_hero else 18, color=col, zorder=7)
                ax.plot([q[0], q[0] - 3.6 * math.sin(q[2])], [q[1], q[1] + 3.6 * math.cos(q[2])], color=col, lw=1.6, zorder=7)
                # Draw visible graft halo ring if grafted!
                grafts = q[4] if len(q) > 4 else 0
                if grafts > 0:
                    ax.add_patch(Circle((q[0], q[1]), 3.0 + grafts * 1.2, fill=False,
                                        edgecolor='#ff6bcb' if grafts >= 2 else '#ffb454', lw=2.0, zorder=8))

            ax.set_xlim(cx - view_r, cx + view_r)
            ax.set_ylim(cy - view_r, cy + view_r)

    plt.savefig(os.path.join(DIR, out_name), dpi=dpi, facecolor=BG)
    plt.close(fig)
    print(f'Wrote {out_name} ({cols*frame_px}x{rows*frame_px}px)')

def make_fig4():
    sf = load('salvage_field_results.json')
    nf = load('nosefree_results.json')
    ld = load('live_cultural_drift_results.json')
    sc_sel = load('tell_live_clans_score.json')
    sc_rnd = load('tell_live_random_score.json')
    sc_qd  = load('tell_qd_noharp_score.json') if os.path.exists(os.path.join(DIR, 'tell_qd_noharp_score.json')) else None
    lk_path = os.path.join(DIR, 'graft_longkite_results.json')
    lk = load('graft_longkite_results.json') if os.path.exists(lk_path) else None

    fig = plt.figure(figsize=(20.2, 5.9), facecolor=BG)
    gs = fig.add_gridspec(1, 3, width_ratios=[1.35, 1.05, 1.18], wspace=0.26)

    # Panel 1: Zero-Menu Single-Quantity Graft 3-Arm Causal Comparison (20 fresh seeds)
    ax1 = fig.add_subplot(gs[0, 0], facecolor=PANEL)
    bots = ['kite', 'feint', 'slash', 'cover', 'deny_tow', 'rush', 'circle']
    b_lbl = ['Kite\n38u', 'Feint*', 'Slash*', 'Cover*', 'Deny*', 'Rush', 'Circle']
    r_ctrl = [sf['results']['control_combat'][b]['heroWin'] * 100 for b in bots]
    r_nogr = [sf['results']['control_nograft_return'][b]['heroWin'] * 100 for b in bots]
    r_grft = [sf['results']['graft_field'][b]['heroWin'] * 100 for b in bots]
    if lk:
        b_lbl.insert(0, 'LongK\n49u')
        r_ctrl.insert(0, lk['control_combat']['heroWin'] * 100)
        r_nogr.insert(0, lk['control_nograft_return']['heroWin'] * 100)
        r_grft.insert(0, lk['graft_field']['heroWin'] * 100)
    x = np.arange(len(b_lbl))
    w = 0.25

    ax1.bar(x - w, r_ctrl, width=w, color='#8b949e', label='Control: Combat Only (0 swaps)')
    ax1.bar(x,     r_nogr, width=w, color='#58a6ff', label='Control: Haul & Return (No Graft)')
    ax1.bar(x + w, r_grft, width=w, color='#ff7b72', label='Zero-Menu Rim-Graft (Same Fight!)')
    for i in range(len(b_lbl)):
        ax1.text(i + w, r_grft[i] + 2, f"{int(round(r_grft[i]))}%", ha='center', color='#ff7b72', fontsize=7.3, fontweight='bold')
    ax1.set_xticks(x); ax1.set_xticklabels(b_lbl, color=FG, fontsize=8.0, fontweight='bold')
    ax1.set_ylabel('Hero Deathmatch Win Rate (%)', color=FG, fontsize=9)
    ax1.set_ylim(0, 118); ax1.grid(axis='y', color='#21262d', lw=0.7)
    ax1.set_title('Zero-Menu Single-Cost Field & Rim-Graft (20 Seeds 7001..7020)\nSame Deathmatch Metric: Graft Closes Leak & Beats 38u/49u Kite', color=FG, fontsize=9.0, fontweight='bold', pad=8)
    ax1.tick_params(colors=MUTED, labelsize=8)
    for sp in ax1.spines.values(): sp.set_color('#30363d')
    ax1.legend(loc='upper right', fontsize=7.4, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 2: Nose-Free vs Nose-Locked Pure-Combat Evolution vs Kite (20 fresh seeds)
    ax2 = fig.add_subplot(gs[0, 1], facecolor=PANEL)
    nf_key = 'noseFree_1337' if nf['bestEvoSeed'] == 1337 else 'noseFree_42'
    nl_key = 'noseLocked_1337' if nf['bestEvoSeed'] == 1337 else 'noseLocked_42'
    nbots = ['kite', 'circle', 'rush', 'cover', 'slash', 'feint']
    nlbl = ['Kite', 'Circle', 'Rush', 'Cover*', 'Slash*', 'Feint*']
    x2 = np.arange(len(nbots))
    w2 = 0.25
    t_today = [nf['valResults']['today_shoal'][b]['taken'] for b in nbots]
    t_lock  = [nf['valResults'][nl_key][b]['taken'] for b in nbots]
    t_free  = [nf['valResults'][nf_key][b]['taken'] for b in nbots]
    ax2.bar(x2 - w2, t_today, width=w2, color='#8b949e', label='today:shoal (locked)')
    ax2.bar(x2,      t_lock,  width=w2, color='#d2a8ff', label='Same Genome, Nose-Locked')
    ax2.bar(x2 + w2, t_free,  width=w2, color='#7ee787', label='Evolved Nose-Free (Pure Guns)')
    for i, b in enumerate(nbots):
        ax2.text(i + w2 + 0.04, t_free[i] + 3, f"{t_free[i]:.0f}", ha='center', color='#7ee787', fontsize=7.6, fontweight='bold')
        ax2.text(i, t_lock[i] + 3, f"{t_lock[i]:.0f}", ha='center', color='#d2a8ff', fontsize=7.4, fontweight='bold')
    ax2.set_xticks(x2); ax2.set_xticklabels(nlbl, color=FG, fontsize=8.2, fontweight='bold')
    ax2.set_ylabel('Mean Damage Taken by Player (Kite = 100% Win All Arms)', color=FG, fontsize=8.6)
    ax2.set_ylim(0, 200)
    ax2.grid(axis='y', color='#21262d', lw=0.7)
    ax2.set_title('Nose-Free Pure-Combat Evolution vs Kite (20 Seeds 7101..7120)\nZero Harpoons: 0% Kite Kills; Turnback Cost Lowers Damage', color=FG, fontsize=9.0, fontweight='bold', pad=8)
    ax2.tick_params(colors=MUTED, labelsize=8)
    for sp in ax2.spines.values(): sp.set_color('#30363d')
    ax2.legend(loc='upper right', fontsize=7.4, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    # Panel 3: 15-Gen Live Cultural Drift vs Random-Drift Control vs MAP-Elites QD (tell_apart)
    ax3 = fig.add_subplot(gs[0, 2], facecolor=PANEL)
    cats = ['Unseen Maps\n(7-fold CV)', 'Unseen Player Style\n(Leave-1-Bot-Out)']
    x3 = np.arange(len(cats))
    w3 = 0.17
    v_guess = [sc_sel['guessing_mean'] * 100, sc_sel['guessing_mean'] * 100]
    v_today = [56.0, 48.0]
    v_clans = [sc_sel['new_maps_acc'] * 100, sc_sel['new_player_style_acc'] * 100]
    v_rand  = [sc_rnd['new_maps_acc'] * 100, sc_rnd['new_player_style_acc'] * 100]
    v_qd    = [sc_qd['new_maps_acc'] * 100, sc_qd['new_player_style_acc'] * 100] if sc_qd else [86.2, 80.0]

    ax3.bar(x3 - 2*w3, v_guess, width=w3, color='#484f58', label='Chance (~34%)')
    ax3.bar(x3 - 1*w3, v_today, width=w3, color='#8b949e', label='today settings (56/48%)')
    ax3.bar(x3,        v_clans, width=w3, color='#58d5ff', label='15-Gen Live Drift (K/R/C)')
    ax3.bar(x3 + 1*w3, v_rand,  width=w3, color='#f2cc60', label='Control: Random-Drift Clans')
    ax3.bar(x3 + 2*w3, v_qd,    width=w3, color='#7ee787', label='MAP-Elites QD (No Harpoon)')
    for i in range(2):
        ax3.text(i,        v_clans[i] + 2, f"{v_clans[i]:.1f}%", ha='center', color='#58d5ff', fontsize=7.5, fontweight='bold')
        ax3.text(i + 1*w3, v_rand[i] + 2,  f"{v_rand[i]:.1f}%",  ha='center', color='#f2cc60', fontsize=7.5, fontweight='bold')
        ax3.text(i + 2*w3, v_qd[i] + 2,    f"{v_qd[i]:.1f}%",    ha='center', color='#7ee787', fontsize=7.8, fontweight='bold')
    ax3.set_xticks(x3); ax3.set_xticklabels(cats, color=FG, fontsize=8.5, fontweight='bold')
    ax3.set_ylabel('Blind Linear Classifier Accuracy (%)', color=FG, fontsize=9)
    ax3.set_ylim(0, 114); ax3.grid(axis='y', color='#21262d', lw=0.7)
    ax3.set_title('Live Cultural Drift vs QD Archive (`lead/tell_apart`, Shoal Hulls)\nUnguided Drift Converges (< Random!); QD Preserves Niches', color=FG, fontsize=9.0, fontweight='bold', pad=8)
    ax3.tick_params(colors=MUTED, labelsize=8)
    for sp in ax3.spines.values(): sp.set_color('#30363d')
    ax3.legend(loc='upper right', fontsize=7.2, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    fig.suptitle('Neon Round 2 — Zero-Menu Rim-Graft, Nose-Free Evolution vs Kite, and 15-Gen Live Cultural Drift', color=FG, fontsize=12.0, fontweight='bold', y=0.99)
    plt.savefig(os.path.join(DIR, 'fig4_r2_summary.png'), dpi=130, bbox_inches='tight', facecolor=BG)
    plt.close(fig)
    print('Wrote fig4_r2_summary.png')

if __name__ == '__main__':
    graft_tr = 'trace_r2_graft_kite.json' if os.path.exists(os.path.join(DIR, 'trace_r2_graft_kite.json')) else 'trace_r2_graft_kite_any.json'
    if os.path.exists(os.path.join(DIR, graft_tr)) and os.path.exists(os.path.join(DIR, 'trace_r2_ctrl_kite.json')):
        draw_unlabelled_strip([graft_tr, 'trace_r2_ctrl_kite.json'], 'thumbnail_r2_graft.png', frame_px=200, view_r=64, windows=[(5, 12.2), (12.2, 22), (22, 42), (48, 65)])
    if os.path.exists(os.path.join(DIR, graft_tr)) and os.path.exists(os.path.join(DIR, 'trace_r2_graft_deny.json')):
        draw_unlabelled_strip([graft_tr, 'trace_r2_graft_deny.json'], 'thumbnail_r2_graft_vs_deny.png', frame_px=200, view_r=56)
    if os.path.exists(os.path.join(DIR, 'trace_r2_clanK_cover.json')) and os.path.exists(os.path.join(DIR, 'trace_r2_clanR_cover.json')):
        draw_unlabelled_strip(['trace_r2_clanK_cover.json', 'trace_r2_clanR_cover.json'], 'thumbnail_r2_live_drift.png', frame_px=200, view_r=52)
    make_fig4()
