import json, random, statistics as st, os
def load(t): return {(r['arm'],r['seed']):r for r in map(json.loads,open(f'war/{t}_533701.jsonl'))} if os.path.exists(f'war/{t}_533701.jsonl') else {}
A={t:load(t) for t in ['was','true','all','calm','both','hand']}; rnd=random.Random(1)
for arm in ['tossdark','emptytossdark']:
    for t,D in A.items():
        R=[r for (a,s),r in D.items() if a==arm]
        if not R: continue
        w=[r for r in R if r['first'] is not None]; m=lambda k:st.mean(r[k] for r in R)
        f=lambda k:st.mean(r[k] for r in w if r[k] is not None) if w else float('nan')
        print(f"{arm:14}{t:5} n{len(R)} war {len(w)}, and you live {sum(r['alive'] for r in w)}, alive {sum(r['alive'] for r in R)} | dead: bastion {m('lost') if 0 else st.mean(r['lost'][0] for r in R):.1f} shoal {st.mean(r['lost'][1] for r in R):.1f} veil {st.mean(r['lost'][2] for r in R):.1f} | Veil hurt Shoal {m('v2s'):.0f}, Shoal hurt Veil {m('s2v'):.0f} | in wars: {f('far'):.0f} u off, inside 24 u {100*f('in24'):.0f}%, in front of a Shoal gun {100*f('exposed'):.0f}%, start {st.median(r['first'] for r in w) if w else 0:.0f} s | you died to {[r['by'] for r in R if not r['alive']]}")
def diff(t,b,k,arm='tossdark'):
    d=[]
    for (a,s),r in A[t].items():
        q=A[b].get((a,s))
        if a!=arm or not q: continue
        x,y=k(r),k(q)
        if x is None or y is None: continue
        d.append(x-y)
    if not d: return 'not yet'
    B=sorted(st.mean(rnd.choices(d,k=len(d))) for _ in range(4000)); return f'{st.mean(d):+.2f} [{B[100]:+.2f}, {B[3899]:+.2f}] n{len(d)}'
for t,b in [('true','was'),('all','was'),('calm','was'),('both','was'),('both','calm'),('hand','was'),('hand','calm')]:
    if A[t]: print(f"\n{t} minus {b}: in front of a Shoal gun {diff(t,b,lambda r:r['exposed'])} | inside 24 u {diff(t,b,lambda r:r['in24'])} | damage to Shoal {diff(t,b,lambda r:r['v2s'])} | damage from Shoal {diff(t,b,lambda r:r['s2v'])} | Veil dead {diff(t,b,lambda r:r['lost'][2])} | Shoal dead {diff(t,b,lambda r:r['lost'][1])} | war {diff(t,b,lambda r:int(r['first'] is not None))} | same rows {sum(1 for k,r in A[t].items() if k in A[b] and {**r,'veil':0}=={**A[b][k],'veil':0})}")
