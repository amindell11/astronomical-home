"""Generate publication-grade figures for Neon Round 1 from validated MPC MAP-Elites, Cultural Drift, and Salvage Ecology."""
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

BOT_SHORT = {'circle': 'Cir', 'rush': 'Rsh', 'kite': 'Kit', 'cover': 'Cov*', 'slash': 'Sls*', 'feint': 'Fnt*'}
BOT_ORDER = ['circle', 'rush', 'kite', 'cover', 'slash', 'feint']

def load_json(name):
    with open(os.path.join(DIR, name), 'r', encoding='utf-8') as f:
        return json.load(f)

def make_fig1():
    val = load_json('validation_mpc.json')
    base = load_json('baseline_today.json')
    marg = load_json('marginal_ecology_results.json')['results']

    fig = plt.figure(figsize=(20.6, 6.6), facecolor=BG)
    gs = fig.add_gridspec(1, 3, width_ratios=[1.0, 1.0, 1.48], wspace=0.52)
    GRID = 5

    # Panels 1 & 2: 5x5 MPC MAP-Elites Archives (evoSeed 42 vs evoSeed 1337)
    for idx, (vkey, title) in enumerate([
        ('val42', f"MPC MAP-Elites (evoSeed=42, 8 unseen seeds)\nCF r={val['val42']['rCF']}, Range r={val['val42']['rRange']} | Held-out r={val['val42']['rHeldCF']}/{val['val42']['rHeldRange']}"),
        ('val1337', f"Independent Seed (evoSeed=1337, 8 unseen seeds)\nCF r={val['val1337']['rCF']}, Range r={val['val1337']['rRange']} | Held-out r={val['val1337']['rHeldCF']}/{val['val1337']['rHeldRange']}")
    ]):
        ax = fig.add_subplot(gs[0, idx], facecolor=PANEL)
        grid = np.full((GRID, GRID), np.nan)
        ann = [['' for _ in range(GRID)] for _ in range(GRID)]
        cells = val[vkey]['evaluated']
        for c in cells:
            ix, iy = c['ix'], c['iy']
            grid[iy, ix] = c['meanTaken']
            hmark = 'H' if c['hasHarpoon'] else 'G'
            ann[iy][ix] = f"{BOT_SHORT[c['worstPlayerBot']]}\n{int(round(c['meanHeroDied']*100))}% {hmark}"

        cmap = plt.cm.inferno.copy()
        cmap.set_bad('#181d2a')
        im = ax.imshow(grid, origin='lower', cmap=cmap, vmin=45, vmax=185, extent=[0.08, 0.64, 0.14, 0.80], aspect='auto')
        for iy in range(GRID):
            for ix in range(GRID):
                if ann[iy][ix]:
                    v = grid[iy, ix]
                    txt_col = '#0b0e14' if v > 135 else '#f0f6fc'
                    cx = 0.08 + (ix + 0.5) / GRID * 0.56
                    cy = 0.14 + (iy + 0.5) / GRID * 0.66
                    ax.text(cx, cy, ann[iy][ix], ha='center', va='center', fontsize=7.5, fontweight='bold', color=txt_col)

        markers = {'shoal': ('o', '#00e5ff'), 'bastion': ('s', '#58ff7a'), 'veil': ('^', '#d2a8ff')}
        today_rng = {'shoal': 0.52, 'bastion': 0.43, 'veil': 0.78}
        for fac, (mk, col) in markers.items():
            cf = float(np.mean([base[fac][b]['bdCrossfire'] for b in ['circle', 'rush', 'kite']]))
            ax.scatter([cf], [today_rng[fac]], s=115, marker=mk, facecolor=col, edgecolor='#0b0e14', linewidth=1.4, zorder=6, label=f'today:{fac}')

        ax.set_xlabel('Player-Side Crossfire Index (0=Front Wall, 1=Surround)', color=FG, fontsize=8.8)
        ax.set_ylabel('Player-Side Engagement Range (0=9u Brawl, 1=32u Standoff)', color=FG, fontsize=8.8)
        ax.set_title(title, color=FG, fontsize=9.0, fontweight='bold', pad=8)
        ax.tick_params(colors=MUTED, labelsize=8)
        for sp in ax.spines.values(): sp.set_color('#30363d')
        if idx == 0:
            ax.legend(loc='upper left', fontsize=7.5, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)
        cbar = fig.colorbar(im, ax=ax, fraction=0.046, pad=0.03)
        cbar.set_label('Mean Dmg to Player (unseen seeds)', color=MUTED, fontsize=7.5)
        cbar.ax.tick_params(colors=MUTED, labelsize=7)

    # Panel 3: Different-Answer Matrix across all 6 bots (* = held-out)
    ax3 = fig.add_subplot(gs[0, 2], facecolor=PANEL)
    ev42 = {c['key']: c for c in val['val42']['evaluated']}
    ev1337 = {c['key']: c for c in val['val1337']['evaluated']}
    hl = val['highlights']

    rows_data, row_labels = [], []
    for fac in ['shoal', 'bastion', 'veil']:
        rows_data.append([base[fac][b]['heroWinRate'] * 100 for b in BOT_ORDER])
        row_labels.append(f'today:{fac} (Win%)')

    for c, tag in [
        (ev1337['2,1'], "QD Kite-Hunt (2,1 s1337)"),
        (ev42['1,0'], "QD Pincer (1,0 s42)"),
        (ev42['0,3'], "QD Pure-Guns (0,3 s42)"),
    ]:
        rows_data.append([c['perBot'][b]['heroWin'] * 100 for b in BOT_ORDER])
        row_labels.append(f"{tag}\nCF={c['testAllCF']:.2f} R={c['testAllRange']:.2f} (Win%)")

    # Same-metric ecology comparison: % of enemy squad destroyed (zero moved goalposts!)
    for arm, denom, lbl in [
        ('control_4', 4.0, 'Control: 4 Fighters\n(Enemies Destroyed %)'),
        ('control_2', 2.0, 'Control: 2 Fighters\n(Enemies Destroyed %)'),
        ('self_feeding', 4.0, 'Eco: Self-Feeding (0 wrk)\n(Enemies Destroyed %)'),
        ('enemy_side', 4.0, 'Eco: Enemy-Side (2 wrk)\n(Enemies Destroyed %)'),
    ]:
        rows_data.append([marg[arm][b]['destroyed'] / denom * 100 for b in BOT_ORDER])
        row_labels.append(lbl)

    mat = np.array(rows_data)
    im3 = ax3.imshow(mat, cmap='RdYlGn', vmin=0, vmax=100, aspect='auto')
    for r in range(mat.shape[0]):
        for c_i in range(mat.shape[1]):
            v = mat[r, c_i]
            tcol = '#0b0e14' if 28 < v < 78 else '#f0f6fc'
            ax3.text(c_i, r, f'{int(round(v))}%', ha='center', va='center', fontsize=8.3, fontweight='bold', color=tcol)
    ax3.axhline(2.5, color='#ffffff', lw=1.4, ls='--')
    ax3.axhline(5.5, color='#58a6ff', lw=1.8, ls='-')
    ax3.axhline(7.5, color='#f2cc60', lw=1.2, ls=':')
    ax3.set_xticks(range(len(BOT_ORDER)))
    ax3.set_xticklabels([BOT_SHORT[b] for b in BOT_ORDER], color=FG, fontsize=8.5, fontweight='bold')
    ax3.set_yticks(range(len(row_labels)))
    ax3.set_yticklabels(row_labels, color=FG, fontsize=7.6)
    ax3.set_title('Different-Answer Matrix (Unseen Seeds, * = Held-Out Bots)\nTop 6: Combat Win % (kite=88-100%) | Bottom 4: Same-Metric Kills % (kite flips!)', color=FG, fontsize=8.8, fontweight='bold', pad=8)
    for sp in ax3.spines.values(): sp.set_color('#30363d')
    cbar3 = fig.colorbar(im3, ax=ax3, fraction=0.046, pad=0.03)
    cbar3.set_label('Player Win % (top) / Squad Destroyed % (bottom)', color=MUTED, fontsize=7.3)
    cbar3.ax.tick_params(colors=MUTED, labelsize=7)

    fig.suptitle('Neon Round 1 — MPC MAP-Elites on Player-Side Descriptors & Unscripted Marginal Ecology Flip', color=FG, fontsize=12.2, fontweight='bold', y=0.99)
    plt.savefig(os.path.join(DIR, 'fig1_map_elites.png'), dpi=130, bbox_inches='tight', facecolor=BG)
    plt.close(fig)
    print('Wrote fig1_map_elites.png')


