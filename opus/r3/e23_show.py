import json, sys, collections, glob
D = collections.defaultdict(list)
for a in sys.argv[1:]:
    for f in glob.glob(a):
        for l in open(f): r = json.loads(l); D[r['pilot'], r['world']].append(r)
S = lambda R, k: sum(r[k] for r in R)
for (p, w), R in sorted(D.items()): o = sorted(x for r in R for x in r['off'] if x is not None); print(f"{p:8}{w:10} n {len(R):3}  dead by 90 s {100*S(R,'dead')/len(R):4.0f}%  lived {S(R,'t')/len(R):3.0f} s  kills/min {60*S(R,'kills')/S(R,'t'):4.1f}  hit for/min {60*S(R,'taken')/S(R,'t'):4.0f}  a kill costs {S(R,'taken')/max(1,S(R,'kills')):4.0f}  nobody within 60 u {100*S(R,'far')/len(R):3.0f}%  somebody sees you {100*S(R,'seen')/len(R):3.0f}%  landed off by {o[len(o)//2] if o else 0} u")
