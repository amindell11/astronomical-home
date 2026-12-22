"""Render Round 8 summary figure (neon/fig10_r8_summary.png) from held-out JSON artifacts.
Usage: python -B neon/r8/render_fig10.py"""
import json
import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import numpy as np

A2 = json.load(open('neon/r8/blockR8A2_fetchcost.json'))
B  = json.load(open('neon/r8/blockR8B_typical.json'))
C  = json.load(open('neon/r8/blockR8C_wear.json'))

fig, axes = plt.subplots(1, 3, figsize=(17.2, 5.4), facecolor='#ffffff')
for ax in axes:
    ax.spines['top'].set_visible(False)
    ax.spines['right'].set_visible(False)
    ax.grid(axis='y', alpha=0.25, linestyle='--')

# Panel 1: Q1 Combat Cost of fetchFix (18 u reel-in + ripGrace)
ax = axes[0]
labels1 = ['boss b10\nguns', 'boss b10\nrip', 'boss typ\nguns', 'boss typ\nrip', '1v4 k49\nunfin']
v_base = [
    A2['arms']['base']['b10_guns']['wonPct'],
    A2['arms']['base']['b10_rip']['wonPct'],
    A2['arms']['base']['typ_guns']['wonPct'],
    A2['arms']['base']['typ_rip']['wonPct'],
    A2['arms']['base']['k4']['unfPct'],
]
v_ff = [
    A2['arms']['fetchFix']['b10_guns']['wonPct'],
    A2['arms']['fetchFix']['b10_rip']['wonPct'],
    A2['arms']['fetchFix']['typ_guns']['wonPct'],
    A2['arms']['fetchFix']['typ_rip']['wonPct'],
    A2['arms']['fetchFix']['k4']['unfPct'],
]
x1 = np.arange(len(labels1))
w1 = 0.34
b1 = ax.bar(x1 - w1 / 2, v_base, w1, label='base (R6/R7)', color='#64748b')
b2 = ax.bar(x1 + w1 / 2, v_ff,   w1, label='fetchFix (18 u reel)', color='#2a9d8f')
for bars in (b1, b2):
    for bar in bars:
        h = bar.get_height()
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', fontsize=8.2, fontweight='bold')
ax.set_xticks(x1)
ax.set_xticklabels(labels1, fontsize=8.5)
ax.set_ylim(0, 112)
ax.set_ylabel('Win % / unfinished %')
ax.set_title('Q1: fetchFix combat cost (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper right')

# Panel 2: Q2 Helping typical middling players join in (R6 default + R7 boss mode)
ax = axes[1]
keys2 = ['guns', 'rip_base', 'scrap_snag', 'easy_spin', 'easy_rip', 'easy_guns']
labs2 = ['guns', 'rip\nbase', 'scrap\nsnag', 'easy\nspin', 'easy\nrip', 'easy\nguns']
v_r6 = [B['arms']['R6_' + k]['a90Pct'] for k in keys2]
v_r7 = [B['arms']['R7_' + k]['a90Pct'] for k in keys2]
x2 = np.arange(len(keys2))
w2 = 0.38
p1 = ax.bar(x2 - w2 / 2, v_r6, w2, label='R6 default (ordinary)', color='#3b82f6')
p2 = ax.bar(x2 + w2 / 2, v_r7, w2, label='R7 option (homeSafe)', color='#f59e0b')
for bars, pref, dx in ((p1, 'R6_', -0.04), (p2, 'R7_', 0.04)):
    for bar, k in zip(bars, keys2):
        h = bar.get_height()
        rec = B['arms'][pref + k]
        sub = f"\n{rec['missPct']:.0f}%m" if rec['hooks'] > 0 else ""
        ax.text(bar.get_x() + bar.get_width() / 2 + dx, h + 1.0, f"{h:.0f}%{sub}", ha='center', va='bottom', fontsize=6.8, fontweight='bold')
ax.set_xticks(x2)
ax.set_xticklabels(labs2, fontsize=8.5)
ax.set_ylim(0, max(54, max(max(v_r6), max(v_r7)) + 18))
ax.set_ylabel('90 s endless survival (%, typical hands)')
ax.set_title('Q2: Scrap snag vs easy-everywhere (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper right')

# Panel 3: Q3 Player wears dead Shoal on Vanguard's nose (best10 & typical)
ax = axes[2]
keys3 = ['bare_guns', 'bare_rip', 'wear_shield', 'wear_full', 'wear_and_rip', 'wear_full_blind']
labs3 = ['bare\nguns', 'bare\nrip', 'wear\nshld', 'wear\nfull', 'wear\n+rip', 'wear\nblind']
v_b10 = [C['best10'][k]['a90Pct'] for k in keys3]
v_typ = [C['typical'][k]['a90Pct'] for k in keys3]
x3 = np.arange(len(keys3))
w3 = 0.36
c1 = ax.bar(x3 - w3 / 2, v_b10, w3, label='best10', color='#0d9488')
c2 = ax.bar(x3 + w3 / 2, v_typ, w3, label='typical', color='#8b5cf6')
for bars, grp in ((c1, 'best10'), (c2, 'typical')):
    for bar, k in zip(bars, keys3):
        h = bar.get_height()
        rec = C[grp][k]
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.2, f"{h:.0f}%\n({rec['k']:.1f}k)", ha='center', va='bottom', fontsize=7.0, fontweight='bold')
ax.set_xticks(x3)
ax.set_xticklabels(labs3, fontsize=8.3)
ax.set_ylim(0, max(96, max(max(v_b10), max(v_typ)) + 18))
ax.set_ylabel('90 s endless survival (%)')
ax.set_title('Q3: Wearing dead Shoal on nose (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper right')

fig.tight_layout()
fig.savefig('neon/fig10_r8_summary.png', dpi=140, facecolor='#ffffff')
plt.close(fig)
print('Saved neon/fig10_r8_summary.png')
