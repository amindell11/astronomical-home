import json,glob,random
random.seed(8)
def ci(d): q=sorted(sum(random.choice(d) for _ in d)/len(d) for _ in range(4000)); return f"{100*sum(d)/len(d):+.0f} [{100*q[100]:+.0f}, {100*q[3899]:+.0f}]"
D={}
for f in glob.glob('final/e37_lead_*.jsonl'):
    # The row's own 'kind' overwrote my label. Rows are written in loop order: 12 per map, 4 crews by 3 pilots.
    for i,l in enumerate(open(f)):
        r=json.loads(l); k=('old','line4','final','finalwrong')[i%12//3]
        assert r['probe']==('best10+','typical+','quiet5')[i%3]
        D[k,r['probe'],r['seed']]=r
S=sorted({k[2] for k in D}); print('A.',len(S),'maps')
for p in ('best10+','typical+','quiet5'):
    v={k:[bool(D[k,p,s]['ok']) for s in S] for k in ('old','line4','final','finalwrong')}
    print(p.ljust(9),{k:sum(x) for k,x in v.items()},'final-old',ci([a-b for a,b in zip(v['final'],v['old'])]),'final-wrong',ci([a-b for a,b in zip(v['final'],v['finalwrong'])]),'dead',{k:sum(D[k,p,s]['dead'] for s in S) for k in v})
print('good shot - quiet, final',ci([D['final','best10+',s]['ok']-D['final','quiet5',s]['ok'] for s in S]))
E={}
for f in glob.glob('clear4/newest_*.jsonl'):
    for l in open(f): r=json.loads(l); E[r['hands'],r['arm'],r['seed']]=r
T=sorted({k[2] for k in E}); print('B.',len(T),'maps')
for h in ('typical','best10'):
    for a in ('fight','over','overwait'): v=[E[h,a,s] for s in T]; print(h.ljust(8),a.ljust(9),'ok',sum(r['ok'] for r in v),'dead',sum(r['dead'] for r in v),'war',sum(r['war'] for r in v),'left %.1f'%(sum(r['left'] for r in v)/len(v)),'at go %.1f'%(sum(r['leftAtGo'] for r in v)/len(v)),'died before go',sum(r['dead'] and r['go'] is None for r in v),'timeout',sum(not r['ok'] and not r['dead'] for r in v))
    for b in ('fight','overwait'): print('   over -',b,ci([E[h,'over',s]['ok']-E[h,b,s]['ok'] for s in T]))
