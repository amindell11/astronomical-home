import json,glob,random
random.seed(9); D={}
for f in glob.glob('table/break2_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['f'],r['p'],r['seed']]=r
S=sorted({k[2] for k in D}); print(len(S),'maps')
def ci(d): m=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*m[100]:+.0f},{100*m[3899]:+.0f}]"
for f in ['bastion','shoal','veil']:
    P=[p for p in ['frozen14','widenose','noseaway','throw','burn','missile'] if (f,p,S[0]) in D]
    print(f.ljust(9),'  '.join(f"{p} {100*sum(D[f,p,s]['ok'] for s in S)/len(S):.0f}% {sum(D[f,p,s]['taken'] for s in S)/len(S):.0f}d {sum(D[f,p,s]['t'] for s in S)/len(S):.0f}s" for p in P))
for f,a,b in [('bastion','frozen14','noseaway'),('shoal','frozen14','throw'),('shoal','frozen14','burn'),('shoal','frozen14','noseaway'),('shoal','widenose','throw'),('shoal','throw','burn'),('veil','frozen14','missile')]: print(f,a,'-',b,ci([D[f,a,s]['ok']-D[f,b,s]['ok'] for s in S]),'hull',ci([(D[f,b,s]['taken']-D[f,a,s]['taken'])/100 for s in S]))
