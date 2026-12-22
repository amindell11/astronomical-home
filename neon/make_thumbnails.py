"""Render 200px-per-panel unlabelled Thumbnail Test (Lead's board yardstick):
Top row = Salvage Hybrid vs kite (seed 103); Bottom row = Control (no salvage) vs kite (seed 103)."""
import json, math, os
import numpy as np
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle

DIR = os.path.dirname(os.path.abspath(__file__))
BG = '#0b0e14'

def render_thumb(out_name, rows_spec):
    cols = 4
    # Exactly 200px per panel at dpi=100 => 2.0 inches per panel!
    fig, axes = plt.subplots(len(rows_spec), cols, figsize=(2.0 * cols, 2.0 * len(rows_spec)), dpi=100, squeeze=False, facecolor=BG)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.99, bottom=0.01, wspace=0.04, hspace=0.06)

    for r_idx, fname in enumerate(rows_spec):
        d = json.load(open(os.path.join(DIR, fname), 'r', encoding='utf-8'))
        F = d['frames']
        times = [2.0, 5.0, 8.0, 11.0]
        for c_idx, t_end in enumerate(times):
            ax = axes[r_idx][c_idx]
            ax.set_facecolor(BG)
            ax.set_aspect('equal')
            ax.set_xticks([]); ax.set_yticks([])
            for sp in ax.spines.values(): sp.set_color('#252d3d')

            t_start = max(0.0, t_end - 3.0)
            G = [x for x in F if t_start <= x['t'] <= t_end]
            if not G: G = F[-5:] if F else []
            if not G: continue

            # Fixed world box centered on mid-arena so extraction drift is unmistakably visible at 200px!
            cx, cy, R = 0.0, 0.0, 74.0
            # Extraction rim circle
            ax.add_patch(Circle((0, 0), 66, fill=False, edgecolor='#f2cc60', alpha=0.22, lw=1.0, ls='--'))
            for k in d.get('rocks', []):
                if abs(k['x'] - cx) < R + 6 and abs(k['y'] - cy) < R + 6:
                    ax.add_patch(Circle((k['x'], k['y']), k['r'], facecolor='#232a38', edgecolor='none'))

            # Salvage wrecks
            if 'wrecks' in G[-1]:
                for wi in range(len(G[0]['wrecks'])):
                    wpts = [g['wrecks'][wi] for g in G if g['wrecks'][wi]]
                    if wpts:
                        ax.plot([p[0] for p in wpts], [p[1] for p in wpts], color='#f2cc60', lw=1.2, ls='--', alpha=0.7)
                        ax.scatter([wpts[-1][0]], [wpts[-1][1]], s=28, marker='D', color='#f2cc60', zorder=6)

            for teth in G[-1].get('tethers', []):
                x1, y1, x2, y2, kind = teth
                ax.plot([x1, x2], [y1, y2], color='#ff7b72' if kind == 'hero' else '#7ee787', lw=1.4, zorder=5)

            n_ships = len(G[0]['s'])
            for i in range(n_ships):
                P = [g['s'][i] for g in G if g['s'][i]]
                if not P: continue
                col = '#58d5ff' if i == 0 else '#ffb454'
                ax.plot([p[0] for p in P], [p[1] for p in P], color=col, lw=1.6 if i == 0 else 1.2, alpha=0.85)
                q = P[-1]
                ax.scatter([q[0]], [q[1]], s=22 if i == 0 else 14, color=col, zorder=7)

            ax.set_xlim(cx - R, cx + R); ax.set_ylim(cy - R, cy + R)

    plt.savefig(os.path.join(DIR, out_name), dpi=100, facecolor=BG)
    plt.close(fig)
    print(f'Wrote {out_name}')

if __name__ == '__main__':
    render_thumb('thumbnail_salvage.png', ['trace_salvage_hybrid_kite.json', 'trace_control_no_salvage_kite.json'])
