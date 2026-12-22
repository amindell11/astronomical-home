import json,sys,collections
rows=[json.loads(l) for f in sys.argv[1:] for l in open(f)]
d=collections.OrderedDict()
for r in rows: d.setdefault((r['hands'],r['arm'],r['leave']),[]).append(r)
for k,x in d.items():
    s=lambda q:sum(r[q] or 0 for r in x)
    print(f"{k[0]:8}{k[1]:6}{k[2]:5} n{len(x)} pylon {s('pylon'):.0f} alive+10 {s('a10'):.0f} alive+20 {s('a20'):.0f} crossed line {sum(r['crossed'] is not None for r in x)} killer {dict(collections.Counter(r['killer'] for r in x if r['killer']))} taken {s('damage')/len(x):.0f}")
