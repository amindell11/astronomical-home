"""Render Round 7 summary figure (neon/fig9_r7_summary.png) from held-out JSON artifacts.
Usage: python -B neon/r7/render_fig9.py"""
import json
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import numpy as np

A1 = json.load(open('neon/r7/blockR7A_onehull.json'))
A2 = json.load(open('neon/r7/blockR7A2_plain26.json'))
B  = json.load(open('neon/r7/blockR7B_keepwearing.json'))
R  = json.load(open('neon/r7/blockR7B_ripcheck.json'))
D  = json.load(open('neon/r7/blockR7D_meatshield.json'))

fig, axes = plt.subplots(1, 3, figsize=(17.0, 5.4), facecolor='#ffffff')
for ax in axes:
    ax.spines['top'].set_visible(False)
    ax.spines['right'].set_visible(False)
    ax.grid(axis='y', alpha=0.25, linestyle='--')

# Panel 1: Question 1 - 1-hull ripping vs guns & spin (unconfounded plain26 + flank26)
ax = axes[0]
groups = ['best10\nplain26', 'typical\nplain26', 'best10\nflank26', 'typical\nflank26']
vals_g = [A2['summaries']['best10']['guns']['alive90Pct'], A2['summaries']['typical']['guns']['alive90Pct'],
          A1['summaries']['best10']['guns']['alive90Pct'], A1['summaries']['typical']['guns']['alive90Pct']]
vals_s = [A2['summaries']['best10']['spin']['alive90Pct'], A2['summaries']['typical']['spin']['alive90Pct'],
          A1['summaries']['best10']['spin']['alive90Pct'], A1['summaries']['typical']['spin']['alive90Pct']]
vals_r = [A2['summaries']['best10']['rip']['alive90Pct'],  A2['summaries']['typical']['rip']['alive90Pct'],
          A1['summaries']['best10']['rip']['alive90Pct'],  A1['summaries']['typical']['rip']['alive90Pct']]
x = np.arange(len(groups))
w = 0.25
b1 = ax.bar(x - w, vals_g, w, label='guns (ignore)', color='#6c7a89')
b2 = ax.bar(x,     vals_s, w, label='spin (no rip)', color='#f0a848')
b3 = ax.bar(x + w, vals_r, w, label='rip plate off', color='#2a9d8f')
for bars in (b1, b2, b3):
    for bar in bars:
        h = bar.get_height()
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.6, f'{h:.0f}%', ha='center', va='bottom', fontsize=8.5, fontweight='bold')
ax.set_xticks(x)
ax.set_xticklabels(groups, fontsize=9)
ax.set_ylim(0, 104)
ax.set_ylabel('90 s endless survival (%)')
ax.set_title('Q1: Ripping in ordinary squads (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper right')

# Panel 2: Question 2 - Trade-off frontier (1v4 stalemate vs 3-hull bosses vs gun-only survival)
ax = axes[1]
arm_order = ['baseline', 'home_and_greed', 'hag_58', 'no_bank']
arm_labels = ['baseline\n(R6)', 'home+greed\n(48 u)', 'home+greed\n(58 u)', 'no_bank\n(off)']
x2 = np.arange(len(arm_order))
w2 = 0.25
v_unf = [B['arms'][k]['k4']['unfPct'] for k in arm_order]
v_k49 = [B['arms'][k]['end_kite49']['w3_180Pct'] for k in arm_order]
v_g90 = [B['arms'][k]['end_plain_best10']['a90Pct'] for k in arm_order]
p1 = ax.bar(x2 - w2, v_unf, w2, label='1v4 kite49 stalemate', color='#e11d48')
p2 = ax.bar(x2,      v_k49, w2, label='end_kite49 3-hull @180s', color='#f59e0b')
p3 = ax.bar(x2 + w2, v_g90, w2, label='plain26 gun-only alive90', color='#64748b')
for bars in (p1, p2, p3):
    for bar in bars:
        h = bar.get_height()
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', fontsize=8.2, fontweight='bold')
# Overlay rip-fight 3-hull @180s for baseline & home_and_greed
rx = [0, 1]
ry = [R['baseline']['w3_180Pct'], R['home_and_greed']['w3_180Pct']]
ax.scatter(rx, ry, marker='D', s=58, color='#0d9488', edgecolor='#ffffff', linewidth=0.9, zorder=6, label='plain26+rip 3-hull @180s')
for xi, yi in zip(rx, ry):
    ax.text(xi, yi + 3.2, f'{yi:.0f}%', ha='center', va='bottom', fontsize=8.5, fontweight='bold', color='#0f766e')
ax.axhline(10, color='#e11d48', ls=':', lw=1.2, alpha=0.65)
ax.set_xticks(x2)
ax.set_xticklabels(arm_labels, fontsize=8.8)
ax.set_ylim(0, 96)
ax.set_ylabel('Share of fights (%)')
ax.set_title('Q2: Keep wearing vs 49 u stalemate (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.0, loc='upper right')

# Panel 3: Bonus R7-D - Player meat-shield probe (zero brain edits)
ax = axes[2]
modes = ['bare', 'behind', 'meatshield']
mlabs = ['Bare\n(no hull)', 'Towed\nbehind', 'Held in\nfront']
alives = [D['results'][m]['alivePct'] for m in modes]
dmgs   = [D['results'][m]['gunDmg'] for m in modes]
blks   = [D['results'][m]['corpseBlocks'] for m in modes]
x3 = np.arange(3)
ax.bar(x3 - 0.18, alives, 0.34, label='20 s alive (%)', color='#3b82f6')
ax.bar(x3 + 0.18, dmgs,   0.34, label='gun dmg taken',  color='#ef4444', alpha=0.85)
for i in range(3):
    ax.text(x3[i] - 0.18, alives[i] + 2.2, f'{alives[i]:.1f}%', ha='center', va='bottom', fontsize=8.5, fontweight='bold', color='#1d4ed8')
    ax.text(x3[i] + 0.18, dmgs[i] + 2.2,   f'{dmgs[i]:.0f}',     ha='center', va='bottom', fontsize=8.5, fontweight='bold', color='#b91c1c')
ax.text(2, max(alives[2], dmgs[2]) + 15, f'blocks: {blks[2]:.1f}/257 shots (<1%)', ha='center', fontsize=8.5, color='#444444')
ax.set_xticks(x3)
ax.set_xticklabels(mlabs, fontsize=9)
ax.set_ylim(0, 140)
ax.set_ylabel('Percent alive / gun damage')
ax.set_title('Bonus: Dead hull on Trawl rope (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper left')

fig.tight_layout()
fig.savefig('neon/fig9_r7_summary.png', dpi=140, facecolor='#ffffff')
plt.close(fig)
print('Saved neon/fig9_r7_summary.png')
