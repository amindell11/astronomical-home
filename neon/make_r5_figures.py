"""Render Round 5 unlabelled 200-px gameplay strips and summary figure."""
import json, math, os
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import matplotlib.patches as patches
import numpy as np

DIR = os.path.dirname(os.path.abspath(__file__))

BG = '#0b0e14'
GRID = '#19202e'
PILE_COL = '#ffb454'
SHOAL_COL = '#c9a3ff'
HERO_COL = '#58d5ff'
WRECK_COL = '#8b9bb0'
SORTED_COL = '#8c7a5b'
ROPE_COL = '#ffd27f'
SHOT_FOE = '#ff9d6b'
SHOT_HERO = '#9fe3ff'

def draw_ship(ax, x, y, yaw, color, scale=2.2, edge='#0b0e14', lw=0.8, is_hero=False):
    if is_hero:
        pts = np.array([[0, 1.7], [1.3, -1.0], [0.4, -0.6], [-0.4, -0.6], [-1.3, -1.0]]) * scale
    else:
        pts = np.array([[0, 1.9], [0.7, -0.2], [1.5, -1.3], [0, -0.6], [-1.5, -1.3], [-0.7, -0.2]]) * scale
    c, s = math.cos(yaw), math.sin(yaw)
    R = np.array([[c, -s], [s, c]])
    # Note: Petri yaw=0 points +y (nose = (-sin, cos)), so local x=right, local y=forward
    wx = x + pts[:, 0] * c - pts[:, 1] * s
    wy = y + pts[:, 0] * s + pts[:, 1] * c
    poly = patches.Polygon(np.column_stack([wx, wy]), closed=True, facecolor=color, edgecolor=edge, linewidth=lw, zorder=5)
    ax.add_patch(poly)

def draw_frame(ax, fr, cx, cy, half, show_hero=True, show_shots=True):
    ax.set_facecolor(BG)
    ax.set_xlim(cx - half, cx + half)
    ax.set_ylim(cy - half, cy + half)
    ax.set_aspect('equal')
    ax.set_xticks([]); ax.set_yticks([])
    for sp in ax.spines.values():
        sp.set_edgecolor('#263042'); sp.set_linewidth(0.8)
    gscale = max(1.0, half / 44.0)

    # Pile ring
    P = fr.get('pile')
    if P:
        circ = patches.Circle((P['x'], P['y']), P.get('r', 10.5), facecolor=(1, 0.71, 0.33, 0.08),
                              edgecolor=PILE_COL, linestyle='--', linewidth=1.1, zorder=1)
        ax.add_patch(circ)

    # Tethers
    for r in fr.get('tethers', []):
        col = HERO_COL if r.get('side', 1) == 0 else ROPE_COL
        ax.plot([r['ax'], r['bx']], [r['ay'], r['by']], color=col, linewidth=1.2, alpha=0.92, zorder=3)

    # Loose hulls
    for h in fr.get('hulls', []):
        is_tr = h.get('isTrophy', False)
        col = HERO_COL if is_tr else ('#8e78b8' if h.get('armed') else (SORTED_COL if h.get('sorted') else WRECK_COL))
        edge = '#ffffff' if is_tr else (PILE_COL if h.get('sorted') else '#1d2432')
        draw_ship(ax, h['x'], h['y'], 0.4, col, scale=(1.9 if is_tr else 1.5) * gscale, edge=edge, lw=1.0 if is_tr else 0.7, is_hero=is_tr)

    # Shoal ships (+ welded attachments)
    WELD_SLOTS = [(0, 2.05), (-1.95, 0.75), (1.95, 0.75)]
    for s in fr.get('ships', []):
        draw_ship(ax, s['x'], s['y'], s['yaw'], SHOAL_COL, scale=1.8 * gscale, edge='#ffffff' if s.get('nw', 0) > 0 else '#141824', lw=0.8)
        nw = s.get('nw', 0)
        has_tr = s.get('hasTrophy', False)
        fx, fy = -math.sin(s['yaw']), math.cos(s['yaw'])
        rx, ry = math.cos(s['yaw']), math.sin(s['yaw'])
        for i in range(min(nw, 3)):
            lx, ly = WELD_SLOTS[i]
            wx = s['x'] + rx * lx * gscale + fx * ly * gscale
            wy = s['y'] + ry * lx * gscale + fy * ly * gscale
            tr_here = has_tr and (i == nw - 1)
            ax.plot([s['x'], wx], [s['y'], wy], color=PILE_COL, lw=1.2, zorder=4)
            draw_ship(ax, wx, wy, s['yaw'], HERO_COL if tr_here else '#7c6a9c', scale=(1.6 if tr_here else 1.35) * gscale, edge=PILE_COL, lw=0.9, is_hero=tr_here)

    # Hero
    if show_hero and 'hero' in fr and fr['hero'].get('alive', True):
        he = fr['hero']
        draw_ship(ax, he['x'], he['y'], he['yaw'], HERO_COL, scale=2.0 * gscale, edge='#ffffff', lw=0.9, is_hero=True)
    elif 'heroDie' in fr:
        hd = fr['heroDie']
        ax.scatter([hd['x']], [hd['y']], s=26, marker='x', color='#ff6b6b', linewidths=1.1, alpha=0.65, zorder=2)

    # Shots
    if show_shots:
        for q in fr.get('shots', []):
            ax.scatter([q['x']], [q['y']], s=5, color=SHOT_FOE if q.get('side', 1) == 1 else SHOT_HERO, zorder=6)

