import json, sys, collections

NAMES = {1: 'veil', 2: 'wreck', 3: 'bastion', 4: 'shoal'}
for tag in sys.argv[1:]:
    d = json.load(open(f'onesky/{tag}.json'))
    F = json.load(open(f'onesky/{tag}_frames.json'))
    print('==', tag, 'spread', d['spread'])
    crew_ev = [e for e in d['events'] if e['bySide'] != 2 and e['idSide'] != 2]
    print(' crew-crew events', len(crew_ev), collections.Counter((NAMES[e['bySide']], NAMES[e['idSide']], e['e']) for e in crew_ev))
    for e in crew_ev[:20]:
        print('  ', e['t'], e['e'], NAMES[e['bySide']], '->', NAMES[e['idSide']], 'dmg', None if e['dmg'] is None else round(e['dmg'], 1))
    # deaths from frames
    alive_prev = {}
    for fr in F:
        for s in fr['ships']:
            if alive_prev.get(s[0], 1) == 1 and s[5] == 0:
                print('  death t', fr['t'], 'ship', s[0], NAMES.get(s[1]), 'at', round(s[2]), round(s[3]))
            alive_prev[s[0]] = s[5]
    # closest approaches per sample with times
    for k in ['bs', 'bv', 'sv']:
        best = min(d['samples'], key=lambda x: x['pairMin'][k] if x['pairMin'][k] is not None else 1e9)
        print('  closest', k, best['pairMin'][k], 'at t', best['t'])
    # stray peaks
    for n in ['bastion', 'shoal', 'veil']:
        peak = max(d['samples'], key=lambda x: x['maxHome'][n])
        print('  farthest from home', n, peak['maxHome'][n], 'at t', peak['t'])
    # mid hulk travel: sample positions every 30 samples
    print('  mid hulks', [x['mid'] for x in d['samples'][::30]])
    # cross-crew tows (a crew towing a foreign crew ship or foreign-towed wreck = tether where b side in crew and != a)
    ct = [(x['t'], x['crossTow']) for x in d['samples'] if any(t[1] in (1, 3, 4) and t[0] != t[1] for t in x['crossTow'])]
    print('  cross-crew tow samples', ct[:8])
