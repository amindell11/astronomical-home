import json, glob, sys, collections, statistics as st
files = sys.argv[1:]
D = collections.defaultdict(list)
for fn in files:
    for l in open(fn):
        r = json.loads(l)
        if 'err' in r: print('ERR', r); continue
        D[r['f'], r['p']].append(r)
pilots = sorted({p for _, p in D})
print('faction'.ljust(9), ''.join(p.rjust(11) for p in pilots))
for f in ['bastion', 'shoal', 'veil']:
    row = []
    for p in pilots:
        v = D[f, p]
        row.append((f"{100*sum(r['ok'] for r in v)/len(v):.0f}%/{len(v)}" if v else '-').rjust(11))
    print(f.ljust(9), ''.join(row))
print('median time / mean taken:')
for f in ['bastion', 'shoal', 'veil']:
    row = []
    for p in pilots:
        v = D[f, p]
        row.append((f"{st.median(r['t'] for r in v):.0f}s/{sum(r['taken'] for r in v)/len(v):.0f}d" if v else '-').rjust(11))
    print(f.ljust(9), ''.join(row))
