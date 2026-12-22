import json,glob,random
random.seed(2); D={}
for f in glob.glob('e37_lead_*.jsonl'):
    for l in open(f): r=json.loads(l); D[r['last'],r['probe'],r['seed']]=r
S=sorted({k[2] for k in D}); print(len(S),'maps, 30201-30248, game rules')
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
v=lambda l,p:[bool(D[l,p,s]['ok']) for s in S]
for p in ('best10+','typical+','quiet5','quiet'):
    a,b,c=v('false',p),v('true',p),v('wrong',p); print(p.ljust(9),'as is',sum(a),'| with the line',sum(b),'| nose backwards',sum(c),'of',len(S),'| line - as is',ci([y-x for x,y in zip(a,b)]),'| line - backwards',ci([y-x for x,y in zip(c,b)]),'| dead',[sum(D[l,p,s]['dead'] for s in S) for l in ('false','true','wrong')])
for l in ('false','true'): print(l,'good shot - quiet',ci([a-b for a,b in zip(v(l,'best10+'),v(l,'quiet5'))]))