def make_wholelife():
    p_pre = os.path.join(DIR, 'trace_r5_prenotice.json')
    p_post = os.path.join(DIR, 'trace_r5_postdeath.json')
    if not (os.path.exists(p_pre) and os.path.exists(p_post)):
        print('Skipping wholelife thumbnail (missing traces)')
        return
    pre = json.load(open(p_pre))
    post = json.load(open(p_post))
    f_pre = pre['frames']
    f_post = post['frames']

    # 4 unlabelled 200x200 px panels:
    # (1) Pre-notice sorting mid-tow, (2) Pre-notice pile sorted, (3) Post-death roping/bolting cyan ship, (4) Post-death hauling cyan ship to pile
    i1 = min(len(f_pre) - 1, max(1, int(len(f_pre) * 0.08)))
    i2 = len(f_pre) - 1
    j1 = next((i for i, f in enumerate(f_post) if any(s.get('hasTrophy') for s in f['ships'])), len(f_post) // 2)
    j0 = max(0, j1 - 6)
    j_end = next((i for i in range(j1, len(f_post)) if not any(s.get('hasTrophy') for s in f_post[i]['ships'])), len(f_post))
    j_haul = max(j1, min(len(f_post) - 1, j_end - 2))

    fig, axes = plt.subplots(1, 4, figsize=(8.0, 2.0), dpi=100, facecolor=BG)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.98, bottom=0.02, wspace=0.04)

    P1 = pre['pile']
    draw_frame(axes[0], f_pre[i1], P1['x'], P1['y'], 36, show_hero=False)
    draw_frame(axes[1], f_pre[i2], P1['x'], P1['y'], 36, show_hero=False)

    P2 = post['pile']
    hd = f_post[0]['heroDie']
    mx, my = 0.5 * (P2['x'] + hd['x']), 0.5 * (P2['y'] + hd['y'])
    span = max(36, 0.65 * math.hypot(P2['x'] - hd['x'], P2['y'] - hd['y']) + 16)
    draw_frame(axes[2], f_post[j0], mx, my, span, show_hero=False)
    draw_frame(axes[3], f_post[j_haul], mx, my, span, show_hero=False)

    out = os.path.join(DIR, 'thumbnail_r5_wholelife.png')
    fig.savefig(out, dpi=100, facecolor=BG)
    plt.close(fig)
    print('Saved', out)

