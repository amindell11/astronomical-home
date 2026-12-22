"""Render Round 6 visuals (always run with python -B so no __pycache__):
  1) neon/r6_point_sheet.png    : 24-panel blind nose-stare judging sheet (player omitted)
  2) neon/r6_twocrew_tracks.png : 12-panel unlabelled track-only two-crew sheet (no crew colors/labels)
  3) neon/r6_leave_strip.png    : 200-px unlabelled 4-frame sequence showing Shoal visibly leaving vs kite49
  4) neon/fig8_r6_summary.png   : concise 4-panel summary chart of Round 6 held-out blocks
"""
import json, math, os, sys
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Polygon

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R6 = os.path.join(BASE, 'r6')
BG = '#0b0e14'


def ship_poly(x, y, yaw, s=1.9):
    fx, fy = -math.sin(yaw), math.cos(yaw)
    rx, ry = fy, -fx
    return [
        (x + fx * s * 1.5, y + fy * s * 1.5),
        (x - fx * s + rx * s * 0.9, y - fy * s + ry * s * 0.9),
        (x - fx * s * 0.5, y - fy * s * 0.5),
        (x - fx * s - rx * s * 0.9, y - fy * s - ry * s * 0.9),
    ]


def render_point_sheet():
    src = os.path.join(R6, 'r6_point_panels.json')
    if not os.path.exists(src):
        return
    P = json.load(open(src))
    fig, ax = plt.subplots(4, 6, figsize=(16, 10.8), facecolor=BG)
    for i, (a, p) in enumerate(zip(ax.flat, P)):
        C = p['C']
        a.set_facecolor(BG)
        a.set_xlim(C['x'] - 30, C['x'] + 30)
        a.set_ylim(C['y'] - 30, C['y'] + 30)
        a.set_aspect('equal')
        a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values():
            sp.set_color('#2a3140')
        for x, y, r in p['rocks']:
            a.add_patch(Circle((x, y), r, color='#2b3242'))
        # Subtle pile ring and loose wrecks (neutral grey)
        a.add_patch(Circle((C['x'], C['y']), 10.5, fill=False, edgecolor='#554632', lw=1.0, ls='--'))
        for wx, wy in p.get('wrecks', []):
            a.add_patch(Circle((wx, wy), 1.0, color='#6c7788', zorder=3))
        if p['tr']:
            n = min(len(f) for f in p['tr'])
            for k in range(n):
                a.plot([f[k][0] for f in p['tr']], [f[k][1] for f in p['tr']], color='#ffb347', lw=1.1, alpha=0.5)
                x, y, yaw, _ = p['tr'][-1][k]
                a.add_patch(Polygon(ship_poly(x, y, yaw, 2.8), facecolor='#ffb347', edgecolor='#0b0e14', lw=0.7, zorder=5))
        for rx1, ry1, rx2, ry2 in p.get('ropes', []):
            a.plot([rx1, rx2], [ry1, ry2], color='#ffd27f', lw=1.4, ls='-', alpha=0.85, zorder=4)
        a.text(0.04, 0.95, str(i + 1), transform=a.transAxes, color='#e6e9ef', fontsize=13, va='top', weight='bold')
    fig.subplots_adjust(left=0.004, right=0.996, top=0.996, bottom=0.004, wspace=0.02, hspace=0.02)
    out = os.path.join(BASE, 'r6_point_sheet.png')
    fig.savefig(out, dpi=80, facecolor=BG)
    plt.close(fig)
    print('rendered', out)


