import json,glob,collections,statistics as st
V=collections.OrderedDict()
for f in sorted(glob.glob('neon5/*.jsonl')):
    dur=int(f.rsplit('_',1)[1][:-6])
    for l in open(f): r=json.loads(l); V.setdefault((dur,r['arm'],r['p']),[]).append(r)
for (dur,a,p),R in sorted(V.items(),key=lambda x:(x[0][0],x[0][2],x[0][1])):
    n=len(R); pc=lambda f:f"{100*sum(f(r) for r in R)/n:3.0f}%"
    if dur==45: print(f"{dur}s {p:18}{a:8} n {n} alive {pc(lambda r:r['alive'])} never hit {pc(lambda r:r['taken']<1)} got away {pc(lambda r:r['alive'] and (r['gap'] is None or r['gap']>65))} dmg {sum(r['taken'] for r in R)/n:.0f}")
    else: print(f"{dur}s {p:18}{a:8} n {n} killed all {pc(lambda r:r['alive'] and r['left']==0 and r['banked']==0)} some went home {pc(lambda r:r['alive'] and r['left']==0 and r['banked']>0)} died {pc(lambda r:not r['alive'])} unfinished {pc(lambda r:r['alive'] and r['left']>0)} beyond 60u {100*sum(r['far'] for r in R)/n:.0f}% dmg {sum(r['taken'] for r in R)/n:.0f} t {sum(r['t'] for r in R)/n:.0f}")