def make_pair_strip(trace_file, k1, k2, out_name, times=(4, 14, 28, 42)):
    path = os.path.join(DIR, trace_file)
    if not os.path.exists(path):
        print('Skipping', out_name)
        return
    data = json.load(open(path))
    fig, axes = plt.subplots(2, 4, figsize=(8.0, 4.0), dpi=100, facecolor=BG)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.99, bottom=0.01, wspace=0.03, hspace=0.04)

    # Shared camera across both paired rows so the spatial contrast is 1:1 comparable
    xs, ys = [], []
    t_max = max(times) + 1.0
    for key in [k1, k2]:
        tr = data.get(key)
        if not tr or not tr.get('frames'): continue
        P = tr['pile']
        xs.append(P['x']); ys.append(P['y'])
        for f in tr['frames']:
            if f['t'] <= t_max:
                xs.append(f['hero']['x']); ys.append(f['hero']['y'])
                for s in f['ships']:
                    xs.append(s['x']); ys.append(s['y'])
    cx, cy = 0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys))
    half = min(85, max(40, 0.54 * max(max(xs) - min(xs), max(ys) - min(ys)) + 10))

    for row, key in enumerate([k1, k2]):
        tr = data.get(key)
        if not tr or not tr.get('frames'): continue
        frs = tr['frames']
        for col, tgt_t in enumerate(times):
            fr = min(frs, key=lambda f: abs(f['t'] - tgt_t))
            draw_frame(axes[row, col], fr, cx, cy, half, show_hero=True)
            tx = [f['hero']['x'] for f in frs if f['t'] <= fr['t']]
            ty = [f['hero']['y'] for f in frs if f['t'] <= fr['t']]
            if len(tx) > 1:
                axes[row, col].plot(tx, ty, color=HERO_COL, lw=0.9, alpha=0.40, zorder=2)

    out = os.path.join(DIR, out_name)
    fig.savefig(out, dpi=100, facecolor=BG)
    plt.close(fig)
    print('Saved', out)

