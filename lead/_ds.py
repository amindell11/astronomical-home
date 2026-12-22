import json,glob,sys,random,collections as c
random.seed(2); D={}
for f in glob.glob(f'dark/{sys.argv[1]}_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['arm'],r['seed']]=r
arms=[a for a in ('burn','dark','toss','tossdark','emptyburn','emptydark','emptytoss') if any(k[0]==a for k in D)]; S=sorted({s for a,s in D if all((q,s) in D for q in arms)}); print(len(S),'maps')
for a in arms:
    v=[D[a,s] for s in S]; print(a.ljust(10),'war',sum(r['first'] is not None for r in v),'| alive',sum(r['alive'] for r in v),'| war AND alive',sum(r['alive'] and r['first'] is not None for r in v),'| damage',round(sum(r['taken'] for r in v)/len(v)),'| hits between crews',round(sum(r['hits'] for r in v)/len(v)),'within 45 u of you',round(sum(r['near'] for r in v)/len(v)),'| ships lost',round(sum(sum(r['lost']) for r in v)/len(v),1),'| killed by',dict(c.Counter(r['by'] for r in v if r['by'])))
def ci(a,b,f):
    d=[f(D[a,s])-f(D[b,s]) for s in S]; q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
if 'toss' in arms: print('toss - emptytoss: war',ci('toss','emptytoss',lambda r:r['first'] is not None)); print('landed within 20 u of halfway',sum(bool(D['toss',s]['landed']) and abs(D['toss',s]['landed']['x']+36)<20 and abs(D['toss',s]['landed']['y']-14)<20 for s in S),[D['toss',s]['landed'] for s in S][:8])
if 'dark' in arms: print('dark - burn: alive',ci('dark','burn',lambda r:r['alive']),' war',ci('dark','burn',lambda r:r['first'] is not None),' both',ci('dark','burn',lambda r:r['alive'] and r['first'] is not None))
