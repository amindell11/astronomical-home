import json,random
from collections import Counter
random.seed(2); N={1:'veil',3:'bastion',4:'shoal'}; R={}
for m in ('SV','SB','VB','S','none'):
    rows=[]
    for s in range(28101,28149):
        d=json.load(open(f'onesky/d{m}_{s}.json')); h=[e for e in d['events'] if e['e']=='hit' and e['bySide'] in N and e['idSide'] in N and e['bySide']!=e['idSide']]
        early=[e for e in h if e['t']<30]; h=[e for e in h if e['t']>=30]
        rows.append(dict(s=s,early=bool(early),pair='-'.join(sorted((N[h[0]['bySide']],N[h[0]['idSide']]))) if h else None,first=h[0]['t']-30 if h else None,who=N[h[0]['bySide']] if h else None,home=d['midEnd'][0]['dPile']<12,dur=h[-1]['t']-h[0]['t'] if h else 0,loss=d['losses']))
    R[m]=rows; q=sorted(r['first'] for r in rows if r['pair']); print(m.ljust(5),'fight',len(q),'/48',dict(Counter(r['pair'] for r in rows if r['pair'])),'shot first',dict(Counter(r['who'] for r in rows if r['who'])),'median s after drop',q[len(q)//2] if q else None,'wreck home',sum(r['home'] for r in rows),'already fighting before drop',sum(r['early'] for r in rows),'lost',{k:sum(r['loss'][k] for r in rows) for k in ('bastion','shoal','veil')})
def ci(a,b,p):
    d=[(x['pair']==p)-(y['pair']==p) for x,y in zip(R[a],R[b])]; q=sorted(sum(random.choice(d) for _ in d)/48 for _ in range(4000)); return f"{100*sum(d)/48:+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
print('SV-S shoal-veil',ci('SV','S','shoal-veil'),'| SB-SV bastion-shoal',ci('SB','SV','bastion-shoal'),'| SV-SB shoal-veil',ci('SV','SB','shoal-veil'))
