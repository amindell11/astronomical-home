import json,glob,random,sys
random.seed(2); D={}
for f in glob.glob(f'spoils/{sys.argv[1]}_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['arm'],r['seed']]=r
S=sorted({k[1] for k in D if ('waitq',k[1]) in D}); print(len(S),'maps')
for a in ('fast','quiet','wait','war','waitq','warq'):
    v=[D[a,s] for s in S]; print(a.ljust(6),'done and out',sum(r['ok'] for r in v),'dead',sum(r['dead'] for r in v),'got the ring',sum(r['ring']>=3 for r in v),'damage',round(sum(r['taken'] for r in v)/len(v)),'s',round(sum(r['t'] for r in v)/len(v)),'crews fought',sum(bool(r['fought']) for r in v),'Veil left',round(sum(r['veil'] for r in v)/len(v),1))
def ci(a,b,k='ok'):
    d=[D[a,s][k]-D[b,s][k] for s in S]; q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
for a,b in (('war','wait'),('warq','waitq'),('war','fast'),('warq','quiet')): print(a,'-',b,ci(a,b))