def make_fig2():
    traces = [
        ('trace_mpc_kite_hunter.json', 'Evolved Kite-Hunter (2,1 s1337)\nvs kite (seed 101)'),
        ('trace_mpc_pincer.json', 'Evolved Crossfire-Pincer (1,0 s42)\nvs held-out feint* (seed 101)'),
        ('trace_mpc_noharp.json', 'Evolved Pure-Guns (0,3 s42, No Harp)\nvs circle (seed 101)'),
        ('trace_marg_self_feeding_kite.json', 'Unscripted Self-Feeding Ecology\n(0 wrecks) vs kite (seed 103)'),
    ]
    traces = [(f, t) for f, t in traces if os.path.exists(os.path.join(DIR, f))]
    cols = 4
    fig, axes = plt.subplots(len(traces), cols, figsize=(4.0 * cols, 3.8 * len(traces)), squeeze=False, facecolor=BG)

    for r_idx, (fname, label) in enumerate(traces):
        d = load_json(fname)
        F = d['frames']
        max_t = F[-1]['t'] if F else 12
        win = max(2.5, min(5.5, math.ceil(max_t / cols)))
        has_prizes = any('prizes' in g for g in F)
        has_wrecks = any('wrecks' in g for g in F)
        for c_idx in range(cols):
            ax = axes[r_idx][c_idx]
            ax.set_facecolor(PANEL)
            ax.set_aspect('equal')
            ax.tick_params(colors='#556', labelsize=6.5)
            for sp in ax.spines.values(): sp.set_color('#252d3d')

            t0, t1 = c_idx * win, (c_idx + 1) * win
            G = [x for x in F if t0 <= x['t'] < t1]
            if not G:
                if d.get('died') or d.get('heroDied'):
                    outcome = 'HERO DIED'
                elif 'extractedCousins' in d:
                    outcome = f"COUSIN EXTRACTED ({d.get('extractedCousins')})"
                elif 'extracted' in d:
                    outcome = f"EXTRACTED {d.get('extracted')}"
                else:
                    outcome = 'OVER'
                ax.text(0.5, 0.5, outcome, transform=ax.transAxes, ha='center', va='center', color='#ff7b72', fontsize=9.5, fontweight='bold')
                ax.set_xticks([]); ax.set_yticks([])
                continue

            pts = [g['s'][0] for g in G if g['s'][0]]
            if not pts: continue
            cx = float(np.mean([p[0] for p in pts]))
            cy = float(np.mean([p[1] for p in pts]))
            R = 62 if (has_prizes or has_wrecks) else 46

            if has_prizes or has_wrecks:
                ax.add_patch(Circle((0, 0), 76 if has_prizes else 66, fill=False, edgecolor='#f2cc60', alpha=0.30, lw=1.2, ls='--'))
            for k in d.get('rocks', []):
                if abs(k['x'] - cx) < R + 8 and abs(k['y'] - cy) < R + 8:
                    ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#2b3445', edgecolor='#3e4a61', lw=0.7))

            if has_wrecks and 'wrecks' in G[-1]:
                for wi in range(len(G[0]['wrecks'])):
                    wpts = [g['wrecks'][wi] for g in G if g['wrecks'][wi]]
                    if wpts:
                        ax.plot([p[0] for p in wpts], [p[1] for p in wpts], color='#f2cc60', ls='--', lw=1.3, alpha=0.8)
                        ax.scatter([wpts[-1][0]], [wpts[-1][1]], s=55, marker='D', color='#f2cc60', edgecolor='#0b0e14', zorder=6)

            if has_prizes:
                max_p = max((len(g.get('prizes', [])) for g in G), default=0)
                for pi in range(max_p):
                    ppts = [g['prizes'][pi] for g in G if pi < len(g.get('prizes', [])) and g['prizes'][pi]]
                    if ppts:
                        kind = ppts[-1][2] if len(ppts[-1]) > 2 else 'scrap'
                        pcol = '#f778ba' if kind == 'cousin' else '#f2cc60'
                        ax.plot([p[0] for p in ppts], [p[1] for p in ppts], color=pcol, ls='--', lw=1.6, alpha=0.85)
                        ax.scatter([ppts[-1][0]], [ppts[-1][1]], s=65, marker='D', color=pcol, edgecolor='#0b0e14', zorder=6)

            for teth in G[-1].get('tethers', []):
                x1, y1, x2, y2, kind = teth
                ax.plot([x1, x2], [y1, y2], color='#ff7b72' if kind == 'hero' else '#7ee787', lw=2.2, alpha=0.95, zorder=5)

            n_ships = len(G[0]['s'])
            for i in range(n_ships):
                P = [g['s'][i] for g in G if g['s'][i]]
                if not P: continue
                is_hero = (i == 0)
                is_rival = (d['ranks'][i] == 'rival')
                base_col = '#58d5ff' if is_hero else ('#ff5d6c' if is_rival else '#ffb454')
                for j in range(1, len(P)):
                    firing = P[j][3] == 1
                    ls = '-' if (is_hero or firing) else ':'
                    lw = 2.2 if is_hero else (1.8 if firing else 1.2)
                    al = 0.2 + 0.8 * (j / len(P))
                    ax.plot([P[j-1][0], P[j][0]], [P[j-1][1], P[j][1]], color=base_col, alpha=al, lw=lw, ls=ls)
                q = P[-1]
                ax.arrow(q[0], q[1], -3.2 * math.sin(q[2]), 3.2 * math.cos(q[2]),
                         color=base_col, width=0.35, head_width=2.1, zorder=7)

            ax.set_xlim(cx - R, cx + R); ax.set_ylim(cy - R, cy + R)
            if c_idx == 0:
                ax.set_ylabel(label, color=FG, fontsize=8.3, fontweight='bold')
            ax.set_title(f"{t0:.0f}-{t1:.0f}s", color=MUTED, fontsize=8.5)

    fig.suptitle('Discovered Tactics in Real Petri Physics (Blue=Hero, Red=Rival, Gold=Minions; Pink Diamond=Dead Cousin; Dotted=Sprint, Solid=Firing; Red/Green=Harpoon/Tow)',
                 color=FG, fontsize=10.4, fontweight='bold', y=0.995)
    plt.tight_layout(rect=[0, 0, 1, 0.97])
    plt.savefig(os.path.join(DIR, 'fig2_surprising_tactics.png'), dpi=125, facecolor=BG)
    plt.close(fig)
    print('Wrote fig2_surprising_tactics.png')