def make_summary_chart():
    p1 = os.path.join(DIR, 'r5_block1_endless.json')
    p2 = os.path.join(DIR, 'r5_block2_nonwipe.json')
    p3 = os.path.join(DIR, 'r5_block3_wholelife.json')
    if not (os.path.exists(p1) and os.path.exists(p2) and os.path.exists(p3)):
        print('Skipping summary chart (missing JSONs)')
        return
    b1 = json.load(open(p1))['results']
    b2 = json.load(open(p2))['results']
    b3 = json.load(open(p3))

    plt.rcParams.update({'font.size': 8.5, 'axes.edgecolor': '#334155', 'axes.labelcolor': '#e2e8f0',
                         'xtick.color': '#cbd5e1', 'ytick.color': '#cbd5e1', 'text.color': '#f1f5f9'})
    fig, axes = plt.subplots(2, 2, figsize=(12.2, 8.2), dpi=130, facecolor='#0f141d')
    plt.subplots_adjust(left=0.07, right=0.97, top=0.92, bottom=0.09, wspace=0.24, hspace=0.34)
    fig.suptitle('Shoal: one want (hulls), a whole life (held-out seeds 47001 to 49048)', fontsize=12.2, fontweight='bold', color='#f8fafc')

    # Panel A: Endless 180s organic 3-hull boss emergence (greed vs no-dock vs R4 vs today)
    ax = axes[0, 0]
    ax.set_facecolor('#141b26')
    pls = ['kite49', 'kite38', 'circle', 'human_pace']
    x = np.arange(len(pls)); w = 0.21
    for idx, (arm, lbl, col) in enumerate([
        ('shoal', 'Shoal (greed)', '#ffb454'),
        ('shoal_nodock', 'No haul-out', '#c9a3ff'),
        ('r4_weld', 'Round 4 weld', '#58d5ff'),
        ('today', 'Today Shoal', '#64748b'),
    ]):
        vals = [(b1[arm].get(p, {}).get('boss3_180Pct') or 0) for p in pls]
        bars = ax.bar(x + (idx - 1.5) * w, vals, w, label=lbl, color=col, alpha=0.92)
        if arm == 'shoal':
            for bar, v in zip(bars, vals):
                if v > 0:
                    ax.text(bar.get_x() + bar.get_width() / 2, v + 1.5, f'{v:.0f}%', ha='center', va='bottom', fontsize=7, fontweight='bold', color='#ffb454')
    # Reference dashes for Round 4 fixed-weight haul-out (31001..31032: 3.1% kite49, 9.4% kite38, 0% circle/human)
    for xi, rv in [(0, 3.1), (1, 9.4)]:
        ax.plot([xi - 0.38, xi + 0.38], [rv, rv], color='#ff7b72', ls='--', lw=1.2, label='R4 fixed wHome' if xi == 0 else None)
    ax.set_xticks(x); ax.set_xticklabels(['kite49', 'kite38', 'circle', 'human'], fontsize=8)
    ax.set_ylabel('3-hull boss by 180 s (%)'); ax.set_ylim(0, 88)
    ax.set_title('A. Endless fights (47001 to 47024): greed preserves bosses', fontsize=9.2, fontweight='bold')
    ax.grid(axis='y', color='#243044', lw=0.6); ax.legend(frameon=False, fontsize=7.2, loc='upper right', ncol=2)

    # Panel B: Non-Wipe Verbs & Break Tests (48001..48032)
    ax = axes[0, 1]
    ax.set_facecolor('#141b26')
    pols = ['quiet_pass', 'leave_on_warn', 'quiet_intrude', 'trade_help', 'shove_help', 'steal_wreck', 'betray_trade']
    lbls = ['Quiet\npass', 'Leave on\nwarn', 'Intrude\n(break)', 'Trade\ntow', 'Shove\n(WASD)', 'Steal\n(break)', 'Betray\n(break)']
    x = np.arange(len(pols)); w = 0.26
    for idx, (arm, lbl, col) in enumerate([
        ('shoal', 'Shoal (unified)', '#7ee787'),
        ('r4_weld', 'Round 4 weld', '#58d5ff'),
        ('today', 'Today Shoal', '#ff7b72'),
    ]):
        vals = [b2[arm][p]['meanDmg'] for p in pols]
        ax.bar(x + (idx - 1) * w, vals, w, label=lbl, color=col, alpha=0.92)
    ax.set_xticks(x); ax.set_xticklabels(lbls, fontsize=7.2)
    ax.set_ylabel('Mean weapon damage taken'); ax.set_ylim(0, 195)
    ax.set_title('B. Non-wipe passage and trade vs break tests (48001 to 48032)', fontsize=9.2, fontweight='bold')
    ax.grid(axis='y', color='#243044', lw=0.6); ax.legend(frameon=False, fontsize=7.5, loc='upper center', ncol=3)

    # Panel C: Dropping a Wreck & Running vs Firing First (48001..48032)
    ax = axes[1, 0]
    ax.set_facecolor('#141b26')
    pols_c = ['drop_loot_and_run', 'steal_wreck', 'feed_and_run', 'just_run']
    lbls_c = ['Drop wreck\nand run', 'Keep wreck\n(break)', 'Shoot then\nfeed (break)', 'Shoot and\njust run']
    x = np.arange(len(pols_c)); w = 0.26
    for idx, (arm, lbl, col) in enumerate([
        ('shoal', 'Shoal (unified)', '#ffb454'),
        ('r4_weld', 'Round 4 weld', '#58d5ff'),
        ('today', 'Today Shoal', '#ff7b72'),
    ]):
        vals = [b2[arm][p]['esc65Pct'] for p in pols_c]
        ax.bar(x + (idx - 1) * w, vals, w, label=lbl, color=col, alpha=0.92)
    ax.set_xticks(x); ax.set_xticklabels(lbls_c, fontsize=7.6)
    ax.set_ylabel('Clean escape >65 u (%)'); ax.set_ylim(0, 115)
    ax.set_title('C. Letting them have the wreck vs firing first (48001 to 48032)', fontsize=9.2, fontweight='bold')
    ax.grid(axis='y', color='#243044', lw=0.6); ax.legend(frameon=False, fontsize=7.5, loc='upper center', ncol=3)

    # Panel D: Whole-Life Loop (49001..49048)
    ax = axes[1, 1]
    ax.set_facecolor('#141b26')
    pd = b3['postDeath']
    c49_r5 = b3['combat']['shoal']['kite49']
    c49_tr = b3['combat']['shoal_trophy']['kite49']
    cats = ['Pre-notice\nsorted %', 'Post-death\nroped 10s', 'Post-death\nbolted 10s', 'Post-death\nbanked 15s', '1v4 kite49\nbank exit', 'Trophy kite49\nhero died']
    vals = [
        100 * b3['preNotice']['shoal']['meanSortedOf3'] / 3.0,
        pd['roped10Pct'],
        pd['bolted10Pct'],
        pd['banked15Pct'],
        c49_r5['bankExitPct'],
        c49_tr['diedPct'],
    ]
    cols = ['#7ee787', '#58d5ff', '#c9a3ff', '#ffb454', '#f59e0b', '#ff7b72']
    bars = ax.bar(np.arange(len(cats)), vals, 0.58, color=cols, alpha=0.92)
    for bar, v in zip(bars, vals):
        ax.text(bar.get_x() + bar.get_width() / 2, v + 2.2, f'{v:.0f}%', ha='center', va='bottom', fontsize=8, fontweight='bold', color='#f8fafc')
    ax.set_xticks(np.arange(len(cats))); ax.set_xticklabels(cats, fontsize=7.2)
    ax.set_ylabel('Rate (%)'); ax.set_ylim(0, 115)
    ax.set_title('D. Whole-life milestones (49001 to 49048)', fontsize=9.2, fontweight='bold')
    ax.grid(axis='y', color='#243044', lw=0.6)

    out = os.path.join(DIR, 'fig7_r5_summary.png')
    fig.savefig(out, dpi=130, facecolor='#0f141d')
    plt.close(fig)
    print('Saved', out)