def render_twocrew_tracks():
    src = os.path.join(R6, 'twocrew_panels.json')
    if not os.path.exists(src):
        return
    P = json.load(open(src))
    fig, ax = plt.subplots(3, 4, figsize=(12, 6.8), facecolor=BG)
    for a, p in zip(ax.flat, P):
        flip = -1.0 if p['flip'] else 1.0
        a.set_facecolor(BG)
        a.set_xlim(-38, 38); a.set_ylim(-28, 28)
        a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values():
            sp.set_color('#2a3140')
        rk = p['sunRock']
        a.add_patch(Circle((flip * rk['x'], rk['y']), rk['r'], color='#364154'))
        frames = p['frames']
        # Prize hull trail (white)
        px = [flip * f['prize'][0] for f in frames]
        py = [f['prize'][1] for f in frames]
        a.plot(px, py, color='#ffffff', lw=1.8, alpha=0.9, zorder=4)
        a.add_patch(Circle((px[-1], py[-1]), 1.5, color='#ffffff', zorder=6))
        # BOTH crews rendered in identical neutral silver-amber so only motion/tethers distinguish them!
        for crew_key in ('bastion', 'shoal'):
            if not frames or not frames[0][crew_key]:
                continue
            n = min(len(f[crew_key]) for f in frames)
            for k in range(n):
                xs = [flip * f[crew_key][k][0] for f in frames]
                ys = [f[crew_key][k][1] for f in frames]
                a.plot(xs, ys, color='#b9c4d4', lw=0.95, alpha=0.55)
                x, y, yaw = frames[-1][crew_key][k]
                if flip < 0:
                    yaw = -yaw
                a.add_patch(Polygon(ship_poly(flip * x, y, yaw, 1.7), color='#c8d3e3', lw=0, zorder=5))
        # Final active tethers (if any) as subtle thin line
        for _, tx, ty in frames[-1].get('tethers', []):
            a.plot([flip * tx, px[-1]], [ty, py[-1]], color='#ffd27f', lw=1.0, ls=':', zorder=5)
        a.text(0.04, 0.94, str(p['panel']), transform=a.transAxes, color='#e6e9ef', fontsize=12, va='top', weight='bold')
    fig.subplots_adjust(left=0.005, right=0.995, top=0.995, bottom=0.005, wspace=0.02, hspace=0.02)
    out = os.path.join(BASE, 'r6_twocrew_tracks.png')
    fig.savefig(out, dpi=85, facecolor=BG)
    plt.close(fig)
    print('rendered', out)


def render_leave_strip():
    src = os.path.join(R6, 'r6_leave_trace.json')
    if not os.path.exists(src):
        return
    D = json.load(open(src))
    frames = D['frames']
    if len(frames) < 4:
        return
    P = D['pile']
    idxs = [int(len(frames) * f) for f in (0.14, 0.44, 0.76, 0.99)]
    idxs = [min(len(frames) - 1, max(0, i)) for i in idxs]
    # Unlabelled 200-px height strip (4 square 200x200 panels = 800x200!)
    fig, axes = plt.subplots(1, 4, figsize=(8.0, 2.0), dpi=100, facecolor=BG)
    for a, idx in zip(axes, idxs):
        fr = frames[idx]
        a.set_facecolor(BG)
        a.set_xlim(P['x'] - 70, P['x'] + 70)
        a.set_ylim(P['y'] - 70, P['y'] + 70)
        a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values():
            sp.set_color('#2a3140')
        a.add_patch(Circle((P['x'], P['y']), P['r'], facecolor='#3d2d18', edgecolor='#ffb454', lw=1.2, ls='--'))
        # Trails for last 40 samples (4 s)
        win = frames[max(0, idx - 40):idx + 1]
        a.plot([f['hero'][0] for f in win], [f['hero'][1] for f in win], color='#7fd4ff', lw=1.4, alpha=0.7)
        hx, hy, hyaw = fr['hero']
        a.add_patch(Polygon(ship_poly(hx, hy, hyaw, 3.0), color='#7fd4ff', lw=0, zorder=6))
        # Foe trails by id
        by_id = {}
        for f in win:
            for fid, fx, fy, fyaw, nw in f['foes']:
                by_id.setdefault(fid, []).append((fx, fy, fyaw, nw))
        for fid, pts in by_id.items():
            a.plot([q[0] for q in pts], [q[1] for q in pts], color='#c9a3ff', lw=1.2, alpha=0.7)
        for rx1, ry1, rx2, ry2 in fr.get('ropes', []):
            a.plot([rx1, rx2], [ry1, ry2], color='#ffd27f', lw=1.2, alpha=0.85, zorder=4)
        for fid, fx, fy, fyaw, nw in fr['foes']:
            a.add_patch(Polygon(ship_poly(fx, fy, fyaw, 2.8 + 0.6 * nw), color='#ffb454' if nw > 0 else '#c9a3ff', lw=0, zorder=5))
        for cx, cy, armed, srt in fr['hulls']:
            a.add_patch(Circle((cx, cy), 1.8, color='#a088d0' if armed else '#7d705c', zorder=3))
        for t0, dx, dy, nw in fr['deps']:
            age = fr['t'] - t0
            if 0 <= age <= 4.0:
                al = max(0.2, 1 - age / 4.0)
                a.add_patch(Circle((dx, dy), 3.0 + age * 4.5, fill=False, edgecolor='#ffd27f', lw=1.8, alpha=al, zorder=7))
    fig.subplots_adjust(left=0.005, right=0.995, top=0.99, bottom=0.01, wspace=0.03)
    out = os.path.join(BASE, 'r6_leave_strip.png')
    fig.savefig(out, dpi=100, facecolor=BG)
    plt.close(fig)
    print('rendered', out)


