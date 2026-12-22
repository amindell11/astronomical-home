import json, sys, collections

NAMES = {1: 'veil', 2: 'wreck', 3: 'bastion', 4: 'shoal'}
for tag in sys.argv[1:]:
    d = json.load(open(f'onesky/{tag}.json'))
    s = d['samples']
    mins_active = 0
    per_min = []
    for m in range(int(d['seconds'] // 60)):
        win = [x for x in s if m * 60 <= x['t'] < (m + 1) * 60]
        close = sum(1 for x in win if any(v is not None and v < 70 for v in x['pairMin'].values()))
        ev = sum(1 for e in d['events'] if m * 60 <= e['t'] < (m + 1) * 60 and e['bySide'] != 2 and e['idSide'] != 2)
        active = close >= 3 or ev > 0
        mins_active += active
        per_min.append(close)
    crew_ev = [e for e in d['events'] if e['bySide'] != 2 and e['idSide'] != 2]
    print(tag, 'cfg', d.get('cfg'), 'activeMinutes', mins_active, '/', int(d['seconds'] // 60),
          'closeSecsPerMin', per_min, 'crewEv', len(crew_ev),
          collections.Counter((NAMES[e['bySide']], NAMES[e['idSide']], e['e']) for e in crew_ev),
          'shots', d['shotsBy'], 'aliveEnd', d.get('aliveEnd'), 'losses', d['losses'],
          'midEnd', d['midEnd'], 'brickEnd', d.get('brickEnd'),
          'bankedShips', (d['shoalStats'] or {}).get('bankedShips'), 'bankedHulls', (d['shoalStats'] or {}).get('bankedHulls'),
          'bastionMaxHome', max((x['maxHome']['bastion'] for x in s), default=None),
          'bastionFarSecs', sum(1 for x in s if x['maxHome']['bastion'] > 40))