def make_nose_warn():
    path = os.path.join(DIR, 'trace_r5_nose_warn.json')
    if not os.path.exists(path):
        return
    tr = json.load(open(path))
    frs = tr.get('frames', [])
    if len(frs) < 4:
        return
    P = tr['pile']
    # 4 frames: (1) early sorting far off, (2) 30 u approach, (3) 0.5 s before first shot, (4) same frame with player hidden!
    f0 = frs[min(len(frs) - 1, 6)]
    f30 = min(frs, key=lambda f: abs(f['dPile'] - 30.0))
    fpre = frs[max(0, len(frs) - 3)]
    xs = [P['x'], f0['hero']['x'], fpre['hero']['x']]
    ys = [P['y'], f0['hero']['y'], fpre['hero']['y']]
    cx, cy = 0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys))
    half = max(36, 0.55 * max(max(xs) - min(xs), max(ys) - min(ys)) + 12)

    fig, axes = plt.subplots(1, 4, figsize=(8.0, 2.0), dpi=100, facecolor=BG)
    plt.subplots_adjust(left=0.01, right=0.99, top=0.98, bottom=0.02, wspace=0.04)
    draw_frame(axes[0], f0, cx, cy, half, show_hero=True, show_shots=False)
    draw_frame(axes[1], f30, cx, cy, half, show_hero=True, show_shots=False)
    draw_frame(axes[2], fpre, cx, cy, half, show_hero=True, show_shots=False)
    # 4th panel: player hidden right before first shot (the blind nose-pointing test!)
    draw_frame(axes[3], fpre, P['x'], P['y'], 32, show_hero=False, show_shots=False)
    out = os.path.join(DIR, 'thumbnail_r5_nose_warn.png')
    fig.savefig(out, dpi=100, facecolor=BG)
    plt.close(fig)
    print('Saved', out)

if __name__ == '__main__':
    make_wholelife()
    make_pair_strip('trace_r5_feed_vs_run.json', 'drop_loot_and_run', 'steal_wreck', 'thumbnail_r5_feed_and_run.png', (4, 10, 18, 28))
    make_pair_strip('trace_r5_trade_vs_steal.json', 'trade_help', 'steal_wreck', 'thumbnail_r5_trade_vs_steal.png', (3, 10, 18, 30))
    make_pair_strip('trace_r5_lure_vs_empty.json', 'lure_with_wreck', 'lure_empty', 'thumbnail_r5_lure_vs_empty.png', (4, 14, 28, 42))
    make_nose_warn()
    make_summary_chart()