def render_summary_chart():
    # Compact 4-panel held-out summary: (A) Nose readability & 5s turnback pass mark,
    # (B) Stalemate fix on kite49 + no-harpoon answers, (C) Trawl throw direction & how many turn,
    # (D) One-hull two-crew outcome on Astra's sector.mjs.
    def jload(n):
        p = os.path.join(R6, n)
        return json.load(open(p)) if os.path.exists(p) else None

    b_r6 = jload('blockB_shoal_r6,sheet.json') or jload('blockB_shoal_r6.json') or jload('blockB_all.json')
    b_ctrl = jload('blockB_shoal_r5,wonder_r13,today.json') or b_r6
    b_r5 = jload('blockB_shoal_r5.json') or b_ctrl
    b_w  = jload('blockB_wonder_r13.json') or b_ctrl
    b_td = jload('blockB_today.json') or b_ctrl
    c1_r6 = (jload('blockC_c1_shoal_r6.json') or jload('blockC_all.json') or {}).get('c1_1v4', {}).get('shoal_r6')
    c1_r5 = (jload('blockC_c1_shoal_r5_nohelp,c1_today.json') or jload('blockC_c1_shoal_r5_nohelp.json') or jload('blockC_all.json') or {}).get('c1_1v4', {}).get('shoal_r5_nohelp')
    dq1 = (jload('blockD_q1.json') or jload('blockD_all.json') or {}).get('q1')
    em = jload('blockE_sector.json')
    if not (b_r6 and c1_r6 and dq1 and em):
        return

    fig, axes = plt.subplots(2, 2, figsize=(11.5, 7.2), facecolor='#0f141c')
    for a in axes.flat:
        a.set_facecolor('#141b26')
        a.tick_params(colors='#c9d3e0', labelsize=9)
        for sp in a.spines.values():
            sp.set_color('#2a3444')

    # Panel A: 5s clock-leaver hit% vs 30u nose error
    a = axes[0, 0]
    labels = ['Shoal R6\n(stare+pile)', 'Shoal R5\n(noHelp)', 'Wonder R14\n(ordinary)', 'Today\nShoal']
    srcs = [b_r6.get('shoal_r6'), b_r5.get('shoal_r5'), b_w.get('wonder_r13'), b_td.get('today')]
    hits = [s['clock']['hitPct'] if s else 0 for s in srcs]
    noses = [s['slow']['medNose30Deg'] if s and s['slow'].get('medNose30Deg') is not None else 0 for s in srcs]
    x = list(range(4))
    b1 = a.bar([i - 0.18 for i in x], hits, width=0.35, color='#ff7b72', label='5s turnback hit %')
    b2 = a.bar([i + 0.18 for i in x], noses, width=0.35, color='#7fd4ff', label='30u nose error (deg)')
    for bar in list(b1) + list(b2):
        h = bar.get_height()
        a.text(bar.get_x() + bar.get_width() / 2, h + 1.8, f'{h:.0f}', ha='center', va='bottom', color='#e6edf3', fontsize=7.5)
    a.axhline(10.4, color='#7ee787', ls='--', lw=1.1, label='Pass mark (5/48)')
    a.set_xticks(x); a.set_xticklabels(labels, fontsize=8.5); a.set_ylim(0, 118)
    a.set_title('A. Readable stare without false hits (n=48)', color='#e6edf3', fontsize=10.5, weight='bold')
    a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=7.8)

    # Panel B: 1v4 kite49 stalemate broken + no-harpoon survival
    a = axes[0, 1]
    k_r6, k_r5 = c1_r6['kite49'], (c1_r5['kite49'] if c1_r5 else None)
    cats = ['Unfinished\n(kite49)', 'Left w/ haul\n(kite49)', 'Cleared\n(mid/flank)', 'Alive\n(shove)']
    v6 = [k_r6['unfPct'], k_r6['bankPct'], c1_r6['flank_behind']['clrPct'], c1_r6['shove_help']['alivePct']]
    v5 = [k_r5['unfPct'], k_r5['bankPct'], c1_r5['flank_behind']['clrPct'], c1_r5['shove_help']['alivePct']] if k_r5 else [0]*4
    b1 = a.bar([i - 0.18 for i in x], v5, width=0.35, color='#64748b', label='Round 5 (noHelp)')
    b2 = a.bar([i + 0.18 for i in x], v6, width=0.35, color='#ffb454', label='Round 6 (lean)')
    for bar in list(b1) + list(b2):
        h = bar.get_height()
        a.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', color='#e6edf3', fontsize=7.5)
    a.set_xticks(x); a.set_xticklabels(cats, fontsize=8.5); a.set_ylim(0, 114)
    a.set_title('B. Stalemate cut & no-harpoon answers (n=48)', color='#e6edf3', fontsize=10.5, weight='bold')
    a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=7.8)

    # Panel C: Lead's 3-Stop job under real-game bump rules (soft vs rock wrecks, n=48)
    g_soft = (jload('blockG_g1_soft.json') or {}).get('results', {}).get('shoal_r6')
    g_rock = (jload('blockG_g1_rock.json') or {}).get('results', {}).get('shoal_r6')
    f_r6 = (jload('blockF_shoal_r6.json') or jload('blockF_all.json') or {}).get('rows', {}).get('shoal_r6')
    a = axes[1, 0]
    if g_soft and g_rock:
        jcats = ['Throw\nhull', 'Throw\nrock', 'Burn\nfast', 'Nose\naway']
        pkeys = ['throw', 'throw_rock', 'burn', 'noseaway']
        vsf = [g_soft['3stop'][k]['okPct'] for k in pkeys]
        vrk = [g_rock['3stop'][k]['okPct'] for k in pkeys]
        x4 = list(range(4))
        b1 = a.bar([i - 0.18 for i in x4], vsf, width=0.35, color='#7ee787', label='Game bump: soft wrecks (%)')
        b2 = a.bar([i + 0.18 for i in x4], vrk, width=0.35, color='#ffb454', label='Game bump: rock wrecks (%)')
        for bar in list(b1) + list(b2):
            h = bar.get_height()
            a.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', color='#e6edf3', fontsize=7.5)
        a.set_xticks(x4); a.set_xticklabels(jcats, fontsize=8.5); a.set_ylim(0, max(82, max(vsf + vrk) + 20))
        a.set_title('C. 3-stop under game bumps: soft vs rock (n=48)', color='#e6edf3', fontsize=10.5, weight='bold')
        a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=7.8)
    elif f_r6:
        jcats = ['Throw\nhull', 'Throw\nrock', 'Burn\nfast', 'Nose\naway']
        v3 = [f_r6['3stop']['throw']['okPct'], f_r6['3stop']['throw_rock']['okPct'], f_r6['3stop']['burn']['okPct'], f_r6['3stop']['noseaway']['okPct']]
        vs = [f_r6['sit']['throw']['okPct'], f_r6['sit']['throw_rock']['okPct'], f_r6['sit']['burn']['okPct'], 0]
        x4 = list(range(4))
        b1 = a.bar([i - 0.18 for i in x4], v3, width=0.35, color='#7ee787', label='3-stop job (%)')
        b2 = a.bar([i + 0.18 for i in x4[:3]], vs[:3], width=0.35, color='#7fd4ff', label='Sit 8 s at 6 u (%)')
        for bar in list(b1) + list(b2):
            h = bar.get_height()
            a.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', color='#e6edf3', fontsize=7.5)
        a.set_xticks(x4); a.set_xticklabels(jcats, fontsize=8.5); a.set_ylim(0, 62)
        a.set_title('C. Throw a hull vs throw a rock (n=48)', color='#e6edf3', fontsize=10.5, weight='bold')
        a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=7.8)
    else:
        qkeys = ['throw_back', 'throw_past', 'throw_side', 'timeout_drop', 'hold_steal']
        qlabs = ['Throw\nback', 'Throw\npast', 'Throw\nside', '6.5s\ntimeout', 'Hold\nsteal']
        escs = [dq1[k]['escPct'] for k in qkeys]
        turns = [dq1[k]['meanTurned'] * 25 for k in qkeys]
        x5 = list(range(5))
        a.bar([i - 0.18 for i in x5], escs, width=0.35, color='#7ee787', label='Escaped >65 u (%)')
        a.bar([i + 0.18 for i in x5], turns, width=0.35, color='#c9a3ff', label='Pack turned (% of 4)')
        a.set_xticks(x5); a.set_xticklabels(qlabs, fontsize=8.5); a.set_ylim(0, 108)
        a.set_title('C. Real Trawl throw vs drop vs hold (n=32)', color='#e6edf3', fontsize=10.5, weight='bold')
        a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=8)

    # Panel D: Two-crew one-hull empty scene (Astra sector.mjs, n=48)
    a = axes[1, 1]
    x5 = list(range(5))
    ekeys = ['ctrl_bastion_only', 'ctrl_shoal_noWant', 'both_quiet', 'both_live', 'ctrl_shoal_only']
    elabs = ['Bastion\nonly', 'Shoal\nnoWant', 'Both\nquiet', 'Both\nlive', 'Shoal\nonly']
    shd = [em['empty'][k]['shadePct'] for k in ekeys]
    pil = [em['empty'][k]['pilePct'] for k in ekeys]
    lst = [em['empty'][k]['lostPct'] for k in ekeys]
    a.bar(x5, shd, color='#7fd4ff', label='Saved in shade')
    a.bar(x5, pil, bottom=shd, color='#ffb454', label='Held alive in pile')
    a.bar(x5, lst, bottom=[s + p for s, p in zip(shd, pil)], color='#ff7b72', label='Burned in sun')
    a.set_xticks(x5); a.set_xticklabels(elabs, fontsize=8.5); a.set_ylim(0, 134)
    a.set_title('D. One hull, two crews, nobody there (n=48)', color='#e6edf3', fontsize=10.5, weight='bold')
    a.legend(facecolor='#0f141c', edgecolor='#2a3444', labelcolor='#c9d3e0', fontsize=7.8, ncol=3, loc='upper center')

    fig.tight_layout(pad=1.6)
    out = os.path.join(BASE, 'fig8_r6_summary.png')
    fig.savefig(out, dpi=120, facecolor='#0f141c')
    plt.close(fig)
    print('rendered', out)


