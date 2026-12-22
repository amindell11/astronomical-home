import json,glob,random,sys
from collections import Counter
random.seed(2); lo,hi=map(int,sys.argv[1:3]); D={}
for f in glob.glob('carry/*.jsonl'):
    for l in open(f):
        r=json.loads(l)
        if lo<=r['seed']<=hi: D[r['arm'],r['seed']]=r
S=sorted({k[1] for k in D}); print(len(S),'maps')
for a in ('carry','empty','sit'):
    v=[D[a,s] for s in S]; print(a.ljust(6),'crews fight',sum(r['first'] is not None for r in v),dict(Counter(r['first']['who'] for r in v if r['first'])),'you alive',sum(r['alive'] for r in v),'damage',round(sum(r['taken'] for r in v)/len(v)),'reached',sum(r['at'] is not None for r in v),'left near middle',sum(bool(r['left']) and abs(r['left']['x']+36)<25 and abs(r['left']['y']-14)<25 for r in v),'ships lost B/S/V',[sum(r['lost'][i] for r in v) for i in range(3)])
def ci(a,b):
    d=[(D[a,s]['first'] is not None)-(D[b,s]['first'] is not None) for s in S]; q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
print('carry-empty',ci('carry','empty'),'carry-sit',ci('carry','sit'))