def make_fig3():
    cd = load_json('cultural_drift_results.json')
    fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(13.8, 5.0), facecolor=BG)

    ax1.set_facecolor(PANEL)
    xs = np.arange(1, 9)
    colors = {'circle': '#58a6ff', 'kite': '#ff7b72', 'cover': '#7ee787', 'feint': '#d2a8ff'}
    for b in ['circle', 'kite', 'cover', 'feint']:
        hr = cd['habitResults'][b]
        ys_v = [e['heroDied'] * 100 for e in hr['veil']]
        ys_s = [e['heroDied'] * 100 for e in hr['shoal']]
        naive = hr['naiveArchive']['heroDied'] * 100
        tag = f"{b}{'*' if b in ('cover','feint') else ''}"
        ax1.plot(xs, ys_v, marker='o', lw=2.3, color=colors[b], label=f'Veil vs {tag} (dead-upload)')
        ax1.plot(xs, ys_s, ls='--', lw=1.3, alpha=0.65, color=colors[b])
        ax1.axhline(naive, ls=':', lw=0.9, alpha=0.45, color=colors[b])
    ax1.set_xlabel('Encounter # (repeating one style; dotted=naive, dashed=Shoal escapee-only)', color=FG, fontsize=9)
    ax1.set_ylabel('Player Death Rate (%)', color=FG, fontsize=9)
    ax1.set_title('Habit Tax via GP-ITE Cultural Drift (Zero Rules Naming Habits)\n(* = Held-Out Player Policies Never Seen in Evolution)', color=FG, fontsize=9.8, fontweight='bold')
    ax1.set_xticks(xs); ax1.set_ylim(-2, 102)
    ax1.grid(color='#21262d', lw=0.7); ax1.tick_params(colors=MUTED, labelsize=8)
    for sp in ax1.spines.values(): sp.set_color('#30363d')
    ax1.legend(loc='best', fontsize=8, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    ax2.set_facecolor(PANEL)
    top_pairs = cd['pairs'][:5]
    labels = [f"Bait {p['baitBot']}\n-> Switch {p['realBot']}" for p in top_pairs]
    x = np.arange(len(top_pairs))
    w = 0.26
    ax2.bar(x - w, [p['poisonedDied'] * 100 for p in top_pairs], width=w, color='#7ee787', label='Poisoned Veil (baited 4x)')
    ax2.bar(x,     [p['naiveDied'] * 100 for p in top_pairs], width=w, color='#8b949e', label='Naive Archive (random cell)')
    ax2.bar(x + w, [p['adaptedDied'] * 100 for p in top_pairs], width=w, color='#ff7b72', label='Adapted Veil (knew real style)')
    for i, p in enumerate(top_pairs):
        ax2.text(i - w, p['poisonedDied'] * 100 + 1.5, f"{p['poisonedDied']*100:.0f}%", ha='center', color='#7ee787', fontsize=7.5, fontweight='bold')
        ax2.text(i + w, p['adaptedDied'] * 100 + 1.5, f"{p['adaptedDied']*100:.0f}%", ha='center', color='#ff7b72', fontsize=7.5, fontweight='bold')
    ax2.set_xticks(x); ax2.set_xticklabels(labels, color=FG, fontsize=8)
    ax2.set_ylabel('Encounter 5 Player Death Rate (%) — Lower = Better Fool', color=FG, fontsize=9)
    ax2.set_title('Fool Test: Well-Poisoning the Bayesian Culture\n(Fly Bait Style A for 4 Fights, Switch to Style B on Fight 5)', color=FG, fontsize=9.8, fontweight='bold')
    ax2.set_ylim(0, 110); ax2.grid(axis='y', color='#21262d', lw=0.7); ax2.tick_params(colors=MUTED, labelsize=8)
    for sp in ax2.spines.values(): sp.set_color('#30363d')
    ax2.legend(loc='upper left', fontsize=8, facecolor='#0b0e14', edgecolor='#30363d', labelcolor=FG)

    plt.tight_layout()
    plt.savefig(os.path.join(DIR, 'fig3_cultural_drift.png'), dpi=130, facecolor=BG)
    plt.close(fig)
    print('Wrote fig3_cultural_drift.png')

if __name__ == '__main__':
    make_fig1()
    make_fig2()
    make_fig3()
