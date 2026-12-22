import json,sys,collections
rows=[json.loads(l) for f in sys.argv[1:] for l in open(f)]
d=collections.OrderedDict()
for r in rows: d.setdefault((r['hands'],r['hp'],r['arm']),[]).append(r)
for k,xs in d.items():
    n=len(xs);s=lambda q:sum(x[q] or 0 for x in xs);g=max(s('guardT'),1e-9)
    print(f"{k[0]:8}{k[1]} {k[2]:12} n{n} out {s('late'):3.0f} (26s {s('out'):.0f}) bites {s('bites')/n:.1f} t {s('t')/n:.0f} dead {s('dead'):3.0f} byB {sum(x['killer']=='b' for x in xs):3} byV {sum(x['killer']=='e' for x in xs):3} | front {s('frontDamage')/n:5.0f} back {s('backDamage')/n:4.0f} behind {s('behind')/n:5.1f}s | noseOnYou {100*s('noseOnYou')/g:3.0f}% noseBack {100*s('noseBack')/g:3.0f}% onVeil {100*s('onVeil')/g:3.0f}% | eShots {s('eShots')/n:4.0f} bShots {s('bShots')/n:4.0f}")
