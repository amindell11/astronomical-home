"""One line per map: when anything between crews happened over 600 s.
Bar height per 10 s bin = cross-crew hits; background shading = crew pairs inside 70 u;
dots = tow starts/deliveries of midfield hulks; x = kills."""
import json
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt

BG = '#0b0e14'
fig, ax = plt.subplots(16, 1, figsize=(14, 16), facecolor=BG, sharex=True)
rows = []
for arm in ['base', 'hab']:
    for seed in range(690201, 690209):
        rows.append((arm, seed))
for a, (arm, seed) in zip(ax, rows):
    tag = f's17_{arm}{seed}'
    d = json.load(open(f'onesky/{tag}.json'))
    a.set_facecolor(BG); a.set_xlim(0, 600); a.set_ylim(-1.2, 12); a.set_yticks([])
    a.tick_params(colors='#8a97a8', labelsize=8)
    for sp in a.spines.values(): sp.set_color('#2a3140')
    # proximity shading per sample-second
    for s in d['samples']:
        if any(v is not None and v < 70 for v in s['pairMin'].values()):
            a.axvspan(s['t'], s['t'] + 1, color='#2a4a6b', alpha=.55)
    crew_ev = [e for e in d['events'] if e['bySide'] != 2 and e['idSide'] != 2]
    bins = [0] * 60
    for e in crew_ev:
        if e['e'] == 'hit':
            bins[min(59, int(e['t'] // 10))] += 1
    a.bar([i * 10 for i in range(60)], bins, width=9, color='#ffb347', align='edge')
    mid = set(d.get('midIds') or [])
    for x in d.get('exchanges', []):
        if x['kind'] == 'towStart' and x.get('hull') in mid:
            a.plot(x['t'], 10.6, '.', color='#4fd8ff', ms=5)
        if x['kind'] == 'delivered' and x.get('hull') in mid:
            a.plot(x['t'], 11.4, 'D', color='#4fd8ff', ms=4)
    for e in crew_ev:
        if e['e'] == 'kill':
            a.plot(e['t'], 10.6, 'x', color='#ff5a47', ms=7, mew=1.6)
    alive = sum(d['aliveEnd'].values())
    a.text(4, 8.2, f"{arm} {seed}  alive {alive}/12  shots {sum(d['shotsBy'].values())}", color='#e6e9ef', fontsize=8, weight='bold')
ax[-1].set_xlabel('seconds (bars = cross-crew hits per 10 s, blue = a crew pair inside 70 u, . = midfield tow starts, D = delivered, x = kills)', color='#e6e9ef', fontsize=9)
fig.subplots_adjust(left=.04, right=.99, top=.99, bottom=.05, hspace=.25)
fig.savefig('onesky17_timelines.png', dpi=95, facecolor=BG)
print('rendered onesky17_timelines.png')
