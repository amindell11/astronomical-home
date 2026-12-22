import json,glob,random,statistics as st,collections as c
random.seed(3);D={}
for f in glob.glob('score_*.jsonl'):
    for l in open(f): r=json.loads(l);D[r['arm'],r['seed']]=r
S=sorted({s for a,s in D});print(len(S),S[0],S[-1])
def share(rows,q):
    f=lambda R:sum(r['follow']['p10'][q] for r in R)/max(1,sum(r['follow']['p10'][z] for r in R for z in('hull','you','home')))
    b=sorted(f(random.choices(rows,k=len(rows))) for _ in range(4000));return f"{100*f(rows):.0f}% [{100*b[100]:.0f}, {100*b[3899]:.0f}]"
for a in('bastion-new','bastion-dull','bastion-today','shoal-new','shoal-dull','shoal-today'):
    v=[D[a,s] for s in S];m=[r for r in v if 'p10' in r['follow'] and r['audience']]
    k={p:{q:sum(r['follow'][p][q] for r in m if p in r['follow']) for q in('hull','you','home','gone')} for p in('p5','p10','p20')};N=[r['nose2'] for r in v if r['nose2']]
    print(f"\n{a}: thief alive {sum(r['alive'] for r in v)} | let go {sum(r['anchorT'] is not None for r in v)}, with someone in sight {len(m)} | noses at 2 s hull/you/home {[sum(n[q] for n in N) for q in('hullFacing','youFacing','homeFacing')]}");print('  ',k)
    if m: print('   at 10 s, of those alive: hull',share(m,'hull'),'thief',share(m,'you'),'home',share(m,'home'))
    h=[r for r in v if 'p20' in r['follow']]
    if h: print(f"   hull closer to home 20 s after let-go: {sum(r['follow']['p20']['hullHome']<r['hullHomeAtAnchor'] for r in h)} of {len(h)}, median change {st.median(r['follow']['p20']['hullHome']-r['hullHomeAtAnchor'] for r in h):+.0f}")
    print('   enemies dead',sum(r['lost'] for r in v),'of',4*len(v),'by',dict(c.Counter(d[1] for r in v for d in r['deaths'])),'after let-go',sum(d[2] for r in v for d in r['deaths']))
d=[D['bastion-new',s]['alive']-D['bastion-today',s]['alive'] for s in S];b=sorted(sum(random.choices(d,k=48)) for _ in range(4000));print('\nBastion thief alive, new minus today',sum(d),[b[100],b[3899]])
d=[D['shoal-new',s]['alive']-D['shoal-today',s]['alive'] for s in S];b=sorted(sum(random.choices(d,k=48)) for _ in range(4000));print('Shoal',sum(d),[b[100],b[3899]])
