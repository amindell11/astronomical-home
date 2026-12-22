import json, sys, collections

NAMES = {1: 'veil', 2: 'wreck', 3: 'bastion', 4: 'shoal', 0: 'you'}
for tag in sys.argv[1:]:
    d = json.load(open(f'onesky/{tag}.json'))
    mid = set(d.get('midIds') or [])
    if d.get('brickId') is not None:
        mid.add(d['brickId'])
    crew_ev = [e for e in d['events'] if e['bySide'] != 2 and e['idSide'] != 2]
    ex = d.get('exchanges', [])
    tows = [x for x in ex if x['kind'] in ('towStart', 'towEnd', 'delivered') and (x.get('hull') in mid or (x.get('key') or '').split('>')[-1].isdigit() and int((x.get('key') or '>-1').split('>')[-1]) in mid)]
    acq = [x for x in ex if x['kind'] == 'acquire']
    active = 0
    per = []
    for m in range(int(d['seconds'] // 60)):
        lo, hi = m * 60, (m + 1) * 60
        n = (sum(1 for e in crew_ev if lo <= e['t'] < hi) + sum(1 for x in acq if lo <= x['t'] < hi) +
             sum(1 for x in tows if lo <= x['t'] < hi))
        close = sum(1 for x in d['samples'] if lo <= x['t'] < hi and any(v is not None and v < 70 for v in x['pairMin'].values()))
        on = n > 0 or close >= 5
        active += on
        per.append((n, close))
    # chases broken off: acquisitions lasting >=3 s whose target was not killed (approx via next acquire/end times)
    print(tag, 'cfg', d.get('cfg'), 'activeMin', active, '/', int(d['seconds'] // 60),
          'aliveEnd', d.get('aliveEnd'), 'shots', d['shotsBy'], 'crewEv', len(crew_ev),
          collections.Counter((NAMES[e['bySide']], NAMES[e['idSide']], e['e']) for e in crew_ev))
    print('  per-min (exchanges, closeSecs)', per)
    print('  tows(mid/brick)', [(x['t'], x['kind'], x.get('hull', x.get('key'))) for x in tows][:14],
          'acquires', len(acq), 'midEnd', d['midEnd'], 'brickEnd', d.get('brickEnd'))
