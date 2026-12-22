import json, sys, collections

for fn in sys.argv[1:]:
    d = json.load(open(fn))
    print('==', fn, 'seed', d['seed'], 'spread', d['spread'], 'secs', d['seconds'])
    ev = d['events']
    print(' cross events', len(ev), collections.Counter((e['bySide'], e['idSide'], e['e']) for e in ev))
    for e in ev[:12]:
        print('  ', e)
    s = d['samples']
    for n in ['bastion', 'shoal', 'veil']:
        print(' ', n, 'alive start/end', s[0]['alive'][n], s[-1]['alive'][n],
              'maxHome max', max(x['maxHome'][n] for x in s),
              'straySecs', sum(1 for x in s if x['stray'][n] > 0))
    print(' veilThings sample counts', [len(x['veilThings'] or []) for x in s[::12]])
    print(' veilDoubtYou', [x['veilDoubtYou'] for x in s[::12]])
    print(' shotsBy', d['shotsBy'], 'losses', d['losses'], 'ownPileDist', d['ownEnd'])
    print(' shoalStats', {k: d['shoalStats'].get(k) for k in list(d['shoalStats'])[:14]} if d['shoalStats'] else None)