def render_boss_tug():
    src = os.path.join(R6, 'r6_boss_tug_trace.json')
    if not os.path.exists(src):
        return
    D = json.load(open(src))
    frames = D.get('frames', [])
    if len(frames) < 4:
        return
    # Pick 4 distinct tug-of-war moments:
    # 1) player hooks 3-plate boss, 2) torn plate flies off & boss turns,
    # 3) active tug (both ropes live, or boss roping a torn hull back), 4) boss re-welds a plate back on!
    def nwelds(f): return len(f['boss'][3]) if f.get('boss') else 0
    i_hook = next((i for i, f in enumerate(frames) if any(r[4] == 1 for r in f.get('ropes', []))), int(len(frames) * 0.12))
    i_rip0 = next((i for i, f in enumerate(frames) if i > i_hook and any(h[3] == 1 for h in f.get('hulls', []))), int(len(frames) * 0.30))
    i_rip = min(len(frames) - 1, i_rip0 + 6)
    i_tug = next((i for i, f in enumerate(frames) if i > i_rip + 15 and any(r[4] == 1 for r in f.get('ropes', [])) and any(r[4] == 0 for r in f.get('ropes', []))),
                 next((i for i, f in enumerate(frames) if i > i_rip + 20 and any(r[4] == 0 for r in f.get('ropes', []))), int(len(frames) * 0.65)))
    i_reweld = next((i for i in range(i_rip + 10, len(frames)) if nwelds(frames[i]) > nwelds(frames[i - 1])),
                    min(len(frames) - 1, max(i_tug + 15, int(len(frames) * 0.90))))
    idxs = sorted({min(len(frames) - 1, max(0, i)) for i in (i_hook, i_rip, i_tug, i_reweld)})
    while len(idxs) < 4:
        idxs.append(min(len(frames) - 1, idxs[-1] + 20))
    fig, axes = plt.subplots(1, 4, figsize=(8.0, 2.0), dpi=100, facecolor=BG)
    for a, idx in zip(axes, idxs):
        fr = frames[idx]
        hx, hy, hyaw = fr['hero']
        cx, cy = (fr['boss'][0] * 0.5 + hx * 0.5, fr['boss'][1] * 0.5 + hy * 0.5) if fr['boss'] else (hx, hy)
        a.set_facecolor(BG)
        a.set_xlim(cx - 26, cx + 26); a.set_ylim(cy - 26, cy + 26)
        a.set_aspect('equal'); a.set_xticks([]); a.set_yticks([])
        for sp in a.spines.values():
            sp.set_color('#2a3140')
        win = frames[max(0, idx - 25):idx + 1]
        a.plot([f['hero'][0] for f in win], [f['hero'][1] for f in win], color='#7fd4ff', lw=1.3, alpha=0.7)
        a.add_patch(Polygon(ship_poly(hx, hy, hyaw, 2.0), color='#7fd4ff', lw=0, zorder=6))
        bpts = [f['boss'] for f in win if f['boss']]
        if bpts:
            a.plot([b[0] for b in bpts], [b[1] for b in bpts], color='#c9a3ff', lw=1.3, alpha=0.7)
        for rx1, ry1, rx2, ry2, is_trawl in fr.get('ropes', []):
            a.plot([rx1, rx2], [ry1, ry2], color='#7fd4ff' if is_trawl else '#ffd27f', lw=2.0, zorder=5)
        if fr['boss']:
            bx, by, byaw, wlds = fr['boss']
            for wx, wy in wlds:
                a.plot([bx, wx], [by, wy], color='#ffb454', lw=1.6, zorder=4)
                a.add_patch(Polygon(ship_poly(wx, wy, byaw, 1.5), facecolor='#7c6a9c', edgecolor='#ffb454', lw=0.9, zorder=5))
            a.add_patch(Polygon(ship_poly(bx, by, byaw, 2.1), facecolor='#c9a3ff', edgecolor='#ffffff', lw=0.9, zorder=6))
        for lx, ly, armed, ripped in fr.get('hulls', []):
            a.add_patch(Circle((lx, ly), 1.5, facecolor='#ffb454' if ripped else '#8e78b8', edgecolor='#ffffff' if ripped else '#2a3140', lw=0.9, zorder=4))
    fig.subplots_adjust(left=0.005, right=0.995, top=0.99, bottom=0.01, wspace=0.03)
    out = os.path.join(BASE, 'r6_boss_tug.png')
    fig.savefig(out, dpi=100, facecolor=BG)
    plt.close(fig)
    print('rendered', out, 'idxs=', idxs, 't=', [frames[i]['t'] for i in idxs])


if __name__ == '__main__':
    render_point_sheet()
    render_twocrew_tracks()
    render_leave_strip()
    render_boss_tug()
    render_summary_chart()
