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
D  = json.load(open('neon/r7/blockR7D_meatshield.json'))

fig, axes = plt.subplots(1, 3, figsize=(16.5, 5.2), facecolor='#ffffff')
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
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', fontsize=8.5, fontweight='bold')
ax.set_xticks(x)
ax.set_xticklabels(groups, fontsize=9)
ax.set_ylim(0, 102)
ax.set_ylabel('90 s endless survival (%)')
ax.set_title('Q1: Ripping in ordinary squads (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper right')

# Panel 2: Question 2 - Boss emergence vs 1v4 kite49 stalemate trade-off across frozen frontier
ax = axes[1]
arm_order = list(B['arms'].keys())
arm_labels = {
    'baseline': 'baseline',
    'home_and_greed': 'home+greed\n(48 u)',
    'hag_58': 'home+greed\n(58 u)',
    'no_bank': 'no_bank',
}
x2 = np.arange(len(arm_order))
w2 = 0.25
v_unf = [B['arms'][k]['k4']['unfPct'] for k in arm_order]
v_b10 = [B['arms'][k]['end_plain_best10']['w3_180Pct'] for k in arm_order]
v_k49 = [B['arms'][k]['end_kite49']['w3_180Pct'] for k in arm_order]
p1 = ax.bar(x2 - w2, v_unf, w2, label='1v4 kite49 stalemate', color='#e11d48')
p2 = ax.bar(x2,      v_b10, w2, label='3-hull @180s (best10)', color='#2a9d8f')
p3 = ax.bar(x2 + w2, v_k49, w2, label='3-hull @180s (kite49)', color='#f59e0b')
for bars in (p1, p2, p3):
    for bar in bars:
        h = bar.get_height()
        ax.text(bar.get_x() + bar.get_width() / 2, h + 1.5, f'{h:.0f}%', ha='center', va='bottom', fontsize=8.2, fontweight='bold')
ax.axhline(10, color='#e11d48', ls=':', lw=1.2, alpha=0.6)
ax.set_xticks(x2)
ax.set_xticklabels([arm_labels.get(k, k) for k in arm_order], fontsize=8.8)
ax.set_ylim(0, max(78, max(max(v_unf), max(v_b10), max(v_k49)) + 16))
ax.set_ylabel('Share of fights (%)')
ax.set_title('Q2: Bosses vs 49 u stalemate trade-off (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.2, loc='upper left')

# Panel 3: Bonus R7-D - Player meat-shield probe (zero brain edits)
ax = axes[2]
modes = ['bare', 'behind', 'meatshield']
mlabs = ['Bare\n(no hull)', 'Towed\nbehind', 'Held in\nfront']
alives = [D['results'][m]['alivePct'] for m in modes]
dmgs   = [D['results'][m]['gunDmg'] for m in modes]
blks   = [D['results'][m]['corpseBlocks'] for m in modes]
x3 = np.arange(3)
b_al = ax.bar(x3 - 0.18, alives, 0.34, label='20 s alive (%)', color='#3b82f6')
b_dm = ax.bar(x3 + 0.18, dmgs,   0.34, label='gun dmg taken',  color='#ef4444', alpha=0.85)
for i in range(3):
    ax.text(x3[i] - 0.18, alives[i] + 2, f'{alives[i]:.1f}%', ha='center', va='bottom', fontsize=8.5, fontweight='bold', color='#1d4ed8')
    ax.text(x3[i] + 0.18, dmgs[i] + 2,   f'{dmgs[i]:.0f}',     ha='center', va='bottom', fontsize=8.5, fontweight='bold', color='#b91c1c')
ax.text(2, max(alives[2], dmgs[2]) + 15, f'blocks: {blks[2]:.1f}/257 shots (<1%)', ha='center', fontsize=8.5, color='#444444')
ax.set_xticks(x3)
ax.set_xticklabels(mlabs, fontsize=9)
ax.set_ylim(0, 138)
ax.set_ylabel('Percent alive / gun damage')
ax.set_title('Bonus: Dead hull on Trawl rope (n=48)', fontsize=11, fontweight='bold')
ax.legend(frameon=False, fontsize=8.5, loc='upper left')

fig.tight_layout()
fig.savefig('neon/fig9_r7_summary.png', dpi=140, facecolor='#ffffff')
plt.close(fig)
print('Saved neon/fig9_r7_summary.png')
