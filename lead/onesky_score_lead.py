import json,glob,random
from collections import Counter
random.seed(2); N={1:'shoal?',3:'bastion',4:'shoal'}; N={1:'veil',3:'bastion',4:'shoal'}; R={}
for m in (1,0,2):
    rows=[]
    for s in range(28001,28049):
        d=json.load(open(f'onesky/m{m}_{s}.json')); ev=[e for e in d['events'] if e['bySide'] in N and e['idSide'] in N and e['bySide']!=e['idSide']]
        hits=[e for e in ev if e['e']=='hit']; k=[e for e in ev if e['e']=='kill']
        # separate meetings: gaps longer than 10 s with no hit
        g=0; last=-99
        for e in hits:
            if e['t']-last>10: g+=1
            last=e['t']
        rows.append(dict(s=s,met=len(hits)>0,first=hits[0]['t'] if hits else None,who=N[hits[0]['bySide']]+'>'+N[hits[0]['idSide']] if hits else None,n=g,dur=(hits[-1]['t']-hits[0]['t']) if hits else 0,kills=Counter(N[e['bySide']] for e in k),loss=d['losses'],got=sum(x['dPile']<12 for x in d['midEnd']) if m else 0,pairs=set(frozenset((e['bySide'],e['idSide'])) for e in hits)))
    R[m]=rows; met=[r for r in rows if r['met']]; q=sorted(r['first'] for r in met); du=sorted(r['dur'] for r in met)
    print({1:'wanted wrecks in the middle',0:'no wrecks',2:'wrecks nobody wants'}[m],f"met {len(met)}/48",'first hit s',(q[0],q[len(q)//2],q[-1]) if q else None,'lasting s',du[len(du)//2] if du else None,'who first',Counter(r['who'] for r in met),'meetings',Counter(r['n'] for r in met),'all three',sum(len(r['pairs'])>1 for r in met),'kills',sum((r['kills'] for r in rows),Counter()),'wrecks home',sum(r['got'] for r in rows),'/96 lost',{k:sum(r['loss'][k] for r in rows) for k in ('bastion','shoal','veil')})
def ci(a,b):
    d=[x['met']-y['met'] for x,y in zip(R[a],R[b])]; b=sorted(sum(random.choice(d) for _ in d)/48 for _ in range(4000)); return round(100*sum(d)/48),round(100*b[100]),round(100*b[3899])
print('wanted - none',ci(1,0),'wanted - unwanted',ci(1,2))
print([(r['s'],r['first'],r['who'],r['n'],dict(r['kills']),r['got']) for r in R[1]][:48])
